using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

namespace DeskCategory
{
    public class FenceManager : IFenceHost, IDisposable
    {
        private const int HotkeySearchId = 9001;
        private const int HotkeyNewFenceId = 9002;
        private const int HotkeyToggleHideId = 9003;

        private readonly Application app;
        private AppConfig config;
        private readonly List<FenceWindow> windows = new List<FenceWindow>();
        private readonly Dictionary<string, InternalDragPayload> dragPayloads =
            new Dictionary<string, InternalDragPayload>(StringComparer.Ordinal);

        private WinForms.NotifyIcon trayIcon;
        private Icon trayIconGdi;
        private WinForms.ContextMenuStrip trayMenu;
        private WinForms.ToolStripMenuItem miTrayHideFences;
        private WinForms.ToolStripMenuItem miTrayLockLayout;
        private WinForms.ToolStripMenuItem miTrayHideNativeIcons;

        private DesktopHookService desktopHook;
        private DesktopNewFileWatcher desktopWatcher;
        private HwndSource hotkeySource;
        private QuickSearchWindow activeQuickSearch;

        private bool fencesHidden = false;
        private bool weHidNativeIcons = false;
        private bool internalDropHandled = false;
        private volatile bool isDisposed = false;
        private string currentDisplaySignature;

        public FenceManager(Application app)
        {
            this.app = app;
        }

        public void Start()
        {
            bool isFirstRun;
            config = ConfigManager.Load(out isFirstRun);
            Loc.SetLanguage(config.Language);
            currentDisplaySignature = ConfigManager.GetCurrentDisplaySignature();

            if (!isFirstRun)
            {
                ApplyDisplaySignatureLayoutIfSaved();
            }

            CreateAllFenceWindows();
            SetupTrayIcon();
            SetupDesktopHook();
            SetupDesktopWatcher();
            SetupHotkeys();

            if (config.HideNativeDesktopIcons)
            {
                Win32Interop.SetNativeDesktopIconsVisible(false);
                weHidNativeIcons = true;
            }

            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

            bool shouldShowWelcome = config.ShowWelcomeOnStartup;
            bool shouldAutoSmartCategorize = (isFirstRun && config.Fences.Count == 0);

            if (shouldShowWelcome || shouldAutoSmartCategorize)
            {
                app.Dispatcher.BeginInvoke((Action)(() =>
                {
                    if (isDisposed) return;
                    if (shouldShowWelcome)
                    {
                        OpenHelpGuide();
                    }
                    if (!isDisposed && shouldAutoSmartCategorize && config.Fences.Count == 0)
                    {
                        OpenImportWizard();
                        SaveConfig();
                    }
                }), DispatcherPriority.ApplicationIdle);
            }
        }

        public void EmergencyRestoreOnCrash()
        {
            try
            {
                if (desktopHook != null) desktopHook.Stop();
            }
            catch { }

            try
            {
                if (weHidNativeIcons && (config == null || config.RestoreDesktopIconsOnExit))
                {
                    Win32Interop.SetNativeDesktopIconsVisible(true);
                }
            }
            catch { }
        }

        private void ApplyDisplaySignatureLayoutIfSaved()
        {
            List<FenceLayoutRect> saved;
            if (config.DisplayLayouts != null &&
                config.DisplayLayouts.TryGetValue(currentDisplaySignature, out saved))
            {
                ConfigManager.ApplyLayoutRects(config.Fences, saved);
            }
        }

        private void CreateAllFenceWindows()
        {
            foreach (FenceModel model in config.Fences)
            {
                ClampModelIntoWorkArea(model);
                CreateFenceWindow(model);
            }
        }

        private void ClampModelIntoWorkArea(FenceModel model)
        {
            double vLeft = SystemParameters.VirtualScreenLeft;
            double vTop = SystemParameters.VirtualScreenTop;
            double vRight = vLeft + SystemParameters.VirtualScreenWidth;
            double vBottom = vTop + SystemParameters.VirtualScreenHeight;

            if (double.IsNaN(model.Width) || model.Width < 200) model.Width = 320;
            if (double.IsNaN(model.ExpandedHeight) || model.ExpandedHeight < 140) model.ExpandedHeight = 260;

            if (double.IsNaN(model.Left) || model.Left + 80 > vRight || model.Left < vLeft - model.Width + 80)
            {
                model.Left = SystemParameters.WorkArea.Left + 32;
            }
            if (double.IsNaN(model.Top) || model.Top + 36 > vBottom || model.Top < vTop)
            {
                model.Top = SystemParameters.WorkArea.Top + 32;
            }
        }

        private FenceWindow CreateFenceWindow(FenceModel model)
        {
            var win = new FenceWindow(model, config, this, false);
            win.UpdateLockState();
            windows.Add(win);
            if (!fencesHidden)
            {
                win.Show();
            }
            return win;
        }

