using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;

namespace DeskCategory
{
    public class InternalDragPayload
    {
        public string SourceGroupId { get; set; }
        public string ItemId { get; set; }
        public string TargetPath { get; set; }
    }

    public class GroupWindow : Window
    {
        private const double HeaderHeight = 36.0;
        private const string DragFormat = "DeskCategory.DragItemToken";

        private readonly GroupModel model;
        private readonly AppConfig config;
        private readonly IGroupHost host;

        private Border rootBorder;
        private Border headerBorder;
        private Button btnBack;
        private TextBlock lblTitle;
        private TextBlock lblCount;
        private Border folderBadge;
        private TextBlock lblFolderBadge;
        private Button btnSearchToggle;
        private Button btnSort;
        private Button btnRollup;
        private Button btnMenu;

        private Border searchBarContainer;
        private TextBox txtInlineSearch;
        private Button btnClearSearch;

        private Grid contentGrid;
        private ScrollViewer scrollViewer;
        private Panel itemsHostPanel;
        private TextBlock lblEmptyHint;
        private Border dropOverlayBorder;
        private Canvas insertIndicatorCanvas;
        private System.Windows.Shapes.Line insertIndicatorLine;
        private Border lockIndicator;
        private WindowChrome windowChrome;
        private Brush currentHeaderForeground = Brushes.White;

        private volatile bool isClosed = false;
        private bool isApplyingProgrammaticBounds = false;
        private bool isHoverExpanded = false;
        private bool isDraggingWindow = false;
        private bool isContextMenuOpen = false;
        private bool isInternalDragging = false;
        private bool pendingFolderRefreshAfterDrag = false;
        private Point dragStartScreen;
        private Rect dragStartWindowRect;
        private Point itemDragStartPoint;
        private GroupItemModel selectedItem;

        private readonly Stack<string> folderNavStack = new Stack<string>();
        private string currentFolderPath;
        private FileSystemWatcher folderWatcher;
        private DispatcherTimer folderRefreshDebounce;
        private List<GroupItemModel> folderItems = new List<GroupItemModel>();

        private DispatcherTimer hoverCollapseTimer;
        private DispatcherTimer boundsSaveDebounce;
        private bool isPreviewMode = false;

        public GroupModel Model { get { return model; } }

        public GroupWindow(GroupModel model, AppConfig config, IGroupHost host, bool isPreviewMode)
        {
            this.model = model;
            this.config = config;
            this.host = host;
            this.isPreviewMode = isPreviewMode;
            this.currentFolderPath = model.FolderPath;

            hoverCollapseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            hoverCollapseTimer.Tick += HoverCollapseTimer_Tick;

            boundsSaveDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            boundsSaveDebounce.Tick += (s, e) =>
            {
                boundsSaveDebounce.Stop();
                if (!isClosed && host != null && !isPreviewMode) host.SaveConfig();
            };

            folderRefreshDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            folderRefreshDebounce.Tick += (s, e) =>
            {
                folderRefreshDebounce.Stop();
                if (isClosed) return;
                if (isInternalDragging)
                {
                    pendingFolderRefreshAfterDrag = true;
                    return;
                }
                RefreshItems();
            };

            InitializeWindowChrome();
            BuildVisualTree();
            ApplyThemeAndStyle();
            SyncBoundsFromModel();

            if (model.Kind == GroupKind.LinkedFolder)
            {
                SetupLinkedFolderWatcher();
            }
            RefreshItems();
        }

        private void InitializeWindowChrome()
        {
            WindowStyle = WindowStyle.None;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.CanResize;
            Background = Brushes.Transparent;
            MinWidth = 200;
            MinHeight = HeaderHeight;

            if (isPreviewMode)
            {
                AllowsTransparency = true;
            }
            else
            {
                windowChrome = new WindowChrome
                {
                    CaptionHeight = 0,
                    GlassFrameThickness = new Thickness(-1),
                    ResizeBorderThickness = new Thickness(6),
                    CornerRadius = new CornerRadius(0)
                };
                WindowChrome.SetWindowChrome(this, windowChrome);
            }

            SourceInitialized += OnSourceInitialized;
            LocationChanged += OnBoundsChanged;
            SizeChanged += OnBoundsChanged;
            MouseEnter += OnWindowMouseEnter;
            MouseLeave += OnWindowMouseLeave;
            LostMouseCapture += (s, e) =>
            {
                isDraggingWindow = false;
                if (headerBorder != null) headerBorder.Cursor = null;
            };
            Closing += (s, e) =>
            {
                isClosed = true;
                StopAllTimersAndWatcher();
            };
        }

        private void StopAllTimersAndWatcher()
        {
            if (hoverCollapseTimer != null) hoverCollapseTimer.Stop();
            if (boundsSaveDebounce != null) boundsSaveDebounce.Stop();
            if (folderRefreshDebounce != null) folderRefreshDebounce.Stop();
            StopLinkedFolderWatcher();
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (!isPreviewMode)
            {
                Win32Interop.AttachToDesktopLayer(hwnd);
                HwndSource source = HwndSource.FromHwnd(hwnd);
                if (source != null)
                {
                    source.AddHook(WndProc);
                }
            }
            else
            {
                Win32Interop.MakeOverlayNoActivate(hwnd);
            }

            Win32Interop.ApplySquareCorners(hwnd);
            if (!isPreviewMode)
            {
                Win32Interop.SetBlurBehind(hwnd, config.EnableBlur);
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            try
            {
                if (msg == Win32Interop.WM_WINDOWPOSCHANGING && lParam != IntPtr.Zero)
                {
                    var pos = (Win32Interop.WINDOWPOS)System.Runtime.InteropServices.Marshal.PtrToStructure(
                        lParam, typeof(Win32Interop.WINDOWPOS));
                    if ((pos.flags & Win32Interop.SWP_NOZORDER) == 0 && !isHoverExpanded)
                    {
                        pos.hwndInsertAfter = Win32Interop.HWND_BOTTOM;
                        System.Runtime.InteropServices.Marshal.StructureToPtr(pos, lParam, false);
                    }
                }
                else if (msg == Win32Interop.WM_SYSCOMMAND)
                {
                    int cmd = unchecked((int)wParam.ToInt64()) & 0xFFF0;
                    if (cmd == Win32Interop.SC_MINIMIZE)
                    {
                        handled = true;
                        return IntPtr.Zero;
                    }
                }
            }
            catch { }
            return IntPtr.Zero;
        }

        private void BuildVisualTree()
        {
            rootBorder = new Border
            {
                CornerRadius = new CornerRadius(0),
                BorderThickness = new Thickness(1),
                ClipToBounds = true
            };

            var mainGrid = new Grid();
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(HeaderHeight) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            headerBorder = new Border
            {
                Height = HeaderHeight,
                Padding = new Thickness(8, 0, 6, 0)
            };
            headerBorder.MouseLeftButtonDown += Header_MouseLeftButtonDown;
            headerBorder.MouseLeftButtonUp += Header_MouseLeftButtonUp;
            headerBorder.MouseMove += Header_MouseMove;
            headerBorder.LostMouseCapture += (s, e) =>
            {
                isDraggingWindow = false;
                headerBorder.Cursor = null;
            };
            headerBorder.MouseRightButtonUp += (s, e) =>
            {
                ShowGroupMenu(headerBorder);
                e.Handled = true;
            };

            var headerDock = new DockPanel { LastChildFill = true };

            var btnPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(btnPanel, Dock.Right);

            lockIndicator = new Border
            {
                Width = 18,
                Height = 24,
                Margin = new Thickness(0, 0, 2, 0),
                Background = Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Center,
                Child = CreateLockIcon(Brushes.White),
                ToolTip = Loc.T("group.tip.locked"),
                Visibility = config.LockLayout ? Visibility.Visible : Visibility.Collapsed
            };
            ToolTipService.SetPlacement(lockIndicator, PlacementMode.Top);
            ToolTipService.SetPlacementTarget(lockIndicator, lockIndicator);
            ToolTipService.SetVerticalOffset(lockIndicator, -4);
            ToolTipService.SetInitialShowDelay(lockIndicator, 220);

            btnSearchToggle = CreateHeaderButton(CreateHollowSearchIcon(Brushes.White), Loc.T("group.tip.search"));
            btnSearchToggle.Click += (s, e) =>
            {
                model.ShowInlineSearch = !model.ShowInlineSearch;
                UpdateSearchBarVisibility();
                if (host != null && !isPreviewMode) host.SaveConfig();
            };

            btnSort = CreateHeaderButton("⇅", Loc.T("group.tip.sort"));
            btnSort.Click += (s, e) => ShowSortMenu(btnSort);

            btnRollup = CreateHeaderButton(
                CreatePinIcon(!model.IsRolledUp, Brushes.White),
                model.IsRolledUp ? Loc.T("group.tip.unpinned") : Loc.T("group.tip.pin_open"));
            btnRollup.Click += (s, e) => ToggleRollUp();

            btnMenu = CreateHeaderButton("⋯", Loc.T("group.tip.menu"));
            btnMenu.Click += (s, e) => ShowGroupMenu(btnMenu);

            btnPanel.Children.Add(lockIndicator);
            btnPanel.Children.Add(btnSearchToggle);
            btnPanel.Children.Add(btnSort);
            btnPanel.Children.Add(btnRollup);
            btnPanel.Children.Add(btnMenu);
            headerDock.Children.Add(btnPanel);

            var leftHeaderPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            btnBack = CreateHeaderButton("←", Loc.T("group.tip.back"));
            btnBack.Visibility = Visibility.Collapsed;
            btnBack.Margin = new Thickness(0, 0, 4, 0);
            btnBack.Click += (s, e) => NavigateFolderBack();

            folderBadge = new Border
            {
                CornerRadius = new CornerRadius(0),
                Padding = new Thickness(5, 1, 5, 1),
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)),
                Visibility = Visibility.Collapsed
            };
            lblFolderBadge = new TextBlock
            {
                Text = Loc.T("group.folder_badge"),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White
            };
            folderBadge.Child = lblFolderBadge;

            lblTitle = new TextBlock
            {
                Text = model.Title,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 240
            };

            lblCount = new TextBlock
            {
                Text = "(0)",
                FontSize = 11.5,
                Margin = new Thickness(6, 1, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Opacity = 0.78
            };

            leftHeaderPanel.Children.Add(btnBack);
            leftHeaderPanel.Children.Add(folderBadge);
            leftHeaderPanel.Children.Add(lblTitle);
            leftHeaderPanel.Children.Add(lblCount);
            headerDock.Children.Add(leftHeaderPanel);

            headerBorder.Child = headerDock;
            Grid.SetRow(headerBorder, 0);
            mainGrid.Children.Add(headerBorder);

            searchBarContainer = new Border
            {
                Padding = new Thickness(8, 5, 8, 5),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Visibility = model.ShowInlineSearch ? Visibility.Visible : Visibility.Collapsed
            };
            var searchGrid = new Grid();
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            txtInlineSearch = new TextBox
            {
                FontSize = 12,
                Padding = new Thickness(6, 3, 6, 3),
                BorderThickness = new Thickness(1)
            };
            txtInlineSearch.TextChanged += (s, e) => RefreshItems();
            Grid.SetColumn(txtInlineSearch, 0);

            btnClearSearch = new Button
            {
                Content = "✕",
                Width = 24,
                Height = 24,
                Margin = new Thickness(4, 0, 0, 0),
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent
            };
            btnClearSearch.Click += (s, e) => { txtInlineSearch.Text = string.Empty; };
            Grid.SetColumn(btnClearSearch, 1);

            searchGrid.Children.Add(txtInlineSearch);
            searchGrid.Children.Add(btnClearSearch);
            searchBarContainer.Child = searchGrid;
            Grid.SetRow(searchBarContainer, 1);
            mainGrid.Children.Add(searchBarContainer);

            contentGrid = new Grid
            {
                AllowDrop = true,
                Background = Brushes.Transparent
            };
            contentGrid.DragEnter += Content_DragOver;
            contentGrid.DragOver += Content_DragOver;
            contentGrid.DragLeave += (s, e) => HideDropIndicators();
            contentGrid.Drop += Content_Drop;
            contentGrid.MouseRightButtonUp += Content_MouseRightButtonUp;

            scrollViewer = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(6)
            };

