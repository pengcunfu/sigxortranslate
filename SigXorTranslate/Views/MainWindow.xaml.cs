using System.ComponentModel;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using SigXorTranslate.Infrastructure;
using SigXorTranslate.Services;
using WpfClipboard = System.Windows.Clipboard;

namespace SigXorTranslate.Views;

/// <summary>
/// 主窗口：WPF 外壳 + WebView2 承载翻译站（DOM 填充必须真实浏览器）。
/// 点关闭默认隐藏到托盘并保留页面，再次打开不重新加载。
/// </summary>
public partial class MainWindow : Window
{
    public const double DefaultWidth = 1120;
    public const double DefaultHeight = 800;

    private readonly SettingsService _settings;
    private readonly List<MenuItem> _siteMenuItems = [];
    private readonly WebView2 _browser = new();
    private CoreWebView2Environment? _env;
    private TaskCompletionSource<bool>? _readyTcs;
    private string? _loadedSiteId;
    private bool _ready;
    private bool _initialized;
    private bool _refHeld;
    private bool _handlersWired;
    private bool _filling;

    /// <summary>用户点击关闭且未设置为隐藏到托盘时触发，由宿主退出进程。</summary>
    public event Action? CloseRequested;
    public event Action? SettingsRequested;

    public bool AllowClose { get; set; }

    public MainWindow(SettingsService settings)
    {
        _settings = settings;
        InitializeComponent();
        Width = DefaultWidth;
        Height = DefaultHeight;

        // WebView2 控件放最后，避免盖住占位提示
        _browser.Visibility = Visibility.Collapsed;
        BrowserHost.Children.Add(_browser);

        foreach (var site in WebTranslateCatalog.All)
        {
            var item = new MenuItem
            {
                Header = site.Name,
                Tag = site,
            };
            if (TryGetSiteIcon(site.Id) is { } icon)
            {
                item.Icon = new Image
                {
                    Source = icon,
                    Width = 16,
                    Height = 16,
                    Stretch = System.Windows.Media.Stretch.Uniform,
                };
            }
            item.Click += OnSiteMenuItemClick;
            TranslateMenu.Items.Add(item);
            _siteMenuItems.Add(item);
        }

        SelectSite(CurrentSite());

        Closed += (_, _) => DisposeBrowser();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (AllowClose)
            return;

        e.Cancel = true;
        if (_settings.Current.MinimizeToTray)
        {
            Hide();
            return;
        }

        CloseRequested?.Invoke();
    }

    public void AttachEnvironment(CoreWebView2Environment env) => _env = env;

    #region 显示 / 隐藏

    public void ShowAndActivate()
    {
        CursorScreen.CenterIfHidden(this, DefaultWidth, DefaultHeight);
        if (!IsVisible)
            Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        CursorScreen.ForceForeground(this);
    }

    /// <summary>隐藏窗口但保留 WebView2 页面，再次打开不重新加载；只在程序退出时释放。</summary>
    public void HideAndRelease()
    {
        if (IsVisible)
            Hide();
    }

    #endregion

