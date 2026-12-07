using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskCategory
{
    public class App : Application
    {
        private static Mutex singleInstanceMutex;
        private static int unhandledCrashGuard = 0;
        private GroupManager manager;

        [STAThread]
        public static int Main(string[] args)
        {
            Win32Interop.HardenDllSearchOrder();

            if (args != null && args.Length >= 2 && args[0].Equals("--render-preview", StringComparison.OrdinalIgnoreCase))
            {
                return RunRenderPreview(args[1]);
            }

            string mutexName = BuildPerUserMutexName();
            bool createdNew;
            singleInstanceMutex = new Mutex(true, mutexName, out createdNew);
            if (!createdNew)
            {
                singleInstanceMutex.Dispose();
                singleInstanceMutex = null;
                MessageBox.Show(
                    Loc.T("app.already_running"),
                    Loc.T("app.name"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return 0;
            }

            try
            {
                var app = new App();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                app.DispatcherUnhandledException += (s, e) =>
                {
                    if (Interlocked.Exchange(ref unhandledCrashGuard, 1) != 0)
                    {
                        e.Handled = true;
                        return;
                    }
                    string logPath = WriteCrashLog(e.Exception);
                    if (app.manager != null) app.manager.EmergencyRestoreOnCrash();
                    e.Handled = true;
                    MessageBox.Show(
                        Loc.Tf("app.fatal_error", logPath),
                        Loc.T("app.name"),
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    if (app.manager != null) app.manager.ExitApplication();
                    else app.Shutdown(1);
                };

                AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                {
                    Exception ex = e.ExceptionObject as Exception;
                    WriteCrashLog(ex);
                    if (app.manager != null) app.manager.EmergencyRestoreOnCrash();
                };

                app.Startup += (s, e) =>
                {
                    app.manager = new GroupManager(app);
                    app.manager.Start();
                };
                app.Exit += (s, e) =>
                {
                    if (app.manager != null)
                    {
                        app.manager.Dispose();
                        app.manager = null;
                    }
                };
                return app.Run();
            }
            finally
            {
                if (singleInstanceMutex != null)
                {
                    try { singleInstanceMutex.ReleaseMutex(); } catch { }
                    singleInstanceMutex.Dispose();
                    singleInstanceMutex = null;
                }
            }
        }

        private static string BuildPerUserMutexName()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    if (identity != null && identity.User != null)
                    {
                        return @"Local\DeskCategory_SingleInstance_" + identity.User.Value;
                    }
                }
            }
            catch { }
            return @"Local\DeskCategory_SingleInstance_Default";
        }

        private static string WriteCrashLog(Exception ex)
        {
            string logPath = Path.Combine(ConfigManager.GetConfigDirectory(), "crash.log");
            try
            {
                string dir = ConfigManager.GetConfigDirectory();
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string entry = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1}\r\n\r\n",
                    DateTime.Now, ex != null ? ex.ToString() : "Unknown error");
                File.AppendAllText(logPath, entry, Encoding.UTF8);
            }
            catch { }
            return logPath;
        }

        private static int RunRenderPreview(string outDir)
        {
            if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);

            var app = new App();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            app.Startup += (s, e) =>
            {
                try
                {
                    var samplePaths = new List<string>();
                    string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                    string notepad = Path.Combine(winDir, "notepad.exe");
                    string explorer = Path.Combine(winDir, "explorer.exe");
                    string system32 = Environment.GetFolderPath(Environment.SpecialFolder.System);

                    if (File.Exists(notepad)) samplePaths.Add(notepad);
                    if (File.Exists(explorer)) samplePaths.Add(explorer);
                    if (Directory.Exists(system32)) samplePaths.Add(system32);
                    foreach (Win32Interop.SystemDesktopItemInfo si in Win32Interop.GetStandardSystemDesktopItems())
                    {
                        if (samplePaths.Count >= 6) break;
                        samplePaths.Add(si.ShellPath);
                    }

                    // Render Traditional Chinese (zh-TW) Previews
                    RenderLanguageSet(outDir, "zh", "zh-TW", samplePaths);

                    // Render English (en-US) Previews
                    RenderLanguageSet(outDir, "en", "en-US", samplePaths);
                }
                finally
                {
                    app.Shutdown(0);
                }
            };

            return app.Run();
        }

        private static void RenderLanguageSet(string outDir, string prefix, string langCode, List<string> samplePaths)
        {
            Loc.SetLanguage(langCode);
            var cfg = new AppConfig
            {
                Language = langCode,
                AutoRules = ConfigManager.CreateDefaultAutoRules()
            };

            var virtualModel = new GroupModel
            {
                Title = langCode == "en-US" ? "Apps & System Tools" : "常用程式與系統工具",
                Kind = GroupKind.Virtual,
                Left = -3000,
                Top = -3000,
                Width = 360,
                Height = 270,
                ExpandedHeight = 270,
                Style = new GroupStyleOverride
                {
                    UseCustomStyle = true,
                    HeaderColorHex = "#2563EB",
                    BodyColorHex = "#181C26",
                    BackgroundOpacity = 0.95
                }
            };
            foreach (string p in samplePaths)
            {
                virtualModel.Items.Add(new GroupItemModel
                {
                    TargetPath = p,
                    DisplayName = Win32Interop.GetCleanDisplayName(p)
                });
            }

            var wGroup = new GroupWindow(virtualModel, cfg, null, true);
            wGroup.Show();
            RenderWindowToPng(wGroup, Path.Combine(outDir, prefix + "_group_virtual.png"));
            wGroup.Close();

            var settings = new SettingsWindow(cfg, null, null, null, null, null, null, null, null);
            settings.WindowStartupLocation = WindowStartupLocation.Manual;
            settings.Left = -3000;
            settings.Top = -3000;
            settings.SelectTab(langCode == "en-US" ? 0 : 1);
            settings.Show();
            RenderWindowToPng(settings, Path.Combine(outDir, prefix + "_settings.png"));
            settings.Close();

            var help = new HelpGuideWindow(cfg, null);
            help.WindowStartupLocation = WindowStartupLocation.Manual;
            help.Left = -3000;
            help.Top = -3000;
            help.Show();
            RenderWindowToPng(help, Path.Combine(outDir, prefix + "_help_guide.png"));
            help.Close();
        }

        private static void RenderWindowToPng(Window win, string filePath)
        {
            win.UpdateLayout();
            var fe = win.Content as FrameworkElement;
            if (fe != null) fe.UpdateLayout();

            int w = Math.Max(1, (int)Math.Ceiling(win.ActualWidth));
            int h = Math.Max(1, (int)Math.Ceiling(win.ActualHeight));

            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            Visual targetVisual = (win.Content as Visual) ?? (Visual)win;
            rtb.Render(targetVisual);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(filePath))
            {
                encoder.Save(fs);
            }
        }
    }
}
