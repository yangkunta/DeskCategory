using System;
using System.Collections.Generic;

namespace DeskCategory
{
    public enum FenceKind
    {
        Virtual = 0,
        FolderPortal = 1
    }

    public enum FenceViewMode
    {
        LargeIcons = 0,
        MediumIcons = 1,
        SmallIcons = 2,
        CompactList = 3
    }

    public enum FenceSortField
    {
        Manual = 0,
        Name = 1,
        Type = 2,
        DateModified = 3,
        Size = 4
    }

    public enum AppThemeMode
    {
        Dark = 0,
        Light = 1
    }

    public class FenceItemModel
    {
        public string Id { get; set; }
        public string TargetPath { get; set; }
        public string DisplayName { get; set; }
        public string OriginalDesktopPath { get; set; }

        public FenceItemModel()
        {
            Id = Guid.NewGuid().ToString("N");
        }
    }

    public class FenceStyleOverride
    {
        public bool UseCustomStyle { get; set; }
        public string HeaderColorHex { get; set; }
        public string BodyColorHex { get; set; }
        public double? BackgroundOpacity { get; set; }
        public double? FontSize { get; set; }
        public FenceViewMode? ViewMode { get; set; }

        public FenceStyleOverride()
        {
            UseCustomStyle = false;
        }
    }

    public class FenceModel
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public FenceKind Kind { get; set; }
        public string PortalPath { get; set; }
        public double Left { get; set; }
        public double Top { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public bool IsRolledUp { get; set; }
        public double ExpandedHeight { get; set; }
        public FenceSortField SortField { get; set; }
        public bool SortDescending { get; set; }
        public bool ShowInlineSearch { get; set; }
        public FenceStyleOverride Style { get; set; }
        public List<FenceItemModel> Items { get; set; }

        public FenceModel()
        {
            Id = Guid.NewGuid().ToString("N");
            Title = Loc.T("common.new_category_default");
            Kind = FenceKind.Virtual;
            PortalPath = string.Empty;
            Left = 60;
            Top = 60;
            Width = 340;
            Height = 280;
            ExpandedHeight = 280;
            IsRolledUp = false;
            SortField = FenceSortField.Manual;
            SortDescending = false;
            ShowInlineSearch = false;
            Style = new FenceStyleOverride();
            Items = new List<FenceItemModel>();
        }
    }

    public class AutoRuleModel
    {
        public string CategoryName { get; set; }
        public List<string> Extensions { get; set; }
        public bool MatchFolders { get; set; }
        public string HeaderColorHex { get; set; }

        public AutoRuleModel()
        {
            Extensions = new List<string>();
            HeaderColorHex = "#2B5B9E";
        }
    }

    public class FenceLayoutRect
    {
        public string FenceId { get; set; }
        public double Left { get; set; }
        public double Top { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public bool IsRolledUp { get; set; }
        public double ExpandedHeight { get; set; }
    }

    public class LayoutSnapshot
    {
        public string Name { get; set; }
        public string CreatedAt { get; set; }
        public string DisplaySignature { get; set; }
        public List<FenceLayoutRect> Rects { get; set; }

        public LayoutSnapshot()
        {
            Rects = new List<FenceLayoutRect>();
        }
    }

    public class AppConfig
    {
        public int ConfigVersion { get; set; }
        public string Language { get; set; }
        public AppThemeMode Theme { get; set; }
        public bool EnableBlur { get; set; }
        public string GlobalHeaderColorHex { get; set; }
        public string GlobalBodyColorHex { get; set; }
        public double GlobalOpacity { get; set; }
        public double GlobalFontSize { get; set; }
        public FenceViewMode GlobalViewMode { get; set; }

        public bool LockLayout { get; set; }
        public bool SnapToGrid { get; set; }
        public int GridSize { get; set; }
        public bool SnapToFences { get; set; }

