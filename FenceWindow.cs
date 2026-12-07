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
        public string SourceFenceId { get; set; }
        public string ItemId { get; set; }
        public string TargetPath { get; set; }
    }

    public class FenceWindow : Window
    {
        private const double HeaderHeight = 36.0;
        private const string DragFormat = "DeskCategory.DragItemToken";

        private readonly FenceModel model;
        private readonly AppConfig config;
        private readonly IFenceHost host;

        private Border rootBorder;
        private Border headerBorder;
        private Button btnBack;
        private TextBlock lblTitle;
        private TextBlock lblCount;
        private Border portalBadge;
        private TextBlock lblPortalBadge;
        private Button btnSearchToggle;
        private Button btnSort;
        private Button btnRollup;
        private Button btnMenu;

        private Border searchBarContainer;
        private TextBox txtInlineSearch;
        private Button btnClearSearch;

        private ScrollViewer scrollViewer;
        private Panel itemsHostPanel;
        private TextBlock lblEmptyHint;
        private Border dropOverlayBorder;

        private volatile bool isClosed = false;
        private bool isApplyingProgrammaticBounds = false;
        private bool isHoverExpanded = false;
        private bool isDraggingWindow = false;
        private bool isContextMenuOpen = false;
        private bool isInternalDragging = false;
        private bool pendingPortalRefreshAfterDrag = false;
        private Point dragStartScreen;
        private Rect dragStartWindowRect;
        private Point itemDragStartPoint;
        private FenceItemModel selectedItem;

        private readonly Stack<string> portalNavStack = new Stack<string>();
        private string currentPortalPath;
        private FileSystemWatcher portalWatcher;
        private DispatcherTimer portalRefreshDebounce;
        private List<FenceItemModel> portalItems = new List<FenceItemModel>();

        private DispatcherTimer hoverCollapseTimer;
        private DispatcherTimer boundsSaveDebounce;
        private bool isPreviewMode = false;

        public FenceModel Model { get { return model; } }

        public FenceWindow(FenceModel model, AppConfig config, IFenceHost host, bool isPreviewMode)
        {
            this.model = model;
            this.config = config;
            this.host = host;
            this.isPreviewMode = isPreviewMode;
            this.currentPortalPath = model.PortalPath;

            hoverCollapseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            hoverCollapseTimer.Tick += HoverCollapseTimer_Tick;

            boundsSaveDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            boundsSaveDebounce.Tick += (s, e) =>
            {
                boundsSaveDebounce.Stop();
                if (!isClosed && host != null && !isPreviewMode) host.SaveConfig();
            };

            portalRefreshDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            portalRefreshDebounce.Tick += (s, e) =>
            {
                portalRefreshDebounce.Stop();
                if (isClosed) return;
                if (isInternalDragging)
                {
                    pendingPortalRefreshAfterDrag = true;
                    return;
                }
                RefreshItems();
            };

            InitializeWindowChrome();
            BuildVisualTree();
            ApplyThemeAndStyle();
            SyncBoundsFromModel();

            if (model.Kind == FenceKind.FolderPortal)
            {
                SetupPortalWatcher();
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
                var chrome = new WindowChrome
                {
                    CaptionHeight = 0,
                    GlassFrameThickness = new Thickness(-1),
                    ResizeBorderThickness = new Thickness(6),
                    CornerRadius = new CornerRadius(0)
                };
                WindowChrome.SetWindowChrome(this, chrome);
            }

            SourceInitialized += OnSourceInitialized;
            LocationChanged += OnBoundsChanged;
            SizeChanged += OnBoundsChanged;
            MouseEnter += OnWindowMouseEnter;
            MouseLeave += OnWindowMouseLeave;
            LostMouseCapture += (s, e) => { isDraggingWindow = false; };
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
            if (portalRefreshDebounce != null) portalRefreshDebounce.Stop();
            StopPortalWatcher();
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
                Padding = new Thickness(8, 0, 6, 0),
                Cursor = Cursors.SizeAll
            };
            headerBorder.MouseLeftButtonDown += Header_MouseLeftButtonDown;
            headerBorder.MouseLeftButtonUp += Header_MouseLeftButtonUp;
            headerBorder.MouseMove += Header_MouseMove;
            headerBorder.MouseRightButtonUp += (s, e) =>
            {
                ShowFenceMenu(headerBorder);
                e.Handled = true;
            };

            var headerDock = new DockPanel { LastChildFill = true };

            var btnPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(btnPanel, Dock.Right);

            btnSearchToggle = CreateHeaderButton(CreateHollowSearchIcon(Brushes.White), Loc.T("fence.tip.search"));
            btnSearchToggle.Click += (s, e) =>
            {
                model.ShowInlineSearch = !model.ShowInlineSearch;
                UpdateSearchBarVisibility();
                if (host != null && !isPreviewMode) host.SaveConfig();
            };

            btnSort = CreateHeaderButton("⇅", Loc.T("fence.tip.sort"));
            btnSort.Click += (s, e) => ShowSortMenu(btnSort);

            btnRollup = CreateHeaderButton(model.IsRolledUp ? "▾" : "▴", Loc.T("fence.tip.rollup"));
            btnRollup.Click += (s, e) => ToggleRollUp();

            btnMenu = CreateHeaderButton("⋯", Loc.T("fence.tip.menu"));
            btnMenu.Click += (s, e) => ShowFenceMenu(btnMenu);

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

            btnBack = CreateHeaderButton("←", Loc.T("fence.tip.back"));
            btnBack.Visibility = Visibility.Collapsed;
            btnBack.Margin = new Thickness(0, 0, 4, 0);
            btnBack.Click += (s, e) => NavigatePortalBack();

            portalBadge = new Border
            {
                CornerRadius = new CornerRadius(0),
                Padding = new Thickness(5, 1, 5, 1),
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)),
                Visibility = Visibility.Collapsed
            };
            lblPortalBadge = new TextBlock
            {
                Text = Loc.T("fence.portal_badge"),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White
            };
            portalBadge.Child = lblPortalBadge;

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
            leftHeaderPanel.Children.Add(portalBadge);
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
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand
            };
            btnClearSearch.Click += (s, e) => { txtInlineSearch.Text = string.Empty; };
            Grid.SetColumn(btnClearSearch, 1);

            searchGrid.Children.Add(txtInlineSearch);
            searchGrid.Children.Add(btnClearSearch);
            searchBarContainer.Child = searchGrid;
            Grid.SetRow(searchBarContainer, 1);
            mainGrid.Children.Add(searchBarContainer);

            var contentGrid = new Grid
            {
                AllowDrop = true,
                Background = Brushes.Transparent
            };
            contentGrid.DragEnter += Content_DragOver;
            contentGrid.DragOver += Content_DragOver;
            contentGrid.DragLeave += (s, e) => dropOverlayBorder.Visibility = Visibility.Collapsed;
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
                Text = Loc.T("fence.empty.virtual"),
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

            contentGrid.Children.Add(scrollViewer);
            contentGrid.Children.Add(lblEmptyHint);
            contentGrid.Children.Add(dropOverlayBorder);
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
                Cursor = Cursors.Hand,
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

        public void RefreshLocalizedTexts()
        {
            btnSearchToggle.ToolTip = Loc.T("fence.tip.search");
            btnSort.ToolTip = Loc.T("fence.tip.sort");
            btnRollup.ToolTip = Loc.T("fence.tip.rollup");
            btnMenu.ToolTip = Loc.T("fence.tip.menu");
            btnBack.ToolTip = Loc.T("fence.tip.back");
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
            lblTitle.Foreground = hdrFg;
            lblCount.Foreground = hdrFg;
            lblPortalBadge.Foreground = hdrFg;
            portalBadge.Background = new SolidColorBrush(isDarkHeader ? Color.FromArgb(80, 255, 255, 255) : Color.FromArgb(40, 0, 0, 0));
            btnBack.Foreground = hdrFg;
            btnSort.Foreground = hdrFg;
            btnRollup.Foreground = hdrFg;
            btnMenu.Foreground = hdrFg;
            btnSearchToggle.Content = CreateHollowSearchIcon(hdrFg);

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
            if (model.Kind == FenceKind.FolderPortal)
            {
                portalBadge.Visibility = Visibility.Visible;
                btnBack.Visibility = portalNavStack.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                if (portalNavStack.Count > 0 && !string.IsNullOrEmpty(currentPortalPath))
                {
                    string subName = Win32Interop.SafeGetFileName(currentPortalPath);
                    lblPortalBadge.Text = "📁 " + subName;
                }
                else
                {
                    lblPortalBadge.Text = Loc.T("fence.portal_badge");
                }
            }
            else
            {
                portalBadge.Visibility = Visibility.Collapsed;
                btnBack.Visibility = Visibility.Collapsed;
            }

            lblTitle.Text = model.Title;
            btnRollup.Content = model.IsRolledUp ? "▾" : "▴";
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

        public void SyncBoundsFromModel()
        {
            isApplyingProgrammaticBounds = true;
            try
            {
                Left = model.Left;
                Top = model.Top;
                Width = Math.Max(200, model.Width);
                if (model.IsRolledUp)
                {
                    ResizeMode = ResizeMode.NoResize;
                    Height = HeaderHeight;
                }
                else
                {
                    ResizeMode = config.LockLayout ? ResizeMode.NoResize : ResizeMode.CanResize;
                    Height = Math.Max(140, model.ExpandedHeight > 0 ? model.ExpandedHeight : model.Height);
                }
            }
            finally
            {
                isApplyingProgrammaticBounds = false;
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
            if (model.IsRolledUp)
            {
                ResizeMode = ResizeMode.NoResize;
            }
            else
            {
                ResizeMode = config.LockLayout ? ResizeMode.NoResize : ResizeMode.CanResize;
            }
            headerBorder.Cursor = config.LockLayout ? Cursors.Arrow : Cursors.SizeAll;
        }

        private FenceViewMode GetEffectiveViewMode()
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

        public List<FenceItemModel> GetCurrentItemsSnapshot()
        {
            if (model.Kind == FenceKind.FolderPortal)
            {
                return new List<FenceItemModel>(portalItems);
            }
            return new List<FenceItemModel>(model.Items);
        }

        public void RefreshItems()
        {
            if (isClosed) return;

            if (model.Kind == FenceKind.FolderPortal)
            {
                LoadPortalDirectoryItems();
            }

            List<FenceItemModel> source = (model.Kind == FenceKind.FolderPortal) ? portalItems : model.Items;
            string search = txtInlineSearch != null ? txtInlineSearch.Text.Trim() : string.Empty;

            IEnumerable<FenceItemModel> query = source;
            if (!string.IsNullOrEmpty(search))
            {
                query = query.Where(it =>
                    (!string.IsNullOrEmpty(it.DisplayName) && it.DisplayName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(it.TargetPath) && it.TargetPath.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0));
            }

            query = ApplySort(query);
            List<FenceItemModel> finalItems = query.ToList();

            lblCount.Text = string.Format("({0})", source.Count);

            FenceViewMode viewMode = GetEffectiveViewMode();
            double fontSize = GetEffectiveFontSize();
            bool isDark = IsBodyCurrentlyDark();

            bool isCompact = (viewMode == FenceViewMode.CompactList);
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

            if (model.Kind == FenceKind.FolderPortal &&
                (!Win32Interop.IsSafeLocalDirectoryPath(currentPortalPath) || !Directory.Exists(currentPortalPath)))
            {
                lblEmptyHint.Text = Loc.Tf("fence.portal_missing", currentPortalPath ?? string.Empty);
                lblEmptyHint.Visibility = Visibility.Visible;
                return;
            }

            if (finalItems.Count == 0)
            {
                if (!string.IsNullOrEmpty(search))
                {
                    lblEmptyHint.Text = Loc.T("fence.empty.search");
                }
                else
                {
                    lblEmptyHint.Text = model.Kind == FenceKind.FolderPortal
                        ? Loc.T("fence.empty.portal")
                        : Loc.T("fence.empty.virtual");
                }
                lblEmptyHint.Visibility = Visibility.Visible;
                return;
            }

            lblEmptyHint.Visibility = Visibility.Collapsed;

            foreach (FenceItemModel item in finalItems)
            {
                FrameworkElement tile = CreateItemTile(item, viewMode, fontSize, isDark);
                itemsHostPanel.Children.Add(tile);
            }
        }

        private void LoadPortalDirectoryItems()
        {
            portalItems.Clear();
            if (!Win32Interop.IsSafeLocalDirectoryPath(currentPortalPath) || !Directory.Exists(currentPortalPath)) return;

            try
            {
                foreach (string dir in Directory.EnumerateDirectories(currentPortalPath))
                {
                    string name = Win32Interop.SafeGetFileName(dir);
                    if (string.IsNullOrEmpty(name)) continue;
                    portalItems.Add(new FenceItemModel
                    {
                        TargetPath = dir,
                        DisplayName = name
                    });
                }
            }
            catch { }

            try
            {
                foreach (string file in Directory.EnumerateFiles(currentPortalPath))
                {
                    string name = Win32Interop.SafeGetFileName(file);
                    if (string.IsNullOrEmpty(name)) continue;
                    if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("thumbs.db", StringComparison.OrdinalIgnoreCase)) continue;

                    portalItems.Add(new FenceItemModel
                    {
                        TargetPath = file,
                        DisplayName = Win32Interop.GetCleanDisplayName(file)
                    });
                }
            }
            catch { }
        }

        private IEnumerable<FenceItemModel> ApplySort(IEnumerable<FenceItemModel> source)
        {
            FenceSortField field = model.SortField;
            if (model.Kind == FenceKind.FolderPortal && field == FenceSortField.Manual)
            {
                field = FenceSortField.Name;
            }

            if (field == FenceSortField.Manual) return source;

            IOrderedEnumerable<FenceItemModel> ordered;
            switch (field)
            {
                case FenceSortField.Type:
                    ordered = model.SortDescending
                        ? source.OrderByDescending(it => SafeIsDir(it.TargetPath) ? 0 : 1)
                            .ThenByDescending(it => Win32Interop.SafeGetExtension(it.TargetPath), StringComparer.OrdinalIgnoreCase)
                            .ThenBy(it => it.DisplayName ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                        : source.OrderBy(it => SafeIsDir(it.TargetPath) ? 0 : 1)
                            .ThenBy(it => Win32Interop.SafeGetExtension(it.TargetPath), StringComparer.OrdinalIgnoreCase)
                            .ThenBy(it => it.DisplayName ?? string.Empty, StringComparer.OrdinalIgnoreCase);
                    return ordered;

                case FenceSortField.DateModified:
                    ordered = model.SortDescending
                        ? source.OrderByDescending(it => GetSafeWriteTime(it.TargetPath))
                        : source.OrderBy(it => GetSafeWriteTime(it.TargetPath));
                    return ordered;

                case FenceSortField.Size:
                    ordered = model.SortDescending
                        ? source.OrderByDescending(it => GetSafeSize(it.TargetPath))
                        : source.OrderBy(it => GetSafeSize(it.TargetPath));
                    return ordered;

                case FenceSortField.Name:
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

        private FrameworkElement CreateItemTile(FenceItemModel item, FenceViewMode viewMode, double fontSize, bool isDark)
        {
            double iconSize = 36;
            double tileWidth = 78;
            double tileHeight = 82;

            if (viewMode == FenceViewMode.LargeIcons)
            {
                iconSize = 48;
                tileWidth = 92;
                tileHeight = 96;
            }
            else if (viewMode == FenceViewMode.SmallIcons)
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
                Cursor = Cursors.Hand,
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

            if (viewMode == FenceViewMode.CompactList)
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

        private string BuildItemTooltip(FenceItemModel item)
        {
            string name = string.IsNullOrEmpty(item.DisplayName) ? Win32Interop.GetCleanDisplayName(item.TargetPath) : item.DisplayName;
            if (!Win32Interop.IsShellClsidPath(item.TargetPath) && Win32Interop.IsSafeLocalDirectoryPath(item.TargetPath))
            {
                try
                {
                    if (File.Exists(item.TargetPath))
                    {
                        var fi = new FileInfo(item.TargetPath);
                        return Loc.Tf("fence.tooltip.file", name, item.TargetPath, Math.Max(1, fi.Length / 1024), fi.LastWriteTime);
                    }
                }
                catch { }
            }
            return Loc.Tf("fence.tooltip.other", name, item.TargetPath ?? string.Empty);
        }

        private void UpdateTileSelectionVisuals(Brush selBg)
        {
            foreach (UIElement child in itemsHostPanel.Children)
            {
                var b = child as Border;
                if (b != null)
                {
                    var it = b.Tag as FenceItemModel;
                    b.Background = (it != null && selectedItem != null && it.Id == selectedItem.Id)
                        ? selBg
                        : Brushes.Transparent;
                }
            }
        }

        private void StartItemDrag(DependencyObject dragSource, FenceItemModel item)
        {
            if (isClosed || item == null || string.IsNullOrWhiteSpace(item.TargetPath)) return;

            isInternalDragging = true;
            pendingPortalRefreshAfterDrag = false;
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

                bool isStoredDesktopItem = (model.Kind == FenceKind.Virtual && ConfigManager.IsPathInDesktopStorage(item.TargetPath));
                bool isSystemShellItem = (model.Kind == FenceKind.Virtual && Win32Interop.IsShellClsidPath(item.TargetPath));
                bool isPortalItem = (model.Kind == FenceKind.FolderPortal);

                if (isStoredDesktopItem)
                {
                    string userDesk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    string fileName = Win32Interop.SafeGetFileName(item.TargetPath);
                    if (!string.IsNullOrEmpty(fileName))
                    {
                        ConfigManager.SuppressDesktopWatcherPath(Path.Combine(userDesk, fileName), 10);
                    }
                }

                if ((isStoredDesktopItem || isPortalItem) && (File.Exists(item.TargetPath) || Directory.Exists(item.TargetPath)))
                {
                    data.SetFileDropList(new System.Collections.Specialized.StringCollection { item.TargetPath });
                    dropEffectStream = new MemoryStream(BitConverter.GetBytes((int)2));
                    data.SetData("Preferred DropEffect", dropEffectStream);
                }

                DragDropEffects resultEffect = DragDrop.DoDragDrop(dragSource, data, DragDropEffects.Move);

                if (!dragCancelled && (host == null || !host.WasInternalDropHandled()))
                {
                    Win32Interop.POINT dropPt;
                    Win32Interop.GetCursorPos(out dropPt);
                    bool overAnyFence = host != null && host.IsScreenPointOverAnyFence(dropPt);
                    if (!overAnyFence)
                    {
                        bool droppedOnDesktopSurface = Win32Interop.IsPointOnBlankDesktop(dropPt);
                        if (model.Kind == FenceKind.Virtual && (resultEffect != DragDropEffects.None || droppedOnDesktopSurface))
                        {
                            if (isSystemShellItem)
                            {
                                string clsid = Win32Interop.ExtractClsidFromShellPath(item.TargetPath);
                                Win32Interop.SetSystemDesktopIconVisible(clsid, true);
                                model.Items.Remove(item);
                                RefreshItems();
                                if (host != null) host.SaveConfig();
                            }
                            else if (isStoredDesktopItem)
                            {
                                bool removeAllowed = false;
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
                        else if (model.Kind == FenceKind.FolderPortal)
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
                if (pendingPortalRefreshAfterDrag && !isClosed)
                {
                    pendingPortalRefreshAfterDrag = false;
                    RefreshItems();
                }
            }
        }

        private void ExecuteOpenItem(FenceItemModel item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.TargetPath)) return;

            if (model.Kind == FenceKind.FolderPortal &&
                Win32Interop.IsSafeLocalDirectoryPath(item.TargetPath) &&
                Directory.Exists(item.TargetPath))
            {
                NavigatePortalInto(item.TargetPath);
                return;
            }

            try
            {
                Win32Interop.OpenItem(item.TargetPath, false);
            }
            catch (Exception ex)
            {
                MessageBox.Show(Loc.Tf("fence.open_failed", ex.Message), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void NavigatePortalInto(string subfolderPath)
        {
            if (!Win32Interop.IsSafeLocalDirectoryPath(subfolderPath) || !Directory.Exists(subfolderPath)) return;
            portalNavStack.Push(currentPortalPath);
            currentPortalPath = subfolderPath;
            SetupPortalWatcher();
            UpdateHeaderTexts();
            RefreshItems();
        }

        private void NavigatePortalBack()
        {
            if (portalNavStack.Count == 0) return;
            currentPortalPath = portalNavStack.Pop();
            SetupPortalWatcher();
            UpdateHeaderTexts();
            RefreshItems();
        }

        private void SetupPortalWatcher()
        {
            StopPortalWatcher();
            if (isClosed || model.Kind != FenceKind.FolderPortal ||
                !Win32Interop.IsSafeLocalDirectoryPath(currentPortalPath) ||
                !Directory.Exists(currentPortalPath))
            {
                return;
            }

            try
            {
                portalWatcher = new FileSystemWatcher(currentPortalPath);
                portalWatcher.IncludeSubdirectories = false;
                portalWatcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size;
                FileSystemEventHandler onChanged = (s, e) => SchedulePortalRefresh();
                RenamedEventHandler onRenamed = (s, e) => SchedulePortalRefresh();
                portalWatcher.Created += onChanged;
                portalWatcher.Deleted += onChanged;
                portalWatcher.Changed += onChanged;
                portalWatcher.Renamed += onRenamed;
                portalWatcher.Error += (s, e) =>
                {
                    if (!isClosed && !Dispatcher.HasShutdownStarted)
                    {
                        Dispatcher.BeginInvoke((Action)(() =>
                        {
                            if (!isClosed) StopPortalWatcher();
                        }));
                    }
                };
                portalWatcher.EnableRaisingEvents = true;
            }
            catch
            {
                portalWatcher = null;
            }
        }

        private void StopPortalWatcher()
        {
            if (portalWatcher != null)
            {
                try
                {
                    portalWatcher.EnableRaisingEvents = false;
                    portalWatcher.Dispose();
                }
                catch { }
                portalWatcher = null;
            }
        }

        private void SchedulePortalRefresh()
        {
            if (isClosed || Dispatcher.HasShutdownStarted) return;
            Dispatcher.BeginInvoke((Action)(() =>
            {
                if (isClosed || Dispatcher.HasShutdownStarted) return;
                portalRefreshDebounce.Stop();
                portalRefreshDebounce.Start();
            }));
        }

        #region Header Drag & Snapping & Roll-Up

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                ToggleRollUp();
                e.Handled = true;
                return;
            }

            if (config.LockLayout) return;
            if (PresentationSource.FromVisual(this) == null) return;

            isDraggingWindow = true;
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

            if (config.SnapToFences && host != null)
            {
                Point snapped = host.SnapFencePosition(this, new Rect(newLeft, newTop, Width, Height));
                newLeft = snapped.X;
                newTop = snapped.Y;
            }

            Left = newLeft;
            Top = newTop;
        }

        private void Header_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!isDraggingWindow) return;
            isDraggingWindow = false;
            headerBorder.ReleaseMouseCapture();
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
            if (host != null && !isPreviewMode) host.SaveConfig();
        }

        private void OnWindowMouseEnter(object sender, MouseEventArgs e)
        {
            hoverCollapseTimer.Stop();
            if (model.IsRolledUp && config.EnableHoverUnroll && !isHoverExpanded && !isPreviewMode)
            {
                isHoverExpanded = true;
                isApplyingProgrammaticBounds = true;
                try
                {
                    Height = Math.Max(160, model.ExpandedHeight);
                }
                finally
                {
                    isApplyingProgrammaticBounds = false;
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
                Win32Interop.SendToDesktopBottom(hwnd);
            }
        }

        #endregion

        #region Drag & Drop

        private void Content_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DragFormat))
            {
                dropOverlayBorder.Visibility = Visibility.Visible;
                e.Effects = DragDropEffects.Move;
            }
            else if (e.Data.GetDataPresent(DataFormats.FileDrop) ||
                     (model.Kind == FenceKind.Virtual && e.Data.GetDataPresent("Shell IDList Array")))
            {
                dropOverlayBorder.Visibility = Visibility.Visible;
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
            e.Handled = true;
        }

        private void Content_Drop(object sender, DragEventArgs e)
        {
            dropOverlayBorder.Visibility = Visibility.Collapsed;
            e.Handled = true;

            if (e.Data.GetDataPresent(DragFormat) && host != null)
            {
                string token = e.Data.GetData(DragFormat) as string;
                InternalDragPayload payload = host.ConsumeInternalDragPayload(token);
                if (payload != null)
                {
                    HandleInternalDrop(payload.SourceFenceId, payload.ItemId, payload.TargetPath, e.GetPosition(itemsHostPanel));
                    return;
                }
            }

            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (paths != null && paths.Length > 0)
                {
                    HandleExternalFileDrop(paths, (e.KeyStates & DragDropKeyStates.ShiftKey) == DragDropKeyStates.ShiftKey);
                    return;
                }
            }

            if (model.Kind == FenceKind.Virtual && e.Data.GetDataPresent("Shell IDList Array"))
            {
                using (var ms = e.Data.GetData("Shell IDList Array") as MemoryStream)
                {
                    if (ms != null)
                    {
                        List<string> shellPaths = Win32Interop.ExtractPathsFromShellIdList(ms);
                        if (shellPaths.Count > 0)
                        {
                            HandleExternalFileDrop(shellPaths.ToArray(), false);
                        }
                    }
                }
            }
        }

        private void HandleInternalDrop(string srcFenceId, string itemId, string targetPath, Point dropPoint)
        {
            if (host != null) host.MarkInternalDropHandled();

            if (model.Kind == FenceKind.Virtual)
            {
                if (string.Equals(srcFenceId, model.Id, StringComparison.OrdinalIgnoreCase))
                {
                    int oldIdx = model.Items.FindIndex(x => x.Id == itemId);
                    if (oldIdx >= 0)
                    {
                        FenceItemModel moving = model.Items[oldIdx];
                        int insertIdx = ComputeDropInsertIndex(dropPoint);
                        model.Items.RemoveAt(oldIdx);
                        if (insertIdx > oldIdx) insertIdx--;
                        insertIdx = Math.Max(0, Math.Min(model.Items.Count, insertIdx));
                        model.Items.Insert(insertIdx, moving);
                        model.SortField = FenceSortField.Manual;
                        RefreshItems();
                        if (host != null) host.SaveConfig();
                    }
                }
                else if (host != null)
                {
                    FenceWindow srcWin = host.FindFenceWindow(srcFenceId);
                    if (srcWin != null && srcWin.Model.Kind == FenceKind.Virtual)
                    {
                        FenceItemModel moved = srcWin.RemoveItemById(itemId);
                        if (moved != null)
                        {
                            AddVirtualPathIfMissing(moved.TargetPath, moved.DisplayName, moved.OriginalDesktopPath);
                            RefreshItems();
                            host.SaveConfig();
                        }
                    }
                    else
                    {
                        AddVirtualPathIfMissing(targetPath, null, null);
                        RefreshItems();
                        host.SaveConfig();
                    }
                }
            }
            else if (model.Kind == FenceKind.FolderPortal)
            {
                if (!string.Equals(srcFenceId, model.Id, StringComparison.OrdinalIgnoreCase))
                {
                    CopyOrMoveIntoPortal(new string[] { targetPath }, false);
                }
            }
        }

        private int ComputeDropInsertIndex(Point dropPoint)
        {
            for (int i = 0; i < itemsHostPanel.Children.Count; i++)
            {
                var elem = itemsHostPanel.Children[i] as FrameworkElement;
                if (elem == null) continue;
                Point topLeft = elem.TranslatePoint(new Point(0, 0), itemsHostPanel);
                Rect bounds = new Rect(topLeft, new Size(elem.ActualWidth, elem.ActualHeight));
                if (bounds.Contains(dropPoint))
                {
                    return i;
                }
            }
            return model.Items.Count;
        }

        public FenceItemModel RemoveItemById(string itemId)
        {
            int idx = model.Items.FindIndex(x => x.Id == itemId);
            if (idx >= 0)
            {
                FenceItemModel item = model.Items[idx];
                model.Items.RemoveAt(idx);
                RefreshItems();
                return item;
            }
            return null;
        }

        public void AddVirtualPathIfMissing(string path, string customDisplayName, string originalDesktopPath)
        {
            if (string.IsNullOrWhiteSpace(path) || !Win32Interop.IsSafeLocalOrShellPath(path)) return;
            if (model.Items.Any(x => string.Equals(x.TargetPath, path, StringComparison.OrdinalIgnoreCase))) return;

            model.Items.Add(new FenceItemModel
            {
                TargetPath = path,
                DisplayName = string.IsNullOrWhiteSpace(customDisplayName)
                    ? Win32Interop.GetCleanDisplayName(path)
                    : customDisplayName,
                OriginalDesktopPath = originalDesktopPath
            });
        }

        private void HandleExternalFileDrop(string[] paths, bool move)
        {
            if (model.Kind == FenceKind.Virtual)
            {
                foreach (string p in paths)
                {
                    if (!Win32Interop.IsSafeLocalOrShellPath(p))
                    {
                        if (host != null) host.NotifyInfo(Loc.Tf("cfg.unsafe_path_blocked", p ?? string.Empty));
                        continue;
                    }

                    if (Win32Interop.IsShellClsidPath(p))
                    {
                        string clsid = Win32Interop.ExtractClsidFromShellPath(p);
                        AddVirtualPathIfMissing(p, Win32Interop.GetShellClsidDisplayName(p), p);
                        Win32Interop.SetSystemDesktopIconVisible(clsid, false);
                    }
                    else if (ConfigManager.IsPathOnWindowsDesktop(p))
                    {
                        string errMsg;
                        string finalPath = ConfigManager.MoveFromDesktopToStorage(p, out errMsg);
                        string origPath = string.Equals(finalPath, p, StringComparison.OrdinalIgnoreCase) ? null : p;
                        AddVirtualPathIfMissing(finalPath, Win32Interop.GetCleanDisplayName(p), origPath);
                        if (!string.IsNullOrEmpty(errMsg) && host != null)
                        {
                            host.NotifyInfo(errMsg);
                        }
                    }
                    else
                    {
                        AddVirtualPathIfMissing(p, null, null);
                    }
                }
                RefreshItems();
                if (host != null) host.SaveConfig();
            }
            else if (model.Kind == FenceKind.FolderPortal)
            {
                CopyOrMoveIntoPortal(paths, move);
            }
        }

        private void CopyOrMoveIntoPortal(string[] paths, bool move)
        {
            if (!Win32Interop.IsSafeLocalDirectoryPath(currentPortalPath) || !Directory.Exists(currentPortalPath)) return;

            foreach (string src in paths)
            {
                if (!Win32Interop.IsSafeLocalDirectoryPath(src)) continue;
                try
                {
                    string name = Win32Interop.SafeGetFileName(src);
                    if (string.IsNullOrEmpty(name)) continue;
                    string dest = Path.Combine(currentPortalPath, name);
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
                    MessageBox.Show(Loc.Tf("fence.file_op_failed", ex.Message), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            RefreshItems();
        }

        #endregion

        #region Context Menus

        private void Content_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            ShowFenceMenu(scrollViewer);
            e.Handled = true;
        }

        private void ShowSortMenu(UIElement target)
        {
            var menu = new ContextMenu();
            if (model.Kind == FenceKind.Virtual)
            {
                AddSortItem(menu, Loc.T("sort.manual"), FenceSortField.Manual);
            }
            AddSortItem(menu, Loc.T("sort.name"), FenceSortField.Name);
            AddSortItem(menu, Loc.T("sort.type"), FenceSortField.Type);
            AddSortItem(menu, Loc.T("sort.date"), FenceSortField.DateModified);
            AddSortItem(menu, Loc.T("sort.size"), FenceSortField.Size);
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

        private void AddSortItem(ContextMenu menu, string label, FenceSortField field)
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

        private void ShowFenceMenu(UIElement target)
        {
            var menu = new ContextMenu();

            var miAddFiles = new MenuItem { Header = Loc.T("fmenu.add_files") };
            miAddFiles.Click += (s, e) => PromptAddFiles();
            menu.Items.Add(miAddFiles);

            var miAddFolder = new MenuItem { Header = Loc.T("fmenu.add_folder") };
            miAddFolder.Click += (s, e) => PromptAddFolder();
            menu.Items.Add(miAddFolder);

            if (model.Kind == FenceKind.Virtual)
            {
                var miAddSys = new MenuItem { Header = Loc.T("fmenu.add_sys") };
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
                        AddVirtualPathIfMissing(capturedSys.ShellPath, liveName, capturedSys.ShellPath);
                        Win32Interop.SetSystemDesktopIconVisible(capturedSys.Clsid, false);
                        RefreshItems();
                        if (host != null) host.SaveConfig();
                    };
                    miAddSys.Items.Add(sub);
                }
                menu.Items.Add(miAddSys);
            }

            if (model.Kind == FenceKind.FolderPortal)
            {
                var miOpenExplorer = new MenuItem { Header = Loc.T("fmenu.open_portal_explorer") };
                miOpenExplorer.Click += (s, e) =>
                {
                    if (Win32Interop.IsSafeLocalDirectoryPath(currentPortalPath) && Directory.Exists(currentPortalPath))
                    {
                        try { Win32Interop.OpenItem(currentPortalPath, false); } catch { }
                    }
                };
                menu.Items.Add(miOpenExplorer);
            }

            menu.Items.Add(new Separator());

            var miRename = new MenuItem { Header = Loc.T("fmenu.rename") };
            miRename.Click += (s, e) =>
            {
                string input = InputDialog.Show(Loc.T("fmenu.rename_title"), Loc.T("fmenu.rename_prompt"), model.Title, this);
                if (!string.IsNullOrWhiteSpace(input))
                {
                    model.Title = input.Trim();
                    UpdateHeaderTexts();
                    if (host != null) host.SaveConfig();
                }
            };
            menu.Items.Add(miRename);

            var miStyle = new MenuItem { Header = Loc.T("fmenu.style") };
            miStyle.Click += (s, e) =>
            {
                if (host != null) host.OpenFenceStyleDialog(this);
            };
            menu.Items.Add(miStyle);

            var miRoll = new MenuItem
            {
                Header = model.IsRolledUp ? Loc.T("fmenu.expand") : Loc.T("fmenu.rollup")
            };
            miRoll.Click += (s, e) => ToggleRollUp();
            menu.Items.Add(miRoll);

            var miLock = new MenuItem
            {
                Header = Loc.T("fmenu.lock"),
                IsCheckable = true,
                IsChecked = config.LockLayout
            };
            miLock.Click += (s, e) =>
            {
                if (host != null) host.SetLockLayout(!config.LockLayout);
            };
            menu.Items.Add(miLock);

            menu.Items.Add(new Separator());

            var miNewVirtual = new MenuItem { Header = Loc.T("fmenu.new_virtual") };
            miNewVirtual.Click += (s, e) => { if (host != null) host.CreateNewFenceInteractive(FenceKind.Virtual, null); };
            menu.Items.Add(miNewVirtual);

            var miNewPortal = new MenuItem { Header = Loc.T("fmenu.new_portal") };
            miNewPortal.Click += (s, e) => { if (host != null) host.CreateNewFenceInteractive(FenceKind.FolderPortal, null); };
            menu.Items.Add(miNewPortal);

            menu.Items.Add(new Separator());

            var miDelete = new MenuItem { Header = Loc.T("fmenu.remove") };
            miDelete.Click += (s, e) =>
            {
                int storedCount = model.Kind == FenceKind.Virtual
                    ? model.Items.Count(it => ConfigManager.IsPathInDesktopStorage(it.TargetPath) || Win32Interop.IsShellClsidPath(it.TargetPath))
                    : 0;
                string msg;
                if (model.Kind == FenceKind.Virtual)
                {
                    msg = storedCount > 0
                        ? Loc.Tf("fmenu.remove_confirm_stored", model.Title, storedCount)
                        : Loc.Tf("fmenu.remove_confirm_virtual", model.Title);
                }
                else
                {
                    msg = Loc.Tf("fmenu.remove_confirm_portal", model.Title);
                }
                if (MessageBox.Show(msg, Loc.T("fmenu.remove_confirm_title"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    if (host != null) host.RemoveFence(this);
                }
            };
            menu.Items.Add(miDelete);

            OpenContextMenuSafe(menu, target);
        }

        private void ShowItemContextMenu(UIElement target, FenceItemModel item)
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
                var miRenameSys = new MenuItem { Header = Loc.T("imenu.rename") };
                miRenameSys.Click += (s, e) => RenameItem(item);
                menu.Items.Add(miRenameSys);

                menu.Items.Add(new Separator());
                var miRestoreSys = new MenuItem { Header = Loc.T("imenu.remove_restore") };
                miRestoreSys.Click += (s, e) =>
                {
                    Win32Interop.SetSystemDesktopIconVisible(clsid, true);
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

            var miRename = new MenuItem { Header = Loc.T("imenu.rename") };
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
                    if (host != null) host.NotifyInfo(Loc.T("fence.copy_clipboard_failed"));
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

            if (model.Kind == FenceKind.Virtual)
            {
                bool isFromDesktop = ConfigManager.IsPathInDesktopStorage(item.TargetPath);
                var miRemove = new MenuItem
                {
                    Header = isFromDesktop ? Loc.T("imenu.remove_restore") : Loc.T("imenu.remove_keep")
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

            var miTrash = new MenuItem { Header = Loc.T("imenu.trash") };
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
                        Win32Interop.MoveToRecycleBin(item.TargetPath);
                        if (model.Kind == FenceKind.Virtual)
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

        private void RenameItem(FenceItemModel item)
        {
            string currentName = string.IsNullOrEmpty(item.DisplayName)
                ? Win32Interop.GetCleanDisplayName(item.TargetPath)
                : item.DisplayName;

            if (model.Kind == FenceKind.Virtual)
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
                string next = InputDialog.Show(Loc.T("rename.portal_title"), Loc.T("rename.portal_prompt"), rawFileName, this);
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

    public interface IFenceHost
    {
        void SaveConfig();
        FenceWindow FindFenceWindow(string fenceId);
        Point SnapFencePosition(FenceWindow moving, Rect candidateRect);
        void OpenFenceStyleDialog(FenceWindow fenceWindow);
        void CreateNewFenceInteractive(FenceKind kind, Rect? customBounds);
        void RemoveFence(FenceWindow fenceWindow);
        void SetLockLayout(bool locked);
        void NotifyInfo(string message);
        void BeginInternalItemDrag();
        void MarkInternalDropHandled();
        bool WasInternalDropHandled();
        bool IsScreenPointOverAnyFence(Win32Interop.POINT screenPtPx);
        string RegisterInternalDragPayload(string sourceFenceId, string itemId, string targetPath);
        InternalDragPayload ConsumeInternalDragPayload(string token);
    }
}
