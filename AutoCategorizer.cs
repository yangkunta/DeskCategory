using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace DeskCategory
{
    public class CategorizedGroup
    {
        public AutoRuleModel Rule { get; set; }
        public List<string> Paths { get; set; }

        public CategorizedGroup()
        {
            Paths = new List<string>();
        }
    }

    public static class AutoCategorizer
    {
        public static List<string> ScanDesktopItems()
        {
            var result = new List<string>();
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string userDesktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string publicDesktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);

            CollectFromDirectory(userDesktop, result, seenNames);
            if (!string.Equals(userDesktop, publicDesktop, StringComparison.OrdinalIgnoreCase))
            {
                CollectFromDirectory(publicDesktop, result, seenNames);
            }

            foreach (Win32Interop.SystemDesktopItemInfo sysItem in Win32Interop.GetStandardSystemDesktopItems())
            {
                if (Win32Interop.IsSystemDesktopIconVisible(sysItem.Clsid))
                {
                    result.Add(sysItem.ShellPath);
                }
            }

            return result;
        }

        private static void CollectFromDirectory(string dir, List<string> result, HashSet<string> seenNames)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return;

            try
            {
                foreach (string subDir in Directory.EnumerateDirectories(dir))
                {
                    try
                    {
                        FileAttributes attrs = File.GetAttributes(subDir);
                        if ((attrs & FileAttributes.Hidden) != 0 ||
                            (attrs & FileAttributes.System) != 0 ||
                            (attrs & FileAttributes.ReparsePoint) != 0)
                        {
                            continue;
                        }
                        string name = Win32Interop.SafeGetFileName(subDir);
                        if (string.IsNullOrEmpty(name)) continue;
                        if (seenNames.Add("D|" + name))
                        {
                            result.Add(subDir);
                        }
                    }
                    catch { }
                }
            }
            catch { }

            try
            {
                foreach (string file in Directory.EnumerateFiles(dir))
                {
                    try
                    {
                        FileAttributes attrs = File.GetAttributes(file);
                        if ((attrs & FileAttributes.Hidden) != 0 ||
                            (attrs & FileAttributes.System) != 0)
                        {
                            continue;
                        }
                        string name = Win32Interop.SafeGetFileName(file);
                        if (string.IsNullOrEmpty(name)) continue;
                        if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) ||
                            name.Equals("thumbs.db", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        if (seenNames.Add("F|" + name))
                        {
                            result.Add(file);
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }

        public static AutoRuleModel ClassifyPath(string path, List<AutoRuleModel> rules)
        {
            if (rules == null || rules.Count == 0)
            {
                rules = ConfigManager.CreateDefaultAutoRules();
            }

            if (Win32Interop.IsShellClsidPath(path))
            {
                AutoRuleModel firstNonFolder = rules.FirstOrDefault(r => r != null && !r.MatchFolders);
                return firstNonFolder ?? rules[0];
            }

            bool isDir = false;
            try { isDir = !string.IsNullOrWhiteSpace(path) && Directory.Exists(path); } catch { }
            if (isDir)
            {
                foreach (AutoRuleModel r in rules)
                {
                    if (r != null && r.MatchFolders) return r;
                }
            }

            string ext = Win32Interop.SafeGetExtension(path);
            if (!string.IsNullOrEmpty(ext))
            {
                string lowerExt = ext.ToLowerInvariant();
                foreach (AutoRuleModel r in rules)
                {
                    if (r != null && r.Extensions != null &&
                        r.Extensions.Any(e => !string.IsNullOrWhiteSpace(e) && string.Equals(e.Trim(), lowerExt, StringComparison.OrdinalIgnoreCase)))
                    {
                        return r;
                    }
                }
            }

            AutoRuleModel fallback = rules.LastOrDefault(r => r != null && !r.MatchFolders) ?? rules.Last(r => r != null);
            return fallback;
        }

        public static List<CategorizedGroup> GroupPaths(List<string> paths, List<AutoRuleModel> rules)
        {
            var dict = new Dictionary<string, CategorizedGroup>(StringComparer.OrdinalIgnoreCase);
            var orderedGroups = new List<CategorizedGroup>();
            if (paths == null) return orderedGroups;

            foreach (string p in paths)
            {
                if (string.IsNullOrWhiteSpace(p)) continue;
                AutoRuleModel rule = ClassifyPath(p, rules);
                if (rule == null || string.IsNullOrWhiteSpace(rule.CategoryName)) continue;

                CategorizedGroup grp;
                if (!dict.TryGetValue(rule.CategoryName, out grp))
                {
                    grp = new CategorizedGroup { Rule = rule };
                    dict[rule.CategoryName] = grp;
                    orderedGroups.Add(grp);
                }
                grp.Paths.Add(p);
            }

            return orderedGroups;
        }

        public static List<GroupModel> BuildAutoCategorizedGroups(
            List<CategorizedGroup> selectedGroups,
            AppConfig config,
            Rect workArea)
        {
            var created = new List<GroupModel>();
            if (selectedGroups == null || selectedGroups.Count == 0) return created;

            double margin = 24;
            double gap = 18;
            double groupW = 340;
            double groupH = 260;

            var occupied = new List<Rect>();
            if (config != null && config.Groups != null)
            {
                foreach (GroupModel eg in config.Groups)
                {
                    occupied.Add(new Rect(eg.Left, eg.Top, eg.Width, eg.IsRolledUp ? 36 : eg.ExpandedHeight));
                }
            }

            double startX = workArea.Left + margin;
            double startY = workArea.Top + margin;
            double curX = startX;
            double curY = startY;

            foreach (CategorizedGroup grp in selectedGroups)
            {
                if (grp == null || grp.Paths == null || grp.Paths.Count == 0) continue;

                Rect candidate = FindNextFreeSlot(curX, curY, groupW, groupH, workArea, margin, gap, occupied);
                curX = candidate.Left + groupW + gap;
                curY = candidate.Top;
                if (curX + groupW > workArea.Right - margin)
                {
                    curX = startX;
                    curY += groupH + gap;
                }

                occupied.Add(candidate);

                var group = new GroupModel
                {
                    Title = grp.Rule.CategoryName,
                    Kind = GroupKind.Virtual,
                    Left = candidate.Left,
                    Top = candidate.Top,
                    Width = groupW,
                    Height = groupH,
                    ExpandedHeight = groupH,
                    Style = new GroupStyleOverride
                    {
                        UseCustomStyle = true,
                        HeaderColorHex = grp.Rule.HeaderColorHex
                    }
                };

                foreach (string p in grp.Paths)
                {
                    group.Items.Add(new GroupItemModel
                    {
                        TargetPath = p,
                        DisplayName = Win32Interop.GetCleanDisplayName(p)
                    });
                }

                created.Add(group);
            }

            return created;
        }

        private static Rect FindNextFreeSlot(
            double x,
            double y,
            double w,
            double h,
            Rect workArea,
            double margin,
            double gap,
            List<Rect> occupied)
        {
            double curX = x;
            double curY = y;
            for (int attempts = 0; attempts < 50; attempts++)
            {
                if (curX + w > workArea.Right - margin)
                {
                    curX = workArea.Left + margin;
                    curY += h + gap;
                }
                if (curY + h > workArea.Bottom - margin)
                {
                    curX = workArea.Left + margin + (attempts * 20) % 200;
                    curY = workArea.Top + margin + (attempts * 20) % 160;
                    return new Rect(curX, curY, w, h);
                }

                Rect cand = new Rect(curX, curY, w, h);
                bool collides = occupied.Any(o => o.IntersectsWith(cand));
                if (!collides) return cand;

                curX += w + gap;
            }
            return new Rect(workArea.Left + margin, workArea.Top + margin, w, h);
        }
    }

    public class DesktopNewFileWatcher : IDisposable
    {
        private FileSystemWatcher watcher;
        private readonly Dispatcher dispatcher;
        private readonly HashSet<string> pendingPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly object syncLock = new object();
        private DispatcherTimer debounceTimer;
        private volatile bool isDisposed = false;
        private bool isEnabled = false;

        public event EventHandler<List<string>> NewDesktopFilesDetected;

        public DesktopNewFileWatcher(Dispatcher uiDispatcher)
        {
            dispatcher = uiDispatcher;
            debounceTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher);
            debounceTimer.Interval = TimeSpan.FromMilliseconds(750);
            debounceTimer.Tick += DebounceTimer_Tick;
        }

        public void SetEnabled(bool enabled)
        {
            isEnabled = enabled;
            if (isDisposed) return;
            if (enabled)
            {
                Start();
            }
            else
            {
                Stop();
            }
        }

        private void Start()
        {
            if (isDisposed || watcher != null) return;
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (!Directory.Exists(desktop)) return;

            try
            {
                watcher = new FileSystemWatcher(desktop);
                watcher.IncludeSubdirectories = false;
                watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName;
                watcher.Created += Watcher_Created;
                watcher.Renamed += Watcher_Renamed;
                watcher.Error += Watcher_Error;
                watcher.EnableRaisingEvents = true;
            }
            catch
            {
                watcher = null;
            }
        }

        private void Stop()
        {
            if (watcher != null)
            {
                try
                {
                    watcher.EnableRaisingEvents = false;
                    watcher.Dispose();
                }
                catch { }
                watcher = null;
            }
            lock (syncLock)
            {
                pendingPaths.Clear();
            }
            if (debounceTimer != null)
            {
                debounceTimer.Stop();
            }
        }

        private void Watcher_Error(object sender, ErrorEventArgs e)
        {
            if (isDisposed || dispatcher.HasShutdownStarted) return;
            dispatcher.BeginInvoke((Action)(() =>
            {
                if (isDisposed) return;
                Stop();
                if (isEnabled) Start();
            }));
        }

        private void Watcher_Created(object sender, FileSystemEventArgs e)
        {
            EnqueuePath(e.FullPath);
        }

        private void Watcher_Renamed(object sender, RenamedEventArgs e)
        {
            EnqueuePath(e.FullPath);
        }

        private void EnqueuePath(string fullPath)
        {
            if (isDisposed || string.IsNullOrWhiteSpace(fullPath)) return;
            try
            {
                string name = Win32Interop.SafeGetFileName(fullPath);
                if (string.IsNullOrEmpty(name)) return;
                if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("thumbs.db", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith(".crdownload", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith(".part", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith(".partial", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith(".download", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (ConfigManager.IsDesktopWatcherPathSuppressed(fullPath))
                {
                    return;
                }

                lock (syncLock)
                {
                    pendingPaths.Add(fullPath);
                }

                if (!dispatcher.HasShutdownStarted)
                {
                    dispatcher.BeginInvoke((Action)(() =>
                    {
                        if (isDisposed || !isEnabled || dispatcher.HasShutdownStarted) return;
                        debounceTimer.Stop();
                        debounceTimer.Start();
                    }));
                }
            }
            catch { }
        }

        private void DebounceTimer_Tick(object sender, EventArgs e)
        {
            debounceTimer.Stop();
            if (isDisposed || !isEnabled || dispatcher.HasShutdownStarted) return;

            List<string> batch;
            lock (syncLock)
            {
                if (pendingPaths.Count == 0) return;
                batch = pendingPaths.Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
                pendingPaths.Clear();
            }

            if (batch.Count > 0)
            {
                EventHandler<List<string>> handler = NewDesktopFilesDetected;
                if (handler != null)
                {
                    handler(this, batch);
                }
            }
        }

        public void Dispose()
        {
            isDisposed = true;
            isEnabled = false;
            Stop();
        }
    }
}