            itemsHostPanel = new WrapPanel { Orientation = Orientation.Horizontal };
            scrollViewer.Content = itemsHostPanel;

            lblEmptyHint = new TextBlock
            {
                Text = Loc.T("group.empty.virtual"),
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                FontSize = 12,
                Opacity = 0.55,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };

            dropOverlayBorder = new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromArgb(220, 96, 165, 250)),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(0),
                Background = new SolidColorBrush(Color.FromArgb(40, 59, 130, 246)),
                Margin = new Thickness(4),
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };

            insertIndicatorCanvas = new Canvas
            {
                IsHitTestVisible = false,
                ClipToBounds = true,
                Visibility = Visibility.Collapsed
            };
            insertIndicatorLine = new System.Windows.Shapes.Line
            {
                Stroke = new SolidColorBrush(Color.FromRgb(96, 165, 250)),
                StrokeThickness = 2.5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = Color.FromRgb(96, 165, 250),
                    BlurRadius = 6,
                    ShadowDepth = 0,
                    Opacity = 0.85
                }
            };
            insertIndicatorCanvas.Children.Add(insertIndicatorLine);

            contentGrid.Children.Add(scrollViewer);
            contentGrid.Children.Add(lblEmptyHint);
            contentGrid.Children.Add(dropOverlayBorder);
            contentGrid.Children.Add(insertIndicatorCanvas);
            Grid.SetRow(contentGrid, 2);
            mainGrid.Children.Add(contentGrid);

            rootBorder.Child = mainGrid;
            Content = rootBorder;
        }

        private Button CreateHeaderButton(object content, string tooltip)
        {
            var btn = new Button
            {
                Content = content,
                ToolTip = tooltip,
                Width = 24,
                Height = 24,
                Margin = new Thickness(1, 0, 1, 0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = Brushes.White,
                FontSize = 12,
                VerticalContentAlignment = VerticalAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
            ToolTipService.SetPlacement(btn, PlacementMode.Top);
            ToolTipService.SetPlacementTarget(btn, btn);
            ToolTipService.SetVerticalOffset(btn, -4);
            ToolTipService.SetInitialShowDelay(btn, 220);
            return btn;
        }

        private UIElement CreateHollowSearchIcon(Brush strokeBrush)
        {
            var canvas = new Canvas
            {
                Width = 14,
                Height = 14,
                IsHitTestVisible = false
            };

            var circle = new System.Windows.Shapes.Ellipse
            {
                Width = 9.5,
                Height = 9.5,
                Fill = Brushes.Transparent,
                Stroke = strokeBrush,
                StrokeThickness = 1.6
            };
            Canvas.SetLeft(circle, 1.0);
            Canvas.SetTop(circle, 1.0);

            var handle = new System.Windows.Shapes.Line
            {
                X1 = 9.2,
                Y1 = 9.2,
                X2 = 13.0,
                Y2 = 13.0,
                Stroke = strokeBrush,
                StrokeThickness = 1.7,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };

            canvas.Children.Add(circle);
            canvas.Children.Add(handle);
            return canvas;
        }

        private UIElement CreatePinIcon(bool isPinned, Brush brush)
        {
            var hostCanvas = new Canvas
            {
                Width = 14,
                Height = 14,
                IsHitTestVisible = false
            };

            if (isPinned)
            {
                var body = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 4.5,2.0 L 9.5,2.0 L 9.5,3.5 L 8.5,3.5 L 8.5,6.8 L 10.6,8.8 L 3.4,8.8 L 5.5,6.8 L 5.5,3.5 L 4.5,3.5 Z"),
                    Fill = brush
                };
                var needle = new System.Windows.Shapes.Line
                {
                    X1 = 7.0,
                    Y1 = 8.6,
                    X2 = 7.0,
                    Y2 = 12.8,
                    Stroke = brush,
                    StrokeThickness = 1.6,
                    StrokeEndLineCap = PenLineCap.Round
                };
                hostCanvas.Children.Add(body);
                hostCanvas.Children.Add(needle);
            }
            else
            {
                var innerCanvas = new Canvas
                {
                    Width = 14,
                    Height = 14,
                    RenderTransform = new RotateTransform(45, 7.0, 7.0)
                };
                var body = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 4.5,2.2 L 9.5,2.2 L 9.5,3.6 L 8.5,3.6 L 8.5,6.7 L 10.5,8.6 L 3.5,8.6 L 5.5,6.7 L 5.5,3.6 L 4.5,3.6 Z"),
                    Fill = Brushes.Transparent,
                    Stroke = brush,
                    StrokeThickness = 1.25,
                    StrokeLineJoin = PenLineJoin.Round
                };
                var needle = new System.Windows.Shapes.Line
                {
                    X1 = 7.0,
                    Y1 = 8.6,
                    X2 = 7.0,
                    Y2 = 12.6,
                    Stroke = brush,
                    StrokeThickness = 1.4,
                    StrokeEndLineCap = PenLineCap.Round
                };
                innerCanvas.Children.Add(body);
                innerCanvas.Children.Add(needle);
                hostCanvas.Children.Add(innerCanvas);
            }

            return hostCanvas;
        }

        private UIElement CreateLockIcon(Brush brush)
        {
            var canvas = new Canvas
            {
                Width = 12,
                Height = 14,
                IsHitTestVisible = false
            };

            var shackle = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 3.2,6.2 L 3.2,4.2 A 2.8,2.8 0 0 1 8.8,4.2 L 8.8,6.2"),
                Stroke = brush,
                StrokeThickness = 1.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Fill = Brushes.Transparent
            };

            var body = new System.Windows.Shapes.Rectangle
            {
                Width = 8.4,
                Height = 5.6,
                RadiusX = 1.2,
                RadiusY = 1.2,
                Fill = brush
            };
            Canvas.SetLeft(body, 1.8);
            Canvas.SetTop(body, 6.2);

            canvas.Children.Add(shackle);
            canvas.Children.Add(body);
            return canvas;
        }

        public void RefreshLocalizedTexts()
        {
            btnSearchToggle.ToolTip = Loc.T("group.tip.search");
            btnSort.ToolTip = Loc.T("group.tip.sort");
            lockIndicator.ToolTip = Loc.T("group.tip.locked");
            btnMenu.ToolTip = Loc.T("group.tip.menu");
            btnBack.ToolTip = Loc.T("group.tip.back");
            UpdateHeaderTexts();
            RefreshItems();
        }

        private bool IsBodyCurrentlyDark()
        {
            string fallbackBody = config.Theme == AppThemeMode.Dark ? "#181C26" : "#F4F7FC";
            string bodyHex = (model.Style != null && model.Style.UseCustomStyle && !string.IsNullOrWhiteSpace(model.Style.BodyColorHex))
                ? model.Style.BodyColorHex
                : (!string.IsNullOrWhiteSpace(config.GlobalBodyColorHex) ? config.GlobalBodyColorHex : fallbackBody);
            Color bodyColor = Win32Interop.ParseColorOrDefault(bodyHex, Win32Interop.ParseColorOrDefault(fallbackBody, Color.FromRgb(24, 28, 38)));
            return Win32Interop.GetPerceivedLuminance(bodyColor) <= 145.0;
        }

        public void ApplyThemeAndStyle()
        {
            bool isDarkTheme = (config.Theme == AppThemeMode.Dark);
            string headerHex = (model.Style != null && model.Style.UseCustomStyle && !string.IsNullOrWhiteSpace(model.Style.HeaderColorHex))
                ? model.Style.HeaderColorHex
                : config.GlobalHeaderColorHex;

            string fallbackBodyHex = isDarkTheme ? "#181C26" : "#F4F7FC";
            string bodyHex = (model.Style != null && model.Style.UseCustomStyle && !string.IsNullOrWhiteSpace(model.Style.BodyColorHex))
                ? model.Style.BodyColorHex
                : (!string.IsNullOrWhiteSpace(config.GlobalBodyColorHex) ? config.GlobalBodyColorHex : fallbackBodyHex);

            double opacity = (model.Style != null && model.Style.UseCustomStyle && model.Style.BackgroundOpacity.HasValue)
                ? model.Style.BackgroundOpacity.Value
                : config.GlobalOpacity;
            opacity = Math.Max(0.15, Math.Min(1.0, opacity));

            Color hdrColor = Win32Interop.ParseColorOrDefault(headerHex, Color.FromRgb(43, 91, 158));
            byte hdrAlpha = (byte)Math.Min(255, Math.Max(180, (int)(opacity * 255)));
            headerBorder.Background = new SolidColorBrush(Color.FromArgb(hdrAlpha, hdrColor.R, hdrColor.G, hdrColor.B));

            bool isDarkHeader = Win32Interop.GetPerceivedLuminance(hdrColor) <= 165.0;
            Brush hdrFg = isDarkHeader ? Brushes.White : new SolidColorBrush(Color.FromRgb(20, 25, 35));
            currentHeaderForeground = hdrFg;
            lblTitle.Foreground = hdrFg;
            lblCount.Foreground = hdrFg;
            lblFolderBadge.Foreground = hdrFg;
            folderBadge.Background = new SolidColorBrush(isDarkHeader ? Color.FromArgb(80, 255, 255, 255) : Color.FromArgb(40, 0, 0, 0));
            btnBack.Foreground = hdrFg;
            btnSort.Foreground = hdrFg;
            btnRollup.Foreground = hdrFg;
            btnMenu.Foreground = hdrFg;
            btnSearchToggle.Content = CreateHollowSearchIcon(hdrFg);
            lockIndicator.Child = CreateLockIcon(hdrFg);

            Color bodyColor = Win32Interop.ParseColorOrDefault(bodyHex, isDarkTheme ? Color.FromRgb(24, 28, 38) : Color.FromRgb(244, 247, 252));
            byte bgAlpha = (byte)Math.Round(opacity * 255.0);
            bool isDarkBody = Win32Interop.GetPerceivedLuminance(bodyColor) <= 145.0;

            rootBorder.Background = new SolidColorBrush(Color.FromArgb(bgAlpha, bodyColor.R, bodyColor.G, bodyColor.B));
            if (isDarkBody)
            {
                rootBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(95, 255, 255, 255));
                lblEmptyHint.Foreground = Brushes.White;
                searchBarContainer.Background = new SolidColorBrush(Color.FromArgb(160, 18, 22, 30));
                searchBarContainer.BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255));
                txtInlineSearch.Background = new SolidColorBrush(Color.FromArgb(200, 35, 42, 56));
                txtInlineSearch.Foreground = Brushes.White;
                txtInlineSearch.BorderBrush = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255));
                btnClearSearch.Foreground = Brushes.White;
            }
            else
            {
                rootBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(85, 0, 0, 0));
                lblEmptyHint.Foreground = new SolidColorBrush(Color.FromRgb(40, 48, 60));
                searchBarContainer.Background = new SolidColorBrush(Color.FromArgb(210, 232, 238, 248));
                searchBarContainer.BorderBrush = new SolidColorBrush(Color.FromArgb(50, 0, 0, 0));
                txtInlineSearch.Background = Brushes.White;
                txtInlineSearch.Foreground = new SolidColorBrush(Color.FromRgb(20, 25, 35));
                txtInlineSearch.BorderBrush = new SolidColorBrush(Color.FromArgb(70, 0, 0, 0));
                btnClearSearch.Foreground = new SolidColorBrush(Color.FromRgb(50, 58, 70));
            }

            if (IsLoaded && !isPreviewMode)
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                Win32Interop.SetBlurBehind(hwnd, config.EnableBlur);
            }

            UpdateHeaderTexts();
            RefreshItems();
        }

        private void UpdateHeaderTexts()
        {
            if (model.Kind == GroupKind.LinkedFolder)
            {
                folderBadge.Visibility = Visibility.Visible;
                btnBack.Visibility = folderNavStack.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                if (folderNavStack.Count > 0 && !string.IsNullOrEmpty(currentFolderPath))
                {
                    string subName = Win32Interop.SafeGetFileName(currentFolderPath);
                    lblFolderBadge.Text = "📁 " + subName;
                }
                else
                {
                    lblFolderBadge.Text = Loc.T("group.folder_badge");
                }
            }
            else
            {
                folderBadge.Visibility = Visibility.Collapsed;
                btnBack.Visibility = Visibility.Collapsed;
            }

            lblTitle.Text = model.Title;
            btnRollup.Content = CreatePinIcon(!model.IsRolledUp, currentHeaderForeground);
            btnRollup.ToolTip = model.IsRolledUp ? Loc.T("group.tip.unpinned") : Loc.T("group.tip.pin_open");
        }

        private void UpdateSearchBarVisibility()
        {
            searchBarContainer.Visibility = model.ShowInlineSearch ? Visibility.Visible : Visibility.Collapsed;
            if (!model.ShowInlineSearch)
            {
                txtInlineSearch.Text = string.Empty;
            }
            else
            {
                txtInlineSearch.Focus();
            }
        }

        private void UpdateResizeChrome()
        {
            bool allowResize = !config.LockLayout && !model.IsRolledUp;
            if (windowChrome != null)
            {
                windowChrome.ResizeBorderThickness = allowResize ? new Thickness(6) : new Thickness(0);
            }
            if (model.IsRolledUp && !isHoverExpanded)
            {
                MaxHeight = HeaderHeight;
            }
            else
            {
                MaxHeight = double.PositiveInfinity;
            }
        }

        public void SyncModelFromWindow()
        {
            if (isClosed || isPreviewMode || isHoverExpanded) return;
            if (double.IsNaN(Left) || double.IsNaN(Top) || double.IsNaN(Width) || double.IsNaN(Height)) return;
            if (double.IsInfinity(Left) || double.IsInfinity(Top) || double.IsInfinity(Width) || double.IsInfinity(Height)) return;

            model.Left = Left;
            model.Top = Top;
            model.Width = Math.Max(200, Width);
            if (!model.IsRolledUp)
            {
                model.Height = Math.Max(140, Height);
                model.ExpandedHeight = model.Height;
            }
        }

        public void SyncBoundsFromModel()
        {
            if (isClosed) return;
            if (hoverCollapseTimer != null) hoverCollapseTimer.Stop();
            if (boundsSaveDebounce != null) boundsSaveDebounce.Stop();
            isHoverExpanded = false;

            isApplyingProgrammaticBounds = true;
            try
            {
                Left = model.Left;
                Top = model.Top;
                Width = Math.Max(200, model.Width);
                UpdateResizeChrome();
                if (model.IsRolledUp)
                {
                    Height = HeaderHeight;
                }
                else
                {
                    Height = Math.Max(140, model.ExpandedHeight > 0 ? model.ExpandedHeight : model.Height);
                }
                UpdateLayout();
            }
            finally
            {
                isApplyingProgrammaticBounds = false;
            }

            UpdateHeaderTexts();
            if (IsLoaded && !isPreviewMode)
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                Win32Interop.SetBlurBehind(hwnd, config.EnableBlur);
            }
        }

        private void OnBoundsChanged(object sender, EventArgs e)
        {
            if (isClosed || isApplyingProgrammaticBounds || isPreviewMode || isHoverExpanded) return;
            if (double.IsNaN(Left) || double.IsNaN(Top) || double.IsNaN(Width) || double.IsNaN(Height)) return;
            if (double.IsInfinity(Left) || double.IsInfinity(Top) || double.IsInfinity(Width) || double.IsInfinity(Height)) return;

            model.Left = Left;
            model.Top = Top;
            model.Width = Math.Max(200, Width);
            if (!model.IsRolledUp)
            {
                model.Height = Math.Max(140, Height);
                model.ExpandedHeight = model.Height;
            }

            boundsSaveDebounce.Stop();
            boundsSaveDebounce.Start();
        }

        public void UpdateLockState()
        {
            UpdateResizeChrome();
            lockIndicator.Visibility = config.LockLayout ? Visibility.Visible : Visibility.Collapsed;
            if (config.LockLayout && isDraggingWindow)
            {
                isDraggingWindow = false;
                if (headerBorder.IsMouseCaptured) headerBorder.ReleaseMouseCapture();
            }
            headerBorder.Cursor = (!config.LockLayout && isDraggingWindow) ? Cursors.SizeAll : null;
        }

        private GroupViewMode GetEffectiveViewMode()
        {
            if (model.Style != null && model.Style.UseCustomStyle && model.Style.ViewMode.HasValue)
            {
                return model.Style.ViewMode.Value;
            }
            return config.GlobalViewMode;
        }

        private double GetEffectiveFontSize()
        {
            double fs = (model.Style != null && model.Style.UseCustomStyle && model.Style.FontSize.HasValue)
                ? model.Style.FontSize.Value
                : config.GlobalFontSize;
            if (double.IsNaN(fs) || double.IsInfinity(fs) || fs < 8 || fs > 24) return 12.0;
            return fs;
        }

        public List<GroupItemModel> GetCurrentItemsSnapshot()
        {
            if (model.Kind == GroupKind.LinkedFolder)
            {
                return new List<GroupItemModel>(folderItems);
            }
            return new List<GroupItemModel>(model.Items);
        }

        public void RefreshItems()
        {
            if (isClosed) return;

            if (model.Kind == GroupKind.LinkedFolder)
            {
                LoadLinkedFolderItems();
            }

            List<GroupItemModel> source = (model.Kind == GroupKind.LinkedFolder) ? folderItems : model.Items;
            string search = txtInlineSearch != null ? txtInlineSearch.Text.Trim() : string.Empty;

            IEnumerable<GroupItemModel> query = source;
            if (!string.IsNullOrEmpty(search))
            {
                query = query.Where(it =>
                    (!string.IsNullOrEmpty(it.DisplayName) && it.DisplayName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(it.TargetPath) && it.TargetPath.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0));
            }

            query = ApplySort(query);
            List<GroupItemModel> finalItems = query.ToList();

            lblCount.Text = string.Format("({0})", source.Count);

            GroupViewMode viewMode = GetEffectiveViewMode();
            double fontSize = GetEffectiveFontSize();
            bool isDark = IsBodyCurrentlyDark();

            bool isCompact = (viewMode == GroupViewMode.CompactList);
            if (isCompact && !(itemsHostPanel is StackPanel))
            {
                itemsHostPanel = new StackPanel { Orientation = Orientation.Vertical };
                scrollViewer.Content = itemsHostPanel;
            }
            else if (!isCompact && !(itemsHostPanel is WrapPanel))
            {
                itemsHostPanel = new WrapPanel { Orientation = Orientation.Horizontal };
                scrollViewer.Content = itemsHostPanel;
            }

            itemsHostPanel.Children.Clear();

            if (model.Kind == GroupKind.LinkedFolder &&
                (!Win32Interop.IsSafeLocalDirectoryPath(currentFolderPath) || !Directory.Exists(currentFolderPath)))
            {
                lblEmptyHint.Text = Loc.Tf("group.folder_missing", currentFolderPath ?? string.Empty);
                lblEmptyHint.Visibility = Visibility.Visible;
                return;
            }

            if (finalItems.Count == 0)
            {
                if (!string.IsNullOrEmpty(search))
                {
                    lblEmptyHint.Text = Loc.T("group.empty.search");
                }
                else
                {
                    lblEmptyHint.Text = model.Kind == GroupKind.LinkedFolder
                        ? Loc.T("group.empty.folder")
                        : Loc.T("group.empty.virtual");
                }
                lblEmptyHint.Visibility = Visibility.Visible;
                return;
            }

            lblEmptyHint.Visibility = Visibility.Collapsed;

            foreach (GroupItemModel item in finalItems)
            {
                FrameworkElement tile = CreateItemTile(item, viewMode, fontSize, isDark);
                itemsHostPanel.Children.Add(tile);
            }
        }

        private void LoadLinkedFolderItems()
        {
            folderItems.Clear();
            if (!Win32Interop.IsSafeLocalDirectoryPath(currentFolderPath) || !Directory.Exists(currentFolderPath)) return;

            try
            {
                foreach (string dir in Directory.EnumerateDirectories(currentFolderPath))
                {
                    string name = Win32Interop.SafeGetFileName(dir);
                    if (string.IsNullOrEmpty(name)) continue;
                    folderItems.Add(new GroupItemModel
                    {
                        TargetPath = dir,
                        DisplayName = name
                    });
                }
            }
            catch { }

            try
            {
                foreach (string file in Directory.EnumerateFiles(currentFolderPath))
                {
                    string name = Win32Interop.SafeGetFileName(file);
                    if (string.IsNullOrEmpty(name)) continue;
                    if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("thumbs.db", StringComparison.OrdinalIgnoreCase)) continue;

                    folderItems.Add(new GroupItemModel
                    {
                        TargetPath = file,
                        DisplayName = Win32Interop.GetCleanDisplayName(file)
                    });
                }
            }
            catch { }
        }

        private IEnumerable<GroupItemModel> ApplySort(IEnumerable<GroupItemModel> source)
        {
            GroupSortField field = model.SortField;
            if (model.Kind == GroupKind.LinkedFolder && field == GroupSortField.Manual)
            {
                field = GroupSortField.Name;
            }

            if (field == GroupSortField.Manual) return source;

            IOrderedEnumerable<GroupItemModel> ordered;
            switch (field)
            {
                case GroupSortField.Type:
                    ordered = model.SortDescending
                        ? source.OrderByDescending(it => SafeIsDir(it.TargetPath) ? 0 : 1)
                            .ThenByDescending(it => Win32Interop.SafeGetExtension(it.TargetPath), StringComparer.OrdinalIgnoreCase)
                            .ThenBy(it => it.DisplayName ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                        : source.OrderBy(it => SafeIsDir(it.TargetPath) ? 0 : 1)
                            .ThenBy(it => Win32Interop.SafeGetExtension(it.TargetPath), StringComparer.OrdinalIgnoreCase)
                            .ThenBy(it => it.DisplayName ?? string.Empty, StringComparer.OrdinalIgnoreCase);
                    return ordered;

                case GroupSortField.DateModified:
                    ordered = model.SortDescending
                        ? source.OrderByDescending(it => GetSafeWriteTime(it.TargetPath))
                        : source.OrderBy(it => GetSafeWriteTime(it.TargetPath));
                    return ordered;

                case GroupSortField.Size:
                    ordered = model.SortDescending
                        ? source.OrderByDescending(it => GetSafeSize(it.TargetPath))
                        : source.OrderBy(it => GetSafeSize(it.TargetPath));
                    return ordered;

                case GroupSortField.Name:
                default:
                    ordered = model.SortDescending
                        ? source.OrderByDescending(it => SafeIsDir(it.TargetPath) ? 0 : 1)
                            .ThenByDescending(it => it.DisplayName ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                        : source.OrderBy(it => SafeIsDir(it.TargetPath) ? 0 : 1)
                            .ThenBy(it => it.DisplayName ?? string.Empty, StringComparer.OrdinalIgnoreCase);
                    return ordered;
            }
        }

        private bool SafeIsDir(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || Win32Interop.IsShellClsidPath(path)) return false;
            try { return Directory.Exists(path); } catch { return false; }
        }

        private DateTime GetSafeWriteTime(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || Win32Interop.IsShellClsidPath(path)) return DateTime.MinValue;
            try
            {
                if (Directory.Exists(path)) return Directory.GetLastWriteTime(path);
                if (File.Exists(path)) return File.GetLastWriteTime(path);
            }
            catch { }
            return DateTime.MinValue;
        }

        private long GetSafeSize(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || Win32Interop.IsShellClsidPath(path)) return -1;
            try
            {
                if (File.Exists(path)) return new FileInfo(path).Length;
            }
            catch { }
            return -1;
        }

        private FrameworkElement CreateItemTile(GroupItemModel item, GroupViewMode viewMode, double fontSize, bool isDark)
        {
            double iconSize = 36;
            double tileWidth = 78;
            double tileHeight = 82;

            if (viewMode == GroupViewMode.LargeIcons)
            {
                iconSize = 48;
                tileWidth = 92;
                tileHeight = 96;
            }
            else if (viewMode == GroupViewMode.SmallIcons)
            {
                iconSize = 24;
                tileWidth = 68;
                tileHeight = 64;
            }

            Brush fgBrush = isDark ? Brushes.White : new SolidColorBrush(Color.FromRgb(22, 28, 38));
            Brush hoverBg = isDark ? new SolidColorBrush(Color.FromArgb(55, 255, 255, 255)) : new SolidColorBrush(Color.FromArgb(45, 37, 99, 235));
            Brush selBg = isDark ? new SolidColorBrush(Color.FromArgb(95, 59, 130, 246)) : new SolidColorBrush(Color.FromArgb(75, 37, 99, 235));

            var tile = new Border
            {
                Tag = item,
                CornerRadius = new CornerRadius(0),
                Padding = new Thickness(4),
                Margin = new Thickness(2),
                Background = (selectedItem != null && selectedItem.Id == item.Id) ? selBg : Brushes.Transparent,
                AllowDrop = true,
                ToolTip = BuildItemTooltip(item)
            };

            ImageSource iconSrc = ShellIconCache.GetIcon(item.TargetPath);
            var img = new Image
            {
                Source = iconSrc,
                Stretch = Stretch.Uniform
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);

            var lbl = new TextBlock
            {
                Text = string.IsNullOrEmpty(item.DisplayName) ? Win32Interop.GetCleanDisplayName(item.TargetPath) : item.DisplayName,
                Foreground = fgBrush,
                FontSize = fontSize,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            if (viewMode == GroupViewMode.CompactList)
            {
                tile.HorizontalAlignment = HorizontalAlignment.Stretch;
                tile.Margin = new Thickness(1, 1, 1, 1);
                tile.Padding = new Thickness(6, 4, 6, 4);

                var row = new DockPanel();
                img.Width = 20;
                img.Height = 20;
                img.Margin = new Thickness(0, 0, 8, 0);
                DockPanel.SetDock(img, Dock.Left);

                lbl.VerticalAlignment = VerticalAlignment.Center;
                lbl.TextWrapping = TextWrapping.NoWrap;

                row.Children.Add(img);
                row.Children.Add(lbl);
                tile.Child = row;
            }
            else
            {
                tile.Width = tileWidth;
                tile.Height = tileHeight;

                var stack = new StackPanel
                {
                    Orientation = Orientation.Vertical,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Top
                };

                img.Width = iconSize;
                img.Height = iconSize;
                img.Margin = new Thickness(0, 2, 0, 4);
                img.HorizontalAlignment = HorizontalAlignment.Center;

                lbl.TextAlignment = TextAlignment.Center;
                lbl.TextWrapping = TextWrapping.Wrap;
                lbl.MaxHeight = fontSize * 2.9;
                lbl.LineHeight = fontSize * 1.35;
                lbl.Width = tileWidth - 8;

                stack.Children.Add(img);
                stack.Children.Add(lbl);
                tile.Child = stack;
            }

            tile.MouseEnter += (s, e) =>
            {
                if (selectedItem == null || selectedItem.Id != item.Id)
                {
                    tile.Background = hoverBg;
                }
            };
            tile.MouseLeave += (s, e) =>
            {
                tile.Background = (selectedItem != null && selectedItem.Id == item.Id) ? selBg : Brushes.Transparent;
            };

            tile.MouseLeftButtonDown += (s, e) =>
            {
                selectedItem = item;
                itemDragStartPoint = e.GetPosition(this);
                UpdateTileSelectionVisuals(selBg);

                if (e.ClickCount == 2)
                {
                    ExecuteOpenItem(item);
                    e.Handled = true;
                }
            };

            tile.MouseMove += (s, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed && !isInternalDragging)
                {
                    Point cur = e.GetPosition(this);
                    if (Math.Abs(cur.X - itemDragStartPoint.X) > SystemParameters.MinimumHorizontalDragDistance ||
                        Math.Abs(cur.Y - itemDragStartPoint.Y) > SystemParameters.MinimumVerticalDragDistance)
                    {
                        StartItemDrag(tile, item);
                    }
                }
            };

            tile.MouseRightButtonUp += (s, e) =>
            {
                selectedItem = item;
                UpdateTileSelectionVisuals(selBg);
                ShowItemContextMenu(tile, item);
                e.Handled = true;
            };

            return tile;
        }

        private string BuildItemTooltip(GroupItemModel item)
        {
            string name = string.IsNullOrEmpty(item.DisplayName) ? Win32Interop.GetCleanDisplayName(item.TargetPath) : item.DisplayName;
            if (!Win32Interop.IsShellClsidPath(item.TargetPath) && Win32Interop.IsSafeLocalDirectoryPath(item.TargetPath))
            {
                try
                {
                    if (File.Exists(item.TargetPath))
                    {
                        var fi = new FileInfo(item.TargetPath);
                        return Loc.Tf("group.tooltip.file", name, item.TargetPath, Math.Max(1, fi.Length / 1024), fi.LastWriteTime);
                    }
                }
                catch { }
            }
            return Loc.Tf("group.tooltip.other", name, item.TargetPath ?? string.Empty);
        }

        private void UpdateTileSelectionVisuals(Brush selBg)
        {
            foreach (UIElement child in itemsHostPanel.Children)
            {
                var b = child as Border;
                if (b != null)
                {
                    var it = b.Tag as GroupItemModel;
                    b.Background = (it != null && selectedItem != null && it.Id == selectedItem.Id)
                        ? selBg
                        : Brushes.Transparent;
                }
            }
        }

        private void StartItemDrag(DependencyObject dragSource, GroupItemModel item)
        {
            if (config.LockLayout) return;
            if (isClosed || item == null || string.IsNullOrWhiteSpace(item.TargetPath)) return;

            isInternalDragging = true;
            pendingFolderRefreshAfterDrag = false;
            bool dragCancelled = false;
            QueryContinueDragEventHandler qHandler = (s, e) =>
            {
                if (e.EscapePressed)
                {
                    dragCancelled = true;
                    e.Action = DragAction.Cancel;
                    e.Handled = true;
                }
            };

            var uiElem = dragSource as UIElement;
            if (uiElem != null)
            {
                uiElem.QueryContinueDrag += qHandler;
            }

            MemoryStream dropEffectStream = null;
            try
            {
                if (host != null) host.BeginInternalItemDrag();

                var data = new DataObject();
                string token = host != null
                    ? host.RegisterInternalDragPayload(model.Id, item.Id, item.TargetPath)
                    : string.Empty;
                data.SetData(DragFormat, token);

                bool isStoredDesktopItem = (model.Kind == GroupKind.Virtual && ConfigManager.IsPathInDesktopStorage(item.TargetPath));
                bool isSystemShellItem = (model.Kind == GroupKind.Virtual && Win32Interop.IsShellClsidPath(item.TargetPath));
                bool isLinkedFolderItem = (model.Kind == GroupKind.LinkedFolder);

                if (isStoredDesktopItem)
                {
                    string userDesk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    string fileName = Win32Interop.SafeGetFileName(item.TargetPath);
                    if (!string.IsNullOrEmpty(fileName))
                    {
                        ConfigManager.SuppressDesktopWatcherPath(Path.Combine(userDesk, fileName), 10);
                    }
                }

                if ((isStoredDesktopItem || isLinkedFolderItem) && (File.Exists(item.TargetPath) || Directory.Exists(item.TargetPath)))
                {
                    data.SetFileDropList(new System.Collections.Specialized.StringCollection { item.TargetPath });
                    dropEffectStream = new MemoryStream(BitConverter.GetBytes((int)2));
                    data.SetData("Preferred DropEffect", dropEffectStream);
                }

                DragDropEffects resultEffect = DragDrop.DoDragDrop(dragSource, data, DragDropEffects.Move);

                if (isClosed) return;

                if (isStoredDesktopItem)
                {
                    string userDesk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    string fileName = Win32Interop.SafeGetFileName(item.TargetPath);
                    if (!string.IsNullOrEmpty(fileName))
                    {
                        ConfigManager.SuppressDesktopWatcherPath(Path.Combine(userDesk, fileName), 10);
                    }
                }

                if (!dragCancelled && (host == null || !host.WasInternalDropHandled()))
                {
                    Win32Interop.POINT dropPt;
                    Win32Interop.GetCursorPos(out dropPt);
                    bool overAnyGroup = host != null && host.IsScreenPointOverAnyGroup(dropPt);
                    if (!overAnyGroup)
                    {
                        bool droppedOnDesktopSurface = Win32Interop.IsPointOnDesktopArea(dropPt);
                        if (model.Kind == GroupKind.Virtual && (resultEffect != DragDropEffects.None || droppedOnDesktopSurface))
                        {
                            if (isSystemShellItem)
                            {
                                string clsid = Win32Interop.ExtractClsidFromShellPath(item.TargetPath);
                                bool wasFromDesktop = !string.IsNullOrEmpty(item.OriginalDesktopPath);
                                if (wasFromDesktop && (host == null || !host.IsSystemClsidReferencedElsewhere(clsid, model)))
                                {
                                    Win32Interop.SetSystemDesktopIconVisible(clsid, true);
                                }
                                model.Items.Remove(item);
                                RefreshItems();
                                if (host != null) host.SaveConfig();
                            }
                            else if (isStoredDesktopItem)
                            {
                                bool removeAllowed = false;
                                if (resultEffect == DragDropEffects.Move)
                                {
                                    for (int wait = 0; wait < 16; wait++)
                                    {
                                        if (!File.Exists(item.TargetPath) && !Directory.Exists(item.TargetPath)) break;
                                        System.Threading.Thread.Sleep(25);
                                    }
                                    if (!File.Exists(item.TargetPath) && !Directory.Exists(item.TargetPath))
                                    {
                                        ConfigManager.CleanupEmptyStorageBucketForFile(item.TargetPath);
                                        removeAllowed = true;
                                    }
                                }
                                else if (resultEffect == DragDropEffects.None && droppedOnDesktopSurface)
                                {
                                    if (File.Exists(item.TargetPath) || Directory.Exists(item.TargetPath))
                                    {
                                        string restored;
                                        removeAllowed = ConfigManager.RestoreFromStorageToDesktop(item.TargetPath, item.OriginalDesktopPath, out restored);
                                        if (!removeAllowed && host != null)
                                        {
                                            host.NotifyInfo(Loc.Tf("cfg.restore_failed", item.DisplayName ?? item.TargetPath));
                                        }
                                    }
                                    else
                                    {
                                        ConfigManager.CleanupEmptyStorageBucketForFile(item.TargetPath);
                                        removeAllowed = true;
                                    }
                                }

                                if (removeAllowed)
                                {
                                    model.Items.Remove(item);
                                    RefreshItems();
                                    if (host != null) host.SaveConfig();
                                }
                            }
                            else
                            {
                                model.Items.Remove(item);
                                RefreshItems();
                                if (host != null) host.SaveConfig();
                            }
                        }
                        else if (model.Kind == GroupKind.LinkedFolder)
                        {
                            RefreshItems();
                        }
                    }
                }
            }
            catch { }
            finally
            {
                if (dropEffectStream != null)
                {
                    try { dropEffectStream.Dispose(); } catch { }
                }
                if (uiElem != null)
                {
                    uiElem.QueryContinueDrag -= qHandler;
                }
                isInternalDragging = false;
                if (pendingFolderRefreshAfterDrag && !isClosed)
                {
                    pendingFolderRefreshAfterDrag = false;
                    RefreshItems();
                }
            }
        }

        private void ExecuteOpenItem(GroupItemModel item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.TargetPath)) return;

            if (model.Kind == GroupKind.LinkedFolder &&
                Win32Interop.IsSafeLocalDirectoryPath(item.TargetPath) &&
                Directory.Exists(item.TargetPath))
            {
                NavigateFolderInto(item.TargetPath);
                return;
            }

            try
            {
                Win32Interop.OpenItem(item.TargetPath, false);
            }
            catch (Exception ex)
            {
                MessageBox.Show(Loc.Tf("group.open_failed", ex.Message), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void NavigateFolderInto(string subfolderPath)
        {
            if (!Win32Interop.IsSafeLocalDirectoryPath(subfolderPath) || !Directory.Exists(subfolderPath)) return;
            folderNavStack.Push(currentFolderPath);
            currentFolderPath = subfolderPath;
            SetupLinkedFolderWatcher();
            UpdateHeaderTexts();
            RefreshItems();
        }

        private void NavigateFolderBack()
        {
            if (folderNavStack.Count == 0) return;
            currentFolderPath = folderNavStack.Pop();
            SetupLinkedFolderWatcher();
            UpdateHeaderTexts();
            RefreshItems();
        }

        private void SetupLinkedFolderWatcher()
        {
            StopLinkedFolderWatcher();
            if (isClosed || model.Kind != GroupKind.LinkedFolder ||
                !Win32Interop.IsSafeLocalDirectoryPath(currentFolderPath) ||
                !Directory.Exists(currentFolderPath))
            {
                return;
            }

            try
            {
                folderWatcher = new FileSystemWatcher(currentFolderPath);
                folderWatcher.IncludeSubdirectories = false;
                folderWatcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size;
                FileSystemEventHandler onChanged = (s, e) => ScheduleLinkedFolderRefresh();
                RenamedEventHandler onRenamed = (s, e) => ScheduleLinkedFolderRefresh();
                folderWatcher.Created += onChanged;
                folderWatcher.Deleted += onChanged;
                folderWatcher.Changed += onChanged;
                folderWatcher.Renamed += onRenamed;
                folderWatcher.Error += (s, e) =>
                {
                    if (!isClosed && !Dispatcher.HasShutdownStarted)
                    {
                        Dispatcher.BeginInvoke((Action)(() =>
                        {
                            if (!isClosed) StopLinkedFolderWatcher();
                        }));
                    }
                };
                folderWatcher.EnableRaisingEvents = true;
            }
            catch
            {
                folderWatcher = null;
            }
        }

        private void StopLinkedFolderWatcher()
        {
            if (folderWatcher != null)
            {
                try
                {
                    folderWatcher.EnableRaisingEvents = false;
                    folderWatcher.Dispose();
                }
                catch { }
                folderWatcher = null;
            }
        }

        private void ScheduleLinkedFolderRefresh()
        {
            if (isClosed || Dispatcher.HasShutdownStarted) return;
            Dispatcher.BeginInvoke((Action)(() =>
            {
                if (isClosed || Dispatcher.HasShutdownStarted) return;
                folderRefreshDebounce.Stop();
                folderRefreshDebounce.Start();
            }));
        }

        #region Header Drag & Snapping & Roll-Up

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                headerBorder.Cursor = null;
                ToggleRollUp();
                e.Handled = true;
                return;
            }

            if (config.LockLayout) return;
            if (PresentationSource.FromVisual(this) == null) return;

            isDraggingWindow = true;
            headerBorder.Cursor = Cursors.SizeAll;
            dragStartScreen = PointToScreen(e.GetPosition(this));
            dragStartWindowRect = new Rect(Left, Top, Width, Height);
            headerBorder.CaptureMouse();
            e.Handled = true;
        }

        private void Header_MouseMove(object sender, MouseEventArgs e)
        {
            if (!isDraggingWindow) return;

            PresentationSource src = PresentationSource.FromVisual(this);
            if (src == null || src.CompositionTarget == null)
            {
                isDraggingWindow = false;
                headerBorder.Cursor = null;
                if (headerBorder.IsMouseCaptured) headerBorder.ReleaseMouseCapture();
                return;
            }

            Point curScreen = PointToScreen(e.GetPosition(this));
            double dpiX = src.CompositionTarget.TransformToDevice.M11;
            double dpiY = src.CompositionTarget.TransformToDevice.M22;

            double dx = (curScreen.X - dragStartScreen.X) / dpiX;
            double dy = (curScreen.Y - dragStartScreen.Y) / dpiY;

            double newLeft = dragStartWindowRect.Left + dx;
            double newTop = dragStartWindowRect.Top + dy;

            if (config.SnapToGrid && config.GridSize > 1)
            {
                newLeft = Math.Round(newLeft / config.GridSize) * config.GridSize;
                newTop = Math.Round(newTop / config.GridSize) * config.GridSize;
            }

            if (config.SnapToGroups && host != null)
            {
                Point snapped = host.SnapGroupPosition(this, new Rect(newLeft, newTop, Width, Height));
                newLeft = snapped.X;
                newTop = snapped.Y;
            }

            Left = newLeft;
            Top = newTop;
        }

        private void Header_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            headerBorder.Cursor = null;
            if (!isDraggingWindow) return;
            isDraggingWindow = false;
            if (headerBorder.IsMouseCaptured) headerBorder.ReleaseMouseCapture();
            if (host != null && !isPreviewMode) host.SaveConfig();
        }

        public void ToggleRollUp()
        {
            isHoverExpanded = false;
            model.IsRolledUp = !model.IsRolledUp;
            if (model.IsRolledUp)
            {
                if (Height > HeaderHeight + 20)
                {
                    model.ExpandedHeight = Height;
                }
            }
            SyncBoundsFromModel();
            UpdateHeaderTexts();
            if (IsLoaded && !isPreviewMode)
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                Win32Interop.SetBlurBehind(hwnd, config.EnableBlur);
            }
            if (host != null && !isPreviewMode) host.SaveConfig();
        }

        private void OnWindowMouseEnter(object sender, MouseEventArgs e)
        {
            hoverCollapseTimer.Stop();
            if (model.IsRolledUp && config.EnableHoverUnroll && !isHoverExpanded && !isPreviewMode)
            {
                isHoverExpanded = true;
                UpdateResizeChrome();
                isApplyingProgrammaticBounds = true;
                try
                {
                    Height = Math.Max(160, model.ExpandedHeight);
                }
                finally
                {
                    isApplyingProgrammaticBounds = false;
                }
                if (IsLoaded)
                {
                    IntPtr hwnd = new WindowInteropHelper(this).Handle;
                    Win32Interop.SetBlurBehind(hwnd, config.EnableBlur);
                }
            }
        }

        private void OnWindowMouseLeave(object sender, MouseEventArgs e)
        {
            if (isHoverExpanded && !isContextMenuOpen && !isInternalDragging)
            {
                hoverCollapseTimer.Stop();
                hoverCollapseTimer.Start();
            }
        }

        private void HoverCollapseTimer_Tick(object sender, EventArgs e)
        {
            hoverCollapseTimer.Stop();
            if (isClosed) return;
            if (isHoverExpanded && !IsMouseOver && !isContextMenuOpen && !isInternalDragging)
            {
                isHoverExpanded = false;
                UpdateResizeChrome();
                isApplyingProgrammaticBounds = true;
                try
                {
                    Height = HeaderHeight;
                }
                finally
                {
                    isApplyingProgrammaticBounds = false;
                }
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                Win32Interop.SetBlurBehind(hwnd, config.EnableBlur);
                Win32Interop.SendToDesktopBottom(hwnd);
            }
        }

        #endregion

        #region Drag & Drop

        private void HideDropIndicators()
        {
            if (dropOverlayBorder != null) dropOverlayBorder.Visibility = Visibility.Collapsed;
            if (insertIndicatorCanvas != null) insertIndicatorCanvas.Visibility = Visibility.Collapsed;
        }

        private void Content_DragOver(object sender, DragEventArgs e)
        {
            if (config.LockLayout)
            {
                HideDropIndicators();
                e.Effects = DragDropEffects.None;
                e.Handled = true;
                return;
            }

            bool accepted = false;
            if (e.Data.GetDataPresent(DragFormat))
            {
                accepted = true;
                e.Effects = DragDropEffects.Move;
            }
            else if (e.Data.GetDataPresent(DataFormats.FileDrop) ||
                     (model.Kind == GroupKind.Virtual && e.Data.GetDataPresent("Shell IDList Array")))
            {
                accepted = true;
                DragDropEffects desired = (e.KeyStates & DragDropKeyStates.ShiftKey) == DragDropKeyStates.ShiftKey
                    ? DragDropEffects.Move
                    : DragDropEffects.Copy;
                if ((e.AllowedEffects & desired) == desired)
                {
                    e.Effects = desired;
                }
                else if ((e.AllowedEffects & DragDropEffects.Move) == DragDropEffects.Move)
                {
                    e.Effects = DragDropEffects.Move;
                }
                else
                {
                    e.Effects = DragDropEffects.Copy;
                }
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }

            if (accepted)
            {
                dropOverlayBorder.Visibility = Visibility.Visible;
                UpdateDropInsertIndicator(e.GetPosition(itemsHostPanel));
            }
            else
            {
                HideDropIndicators();
            }
            e.Handled = true;
        }

        private void Content_Drop(object sender, DragEventArgs e)
        {
            HideDropIndicators();
            e.Handled = true;
            if (config.LockLayout) return;

            Point panelDropPt = e.GetPosition(itemsHostPanel);
            int? insertIdx = model.Kind == GroupKind.Virtual && itemsHostPanel.Children.Count > 0
                ? (int?)ComputeDropInsertIndex(panelDropPt)
                : null;

            if (e.Data.GetDataPresent(DragFormat) && host != null)
            {
                string token = e.Data.GetData(DragFormat) as string;
                InternalDragPayload payload = host.ConsumeInternalDragPayload(token);
                if (payload != null)
                {
                    HandleInternalDrop(payload.SourceGroupId, payload.ItemId, payload.TargetPath, panelDropPt);
                    return;
                }
            }

            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (paths != null && paths.Length > 0)
                {
                    HandleExternalFileDrop(paths, (e.KeyStates & DragDropKeyStates.ShiftKey) == DragDropKeyStates.ShiftKey, insertIdx);
                    return;
                }
            }

            if (model.Kind == GroupKind.Virtual && e.Data.GetDataPresent("Shell IDList Array"))
            {
                using (var ms = e.Data.GetData("Shell IDList Array") as MemoryStream)
                {
                    if (ms != null)
                    {
                        List<string> shellPaths = Win32Interop.ExtractPathsFromShellIdList(ms);
                        if (shellPaths.Count > 0)
                        {
                            HandleExternalFileDrop(shellPaths.ToArray(), false, insertIdx);
                        }
                    }
                }
            }
        }

        private void HandleInternalDrop(string srcGroupId, string itemId, string targetPath, Point dropPoint)
        {
            if (host != null) host.MarkInternalDropHandled();

            if (model.Kind == GroupKind.Virtual)
            {
                int insertIdx = ComputeDropInsertIndex(dropPoint);
                if (string.Equals(srcGroupId, model.Id, StringComparison.OrdinalIgnoreCase))
                {
                    int oldIdx = model.Items.FindIndex(x => x.Id == itemId);
                    if (oldIdx >= 0)
                    {
                        GroupItemModel moving = model.Items[oldIdx];
                        model.Items.RemoveAt(oldIdx);
                        if (insertIdx > oldIdx) insertIdx--;
                        insertIdx = Math.Max(0, Math.Min(model.Items.Count, insertIdx));
                        model.Items.Insert(insertIdx, moving);
                        model.SortField = GroupSortField.Manual;
                        RefreshItems();
                        if (host != null) host.SaveConfig();
                    }
                }
                else if (host != null)
                {
                    GroupWindow srcWin = host.FindGroupWindow(srcGroupId);
                    if (srcWin != null && srcWin.Model.Kind == GroupKind.Virtual)
                    {
                        GroupItemModel moved = srcWin.RemoveItemById(itemId);
                        if (moved != null)
                        {
                            InsertVirtualPathIfMissing(moved.TargetPath, moved.DisplayName, moved.OriginalDesktopPath, insertIdx);
                            model.SortField = GroupSortField.Manual;
                            RefreshItems();
                            host.SaveConfig();
                        }
                    }
                    else
                    {
                        InsertVirtualPathIfMissing(targetPath, null, null, insertIdx);
                        model.SortField = GroupSortField.Manual;
                        RefreshItems();
                        host.SaveConfig();
                    }
                }
            }
            else if (model.Kind == GroupKind.LinkedFolder)
            {
                if (!string.Equals(srcGroupId, model.Id, StringComparison.OrdinalIgnoreCase))
                {
                    CopyOrMoveIntoLinkedFolder(new string[] { targetPath }, false);
                }
            }
        }

        private void UpdateDropInsertIndicator(Point panelDropPt)
        {
            if (model.Kind != GroupKind.Virtual || itemsHostPanel == null || itemsHostPanel.Children.Count == 0)
            {
                insertIndicatorCanvas.Visibility = Visibility.Collapsed;
                return;
            }

            Point p1Panel;
            Point p2Panel;
            ComputeDropInsertGeometry(panelDropPt, out p1Panel, out p2Panel);

            Point p1Content = itemsHostPanel.TranslatePoint(p1Panel, contentGrid);
            Point p2Content = itemsHostPanel.TranslatePoint(p2Panel, contentGrid);
            insertIndicatorLine.X1 = p1Content.X;
            insertIndicatorLine.Y1 = p1Content.Y;
            insertIndicatorLine.X2 = p2Content.X;
            insertIndicatorLine.Y2 = p2Content.Y;
            insertIndicatorCanvas.Visibility = Visibility.Visible;
        }

        private int ComputeDropInsertIndex(Point dropPoint)
        {
            Point unused1;
            Point unused2;
            return ComputeDropInsertGeometry(dropPoint, out unused1, out unused2);
        }

        private int ComputeDropInsertGeometry(Point dropPoint, out Point barStart, out Point barEnd)
        {
            barStart = new Point(0, 0);
            barEnd = new Point(0, 0);

            int childCount = itemsHostPanel.Children.Count;
            if (childCount == 0)
            {
                return model.Items.Count;
            }

            var visualBounds = new List<Rect>(childCount);
            var visualElems = new List<FrameworkElement>(childCount);
            for (int i = 0; i < childCount; i++)
            {
                var elem = itemsHostPanel.Children[i] as FrameworkElement;
                if (elem == null) continue;
                Point topLeft = elem.TranslatePoint(new Point(0, 0), itemsHostPanel);
                double w = elem.ActualWidth > 0 ? elem.ActualWidth : elem.DesiredSize.Width;
                double h = elem.ActualHeight > 0 ? elem.ActualHeight : elem.DesiredSize.Height;
                visualElems.Add(elem);
                visualBounds.Add(new Rect(topLeft, new Size(w, h)));
            }

            if (visualBounds.Count == 0)
            {
                return model.Items.Count;
            }

            int visualInsertSlot = visualBounds.Count;
            bool isCompact = (itemsHostPanel is StackPanel);

            if (isCompact)
            {
                bool found = false;
                for (int i = 0; i < visualBounds.Count; i++)
                {
                    Rect r = visualBounds[i];
                    double midY = r.Top + r.Height * 0.5;
                    if (dropPoint.Y < midY)
                    {
                        visualInsertSlot = i;
                        double barY = (i == 0)
                            ? Math.Max(1.0, r.Top - 1.0)
                            : (visualBounds[i - 1].Bottom + r.Top) * 0.5;
                        barStart = new Point(r.Left + 4.0, barY);
                        barEnd = new Point(r.Left + Math.Max(24.0, r.Width - 4.0), barY);
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    Rect last = visualBounds[visualBounds.Count - 1];
                    visualInsertSlot = visualBounds.Count;
                    double barY = last.Bottom + 1.0;
                    barStart = new Point(last.Left + 4.0, barY);
                    barEnd = new Point(last.Left + Math.Max(24.0, last.Width - 4.0), barY);
                }
            }
            else
            {
                var rows = new List<List<int>>();
                double currentRowTop = visualBounds[0].Top;
                var currentRow = new List<int> { 0 };
                for (int i = 1; i < visualBounds.Count; i++)
                {
                    if (Math.Abs(visualBounds[i].Top - currentRowTop) <= 8.0)
                    {
                        currentRow.Add(i);
                    }
                    else
                    {
                        rows.Add(currentRow);
                        currentRowTop = visualBounds[i].Top;
                        currentRow = new List<int> { i };
                    }
                }
                rows.Add(currentRow);

                List<int> targetRow = rows[rows.Count - 1];
                double bestRowDist = double.MaxValue;
                foreach (List<int> row in rows)
                {
                    double rowTop = double.MaxValue;
                    double rowBottom = double.MinValue;
                    foreach (int idx in row)
                    {
                        if (visualBounds[idx].Top < rowTop) rowTop = visualBounds[idx].Top;
                        if (visualBounds[idx].Bottom > rowBottom) rowBottom = visualBounds[idx].Bottom;
                    }
                    double rowCenterY = (rowTop + rowBottom) * 0.5;
                    double dist = (dropPoint.Y >= rowTop - 4.0 && dropPoint.Y <= rowBottom + 4.0)
                        ? 0.0
                        : Math.Abs(dropPoint.Y - rowCenterY);
                    if (dist < bestRowDist)
                    {
                        bestRowDist = dist;
                        targetRow = row;
                        if (dist == 0.0) break;
                    }
                }

                bool placedInRow = false;
                for (int k = 0; k < targetRow.Count; k++)
                {
                    int idx = targetRow[k];
                    Rect r = visualBounds[idx];
                    double centerX = r.Left + r.Width * 0.5;
                    if (dropPoint.X < centerX)
                    {
                        visualInsertSlot = idx;
                        double barX = (k == 0)
                            ? Math.Max(1.0, r.Left - 2.0)
                            : (visualBounds[targetRow[k - 1]].Right + r.Left) * 0.5;
                        barStart = new Point(barX, r.Top + 4.0);
                        barEnd = new Point(barX, r.Bottom - 4.0);
                        placedInRow = true;
                        break;
                    }
                }
                if (!placedInRow)
                {
                    int lastIdx = targetRow[targetRow.Count - 1];
                    Rect lastRect = visualBounds[lastIdx];
                    visualInsertSlot = lastIdx + 1;
                    double barX = lastRect.Right + 2.0;
                    barStart = new Point(barX, lastRect.Top + 4.0);
                    barEnd = new Point(barX, lastRect.Bottom - 4.0);
                }
            }

            if (visualInsertSlot <= 0)
            {
                var firstItem = visualElems[0].Tag as GroupItemModel;
                int firstModelIdx = firstItem != null ? model.Items.FindIndex(x => x.Id == firstItem.Id) : 0;
                return Math.Max(0, firstModelIdx);
            }
            if (visualInsertSlot >= visualElems.Count)
            {
                var lastItem = visualElems[visualElems.Count - 1].Tag as GroupItemModel;
                int lastModelIdx = lastItem != null ? model.Items.FindIndex(x => x.Id == lastItem.Id) : model.Items.Count - 1;
                return lastModelIdx >= 0 ? Math.Min(model.Items.Count, lastModelIdx + 1) : model.Items.Count;
            }

            var targetItem = visualElems[visualInsertSlot].Tag as GroupItemModel;
            int targetModelIdx = targetItem != null ? model.Items.FindIndex(x => x.Id == targetItem.Id) : -1;
            return targetModelIdx >= 0 ? targetModelIdx : model.Items.Count;
        }

        public GroupItemModel RemoveItemById(string itemId)
        {
            int idx = model.Items.FindIndex(x => x.Id == itemId);
            if (idx >= 0)
            {
                GroupItemModel item = model.Items[idx];
                model.Items.RemoveAt(idx);
                RefreshItems();
                return item;
            }
            return null;
        }

        public void AddVirtualPathIfMissing(string path, string customDisplayName, string originalDesktopPath)
        {
            InsertVirtualPathIfMissing(path, customDisplayName, originalDesktopPath, null);
        }

        public bool InsertVirtualPathIfMissing(string path, string customDisplayName, string originalDesktopPath, int? insertIndex)
        {
            if (string.IsNullOrWhiteSpace(path) || !Win32Interop.IsSafeLocalOrShellPath(path)) return false;
            if (model.Items.Any(x => string.Equals(x.TargetPath, path, StringComparison.OrdinalIgnoreCase))) return false;

            var newItem = new GroupItemModel
            {
                TargetPath = path,
                DisplayName = string.IsNullOrWhiteSpace(customDisplayName)
                    ? Win32Interop.GetCleanDisplayName(path)
                    : customDisplayName,
                OriginalDesktopPath = originalDesktopPath
            };

            if (insertIndex.HasValue)
            {
                int idx = Math.Max(0, Math.Min(model.Items.Count, insertIndex.Value));
                model.Items.Insert(idx, newItem);
            }
            else
            {
                model.Items.Add(newItem);
            }
            return true;
        }

        private void HandleExternalFileDrop(string[] paths, bool move)
        {
            HandleExternalFileDrop(paths, move, null);
        }

        private void HandleExternalFileDrop(string[] paths, bool move, int? insertIndex)
        {
            if (model.Kind == GroupKind.Virtual)
            {
                int? nextIdx = insertIndex;
                bool insertedAnyPositional = false;
                var deferredUnmovable = new List<KeyValuePair<string, string>>();
                foreach (string p in paths)
                {
                    if (!Win32Interop.IsSafeLocalOrShellPath(p))
                    {
                        if (host != null) host.NotifyInfo(Loc.Tf("cfg.unsafe_path_blocked", p ?? string.Empty));
                        continue;
                    }

                    bool added = false;
                    if (Win32Interop.IsShellClsidPath(p))
                    {
                        string clsid = Win32Interop.ExtractClsidFromShellPath(p);
                        bool wasVisible = Win32Interop.IsSystemDesktopIconVisible(clsid);
                        added = InsertVirtualPathIfMissing(p, Win32Interop.GetShellClsidDisplayName(p), wasVisible ? p : null, nextIdx);
                        if (wasVisible) Win32Interop.SetSystemDesktopIconVisible(clsid, false);
                    }
                    else if (ConfigManager.IsPathOnWindowsDesktop(p))
                    {
                        string errMsg;
                        string finalPath = ConfigManager.MoveFromDesktopToStorage(p, out errMsg);
                        bool moved = !string.Equals(finalPath, p, StringComparison.OrdinalIgnoreCase);
                        if (!moved)
                        {
                            if (!string.IsNullOrEmpty(errMsg))
                            {
                                deferredUnmovable.Add(new KeyValuePair<string, string>(p, errMsg));
                                continue;
                            }
                            if (!File.Exists(finalPath) && !Directory.Exists(finalPath))
                            {
                                continue;
                            }
                        }
                        added = InsertVirtualPathIfMissing(finalPath, Win32Interop.GetCleanDisplayName(p), moved ? p : null, nextIdx);
                    }
                    else
                    {
                        added = InsertVirtualPathIfMissing(p, null, null, nextIdx);
                    }

                    if (added && nextIdx.HasValue)
                    {
                        nextIdx = nextIdx.Value + 1;
                        insertedAnyPositional = true;
                    }
                }
                if (insertedAnyPositional)
                {
                    model.SortField = GroupSortField.Manual;
                }
                RefreshItems();
                if (host != null) host.SaveConfig();

                if (deferredUnmovable.Count > 0)
                {
                    Dispatcher.BeginInvoke((Action)(() =>
                    {
                        if (isClosed) return;
                        bool anyLinked = false;
                        foreach (KeyValuePair<string, string> entry in deferredUnmovable)
                        {
                            if (MessageBox.Show(
                                Loc.Tf("cfg.unmovable_desktop_confirm", entry.Value),
                                Loc.T("app.name"),
                                MessageBoxButton.YesNo,
                                MessageBoxImage.Question) == MessageBoxResult.Yes)
                            {
                                if (InsertVirtualPathIfMissing(entry.Key, Win32Interop.GetCleanDisplayName(entry.Key), null, null))
                                {
                                    anyLinked = true;
                                }
                            }
                        }
                        if (anyLinked && !isClosed)
                        {
                            RefreshItems();
                            if (host != null) host.SaveConfig();
                        }
                    }));
                }
            }
            else if (model.Kind == GroupKind.LinkedFolder)
            {
                CopyOrMoveIntoLinkedFolder(paths, move);
            }
        }

        private void CopyOrMoveIntoLinkedFolder(string[] paths, bool move)
        {
            if (!Win32Interop.IsSafeLocalDirectoryPath(currentFolderPath) || !Directory.Exists(currentFolderPath)) return;

            foreach (string src in paths)
            {
                if (!Win32Interop.IsSafeLocalDirectoryPath(src)) continue;
                try
                {
                    string name = Win32Interop.SafeGetFileName(src);
                    if (string.IsNullOrEmpty(name)) continue;
                    string dest = Path.Combine(currentFolderPath, name);
                    if (string.Equals(src, dest, StringComparison.OrdinalIgnoreCase)) continue;

                    bool shouldMove = move || ConfigManager.IsPathOnWindowsDesktop(src);

                    if (File.Exists(src))
                    {
                        if (shouldMove)
                        {
                            string srcRoot = Path.GetPathRoot(src);
                            string destRoot = Path.GetPathRoot(dest);
                            if (string.Equals(srcRoot, destRoot, StringComparison.OrdinalIgnoreCase)) File.Move(src, dest);
                            else Microsoft.VisualBasic.FileIO.FileSystem.MoveFile(src, dest, Microsoft.VisualBasic.FileIO.UIOption.AllDialogs);
                        }
                        else
                        {
                            File.Copy(src, dest, false);
                        }
                    }
                    else if (Directory.Exists(src))
                    {
                        if (Win32Interop.ContainsReparsePoint(src))
                        {
                            throw new IOException("Folder contains symbolic links or junctions.");
                        }

                        if (shouldMove)
                        {
                            string srcRoot = Path.GetPathRoot(src);
                            string destRoot = Path.GetPathRoot(dest);
                            if (string.Equals(srcRoot, destRoot, StringComparison.OrdinalIgnoreCase)) Directory.Move(src, dest);
                            else Microsoft.VisualBasic.FileIO.FileSystem.MoveDirectory(src, dest, Microsoft.VisualBasic.FileIO.UIOption.AllDialogs);
                        }
                        else
                        {
                            Microsoft.VisualBasic.FileIO.FileSystem.CopyDirectory(src, dest,
                                Microsoft.VisualBasic.FileIO.UIOption.AllDialogs);
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(Loc.Tf("group.file_op_failed", ex.Message), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            RefreshItems();
        }

        #endregion

        #region Context Menus

        private void Content_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            ShowGroupMenu(scrollViewer);
            e.Handled = true;
        }

        private void ShowSortMenu(UIElement target)
        {
            var menu = new ContextMenu();
            if (model.Kind == GroupKind.Virtual)
            {
                AddSortItem(menu, Loc.T("sort.manual"), GroupSortField.Manual);
            }
            AddSortItem(menu, Loc.T("sort.name"), GroupSortField.Name);
            AddSortItem(menu, Loc.T("sort.type"), GroupSortField.Type);
            AddSortItem(menu, Loc.T("sort.date"), GroupSortField.DateModified);
            AddSortItem(menu, Loc.T("sort.size"), GroupSortField.Size);
            menu.Items.Add(new Separator());
            var miDesc = new MenuItem
            {
                Header = Loc.T("sort.desc"),
                IsCheckable = true,
                IsChecked = model.SortDescending
            };
            miDesc.Click += (s, e) =>
            {
                model.SortDescending = !model.SortDescending;
                RefreshItems();
                if (host != null) host.SaveConfig();
            };
            menu.Items.Add(miDesc);

            OpenContextMenuSafe(menu, target);
        }

        private void AddSortItem(ContextMenu menu, string label, GroupSortField field)
        {
            var mi = new MenuItem
            {
                Header = label,
                IsCheckable = true,
                IsChecked = (model.SortField == field)
            };
            mi.Click += (s, e) =>
            {
                model.SortField = field;
                RefreshItems();
                if (host != null) host.SaveConfig();
            };
            menu.Items.Add(mi);
        }

        private void ShowGroupMenu(UIElement target)
        {
            var menu = new ContextMenu();

            var miAddFiles = new MenuItem { Header = Loc.T("gmenu.add_files"), IsEnabled = !config.LockLayout };
            miAddFiles.Click += (s, e) => PromptAddFiles();
            menu.Items.Add(miAddFiles);

            var miAddFolder = new MenuItem { Header = Loc.T("gmenu.add_folder"), IsEnabled = !config.LockLayout };
            miAddFolder.Click += (s, e) => PromptAddFolder();
            menu.Items.Add(miAddFolder);

            if (model.Kind == GroupKind.Virtual)
            {
                var miAddSys = new MenuItem { Header = Loc.T("gmenu.add_sys"), IsEnabled = !config.LockLayout };
                foreach (Win32Interop.SystemDesktopItemInfo sysInfo in Win32Interop.GetStandardSystemDesktopItems())
                {
                    Win32Interop.SystemDesktopItemInfo capturedSys = sysInfo;
                    string liveName = Win32Interop.GetShellClsidDisplayName(capturedSys.ShellPath);
                    string fallbackName = Loc.T(capturedSys.TitleKey);
                    string label = string.Equals(liveName, fallbackName, StringComparison.OrdinalIgnoreCase)
                        ? liveName
                        : string.Format("{0} ({1})", fallbackName, liveName);
                    var sub = new MenuItem { Header = label };
                    sub.Click += (s, e) =>
                    {
                        bool wasVisible = Win32Interop.IsSystemDesktopIconVisible(capturedSys.Clsid);
                        AddVirtualPathIfMissing(capturedSys.ShellPath, liveName, wasVisible ? capturedSys.ShellPath : null);
                        if (wasVisible) Win32Interop.SetSystemDesktopIconVisible(capturedSys.Clsid, false);
                        RefreshItems();
                        if (host != null) host.SaveConfig();
                    };
                    miAddSys.Items.Add(sub);
                }
                menu.Items.Add(miAddSys);
            }

            if (model.Kind == GroupKind.LinkedFolder)
            {
                var miOpenExplorer = new MenuItem { Header = Loc.T("gmenu.open_folder_explorer") };
                miOpenExplorer.Click += (s, e) =>
                {
                    if (Win32Interop.IsSafeLocalDirectoryPath(currentFolderPath) && Directory.Exists(currentFolderPath))
                    {
                        try { Win32Interop.OpenItem(currentFolderPath, false); } catch { }
                    }
                };
                menu.Items.Add(miOpenExplorer);
            }

            menu.Items.Add(new Separator());

            var miRename = new MenuItem { Header = Loc.T("gmenu.rename"), IsEnabled = !config.LockLayout };
            miRename.Click += (s, e) =>
            {
                string input = InputDialog.Show(Loc.T("gmenu.rename_title"), Loc.T("gmenu.rename_prompt"), model.Title, this);
                if (!string.IsNullOrWhiteSpace(input))
                {
                    model.Title = input.Trim();
                    UpdateHeaderTexts();
                    if (host != null) host.SaveConfig();
                }
            };
            menu.Items.Add(miRename);

            var miStyle = new MenuItem { Header = Loc.T("gmenu.style") };
            miStyle.Click += (s, e) =>
            {
                if (host != null) host.OpenGroupStyleDialog(this);
            };
            menu.Items.Add(miStyle);

            var miRoll = new MenuItem
            {
                Header = model.IsRolledUp ? Loc.T("gmenu.expand") : Loc.T("gmenu.rollup")
            };
            miRoll.Click += (s, e) => ToggleRollUp();
            menu.Items.Add(miRoll);

            var miLock = new MenuItem
            {
                Header = Loc.T("gmenu.lock"),
                IsCheckable = true,
                IsChecked = config.LockLayout
            };
            miLock.Click += (s, e) =>
            {
                if (host != null) host.SetLockLayout(!config.LockLayout);
            };
            menu.Items.Add(miLock);

            menu.Items.Add(new Separator());

            var miNewVirtual = new MenuItem { Header = Loc.T("gmenu.new_virtual") };
            miNewVirtual.Click += (s, e) => { if (host != null) host.CreateNewGroupInteractive(GroupKind.Virtual, null); };
            menu.Items.Add(miNewVirtual);

            var miNewLinkedFolder = new MenuItem { Header = Loc.T("gmenu.new_folder") };
            miNewLinkedFolder.Click += (s, e) => { if (host != null) host.CreateNewGroupInteractive(GroupKind.LinkedFolder, null); };
            menu.Items.Add(miNewLinkedFolder);

            menu.Items.Add(new Separator());

            var miDelete = new MenuItem { Header = Loc.T("gmenu.remove"), IsEnabled = !config.LockLayout };
            miDelete.Click += (s, e) =>
            {
                int storedCount = model.Kind == GroupKind.Virtual
                    ? model.Items.Count(it => ConfigManager.IsPathInDesktopStorage(it.TargetPath) || Win32Interop.IsShellClsidPath(it.TargetPath))
                    : 0;
                string msg;
                if (model.Kind == GroupKind.Virtual)
                {
                    msg = storedCount > 0
                        ? Loc.Tf("gmenu.remove_confirm_stored", model.Title, storedCount)
                        : Loc.Tf("gmenu.remove_confirm_virtual", model.Title);
                }
                else
                {
                    msg = Loc.Tf("gmenu.remove_confirm_folder", model.Title);
                }
                if (MessageBox.Show(msg, Loc.T("gmenu.remove_confirm_title"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    if (host != null) host.RemoveGroup(this);
                }
            };
            menu.Items.Add(miDelete);

            OpenContextMenuSafe(menu, target);
        }

        private void ShowItemContextMenu(UIElement target, GroupItemModel item)
        {
            var menu = new ContextMenu();
            bool isSystemShell = Win32Interop.IsShellClsidPath(item.TargetPath);

            var miOpen = new MenuItem { Header = Loc.T("imenu.open"), FontWeight = FontWeights.SemiBold };
            miOpen.Click += (s, e) => ExecuteOpenItem(item);
            menu.Items.Add(miOpen);

            if (isSystemShell)
            {
                string clsid = Win32Interop.ExtractClsidFromShellPath(item.TargetPath);
                if (string.Equals(clsid, "{645FF040-5081-101B-9F08-00AA002F954E}", StringComparison.OrdinalIgnoreCase))
                {
                    var miEmptyBin = new MenuItem { Header = Loc.T("imenu.empty_bin") };
                    miEmptyBin.Click += (s, e) =>
                    {
                        try { Win32Interop.SHEmptyRecycleBin(IntPtr.Zero, null, 0); } catch { }
                    };
                    menu.Items.Add(miEmptyBin);
                }

                menu.Items.Add(new Separator());
                var miRenameSys = new MenuItem { Header = Loc.T("imenu.rename"), IsEnabled = !config.LockLayout };
                miRenameSys.Click += (s, e) => RenameItem(item);
                menu.Items.Add(miRenameSys);

                menu.Items.Add(new Separator());
                bool wasFromDesktop = !string.IsNullOrEmpty(item.OriginalDesktopPath);
                var miRestoreSys = new MenuItem
                {
                    Header = wasFromDesktop ? Loc.T("imenu.remove_restore") : Loc.T("imenu.remove_keep"),
                    IsEnabled = !config.LockLayout
                };
                miRestoreSys.Click += (s, e) =>
                {
                    if (wasFromDesktop && (host == null || !host.IsSystemClsidReferencedElsewhere(clsid, model)))
                    {
                        Win32Interop.SetSystemDesktopIconVisible(clsid, true);
                    }
                    model.Items.Remove(item);
                    RefreshItems();
                    if (host != null) host.SaveConfig();
                };
                menu.Items.Add(miRestoreSys);

                OpenContextMenuSafe(menu, target);
                return;
            }

            if (Win32Interop.CanRunAsAdmin(item.TargetPath))
            {
                var miAdmin = new MenuItem { Header = Loc.T("imenu.run_admin") };
                miAdmin.Click += (s, e) =>
                {
                    try { Win32Interop.OpenItem(item.TargetPath, true); }
                    catch (Exception ex) { MessageBox.Show(Loc.Tf("imenu.run_admin_failed", ex.Message), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Warning); }
                };
                menu.Items.Add(miAdmin);
            }

            if (SafeIsDir(item.TargetPath))
            {
                var miOpenExt = new MenuItem { Header = Loc.T("imenu.open_in_explorer") };
                miOpenExt.Click += (s, e) =>
                {
                    try { Win32Interop.OpenItem(item.TargetPath, false); } catch { }
                };
                menu.Items.Add(miOpenExt);
            }
            else
            {
                var miLoc = new MenuItem { Header = Loc.T("imenu.open_location") };
                miLoc.Click += (s, e) =>
                {
                    try { Win32Interop.OpenFileLocation(item.TargetPath); } catch { }
                };
                menu.Items.Add(miLoc);
            }

            menu.Items.Add(new Separator());

            var miRename = new MenuItem { Header = Loc.T("imenu.rename"), IsEnabled = !config.LockLayout };
            miRename.Click += (s, e) => RenameItem(item);
            menu.Items.Add(miRename);

            var miCopyPath = new MenuItem { Header = Loc.T("imenu.copy_path") };
            miCopyPath.Click += (s, e) =>
            {
                try
                {
                    Clipboard.SetText(item.TargetPath ?? string.Empty);
                }
                catch
                {
                    if (host != null) host.NotifyInfo(Loc.T("group.copy_clipboard_failed"));
                }
            };
            menu.Items.Add(miCopyPath);

            var miProps = new MenuItem { Header = Loc.T("imenu.properties") };
            miProps.Click += (s, e) =>
            {
                try { Win32Interop.ShowFileProperties(item.TargetPath); } catch { }
            };
            menu.Items.Add(miProps);

            menu.Items.Add(new Separator());

            if (model.Kind == GroupKind.Virtual)
            {
                bool isFromDesktop = ConfigManager.IsPathInDesktopStorage(item.TargetPath);
                var miRemove = new MenuItem
                {
                    Header = isFromDesktop ? Loc.T("imenu.remove_restore") : Loc.T("imenu.remove_keep"),
                    IsEnabled = !config.LockLayout
                };
                miRemove.Click += (s, e) =>
                {
                    bool canRemove = true;
                    if (isFromDesktop)
                    {
                        string restored;
                        canRemove = ConfigManager.RestoreFromStorageToDesktop(item.TargetPath, item.OriginalDesktopPath, out restored);
                        if (!canRemove && host != null)
                        {
                            host.NotifyInfo(Loc.Tf("cfg.restore_failed", item.DisplayName ?? item.TargetPath));
                        }
                    }
                    if (canRemove)
                    {
                        model.Items.Remove(item);
                        RefreshItems();
                        if (host != null) host.SaveConfig();
                    }
                };
                menu.Items.Add(miRemove);
            }

            var miTrash = new MenuItem { Header = Loc.T("imenu.trash"), IsEnabled = !config.LockLayout };
            miTrash.Click += (s, e) =>
            {
                if (MessageBox.Show(
                    Loc.Tf("imenu.trash_confirm_msg", item.DisplayName, item.TargetPath),
                    Loc.T("imenu.trash_confirm_title"),
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning) == MessageBoxResult.Yes)
                {
                    try
                    {
                        bool wasStored = ConfigManager.IsPathInDesktopStorage(item.TargetPath);
                        Win32Interop.MoveToRecycleBin(item.TargetPath);
                        if (wasStored)
                        {
                            ConfigManager.CleanupEmptyStorageBucketForFile(item.TargetPath);
                        }
                        if (model.Kind == GroupKind.Virtual)
                        {
                            model.Items.Remove(item);
                            if (host != null) host.SaveConfig();
                        }
                        RefreshItems();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(Loc.Tf("imenu.trash_failed", ex.Message), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            };
            menu.Items.Add(miTrash);

            OpenContextMenuSafe(menu, target);
        }

        private void OpenContextMenuSafe(ContextMenu menu, UIElement target)
        {
            isContextMenuOpen = true;
            menu.Closed += (s, e) => { isContextMenuOpen = false; };
            menu.PlacementTarget = target;
            menu.IsOpen = true;
        }

        private static bool IsValidPureFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string t = name.Trim();
            if (t == "." || t == "..") return false;
            if (Path.IsPathRooted(t)) return false;
            if (t.IndexOf(Path.DirectorySeparatorChar) >= 0 || t.IndexOf(Path.AltDirectorySeparatorChar) >= 0) return false;
            char[] invalid = Path.GetInvalidFileNameChars();
            if (t.IndexOfAny(invalid) >= 0) return false;
            return true;
        }

        private void RenameItem(GroupItemModel item)
        {
            if (config.LockLayout) return;
            string currentName = string.IsNullOrEmpty(item.DisplayName)
                ? Win32Interop.GetCleanDisplayName(item.TargetPath)
                : item.DisplayName;

            if (model.Kind == GroupKind.Virtual)
            {
                string next = InputDialog.Show(Loc.T("rename.virtual_title"), Loc.T("rename.virtual_prompt"), currentName, this);
                if (!string.IsNullOrWhiteSpace(next))
                {
                    item.DisplayName = next.Trim();
                    RefreshItems();
                    if (host != null) host.SaveConfig();
                }
            }
            else
            {
                string rawFileName = Win32Interop.SafeGetFileName(item.TargetPath);
                string next = InputDialog.Show(Loc.T("rename.folder_title"), Loc.T("rename.folder_prompt"), rawFileName, this);
                if (next == null) return;
                string trimmedNext = next.Trim();
                if (string.Equals(trimmedNext, rawFileName, StringComparison.Ordinal)) return;

                if (!IsValidPureFileName(trimmedNext))
                {
                    MessageBox.Show(Loc.T("rename.invalid_name"), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                try
                {
                    string parent = Path.GetFullPath(Win32Interop.SafeGetDirectoryName(item.TargetPath));
                    if (string.IsNullOrEmpty(parent)) return;
                    string newPath = Path.GetFullPath(Path.Combine(parent, trimmedNext));
                    string newParent = Path.GetFullPath(Path.GetDirectoryName(newPath));
                    if (!string.Equals(parent, newParent, StringComparison.OrdinalIgnoreCase))
                    {
                        MessageBox.Show(Loc.T("rename.invalid_name"), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    if (Directory.Exists(item.TargetPath))
                    {
                        Directory.Move(item.TargetPath, newPath);
                    }
                    else if (File.Exists(item.TargetPath))
                    {
                        File.Move(item.TargetPath, newPath);
                    }
                    RefreshItems();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(Loc.Tf("rename.failed", ex.Message), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void PromptAddFiles()
        {
            if (config.LockLayout) return;
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = Loc.T("picker.files_title"),
                Multiselect = true,
                Filter = Loc.T("picker.files_filter"),
                DereferenceLinks = false,
                RestoreDirectory = true
            };
            if (dlg.ShowDialog() == true && dlg.FileNames.Length > 0)
            {
                HandleExternalFileDrop(dlg.FileNames, false);
            }
        }

        private void PromptAddFolder()
        {
            if (config.LockLayout) return;
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = Loc.T("picker.folder_desc");
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
                {
                    HandleExternalFileDrop(new string[] { dlg.SelectedPath }, false);
                }
            }
        }

        #endregion
    }

    public interface IGroupHost
    {
        void SaveConfig();
        GroupWindow FindGroupWindow(string groupId);
        Point SnapGroupPosition(GroupWindow moving, Rect candidateRect);
        void OpenGroupStyleDialog(GroupWindow groupWindow);
        void CreateNewGroupInteractive(GroupKind kind, Rect? customBounds);
        void RemoveGroup(GroupWindow groupWindow);
        void SetLockLayout(bool locked);
        void NotifyInfo(string message);
        void BeginInternalItemDrag();
        void MarkInternalDropHandled();
        bool WasInternalDropHandled();
        bool IsScreenPointOverAnyGroup(Win32Interop.POINT screenPtPx);
        bool IsSystemClsidReferencedElsewhere(string clsid, GroupModel excludingGroup);
        string RegisterInternalDragPayload(string sourceGroupId, string itemId, string targetPath);
        InternalDragPayload ConsumeInternalDragPayload(string token);
    }
}
