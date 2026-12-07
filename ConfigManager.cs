using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DeskCategory
{
    public static class ConfigManager
    {
        private const string RunRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "DeskCategory";
        private const int MaxConfigBytes = 10 * 1024 * 1024; // 10 MB cap
        private const int JsonRecursionLimit = 32;

        private static readonly object SaveLock = new object();
        private static readonly ConcurrentDictionary<string, DateTime> SuppressedDesktopPaths =
            new ConcurrentDictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        public static string GetConfigDirectory()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "DeskCategory");
        }

        public static string GetDesktopStorageDirectory()
        {
            return Path.Combine(GetConfigDirectory(), "DesktopStorage");
        }

        public static string GetConfigPath()
        {
            return Path.Combine(GetConfigDirectory(), "config.json");
        }

        public static void SuppressDesktopWatcherPath(string path, int seconds)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            string norm = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            SuppressedDesktopPaths[norm] = DateTime.UtcNow.AddSeconds(Math.Max(1, seconds));
        }

        public static bool IsDesktopWatcherPathSuppressed(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            DateTime now = DateTime.UtcNow;

            foreach (var kv in SuppressedDesktopPaths)
            {
                if (kv.Value <= now)
                {
                    DateTime removed;
                    SuppressedDesktopPaths.TryRemove(kv.Key, out removed);
                }
            }

            string norm = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            DateTime until;
            if (SuppressedDesktopPaths.TryGetValue(norm, out until) && until > now)
            {
                return true;
            }
            return false;
        }

        public static List<AutoRuleModel> CreateDefaultAutoRules()
        {
            var rules = new List<AutoRuleModel>();

            rules.Add(new AutoRuleModel
            {
                CategoryName = Loc.T("rule.apps"),
                Extensions = new List<string> { ".lnk", ".exe", ".url", ".bat", ".cmd", ".msi" },
                MatchFolders = false,
                HeaderColorHex = "#2563EB"
            });

            rules.Add(new AutoRuleModel
            {
                CategoryName = Loc.T("rule.docs"),
                Extensions = new List<string> { ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".pdf", ".txt", ".md", ".csv" },
                MatchFolders = false,
                HeaderColorHex = "#0D9488"
            });

            rules.Add(new AutoRuleModel
            {
                CategoryName = Loc.T("rule.folders"),
                Extensions = new List<string>(),
                MatchFolders = true,
                HeaderColorHex = "#D97706"
            });

            rules.Add(new AutoRuleModel
            {
                CategoryName = Loc.T("rule.media"),
                Extensions = new List<string> { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".svg", ".mp4", ".mkv", ".avi", ".mp3", ".wav" },
                MatchFolders = false,
                HeaderColorHex = "#9333EA"
            });

            rules.Add(new AutoRuleModel
            {
                CategoryName = Loc.T("rule.archives"),
                Extensions = new List<string> { ".zip", ".rar", ".7z", ".tar", ".gz" },
                MatchFolders = false,
                HeaderColorHex = "#475569"
            });

            return rules;
        }

        public static AppConfig Load(out bool isFirstRun)
        {
            string path = GetConfigPath();
            if (!File.Exists(path))
            {
                isFirstRun = true;
                var cfg = new AppConfig();
                Loc.SetLanguage(cfg.Language);
                cfg.AutoRules = CreateDefaultAutoRules();
                cfg.AutoStartWithWindows = IsAutoStartEnabled();
                return cfg;
            }

            isFirstRun = false;
            try
            {
                var fi = new FileInfo(path);
                if (fi.Length > MaxConfigBytes)
                {
                    throw new InvalidDataException(Loc.T("cfg.too_large"));
                }

                string json = File.ReadAllText(path, Encoding.UTF8);
                AppConfig loaded = DeserializeConfig(json);
                if (loaded == null)
                {
                    throw new InvalidDataException(Loc.T("cfg.invalid_format"));
                }
                EnsureDefaults(loaded);
                return loaded;
            }
            catch
            {
                // Back up unreadable config instead of silently destroying it
                try
                {
                    string backupPath = path + ".corrupt." + DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    File.Copy(path, backupPath, true);
                }
                catch { }

                var fallback = new AppConfig();
                Loc.SetLanguage(fallback.Language);
                fallback.AutoRules = CreateDefaultAutoRules();
                return fallback;
            }
        }

        public static void EnsureDefaults(AppConfig cfg)
        {
            if (cfg == null) return;

            cfg.Language = Loc.NormalizeLanguageCode(cfg.Language);
            Loc.SetLanguage(cfg.Language);

            if (cfg.Fences == null) cfg.Fences = new List<FenceModel>();
            if (cfg.AutoRules == null || cfg.AutoRules.Count == 0) cfg.AutoRules = CreateDefaultAutoRules();
            if (cfg.Snapshots == null) cfg.Snapshots = new List<LayoutSnapshot>();
            if (cfg.DisplayLayouts == null) cfg.DisplayLayouts = new Dictionary<string, List<FenceLayoutRect>>(StringComparer.OrdinalIgnoreCase);

            if (cfg.ConfigVersion < 2)
            {
                if (Math.Abs(cfg.GlobalOpacity - 0.78) < 0.01)
                {
                    cfg.GlobalOpacity = 0.95;
                }
                cfg.ConfigVersion = 2;
            }

            if (string.IsNullOrWhiteSpace(cfg.GlobalHeaderColorHex)) cfg.GlobalHeaderColorHex = "#2B5B9E";
            if (string.IsNullOrWhiteSpace(cfg.GlobalBodyColorHex))
            {
                cfg.GlobalBodyColorHex = cfg.Theme == AppThemeMode.Light ? "#F4F7FC" : "#181C26";
            }
            if (double.IsNaN(cfg.GlobalOpacity) || double.IsInfinity(cfg.GlobalOpacity) || cfg.GlobalOpacity < 0.15 || cfg.GlobalOpacity > 1.0)
            {
                cfg.GlobalOpacity = 0.95;
            }
            if (double.IsNaN(cfg.GlobalFontSize) || double.IsInfinity(cfg.GlobalFontSize) || cfg.GlobalFontSize < 8 || cfg.GlobalFontSize > 24)
            {
                cfg.GlobalFontSize = 12.0;
            }
            if (cfg.GridSize < 4 || cfg.GridSize > 64) cfg.GridSize = 16;

            if (!Enum.IsDefined(typeof(AppThemeMode), cfg.Theme)) cfg.Theme = AppThemeMode.Dark;
            if (!Enum.IsDefined(typeof(FenceViewMode), cfg.GlobalViewMode)) cfg.GlobalViewMode = FenceViewMode.MediumIcons;

            if (string.IsNullOrWhiteSpace(cfg.QuickSearchHotkey)) cfg.QuickSearchHotkey = "Alt+Space";
            if (string.IsNullOrWhiteSpace(cfg.NewFenceHotkey)) cfg.NewFenceHotkey = "Ctrl+Alt+N";
            if (string.IsNullOrWhiteSpace(cfg.ToggleHideHotkey)) cfg.ToggleHideHotkey = "Ctrl+Alt+H";

            // Sanitize AutoRules
            var cleanRules = new List<AutoRuleModel>();
            foreach (AutoRuleModel r in cfg.AutoRules)
            {
                if (r == null || string.IsNullOrWhiteSpace(r.CategoryName)) continue;
                r.CategoryName = r.CategoryName.Trim();
                if (string.IsNullOrWhiteSpace(r.HeaderColorHex)) r.HeaderColorHex = "#2B5B9E";
                r.Extensions = (r.Extensions ?? new List<string>())
                    .Where(e => !string.IsNullOrWhiteSpace(e))
                    .Select(e => e.Trim().ToLowerInvariant())
                    .Distinct()
                    .ToList();
                cleanRules.Add(r);
            }
            cfg.AutoRules = cleanRules.Count > 0 ? cleanRules : CreateDefaultAutoRules();

            // Sanitize Fences and Items
            var cleanFences = new List<FenceModel>();
            foreach (FenceModel fence in cfg.Fences)
            {
                if (fence == null) continue;
                if (string.IsNullOrWhiteSpace(fence.Id)) fence.Id = Guid.NewGuid().ToString("N");
                if (string.IsNullOrWhiteSpace(fence.Title)) fence.Title = Loc.T("common.unnamed");
                if (!Enum.IsDefined(typeof(FenceKind), fence.Kind)) fence.Kind = FenceKind.Virtual;
                if (!Enum.IsDefined(typeof(FenceSortField), fence.SortField)) fence.SortField = FenceSortField.Manual;

                if (fence.Kind == FenceKind.FolderPortal)
                {
                    if (!Win32Interop.IsSafeLocalDirectoryPath(fence.PortalPath))
                    {
                        fence.PortalPath = string.Empty;
                    }
                }
                else
                {
                    fence.PortalPath = string.Empty;
                }

                if (fence.Style == null) fence.Style = new FenceStyleOverride();
                if (fence.Style.FontSize.HasValue)
                {
                    double fs = fence.Style.FontSize.Value;
                    if (double.IsNaN(fs) || double.IsInfinity(fs) || fs < 8 || fs > 24) fence.Style.FontSize = 12.0;
                }
                if (fence.Style.BackgroundOpacity.HasValue)
                {
                    double op = fence.Style.BackgroundOpacity.Value;
                    if (double.IsNaN(op) || double.IsInfinity(op) || op < 0.15 || op > 1.0) fence.Style.BackgroundOpacity = 0.95;
                }
                if (fence.Style.ViewMode.HasValue && !Enum.IsDefined(typeof(FenceViewMode), fence.Style.ViewMode.Value))
                {
                    fence.Style.ViewMode = cfg.GlobalViewMode;
                }

                if (double.IsNaN(fence.Width) || double.IsInfinity(fence.Width) || fence.Width < 160) fence.Width = 300;
                if (double.IsNaN(fence.ExpandedHeight) || double.IsInfinity(fence.ExpandedHeight) || fence.ExpandedHeight < 120)
                {
                    fence.ExpandedHeight = (double.IsNaN(fence.Height) || fence.Height < 140) ? 260 : fence.Height;
                }
                if (!fence.IsRolledUp && (double.IsNaN(fence.Height) || double.IsInfinity(fence.Height) || fence.Height < 120))
                {
                    fence.Height = fence.ExpandedHeight;
                }

                var cleanItems = new List<FenceItemModel>();
                if (fence.Items != null)
                {
                    foreach (FenceItemModel item in fence.Items)
                    {
                        if (item == null || string.IsNullOrWhiteSpace(item.TargetPath)) continue;
                        if (!Win32Interop.IsSafeLocalOrShellPath(item.TargetPath)) continue;
                        if (string.IsNullOrWhiteSpace(item.Id)) item.Id = Guid.NewGuid().ToString("N");
                        if (!string.IsNullOrWhiteSpace(item.OriginalDesktopPath) &&
                            !IsPathOnWindowsDesktop(item.OriginalDesktopPath) &&
                            !Win32Interop.IsShellClsidPath(item.OriginalDesktopPath))
                        {
                            // Strip untrusted/spoofed OriginalDesktopPath outside Desktop
                            item.OriginalDesktopPath = null;
                        }
                        cleanItems.Add(item);
                    }
                }
                fence.Items = cleanItems;
                cleanFences.Add(fence);
            }
            cfg.Fences = cleanFences;
        }

        public static bool Save(AppConfig config)
        {
            if (config == null) return false;
            lock (SaveLock)
            {
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    try
                    {
                        string dir = GetConfigDirectory();
                        if (!Directory.Exists(dir))
                        {
                            Directory.CreateDirectory(dir);
                        }

                        string path = GetConfigPath();
                        string tmpPath = path + ".tmp";
                        string json = SerializeConfig(config);
                        File.WriteAllText(tmpPath, json, new UTF8Encoding(false));

                        if (File.Exists(path))
                        {
                            try
                            {
                                File.Replace(tmpPath, path, null);
                            }
                            catch
                            {
                                File.Copy(tmpPath, path, true);
                                File.Delete(tmpPath);
                            }
                        }
                        else
                        {
                            File.Move(tmpPath, path);
                        }
                        return true;
                    }
                    catch (IOException)
                    {
                        if (attempt == 0) Thread.Sleep(40);
                    }
                    catch
                    {
                        return false;
                    }
                }
                return false;
            }
        }

        public static void ExportToFile(string filePath, AppConfig config)
        {
            string json = SerializeConfig(config);
            File.WriteAllText(filePath, json, new UTF8Encoding(false));
        }

        public static AppConfig ImportFromFile(string filePath)
        {
            var fi = new FileInfo(filePath);
            if (!fi.Exists)
            {
                throw new FileNotFoundException(Loc.T("cfg.invalid_format"), filePath);
            }
            if (fi.Length > MaxConfigBytes)
            {
                throw new InvalidDataException(Loc.T("cfg.too_large"));
            }

            string json = File.ReadAllText(filePath, Encoding.UTF8);
            AppConfig imported = DeserializeConfig(json);
            if (imported == null)
            {
                throw new InvalidDataException(Loc.T("cfg.invalid_format"));
            }
            EnsureDefaults(imported);
            return imported;
        }

        public static string SerializeConfig(AppConfig config)
        {
            var serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = MaxConfigBytes;
            serializer.RecursionLimit = JsonRecursionLimit;
            string raw = serializer.Serialize(config);
            return PrettyPrintJson(raw);
        }

        public static AppConfig DeserializeConfig(string json)
        {
            var serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = MaxConfigBytes;
            serializer.RecursionLimit = JsonRecursionLimit;
            return serializer.Deserialize<AppConfig>(json);
        }

        public static string GetCurrentDisplaySignature()
        {
            try
            {
                Screen[] screens = Screen.AllScreens;
                if (screens == null || screens.Length == 0) return "DEFAULT";

                var parts = screens
                    .OrderBy(s => s.Bounds.X)
                    .ThenBy(s => s.Bounds.Y)
                    .Select(s => string.Format("{0}x{1}@{2},{3}", s.Bounds.Width, s.Bounds.Height, s.Bounds.X, s.Bounds.Y))
                    .ToList();
                return string.Join("|", parts);
            }
            catch
            {
                return "DEFAULT";
            }
        }

        public static List<FenceLayoutRect> CaptureLayoutRects(IEnumerable<FenceModel> fences)
        {
            var list = new List<FenceLayoutRect>();
            if (fences == null) return list;
            foreach (FenceModel f in fences)
            {
                list.Add(new FenceLayoutRect
                {
                    FenceId = f.Id,
                    Left = f.Left,
                    Top = f.Top,
                    Width = f.Width,
                    Height = f.Height,
                    IsRolledUp = f.IsRolledUp,
                    ExpandedHeight = f.ExpandedHeight
                });
            }
            return list;
        }

        public static void ApplyLayoutRects(IEnumerable<FenceModel> fences, IEnumerable<FenceLayoutRect> rects)
        {
            if (fences == null || rects == null) return;
            var map = rects
                .Where(r => r != null && !string.IsNullOrEmpty(r.FenceId))
                .GroupBy(r => r.FenceId)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            foreach (FenceModel f in fences)
            {
                FenceLayoutRect rect;
                if (map.TryGetValue(f.Id, out rect))
                {
                    if (!double.IsNaN(rect.Left) && !double.IsInfinity(rect.Left)) f.Left = rect.Left;
                    if (!double.IsNaN(rect.Top) && !double.IsInfinity(rect.Top)) f.Top = rect.Top;
                    if (!double.IsNaN(rect.Width) && !double.IsInfinity(rect.Width)) f.Width = Math.Max(180, rect.Width);
                    if (!double.IsNaN(rect.ExpandedHeight) && !double.IsInfinity(rect.ExpandedHeight))
                    {
                        f.ExpandedHeight = Math.Max(140, rect.ExpandedHeight);
                    }
                    f.IsRolledUp = rect.IsRolledUp;
                    double targetH = (!double.IsNaN(rect.Height) && !double.IsInfinity(rect.Height)) ? rect.Height : f.ExpandedHeight;
                    f.Height = f.IsRolledUp ? 36 : Math.Max(140, targetH);
                }
            }
        }

        public static bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(RunValueName);
                    if (val == null) return false;
                    string regStr = val.ToString().Trim().Trim('"');
                    string currentExe = GetCurrentExePath();
                    if (string.IsNullOrEmpty(currentExe)) return !string.IsNullOrWhiteSpace(regStr);
                    return string.Equals(regStr, currentExe, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetAutoStart(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string exePath = GetCurrentExePath();
                        if (!string.IsNullOrEmpty(exePath))
                        {
                            key.SetValue(RunValueName, "\"" + exePath + "\"");
                        }
                    }
                    else
                    {
                        if (key.GetValue(RunValueName) != null)
                        {
                            key.DeleteValue(RunValueName, false);
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static string GetCurrentExePath()
        {
            try
            {
                using (System.Diagnostics.Process proc = System.Diagnostics.Process.GetCurrentProcess())
                {
                    if (proc.MainModule != null) return proc.MainModule.FileName;
                }
            }
            catch { }
            return string.Empty;
        }

        public static bool IsPathOnWindowsDesktop(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || Win32Interop.IsShellClsidPath(path)) return false;
            try
            {
                string full = Path.GetFullPath(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                string parent = Path.GetDirectoryName(full);
                if (string.IsNullOrEmpty(parent)) return false;

                string userDesktop = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory))
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string publicDesktop = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory))
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

                return string.Equals(parent, userDesktop, StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(parent, publicDesktop, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static bool IsPathInDesktopStorage(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || Win32Interop.IsShellClsidPath(path)) return false;
            try
            {
                string storageRoot = Path.GetFullPath(GetDesktopStorageDirectory())
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                string fullPath = Path.GetFullPath(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

                if (!fullPath.StartsWith(storageRoot, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
                if (fullPath.Length <= storageRoot.Length)
                {
                    return false;
                }

                // Refuse if parent bucket is a reparse point / symlink
                string parent = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
                {
                    if ((File.GetAttributes(parent) & FileAttributes.ReparsePoint) != 0)
                    {
                        return false;
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static string MoveFromDesktopToStorage(string desktopPath, out string errorMsg)
        {
            errorMsg = null;
            if (string.IsNullOrWhiteSpace(desktopPath) || !IsPathOnWindowsDesktop(desktopPath)) return desktopPath;

            string trimmed;
            try
            {
                trimmed = Path.GetFullPath(desktopPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            }
            catch
            {
                return desktopPath;
            }

            bool isDir = Directory.Exists(trimmed);
            bool isFile = !isDir && File.Exists(trimmed);
            if (!isDir && !isFile) return desktopPath;

            string fileName = Win32Interop.SafeGetFileName(trimmed);
            if (string.IsNullOrEmpty(fileName)) return desktopPath;

            try
            {
                // Do not traverse reparse points on Desktop
                if ((File.GetAttributes(trimmed) & FileAttributes.ReparsePoint) != 0 && isDir)
                {
                    return desktopPath;
                }

                string storageRoot = GetDesktopStorageDirectory();
                if (!Directory.Exists(storageRoot)) Directory.CreateDirectory(storageRoot);

                string subBucket = Path.Combine(storageRoot, Guid.NewGuid().ToString("N").Substring(0, 8));
                Directory.CreateDirectory(subBucket);

                string destPath = Path.Combine(subBucket, fileName);

                if (isDir)
                {
                    MoveDirectorySafe(trimmed, destPath);
                }
                else
                {
                    MoveFileSafe(trimmed, destPath);
                }
                return destPath;
            }
            catch (UnauthorizedAccessException)
            {
                errorMsg = Loc.Tf("cfg.public_desktop_admin", fileName);
                return desktopPath;
            }
            catch (Exception ex)
            {
                errorMsg = Loc.Tf("cfg.move_failed", fileName, ex.Message);
                return desktopPath;
            }
        }

        public static bool RestoreFromStorageToDesktop(string storedPath, string originalDesktopPath, out string restoredPath)
        {
            restoredPath = storedPath;
            if (!IsPathInDesktopStorage(storedPath)) return false;

            string trimmed;
            try
            {
                trimmed = Path.GetFullPath(storedPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            }
            catch
            {
                return false;
            }

            bool isDir = Directory.Exists(trimmed);
            bool isFile = !isDir && File.Exists(trimmed);
            if (!isDir && !isFile) return false;

            // Strictly restore ONLY to the user's actual Desktop directory (never trust arbitrary OriginalDesktopPath directories)
            string targetDir = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            string fileName = Win32Interop.SafeGetFileName(trimmed);
            if (string.IsNullOrEmpty(fileName)) return false;

            string destPath = BuildUniqueRestorePath(targetDir, fileName, isDir);
            SuppressDesktopWatcherPath(destPath, 8);

            try
            {
                string containerDir = Path.GetDirectoryName(trimmed);
                if (isDir)
                {
                    MoveDirectorySafe(trimmed, destPath);
                }
                else
                {
                    MoveFileSafe(trimmed, destPath);
                }
                CleanupEmptyBucketDir(containerDir);
                restoredPath = destPath;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string BuildUniqueRestorePath(string targetDir, string fileName, bool isDir)
        {
            string candidate = Path.Combine(targetDir, fileName);
            if (!File.Exists(candidate) && !Directory.Exists(candidate)) return candidate;

            string baseName = isDir ? fileName : Path.GetFileNameWithoutExtension(fileName);
            string ext = isDir ? string.Empty : Path.GetExtension(fileName);
            for (int i = 1; i <= 999; i++)
            {
                string suffix = i == 1 ? " (Restored)" : string.Format(" (Restored {0})", i);
                string next = Path.Combine(targetDir, baseName + suffix + ext);
                if (!File.Exists(next) && !Directory.Exists(next)) return next;
            }

            return Path.Combine(targetDir, baseName + "_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ext);
        }

        private static void MoveFileSafe(string src, string dest)
        {
            string srcRoot = Path.GetPathRoot(src);
            string destRoot = Path.GetPathRoot(dest);
            if (string.Equals(srcRoot, destRoot, StringComparison.OrdinalIgnoreCase))
            {
                File.Move(src, dest);
            }
            else
            {
                Microsoft.VisualBasic.FileIO.FileSystem.MoveFile(src, dest, false);
            }
        }

        private static void MoveDirectorySafe(string src, string dest)
        {
            string srcRoot = Path.GetPathRoot(src);
            string destRoot = Path.GetPathRoot(dest);
            if (string.Equals(srcRoot, destRoot, StringComparison.OrdinalIgnoreCase))
            {
                Directory.Move(src, dest);
            }
            else
            {
                if (Win32Interop.ContainsReparsePoint(src))
                {
                    throw new IOException("Directory contains symbolic links or junctions and cannot be moved across volumes.");
                }
                Microsoft.VisualBasic.FileIO.FileSystem.MoveDirectory(src, dest, false);
            }
        }

        public static void CleanupEmptyStorageBucketForFile(string storedFilePath)
        {
            if (string.IsNullOrWhiteSpace(storedFilePath)) return;
            try
            {
                string full = Path.GetFullPath(storedFilePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                CleanupEmptyBucketDir(Path.GetDirectoryName(full));
            }
            catch { }
        }

        private static void CleanupEmptyBucketDir(string containerDir)
        {
            try
            {
                if (string.IsNullOrEmpty(containerDir)) return;
                string fullContainer = Path.GetFullPath(containerDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                string storageRoot = Path.GetFullPath(GetDesktopStorageDirectory())
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

                if (fullContainer.StartsWith(storageRoot, StringComparison.OrdinalIgnoreCase) &&
                    fullContainer.Length > storageRoot.Length &&
                    Directory.Exists(fullContainer) &&
                    (File.GetAttributes(fullContainer) & FileAttributes.ReparsePoint) == 0 &&
                    !Directory.EnumerateFileSystemEntries(fullContainer).Any())
                {
                    Directory.Delete(fullContainer, false);
                }
            }
            catch { }
        }

        private static string PrettyPrintJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return json;
            var sb = new StringBuilder(json.Length * 2);
            int indent = 0;
            bool inString = false;
            bool escaped = false;

            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (inString)
                {
                    sb.Append(ch);
                    if (escaped)
                    {
                        escaped = false;
                    }
                    else if (ch == '\\')
                    {
                        escaped = true;
                    }
                    else if (ch == '"')
                    {
                        inString = false;
                    }
                    continue;
                }

                switch (ch)
                {
                    case '"':
                        inString = true;
                        sb.Append(ch);
                        break;
                    case '{':
                    case '[':
                        sb.Append(ch);
                        if (i + 1 < json.Length && ((ch == '{' && json[i + 1] != '}') || (ch == '[' && json[i + 1] != ']')))
                        {
                            sb.AppendLine();
                            indent++;
                            AppendIndent(sb, indent);
                        }
                        break;
                    case '}':
                    case ']':
                        if (i > 0 && ((ch == '}' && json[i - 1] != '{') || (ch == ']' && json[i - 1] != '[')))
                        {
                            sb.AppendLine();
                            indent = Math.Max(0, indent - 1);
                            AppendIndent(sb, indent);
                        }
                        sb.Append(ch);
                        break;
                    case ',':
                        sb.Append(ch);
                        sb.AppendLine();
                        AppendIndent(sb, indent);
                        break;
                    case ':':
                        sb.Append(": ");
                        break;
                    default:
                        if (!char.IsWhiteSpace(ch))
                        {
                            sb.Append(ch);
                        }
                        break;
                }
            }
            return sb.ToString();
        }

        private static void AppendIndent(StringBuilder sb, int indent)
        {
            for (int i = 0; i < indent; i++)
            {
                sb.Append("  ");
            }
        }
    }
}
