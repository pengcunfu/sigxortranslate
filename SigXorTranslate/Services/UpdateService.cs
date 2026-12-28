using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using SigXorTranslate.Views;

namespace SigXorTranslate.Services;

/// <summary>
/// 自研版本自更新服务：读取 GitHub Releases 的 latest.json 清单 → 下载 exe（SHA256 校验）
/// → 交给内嵌更新器替换并重启。
/// 更新源走 github.com 的 /releases/latest/download/ 静态地址，不调用 api.github.com，
/// 避免未认证 API 的 60 次/小时限流。可用环境变量 SIGXORTRANSLATE_UPDATE_MANIFEST 覆盖清单地址（本地联调用）。
/// </summary>
public sealed class UpdateService
{
    public const string LatestManifestUrl =
        "https://github.com/pengcunfu/sigxortranslate/releases/latest/download/latest.json";
    public const string ManifestEnvVar = "SIGXORTRANSLATE_UPDATE_MANIFEST";

    private static readonly HttpClient Http = CreateHttpClient();
    private static bool _busy;

    /// <summary>检查更新；已是最新返回 null。异常向上抛，由 UI 转友好提示。</summary>
    public async Task<UpdateInfo?> CheckForUpdatesAsync(CancellationToken ct = default)
    {
        string url = Environment.GetEnvironmentVariable(ManifestEnvVar) is { Length: > 0 } env
            ? env
            : LatestManifestUrl;

        string json;
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            try
            {
                json = await Http.GetStringAsync(url, timeout.Token);
            }
            catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
            {
                throw new InvalidOperationException($"检查更新超时：{url}", ex);
            }
            catch (HttpRequestException ex)
            {
                throw new InvalidOperationException($"无法获取更新清单：{url}", ex);
            }
        }

