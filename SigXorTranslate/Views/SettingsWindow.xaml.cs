using System.Reflection;
using System.Windows;
using SigXorTranslate.Infrastructure;
using SigXorTranslate.Services;

namespace SigXorTranslate.Views;

/// <summary>快捷键与常规设置对话框（查看 / 录制全局热键、托盘与开机自启）。</summary>
public partial class SettingsWindow : Window
{
    private readonly SettingsService _settings;
    private readonly Func<string, bool> _applyHotkey;

    public SettingsWindow(SettingsService settings, Func<string, bool> applyHotkey)
    {
        _settings = settings;
        _applyHotkey = applyHotkey;
        InitializeComponent();

        var current = settings.Current;
        HotkeyBox.Hotkey = current.Hotkey;
        MinimizeToTrayBox.IsChecked = current.MinimizeToTray;
        AutoStartBox.IsChecked = current.AutoStartWithWindows;
        VersionText.Text = $"SigXorTranslate {ResolveVersion()}";
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        string hotkey = HotkeyBox.Hotkey;
        if (!HotkeyParser.TryParse(hotkey, out HotkeyGesture gesture)
            || !HotkeyValidator.Validate(gesture).IsValid)
        {
            ShowError("请先录制一个有效的组合键（至少包含 Ctrl、Alt、Win 之一）。");
            return;
        }

        string canonical = HotkeyParser.FormatCanonical(gesture);
        if (!_applyHotkey(canonical))
        {
            ShowError($"快捷键 {canonical} 注册失败，可能已被其它程序占用，请换一个。");
            return;
        }

        bool autoStart = AutoStartBox.IsChecked == true;
        _settings.UpdateHotkey(canonical);
        _settings.UpdateGeneral(MinimizeToTrayBox.IsChecked == true, autoStart);
        try { AutostartHelper.Set(autoStart); } catch { /* 注册表不可写时忽略 */ }

        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        HotkeyBox.CancelCapture();
        DialogResult = false;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private static string ResolveVersion()
    {
        Assembly assembly = Assembly.GetExecutingAssembly();
        string? info = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
            return info;
        Version? version = assembly.GetName().Version;
        return version is null ? "0.1.0" : $"{version.Major}.{version.Minor}.{version.Build}";
    }
}
