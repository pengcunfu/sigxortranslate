using SigxorTranslate.Services;

namespace SigxorTranslate.Tests;

/// <summary>更新清单解析与版本比较（纯函数）。</summary>
public sealed class UpdateServiceTests
{
    private const string ValidManifest = """
        {
          "version": "9.9.9",
          "url": "https://github.com/pengcunfu/sigxortranslate/releases/download/v9.9.9/SigxorTranslate-9.9.9-win-x64.exe",
          "sha256": "abcdef0123456789"
        }
        """;

    [Fact]
    public void ParseManifestReturnsInfoWhenManifestIsNewer()
    {
        UpdateInfo? info = UpdateService.ParseManifest(ValidManifest, "0.1.0");

        Assert.NotNull(info);
        Assert.Equal("9.9.9", info.Version);
        Assert.EndsWith("SigxorTranslate-9.9.9-win-x64.exe", info.DownloadUrl);
        Assert.Equal("abcdef0123456789", info.Sha256);
    }

    [Fact]
    public void ParseManifestReturnsNullWhenSameVersion()
    {
        Assert.Null(UpdateService.ParseManifest(ValidManifest, "9.9.9"));
    }

    [Fact]
    public void ParseManifestReturnsNullWhenManifestIsOlder()
    {
        Assert.Null(UpdateService.ParseManifest(ValidManifest, "10.0.0"));
    }

    [Fact]
    public void ParseManifestComparesVersionsNumerically()
    {
        const string manifest = """
            { "version": "0.10.0", "url": "https://example.com/a.exe", "sha256": "aa" }
            """;
        Assert.NotNull(UpdateService.ParseManifest(manifest, "0.9.9"));
    }

    [Fact]
    public void ParseManifestRejectsInvalidJson()
    {
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => UpdateService.ParseManifest("{ not json", "0.1.0"));
        Assert.Contains("无法解析更新清单", ex.Message);
    }

    [Fact]
    public void ParseManifestRejectsMissingVersion()
    {
        const string manifest = """{ "url": "https://example.com/a.exe", "sha256": "aa" }""";
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => UpdateService.ParseManifest(manifest, "0.1.0"));
        Assert.Contains("缺少版本号", ex.Message);
    }

    [Fact]
    public void ParseManifestRejectsUncomparableVersion()
    {
        const string manifest = """{ "version": "abc", "url": "https://example.com/a.exe", "sha256": "aa" }""";
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => UpdateService.ParseManifest(manifest, "0.1.0"));
        Assert.Contains("版本号无法比较", ex.Message);
    }

    [Fact]
    public void ParseManifestRejectsMissingUrl()
    {
        const string manifest = """{ "version": "9.9.9", "sha256": "aa" }""";
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => UpdateService.ParseManifest(manifest, "0.1.0"));
        Assert.Contains("缺少下载地址", ex.Message);
    }

    [Fact]
    public void ParseManifestRejectsMissingSha256()
    {
        const string manifest = """{ "version": "9.9.9", "url": "https://example.com/a.exe" }""";
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => UpdateService.ParseManifest(manifest, "0.1.0"));
        Assert.Contains("SHA256", ex.Message);
    }

    [Fact]
    public void VersionInfoIsThreePartSemVer()
    {
        Assert.Matches(@"^\d+\.\d+\.\d+$", VersionInfo.Version);
    }
}
