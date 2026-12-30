using System.IO;
using SigxorTranslate.Models;
using SigxorTranslate.Services;

namespace SigxorTranslate.Tests;

/// <summary>设置规整、持久化与旧配置导入。</summary>
public sealed class SettingsServiceTests
{
    private static string NewTempDirectory()
    {
        string dir = Path.Combine(Path.GetTempPath(), "SigxorTranslateTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public void NormalizeFallsBackToDefaultsForInvalidValues()
    {
        var settings = new TranslateSettings
        {
            Hotkey = "not-a-hotkey",
            LastSiteId = "does-not-exist",
        };

        SettingsService.Normalize(settings);

        Assert.Equal("Alt+Space", settings.Hotkey);
        Assert.Equal("youdao", settings.LastSiteId);
    }

    [Fact]
    public void NormalizeCanonicalizesValidValues()
    {
        var settings = new TranslateSettings
        {
            Hotkey = "ctrl+shift+t",
            LastSiteId = "DeepL",
        };

        SettingsService.Normalize(settings);

        Assert.Equal("Ctrl+Shift+T", settings.Hotkey);
        Assert.Equal("deepl", settings.LastSiteId);
    }

    [Fact]
    public void SaveAndReloadRoundTripsSettings()
    {
        string dir = NewTempDirectory();
        try
        {
            string path = Path.Combine(dir, "settings.json");
            var service = new SettingsService(path);
            service.UpdateHotkey("Ctrl+Alt+T");
            service.UpdateLastSite("baidu");
            service.UpdateGeneral(minimizeToTray: false, autoStartWithWindows: true, autoCheckUpdates: false);

            var reloaded = new SettingsService(path);
            Assert.Equal("Ctrl+Alt+T", reloaded.Current.Hotkey);
            Assert.Equal("baidu", reloaded.Current.LastSiteId);
            Assert.False(reloaded.Current.MinimizeToTray);
            Assert.True(reloaded.Current.AutoStartWithWindows);
            Assert.False(reloaded.Current.AutoCheckUpdates);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void FirstLaunchImportsLegacyDevEnvValues()
    {
        string dir = NewTempDirectory();
        try
        {
            string translatorConfig = Path.Combine(dir, "config.json");
            File.WriteAllText(translatorConfig, """
                {
                  "general": {
                    "hotkey": "Ctrl+Shift+L",
                    "lastWebSiteId": "google"
                  }
                }
                """);

            string dataJson = Path.Combine(dir, "data.json");
            File.WriteAllText(dataJson, """
                {
                  "Config": {
                    "TranslatorHotkey": "Alt+G"
                  }
                }
                """);

            string settingsPath = Path.Combine(dir, "settings.json");
            var service = new SettingsService(settingsPath, translatorConfig, dataJson);

            Assert.Equal("Alt+G", service.Current.Hotkey);
            Assert.Equal("google", service.Current.LastSiteId);
            Assert.True(File.Exists(settingsPath));

            // 导入只发生一次：旧配置后来变了也不影响已落盘的设置
            File.WriteAllText(dataJson, """{ "Config": { "TranslatorHotkey": "Ctrl+Alt+Z" } }""");
            var reloaded = new SettingsService(settingsPath, translatorConfig, dataJson);
            Assert.Equal("Alt+G", reloaded.Current.Hotkey);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void FirstLaunchImportsLegacyProductSettingsReadOnly()
    {
        string dir = NewTempDirectory();
        try
        {
            string legacyDir = Path.Combine(dir, "SigXorTranslate");
            Directory.CreateDirectory(legacyDir);
            string legacySettings = Path.Combine(legacyDir, "settings.json");
            File.WriteAllText(legacySettings, """
                {
                  "hotkey": "Ctrl+Alt+Y",
                  "lastSiteId": "deepl",
                  "minimizeToTray": false,
                  "autoStartWithWindows": true,
                  "autoCheckUpdates": false
                }
                """);
            string legacyContent = File.ReadAllText(legacySettings);

            string settingsPath = Path.Combine(dir, "settings.json");
            var service = new SettingsService(settingsPath, legacySettingsPath: legacySettings);

            Assert.Equal("Ctrl+Alt+Y", service.Current.Hotkey);
            Assert.Equal("deepl", service.Current.LastSiteId);
            Assert.False(service.Current.MinimizeToTray);
            Assert.True(service.Current.AutoStartWithWindows);
            Assert.False(service.Current.AutoCheckUpdates);
            Assert.True(File.Exists(settingsPath));
            // 旧目录只读导入：原文件保持不变
            Assert.Equal(legacyContent, File.ReadAllText(legacySettings));

            // 导入只发生一次：旧设置后来变了也不影响已落盘的设置
            File.WriteAllText(legacySettings, """{ "hotkey": "Alt+Z" }""");
            var reloaded = new SettingsService(settingsPath, legacySettingsPath: legacySettings);
            Assert.Equal("Ctrl+Alt+Y", reloaded.Current.Hotkey);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void LegacyImporterFallsBackToTranslatorConfigHotkey()
    {
        string dir = NewTempDirectory();
        try
        {
            string translatorConfig = Path.Combine(dir, "config.json");
            File.WriteAllText(translatorConfig, """
                { "general": { "hotkey": "Ctrl+Shift+L", "lastWebSiteId": "bing" } }
                """);

            LegacySettingsImporter.LegacyValues values = LegacySettingsImporter.Read(
                translatorConfig, Path.Combine(dir, "missing.json"));

            Assert.Equal("Ctrl+Shift+L", values.Hotkey);
            Assert.Equal("bing", values.LastSiteId);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void LegacyImporterIgnoresMissingOrBrokenFiles()
    {
        string dir = NewTempDirectory();
        try
        {
            string broken = Path.Combine(dir, "broken.json");
            File.WriteAllText(broken, "{ not json");

            LegacySettingsImporter.LegacyValues values = LegacySettingsImporter.Read(broken, broken);

            Assert.Null(values.Hotkey);
            Assert.Null(values.LastSiteId);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
