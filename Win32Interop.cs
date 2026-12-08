using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;

namespace DeskCategory
{
    public enum AuthenticodeStatus
    {
        Valid = 0,
        Unsigned = 1,
        InvalidOrUntrusted = 2
    }

    public static class Win32Interop
    {
        public const int GWL_EXSTYLE = -20;
        public const int GWLP_HWNDPARENT = -8;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_APPWINDOW = 0x00040000;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public const int WM_COMMAND = 0x0111;
        public const int WM_SYSCOMMAND = 0x0112;
        public const int WM_WINDOWPOSCHANGING = 0x0046;
        public const int WM_HOTKEY = 0x0312;

        public const int SC_MINIMIZE = 0xF020;

        public static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;

        public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        public const int DWMWCP_DONOTROUND = 1;

        private const int LVM_FIRST = 0x1000;
        private const int LVM_GETITEMCOUNT = LVM_FIRST + 4;
        private const int LVM_GETITEMRECT = LVM_FIRST + 14;
        private const int LVM_HITTEST = LVM_FIRST + 18;
        private const int LVM_GETITEMTEXTW = LVM_FIRST + 115;
        private const int LVIR_BOUNDS = 0;
        private const uint LVHT_ONITEM = 0x0002 | 0x0004 | 0x0008;
        private const uint SMTO_ABORTIFHUNG = 0x0002;