        return ParseManifest(json, VersionInfo.Version);
    }

    /// <summary>
    /// 解析 latest.json 并比较版本（纯函数，供单元测试）。
    /// 清单版本大于 <paramref name="currentVersion"/> 时返回 UpdateInfo，否则返回 null；
    /// 清单字段缺失或格式错误时抛出中文 InvalidOperationException。
    /// </summary>
    public static UpdateInfo? ParseManifest(string json, string currentVersion)
    {
        UpdateManifest? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<UpdateManifest>(json, JsonOpts);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("无法解析更新清单：JSON 格式无效", ex);
        }

        if (manifest is null)
            throw new InvalidOperationException("无法解析更新清单：内容为空");

        string newVer = manifest.Version?.Trim() ?? "";
        if (newVer.Length == 0)
            throw new InvalidOperationException("更新清单缺少版本号");

        if (!TryParseSemVer(newVer, out Version? nv)
            || !TryParseSemVer(currentVersion?.Trim() ?? "", out Version? cv))
            throw new InvalidOperationException($"版本号无法比较：{newVer} vs {currentVersion}");

        if (nv <= cv)
            return null;

        if (string.IsNullOrWhiteSpace(manifest.Url))
            throw new InvalidOperationException("更新清单缺少下载地址");

        if (string.IsNullOrWhiteSpace(manifest.Sha256))
            throw new InvalidOperationException("更新清单缺少 SHA256 校验值");

        return new UpdateInfo(newVer, manifest.Url.Trim(), manifest.Sha256.Trim());
    }

    /// <summary>下载新版本 exe 到临时目录，SHA256 校验通过后返回本地路径；progress 为 0..100。</summary>
    public async Task<string> DownloadAsync(UpdateInfo info, IProgress<int>? progress, CancellationToken ct = default)
    {
        string dir = Path.Combine(Path.GetTempPath(), "SigXorTranslate-update");
        Directory.CreateDirectory(dir);
        string dest = Path.Combine(dir, $"SigXorTranslate-{info.Version}-win-x64.exe");

        using (HttpResponseMessage resp = await Http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            long? total = resp.Content.Headers.ContentLength;
            await using Stream stream = await resp.Content.ReadAsStreamAsync(ct);
            await using FileStream fs = File.Create(dest);
            byte[] buffer = new byte[81920];
            long read = 0;
            int n;
            while ((n = await stream.ReadAsync(buffer, ct)) > 0)
            {
                await fs.WriteAsync(buffer.AsMemory(0, n), ct);
                read += n;
                if (total is > 0)
                    progress?.Report((int)(read * 100 / total.Value));
            }
        }

        string actual;
        await using (FileStream fs = File.OpenRead(dest))
            actual = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct)).ToLowerInvariant();

        string expected = info.Sha256.Trim().ToLowerInvariant();
        if (!string.Equals(actual, expected, StringComparison.Ordinal))
        {
            TryDelete(dest);
            throw new InvalidOperationException($"SHA256 校验失败：期望 {expected}，实际 {actual}");
        }

        progress?.Report(100);
        return dest;
    }

    /// <summary>启动内嵌更新器（旧 exe 的第二个进程）执行替换，随后请求本进程干净退出。</summary>
    public void ApplyAndRestart(string stagedPath, string newVersion)
    {
        string exe = Environment.ProcessPath ?? throw new InvalidOperationException("无法定位当前程序路径");
        string args = $"--updater apply --newExe \"{stagedPath}\" --pid {Environment.ProcessId} --to {newVersion} --from {VersionInfo.Version}";
        Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false });
        App.RequestExit();
    }

    /// <summary>
    /// 共享的「检查 → 确认 → 下载 → 替换重启」流程，关于对话框 / 主窗口菜单 / 托盘菜单 / 启动自动检查复用。
    /// silent=true 时（启动自动检查）对「已最新 / 出错」静默，只在新版本时弹确认框。
    /// WPF SynchronizationContext 保证 await 后续回到 UI 线程。
    /// </summary>
    public static async Task CheckAndApplyAsync(bool silent, Window? owner = null)
    {
        if (_busy)
            return;
        _busy = true;
        try
        {
            var updater = new UpdateService();
            UpdateInfo? info;
            try
            {
                info = await updater.CheckForUpdatesAsync();
            }
            catch (Exception ex)
            {
                if (!silent)
                    Show(owner, $"检查更新失败：{ex.Message}", "检查更新", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (info is null)
            {
                if (!silent)
                    Show(owner, $"当前已是最新版本（{VersionInfo.Version}）。", "检查更新", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            MessageBoxResult ask = Show(
                owner,
                $"发现新版本 {info.Version}（当前 {VersionInfo.Version}），是否立即下载并更新？\n更新完成后程序会自动重启。",
                "检查更新",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (ask != MessageBoxResult.Yes)
                return;

            UpdateProgressWindow? progress = null;
            try
            {
                progress = new UpdateProgressWindow();
                if (owner is not null)
                    progress.Owner = owner;
                progress.SetVersion(info.Version);
                Task<string> downloadTask = updater.DownloadAsync(info, new Progress<int>(p => progress.Report(p)));
                progress.Show();
                string staged = await downloadTask;
                progress.AllowClose = true;
                progress.Close();
                updater.ApplyAndRestart(staged, info.Version);
            }
            catch (Exception ex)
            {
                if (progress is not null)
                {
                    progress.AllowClose = true;
                    progress.Close();
                }
                Show(owner, $"更新失败：{ex.Message}", "检查更新", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        finally
        {
            _busy = false;
        }
    }

    // ---------- 内部 ----------

    private static MessageBoxResult Show(Window? owner, string text, string caption, MessageBoxButton buttons, MessageBoxImage icon)
    {
        return owner is not null
            ? MessageBox.Show(owner, text, caption, buttons, icon)
            : MessageBox.Show(text, caption, buttons, icon);
    }

    private static bool TryParseSemVer(string text, out Version version)
    {
        version = new Version(0, 0, 0);
        string[] parts = text.Split('.');
        if (parts.Length != 3)
            return false;
        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int major)
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int minor)
            || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int patch))
            return false;
        version = new Version(major, minor, patch);
        return true;
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SigXorTranslate-Update/1.0");
        return client;
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch { }
    }

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private sealed class UpdateManifest
    {
        [JsonPropertyName("version")] public string? Version { get; set; }
        [JsonPropertyName("url")] public string? Url { get; set; }
        [JsonPropertyName("sha256")] public string? Sha256 { get; set; }
    }
}

/// <summary>一次可用的更新：新版本号 + exe 下载地址 + 期望 SHA256（来自 latest.json 清单）。</summary>
public sealed record UpdateInfo(string Version, string DownloadUrl, string Sha256);
