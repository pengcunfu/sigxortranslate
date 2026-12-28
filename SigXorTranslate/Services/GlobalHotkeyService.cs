using System.Runtime.InteropServices;

namespace SigXorTranslate.Services;

/// <summary>
/// 单个全局组合键（RegisterHotKey）。热键绑定到专用隐藏消息窗，
/// 由 WPF 的 <c>HwndSource.AddHook</c> 把 <c>WM_HOTKEY</c> 转发到 <see cref="HandleMessage"/>。
/// </summary>
public sealed class GlobalHotkeyService : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const int HotkeyId = 0x5354;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private IntPtr _hwnd;
    private bool _suspended;

    public event Action? Pressed;

    public string Hotkey { get; private set; } = string.Empty;
    public bool Registered { get; private set; }

    public GlobalHotkeyService(IntPtr hwnd) => _hwnd = hwnd;

    /// <summary>注册组合键；格式非法或被占用时返回 false。</summary>
    public bool Apply(string? hotkey)
    {
        Unregister();
        Hotkey = string.Empty;
        Registered = false;
        if (_hwnd == IntPtr.Zero || _suspended || string.IsNullOrWhiteSpace(hotkey))
            return false;
        if (!HotkeyParser.TryParse(hotkey, out HotkeyGesture gesture)
            || !HotkeyValidator.Validate(gesture).IsValid)
        {
            return false;
        }

        // 不加 MOD_NOREPEAT：部分环境下会导致注册失败（沿用 DevEnv 历史行为）
        Registered = RegisterHotKey(_hwnd, HotkeyId, (uint)gesture.Modifiers, (uint)gesture.VirtualKey);
        if (Registered)
            Hotkey = HotkeyParser.FormatCanonical(gesture);
        return Registered;
    }

    /// <summary>录制快捷键期间注销热键，避免旧组合键抢先触发。</summary>
    public void Suspend()
    {
        _suspended = true;
        Unregister();
    }

    public void Resume() => _suspended = false;

    /// <summary>挂到 <c>HwndSource.AddHook</c>；处理掉 WM_HOTKEY 并返回 true。</summary>
    public bool HandleMessage(int msg, IntPtr wParam)
    {
        if (msg != WmHotkey || _suspended)
            return false;
        if (wParam.ToInt32() != HotkeyId)
            return false;

        Pressed?.Invoke();
        return true;
    }

    public void Dispose() => Unregister();

    private void Unregister()
    {
        if (_hwnd != IntPtr.Zero)
            UnregisterHotKey(_hwnd, HotkeyId);
        Registered = false;
    }
}