    /// <summary>打开窗口；<paramref name="text"/> 非空或 <paramref name="fillClipboard"/> 为 true 时填充原文。</summary>
    public async void ShowAndTranslate(string? text, bool fillClipboard)
    {
        try
        {
            await TranslateCoreAsync(text, fillClipboard);
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, "ShowAndTranslate");
            SetStatus($"翻译窗初始化失败：{ex.Message}", error: true);
        }
    }

    private async Task TranslateCoreAsync(string? text, bool fillClipboard)
    {
        // 先显示窗口（占位提示），WebView2 就绪慢或初始化失败时用户仍能看到界面与错误状态。
        ShowAndActivate();
        await EnsureReadyAsync();

        if (fillClipboard && string.IsNullOrWhiteSpace(text))
            text = TryGetClipboardText();

        if (!string.IsNullOrWhiteSpace(text))
        {
            await FillAsync(text);
            return;
        }

        var site = CurrentSite();
        // EnsureReadyAsync 不再导航；这里负责首次 / 切站。已在加载同站时不要再 Navigate，
        // 否则会中止上一趟导航，NavigationCompleted 报 ConnectionAborted。
        if (IsSameLoaded(site))
            SetStatus($"已打开 {site.Name}");
        else if (!IsLoadingSite(site))
            NavigateHome(site);
    }

    private void OnSiteMenuItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: WebTranslateSite site })
            return;
        SelectSite(site);
        _ = SwitchSiteAsync(site);
    }

    private async Task SwitchSiteAsync(WebTranslateSite site)
    {
        await EnsureReadyAsync();
        _settings.UpdateLastSite(site.Id);
        NavigateHome(site);
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();

    private void OnAboutClick(object sender, RoutedEventArgs e)
    {
        var about = new AboutWindow { Owner = this };
        about.ShowDialog();
    }

    private async void OnCheckUpdateClick(object sender, RoutedEventArgs e)
    {
        await UpdateService.CheckAndApplyAsync(silent: false, owner: this);
    }

    /// <summary>按站点 Id 取品牌图标资源，与 WebTranslateCatalog 的七个站点一一对应。</summary>
    private System.Windows.Media.ImageSource? TryGetSiteIcon(string siteId)
    {
        string key = siteId switch
        {
            "youdao" => "TranslateIconYoudaoActive",
            "sogou" => "TranslateIconSogouActive",
            "baidu" => "TranslateIconBaiduActive",
            "tencent" => "TranslateIconTencentActive",
            "bing" => "TranslateIconMicrosoftActive",
            "google" => "TranslateIconGoogleActive",
            "deepl" => "TranslateIconDeepLActive",
            _ => "",
        };
        return key.Length == 0 ? null : TryFindResource(key) as System.Windows.Media.ImageSource;
    }

    /// <summary>菜单栏里的站点单选：当前站点在标题后标注「（当前）」，不用勾选列以免盖掉品牌图标。</summary>
    private void SelectSite(WebTranslateSite site)
    {
        foreach (var item in _siteMenuItems)
        {
            if (item.Tag is not WebTranslateSite itemSite)
                continue;
            bool active = ReferenceEquals(itemSite, site);
            item.Header = active ? $"{itemSite.Name}（当前）" : itemSite.Name;
            item.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
        }

        Title = $"SigXorTranslate · {site.Name}";
    }

    private WebTranslateSite CurrentSite() =>
        WebTranslateCatalog.FindById(_settings.Current.LastSiteId) ?? WebTranslateCatalog.All[0];

    #region WebView2 生命周期

    private async Task EnsureReadyAsync()
    {
        if (_initialized)
            return;

        _env ??= await WebView2EnvironmentFactory.GetSharedAsync();
        await _browser.EnsureCoreWebView2Async(_env);

        // 控件生命周期内只挂一次：DisposeBrowser 只销毁控件；重挂会重复订阅 ContextMenuRequested。
        if (!_handlersWired)
        {
            WebView2Ui.ConfigureShell(
                _browser.CoreWebView2,
#if DEBUG
                enableDevTools: true,
#else
                enableDevTools: false,
#endif
                allowExternalDrop: false,
                customNativeMenu: true,
                contextMenuTarget: BrowserHost);

            _browser.CoreWebView2.NavigationStarting += (_, _) =>
            {
                if (_initialized)
                    _ready = false;
            };
            _browser.CoreWebView2.NavigationCompleted += OnNavigationCompleted;
            _handlersWired = true;
        }

        _initialized = true;
        _refHeld = true;
        WebView2EnvironmentFactory.AddRef();
        _browser.Visibility = Visibility.Visible;
        Placeholder.Visibility = Visibility.Collapsed;
        // 不在这里 Navigate：TranslateCoreAsync / SwitchSiteAsync / FillAsync 会接着导航；
        // 这里再 Navigate 会被紧跟着的第二次 Navigate 中止，首次打开就会误报 ConnectionAborted。
    }

    private async void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        // TearDown 后的 about:blank / 被顶替的导航一律忽略，避免首次打开残留红字
        if (!_initialized)
            return;

        if (!e.IsSuccess)
        {
            // 被新导航顶替时不要结束 WaitReady，也不要刷红字；等后续成功/真失败
            if (IsTransientNavigationFailure(e.WebErrorStatus))
                return;

            _ready = false;
            _readyTcs?.TrySetResult(false);
            _readyTcs = null;
            SetStatus($"网页加载失败（{e.WebErrorStatus}），请检查网络或 WebView2 运行时", error: true);
            return;
        }

        _ready = true;
        _readyTcs?.TrySetResult(true);
        _readyTcs = null;
        await InjectThinScrollbarAsync();
        var site = CurrentSite();
        if (IsSameLoaded(site))
            SetStatus($"已加载 {site.Name}");
    }

    private static bool IsTransientNavigationFailure(CoreWebView2WebErrorStatus status) =>
        status is CoreWebView2WebErrorStatus.ConnectionAborted
            or CoreWebView2WebErrorStatus.OperationCanceled;

    /// <summary>只在程序退出时销毁控件并释放环境引用；隐藏窗口不再释放页面。</summary>
    private void DisposeBrowser()
    {
        _initialized = false;
        _ready = false;
        _loadedSiteId = null;
        _readyTcs = null;
        if (_refHeld)
        {
            _refHeld = false;
            WebView2EnvironmentFactory.Release();
        }
        try { _browser.Dispose(); } catch { /* 进程退出路径 */ }
    }

    private void NavigateHome(WebTranslateSite site)
    {
        if (_browser.CoreWebView2 is null)
            return;
        _ready = false;
        _browser.CoreWebView2.Navigate(site.HomeUrl.ToString());
        _loadedSiteId = site.Id;
        SetStatus($"已加载 {site.Name}");
    }

    private bool IsSameLoaded(WebTranslateSite site) =>
        string.Equals(_loadedSiteId, site.Id, StringComparison.OrdinalIgnoreCase) && _ready;

    private bool IsLoadingSite(WebTranslateSite site) =>
        !_ready && string.Equals(_loadedSiteId, site.Id, StringComparison.OrdinalIgnoreCase);

    #endregion

    #region 填充剪贴板

    private async Task FillAsync(string text)
    {
        if (_filling)
            return;
        _filling = true;
        try
        {
            await EnsureReadyAsync();
            var site = CurrentSite();
            if (!_ready || !IsSameLoaded(site))
            {
                SetStatus($"正在打开 {site.Name}…");
                NavigateHome(site);
                if (!await WaitReadyAsync(TimeSpan.FromSeconds(25)))
                {
                    SetStatus("网页加载超时，请稍后重试", warning: true);
                    return;
                }
            }

            Exception? lastError = null;
            for (var attempt = 0; attempt < 4; attempt++)
            {
                try
                {
                    if (_browser.CoreWebView2 is null)
                        break;
                    var json = await _browser.CoreWebView2.ExecuteScriptAsync(
                        WebFillAutomation.BuildFillScript(site.Id, text));
                    if (TryParseFillResult(json, out var ok, out var detail))
                    {
                        if (ok)
                        {
                            SetStatus($"已把剪贴板内容填入 {site.Name}");
                            return;
                        }
                        lastError = new InvalidOperationException(detail);
                    }
                }
                catch (Exception ex)
                {
                    lastError = ex;
                    break;
                }

                await Task.Delay(400);
            }

            SetStatus($"未能自动填入 {site.Name}（{lastError?.Message ?? "未知原因"}），可手动 Ctrl+V 粘贴", warning: true);
        }
        finally
        {
            _filling = false;
        }
    }

    private async Task<bool> WaitReadyAsync(TimeSpan timeout)
    {
        if (_ready)
            return true;
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _readyTcs = tcs;
        if (_ready)
        {
            _readyTcs = null;
            return true;
        }
        var winner = await Task.WhenAny(tcs.Task, Task.Delay(timeout));
        return ReferenceEquals(winner, tcs.Task) && tcs.Task.Result;
    }

    private static bool TryParseFillResult(string? json, out bool ok, out string detail)
    {
        ok = false;
        detail = "未知原因";
        if (string.IsNullOrWhiteSpace(json))
            return false;
        try
        {
            if (json.Length >= 2 && json[0] == '"' && json[^1] == '"')
                json = JsonSerializer.Deserialize<string>(json) ?? json;

            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("ok", out var okEl) && okEl.ValueKind == JsonValueKind.True)
                ok = true;
            if (doc.RootElement.TryGetProperty("detail", out var detailEl))
                detail = detailEl.GetString() ?? detail;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string? TryGetClipboardText()
    {
        try
        {
            return WpfClipboard.ContainsText() ? WpfClipboard.GetText()?.Trim() : null;
        }
        catch
        {
            return null;
        }
    }

    #endregion

    private async Task InjectThinScrollbarAsync()
    {
        const string script = """
            (function () {
              const id = 'sigxor-thin-scrollbar';
              if (document.getElementById(id)) return;
              const style = document.createElement('style');
              style.id = id;
              style.textContent = `
                html { scrollbar-width: thin; }
                ::-webkit-scrollbar { width: 5px; height: 5px; }
                ::-webkit-scrollbar-track { background: transparent; }
                ::-webkit-scrollbar-thumb { background: rgba(0,0,0,.28); border-radius: 3px; }
                ::-webkit-scrollbar-thumb:hover { background: rgba(0,0,0,.42); }
              `;
              (document.head || document.documentElement).appendChild(style);
            })();
            """;
        try
        {
            if (_browser.CoreWebView2 is not null)
                await _browser.CoreWebView2.ExecuteScriptAsync(script);
        }
        catch
        {
            // 被站点 CSP 拦下，忽略
        }
    }

    private void SetStatus(string message, bool warning = false, bool error = false)
    {
        void Apply()
        {
            // 正常状态（加载完成 / 填充成功）不显示提示行，只有警告和错误才占位
            if (!warning && !error)
            {
                StatusText.Text = string.Empty;
                StatusPanel.Visibility = Visibility.Collapsed;
                return;
            }

            StatusText.Text = message;
            StatusPanel.Visibility = Visibility.Visible;
            StatusText.Foreground = error
                ? (System.Windows.Media.Brush)FindResource("DangerBrush")
                : (System.Windows.Media.Brush)FindResource("WarningBrush");
        }

        if (Dispatcher.CheckAccess())
            Apply();
        else
            Dispatcher.BeginInvoke(Apply);
    }
}