        private const uint PROCESS_VM_OPERATION = 0x0008;
        private const uint PROCESS_VM_READ = 0x0010;
        private const uint PROCESS_VM_WRITE = 0x0020;
        private const uint MEM_COMMIT = 0x1000;
        private const uint MEM_RESERVE = 0x2000;
        private const uint MEM_RELEASE = 0x8000;
        private const uint PAGE_READWRITE = 0x04;
        private const uint LOAD_LIBRARY_SEARCH_SYSTEM32 = 0x00000800;

        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_WIN = 0x0008;
        public const uint MOD_NOREPEAT = 0x4000;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct WINDOWPOS
        {
            public IntPtr hwnd;
            public IntPtr hwndInsertAfter;
            public int x;
            public int y;
            public int cx;
            public int cy;
            public uint flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct LVHITTESTINFO
        {
            public POINT pt;
            public uint flags;
            public int iItem;
            public int iSubItem;
            public int iGroup;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct LVITEMW
        {
            public uint mask;
            public int iItem;
            public int iSubItem;
            public uint state;
            public uint stateMask;
            public IntPtr pszText;
            public int cchTextMax;
            public int iImage;
            public IntPtr lParam;
            public int iIndent;
            public int iGroupId;
            public uint cColumns;
            public IntPtr puColumns;
            public IntPtr piColFmt;
            public int iGroup;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool SetDefaultDllDirectories(uint DirectoryFlags);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool SetDllDirectory(string lpPathName);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr GetParent(IntPtr hWnd);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr GetWindowLong32(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr SetWindowLong32(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam,
            uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern IntPtr WindowFromPoint(POINT Point);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr VirtualAllocEx(IntPtr hProcess, IntPtr lpAddress, UIntPtr dwSize, uint flAllocationType, uint flProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool VirtualFreeEx(IntPtr hProcess, IntPtr lpAddress, UIntPtr dwSize, uint dwFreeType);

        [DllImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool WriteProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, UIntPtr nSize, out UIntPtr lpNumberOfBytesWritten);

        [DllImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, UIntPtr nSize, out UIntPtr lpNumberOfBytesRead);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern uint GetDoubleClickTime();

        [DllImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("dwmapi.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private enum WindowCompositionAttribute
        {
            WCA_ACCENT_POLICY = 19
        }

        private enum AccentState
        {
            ACCENT_DISABLED = 0,
            ACCENT_ENABLE_GRADIENT = 1,
            ACCENT_ENABLE_TRANSPARENTGRADIENT = 2,
            ACCENT_ENABLE_BLURBEHIND = 3,
            ACCENT_ENABLE_ACRYLICBLURBEHIND = 4
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AccentPolicy
        {
            public AccentState AccentState;
            public int AccentFlags;
            public int GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowCompositionAttributeData
        {
            public WindowCompositionAttribute Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        private const uint SHGFI_PIDL = 0x000000008;
        private const uint SHGFI_ICON = 0x000000100;
        private const uint SHGFI_SYSICONINDEX = 0x000004000;
        private const uint SHGFI_LARGEICON = 0x000000000;
        private const uint SHGFI_USEFILEATTRIBUTES = 0x000000010;
        private const uint FILE_ATTRIBUTE_DIRECTORY = 0x00000010;
        private const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;
        private const int SHIL_EXTRALARGE = 0x2;
        private const int ILD_TRANSPARENT = 0x1;
        private const uint SIGDN_NORMALDISPLAY = 0x00000000;
        private const uint SIGDN_DESKTOPABSOLUTEPARSING = 0x80028000;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr SHGetFileInfo(IntPtr pidl, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int SHParseDisplayName(string pszName, IntPtr pbc, out IntPtr ppidl, uint sfgaoIn, out uint psfgaoOut);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int SHGetNameFromIDList(IntPtr pidl, uint sigdnName, out IntPtr ppszName);

        [DllImport("shell32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr ILCombine(IntPtr pidl1, IntPtr pidl2);

        [DllImport("shell32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

        [DllImport("shell32.dll", EntryPoint = "SHChangeNotify", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern void SHChangeNotifyPath(int wEventId, uint uFlags, string dwItem1, string dwItem2);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern int SHEmptyRecycleBin(IntPtr hwnd, string pszRootPath, uint dwFlags);

        [DllImport("shell32.dll", EntryPoint = "#727")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int SHGetImageList(int iImageList, ref Guid riid, out IImageList ppv);

        [ComImport]
        [Guid("46EB5926-582E-4017-9FDF-E8998DAA0950")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IImageList
        {
            [PreserveSig] int Add(IntPtr hbmImage, IntPtr hbmMask, ref int pi);
            [PreserveSig] int ReplaceIcon(int i, IntPtr hicon, ref int pi);
            [PreserveSig] int SetOverlayImage(int iImage, int iOverlay);
            [PreserveSig] int Replace(int i, IntPtr hbmImage, IntPtr hbmMask);
            [PreserveSig] int AddMasked(IntPtr hbmImage, int crMask, ref int pi);
            [PreserveSig] int Draw(IntPtr pimldp);
            [PreserveSig] int Remove(int i);
            [PreserveSig] int GetIcon(int i, int flags, out IntPtr picon);
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHELLEXECUTEINFO
        {
            public int cbSize;
            public uint fMask;
            public IntPtr hwnd;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string lpVerb;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string lpFile;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string lpParameters;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string lpDirectory;
            public int nShow;
            public IntPtr hInstApp;
            public IntPtr lpIDList;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string lpClass;
            public IntPtr hkeyClass;
            public uint dwHotKey;
            public IntPtr hIcon;
            public IntPtr hProcess;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool ShellExecuteEx(ref SHELLEXECUTEINFO lpExecInfo);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern uint ExtractIconEx(string lpszFile, int nIconIndex, IntPtr[] phiconLarge, IntPtr[] phiconSmall, uint nIcons);

        private const uint SEE_MASK_INVOKEIDLIST = 0x0000000C;

        public static void HardenDllSearchOrder()
        {
            try
            {
                SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32);
            }
            catch { }
            try
            {
                SetDllDirectory(string.Empty);
            }
            catch { }
        }

        public static string GetSystemExplorerPath()
        {
            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            return Path.Combine(winDir, "explorer.exe");
        }

        public static IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex)
        {
            return IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, nIndex) : GetWindowLong32(hWnd, nIndex);
        }

        public static IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong)
        {
            return IntPtr.Size == 8 ? SetWindowLongPtr64(hWnd, nIndex, dwNewLong) : SetWindowLong32(hWnd, nIndex, dwNewLong);
        }

        public static string GetWindowClassName(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return string.Empty;
            var sb = new StringBuilder(256);
            int len = GetClassName(hWnd, sb, sb.Capacity);
            return len > 0 ? sb.ToString() : string.Empty;
        }

        public static IntPtr FindShellDefView()
        {
            IntPtr progman = FindWindow("Progman", null);
            IntPtr defView = IntPtr.Zero;
            if (progman != IntPtr.Zero)
            {
                defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            }

            if (defView == IntPtr.Zero)
            {
                EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
                {
                    IntPtr child = FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                    if (child != IntPtr.Zero)
                    {
                        defView = child;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);
            }
            return defView;
        }

        public static IntPtr FindDesktopListView()
        {
            IntPtr defView = FindShellDefView();
            if (defView == IntPtr.Zero) return IntPtr.Zero;
            IntPtr lv = FindWindowEx(defView, IntPtr.Zero, "SysListView32", "FolderView");
            if (lv == IntPtr.Zero)
            {
                lv = FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
            }
            return lv;
        }

        public static IntPtr FindDesktopHostWindow()
        {
            IntPtr defView = FindShellDefView();
            if (defView != IntPtr.Zero)
            {
                IntPtr parent = GetParent(defView);
                if (parent != IntPtr.Zero) return parent;
                return defView;
            }
            return FindWindow("Progman", null);
        }

        public static void AttachToDesktopLayer(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;

            long exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            exStyle |= WS_EX_TOOLWINDOW;
            exStyle &= ~((long)WS_EX_APPWINDOW);
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(exStyle));

            IntPtr host = FindDesktopHostWindow();
            if (host != IntPtr.Zero)
            {
                SetWindowLongPtr(hwnd, GWLP_HWNDPARENT, host);
            }

            SendToDesktopBottom(hwnd);
        }

        public static void SendToDesktopBottom(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        public static void MakeOverlayNoActivate(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            long exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            exStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT;
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(exStyle));
        }

        public static void ApplySquareCorners(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int pref = DWMWCP_DONOTROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
            }
            catch { }
        }

        public static double GetPerceivedLuminance(Color c)
        {
            return 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
        }

        public static void SetBlurBehind(IntPtr hwnd, bool enable)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                var accent = new AccentPolicy();
                accent.AccentState = enable ? AccentState.ACCENT_ENABLE_BLURBEHIND : AccentState.ACCENT_DISABLED;
                accent.AccentFlags = 0;
                accent.GradientColor = 0;
                accent.AnimationId = 0;

                int size = Marshal.SizeOf(accent);
                IntPtr ptr = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(accent, ptr, false);
                    var data = new WindowCompositionAttributeData
                    {
                        Attribute = WindowCompositionAttribute.WCA_ACCENT_POLICY,
                        Data = ptr,
                        SizeOfData = size
                    };
                    SetWindowCompositionAttribute(hwnd, ref data);
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
            catch { }
        }

        public static bool AreNativeDesktopIconsVisible()
        {
            try
            {
                IntPtr listView = FindDesktopListView();
                if (listView == IntPtr.Zero) return true;
                return IsWindowVisible(listView);
            }
            catch
            {
                return true;
            }
        }

        public static void SetNativeDesktopIconsVisible(bool visible)
        {
            try
            {
                bool current = AreNativeDesktopIconsVisible();
                if (current == visible) return;

                IntPtr defView = FindShellDefView();
                if (defView != IntPtr.Zero)
                {
                    IntPtr res;
                    SendMessageTimeout(defView, WM_COMMAND, new IntPtr(0x7402), IntPtr.Zero, SMTO_ABORTIFHUNG, 300, out res);
                }
            }
            catch { }
        }

        public static bool IsPointOnBlankDesktop(POINT pt)
        {
            try
            {
                IntPtr hwnd = WindowFromPoint(pt);
                if (hwnd == IntPtr.Zero) return false;
                string cls = GetWindowClassName(hwnd);
                if (string.Equals(cls, "Progman", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cls, "WorkerW", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cls, "SHELLDLL_DefView", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (string.Equals(cls, "SysListView32", StringComparison.OrdinalIgnoreCase))
                {
                    IntPtr parent = GetParent(hwnd);
                    string pCls = GetWindowClassName(parent);
                    if (string.Equals(pCls, "SHELLDLL_DefView", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        public static bool IsPointOnDesktopArea(POINT pt)
        {
            return IsPointOnBlankDesktop(pt);
        }

        public static void NotifyShellPathChanged(string fullPath, bool isDir, bool isCreated)
        {
            if (string.IsNullOrWhiteSpace(fullPath)) return;
            try
            {
                const int SHCNE_CREATE = 0x00000002;
                const int SHCNE_DELETE = 0x00000004;
                const int SHCNE_MKDIR = 0x00000008;
                const int SHCNE_RMDIR = 0x00000010;
                const int SHCNE_UPDATEDIR = 0x00001000;
                const uint SHCNF_PATHW = 0x0005;
                const uint SHCNF_FLUSHNOWAIT = 0x3000;

                int evt = isDir
                    ? (isCreated ? SHCNE_MKDIR : SHCNE_RMDIR)
                    : (isCreated ? SHCNE_CREATE : SHCNE_DELETE);
                SHChangeNotifyPath(evt, SHCNF_PATHW | SHCNF_FLUSHNOWAIT, fullPath, null);

                string parent = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(parent))
                {
                    SHChangeNotifyPath(SHCNE_UPDATEDIR, SHCNF_PATHW | SHCNF_FLUSHNOWAIT, parent, null);
                }
            }
            catch { }
        }

        public static bool IsPointOnDesktopIcon(POINT screenPt)
        {
            IntPtr lv = FindDesktopListView();
            if (lv == IntPtr.Zero) return false;

            try
            {
                POINT clientPt = screenPt;
                if (!ScreenToClient(lv, ref clientPt)) return false;

                uint pid;
                GetWindowThreadProcessId(lv, out pid);
                if (pid == 0) return false;

                IntPtr hProc = OpenProcess(PROCESS_VM_OPERATION | PROCESS_VM_READ | PROCESS_VM_WRITE, false, pid);
                if (hProc == IntPtr.Zero) return false;

                try
                {
                    int structSize = Marshal.SizeOf(typeof(LVHITTESTINFO));
                    IntPtr remoteMem = VirtualAllocEx(hProc, IntPtr.Zero, new UIntPtr((uint)structSize), MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
                    if (remoteMem == IntPtr.Zero) return false;

                    try
                    {
                        var info = new LVHITTESTINFO
                        {
                            pt = clientPt,
                            flags = 0,
                            iItem = -1,
                            iSubItem = 0,
                            iGroup = 0
                        };

                        byte[] raw = StructToBytes(info);
                        UIntPtr written;
                        if (!WriteProcessMemory(hProc, remoteMem, raw, new UIntPtr((uint)raw.Length), out written) ||
                            written.ToUInt64() < (ulong)raw.Length)
                        {
                            return false;
                        }

                        IntPtr msgResult;
                        if (SendMessageTimeout(lv, LVM_HITTEST, IntPtr.Zero, remoteMem, SMTO_ABORTIFHUNG, 45, out msgResult) == IntPtr.Zero)
                        {
                            // Explorer busy/hung -> avoid freezing hook; assume not on icon or fall back safely
                            return false;
                        }

                        int hitIdx = unchecked((int)msgResult.ToInt64());
                        byte[] readBuf = new byte[structSize];
                        UIntPtr readBytes;
                        if (!ReadProcessMemory(hProc, remoteMem, readBuf, new UIntPtr((uint)structSize), out readBytes) ||
                            readBytes.ToUInt64() < (ulong)structSize)
                        {
                            return hitIdx >= 0;
                        }

                        LVHITTESTINFO result = BytesToStruct<LVHITTESTINFO>(readBuf);
                        return result.iItem >= 0 && (result.flags & LVHT_ONITEM) != 0;
                    }
                    finally
                    {
                        VirtualFreeEx(hProc, remoteMem, UIntPtr.Zero, MEM_RELEASE);
                    }
                }
                finally
                {
                    CloseHandle(hProc);
                }
            }
            catch
            {
                return false;
            }
        }

        public static List<string> FindDesktopPathsInScreenRect(Rect screenRectPx)
        {
            var matchedPaths = new List<string>();
            IntPtr lv = FindDesktopListView();
            if (lv == IntPtr.Zero) return matchedPaths;

            List<string> labels = new List<string>();
            try
            {
                IntPtr cntRes;
                if (SendMessageTimeout(lv, LVM_GETITEMCOUNT, IntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG, 100, out cntRes) == IntPtr.Zero)
                {
                    return matchedPaths;
                }
                int count = unchecked((int)cntRes.ToInt64());
                if (count <= 0) return matchedPaths;
                if (count > 2000) count = 2000;

                uint pid;
                GetWindowThreadProcessId(lv, out pid);
                if (pid == 0) return matchedPaths;

                IntPtr hProc = OpenProcess(PROCESS_VM_OPERATION | PROCESS_VM_READ | PROCESS_VM_WRITE, false, pid);
                if (hProc == IntPtr.Zero) return matchedPaths;

                try
                {
                    int rectSize = Marshal.SizeOf(typeof(RECT));
                    int lvItemSize = Marshal.SizeOf(typeof(LVITEMW));
                    const int maxChars = 260;
                    int textBufBytes = maxChars * 2;
                    int totalAlloc = Math.Max(rectSize, lvItemSize) + textBufBytes + 32;

                    IntPtr remoteBase = VirtualAllocEx(hProc, IntPtr.Zero, new UIntPtr((uint)totalAlloc), MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
                    if (remoteBase == IntPtr.Zero) return matchedPaths;

                    try
                    {
                        IntPtr remoteStruct = remoteBase;
                        IntPtr remoteText = new IntPtr(remoteBase.ToInt64() + Math.Max(rectSize, lvItemSize) + 16);

                        for (int i = 0; i < count; i++)
                        {
                            var rc = new RECT { Left = LVIR_BOUNDS, Top = 0, Right = 0, Bottom = 0 };
                            byte[] rcBytes = StructToBytes(rc);
                            UIntPtr written;
                            if (!WriteProcessMemory(hProc, remoteStruct, rcBytes, new UIntPtr((uint)rcBytes.Length), out written) ||
                                written.ToUInt64() < (ulong)rcBytes.Length)
                            {
                                continue;
                            }

                            IntPtr okRect;
                            if (SendMessageTimeout(lv, LVM_GETITEMRECT, new IntPtr(i), remoteStruct, SMTO_ABORTIFHUNG, 50, out okRect) == IntPtr.Zero ||
                                okRect == IntPtr.Zero)
                            {
                                continue;
                            }

                            byte[] rcOutBytes = new byte[rectSize];
                            UIntPtr readBytes;
                            if (!ReadProcessMemory(hProc, remoteStruct, rcOutBytes, new UIntPtr((uint)rectSize), out readBytes) ||
                                readBytes.ToUInt64() < (ulong)rectSize)
                            {
                                continue;
                            }

                            RECT itemRc = BytesToStruct<RECT>(rcOutBytes);
                            var p1 = new POINT { X = itemRc.Left, Y = itemRc.Top };
                            var p2 = new POINT { X = itemRc.Right, Y = itemRc.Bottom };
                            ClientToScreen(lv, ref p1);
                            ClientToScreen(lv, ref p2);

                            Rect itemScreenRect = new Rect(
                                Math.Min(p1.X, p2.X),
                                Math.Min(p1.Y, p2.Y),
                                Math.Max(1, Math.Abs(p2.X - p1.X)),
                                Math.Max(1, Math.Abs(p2.Y - p1.Y)));

                            if (!itemScreenRect.IntersectsWith(screenRectPx))
                            {
                                continue;
                            }

                            var lvItem = new LVITEMW
                            {
                                mask = 0x0001,
                                iItem = i,
                                iSubItem = 0,
                                pszText = remoteText,
                                cchTextMax = maxChars
                            };
                            byte[] lvBytes = StructToBytes(lvItem);
                            if (!WriteProcessMemory(hProc, remoteStruct, lvBytes, new UIntPtr((uint)lvBytes.Length), out written) ||
                                written.ToUInt64() < (ulong)lvBytes.Length)
                            {
                                continue;
                            }

                            IntPtr charRes;
                            if (SendMessageTimeout(lv, LVM_GETITEMTEXTW, new IntPtr(i), remoteStruct, SMTO_ABORTIFHUNG, 50, out charRes) == IntPtr.Zero)
                            {
                                continue;
                            }

                            long rawCharCount = charRes.ToInt64();
                            if (rawCharCount > 0)
                            {
                                int clampedChars = (int)Math.Min((long)maxChars, rawCharCount);
                                int bytesToRead = Math.Min(textBufBytes, clampedChars * 2);
                                byte[] strBuf = new byte[bytesToRead];
                                if (ReadProcessMemory(hProc, remoteText, strBuf, new UIntPtr((uint)bytesToRead), out readBytes))
                                {
                                    int actualBytes = (int)Math.Min((ulong)bytesToRead, readBytes.ToUInt64());
                                    if (actualBytes >= 2)
                                    {
                                        string label = Encoding.Unicode.GetString(strBuf, 0, actualBytes - (actualBytes % 2));
                                        int nulIdx = label.IndexOf('\0');
                                        if (nulIdx >= 0) label = label.Substring(0, nulIdx);
                                        if (!string.IsNullOrWhiteSpace(label))
                                        {
                                            labels.Add(label);
                                        }
                                    }
                                }
                            }
                        }
                    }
                    finally
                    {
                        VirtualFreeEx(hProc, remoteBase, UIntPtr.Zero, MEM_RELEASE);
                    }
                }
                finally
                {
                    CloseHandle(hProc);
                }
            }
            catch { }

            if (labels.Count == 0) return matchedPaths;

            List<string> candidates = AutoCategorizer.ScanDesktopItems();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string label in labels)
            {
                string found = MatchDesktopLabelToPath(label, candidates);
                if (!string.IsNullOrEmpty(found) && seen.Add(found))
                {
                    matchedPaths.Add(found);
                }
            }

            return matchedPaths;
        }

        private static string MatchDesktopLabelToPath(string label, List<string> candidates)
        {
            if (string.IsNullOrWhiteSpace(label) || candidates == null) return null;

            foreach (string c in candidates)
            {
                if (string.Equals(GetCleanDisplayName(c), label, StringComparison.OrdinalIgnoreCase))
                {
                    return c;
                }
            }

            foreach (string c in candidates)
            {
                if (IsShellClsidPath(c)) continue;
                string fileName = SafeGetFileName(c);
                if (string.Equals(fileName, label, StringComparison.OrdinalIgnoreCase))
                {
                    return c;
                }
            }

            foreach (string c in candidates)
            {
                if (!IsShellClsidPath(c) && !Directory.Exists(c))
                {
                    try
                    {
                        string noExt = Path.GetFileNameWithoutExtension(c);
                        if (string.Equals(noExt, label, StringComparison.OrdinalIgnoreCase))
                        {
                            return c;
                        }
                    }
                    catch { }
                }
            }

            foreach (SystemDesktopItemInfo sys in GetStandardSystemDesktopItems())
            {
                string liveName = GetShellClsidDisplayName(sys.ShellPath);
                if (string.Equals(liveName, label, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(Loc.T(sys.TitleKey), label, StringComparison.OrdinalIgnoreCase))
                {
                    return sys.ShellPath;
                }
                if (sys.Aliases != null)
                {
                    foreach (string alias in sys.Aliases)
                    {
                        if (string.Equals(alias, label, StringComparison.OrdinalIgnoreCase))
                        {
                            return sys.ShellPath;
                        }
                    }
                }
            }

            return null;
        }

        public class SystemDesktopItemInfo
        {
            public string Clsid { get; set; }
            public string ShellPath { get; set; }
            public string TitleKey { get; set; }
            public string[] Aliases { get; set; }
        }

        public static List<SystemDesktopItemInfo> GetStandardSystemDesktopItems()
        {
            var list = new List<SystemDesktopItemInfo>();
            list.Add(new SystemDesktopItemInfo
            {
                Clsid = "{20D04FE0-3AEA-1069-A2D8-08002B30309D}",
                ShellPath = "shell:::{20D04FE0-3AEA-1069-A2D8-08002B30309D}",
                TitleKey = "sys.this_pc",
                Aliases = new string[] { "本機", "這台電腦", "電腦", "This PC", "Computer" }
            });
            list.Add(new SystemDesktopItemInfo
            {
                Clsid = "{645FF040-5081-101B-9F08-00AA002F954E}",
                ShellPath = "shell:::{645FF040-5081-101B-9F08-00AA002F954E}",
                TitleKey = "sys.recycle_bin",
                Aliases = new string[] { "資源回收筒", "Recycle Bin" }
            });
            list.Add(new SystemDesktopItemInfo
            {
                Clsid = "{59031A47-3F72-44A7-89C5-5595FE6B30EE}",
                ShellPath = "shell:::{59031A47-3F72-44A7-89C5-5595FE6B30EE}",
                TitleKey = "sys.user_files",
                Aliases = new string[] { "使用者檔案", Environment.UserName }
            });
            list.Add(new SystemDesktopItemInfo
            {
                Clsid = "{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}",
                ShellPath = "shell:::{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}",
                TitleKey = "sys.network",
                Aliases = new string[] { "網路", "網路芳鄰", "Network" }
            });
            list.Add(new SystemDesktopItemInfo
            {
                Clsid = "{5399E694-6CE5-4D6C-8FCE-1D8870FDCBA0}",
                ShellPath = "shell:::{5399E694-6CE5-4D6C-8FCE-1D8870FDCBA0}",
                TitleKey = "sys.control_panel",
                Aliases = new string[] { "控制台", "Control Panel" }
            });
            return list;
        }

        public static bool IsAllowlistedSystemClsid(string clsid)
        {
            if (string.IsNullOrWhiteSpace(clsid)) return false;
            string t = clsid.Trim();
            foreach (SystemDesktopItemInfo sys in GetStandardSystemDesktopItems())
            {
                if (string.Equals(sys.Clsid, t, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool IsShellClsidPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            string t = path.Trim();
            foreach (SystemDesktopItemInfo sys in GetStandardSystemDesktopItems())
            {
                if (string.Equals(sys.ShellPath, t, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static string ExtractClsidFromShellPath(string path)
        {
            if (!IsShellClsidPath(path)) return string.Empty;
            string t = path.Trim();
            int idx = t.IndexOf('{');
            return idx >= 0 ? t.Substring(idx) : string.Empty;
        }

        public static bool IsSafeLocalDirectoryPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || IsShellClsidPath(path)) return false;
            try
            {
                string t = path.Trim();
                if (t.StartsWith(@"\\", StringComparison.Ordinal)) return false;
                if (t.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return false;
                if (t.Length > 2 && t.IndexOf(':', 2) >= 0) return false; // Block NTFS ADS
                Uri u;
                if (Uri.TryCreate(t, UriKind.Absolute, out u) && (u.IsUnc || !u.IsFile)) return false;
                if (!Path.IsPathRooted(t)) return false;
                string root = Path.GetPathRoot(t);
                return !string.IsNullOrEmpty(root) &&
                       root.Length >= 3 &&
                       char.IsLetter(root[0]) &&
                       root[1] == ':' &&
                       (root[2] == '\\' || root[2] == '/');
            }
            catch
            {
                return false;
            }
        }

        public static bool IsSafeLocalOrShellPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            if (IsShellClsidPath(path)) return true;
            return IsSafeLocalDirectoryPath(path);
        }

        public static bool ContainsReparsePoint(string rootDir)
        {
            if (string.IsNullOrWhiteSpace(rootDir) || !Directory.Exists(rootDir)) return false;
            try
            {
                var stack = new Stack<string>();
                stack.Push(rootDir);
                while (stack.Count > 0)
                {
                    string cur = stack.Pop();
                    if ((File.GetAttributes(cur) & FileAttributes.ReparsePoint) != 0)
                    {
                        return true;
                    }
                    foreach (string sub in Directory.EnumerateDirectories(cur))
                    {
                        stack.Push(sub);
                    }
                }
            }
            catch
            {
                return true;
            }
            return false;
        }

        public static string SafeGetExtension(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || IsShellClsidPath(path)) return string.Empty;
            try
            {
                string ext = Path.GetExtension(path);
                return ext ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        public static string SafeGetFileName(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            if (IsShellClsidPath(path)) return GetShellClsidDisplayName(path);
            try
            {
                string trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string name = Path.GetFileName(trimmed);
                return string.IsNullOrEmpty(name) ? trimmed : name;
            }
            catch
            {
                return path;
            }
        }

        public static string SafeGetDirectoryName(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || IsShellClsidPath(path)) return string.Empty;
            try
            {
                return Path.GetDirectoryName(path) ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        public static string GetShellClsidDisplayName(string shellPath)
        {
            string clsid = ExtractClsidFromShellPath(shellPath);
            if (string.IsNullOrEmpty(clsid)) return shellPath ?? string.Empty;

            try
            {
                IntPtr pidl;
                uint sfgao;
                if (SHParseDisplayName("::" + clsid, IntPtr.Zero, out pidl, 0, out sfgao) == 0 && pidl != IntPtr.Zero)
                {
                    try
                    {
                        IntPtr namePtr;
                        if (SHGetNameFromIDList(pidl, SIGDN_NORMALDISPLAY, out namePtr) == 0 && namePtr != IntPtr.Zero)
                        {
                            try
                            {
                                string osName = Marshal.PtrToStringUni(namePtr);
                                if (!string.IsNullOrWhiteSpace(osName)) return osName;
                            }
                            finally
                            {
                                Marshal.FreeCoTaskMem(namePtr);
                            }
                        }
                    }
                    finally
                    {
                        Marshal.FreeCoTaskMem(pidl);
                    }
                }
            }
            catch { }

            foreach (SystemDesktopItemInfo sys in GetStandardSystemDesktopItems())
            {
                if (string.Equals(sys.Clsid, clsid, StringComparison.OrdinalIgnoreCase))
                {
                    return Loc.T(sys.TitleKey);
                }
            }
            return clsid;
        }

        private const string HideDesktopIconsSubKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel";

        public static bool IsSystemDesktopIconVisible(string clsid)
        {
            if (!IsAllowlistedSystemClsid(clsid)) return false;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(HideDesktopIconsSubKey, false))
                {
                    object val = key != null ? key.GetValue(clsid) : null;
                    if (val == null)
                    {
                        return string.Equals(clsid, "{645FF040-5081-101B-9F08-00AA002F954E}", StringComparison.OrdinalIgnoreCase);
                    }
                    return Convert.ToInt32(val) == 0;
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetSystemDesktopIconVisible(string clsid, bool visible)
        {
            if (!IsAllowlistedSystemClsid(clsid)) return;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(HideDesktopIconsSubKey))
                {
                    if (key != null)
                    {
                        key.SetValue(clsid, visible ? 0 : 1, RegistryValueKind.DWord);
                    }
                }

                IntPtr defView = FindShellDefView();
                if (defView != IntPtr.Zero)
                {
                    IntPtr res;
                    SendMessageTimeout(defView, WM_COMMAND, new IntPtr(0x7103), IntPtr.Zero, SMTO_ABORTIFHUNG, 200, out res);
                }
                string deskDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (!string.IsNullOrEmpty(deskDir))
                {
                    SHChangeNotifyPath(0x00001000, 0x3005, deskDir, null);
                }
                SHChangeNotify(0x08000000, 0x0000, IntPtr.Zero, IntPtr.Zero);
            }
            catch { }
        }

        private static bool ValidatePidlInBuffer(byte[] buf, int offset, int minStart)
        {
            if (buf == null || offset < minStart || offset > buf.Length - 2) return false;
            int pos = offset;
            while (true)
            {
                if (pos > buf.Length - 2) return false;
                ushort cb = BitConverter.ToUInt16(buf, pos);
                if (cb == 0)
                {
                    return true;
                }
                if (cb < 2 || pos + cb > buf.Length - 2)
                {
                    return false;
                }
                pos += cb;
            }
        }

        public static List<string> ExtractPathsFromShellIdList(MemoryStream ms)
        {
            var results = new List<string>();
            if (ms == null) return results;

            byte[] bytes = ms.ToArray();
            if (bytes.Length < 12) return results;

            int count = BitConverter.ToInt32(bytes, 0);
            if (count <= 0 || count > 200) return results;

            long offsetTableBytes = 8L + (long)count * 4L;
            if ((long)bytes.Length < offsetTableBytes + 2L) return results;

            int parentOffset = BitConverter.ToInt32(bytes, 4);
            if (!ValidatePidlInBuffer(bytes, parentOffset, (int)offsetTableBytes))
            {
                return results;
            }

            GCHandle handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                IntPtr basePtr = handle.AddrOfPinnedObject();
                IntPtr parentPidl = new IntPtr(basePtr.ToInt64() + parentOffset);

                for (int i = 0; i < count; i++)
                {
                    int childOffset = BitConverter.ToInt32(bytes, 8 + i * 4);
                    if (!ValidatePidlInBuffer(bytes, childOffset, (int)offsetTableBytes))
                    {
                        continue;
                    }

                    IntPtr childPidl = new IntPtr(basePtr.ToInt64() + childOffset);
                    IntPtr fullPidl = ILCombine(parentPidl, childPidl);
                    if (fullPidl != IntPtr.Zero)
                    {
                        try
                        {
                            IntPtr namePtr;
                            if (SHGetNameFromIDList(fullPidl, SIGDN_DESKTOPABSOLUTEPARSING, out namePtr) == 0 && namePtr != IntPtr.Zero)
                            {
                                try
                                {
                                    string parsed = Marshal.PtrToStringUni(namePtr);
                                    if (!string.IsNullOrWhiteSpace(parsed))
                                    {
                                        if (parsed.StartsWith("::{", StringComparison.OrdinalIgnoreCase))
                                        {
                                            parsed = "shell" + parsed;
                                        }
                                        if (IsSafeLocalOrShellPath(parsed))
                                        {
                                            results.Add(parsed);
                                        }
                                    }
                                }
                                finally
                                {
                                    Marshal.FreeCoTaskMem(namePtr);
                                }
                            }
                        }
                        finally
                        {
                            Marshal.FreeCoTaskMem(fullPidl);
                        }
                    }
                }
            }
            catch { }
            finally
            {
                handle.Free();
            }

            return results;
        }

        private static byte[] StructToBytes<T>(T str) where T : struct
        {
            int size = Marshal.SizeOf(typeof(T));
            byte[] arr = new byte[size];
            IntPtr ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(str, ptr, false);
                Marshal.Copy(ptr, arr, 0, size);
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
            return arr;
        }

        private static T BytesToStruct<T>(byte[] arr) where T : struct
        {
            int size = Marshal.SizeOf(typeof(T));
            IntPtr ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.Copy(arr, 0, ptr, size);
                return (T)Marshal.PtrToStructure(ptr, typeof(T));
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }

        public static string GetCleanDisplayName(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            if (IsShellClsidPath(path)) return GetShellClsidDisplayName(path);

            try
            {
                string trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (string.IsNullOrEmpty(trimmed)) return path;

                if (Directory.Exists(trimmed))
                {
                    string dirName = Path.GetFileName(trimmed);
                    return string.IsNullOrEmpty(dirName) ? trimmed : dirName;
                }

                string ext = SafeGetExtension(trimmed);
                if (string.Equals(ext, ".lnk", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(ext, ".url", StringComparison.OrdinalIgnoreCase))
                {
                    return Path.GetFileNameWithoutExtension(trimmed);
                }

                string name = Path.GetFileName(trimmed);
                return string.IsNullOrEmpty(name) ? trimmed : name;
            }
            catch
            {
                return path;
            }
        }

        public static bool CanRunAsAdmin(string path)
        {
            if (!IsSafeLocalDirectoryPath(path) || Directory.Exists(path)) return false;
            string ext = SafeGetExtension(path).ToLowerInvariant();
            return ext == ".exe" || ext == ".lnk" || ext == ".bat" || ext == ".cmd" || ext == ".msi";
        }

        public static void OpenItem(string path, bool asAdmin)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            string trimmed = path.Trim();
            if (!IsSafeLocalOrShellPath(trimmed))
            {
                throw new UnauthorizedAccessException(Loc.Tf("cfg.unsafe_path_blocked", trimmed));
            }

            if (IsShellClsidPath(trimmed))
            {
                var psiExp = new ProcessStartInfo
                {
                    FileName = GetSystemExplorerPath(),
                    Arguments = "\"" + trimmed + "\"",
                    UseShellExecute = true
                };
                using (Process p = Process.Start(psiExp)) { }
                return;
            }

            var psi = new ProcessStartInfo
            {
                FileName = trimmed,
                UseShellExecute = true
            };
            if (File.Exists(trimmed))
            {
                string workDir = SafeGetDirectoryName(trimmed);
                if (!string.IsNullOrEmpty(workDir) && Directory.Exists(workDir))
                {
                    psi.WorkingDirectory = workDir;
                }
            }
            if (asAdmin)
            {
                psi.Verb = "runas";
            }
            using (Process p = Process.Start(psi)) { }
        }

        public static void OpenFileLocation(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            string trimmed = path.Trim();
            if (!IsSafeLocalDirectoryPath(trimmed)) return;
            string explorerExe = GetSystemExplorerPath();

            if (File.Exists(trimmed) || Directory.Exists(trimmed))
            {
                using (Process p = Process.Start(explorerExe, string.Format("/select,\"{0}\"", trimmed))) { }
            }
            else
            {
                string dir = SafeGetDirectoryName(trimmed);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    string arg = (dir.Length == 3 && dir.EndsWith("\\", StringComparison.Ordinal))
                        ? dir
                        : string.Format("\"{0}\"", dir.TrimEnd('\\'));
                    using (Process p = Process.Start(explorerExe, arg)) { }
                }
            }
        }

        public static void ShowFileProperties(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !IsSafeLocalDirectoryPath(path)) return;
            var info = new SHELLEXECUTEINFO();
            info.cbSize = Marshal.SizeOf(info);
            info.lpVerb = "properties";
            info.lpFile = path;
            info.nShow = 5;
            info.fMask = SEE_MASK_INVOKEIDLIST;
            ShellExecuteEx(ref info);
        }

        public static void MoveToRecycleBin(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !IsSafeLocalDirectoryPath(path))
            {
                throw new UnauthorizedAccessException(Loc.Tf("cfg.unsafe_path_blocked", path ?? string.Empty));
            }

            if (Directory.Exists(path))
            {
                FileSystem.DeleteDirectory(path, UIOption.AllDialogs, RecycleOption.SendToRecycleBin);
            }
            else if (File.Exists(path))
            {
                FileSystem.DeleteFile(path, UIOption.AllDialogs, RecycleOption.SendToRecycleBin);
            }
        }

        public static bool ParseHotkeyString(string text, out uint modifiers, out uint vk)
        {
            modifiers = 0;
            vk = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;

            string[] parts = text.Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string rawPart in parts)
            {
                string part = rawPart.Trim();
                if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) ||
                    part.Equals("Control", StringComparison.OrdinalIgnoreCase))
                {
                    modifiers |= MOD_CONTROL;
                }
                else if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase))
                {
                    modifiers |= MOD_ALT;
                }
                else if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase))
                {
                    modifiers |= MOD_SHIFT;
                }
                else if (part.Equals("Win", StringComparison.OrdinalIgnoreCase))
                {
                    modifiers |= MOD_WIN;
                }
                else if (part.Equals("Space", StringComparison.OrdinalIgnoreCase))
                {
                    vk = 0x20;
                }
                else if (part.Length == 1 && char.IsLetterOrDigit(part[0]))
                {
                    char c = char.ToUpperInvariant(part[0]);
                    vk = (uint)c;
                }
                else
                {
                    System.Windows.Forms.Keys k;
                    int dummy;
                    if (!int.TryParse(part, out dummy) &&
                        Enum.TryParse<System.Windows.Forms.Keys>(part, true, out k))
                    {
                        vk = (uint)k;
                    }
                }
            }
            modifiers |= MOD_NOREPEAT;
            return vk != 0;
        }

        public static Color ParseColorOrDefault(string hex, Color fallback)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(hex)) return fallback;
                object converted = ColorConverter.ConvertFromString(hex.Trim());
                if (converted is Color) return (Color)converted;
            }
            catch { }
            return fallback;
        }

        public static BitmapSource ExtractExtraLargeIcon(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !IsSafeLocalOrShellPath(path)) return null;

            if (IsShellClsidPath(path))
            {
                return ExtractIconFromShellClsid(path);
            }

            bool existsAsDir = Directory.Exists(path);
            bool existsAsFile = !existsAsDir && File.Exists(path);

            string ext = SafeGetExtension(path).ToLowerInvariant();
            if (existsAsFile && (ext == ".exe" || ext == ".lnk" || ext == ".ico"))
            {
                SHFILEINFO shfiDirect = new SHFILEINFO();
                IntPtr resDirect = SHGetFileInfo(path, 0, ref shfiDirect, (uint)Marshal.SizeOf(shfiDirect), SHGFI_ICON | SHGFI_LARGEICON);
                if (resDirect != IntPtr.Zero && shfiDirect.hIcon != IntPtr.Zero)
                {
                    try
                    {
                        BitmapSource bmpDirect = Imaging.CreateBitmapSourceFromHIcon(
                            shfiDirect.hIcon,
                            Int32Rect.Empty,
                            BitmapSizeOptions.FromEmptyOptions());
                        bmpDirect.Freeze();
                        return bmpDirect;
                    }
                    finally
                    {
                        DestroyIcon(shfiDirect.hIcon);
                    }
                }
            }

            SHFILEINFO shfi = new SHFILEINFO();
            uint flags = SHGFI_SYSICONINDEX | SHGFI_LARGEICON;
            uint attrs = 0;

            if (!existsAsDir && !existsAsFile)
            {
                flags |= SHGFI_USEFILEATTRIBUTES;
                attrs = FILE_ATTRIBUTE_NORMAL;
            }
            else if (existsAsDir)
            {
                attrs = FILE_ATTRIBUTE_DIRECTORY;
            }

            IntPtr res = SHGetFileInfo(path, attrs, ref shfi, (uint)Marshal.SizeOf(shfi), flags);
            if (res != IntPtr.Zero && shfi.iIcon >= 0)
            {
                IImageList iml = null;
                try
                {
                    Guid iidImageList = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950");
                    if (SHGetImageList(SHIL_EXTRALARGE, ref iidImageList, out iml) == 0 && iml != null)
                    {
                        IntPtr hIcon = IntPtr.Zero;
                        if (iml.GetIcon(shfi.iIcon, ILD_TRANSPARENT, out hIcon) == 0 && hIcon != IntPtr.Zero)
                        {
                            try
                            {
                                BitmapSource bmp = Imaging.CreateBitmapSourceFromHIcon(
                                    hIcon,
                                    Int32Rect.Empty,
                                    BitmapSizeOptions.FromEmptyOptions());
                                bmp.Freeze();
                                return bmp;
                            }
                            finally
                            {
                                DestroyIcon(hIcon);
                            }
                        }
                    }
                }
                catch { }
                finally
                {
                    if (iml != null)
                    {
                        try { Marshal.ReleaseComObject(iml); } catch { }
                    }
                }
            }

            SHFILEINFO shfiIcon = new SHFILEINFO();
            uint iconFlags = SHGFI_ICON | SHGFI_LARGEICON;
            if (!existsAsDir && !existsAsFile) iconFlags |= SHGFI_USEFILEATTRIBUTES;

            IntPtr res2 = SHGetFileInfo(path, attrs, ref shfiIcon, (uint)Marshal.SizeOf(shfiIcon), iconFlags);
            if (res2 != IntPtr.Zero && shfiIcon.hIcon != IntPtr.Zero)
            {
                try
                {
                    BitmapSource bmp = Imaging.CreateBitmapSourceFromHIcon(
                        shfiIcon.hIcon,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    bmp.Freeze();
                    return bmp;
                }
                finally
                {
                    DestroyIcon(shfiIcon.hIcon);
                }
            }

            return null;
        }

        private static BitmapSource ExtractIconFromShellClsid(string shellPath)
        {
            string clsid = ExtractClsidFromShellPath(shellPath);
            if (string.IsNullOrEmpty(clsid)) return null;

            try
            {
                IntPtr pidl;
                uint sfgao;
                if (SHParseDisplayName("::" + clsid, IntPtr.Zero, out pidl, 0, out sfgao) != 0 || pidl == IntPtr.Zero)
                {
                    return null;
                }

                try
                {
                    SHFILEINFO shfi = new SHFILEINFO();
                    IntPtr res = SHGetFileInfo(pidl, 0, ref shfi, (uint)Marshal.SizeOf(shfi),
                        SHGFI_PIDL | SHGFI_SYSICONINDEX | SHGFI_LARGEICON);
                    if (res != IntPtr.Zero && shfi.iIcon >= 0)
                    {
                        IImageList iml = null;
                        try
                        {
                            Guid iidImageList = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950");
                            if (SHGetImageList(SHIL_EXTRALARGE, ref iidImageList, out iml) == 0 && iml != null)
                            {
                                IntPtr hIcon = IntPtr.Zero;
                                if (iml.GetIcon(shfi.iIcon, ILD_TRANSPARENT, out hIcon) == 0 && hIcon != IntPtr.Zero)
                                {
                                    try
                                    {
                                        BitmapSource bmp = Imaging.CreateBitmapSourceFromHIcon(
                                            hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                                        bmp.Freeze();
                                        return bmp;
                                    }
                                    finally
                                    {
                                        DestroyIcon(hIcon);
                                    }
                                }
                            }
                        }
                        catch { }
                        finally
                        {
                            if (iml != null)
                            {
                                try { Marshal.ReleaseComObject(iml); } catch { }
                            }
                        }
                    }

                    SHFILEINFO shfiDirect = new SHFILEINFO();
                    IntPtr res2 = SHGetFileInfo(pidl, 0, ref shfiDirect, (uint)Marshal.SizeOf(shfiDirect),
                        SHGFI_PIDL | SHGFI_ICON | SHGFI_LARGEICON);
                    if (res2 != IntPtr.Zero && shfiDirect.hIcon != IntPtr.Zero)
                    {
                        try
                        {
                            BitmapSource bmp2 = Imaging.CreateBitmapSourceFromHIcon(
                                shfiDirect.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                            bmp2.Freeze();
                            return bmp2;
                        }
                        finally
                        {
                            DestroyIcon(shfiDirect.hIcon);
                        }
                    }
                }
                finally
                {
                    Marshal.FreeCoTaskMem(pidl);
                }
            }
            catch { }

            return null;
        }

        public static string GetCurrentExecutablePath()
        {
            try
            {
                Assembly selfAsm = typeof(Win32Interop).Assembly;
                if (selfAsm != null && !string.IsNullOrEmpty(selfAsm.Location) && File.Exists(selfAsm.Location))
                {
                    return selfAsm.Location;
                }
            }
            catch { }
            try
            {
                Assembly entry = Assembly.GetEntryAssembly();
                if (entry != null && !string.IsNullOrEmpty(entry.Location) && File.Exists(entry.Location))
                {
                    return entry.Location;
                }
            }
            catch { }
            try
            {
                using (Process proc = Process.GetCurrentProcess())
                {
                    if (proc.MainModule != null && File.Exists(proc.MainModule.FileName))
                    {
                        return proc.MainModule.FileName;
                    }
                }
            }
            catch { }
            return string.Empty;
        }

        public static System.Drawing.Icon GetAppTrayIcon()
        {
            string exePath = GetCurrentExecutablePath();
            if (string.IsNullOrEmpty(exePath)) return null;
            try
            {
                IntPtr[] smallIcons = new IntPtr[1];
                if (ExtractIconEx(exePath, 0, null, smallIcons, 1) > 0 && smallIcons[0] != IntPtr.Zero)
                {
                    try
                    {
                        using (var temp = System.Drawing.Icon.FromHandle(smallIcons[0]))
                        {
                            return (System.Drawing.Icon)temp.Clone();
                        }
                    }
                    finally
                    {
                        DestroyIcon(smallIcons[0]);
                    }
                }
            }
            catch { }
            try
            {
                using (var assoc = System.Drawing.Icon.ExtractAssociatedIcon(exePath))
                {
                    if (assoc != null) return (System.Drawing.Icon)assoc.Clone();
                }
            }
            catch { }
            return null;
        }

        private static ImageSource cachedAppWindowIcon;

        public static ImageSource GetAppWindowIcon()
        {
            if (cachedAppWindowIcon != null) return cachedAppWindowIcon;
            string exePath = GetCurrentExecutablePath();
            if (string.IsNullOrEmpty(exePath)) return null;
            try
            {
                IntPtr[] largeIcons = new IntPtr[1];
                if (ExtractIconEx(exePath, 0, largeIcons, null, 1) > 0 && largeIcons[0] != IntPtr.Zero)
                {
                    try
                    {
                        BitmapSource bmp = Imaging.CreateBitmapSourceFromHIcon(
                            largeIcons[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        bmp.Freeze();
                        cachedAppWindowIcon = bmp;
                        return cachedAppWindowIcon;
                    }
                    finally
                    {
                        DestroyIcon(largeIcons[0]);
                    }
                }
            }
            catch { }
            try
            {
                using (var assoc = System.Drawing.Icon.ExtractAssociatedIcon(exePath))
                {
                    if (assoc != null)
                    {
                        BitmapSource bmp = Imaging.CreateBitmapSourceFromHIcon(
                            assoc.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        bmp.Freeze();
                        cachedAppWindowIcon = bmp;
                        return cachedAppWindowIcon;
                    }
                }
            }
            catch { }
            return null;
        }

        public static bool IsTraditionalChineseCulture(CultureInfo culture)
        {
            if (culture == null) return false;
            string name = culture.Name ?? string.Empty;
            if (name.Equals("zh-TW", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("zh-HK", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("zh-MO", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            return culture.LCID == 1028 || culture.LCID == 3076 || culture.LCID == 5124 || culture.LCID == 31748;
        }

        public static string GetLocalizedShortcutName(CultureInfo uiCulture)
        {
            return IsTraditionalChineseCulture(uiCulture) ? "桌面分類" : "DeskCategory";
        }

        public static string GetLocalizedShortcutName()
        {
            bool isZhTrad = IsTraditionalChineseCulture(CultureInfo.CurrentUICulture) ||
                            IsTraditionalChineseCulture(CultureInfo.InstalledUICulture) ||
                            IsTraditionalChineseCulture(CultureInfo.CurrentCulture);
            return isZhTrad ? "桌面分類" : "DeskCategory";
        }

        public static string GetLocalizedShortcutNameForAppLanguage(string appLanguageCode)
        {
            if (string.IsNullOrWhiteSpace(appLanguageCode))
            {
                return GetLocalizedShortcutName();
            }
            return appLanguageCode.Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase)
                ? "DeskCategory"
                : "桌面分類";
        }

        public static bool CreateDesktopShortcut(out string shortcutPath, out string errorMsg)
        {
            shortcutPath = string.Empty;
            errorMsg = string.Empty;
            string exePath = GetCurrentExecutablePath();
            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
            {
                errorMsg = "Executable path not found.";
                return false;
            }

            object shell = null;
            object shortcut = null;
            try
            {
                string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string shortcutBaseName = GetLocalizedShortcutNameForAppLanguage(Loc.CurrentLanguage);
                shortcutPath = Path.Combine(desktopDir, shortcutBaseName + ".lnk");

                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null)
                {
                    errorMsg = "WScript.Shell COM component is unavailable.";
                    return false;
                }
                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { exePath });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { Path.GetDirectoryName(exePath) });
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { exePath + ",0" });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { shortcutBaseName });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
                return true;
            }
            catch (Exception ex)
            {
                errorMsg = ex.Message;
                return false;
            }
            finally
            {
                if (shortcut != null)
                {
                    try { Marshal.ReleaseComObject(shortcut); } catch { }
                }
                if (shell != null)
                {
                    try { Marshal.ReleaseComObject(shell); } catch { }
                }
            }
        }

        private const uint WTD_UI_NONE = 2;
        private const uint WTD_REVOKE_NONE = 0;
        private const uint WTD_CHOICE_FILE = 1;
        private const uint WTD_STATEACTION_VERIFY = 1;
        private const uint WTD_STATEACTION_CLOSE = 2;
        private const int TRUST_E_NOSIGNATURE = unchecked((int)0x800B0100);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WINTRUST_FILE_INFO
        {
            public uint cbStruct;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string pcwszFilePath;
            public IntPtr hFile;
            public IntPtr pgKnownSubject;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WINTRUST_DATA
        {
            public uint cbStruct;
            public IntPtr pPolicyCallbackData;
            public IntPtr pSIPClientData;
            public uint dwUIChoice;
            public uint fdwRevocationChecks;
            public uint dwUnionChoice;
            public IntPtr pFile;
            public uint dwStateAction;
            public IntPtr hWVTStateData;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string pwszURLReference;
            public uint dwProvFlags;
            public uint dwUIContext;
            public IntPtr pSignatureSettings;
        }

        [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false, CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid pgActionID, IntPtr pWVTData);

        public static AuthenticodeStatus VerifyAuthenticodeSignature(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return AuthenticodeStatus.InvalidOrUntrusted;
            }

            Guid actionGuid = new Guid("{00AAC56B-CD44-11d0-8CC2-00C04FC295EE}");
            IntPtr fileInfoPtr = IntPtr.Zero;
            IntPtr wintrustPtr = IntPtr.Zero;
            bool needsClose = false;

            try
            {
                var fileInfo = new WINTRUST_FILE_INFO
                {
                    cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)),
                    pcwszFilePath = Path.GetFullPath(filePath),
                    hFile = IntPtr.Zero,
                    pgKnownSubject = IntPtr.Zero
                };
                fileInfoPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)));
                Marshal.StructureToPtr(fileInfo, fileInfoPtr, false);

                var wintrustData = new WINTRUST_DATA
                {
                    cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_DATA)),
                    dwUIChoice = WTD_UI_NONE,
                    fdwRevocationChecks = WTD_REVOKE_NONE,
                    dwUnionChoice = WTD_CHOICE_FILE,
                    pFile = fileInfoPtr,
                    dwStateAction = WTD_STATEACTION_VERIFY,
                    hWVTStateData = IntPtr.Zero,
                    dwProvFlags = 0,
                    dwUIContext = 0
                };
                wintrustPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WINTRUST_DATA)));
                Marshal.StructureToPtr(wintrustData, wintrustPtr, false);

                int hr = WinVerifyTrust(IntPtr.Zero, actionGuid, wintrustPtr);
                needsClose = true;

                if (hr == 0) return AuthenticodeStatus.Valid;
                if (hr == TRUST_E_NOSIGNATURE) return AuthenticodeStatus.Unsigned;
                return AuthenticodeStatus.InvalidOrUntrusted;
            }
            catch
            {
                return AuthenticodeStatus.InvalidOrUntrusted;
            }
            finally
            {
                if (needsClose && wintrustPtr != IntPtr.Zero)
                {
                    try
                    {
                        var closeData = (WINTRUST_DATA)Marshal.PtrToStructure(wintrustPtr, typeof(WINTRUST_DATA));
                        closeData.dwStateAction = WTD_STATEACTION_CLOSE;
                        Marshal.StructureToPtr(closeData, wintrustPtr, false);
                        WinVerifyTrust(IntPtr.Zero, actionGuid, wintrustPtr);
                    }
                    catch { }
                }
                if (wintrustPtr != IntPtr.Zero)
                {
                    try { Marshal.DestroyStructure(wintrustPtr, typeof(WINTRUST_DATA)); } catch { }
                    Marshal.FreeHGlobal(wintrustPtr);
                }
                if (fileInfoPtr != IntPtr.Zero)
                {
                    try { Marshal.DestroyStructure(fileInfoPtr, typeof(WINTRUST_FILE_INFO)); } catch { }
                    Marshal.FreeHGlobal(fileInfoPtr);
                }
            }
        }

        public static string GetAuthenticodeSignerSubject(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return null;
            try
            {
                using (X509Certificate rawCert = X509Certificate.CreateFromSignedFile(filePath))
                {
                    if (rawCert == null) return null;
                    using (var cert = new X509Certificate2(rawCert))
                    {
                        return cert.Subject;
                    }
                }
            }
            catch
            {
                return null;
            }
        }
    }

    public static class ShellIconCache
    {
        private const int MaxCacheEntries = 300;
        private static readonly ConcurrentDictionary<string, ImageSource> Cache =
            new ConcurrentDictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

        public static ImageSource GetIcon(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Win32Interop.IsSafeLocalOrShellPath(path)) return null;

            string key = BuildCacheKey(path);
            ImageSource cached;
            if (Cache.TryGetValue(key, out cached))
            {
                return cached;
            }

            if (Cache.Count >= MaxCacheEntries)
            {
                Cache.Clear();
            }

            ImageSource extracted = Win32Interop.ExtractExtraLargeIcon(path);
            if (extracted != null)
            {
                Cache.TryAdd(key, extracted);
            }
            return extracted;
        }

        public static void Clear()
        {
            Cache.Clear();
        }

        private static string BuildCacheKey(string path)
        {
            try
            {
                if (Win32Interop.IsShellClsidPath(path))
                {
                    return "SHELL|" + path.Trim();
                }
                if (Directory.Exists(path))
                {
                    return "DIR|" + path;
                }

                string ext = Win32Interop.SafeGetExtension(path).ToLowerInvariant();
                if (ext == ".exe" || ext == ".lnk" || ext == ".url" || ext == ".ico" || ext == ".msi")
                {
                    return "FILE|" + path;
                }

                return "EXT|" + ext;
            }
            catch
            {
                return path;
            }
        }
    }
}