        #region Tray Icon & Menu

        private void SetupTrayIcon()
        {
            if (trayIcon == null)
            {
                trayIconGdi = CreateTrayGridIcon();
                trayIcon = new WinForms.NotifyIcon
                {
                    Icon = trayIconGdi,
                    Visible = true
                };
                trayIcon.DoubleClick += (s, e) => OpenQuickSearch();
            }

            RebuildTrayMenu();
        }

        private void RebuildTrayMenu()
        {
            if (trayIcon == null) return;
            trayIcon.Text = Loc.T("tray.tooltip");

            var oldMenu = trayMenu;
            var menu = new WinForms.ContextMenuStrip();

            menu.Items.Add(Loc.T("tray.new_virtual"), null, (s, e) => CreateNewFenceInteractive(FenceKind.Virtual, null));
            menu.Items.Add(Loc.T("tray.new_portal"), null, (s, e) => CreateNewFenceInteractive(FenceKind.FolderPortal, null));
            menu.Items.Add(Loc.Tf("tray.quick_search", config.QuickSearchHotkey), null, (s, e) => OpenQuickSearch());
            menu.Items.Add(new WinForms.ToolStripSeparator());

            miTrayHideFences = new WinForms.ToolStripMenuItem(Loc.T("tray.hide_fences")) { CheckOnClick = false };
            miTrayHideFences.Click += (s, e) => ToggleAllFencesVisibility();
            menu.Items.Add(miTrayHideFences);

            miTrayLockLayout = new WinForms.ToolStripMenuItem(Loc.T("tray.lock_layout")) { Checked = config.LockLayout };
            miTrayLockLayout.Click += (s, e) => SetLockLayout(!config.LockLayout);
            menu.Items.Add(miTrayLockLayout);

            miTrayHideNativeIcons = new WinForms.ToolStripMenuItem(Loc.T("tray.hide_native"))
            {
                Checked = !Win32Interop.AreNativeDesktopIconsVisible()
            };
            miTrayHideNativeIcons.Click += (s, e) => ToggleNativeDesktopIcons();
            menu.Items.Add(miTrayHideNativeIcons);

            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add(Loc.T("tray.import_wizard"), null, (s, e) => OpenImportWizard());
            menu.Items.Add(Loc.T("tray.save_snapshot"), null, (s, e) => PromptSaveSnapshot());

            var miLang = new WinForms.ToolStripMenuItem(Loc.T("tray.language"));
            foreach (LanguageOption lo in Loc.GetSupportedLanguages())
            {
                LanguageOption captured = lo;
                var sub = new WinForms.ToolStripMenuItem(captured.DisplayName)
                {
                    Checked = string.Equals(Loc.CurrentLanguage, captured.Code, StringComparison.OrdinalIgnoreCase)
                };
                sub.Click += (s, e) =>
                {
                    config.Language = captured.Code;
                    ApplyLanguageChanged();
                };
                miLang.DropDownItems.Add(sub);
            }
            menu.Items.Add(miLang);

            menu.Items.Add(Loc.T("tray.settings"), null, (s, e) => OpenSettings());
            menu.Items.Add(Loc.T("tray.help"), null, (s, e) => OpenHelpGuide());
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add(Loc.T("tray.exit"), null, (s, e) => ExitApplication());

            menu.Opening += (s, e) =>
            {
                miTrayHideFences.Text = fencesHidden ? Loc.T("tray.show_fences") : Loc.T("tray.hide_fences");
                miTrayLockLayout.Checked = config.LockLayout;
                miTrayHideNativeIcons.Checked = !Win32Interop.AreNativeDesktopIconsVisible();
            };

            trayMenu = menu;
            trayIcon.ContextMenuStrip = trayMenu;
            if (oldMenu != null)
            {
                try { oldMenu.Dispose(); } catch { }
            }
        }

