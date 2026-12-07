using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DeskCategory
{
    public class DesktopDragSelectionEventArgs : EventArgs
    {
        public Rect ScreenRectDip { get; set; }
        public Rect ScreenRectPx { get; set; }
    }

    public class DesktopHookService : IDisposable
    {
        private const int WH_MOUSE_LL = 14;
        private const int WM_MOUSEMOVE = 0x0200;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;

        private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public Win32Interop.POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        private IntPtr hookId = IntPtr.Zero;
        private LowLevelMouseProc procDelegate;
        private readonly Dispatcher dispatcher;

        private volatile bool isDisposed = false;
        private bool isTrackingDown = false;
        private bool isShowingSelection = false;
        private Win32Interop.POINT dragStartPx;
        private Win32Interop.POINT lastClickPx;
        private uint lastClickTime = 0;
        private int lastMoveTick = 0;

        private SelectionOverlayWindow overlayWindow;

        public bool EnableDoubleClickToggle { get; set; }
        public bool EnableDragCreate { get; set; }

        public event EventHandler DesktopBlankDoubleClicked;
        public event EventHandler<DesktopDragSelectionEventArgs> DesktopDragCompleted;

        public DesktopHookService(Dispatcher uiDispatcher)
        {
            dispatcher = uiDispatcher;
            procDelegate = HookCallback;
        }

        public void Start()
        {
            if (isDisposed || hookId != IntPtr.Zero) return;
            try
            {
                using (Process curProcess = Process.GetCurrentProcess())
                using (ProcessModule curModule = curProcess.MainModule)
                {
                    IntPtr hMod = curModule != null ? GetModuleHandle(curModule.ModuleName) : IntPtr.Zero;
                    hookId = SetWindowsHookEx(WH_MOUSE_LL, procDelegate, hMod, 0);
                }
            }
            catch
            {
                hookId = IntPtr.Zero;
            }
        }

        public void Stop()
        {
            if (hookId != IntPtr.Zero)
            {
                try { UnhookWindowsHookEx(hookId); } catch { }
                hookId = IntPtr.Zero;
            }
            if (dispatcher != null && !dispatcher.HasShutdownStarted)
            {
                if (dispatcher.CheckAccess())
                {
                    CloseOverlayOnUi();
                }
                else
                {
                    try { dispatcher.BeginInvoke((Action)CloseOverlayOnUi); } catch { }
                }
            }
        }

        public void Dispose()
        {
            isDisposed = true;
            Stop();
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0 && lParam != IntPtr.Zero && !isDisposed)
                {
                    int msg = unchecked((int)wParam.ToInt64());
                    MSLLHOOKSTRUCT hookStruct = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));

                    // Ignore injected mouse events and NEVER intercept right-click/right-drag
                    if ((hookStruct.flags & 0x01) == 0)
                    {
                        if (msg == WM_LBUTTONDOWN)
                        {
                            bool onDesktopSurface = Win32Interop.IsPointOnBlankDesktop(hookStruct.pt);
                            bool onDesktopIcon = onDesktopSurface && Win32Interop.IsPointOnDesktopIcon(hookStruct.pt);

                            if (onDesktopSurface && !onDesktopIcon)
                            {
                                if (EnableDoubleClickToggle)
                                {
                                    uint dblTime = Win32Interop.GetDoubleClickTime();
                                    uint dt = unchecked(hookStruct.time - lastClickTime);
                                    int dx = Math.Abs(hookStruct.pt.X - lastClickPx.X);
                                    int dy = Math.Abs(hookStruct.pt.Y - lastClickPx.Y);

                                    if (lastClickTime != 0 && dt <= dblTime && dx <= 6 && dy <= 6)
                                    {
                                        lastClickTime = 0;
                                        isTrackingDown = false;
                                        if (!dispatcher.HasShutdownStarted)
                                        {
                                            dispatcher.BeginInvoke((Action)(() =>
                                            {
                                                if (isDisposed) return;
                                                EventHandler handler = DesktopBlankDoubleClicked;
                                                if (handler != null) handler(this, EventArgs.Empty);
                                            }));
                                        }
                                    }
                                    else
                                    {
                                        lastClickTime = hookStruct.time;
                                        lastClickPx = hookStruct.pt;
                                    }
                                }

                                if (EnableDragCreate)
                                {
                                    isTrackingDown = true;
                                    isShowingSelection = false;
                                    dragStartPx = hookStruct.pt;
                                }
                            }
                            else
                            {
                                isTrackingDown = false;
                                isShowingSelection = false;
                            }
                        }
                        else if (msg == WM_MOUSEMOVE && isTrackingDown)
                        {
                            int dx = Math.Abs(hookStruct.pt.X - dragStartPx.X);
                            int dy = Math.Abs(hookStruct.pt.Y - dragStartPx.Y);
                            if (dx > 36 && dy > 36)
                            {
                                isShowingSelection = true;
                                int now = Environment.TickCount;
                                if (unchecked(now - lastMoveTick) >= 16)
                                {
                                    lastMoveTick = now;
                                    Win32Interop.POINT startCopy = dragStartPx;
                                    Win32Interop.POINT endCopy = hookStruct.pt;
                                    if (!dispatcher.HasShutdownStarted)
                                    {
                                        dispatcher.BeginInvoke((Action)(() => UpdateOverlayOnUi(startCopy, endCopy)));
                                    }
                                }
                            }
                        }
                        else if (msg == WM_LBUTTONUP && isTrackingDown)
                        {
                            bool wasShowing = isShowingSelection;
                            Win32Interop.POINT startCopy = dragStartPx;
                            Win32Interop.POINT endCopy = hookStruct.pt;

                            isTrackingDown = false;
                            isShowingSelection = false;

                            if (wasShowing && !dispatcher.HasShutdownStarted)
                            {
                                dispatcher.BeginInvoke((Action)(() => CompleteSelectionOnUi(startCopy, endCopy)));
                            }
                        }
                    }
                }
            }
            catch
            {
                isTrackingDown = false;
                isShowingSelection = false;
            }

            return CallNextHookEx(hookId, nCode, wParam, lParam);
        }

        private Rect PixelsToDipRect(Win32Interop.POINT p1, Win32Interop.POINT p2)
        {
            double dpiX = 1.0;
            double dpiY = 1.0;
            try
            {
                if (overlayWindow != null)
                {
                    PresentationSource src = PresentationSource.FromVisual(overlayWindow);
                    if (src != null && src.CompositionTarget != null)
                    {
                        dpiX = src.CompositionTarget.TransformToDevice.M11;
                        dpiY = src.CompositionTarget.TransformToDevice.M22;
                    }
                }
                else
                {
                    using (System.Drawing.Graphics g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero))
                    {
                        dpiX = g.DpiX / 96.0;
                        dpiY = g.DpiY / 96.0;
                    }
                }
            }
            catch { }

            double left = Math.Min(p1.X, p2.X) / dpiX;
            double top = Math.Min(p1.Y, p2.Y) / dpiY;
            double width = Math.Abs(p2.X - p1.X) / dpiX;
            double height = Math.Abs(p2.Y - p1.Y) / dpiY;
            return new Rect(left, top, width, height);
        }

        private Rect PixelsToRawRect(Win32Interop.POINT p1, Win32Interop.POINT p2)
        {
            double left = Math.Min(p1.X, p2.X);
            double top = Math.Min(p1.Y, p2.Y);
            double width = Math.Abs(p2.X - p1.X);
            double height = Math.Abs(p2.Y - p1.Y);
            return new Rect(left, top, width, height);
        }

        private void UpdateOverlayOnUi(Win32Interop.POINT p1, Win32Interop.POINT p2)
        {
            if (isDisposed || dispatcher.HasShutdownStarted) return;
            if (overlayWindow == null)
            {
                overlayWindow = new SelectionOverlayWindow();
                overlayWindow.Show();
            }

            Rect r = PixelsToDipRect(p1, p2);
            overlayWindow.UpdateBounds(r);
        }

        private void CompleteSelectionOnUi(Win32Interop.POINT p1, Win32Interop.POINT p2)
        {
            if (isDisposed || dispatcher.HasShutdownStarted) return;
            Rect rDip = PixelsToDipRect(p1, p2);
            Rect rPx = PixelsToRawRect(p1, p2);
            CloseOverlayOnUi();

            if (rDip.Width >= 80 && rDip.Height >= 60)
            {
                EventHandler<DesktopDragSelectionEventArgs> handler = DesktopDragCompleted;
                if (handler != null)
                {
                    handler(this, new DesktopDragSelectionEventArgs
                    {
                        ScreenRectDip = rDip,
                        ScreenRectPx = rPx
                    });
                }
            }
        }

        private void CloseOverlayOnUi()
        {
            if (overlayWindow != null)
            {
                try { overlayWindow.Close(); } catch { }
                overlayWindow = null;
            }
        }
    }

    internal class SelectionOverlayWindow : Window
    {
        private readonly Rectangle rectShape;

        public SelectionOverlayWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            IsHitTestVisible = false;
            ResizeMode = ResizeMode.NoResize;

            rectShape = new Rectangle
            {
                Fill = new SolidColorBrush(Color.FromArgb(48, 37, 99, 235)),
                Stroke = new SolidColorBrush(Color.FromArgb(225, 96, 165, 250)),
                StrokeThickness = 2,
                RadiusX = 0,
                RadiusY = 0,
                StrokeDashArray = new DoubleCollection { 4, 3 }
            };
            Content = rectShape;

            SourceInitialized += (s, e) =>
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                Win32Interop.MakeOverlayNoActivate(hwnd);
                Win32Interop.ApplySquareCorners(hwnd);
            };
        }

        public void UpdateBounds(Rect rect)
        {
            Left = rect.Left;
            Top = rect.Top;
            Width = Math.Max(4, rect.Width);
            Height = Math.Max(4, rect.Height);
        }
    }
}
