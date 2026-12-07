using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace DeskCategory
{
    public static class DialogThemeHelper
    {
        public static readonly string[] ColorPresets = new string[]
        {
            "#2B5B9E", "#2563EB", "#0D9488", "#059669", "#D97706",
            "#DC2626", "#9333EA", "#DB2777", "#475569", "#1E293B"
        };

        public static readonly string[] BodyColorPresets = new string[]
        {
            "#181C26", "#1E1E1E", "#0F172A", "#14261E", "#2A1822",
            "#27272A", "#F4F7FC", "#FFFFFF", "#F5F2EB", "#E5E7EB"
        };

        public static void ApplyDialogTheme(Window win, AppThemeMode theme)
        {
            win.FontFamily = new FontFamily("Microsoft JhengHei UI");
            win.FontSize = 12.5;
            if (theme == AppThemeMode.Dark)
            {
                win.Background = new SolidColorBrush(Color.FromRgb(28, 33, 44));
                win.Foreground = Brushes.White;
            }
            else
            {
                win.Background = new SolidColorBrush(Color.FromRgb(245, 247, 251));
                win.Foreground = new SolidColorBrush(Color.FromRgb(22, 28, 38));
            }
        }

        public static Button CreatePrimaryButton(string text)
        {
            return new Button
            {
                Content = text,
                MinWidth = 88,
                Height = 32,
                Padding = new Thickness(14, 4, 14, 4),
                Background = new SolidColorBrush(Color.FromRgb(37, 99, 235)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand
            };
        }

        public static Button CreateSecondaryButton(string text, AppThemeMode theme)
        {
            return new Button
            {
                Content = text,
                MinWidth = 82,
                Height = 32,
                Padding = new Thickness(12, 4, 12, 4),
                Background = theme == AppThemeMode.Dark
                    ? new SolidColorBrush(Color.FromRgb(51, 60, 78))
                    : new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                Foreground = theme == AppThemeMode.Dark
                    ? Brushes.White
                    : new SolidColorBrush(Color.FromRgb(22, 28, 38)),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
        }

        public static UIElement BuildColorSwatchRow(TextBox targetHexBox)
        {
            return BuildSwatchRow(targetHexBox, ColorPresets);
        }

        public static UIElement BuildBodyColorSwatchRow(TextBox targetHexBox)
        {
            return BuildSwatchRow(targetHexBox, BodyColorPresets);
        }

        private static UIElement BuildSwatchRow(TextBox targetHexBox, string[] presets)
        {
            var panel = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
            foreach (string hex in presets)
            {
                string captured = hex;
                Color c = Win32Interop.ParseColorOrDefault(captured, Colors.SteelBlue);
                var btn = new Button
                {
                    Width = 24,
                    Height = 24,
                    Margin = new Thickness(0, 0, 6, 4),
                    Background = new SolidColorBrush(c),
                    BorderBrush = Win32Interop.GetPerceivedLuminance(c) > 180 ? Brushes.Gray : Brushes.White,
                    BorderThickness = new Thickness(1),
                    ToolTip = captured,
                    Cursor = Cursors.Hand
                };
                btn.Click += (s, e) => { targetHexBox.Text = captured; };
                panel.Children.Add(btn);
            }
            return panel;
        }

        public static UIElement BuildThemePresetGrid(
            string currentHeaderHex,
            string currentBodyHex,
            AppThemeMode dialogTheme,
            Action<ThemePreset> onSelected)
        {
            List<ThemePreset> presets = ThemePreset.GetBuiltInPresets();
            var grid = new UniformGrid
            {
                Columns = 2,
                Margin = new Thickness(0, 4, 0, 8)
            };

            var buttons = new List<Button>();
            Brush normalBorder = dialogTheme == AppThemeMode.Dark
                ? new SolidColorBrush(Color.FromArgb(90, 255, 255, 255))
                : new SolidColorBrush(Color.FromRgb(203, 213, 225));
            Brush activeBorder = new SolidColorBrush(Color.FromRgb(37, 99, 235));
            Brush cardBg = dialogTheme == AppThemeMode.Dark
                ? new SolidColorBrush(Color.FromRgb(38, 45, 60))
                : Brushes.White;
            Brush cardFg = dialogTheme == AppThemeMode.Dark
                ? Brushes.White
                : new SolidColorBrush(Color.FromRgb(30, 41, 59));

            foreach (ThemePreset preset in presets)
            {
                ThemePreset captured = preset;
                bool isMatch = string.Equals(captured.HeaderColorHex, currentHeaderHex, StringComparison.OrdinalIgnoreCase) &&
                               string.Equals(captured.BodyColorHex, currentBodyHex, StringComparison.OrdinalIgnoreCase);

                var btn = new Button
                {
                    Margin = new Thickness(0, 0, 6, 6),
                    Padding = new Thickness(8, 6, 8, 6),
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Background = cardBg,
                    Foreground = cardFg,
                    BorderBrush = isMatch ? activeBorder : normalBorder,
                    BorderThickness = new Thickness(isMatch ? 2 : 1),
                    Cursor = Cursors.Hand,
                    Tag = captured
                };

                var row = new StackPanel { Orientation = Orientation.Horizontal };

                var miniCard = new Border
                {
                    Width = 26,
                    Height = 20,
                    BorderBrush = new SolidColorBrush(Color.FromArgb(110, 100, 116, 139)),
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 0, 8, 0)
                };
                var miniStack = new StackPanel { Orientation = Orientation.Vertical };
                miniStack.Children.Add(new Border
                {
                    Height = 6,
                    Background = new SolidColorBrush(Win32Interop.ParseColorOrDefault(captured.HeaderColorHex, Colors.SteelBlue))
                });
                miniStack.Children.Add(new Border
                {
                    Height = 12,
                    Background = new SolidColorBrush(Win32Interop.ParseColorOrDefault(captured.BodyColorHex, Colors.Black))
                });
                miniCard.Child = miniStack;

                var lbl = new TextBlock
                {
                    Text = captured.Name,
                    FontSize = 12,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };

                row.Children.Add(miniCard);
                row.Children.Add(lbl);
                btn.Content = row;

                btn.Click += (s, e) =>
                {
                    foreach (Button b in buttons)
                    {
                        b.BorderBrush = normalBorder;
                        b.BorderThickness = new Thickness(1);
                    }
                    btn.BorderBrush = activeBorder;
                    btn.BorderThickness = new Thickness(2);
                    if (onSelected != null) onSelected(captured);
                };

                buttons.Add(btn);
                grid.Children.Add(btn);
            }

            return grid;
        }
    }

    public static class InputDialog
    {
        public static string Show(string title, string prompt, string defaultValue, Window owner)
        {
            bool validOwner = (owner != null && owner.IsVisible && owner.IsLoaded);
            var win = new Window
            {
                Title = title,
                Width = 420,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = validOwner ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
                Owner = validOwner ? owner : null,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false
            };
            DialogThemeHelper.ApplyDialogTheme(win, AppThemeMode.Dark);

            var root = new StackPanel { Margin = new Thickness(16) };
            root.Children.Add(new TextBlock { Text = prompt, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });

            var txt = new TextBox
            {
                Text = defaultValue ?? string.Empty,
                Padding = new Thickness(6, 5, 6, 5),
                Margin = new Thickness(0, 0, 0, 14)
            };
            txt.SelectAll();
            root.Children.Add(txt);

            string result = null;
            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnOk = DialogThemeHelper.CreatePrimaryButton(Loc.T("common.ok"));
            btnOk.IsDefault = true;
            btnOk.Margin = new Thickness(0, 0, 8, 0);
            btnOk.Click += (s, e) => { result = txt.Text; win.DialogResult = true; };

            var btnCancel = DialogThemeHelper.CreateSecondaryButton(Loc.T("common.cancel"), AppThemeMode.Dark);
            btnCancel.IsCancel = true;

            btnRow.Children.Add(btnOk);
            btnRow.Children.Add(btnCancel);
            root.Children.Add(btnRow);

            win.Content = root;
            win.Loaded += (s, e) => txt.Focus();
            return win.ShowDialog() == true ? result : null;
        }
    }

    public class FenceStyleDialog : Window
    {
        private readonly FenceModel model;
        private readonly AppConfig config;

        private TextBox txtTitle;
        private RadioButton rbVirtual;
        private RadioButton rbPortal;
        private TextBox txtPortalPath;
        private Button btnBrowsePortal;

        private CheckBox chkUseCustom;
        private TextBox txtHeaderColor;
        private TextBox txtBodyColor;
        private Slider sldOpacity;
        private TextBlock lblOpacityVal;
        private Slider sldFontSize;
        private TextBlock lblFontVal;
        private ComboBox cmbViewMode;

        public FenceStyleDialog(FenceModel model, AppConfig config)
        {
            this.model = model;
            this.config = config;

            Title = Loc.T("style.title");
            Width = 540;
            MaxHeight = 680;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;
            DialogThemeHelper.ApplyDialogTheme(this, AppThemeMode.Light);

            BuildUi();
        }

        private void BuildUi()
        {
            var outer = new Grid { Margin = new Thickness(16) };
            outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(0, 0, 0, 10)
            };
            var root = new StackPanel { Margin = new Thickness(2) };

            root.Children.Add(new TextBlock { Text = Loc.T("style.label_title"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
            txtTitle = new TextBox { Text = model.Title, Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 0, 0, 12) };
            root.Children.Add(txtTitle);

            root.Children.Add(new TextBlock { Text = Loc.T("style.label_mode"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
            var modeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            rbVirtual = new RadioButton { Content = Loc.T("style.mode_virtual"), IsChecked = model.Kind == FenceKind.Virtual, Foreground = Foreground, Margin = new Thickness(0, 0, 14, 0) };
            rbPortal = new RadioButton { Content = Loc.T("style.mode_portal"), IsChecked = model.Kind == FenceKind.FolderPortal, Foreground = Foreground };
            modeRow.Children.Add(rbVirtual);
            modeRow.Children.Add(rbPortal);
            root.Children.Add(modeRow);

            var portalRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            portalRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            portalRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            txtPortalPath = new TextBox { Text = model.PortalPath ?? string.Empty, Padding = new Thickness(6, 4, 6, 4), IsEnabled = rbPortal.IsChecked == true };
            Grid.SetColumn(txtPortalPath, 0);
            btnBrowsePortal = DialogThemeHelper.CreateSecondaryButton(Loc.T("common.browse"), AppThemeMode.Light);
            btnBrowsePortal.Margin = new Thickness(8, 0, 0, 0);
            btnBrowsePortal.IsEnabled = rbPortal.IsChecked == true;
            btnBrowsePortal.Click += (s, e) =>
            {
                using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
                {
                    if (Directory.Exists(txtPortalPath.Text)) dlg.SelectedPath = txtPortalPath.Text;
                    if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        txtPortalPath.Text = dlg.SelectedPath;
                        if (string.IsNullOrWhiteSpace(txtTitle.Text) || txtTitle.Text == Loc.T("common.new_category_default"))
                        {
                            txtTitle.Text = Win32Interop.SafeGetFileName(dlg.SelectedPath);
                        }
                    }
                }
            };
            Grid.SetColumn(btnBrowsePortal, 1);
            portalRow.Children.Add(txtPortalPath);
            portalRow.Children.Add(btnBrowsePortal);
            root.Children.Add(portalRow);

            rbVirtual.Checked += (s, e) => { txtPortalPath.IsEnabled = false; btnBrowsePortal.IsEnabled = false; };
            rbPortal.Checked += (s, e) => { txtPortalPath.IsEnabled = true; btnBrowsePortal.IsEnabled = true; };

            chkUseCustom = new CheckBox
            {
                Content = Loc.T("style.custom_check"),
                IsChecked = model.Style != null && model.Style.UseCustomStyle,
                Foreground = Foreground,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 4, 0, 8)
            };
            root.Children.Add(chkUseCustom);

            var customPanel = new StackPanel { Margin = new Thickness(10, 0, 0, 8) };
            customPanel.IsEnabled = chkUseCustom.IsChecked == true;
            chkUseCustom.Checked += (s, e) => customPanel.IsEnabled = true;
            chkUseCustom.Unchecked += (s, e) => customPanel.IsEnabled = false;

            string initHex = (model.Style != null && !string.IsNullOrWhiteSpace(model.Style.HeaderColorHex))
                ? model.Style.HeaderColorHex
                : config.GlobalHeaderColorHex;
            string defaultBody = !string.IsNullOrWhiteSpace(config.GlobalBodyColorHex)
                ? config.GlobalBodyColorHex
                : (config.Theme == AppThemeMode.Light ? "#F4F7FC" : "#181C26");
            string initBodyHex = (model.Style != null && !string.IsNullOrWhiteSpace(model.Style.BodyColorHex))
                ? model.Style.BodyColorHex
                : defaultBody;

            customPanel.Children.Add(new TextBlock { Text = Loc.T("style.presets_label"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 2) });
            customPanel.Children.Add(DialogThemeHelper.BuildThemePresetGrid(initHex, initBodyHex, AppThemeMode.Light, preset =>
            {
                txtHeaderColor.Text = preset.HeaderColorHex;
                txtBodyColor.Text = preset.BodyColorHex;
                sldOpacity.Value = preset.Opacity;
            }));

            customPanel.Children.Add(new TextBlock { Text = Loc.T("style.header_color"), Margin = new Thickness(0, 2, 0, 2) });
            txtHeaderColor = new TextBox { Text = initHex, Width = 140, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 3, 6, 3) };
            customPanel.Children.Add(txtHeaderColor);
            customPanel.Children.Add(DialogThemeHelper.BuildColorSwatchRow(txtHeaderColor));

            customPanel.Children.Add(new TextBlock { Text = Loc.T("style.body_color"), Margin = new Thickness(0, 6, 0, 2) });
            txtBodyColor = new TextBox { Text = initBodyHex, Width = 140, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 3, 6, 3) };
            customPanel.Children.Add(txtBodyColor);
            customPanel.Children.Add(DialogThemeHelper.BuildBodyColorSwatchRow(txtBodyColor));

            double initOpacity = (model.Style != null && model.Style.BackgroundOpacity.HasValue)
                ? model.Style.BackgroundOpacity.Value
                : config.GlobalOpacity;
            var opHeader = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 2) };
            opHeader.Children.Add(new TextBlock { Text = Loc.T("style.opacity") + " " });
            lblOpacityVal = new TextBlock { Text = string.Format("{0:P0}", initOpacity), FontWeight = FontWeights.SemiBold };
            opHeader.Children.Add(lblOpacityVal);
            customPanel.Children.Add(opHeader);

            sldOpacity = new Slider { Minimum = 0.2, Maximum = 1.0, Value = initOpacity, TickFrequency = 0.05 };
            sldOpacity.ValueChanged += (s, e) => lblOpacityVal.Text = string.Format("{0:P0}", sldOpacity.Value);
            customPanel.Children.Add(sldOpacity);

            double initFont = (model.Style != null && model.Style.FontSize.HasValue)
                ? model.Style.FontSize.Value
                : config.GlobalFontSize;
            var fontHeader = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 2) };
            fontHeader.Children.Add(new TextBlock { Text = Loc.T("style.font_size") + " " });
            lblFontVal = new TextBlock { Text = string.Format("{0:0} pt", initFont), FontWeight = FontWeights.SemiBold };
            fontHeader.Children.Add(lblFontVal);
            customPanel.Children.Add(fontHeader);

            sldFontSize = new Slider { Minimum = 9, Maximum = 18, Value = initFont, IsSnapToTickEnabled = true, TickFrequency = 1 };
            sldFontSize.ValueChanged += (s, e) => lblFontVal.Text = string.Format("{0:0} pt", sldFontSize.Value);
            customPanel.Children.Add(sldFontSize);

            customPanel.Children.Add(new TextBlock { Text = Loc.T("style.view_mode"), Margin = new Thickness(0, 8, 0, 4) });
            cmbViewMode = new ComboBox { Width = 220, HorizontalAlignment = HorizontalAlignment.Left };
            cmbViewMode.Items.Add(Loc.T("view.large"));
            cmbViewMode.Items.Add(Loc.T("view.medium"));
            cmbViewMode.Items.Add(Loc.T("view.small"));
            cmbViewMode.Items.Add(Loc.T("view.compact"));
            FenceViewMode initVm = (model.Style != null && model.Style.ViewMode.HasValue)
                ? model.Style.ViewMode.Value
                : config.GlobalViewMode;
            cmbViewMode.SelectedIndex = Math.Max(0, Math.Min(cmbViewMode.Items.Count - 1, (int)initVm));
            customPanel.Children.Add(cmbViewMode);

            root.Children.Add(customPanel);
            scroll.Content = root;
            Grid.SetRow(scroll, 0);
            outer.Children.Add(scroll);

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnResetGlobal = DialogThemeHelper.CreateSecondaryButton(Loc.T("style.reset_global"), AppThemeMode.Light);
            btnResetGlobal.Margin = new Thickness(0, 0, 12, 0);
            btnResetGlobal.Click += (s, e) => { chkUseCustom.IsChecked = false; };

            var btnOk = DialogThemeHelper.CreatePrimaryButton(Loc.T("common.apply_save"));
            btnOk.Margin = new Thickness(0, 0, 8, 0);
            btnOk.IsDefault = true;
            btnOk.Click += BtnOk_Click;

            var btnCancel = DialogThemeHelper.CreateSecondaryButton(Loc.T("common.cancel"), AppThemeMode.Light);
            btnCancel.IsCancel = true;

            btnRow.Children.Add(btnResetGlobal);
            btnRow.Children.Add(btnOk);
            btnRow.Children.Add(btnCancel);
            Grid.SetRow(btnRow, 1);
            outer.Children.Add(btnRow);

            Content = outer;
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            string candidatePortal = txtPortalPath.Text.Trim();
            if (rbPortal.IsChecked == true &&
                (!Win32Interop.IsSafeLocalDirectoryPath(candidatePortal) || !Directory.Exists(candidatePortal)))
            {
                MessageBox.Show(Loc.T("style.invalid_portal"), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            model.Title = string.IsNullOrWhiteSpace(txtTitle.Text) ? Loc.T("common.unnamed") : txtTitle.Text.Trim();
            model.Kind = rbPortal.IsChecked == true ? FenceKind.FolderPortal : FenceKind.Virtual;
            model.PortalPath = model.Kind == FenceKind.FolderPortal ? candidatePortal : string.Empty;

            if (model.Style == null) model.Style = new FenceStyleOverride();
            model.Style.UseCustomStyle = chkUseCustom.IsChecked == true;
            if (model.Style.UseCustomStyle)
            {
                model.Style.HeaderColorHex = txtHeaderColor.Text.Trim();
                model.Style.BodyColorHex = txtBodyColor.Text.Trim();
                model.Style.BackgroundOpacity = sldOpacity.Value;
                model.Style.FontSize = sldFontSize.Value;
                model.Style.ViewMode = (FenceViewMode)Math.Max(0, cmbViewMode.SelectedIndex);
            }

            DialogResult = true;
        }
    }

    public class ImportDesktopWizard : Window
    {
        private readonly AppConfig config;
        private readonly List<CategorizedGroup> groups;
        private readonly List<CheckBox> groupChecks = new List<CheckBox>();
        private CheckBox chkHideNativeDesktop;
        private CheckBox chkMoveDesktopItems;

        public List<CategorizedGroup> SelectedGroups { get; private set; }
        public bool HideNativeIconsAfterImport { get; private set; }
        public bool MoveDesktopItemsOnImport { get; private set; }

        public ImportDesktopWizard(AppConfig config)
        {
            this.config = config;
            SelectedGroups = new List<CategorizedGroup>();

            List<string> desktopPaths = AutoCategorizer.ScanDesktopItems();
            groups = AutoCategorizer.GroupPaths(desktopPaths, config.AutoRules);

            Title = Loc.T("import.title");
            Width = 540;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;
            DialogThemeHelper.ApplyDialogTheme(this, AppThemeMode.Light);

            BuildUi(desktopPaths.Count);
        }

        private void BuildUi(int totalCount)
        {
            var root = new StackPanel { Margin = new Thickness(18) };
            root.Children.Add(new TextBlock
            {
                Text = Loc.Tf("import.detected_fmt", totalCount),
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 6)
            });
            root.Children.Add(new TextBlock
            {
                Text = Loc.T("import.subtitle"),
                TextWrapping = TextWrapping.Wrap,
                Opacity = 0.85,
                Margin = new Thickness(0, 0, 0, 12)
            });

            if (groups.Count == 0)
            {
                root.Children.Add(new TextBlock { Text = Loc.T("import.empty"), Margin = new Thickness(0, 8, 0, 16) });
            }
            else
            {
                var listBorder = new Border
                {
                    BorderBrush = new SolidColorBrush(Color.FromArgb(80, 148, 163, 184)),
                    BorderThickness = new Thickness(1),
                    Background = Brushes.White,
                    Padding = new Thickness(10),
                    MaxHeight = 280,
                    Margin = new Thickness(0, 0, 0, 12)
                };
                var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
                var listPanel = new StackPanel();

                foreach (CategorizedGroup grp in groups)
                {
                    var row = new StackPanel { Margin = new Thickness(0, 4, 0, 6) };
                    var chk = new CheckBox
                    {
                        Content = Loc.Tf("import.group_fmt", grp.Rule.CategoryName, grp.Paths.Count),
                        IsChecked = true,
                        Foreground = Foreground,
                        FontWeight = FontWeights.SemiBold,
                        Tag = grp
                    };
                    groupChecks.Add(chk);
                    row.Children.Add(chk);

                    string previewNames = string.Join(", ", grp.Paths.Take(5).Select(p => Win32Interop.GetCleanDisplayName(p)));
                    if (grp.Paths.Count > 5) previewNames += Loc.Tf("import.more_fmt", grp.Paths.Count - 5);
                    row.Children.Add(new TextBlock
                    {
                        Text = "    " + previewNames,
                        FontSize = 11.5,
                        Opacity = 0.72,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });

                    listPanel.Children.Add(row);
                }

                scroll.Content = listPanel;
                listBorder.Child = scroll;
                root.Children.Add(listBorder);
            }

            chkMoveDesktopItems = new CheckBox
            {
                Content = Loc.T("import.move_items"),
                IsChecked = true,
                Foreground = Foreground,
                Margin = new Thickness(0, 0, 0, 8)
            };
            root.Children.Add(chkMoveDesktopItems);

            chkHideNativeDesktop = new CheckBox
            {
                Content = Loc.T("import.hide_native"),
                IsChecked = false,
                Foreground = Foreground,
                Margin = new Thickness(0, 0, 0, 14)
            };
            root.Children.Add(chkHideNativeDesktop);

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnOk = DialogThemeHelper.CreatePrimaryButton(Loc.T("import.create_btn"));
            btnOk.Margin = new Thickness(0, 0, 8, 0);
            btnOk.IsEnabled = groups.Count > 0;
            btnOk.Click += (s, e) =>
            {
                SelectedGroups = groupChecks
                    .Where(c => c.IsChecked == true)
                    .Select(c => (CategorizedGroup)c.Tag)
                    .ToList();
                HideNativeIconsAfterImport = chkHideNativeDesktop.IsChecked == true;
                MoveDesktopItemsOnImport = chkMoveDesktopItems.IsChecked == true;
                DialogResult = true;
            };

            var btnCancel = DialogThemeHelper.CreateSecondaryButton(Loc.T("common.cancel"), AppThemeMode.Light);
            btnCancel.IsCancel = true;

            btnRow.Children.Add(btnOk);
            btnRow.Children.Add(btnCancel);
            root.Children.Add(btnRow);

            Content = root;
        }
    }

    public class SettingsWindow : Window
    {
        private readonly AppConfig config;
        private readonly Action<bool, bool> onApplySettings;
        private readonly Func<bool> onExportJson;
        private readonly Func<bool> onImportJson;
        private readonly Func<string, bool> onCreateSnapshot;
        private readonly Action<LayoutSnapshot> onRestoreSnapshot;
        private readonly Action<LayoutSnapshot> onDeleteSnapshot;
        private readonly Action onRestoreAllDesktopItems;

        // Tab 1
        private ComboBox cmbLanguage;
        private CheckBox chkAutoStart;
        private CheckBox chkHideNative;
        private CheckBox chkRestoreOnExit;
        private CheckBox chkLockLayout;
        private CheckBox chkSnapGrid;
        private CheckBox chkSnapFences;
        private CheckBox chkMonitorDesktop;

        // Tab 2
        private RadioButton rbDark;
        private RadioButton rbLight;
        private CheckBox chkEnableBlur;
        private TextBox txtGlobalColor;
        private TextBox txtGlobalBodyColor;
        private Slider sldGlobalOpacity;
        private TextBlock lblGlobalOpVal;
        private Slider sldGlobalFont;
        private TextBlock lblGlobalFontVal;
        private ComboBox cmbGlobalView;

        // Tab 3
        private CheckBox chkHoverUnroll;
        private CheckBox chkDblClickToggle;
        private CheckBox chkDragCreate;
        private ComboBox cmbSearchHotkey;
        private TextBox txtNewFenceHotkey;
        private TextBox txtToggleHotkey;

        // Tab 4
        private ListBox lstRules;

        // Tab 5
        private ListBox lstSnapshots;
        private TabControl tabControl;

        public void SelectTab(int index)
        {
            if (tabControl != null && index >= 0 && index < tabControl.Items.Count)
            {
                tabControl.SelectedIndex = index;
            }
        }

        public SettingsWindow(
            AppConfig config,
            Action<bool, bool> onApplySettings,
            Func<bool> onExportJson,
            Func<bool> onImportJson,
            Func<string, bool> onCreateSnapshot,
            Action<LayoutSnapshot> onRestoreSnapshot,
            Action<LayoutSnapshot> onDeleteSnapshot,
            Action onRestoreAllDesktopItems)
        {
            this.config = config;
            this.onApplySettings = onApplySettings;
            this.onExportJson = onExportJson;
            this.onImportJson = onImportJson;
            this.onCreateSnapshot = onCreateSnapshot;
            this.onRestoreSnapshot = onRestoreSnapshot;
            this.onDeleteSnapshot = onDeleteSnapshot;
            this.onRestoreAllDesktopItems = onRestoreAllDesktopItems;

            Title = Loc.T("settings.title");
            Width = 660;
            Height = 600;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;
            DialogThemeHelper.ApplyDialogTheme(this, AppThemeMode.Light);

            BuildUi();
        }

        private void BuildUi()
        {
            var outer = new Grid { Margin = new Thickness(14) };
            outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            tabControl = new TabControl
            {
                Margin = new Thickness(0, 0, 0, 12),
                Background = Brushes.White
            };
            tabControl.Items.Add(BuildTabGeneral());
            tabControl.Items.Add(BuildTabAppearance());
            tabControl.Items.Add(BuildTabGestures());
            tabControl.Items.Add(BuildTabAutoRules());
            tabControl.Items.Add(BuildTabSnapshots());

            Grid.SetRow(tabControl, 0);
            outer.Children.Add(tabControl);

            var bottomRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnApply = DialogThemeHelper.CreatePrimaryButton(Loc.T("common.apply_save"));
            btnApply.Margin = new Thickness(0, 0, 8, 0);
            btnApply.Click += (s, e) => { SaveToConfig(true); };

            var btnOk = DialogThemeHelper.CreatePrimaryButton(Loc.T("common.ok"));
            btnOk.Margin = new Thickness(0, 0, 8, 0);
            btnOk.Click += (s, e) => { SaveToConfig(true); Close(); };

            var btnClose = DialogThemeHelper.CreateSecondaryButton(Loc.T("common.close"), AppThemeMode.Light);
            btnClose.Click += (s, e) => Close();

            bottomRow.Children.Add(btnApply);
            bottomRow.Children.Add(btnOk);
            bottomRow.Children.Add(btnClose);
            Grid.SetRow(bottomRow, 1);
            outer.Children.Add(bottomRow);

            Content = outer;
        }

        private TabItem BuildTabGeneral()
        {
            var tab = new TabItem { Header = Loc.T("settings.tab.general") };
            var p = new StackPanel { Margin = new Thickness(14) };

            var langRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 14) };
            langRow.Children.Add(new TextBlock
            {
                Text = Loc.T("settings.language") + " ",
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            });
            cmbLanguage = new ComboBox
            {
                Width = 260,
                DisplayMemberPath = "DisplayName",
                SelectedValuePath = "Code"
            };
            List<LanguageOption> langs = Loc.GetSupportedLanguages();
            foreach (LanguageOption lo in langs)
            {
                cmbLanguage.Items.Add(lo);
            }
            string curLang = Loc.NormalizeLanguageCode(config.Language);
            int langIdx = langs.FindIndex(l => string.Equals(l.Code, curLang, StringComparison.OrdinalIgnoreCase));
            cmbLanguage.SelectedIndex = langIdx >= 0 ? langIdx : 0;
            langRow.Children.Add(cmbLanguage);
            p.Children.Add(langRow);

            chkAutoStart = new CheckBox { Content = Loc.T("settings.autostart"), IsChecked = config.AutoStartWithWindows, Foreground = Foreground, Margin = new Thickness(0, 0, 0, 10) };
            chkHideNative = new CheckBox { Content = Loc.T("settings.hide_native"), IsChecked = config.HideNativeDesktopIcons, Foreground = Foreground, Margin = new Thickness(0, 0, 0, 10) };
            chkRestoreOnExit = new CheckBox { Content = Loc.T("settings.restore_on_exit"), IsChecked = config.RestoreDesktopIconsOnExit, Foreground = Foreground, Margin = new Thickness(0, 0, 0, 14) };

            chkLockLayout = new CheckBox { Content = Loc.T("settings.lock_layout"), IsChecked = config.LockLayout, Foreground = Foreground, Margin = new Thickness(0, 0, 0, 10) };
            chkSnapGrid = new CheckBox { Content = Loc.Tf("settings.snap_grid", config.GridSize), IsChecked = config.SnapToGrid, Foreground = Foreground, Margin = new Thickness(0, 0, 0, 10) };
            chkSnapFences = new CheckBox { Content = Loc.T("settings.snap_fences"), IsChecked = config.SnapToFences, Foreground = Foreground, Margin = new Thickness(0, 0, 0, 14) };

            chkMonitorDesktop = new CheckBox
            {
                Content = Loc.T("settings.monitor_desktop"),
                IsChecked = config.MonitorDesktopNewFiles,
                Foreground = Foreground,
                Margin = new Thickness(0, 0, 0, 10)
            };

            p.Children.Add(chkAutoStart);
            p.Children.Add(chkHideNative);
            p.Children.Add(chkRestoreOnExit);
            p.Children.Add(new Separator { Margin = new Thickness(0, 4, 0, 12) });
            p.Children.Add(chkLockLayout);
            p.Children.Add(chkSnapGrid);
            p.Children.Add(chkSnapFences);
            p.Children.Add(new Separator { Margin = new Thickness(0, 4, 0, 12) });
            p.Children.Add(chkMonitorDesktop);

            tab.Content = p;
            return tab;
        }

        private TabItem BuildTabAppearance()
        {
            var tab = new TabItem { Header = Loc.T("settings.tab.appearance") };
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var p = new StackPanel { Margin = new Thickness(14) };

            string initBody = !string.IsNullOrWhiteSpace(config.GlobalBodyColorHex)
                ? config.GlobalBodyColorHex
                : (config.Theme == AppThemeMode.Light ? "#F4F7FC" : "#181C26");

            p.Children.Add(new TextBlock { Text = Loc.T("settings.presets_label"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
            p.Children.Add(DialogThemeHelper.BuildThemePresetGrid(config.GlobalHeaderColorHex, initBody, AppThemeMode.Light, preset =>
            {
                if (preset.BaseTheme == AppThemeMode.Light) rbLight.IsChecked = true;
                else rbDark.IsChecked = true;
                txtGlobalColor.Text = preset.HeaderColorHex;
                txtGlobalBodyColor.Text = preset.BodyColorHex;
                sldGlobalOpacity.Value = preset.Opacity;
            }));

            p.Children.Add(new TextBlock { Text = Loc.T("settings.base_theme"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 6) });
            var themeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            rbDark = new RadioButton { Content = Loc.T("settings.dark_default"), IsChecked = config.Theme == AppThemeMode.Dark, Foreground = Foreground, Margin = new Thickness(0, 0, 18, 0) };
            rbLight = new RadioButton { Content = Loc.T("settings.light_default"), IsChecked = config.Theme == AppThemeMode.Light, Foreground = Foreground };
            rbDark.Checked += (s, e) =>
            {
                if (txtGlobalBodyColor != null && string.Equals(txtGlobalBodyColor.Text.Trim(), "#F4F7FC", StringComparison.OrdinalIgnoreCase))
                    txtGlobalBodyColor.Text = "#181C26";
            };
            rbLight.Checked += (s, e) =>
            {
                if (txtGlobalBodyColor != null && string.Equals(txtGlobalBodyColor.Text.Trim(), "#181C26", StringComparison.OrdinalIgnoreCase))
                    txtGlobalBodyColor.Text = "#F4F7FC";
            };
            themeRow.Children.Add(rbDark);
            themeRow.Children.Add(rbLight);
            p.Children.Add(themeRow);

            chkEnableBlur = new CheckBox { Content = Loc.T("settings.enable_blur"), IsChecked = config.EnableBlur, Foreground = Foreground, Margin = new Thickness(0, 0, 0, 10) };
            p.Children.Add(chkEnableBlur);

            p.Children.Add(new TextBlock { Text = Loc.T("settings.global_header_color"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
            txtGlobalColor = new TextBox { Text = config.GlobalHeaderColorHex, Width = 140, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 3, 6, 3) };
            p.Children.Add(txtGlobalColor);
            p.Children.Add(DialogThemeHelper.BuildColorSwatchRow(txtGlobalColor));

            p.Children.Add(new TextBlock { Text = Loc.T("settings.global_body_color"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 4) });
            txtGlobalBodyColor = new TextBox { Text = initBody, Width = 140, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 3, 6, 3) };
            p.Children.Add(txtGlobalBodyColor);
            p.Children.Add(DialogThemeHelper.BuildBodyColorSwatchRow(txtGlobalBodyColor));

            var opRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 2) };
            opRow.Children.Add(new TextBlock { Text = Loc.T("settings.global_opacity") + " " });
            lblGlobalOpVal = new TextBlock { Text = string.Format("{0:P0}", config.GlobalOpacity), FontWeight = FontWeights.SemiBold };
            opRow.Children.Add(lblGlobalOpVal);
            p.Children.Add(opRow);

            sldGlobalOpacity = new Slider { Minimum = 0.2, Maximum = 1.0, Value = config.GlobalOpacity };
            sldGlobalOpacity.ValueChanged += (s, e) => lblGlobalOpVal.Text = string.Format("{0:P0}", sldGlobalOpacity.Value);
            p.Children.Add(sldGlobalOpacity);

            var fontRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 2) };
            fontRow.Children.Add(new TextBlock { Text = Loc.T("settings.global_font") + " " });
            lblGlobalFontVal = new TextBlock { Text = string.Format("{0:0} pt", config.GlobalFontSize), FontWeight = FontWeights.SemiBold };
            fontRow.Children.Add(lblGlobalFontVal);
            p.Children.Add(fontRow);

            sldGlobalFont = new Slider { Minimum = 9, Maximum = 18, Value = config.GlobalFontSize, IsSnapToTickEnabled = true, TickFrequency = 1 };
            sldGlobalFont.ValueChanged += (s, e) => lblGlobalFontVal.Text = string.Format("{0:0} pt", sldGlobalFont.Value);
            p.Children.Add(sldGlobalFont);

            p.Children.Add(new TextBlock { Text = Loc.T("settings.global_view"), Margin = new Thickness(0, 8, 0, 4) });
            cmbGlobalView = new ComboBox { Width = 220, HorizontalAlignment = HorizontalAlignment.Left };
            cmbGlobalView.Items.Add(Loc.T("view.large"));
            cmbGlobalView.Items.Add(Loc.T("view.medium"));
            cmbGlobalView.Items.Add(Loc.T("view.small"));
            cmbGlobalView.Items.Add(Loc.T("view.compact"));
            cmbGlobalView.SelectedIndex = Math.Max(0, Math.Min(cmbGlobalView.Items.Count - 1, (int)config.GlobalViewMode));
            p.Children.Add(cmbGlobalView);

            scroll.Content = p;
            tab.Content = scroll;
            return tab;
        }

        private TabItem BuildTabGestures()
        {
            var tab = new TabItem { Header = Loc.T("settings.tab.gestures") };
            var p = new StackPanel { Margin = new Thickness(14) };

            chkHoverUnroll = new CheckBox { Content = Loc.T("settings.hover_unroll"), IsChecked = config.EnableHoverUnroll, Foreground = Foreground, Margin = new Thickness(0, 4, 0, 10) };
            chkDblClickToggle = new CheckBox { Content = Loc.T("settings.dblclick_toggle"), IsChecked = config.EnableDesktopDoubleClickToggle, Foreground = Foreground, Margin = new Thickness(0, 0, 0, 10) };
            chkDragCreate = new CheckBox { Content = Loc.T("settings.drag_create"), IsChecked = config.EnableDesktopDragCreate, Foreground = Foreground, Margin = new Thickness(0, 0, 0, 16) };

            p.Children.Add(chkHoverUnroll);
            p.Children.Add(chkDblClickToggle);
            p.Children.Add(chkDragCreate);
            p.Children.Add(new Separator { Margin = new Thickness(0, 4, 0, 12) });

            p.Children.Add(new TextBlock { Text = Loc.T("settings.hotkeys_title"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });

            p.Children.Add(new TextBlock { Text = Loc.T("settings.hotkey_search"), Margin = new Thickness(0, 0, 0, 4) });
            cmbSearchHotkey = new ComboBox { Width = 220, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10) };
            cmbSearchHotkey.Items.Add("Alt+Space");
            cmbSearchHotkey.Items.Add("Ctrl+Shift+Space");
            cmbSearchHotkey.Items.Add("Ctrl+Alt+F");
            cmbSearchHotkey.SelectedItem = config.QuickSearchHotkey;
            if (cmbSearchHotkey.SelectedIndex < 0) cmbSearchHotkey.SelectedIndex = 0;
            p.Children.Add(cmbSearchHotkey);

            p.Children.Add(new TextBlock { Text = Loc.T("settings.hotkey_new"), Margin = new Thickness(0, 0, 0, 4) });
            txtNewFenceHotkey = new TextBox { Text = config.NewFenceHotkey, Width = 220, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 3, 6, 3), Margin = new Thickness(0, 0, 0, 10) };
            p.Children.Add(txtNewFenceHotkey);

            p.Children.Add(new TextBlock { Text = Loc.T("settings.hotkey_toggle"), Margin = new Thickness(0, 0, 0, 4) });
            txtToggleHotkey = new TextBox { Text = config.ToggleHideHotkey, Width = 220, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 3, 6, 3) };
            p.Children.Add(txtToggleHotkey);

            tab.Content = p;
            return tab;
        }

        private TabItem BuildTabAutoRules()
        {
            var tab = new TabItem { Header = Loc.T("settings.tab.rules") };
            var g = new Grid { Margin = new Thickness(14) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var hint = new TextBlock
            {
                Text = Loc.T("settings.rules_hint"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            };
            Grid.SetRow(hint, 0);
            g.Children.Add(hint);

            lstRules = new ListBox { Margin = new Thickness(0, 0, 0, 10) };
            RefreshRulesList();
            Grid.SetRow(lstRules, 1);
            g.Children.Add(lstRules);

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal };
            var btnAdd = DialogThemeHelper.CreateSecondaryButton(Loc.T("settings.rule_add_btn"), AppThemeMode.Light);
            btnAdd.Margin = new Thickness(0, 0, 8, 0);
            btnAdd.Click += (s, e) => AddRuleInteractive();

            var btnDel = DialogThemeHelper.CreateSecondaryButton(Loc.T("settings.rule_del_btn"), AppThemeMode.Light);
            btnDel.Margin = new Thickness(0, 0, 8, 0);
            btnDel.Click += (s, e) =>
            {
                int idx = lstRules.SelectedIndex;
                if (idx >= 0 && idx < config.AutoRules.Count)
                {
                    config.AutoRules.RemoveAt(idx);
                    RefreshRulesList();
                }
            };

            var btnReset = DialogThemeHelper.CreateSecondaryButton(Loc.T("settings.rule_reset_btn"), AppThemeMode.Light);
            btnReset.Click += (s, e) =>
            {
                config.AutoRules = ConfigManager.CreateDefaultAutoRules();
                RefreshRulesList();
            };

            btnRow.Children.Add(btnAdd);
            btnRow.Children.Add(btnDel);
            btnRow.Children.Add(btnReset);
            Grid.SetRow(btnRow, 2);
            g.Children.Add(btnRow);

            tab.Content = g;
            return tab;
        }

        private void RefreshRulesList()
        {
            lstRules.Items.Clear();
            foreach (AutoRuleModel r in config.AutoRules)
            {
                string target = r.MatchFolders
                    ? Loc.T("settings.rule_folder_badge")
                    : string.Join(", ", r.Extensions ?? new List<string>());
                lstRules.Items.Add(Loc.Tf("settings.rule_fmt", r.CategoryName, r.HeaderColorHex, target));
            }
        }

        private void AddRuleInteractive()
        {
            string name = InputDialog.Show(Loc.T("settings.rule_add_title"), Loc.T("settings.rule_add_name_prompt"), "", this);
            if (string.IsNullOrWhiteSpace(name)) return;
            string extText = InputDialog.Show(Loc.T("settings.rule_add_ext_title"), Loc.T("settings.rule_add_ext_prompt"), ".cs,.py,.js", this);
            if (extText == null) return;

            var exts = extText.Split(new char[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.StartsWith(".") ? x.ToLowerInvariant() : "." + x.ToLowerInvariant())
                .Distinct()
                .ToList();

            config.AutoRules.Insert(0, new AutoRuleModel
            {
                CategoryName = name.Trim(),
                Extensions = exts,
                MatchFolders = false,
                HeaderColorHex = "#2563EB"
            });
            RefreshRulesList();
        }

        private TabItem BuildTabSnapshots()
        {
            var tab = new TabItem { Header = Loc.T("settings.tab.snapshots") };
            var g = new Grid { Margin = new Thickness(14) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var lblSig = new TextBlock
            {
                Text = Loc.T("settings.display_sig") + ConfigManager.GetCurrentDisplaySignature(),
                Margin = new Thickness(0, 0, 0, 8),
                Opacity = 0.85
            };
            Grid.SetRow(lblSig, 0);
            g.Children.Add(lblSig);

            lstSnapshots = new ListBox { Margin = new Thickness(0, 0, 0, 10) };
            RefreshSnapshotsList();
            Grid.SetRow(lstSnapshots, 1);
            g.Children.Add(lstSnapshots);

            var snapRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            var btnSaveSnap = DialogThemeHelper.CreatePrimaryButton(Loc.T("settings.snap_save_btn"));
            btnSaveSnap.Margin = new Thickness(0, 0, 8, 0);
            btnSaveSnap.Click += (s, e) =>
            {
                string snapName = InputDialog.Show(
                    Loc.T("settings.snap_name_title"),
                    Loc.T("settings.snap_name_prompt"),
                    Loc.T("settings.snap_prefix") + DateTime.Now.ToString("MM-dd HH:mm"),
                    this);
                if (!string.IsNullOrWhiteSpace(snapName) && onCreateSnapshot != null)
                {
                    if (onCreateSnapshot(snapName.Trim()))
                    {
                        RefreshSnapshotsList();
                    }
                }
            };

            var btnRestoreSnap = DialogThemeHelper.CreateSecondaryButton(Loc.T("settings.snap_restore_btn"), AppThemeMode.Light);
            btnRestoreSnap.Margin = new Thickness(0, 0, 8, 0);
            btnRestoreSnap.Click += (s, e) =>
            {
                int idx = lstSnapshots.SelectedIndex;
                if (idx >= 0 && idx < config.Snapshots.Count && onRestoreSnapshot != null)
                {
                    onRestoreSnapshot(config.Snapshots[idx]);
                }
            };

            var btnDelSnap = DialogThemeHelper.CreateSecondaryButton(Loc.T("settings.snap_del_btn"), AppThemeMode.Light);
            btnDelSnap.Click += (s, e) =>
            {
                int idx = lstSnapshots.SelectedIndex;
                if (idx >= 0 && idx < config.Snapshots.Count && onDeleteSnapshot != null)
                {
                    onDeleteSnapshot(config.Snapshots[idx]);
                    RefreshSnapshotsList();
                }
            };

            snapRow.Children.Add(btnSaveSnap);
            snapRow.Children.Add(btnRestoreSnap);
            snapRow.Children.Add(btnDelSnap);
            Grid.SetRow(snapRow, 2);
            g.Children.Add(snapRow);

            var ioRow = new WrapPanel { Orientation = Orientation.Horizontal };
            var btnExport = DialogThemeHelper.CreateSecondaryButton(Loc.T("settings.export_btn"), AppThemeMode.Light);
            btnExport.Margin = new Thickness(0, 0, 8, 4);
            btnExport.Click += (s, e) => { if (onExportJson != null) onExportJson(); };

            var btnImport = DialogThemeHelper.CreateSecondaryButton(Loc.T("settings.import_btn"), AppThemeMode.Light);
            btnImport.Margin = new Thickness(0, 0, 8, 4);
            btnImport.Click += (s, e) =>
            {
                if (onImportJson != null && onImportJson())
                {
                    // Close SettingsWindow so it doesn't hold a stale AppConfig reference
                    Close();
                }
            };

            var btnOpenDir = DialogThemeHelper.CreateSecondaryButton(Loc.T("settings.open_cfg_btn"), AppThemeMode.Light);
            btnOpenDir.Margin = new Thickness(0, 0, 8, 4);
            btnOpenDir.Click += (s, e) =>
            {
                try
                {
                    string dir = ConfigManager.GetConfigDirectory();
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    Win32Interop.OpenItem(dir, false);
                }
                catch { }
            };

            var btnRestoreDesktop = DialogThemeHelper.CreateSecondaryButton(Loc.T("settings.restore_all_btn"), AppThemeMode.Light);
            btnRestoreDesktop.Margin = new Thickness(0, 0, 0, 4);
            btnRestoreDesktop.Click += (s, e) =>
            {
                if (MessageBox.Show(Loc.T("settings.restore_all_confirm_msg"),
                    Loc.T("settings.restore_all_confirm_title"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    if (onRestoreAllDesktopItems != null) onRestoreAllDesktopItems();
                }
            };

            ioRow.Children.Add(btnExport);
            ioRow.Children.Add(btnImport);
            ioRow.Children.Add(btnOpenDir);
            ioRow.Children.Add(btnRestoreDesktop);
            Grid.SetRow(ioRow, 3);
            g.Children.Add(ioRow);

            tab.Content = g;
            return tab;
        }

        private void RefreshSnapshotsList()
        {
            lstSnapshots.Items.Clear();
            foreach (LayoutSnapshot s in config.Snapshots)
            {
                lstSnapshots.Items.Add(Loc.Tf("settings.snap_item_fmt",
                    s.Name, s.CreatedAt, s.Rects != null ? s.Rects.Count : 0, s.DisplaySignature));
            }
        }

        private void SaveToConfig(bool applyImmediately)
        {
            string selectedLangCode = cmbLanguage != null && cmbLanguage.SelectedValue != null
                ? cmbLanguage.SelectedValue.ToString()
                : config.Language;
            bool languageChanged = !string.Equals(Loc.NormalizeLanguageCode(config.Language), Loc.NormalizeLanguageCode(selectedLangCode), StringComparison.OrdinalIgnoreCase);
            config.Language = Loc.NormalizeLanguageCode(selectedLangCode);

            config.AutoStartWithWindows = chkAutoStart.IsChecked == true;
            ConfigManager.SetAutoStart(config.AutoStartWithWindows);

            bool nativeChange = (config.HideNativeDesktopIcons != (chkHideNative.IsChecked == true));
            config.HideNativeDesktopIcons = chkHideNative.IsChecked == true;
            config.RestoreDesktopIconsOnExit = chkRestoreOnExit.IsChecked == true;
            config.LockLayout = chkLockLayout.IsChecked == true;
            config.SnapToGrid = chkSnapGrid.IsChecked == true;
            config.SnapToFences = chkSnapFences.IsChecked == true;
            config.MonitorDesktopNewFiles = chkMonitorDesktop.IsChecked == true;

            config.Theme = rbLight.IsChecked == true ? AppThemeMode.Light : AppThemeMode.Dark;
            config.EnableBlur = chkEnableBlur.IsChecked == true;
            config.GlobalHeaderColorHex = string.IsNullOrWhiteSpace(txtGlobalColor.Text) ? "#2B5B9E" : txtGlobalColor.Text.Trim();
            config.GlobalBodyColorHex = string.IsNullOrWhiteSpace(txtGlobalBodyColor.Text) ? "#181C26" : txtGlobalBodyColor.Text.Trim();
            config.GlobalOpacity = sldGlobalOpacity.Value;
            config.GlobalFontSize = sldGlobalFont.Value;
            config.GlobalViewMode = (FenceViewMode)Math.Max(0, cmbGlobalView.SelectedIndex);

            config.EnableHoverUnroll = chkHoverUnroll.IsChecked == true;
            config.EnableDesktopDoubleClickToggle = chkDblClickToggle.IsChecked == true;
            config.EnableDesktopDragCreate = chkDragCreate.IsChecked == true;
            config.QuickSearchHotkey = cmbSearchHotkey.SelectedItem as string ?? "Alt+Space";
            config.NewFenceHotkey = string.IsNullOrWhiteSpace(txtNewFenceHotkey.Text) ? "Ctrl+Alt+N" : txtNewFenceHotkey.Text.Trim();
            config.ToggleHideHotkey = string.IsNullOrWhiteSpace(txtToggleHotkey.Text) ? "Ctrl+Alt+H" : txtToggleHotkey.Text.Trim();

            if (applyImmediately && onApplySettings != null)
            {
                onApplySettings(nativeChange, languageChanged);
            }
        }
    }

    public class SearchResultEntry
    {
        public string FenceTitle { get; set; }
        public string DisplayName { get; set; }
        public string TargetPath { get; set; }
    }

    public class QuickSearchWindow : Window
    {
        private readonly AppConfig config;
        private readonly List<SearchResultEntry> allEntries;
        private TextBox txtQuery;
        private ListBox lstResults;
        private TextBlock lblStatus;
        private bool isPreviewMode = false;
        private bool suppressDeactivateClose = false;

        public QuickSearchWindow(AppConfig config, List<SearchResultEntry> allEntries, bool isPreviewMode)
        {
            this.config = config;
            this.allEntries = allEntries ?? new List<SearchResultEntry>();
            this.isPreviewMode = isPreviewMode;

            Title = Loc.T("search.title");
            Width = 580;
            Height = 410;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;

            BuildUi();

            if (!isPreviewMode)
            {
                Deactivated += (s, e) =>
                {
                    if (!suppressDeactivateClose)
                    {
                        try { Close(); } catch { }
                    }
                };
            }

            PreviewKeyDown += OnWindowKeyDown;
            Loaded += (s, e) =>
            {
                txtQuery.Focus();
                FilterResults();
            };
        }

        private void BuildUi()
        {
            bool isDark = config.Theme == AppThemeMode.Dark;
            var root = new Border
            {
                CornerRadius = new CornerRadius(0),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromArgb(140, 96, 165, 250)),
                Background = isDark
                    ? new SolidColorBrush(Color.FromArgb(245, 22, 27, 38))
                    : new SolidColorBrush(Color.FromArgb(248, 248, 250, 253)),
                Padding = new Thickness(14)
            };

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var searchBoxBorder = new Border
            {
                CornerRadius = new CornerRadius(0),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromArgb(90, 148, 163, 184)),
                Background = isDark ? new SolidColorBrush(Color.FromRgb(33, 40, 56)) : Brushes.White,
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 0, 10)
            };

            var searchDock = new DockPanel();
            Brush iconStroke = isDark ? Brushes.White : new SolidColorBrush(Color.FromRgb(30, 41, 59));
            var iconCanvas = new Canvas { Width = 16, Height = 16, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            var circle = new System.Windows.Shapes.Ellipse { Width = 11, Height = 11, Fill = Brushes.Transparent, Stroke = iconStroke, StrokeThickness = 1.8 };
            Canvas.SetLeft(circle, 1);
            Canvas.SetTop(circle, 1);
            var handle = new System.Windows.Shapes.Line { X1 = 10.5, Y1 = 10.5, X2 = 15, Y2 = 15, Stroke = iconStroke, StrokeThickness = 1.9, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            iconCanvas.Children.Add(circle);
            iconCanvas.Children.Add(handle);
            DockPanel.SetDock(iconCanvas, Dock.Left);

            txtQuery = new TextBox
            {
                FontSize = 15,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                Foreground = isDark ? Brushes.White : new SolidColorBrush(Color.FromRgb(20, 25, 35)),
                CaretBrush = isDark ? Brushes.White : Brushes.Black,
                VerticalAlignment = VerticalAlignment.Center
            };
            txtQuery.TextChanged += (s, e) => FilterResults();

            searchDock.Children.Add(iconCanvas);
            searchDock.Children.Add(txtQuery);
            searchBoxBorder.Child = searchDock;
            Grid.SetRow(searchBoxBorder, 0);
            grid.Children.Add(searchBoxBorder);

            lstResults = new ListBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 0, 0, 8)
            };
            lstResults.MouseDoubleClick += (s, e) => OpenSelected(false);
            Grid.SetRow(lstResults, 1);
            grid.Children.Add(lstResults);

            lblStatus = new TextBlock
            {
                Text = Loc.T("search.status"),
                FontSize = 11.5,
                Opacity = 0.72,
                Foreground = isDark ? Brushes.White : new SolidColorBrush(Color.FromRgb(30, 41, 59))
            };
            Grid.SetRow(lblStatus, 2);
            grid.Children.Add(lblStatus);

            root.Child = grid;
            Content = root;
        }

        private void FilterResults()
        {
            string q = txtQuery.Text.Trim();
            IEnumerable<SearchResultEntry> matches = allEntries;
            if (!string.IsNullOrEmpty(q))
            {
                matches = matches.Where(it =>
                    (!string.IsNullOrEmpty(it.DisplayName) && it.DisplayName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(it.TargetPath) && it.TargetPath.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(it.FenceTitle) && it.FenceTitle.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0));
            }

            List<SearchResultEntry> list = matches.Take(35).ToList();
            lstResults.Items.Clear();

            bool isDark = config.Theme == AppThemeMode.Dark;
            foreach (SearchResultEntry entry in list)
            {
                var row = new DockPanel { Margin = new Thickness(2, 3, 2, 3), Tag = entry };
                var img = new Image
                {
                    Source = ShellIconCache.GetIcon(entry.TargetPath),
                    Width = 24,
                    Height = 24,
                    Margin = new Thickness(0, 0, 10, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                DockPanel.SetDock(img, Dock.Left);

                var badge = new TextBlock
                {
                    Text = "[" + entry.FenceTitle + "]",
                    FontSize = 11.5,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = new SolidColorBrush(Color.FromRgb(96, 165, 250)),
                    Margin = new Thickness(8, 0, 0, 0)
                };
                DockPanel.SetDock(badge, Dock.Right);

                var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                stack.Children.Add(new TextBlock
                {
                    Text = entry.DisplayName,
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = isDark ? Brushes.White : new SolidColorBrush(Color.FromRgb(20, 25, 35))
                });
                stack.Children.Add(new TextBlock
                {
                    Text = entry.TargetPath,
                    FontSize = 11,
                    Opacity = 0.65,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Foreground = isDark ? Brushes.White : new SolidColorBrush(Color.FromRgb(30, 41, 59))
                });

                row.Children.Add(img);
                row.Children.Add(badge);
                row.Children.Add(stack);

                var lbi = new ListBoxItem { Content = row, Tag = entry, Padding = new Thickness(6, 4, 6, 4) };
                lstResults.Items.Add(lbi);
            }

            if (lstResults.Items.Count > 0)
            {
                lstResults.SelectedIndex = 0;
            }
        }

        private void OnWindowKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
            else if (e.Key == Key.Down && lstResults.Items.Count > 0)
            {
                lstResults.SelectedIndex = Math.Min(lstResults.Items.Count - 1, lstResults.SelectedIndex + 1);
                lstResults.ScrollIntoView(lstResults.SelectedItem);
                e.Handled = true;
            }
            else if (e.Key == Key.Up && lstResults.Items.Count > 0)
            {
                lstResults.SelectedIndex = Math.Max(0, lstResults.SelectedIndex - 1);
                lstResults.ScrollIntoView(lstResults.SelectedItem);
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                bool openLocation = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
                OpenSelected(openLocation);
                e.Handled = true;
            }
        }

        private void OpenSelected(bool openLocation)
        {
            var lbi = lstResults.SelectedItem as ListBoxItem;
            if (lbi == null) return;
            var entry = lbi.Tag as SearchResultEntry;
            if (entry == null) return;

            suppressDeactivateClose = true;
            try
            {
                if (openLocation)
                {
                    Win32Interop.OpenFileLocation(entry.TargetPath);
                }
                else
                {
                    Win32Interop.OpenItem(entry.TargetPath, false);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(Loc.Tf("search.open_failed", ex.Message), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                suppressDeactivateClose = false;
            }

            if (!isPreviewMode)
            {
                try { Close(); } catch { }
            }
        }
    }

    public class HelpGuideWindow : Window
    {
        private readonly AppConfig config;
        private readonly Action onSave;
        private CheckBox chkDontShowAgain;

        public HelpGuideWindow(AppConfig config, Action onSave)
        {
            this.config = config ?? new AppConfig();
            this.onSave = onSave;

            Title = Loc.T("help.title");
            Width = 600;
            Height = 560;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;
            DialogThemeHelper.ApplyDialogTheme(this, AppThemeMode.Light);

            BuildUi();
        }

        private void BuildUi()
        {
            var outer = new Grid { Margin = new Thickness(18) };
            outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var headerPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            headerPanel.Children.Add(new TextBlock
            {
                Text = Loc.T("help.heading"),
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(30, 58, 138))
            });
            headerPanel.Children.Add(new TextBlock
            {
                Text = Loc.T("help.subheading"),
                FontSize = 12.5,
                Opacity = 0.78,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 0)
            });
            Grid.SetRow(headerPanel, 0);
            outer.Children.Add(headerPanel);

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(0, 0, 0, 12)
            };
            var contentPanel = new StackPanel();

            AddSection(contentPanel, Loc.T("help.s1.title"), Loc.T("help.s1.body"));
            AddSection(contentPanel, Loc.T("help.s2.title"), Loc.T("help.s2.body"));
            AddSection(contentPanel, Loc.T("help.s3.title"), Loc.T("help.s3.body"));
            AddSection(contentPanel, Loc.T("help.s4.title"), Loc.T("help.s4.body"));

            scroll.Content = contentPanel;
            Grid.SetRow(scroll, 1);
            outer.Children.Add(scroll);

            var bottom = new DockPanel { LastChildFill = false };
            chkDontShowAgain = new CheckBox
            {
                Content = Loc.T("help.dont_show"),
                IsChecked = !config.ShowWelcomeOnStartup,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = Foreground
            };
            DockPanel.SetDock(chkDontShowAgain, Dock.Left);

            var btnClose = DialogThemeHelper.CreatePrimaryButton(Loc.T("help.start_btn"));
            btnClose.IsDefault = true;
            btnClose.Click += (s, e) => { Close(); };
            DockPanel.SetDock(btnClose, Dock.Right);

            bottom.Children.Add(chkDontShowAgain);
            bottom.Children.Add(btnClose);
            Grid.SetRow(bottom, 2);
            outer.Children.Add(bottom);

            Content = outer;
            Closing += (s, e) =>
            {
                config.ShowWelcomeOnStartup = !(chkDontShowAgain.IsChecked == true);
                if (onSave != null) onSave();
            };
        }

        private void AddSection(StackPanel parent, string title, string body)
        {
            var card = new Border
            {
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(219, 226, 236)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 10)
            };
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(37, 99, 235)),
                Margin = new Thickness(0, 0, 0, 5)
            });
            stack.Children.Add(new TextBlock
            {
                Text = body,
                FontSize = 12.2,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 20,
                Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59))
            });
            card.Child = stack;
            parent.Children.Add(card);
        }
    }
}