        private Icon CreateTrayGridIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (var bgBrush = new SolidBrush(Color.FromArgb(37, 99, 235)))
                using (var pen = new Pen(Color.White, 2f))
                {
                    g.FillRectangle(bgBrush, 2, 2, 28, 28);
                    g.DrawRectangle(pen, 5, 5, 9, 9);
                    g.DrawRectangle(pen, 18, 5, 9, 9);
                    g.DrawRectangle(pen, 5, 18, 9, 9);
                    g.DrawRectangle(pen, 18, 18, 9, 9);
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    Win32Interop.DestroyIcon(hIcon);
                }
            }
        }

        #endregion

        #region Desktop Hook & Drag-to-Create

        private void SetupDesktopHook()
        {
            desktopHook = new DesktopHookService(app.Dispatcher);
            desktopHook.EnableDoubleClickToggle = config.EnableDesktopDoubleClickToggle;
            desktopHook.EnableDragCreate = config.EnableDesktopDragCreate;

            desktopHook.DesktopBlankDoubleClicked += (s, e) => ToggleAllFencesVisibility();
            desktopHook.DesktopDragCompleted += OnDesktopDragCompleted;
            desktopHook.Start();
        }

        private void OnDesktopDragCompleted(object sender, DesktopDragSelectionEventArgs e)
        {
            if (isDisposed) return;
            List<string> capturedPaths = Win32Interop.FindDesktopPathsInScreenRect(e.ScreenRectPx);

            var menu = new ContextMenu();
            string virtualLabel = capturedPaths.Count > 0
                ? Loc.Tf("drag.create_with_count", capturedPaths.Count)
                : Loc.T("drag.create_empty");

            var miVirtual = new MenuItem { Header = virtualLabel };
            miVirtual.Click += (s, args) => CreateFenceFromDragSelection(e.ScreenRectDip, capturedPaths);

            var miPortal = new MenuItem { Header = Loc.T("drag.create_portal") };
            miPortal.Click += (s, args) => CreateNewFenceInteractive(FenceKind.FolderPortal, e.ScreenRectDip);

            var miCancel = new MenuItem { Header = Loc.T("common.cancel") };
            menu.Items.Add(miVirtual);
            menu.Items.Add(miPortal);
            menu.Items.Add(new Separator());
            menu.Items.Add(miCancel);
            menu.IsOpen = true;
        }

        private void CreateFenceFromDragSelection(Rect boundsDip, List<string> capturedPaths)
        {
            string input = InputDialog.Show(
                Loc.T("drag.new_title"),
                Loc.T("drag.new_prompt"),
                Loc.Tf("common.new_category_fmt", config.Fences.Count + 1),
                null);
            if (string.IsNullOrWhiteSpace(input)) return;

            var model = new FenceModel
            {
                Title = input.Trim(),
                Kind = FenceKind.Virtual,
                Left = boundsDip.Left,
                Top = boundsDip.Top,
                Width = Math.Max(220, boundsDip.Width),
                Height = Math.Max(180, boundsDip.Height),
                ExpandedHeight = Math.Max(180, boundsDip.Height)
            };

            if (capturedPaths != null && capturedPaths.Count > 0)
            {
                foreach (string p in capturedPaths)
                {
                    if (!Win32Interop.IsSafeLocalOrShellPath(p)) continue;
                    if (Win32Interop.IsShellClsidPath(p))
                    {
                        string clsid = Win32Interop.ExtractClsidFromShellPath(p);
                        model.Items.Add(new FenceItemModel
                        {
                            TargetPath = p,
                            DisplayName = Win32Interop.GetShellClsidDisplayName(p),
                            OriginalDesktopPath = p
                        });
                        Win32Interop.SetSystemDesktopIconVisible(clsid, false);
                        continue;
                    }

                    string errMsg;
                    string finalPath = ConfigManager.MoveFromDesktopToStorage(p, out errMsg);
                    string origPath = string.Equals(finalPath, p, StringComparison.OrdinalIgnoreCase) ? null : p;
                    model.Items.Add(new FenceItemModel
                    {
                        TargetPath = finalPath,
                        DisplayName = Win32Interop.GetCleanDisplayName(p),
                        OriginalDesktopPath = origPath
                    });
                    if (!string.IsNullOrEmpty(errMsg))
                    {
                        NotifyInfo(errMsg);
                    }
                }
            }

            if (fencesHidden) ToggleAllFencesVisibility();
            config.Fences.Add(model);
            CreateFenceWindow(model);
            SaveConfig();
        }

        #endregion

        #region Desktop Watcher & Hotkeys

        private void SetupDesktopWatcher()
        {
            desktopWatcher = new DesktopNewFileWatcher(app.Dispatcher);
            desktopWatcher.NewDesktopFilesDetected += OnNewDesktopFilesDetected;
            desktopWatcher.SetEnabled(config.MonitorDesktopNewFiles);
        }

        private void OnNewDesktopFilesDetected(object sender, List<string> paths)
        {
            if (isDisposed || config == null) return;
            foreach (string path in paths)
            {
                if (!Win32Interop.IsSafeLocalDirectoryPath(path)) continue;
                bool exists = config.Fences.Any(f => f.Kind == FenceKind.Virtual &&
                    f.Items.Any(it => string.Equals(it.TargetPath, path, StringComparison.OrdinalIgnoreCase)));
                if (exists) continue;

                AutoRuleModel rule = AutoCategorizer.ClassifyPath(path, config.AutoRules);
                FenceWindow targetWin = windows.FirstOrDefault(w =>
                    w.Model.Kind == FenceKind.Virtual &&
                    string.Equals(w.Model.Title, rule.CategoryName, StringComparison.OrdinalIgnoreCase));

                string finalPath = path;
                string origPath = null;
                if (ConfigManager.IsPathOnWindowsDesktop(path))
                {
                    string errMsg;
                    finalPath = ConfigManager.MoveFromDesktopToStorage(path, out errMsg);
                    if (!string.Equals(finalPath, path, StringComparison.OrdinalIgnoreCase))
                    {
                        origPath = path;
                    }
                }

                if (targetWin == null)
                {
                    List<FenceModel> built = AutoCategorizer.BuildAutoCategorizedFences(
                        new List<CategorizedGroup>
                        {
                            new CategorizedGroup { Rule = rule, Paths = new List<string> { finalPath } }
                        },
                        config,
                        SystemParameters.WorkArea);
                    if (built.Count > 0)
                    {
                        if (built[0].Items.Count > 0)
                        {
                            built[0].Items[0].DisplayName = Win32Interop.GetCleanDisplayName(path);
                            built[0].Items[0].OriginalDesktopPath = origPath;
                        }
                        config.Fences.Add(built[0]);
                        CreateFenceWindow(built[0]);
                    }
                }
                else
                {
                    targetWin.AddVirtualPathIfMissing(finalPath, Win32Interop.GetCleanDisplayName(path), origPath);
                    targetWin.RefreshItems();
                }
            }
            SaveConfig();
        }

        private void SetupHotkeys()
        {
            if (hotkeySource == null)
            {
                var p = new HwndSourceParameters("DeskCategoryHotkeyHost")
                {
                    Width = 0,
                    Height = 0,
                    WindowStyle = 0
                };
                hotkeySource = new HwndSource(p);
                hotkeySource.AddHook(HotkeyWndProc);
            }

            RegisterConfiguredHotkeys();
        }

        private void RegisterConfiguredHotkeys()
        {
            if (hotkeySource == null || hotkeySource.IsDisposed) return;
            IntPtr hwnd = hotkeySource.Handle;
            Win32Interop.UnregisterHotKey(hwnd, HotkeySearchId);
            Win32Interop.UnregisterHotKey(hwnd, HotkeyNewFenceId);
            Win32Interop.UnregisterHotKey(hwnd, HotkeyToggleHideId);

            uint mod, vk;
            if (Win32Interop.ParseHotkeyString(config.QuickSearchHotkey, out mod, out vk))
            {
                Win32Interop.RegisterHotKey(hwnd, HotkeySearchId, mod, vk);
            }
            if (Win32Interop.ParseHotkeyString(config.NewFenceHotkey, out mod, out vk))
            {
                Win32Interop.RegisterHotKey(hwnd, HotkeyNewFenceId, mod, vk);
            }
            if (Win32Interop.ParseHotkeyString(config.ToggleHideHotkey, out mod, out vk))
            {
                Win32Interop.RegisterHotKey(hwnd, HotkeyToggleHideId, mod, vk);
            }
        }

        private IntPtr HotkeyWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            try
            {
                if (msg == Win32Interop.WM_HOTKEY && !isDisposed)
                {
                    int id = unchecked((int)wParam.ToInt64());
                    if (id == HotkeySearchId)
                    {
                        OpenQuickSearch();
                        handled = true;
                    }
                    else if (id == HotkeyNewFenceId)
                    {
                        CreateNewFenceInteractive(FenceKind.Virtual, null);
                        handled = true;
                    }
                    else if (id == HotkeyToggleHideId)
                    {
                        ToggleAllFencesVisibility();
                        handled = true;
                    }
                }
            }
            catch { }
            return IntPtr.Zero;
        }

        #endregion

        #region Core Actions & IFenceHost

        public void SaveConfig()
        {
            if (config == null || isDisposed) return;
            if (config.DisplayLayouts == null)
            {
                config.DisplayLayouts = new Dictionary<string, List<FenceLayoutRect>>(StringComparer.OrdinalIgnoreCase);
            }
            config.DisplayLayouts[currentDisplaySignature ?? "DEFAULT"] = ConfigManager.CaptureLayoutRects(config.Fences);
            ConfigManager.Save(config);
        }

        public FenceWindow FindFenceWindow(string fenceId)
        {
            return windows.FirstOrDefault(w => string.Equals(w.Model.Id, fenceId, StringComparison.OrdinalIgnoreCase));
        }

        public System.Windows.Point SnapFencePosition(FenceWindow moving, Rect candidate)
        {
            const double snapDist = 12.0;
            double bestX = candidate.Left;
            double bestY = candidate.Top;

            foreach (FenceWindow other in windows)
            {
                if (other == moving || !other.IsVisible) continue;
                Rect r = new Rect(other.Left, other.Top, other.Width, other.Height);

                if (Math.Abs(candidate.Left - r.Left) < snapDist) bestX = r.Left;
                else if (Math.Abs(candidate.Right - r.Right) < snapDist) bestX = r.Right - candidate.Width;
                else if (Math.Abs(candidate.Left - r.Right) < snapDist) bestX = r.Right;
                else if (Math.Abs(candidate.Right - r.Left) < snapDist) bestX = r.Left - candidate.Width;

                if (Math.Abs(candidate.Top - r.Top) < snapDist) bestY = r.Top;
                else if (Math.Abs(candidate.Bottom - r.Bottom) < snapDist) bestY = r.Bottom - candidate.Height;
                else if (Math.Abs(candidate.Top - r.Bottom) < snapDist) bestY = r.Bottom;
                else if (Math.Abs(candidate.Bottom - r.Top) < snapDist) bestY = r.Top - candidate.Height;
            }

            return new System.Windows.Point(bestX, bestY);
        }

        public void OpenFenceStyleDialog(FenceWindow fenceWindow)
        {
            FenceKind oldKind = fenceWindow.Model.Kind;
            string oldPortalPath = fenceWindow.Model.PortalPath ?? string.Empty;

            var dlg = new FenceStyleDialog(fenceWindow.Model, config);
            if (dlg.ShowDialog() == true)
            {
                bool portalChanged = (oldKind != fenceWindow.Model.Kind) ||
                    !string.Equals(oldPortalPath, fenceWindow.Model.PortalPath ?? string.Empty, StringComparison.OrdinalIgnoreCase);

                if (portalChanged)
                {
                    FenceModel m = fenceWindow.Model;
                    windows.Remove(fenceWindow);
                    fenceWindow.Close();
                    CreateFenceWindow(m);
                }
                else
                {
                    fenceWindow.ApplyThemeAndStyle();
                }
                SaveConfig();
            }
        }

        public void CreateNewFenceInteractive(FenceKind kind, Rect? customBounds)
        {
            string portalPath = string.Empty;
            string defaultTitle = Loc.T("common.new_category_default");

            if (kind == FenceKind.FolderPortal)
            {
                using (var dlg = new WinForms.FolderBrowserDialog())
                {
                    dlg.Description = Loc.T("portal.browse_desc");
                    if (dlg.ShowDialog() != WinForms.DialogResult.OK || string.IsNullOrWhiteSpace(dlg.SelectedPath))
                    {
                        return;
                    }
                    if (!Win32Interop.IsSafeLocalDirectoryPath(dlg.SelectedPath))
                    {
                        MessageBox.Show(Loc.T("style.invalid_portal"), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    portalPath = dlg.SelectedPath;
                    defaultTitle = Win32Interop.SafeGetFileName(portalPath);
                    if (string.IsNullOrEmpty(defaultTitle)) defaultTitle = portalPath;
                }
            }
            else
            {
                string input = InputDialog.Show(
                    Loc.T("new_virtual.title"),
                    Loc.T("new_virtual.prompt"),
                    Loc.Tf("common.new_category_fmt", config.Fences.Count + 1),
                    null);
                if (string.IsNullOrWhiteSpace(input)) return;
                defaultTitle = input.Trim();
            }

            Rect wa = SystemParameters.WorkArea;
            double offset = (config.Fences.Count % 6) * 28;
            Rect bounds = customBounds ?? new Rect(wa.Left + 80 + offset, wa.Top + 80 + offset, 340, 260);

            var model = new FenceModel
            {
                Title = defaultTitle,
                Kind = kind,
                PortalPath = portalPath,
                Left = bounds.Left,
                Top = bounds.Top,
                Width = Math.Max(220, bounds.Width),
                Height = Math.Max(180, bounds.Height),
                ExpandedHeight = Math.Max(180, bounds.Height)
            };

            if (fencesHidden) ToggleAllFencesVisibility();

            config.Fences.Add(model);
            CreateFenceWindow(model);
            SaveConfig();
        }

        public void RemoveFence(FenceWindow fenceWindow)
        {
            if (fenceWindow.Model.Kind == FenceKind.Virtual)
            {
                foreach (FenceItemModel item in fenceWindow.Model.Items)
                {
                    if (Win32Interop.IsShellClsidPath(item.TargetPath))
                    {
                        Win32Interop.SetSystemDesktopIconVisible(Win32Interop.ExtractClsidFromShellPath(item.TargetPath), true);
                    }
                    else if (ConfigManager.IsPathInDesktopStorage(item.TargetPath))
                    {
                        string restored;
                        ConfigManager.RestoreFromStorageToDesktop(item.TargetPath, item.OriginalDesktopPath, out restored);
                    }
                }
            }
            windows.Remove(fenceWindow);
            config.Fences.Remove(fenceWindow.Model);
            fenceWindow.Close();
            SaveConfig();
        }

        public void NotifyInfo(string message)
        {
            if (trayIcon != null && !string.IsNullOrWhiteSpace(message))
            {
                try
                {
                    trayIcon.ShowBalloonTip(3500, Loc.T("common.tip_title"), message, WinForms.ToolTipIcon.Info);
                }
                catch { }
            }
        }

        public void BeginInternalItemDrag()
        {
            internalDropHandled = false;
        }

        public void MarkInternalDropHandled()
        {
            internalDropHandled = true;
        }

        public bool WasInternalDropHandled()
        {
            return internalDropHandled;
        }

        public string RegisterInternalDragPayload(string sourceFenceId, string itemId, string targetPath)
        {
            dragPayloads.Clear();
            string token = Guid.NewGuid().ToString("N");
            dragPayloads[token] = new InternalDragPayload
            {
                SourceFenceId = sourceFenceId,
                ItemId = itemId,
                TargetPath = targetPath
            };
            return token;
        }

        public InternalDragPayload ConsumeInternalDragPayload(string token)
        {
            if (string.IsNullOrEmpty(token)) return null;
            InternalDragPayload payload;
            if (dragPayloads.TryGetValue(token, out payload))
            {
                dragPayloads.Remove(token);
                return payload;
            }
            return null;
        }

        public bool IsScreenPointOverAnyFence(Win32Interop.POINT screenPtPx)
        {
            foreach (FenceWindow w in windows)
            {
                if (!w.IsVisible) continue;
                try
                {
                    double dpiX = 1.0, dpiY = 1.0;
                    PresentationSource src = PresentationSource.FromVisual(w);
                    if (src != null && src.CompositionTarget != null)
                    {
                        dpiX = src.CompositionTarget.TransformToDevice.M11;
                        dpiY = src.CompositionTarget.TransformToDevice.M22;
                    }
                    double leftPx = w.Left * dpiX;
                    double topPx = w.Top * dpiY;
                    double rightPx = (w.Left + w.ActualWidth) * dpiX;
                    double bottomPx = (w.Top + w.ActualHeight) * dpiY;
                    if (screenPtPx.X >= leftPx && screenPtPx.X <= rightPx &&
                        screenPtPx.Y >= topPx && screenPtPx.Y <= bottomPx)
                    {
                        return true;
                    }
                }
                catch { }
            }
            return false;
        }

        public void SetLockLayout(bool locked)
        {
            config.LockLayout = locked;
            foreach (FenceWindow w in windows)
            {
                w.UpdateLockState();
            }
            SaveConfig();
        }

        public void ToggleAllFencesVisibility()
        {
            fencesHidden = !fencesHidden;
            foreach (FenceWindow w in windows)
            {
                if (fencesHidden)
                {
                    w.Hide();
                }
                else
                {
                    w.Show();
                    IntPtr hwnd = new WindowInteropHelper(w).Handle;
                    Win32Interop.SendToDesktopBottom(hwnd);
                }
            }
        }

        private void ToggleNativeDesktopIcons()
        {
            bool currentlyVisible = Win32Interop.AreNativeDesktopIconsVisible();
            bool nextVisible = !currentlyVisible;
            Win32Interop.SetNativeDesktopIconsVisible(nextVisible);
            config.HideNativeDesktopIcons = !nextVisible;
            weHidNativeIcons = !nextVisible;
            SaveConfig();
        }

        private void OpenImportWizard()
        {
            var wiz = new ImportDesktopWizard(config);
            if (wiz.ShowDialog() == true && wiz.SelectedGroups.Count > 0)
            {
                List<FenceModel> created = AutoCategorizer.BuildAutoCategorizedFences(
                    wiz.SelectedGroups,
                    config,
                    SystemParameters.WorkArea);

                if (fencesHidden) ToggleAllFencesVisibility();

                foreach (FenceModel m in created)
                {
                    if (wiz.MoveDesktopItemsOnImport)
                    {
                        foreach (FenceItemModel item in m.Items)
                        {
                            if (Win32Interop.IsShellClsidPath(item.TargetPath))
                            {
                                string clsid = Win32Interop.ExtractClsidFromShellPath(item.TargetPath);
                                Win32Interop.SetSystemDesktopIconVisible(clsid, false);
                                item.OriginalDesktopPath = item.TargetPath;
                            }
                            else if (ConfigManager.IsPathOnWindowsDesktop(item.TargetPath))
                            {
                                string errMsg;
                                string moved = ConfigManager.MoveFromDesktopToStorage(item.TargetPath, out errMsg);
                                if (!string.Equals(moved, item.TargetPath, StringComparison.OrdinalIgnoreCase))
                                {
                                    item.OriginalDesktopPath = item.TargetPath;
                                    item.TargetPath = moved;
                                }
                            }
                        }
                    }
                    config.Fences.Add(m);
                    CreateFenceWindow(m);
                }

                if (wiz.HideNativeIconsAfterImport)
                {
                    Win32Interop.SetNativeDesktopIconsVisible(false);
                    config.HideNativeDesktopIcons = true;
                    weHidNativeIcons = true;
                }

                SaveConfig();
            }
        }

        private void PromptSaveSnapshot()
        {
            string name = InputDialog.Show(
                Loc.T("settings.snap_name_title"),
                Loc.T("settings.snap_name_prompt"),
                Loc.T("snapshot.default_prefix") + DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                null);
            if (!string.IsNullOrWhiteSpace(name))
            {
                CreateSnapshot(name.Trim());
            }
        }

        private bool CreateSnapshot(string name)
        {
            config.Snapshots.Add(new LayoutSnapshot
            {
                Name = name,
                CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                DisplaySignature = currentDisplaySignature,
                Rects = ConfigManager.CaptureLayoutRects(config.Fences)
            });
            SaveConfig();
            return true;
        }

        private void RestoreSnapshot(LayoutSnapshot snapshot)
        {
            if (snapshot == null) return;
            ConfigManager.ApplyLayoutRects(config.Fences, snapshot.Rects);
            foreach (FenceWindow w in windows)
            {
                ClampModelIntoWorkArea(w.Model);
                w.SyncBoundsFromModel();
            }
            SaveConfig();
        }

        private void DeleteSnapshot(LayoutSnapshot snapshot)
        {
            config.Snapshots.Remove(snapshot);
            SaveConfig();
        }

        private void OpenHelpGuide()
        {
            var help = new HelpGuideWindow(config, SaveConfig);
            help.ShowDialog();
        }

        private void OpenSettings()
        {
            var win = new SettingsWindow(
                config,
                ApplySettingsFromWindow,
                ExportConfigJson,
                ImportConfigJson,
                CreateSnapshot,
                RestoreSnapshot,
                DeleteSnapshot,
                RestoreAllDesktopStorageItems);
            win.ShowDialog();
        }

        private void RestoreAllDesktopStorageItems()
        {
            int restoredCount = 0;
            foreach (FenceWindow w in windows)
            {
                if (w.Model.Kind != FenceKind.Virtual) continue;
                var toRemove = new List<FenceItemModel>();
                foreach (FenceItemModel item in w.Model.Items)
                {
                    if (Win32Interop.IsShellClsidPath(item.TargetPath))
                    {
                        Win32Interop.SetSystemDesktopIconVisible(Win32Interop.ExtractClsidFromShellPath(item.TargetPath), true);
                        toRemove.Add(item);
                        restoredCount++;
                    }
                    else if (ConfigManager.IsPathInDesktopStorage(item.TargetPath))
                    {
                        string restoredPath;
                        if (ConfigManager.RestoreFromStorageToDesktop(item.TargetPath, item.OriginalDesktopPath, out restoredPath))
                        {
                            toRemove.Add(item);
                            restoredCount++;
                        }
                    }
                }
                foreach (FenceItemModel rm in toRemove)
                {
                    w.Model.Items.Remove(rm);
                }
                w.RefreshItems();
            }
            SaveConfig();
            MessageBox.Show(Loc.Tf("settings.restore_all_done", restoredCount),
                Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void ApplyLanguageChanged()
        {
            Loc.SetLanguage(config.Language);
            RebuildTrayMenu();
            foreach (FenceWindow w in windows)
            {
                w.RefreshLocalizedTexts();
            }
            SaveConfig();
        }

        private void ApplySettingsFromWindow(bool nativeIconChanged, bool languageChanged)
        {
            if (languageChanged)
            {
                Loc.SetLanguage(config.Language);
                RebuildTrayMenu();
            }

            if (nativeIconChanged)
            {
                Win32Interop.SetNativeDesktopIconsVisible(!config.HideNativeDesktopIcons);
                weHidNativeIcons = config.HideNativeDesktopIcons;
            }

            if (desktopHook != null)
            {
                desktopHook.EnableDoubleClickToggle = config.EnableDesktopDoubleClickToggle;
                desktopHook.EnableDragCreate = config.EnableDesktopDragCreate;
            }

            if (desktopWatcher != null)
            {
                desktopWatcher.SetEnabled(config.MonitorDesktopNewFiles);
            }

            RegisterConfiguredHotkeys();

            foreach (FenceWindow w in windows)
            {
                w.ApplyThemeAndStyle();
                if (languageChanged) w.RefreshLocalizedTexts();
                w.UpdateLockState();
            }
            SaveConfig();
        }

        private bool ExportConfigJson()
        {
            var dlg = new SaveFileDialog
            {
                Title = Loc.T("export.title"),
                Filter = Loc.T("export.filter"),
                FileName = string.Format("DeskCategory_Backup_{0}.json", DateTime.Now.ToString("yyyyMMdd")),
                RestoreDirectory = true
            };
            if (dlg.ShowDialog() == true)
            {
                try
                {
                    SaveConfig();
                    ConfigManager.ExportToFile(dlg.FileName, config);
                    MessageBox.Show(Loc.Tf("export.success", dlg.FileName), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Information);
                    return true;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(Loc.Tf("export.failed", ex.Message), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            return false;
        }

        private bool ImportConfigJson()
        {
            var dlg = new OpenFileDialog
            {
                Title = Loc.T("import_cfg.title"),
                Filter = Loc.T("export.filter"),
                RestoreDirectory = true
            };
            if (dlg.ShowDialog() == true)
            {
                try
                {
                    AppConfig imported = ConfigManager.ImportFromFile(dlg.FileName);
                    // Preserve local machine's AutoStart state rather than silently enabling from untrusted backup
                    imported.AutoStartWithWindows = config.AutoStartWithWindows;

                    foreach (FenceWindow w in windows.ToList())
                    {
                        w.Close();
                    }
                    windows.Clear();
                    config = imported;
                    Loc.SetLanguage(config.Language);
                    CreateAllFenceWindows();
                    ApplySettingsFromWindow(true, true);
                    MessageBox.Show(Loc.T("import_cfg.success"), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Information);
                    return true;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(Loc.Tf("import_cfg.failed", ex.Message), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            return false;
        }

        private void OpenQuickSearch()
        {
            if (activeQuickSearch != null && activeQuickSearch.IsLoaded)
            {
                activeQuickSearch.Activate();
                return;
            }

            var entries = new List<SearchResultEntry>();
            foreach (FenceWindow w in windows)
            {
                foreach (FenceItemModel item in w.GetCurrentItemsSnapshot())
                {
                    entries.Add(new SearchResultEntry
                    {
                        FenceTitle = w.Model.Title,
                        DisplayName = string.IsNullOrEmpty(item.DisplayName)
                            ? Win32Interop.GetCleanDisplayName(item.TargetPath)
                            : item.DisplayName,
                        TargetPath = item.TargetPath
                    });
                }
            }

            activeQuickSearch = new QuickSearchWindow(config, entries, false);
            activeQuickSearch.Closed += (s, e) => { activeQuickSearch = null; };
            activeQuickSearch.Show();
            activeQuickSearch.Activate();
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (isDisposed || app.Dispatcher.HasShutdownStarted) return;
            app.Dispatcher.BeginInvoke((Action)(() =>
            {
                if (isDisposed || config == null || app.Dispatcher.HasShutdownStarted) return;
                config.DisplayLayouts[currentDisplaySignature] = ConfigManager.CaptureLayoutRects(config.Fences);
                currentDisplaySignature = ConfigManager.GetCurrentDisplaySignature();

                ApplyDisplaySignatureLayoutIfSaved();
                foreach (FenceWindow w in windows)
                {
                    ClampModelIntoWorkArea(w.Model);
                    w.SyncBoundsFromModel();
                }
                SaveConfig();
            }));
        }

        public void ExitApplication()
        {
            Dispose();
            app.Shutdown();
        }

        public void Dispose()
        {
            if (isDisposed) return;
            isDisposed = true;

            try
            {
                SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            }
            catch { }

            if (config != null)
            {
                try
                {
                    config.DisplayLayouts[currentDisplaySignature ?? "DEFAULT"] = ConfigManager.CaptureLayoutRects(config.Fences);
                    ConfigManager.Save(config);
                }
                catch { }
            }

            if (config != null && config.RestoreDesktopIconsOnExit && weHidNativeIcons)
            {
                Win32Interop.SetNativeDesktopIconsVisible(true);
            }

            if (hotkeySource != null)
            {
                try
                {
                    if (!hotkeySource.IsDisposed)
                    {
                        IntPtr hwnd = hotkeySource.Handle;
                        Win32Interop.UnregisterHotKey(hwnd, HotkeySearchId);
                        Win32Interop.UnregisterHotKey(hwnd, HotkeyNewFenceId);
                        Win32Interop.UnregisterHotKey(hwnd, HotkeyToggleHideId);
                    }
                    hotkeySource.Dispose();
                }
                catch { }
                hotkeySource = null;
            }

            if (desktopHook != null)
            {
                desktopHook.Dispose();
                desktopHook = null;
            }

            if (desktopWatcher != null)
            {
                desktopWatcher.Dispose();
                desktopWatcher = null;
            }

            if (trayMenu != null)
            {
                try { trayMenu.Dispose(); } catch { }
                trayMenu = null;
            }

            if (trayIcon != null)
            {
                try
                {
                    trayIcon.Visible = false;
                    trayIcon.Dispose();
                }
                catch { }
                trayIcon = null;
            }

            if (trayIconGdi != null)
            {
                try { trayIconGdi.Dispose(); } catch { }
                trayIconGdi = null;
            }

            if (activeQuickSearch != null)
            {
                try { activeQuickSearch.Close(); } catch { }
                activeQuickSearch = null;
            }

            foreach (FenceWindow w in windows.ToList())
            {
                try { w.Close(); } catch { }
            }
            windows.Clear();
        }

        #endregion
    }
}
