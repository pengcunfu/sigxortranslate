using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Forms = System.Windows.Forms;

namespace SigXorTranslate.Infrastructure;

/// <summary>把窗口摆到鼠标所在显示器的工作区中心（多屏时跟随光标）。</summary>
public static class CursorScreen
{
    private const uint MonitorDefaultToNearest = 2;
    private const int MdtEffectiveDpi = 0;

    /// <summary>窗口尚未显示时居中到光标所在屏；已显示则不动，避免用户拖到别处后又被拽回去。</summary>
    public static void CenterIfHidden(Window window, double width, double height)
    {
        if (window.IsVisible && window.WindowState != WindowState.Minimized)
            return;

        var screen = Forms.Screen.FromPoint(Forms.Cursor.Position)
            ?? Forms.Screen.PrimaryScreen
            ?? Forms.Screen.AllScreens.FirstOrDefault();
        double left, top, workWidth, workHeight;
        if (screen is null)
        {
            Rect fallback = SystemParameters.WorkArea;
            left = fallback.Left;
            top = fallback.Top;
            workWidth = fallback.Width;
            workHeight = fallback.Height;
        }
        else
        {
            var area = screen.WorkingArea;
            double scale = GetScaleForPoint(area.Left + area.Width / 2, area.Top + area.Height / 2);
            left = area.Left / scale;
            top = area.Top / scale;
            workWidth = area.Width / scale;
            workHeight = area.Height / scale;
        }

        window.WindowStartupLocation = WindowStartupLocation.Manual;
        if (window.WindowState == WindowState.Minimized)
            window.WindowState = WindowState.Normal;

        window.Width = width;
        window.Height = height;
        window.Left = Math.Round(left + (workWidth - width) / 2);
        window.Top = Math.Round(top + (workHeight - height) / 2);
    }

    /// <summary>把窗口拉到前台（托盘 / 热键 / 二次启动唤起时，后台进程直接 Activate 常被系统拒绝）。</summary>
    public static void ForceForeground(Window window)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
        {
            window.Activate();
            return;
        }

        IntPtr foreground = GetForegroundWindow();
        uint foregroundThread = foreground != IntPtr.Zero
            ? GetWindowThreadProcessId(foreground, out _)
            : 0;
        uint targetThread = GetWindowThreadProcessId(hwnd, out _);
        uint currentThread = GetCurrentThreadId();

        bool attachedFg = false;
        bool attachedCur = false;
        try
        {
            if (foregroundThread != 0 && foregroundThread != targetThread)
                attachedFg = AttachThreadInput(foregroundThread, targetThread, true);
            if (currentThread != targetThread)
                attachedCur = AttachThreadInput(currentThread, targetThread, true);

            BringWindowToTop(hwnd);
            SetForegroundWindow(hwnd);
            window.Activate();
        }
        finally
        {
            if (attachedCur)
                AttachThreadInput(currentThread, targetThread, false);
            if (attachedFg)
                AttachThreadInput(foregroundThread, targetThread, false);
        }
    }

    private static double GetScaleForPoint(int x, int y)
    {
        try
        {
            IntPtr monitor = MonitorFromPoint(new NativePoint(x, y), MonitorDefaultToNearest);
            if (monitor == IntPtr.Zero)
                return 1.0;
            if (GetDpiForMonitor(monitor, MdtEffectiveDpi, out uint dpiX, out _) != 0 || dpiX == 0)
                return 1.0;
            return dpiX / 96.0;
        }
        catch
        {
            return 1.0;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;

        public NativePoint(int x, int y)
        {
            X = x;
            Y = y;
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(NativePoint pt, uint dwFlags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
}
