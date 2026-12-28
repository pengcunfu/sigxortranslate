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
        // 更新助手模式：旧 exe 作为第二个进程运行（不建窗口、不抢单实例锁），
        // 等待主进程退出后替换 exe 并看门狗校验。
        if (e.Args.Length > 0 && string.Equals(e.Args[0], "--updater", StringComparison.OrdinalIgnoreCase))
        {
            int code = Updater.Run(e.Args.Skip(1).ToArray());
            Environment.Exit(code);
            return;
        }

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

        // 启动成功（单实例锁已拿到）立刻写就绪标记：更新器看门狗据此判定新版本可用，
        // 放在 WebView2 初始化等耗时步骤之前，避免被误判启动超时而回滚。
        Updater.MarkReady();
        StartupHooks.ParseArgs(e.Args);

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
        _tray.CheckUpdateRequested += () => Dispatcher.InvokeAsync(() => _ = CheckUpdatesManuallyAsync());
        _tray.ExitRequested += () => Dispatcher.InvokeAsync(ExitApp);

        SingleInstance.StartActivateListener(Dispatcher, () => ShowMainWindow(fillClipboard: false));
        ApplyHotkey(notify: true);
        NotifyStartupHooks();

        bool silent = e.Args.Any(a =>
            string.Equals(a, AutostartHelper.SilentArgument, StringComparison.OrdinalIgnoreCase));
        if (!silent)
            ShowMainWindow(fillClipboard: false);

        ScheduleAutoUpdateCheck();
    }

    #region 更新

    /// <summary>启动后延迟数秒静默检查更新；已最新或失败不打扰用户，有新版本时确认是否下载。</summary>
    private void ScheduleAutoUpdateCheck()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        timer.Tick += async (_, _) =>
        {
            timer.Stop();
            if (_exiting || _settings is null || !_settings.Current.AutoCheckUpdates)
                return;
            try
            {
                Window? owner = _mainWindow is { IsVisible: true } ? _mainWindow : null;
                await UpdateService.CheckAndApplyAsync(silent: true, owner);
            }
            catch (Exception ex)
            {
                CrashLog.Write(ex, "AutoUpdate");
            }
        };
        timer.Start();
    }

    private async Task CheckUpdatesManuallyAsync()
    {
        if (_exiting)
            return;
        Window? owner = _mainWindow is { IsVisible: true } ? _mainWindow : null;
        await UpdateService.CheckAndApplyAsync(silent: false, owner);
    }

    /// <summary>更新器重启后携带的参数：提示已更新 / 已回滚。</summary>
    private void NotifyStartupHooks()
    {
        if (StartupHooks.UpdatedTo is { Length: > 0 } updatedTo)
        {
            ShowBalloon($"已更新到版本 {updatedTo}。");
        }
        else if (StartupHooks.RolledBackFrom is { Length: > 0 } from)
        {
            string to = StartupHooks.RolledBackTo is { Length: > 0 } t ? t : "上一版本";
            ShowBalloon($"新版本 {from} 启动失败，已自动回滚到 {to}。", Forms.ToolTipIcon.Warning);
        }
    }

    /// <summary>由更新器请求主进程干净退出（托盘、热键、WebView2 全部释放）。</summary>
    public static void RequestExit()
    {
        if (Current is App app)
        {
            if (app.Dispatcher.CheckAccess())
                app.ExitApp();
            else
                app.Dispatcher.Invoke(app.ExitApp);
        }
    }

    #endregion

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