        public bool EnableHoverUnroll { get; set; }
        public bool EnableDesktopDoubleClickToggle { get; set; }
        public bool EnableDesktopDragCreate { get; set; }

        public bool HideNativeDesktopIcons { get; set; }
        public bool RestoreDesktopIconsOnExit { get; set; }
        public bool AutoStartWithWindows { get; set; }
        public bool MonitorDesktopNewFiles { get; set; }
        public bool ShowWelcomeOnStartup { get; set; }

        public string QuickSearchHotkey { get; set; }
        public string NewFenceHotkey { get; set; }
        public string ToggleHideHotkey { get; set; }

        public List<FenceModel> Fences { get; set; }
        public List<AutoRuleModel> AutoRules { get; set; }
        public List<LayoutSnapshot> Snapshots { get; set; }
        public Dictionary<string, List<FenceLayoutRect>> DisplayLayouts { get; set; }

        public AppConfig()
        {
            ConfigVersion = 2;
            Language = "zh-TW";
            Theme = AppThemeMode.Dark;
            EnableBlur = true;
            GlobalHeaderColorHex = "#2B5B9E";
            GlobalBodyColorHex = "#181C26";
            GlobalOpacity = 0.95;
            GlobalFontSize = 12.0;
            GlobalViewMode = FenceViewMode.MediumIcons;

            LockLayout = false;
            SnapToGrid = true;
            GridSize = 16;
            SnapToFences = true;

            EnableHoverUnroll = true;
            EnableDesktopDoubleClickToggle = true;
            EnableDesktopDragCreate = true;

            HideNativeDesktopIcons = false;
            RestoreDesktopIconsOnExit = true;
            AutoStartWithWindows = false;
            MonitorDesktopNewFiles = false;
            ShowWelcomeOnStartup = true;

            QuickSearchHotkey = "Alt+Space";
            NewFenceHotkey = "Ctrl+Alt+N";
            ToggleHideHotkey = "Ctrl+Alt+H";

            Fences = new List<FenceModel>();
            AutoRules = new List<AutoRuleModel>();
            Snapshots = new List<LayoutSnapshot>();
            DisplayLayouts = new Dictionary<string, List<FenceLayoutRect>>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public class ThemePreset
    {
        public string Name { get; set; }
        public string HeaderColorHex { get; set; }
        public string BodyColorHex { get; set; }
        public double Opacity { get; set; }
        public AppThemeMode BaseTheme { get; set; }

        public static List<ThemePreset> GetBuiltInPresets()
        {
            var list = new List<ThemePreset>();
            list.Add(new ThemePreset { Name = Loc.T("theme.midnight"), HeaderColorHex = "#2563EB", BodyColorHex = "#181C26", Opacity = 0.95, BaseTheme = AppThemeMode.Dark });
            list.Add(new ThemePreset { Name = Loc.T("theme.nord"), HeaderColorHex = "#5E81AC", BodyColorHex = "#2E3440", Opacity = 0.95, BaseTheme = AppThemeMode.Dark });
            list.Add(new ThemePreset { Name = Loc.T("theme.dracula"), HeaderColorHex = "#BD93F9", BodyColorHex = "#282A36", Opacity = 0.95, BaseTheme = AppThemeMode.Dark });
            list.Add(new ThemePreset { Name = Loc.T("theme.snow"), HeaderColorHex = "#2B5B9E", BodyColorHex = "#F4F7FC", Opacity = 0.95, BaseTheme = AppThemeMode.Light });
            list.Add(new ThemePreset { Name = Loc.T("theme.milktea"), HeaderColorHex = "#9C7A65", BodyColorHex = "#F5F0EA", Opacity = 0.95, BaseTheme = AppThemeMode.Light });
            list.Add(new ThemePreset { Name = Loc.T("theme.sakura"), HeaderColorHex = "#DB2777", BodyColorHex = "#FDF2F8", Opacity = 0.95, BaseTheme = AppThemeMode.Light });
            return list;
        }
    }
}
