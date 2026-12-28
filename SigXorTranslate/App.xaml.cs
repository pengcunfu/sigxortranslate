using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using SigXorTranslate.Infrastructure;
using SigXorTranslate.Services;
using SigXorTranslate.Views;

namespace SigXorTranslate;

/// <summary>
/// 应用入口：托盘、全局热键与翻译主窗口都在这里装配。
/// 关闭主窗口默认只是隐藏（进托盘），可在设置里改为直接退出。
/// </summary>
public partial class App : Application
{
    private TrayIconHost? _tray;
    private SettingsService? _settings;
    private HwndSource? _hotkeySource;
    private GlobalHotkeyService? _hotkey;
    private HwndSourceHook? _hotkeyHook;
    private MainWindow? _mainWindow;
    private SettingsWindow? _settingsWindow;
    private bool _exiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            CrashLog.Write(args.Exception, "Dispatcher");
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            CrashLog.Write(args.ExceptionObject as Exception, "AppDomain");
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            CrashLog.Write(args.Exception, "Task");
            args.SetObserved();
        };

        if (!SingleInstance.TryStartAsPrimary())
        {
            Shutdown();
            return;
        }

        AppPaths.EnsureCreated();
        _settings = new SettingsService();
        SettingsService.Normalize(_settings.Current);

        if (_settings.Current.AutoStartWithWindows)
        {
            try { AutostartHelper.Set(true); } catch { /* 注册表不可写时忽略 */ }
        }

        HotkeyCaptureState.Changed += OnHotkeyCaptureChanged;
        EnsureHotkeyHost();

        _tray = new TrayIconHost("SigXorTranslate", LoadTrayIcon());
        _tray.MainWindowRequested += () => Dispatcher.InvokeAsync(() => ShowMainWindow(fillClipboard: false));
        _tray.TranslateClipboardRequested += () => Dispatcher.InvokeAsync(() => ShowMainWindow(fillClipboard: true));
        _tray.SettingsRequested += () => Dispatcher.InvokeAsync(ShowSettings);
        _tray.ExitRequested += () => Dispatcher.InvokeAsync(ExitApp);

        SingleInstance.StartActivateListener(Dispatcher, () => ShowMainWindow(fillClipboard: false));
        ApplyHotkey(notify: true);

        bool silent = e.Args.Any(a =>
            string.Equals(a, AutostartHelper.SilentArgument, StringComparison.OrdinalIgnoreCase));
        if (!silent)
            ShowMainWindow(fillClipboard: false);
    }

    #region 全局热键

    private void EnsureHotkeyHost()
    {
        if (_hotkeySource is not null)
            return;

        _hotkeySource = new HwndSource(new HwndSourceParameters("SigXorTranslateHotkeyHost")
        {
            ParentWindow = new IntPtr(-3), // HWND_MESSAGE
            WindowStyle = 0,
            Width = 0,
            Height = 0,
        });
        _hotkey = new GlobalHotkeyService(_hotkeySource.Handle);
        _hotkey.Pressed += () => Dispatcher.BeginInvoke(new Action(() => ShowMainWindow(fillClipboard: true)));
        _hotkeyHook = (IntPtr _, int msg, IntPtr wParam, IntPtr _, ref bool handled) =>
        {
            if (_hotkey!.HandleMessage(msg, wParam))
                handled = true;
            return IntPtr.Zero;
        };
        _hotkeySource.AddHook(_hotkeyHook);
    }

    private bool ApplyHotkey(string? hotkey, bool notify)
    {
        if (_hotkey is null)
            return false;
        bool ok = _hotkey.Apply(hotkey);
        if (!ok && notify)
        {
            ShowBalloon($"快捷键 {hotkey} 注册失败，可能已被其它程序占用或格式无效。可在托盘菜单「设置」中更换。",
                Forms.ToolTipIcon.Warning);
        }
        return ok;
    }

    private void ApplyHotkey(bool notify) => ApplyHotkey(_settings?.Current.Hotkey, notify);

    /// <summary>录制快捷键期间挂起全局热键；结束后恢复。</summary>
    private void OnHotkeyCaptureChanged(bool capturing)
    {
        void Apply()
        {
            if (capturing)
            {
                _hotkey?.Suspend();
                return;
            }

            _hotkey?.Resume();
            ApplyHotkey(notify: false);
        }

        if (Dispatcher.CheckAccess())
            Apply();
        else
            Dispatcher.BeginInvoke(new Action(Apply));
    }

    #endregion

    /// <summary>显示翻译主窗口；<paramref name="fillClipboard"/> 为 true 时把剪贴板文本填入当前翻译站。</summary>
    public void ShowMainWindow(bool fillClipboard)
    {
        if (_exiting || _settings is null) return;

        if (_mainWindow is null)
        {
            _mainWindow = new MainWindow(_settings);
            _mainWindow.CloseRequested += ExitApp;
            _mainWindow.SettingsRequested += ShowSettings;

            // 环境创建是异步的，真正的初始化在首次显示时完成。
            MainWindow window = _mainWindow;
            _ = Dispatcher.InvokeAsync(async () =>
            {
                try
                {
                    var env = await WebView2EnvironmentFactory.GetSharedAsync();
                    window.AttachEnvironment(env);
                }
                catch
                {
                    // 环境创建失败由 MainWindow 自己的错误状态提示
                }
            });
        }

        _mainWindow.ShowAndTranslate(text: null, fillClipboard);
    }

    private void ShowSettings()
    {
        if (_exiting || _settings is null) return;
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        var dialog = new SettingsWindow(_settings, hotkey => ApplyHotkey(hotkey, notify: false));
        _settingsWindow = dialog;
        if (_mainWindow is { IsVisible: true })
            dialog.Owner = _mainWindow;
        try
        {
            dialog.ShowDialog();
        }
        finally
        {
            _settingsWindow = null;
            ApplyHotkey(notify: false);
        }
    }

    private void ShowBalloon(string message, Forms.ToolTipIcon icon = Forms.ToolTipIcon.Info)
    {
        if (Dispatcher.CheckAccess())
            _tray?.ShowBalloon("SigXorTranslate", message, icon);
        else
            Dispatcher.BeginInvoke(new Action(() => _tray?.ShowBalloon("SigXorTranslate", message, icon)));
    }

    private void ExitApp()
    {
        if (_exiting) return;
        _exiting = true;

        HotkeyCaptureState.Changed -= OnHotkeyCaptureChanged;
        try { _hotkey?.Dispose(); } catch (Exception ex) { CrashLog.Write(ex, "ExitApp.Hotkey"); }
        try { _hotkeySource?.Dispose(); } catch { }
        _hotkey = null;
        _hotkeySource = null;
        try { _tray?.Dispose(); } catch (Exception ex) { CrashLog.Write(ex, "ExitApp.Tray"); }
        SingleInstance.Dispose();

        if (_mainWindow is not null)
        {
            _mainWindow.AllowClose = true;
            try { _mainWindow.Close(); } catch { }
            _mainWindow = null;
        }

        try { Shutdown(); } catch { }
        // 个别 WebView2 / COM 释放会让 WPF 清理滞留；用户要求退出时进程必须真正退出。
        Environment.Exit(0);
    }

    private static System.Drawing.Icon? LoadTrayIcon()
    {
        try
        {
            string? exe = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
                return System.Drawing.Icon.ExtractAssociatedIcon(exe);
        }
        catch
        {
            // 回退到系统默认图标
        }
        return null;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (!_exiting)
        {
            HotkeyCaptureState.Changed -= OnHotkeyCaptureChanged;
            try { _hotkey?.Dispose(); } catch { }
            try { _hotkeySource?.Dispose(); } catch { }
            try { _tray?.Dispose(); } catch { }
            SingleInstance.Dispose();
        }
        base.OnExit(e);
    }
}
