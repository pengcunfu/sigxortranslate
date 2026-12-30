using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using SigxorTranslate.Infrastructure;
using SigxorTranslate.Models;

namespace SigxorTranslate.Services;

/// <summary>设置读写服务（文档\FNSoftware\SigxorTranslate\settings.json）。</summary>
public sealed class SettingsService
{
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly object _lock = new();
    private readonly string _settingsPath;
    private readonly string? _legacyTranslatorConfigPath;
    private readonly string? _legacyDevEnvDataPath;
    private readonly string? _legacySettingsPath;
    private TranslateSettings? _current;

    public SettingsService()
        : this(
            AppPaths.SettingsPath,
            AppPaths.LegacyTranslatorConfigPath,
            AppPaths.LegacyDevEnvDataPath,
            AppPaths.LegacySettingsPath)
    {
    }

    /// <summary>指定设置文件与旧配置路径（测试用，传 null 跳过导入）。</summary>
    public SettingsService(
        string settingsPath,
        string? legacyTranslatorConfigPath = null,
        string? legacyDevEnvDataPath = null,
        string? legacySettingsPath = null)
    {
        _settingsPath = settingsPath;
        _legacyTranslatorConfigPath = legacyTranslatorConfigPath;
        _legacyDevEnvDataPath = legacyDevEnvDataPath;
        _legacySettingsPath = legacySettingsPath;
    }

    public event EventHandler? Changed;

    public TranslateSettings Current
    {
        get
        {
            lock (_lock)
            {
                if (_current is not null) return _current;

                if (File.Exists(_settingsPath))
                {
                    try
                    {
                        string json = File.ReadAllText(_settingsPath);
                        _current = JsonSerializer.Deserialize<TranslateSettings>(json, ReadOptions);
                    }
                    catch
                    {
                        // 设置损坏时回退默认值
                    }
                }

                bool importedLegacy = false;
                // 标识改名前的旧数据目录（文档\FNSoftware\SigXorTranslate\settings.json）只读导入
                if (_current is null && TryReadLegacySettings(_legacySettingsPath, out TranslateSettings? legacySettings))
                {
                    _current = legacySettings;
                    importedLegacy = true;
                }

                if (_current is null)
                {
                    _current = new TranslateSettings();
                    var legacy = LegacySettingsImporter.Read(_legacyTranslatorConfigPath, _legacyDevEnvDataPath);
                    if (!string.IsNullOrWhiteSpace(legacy.Hotkey))
                    {
                        _current.Hotkey = legacy.Hotkey;
                        importedLegacy = true;
                    }
                    if (!string.IsNullOrWhiteSpace(legacy.LastSiteId))
                    {
                        _current.LastSiteId = legacy.LastSiteId;
                        importedLegacy = true;
                    }
                }

                Normalize(_current);
                // 旧配置只导入一次：落盘后后续启动不再读取旧数据目录与 DevEnv 的配置
                if (importedLegacy && !File.Exists(_settingsPath))
                {
                    try { PersistLocked(_current); } catch { /* 写入失败时下次再导入 */ }
                }
                return _current;
            }
        }
    }

    /// <summary>只读读取改名前旧数据目录的 settings.json；不存在或损坏时返回 false，不修改旧目录。</summary>
    private static bool TryReadLegacySettings(string? legacySettingsPath, out TranslateSettings? settings)
    {
        settings = null;
        try
        {
            if (string.IsNullOrWhiteSpace(legacySettingsPath) || !File.Exists(legacySettingsPath))
                return false;
            string json = File.ReadAllText(legacySettingsPath);
            settings = JsonSerializer.Deserialize<TranslateSettings>(json, ReadOptions);
            return settings is not null;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>把设置规整到合法值（损坏值回退默认）。纯函数，供单元测试。</summary>
    public static void Normalize(TranslateSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (!HotkeyParser.TryParse(settings.Hotkey, out HotkeyGesture gesture)
            || !HotkeyValidator.Validate(gesture).IsValid)
        {
            settings.Hotkey = "Alt+Space";
        }
        else
        {
            settings.Hotkey = HotkeyParser.FormatCanonical(gesture);
        }

        WebTranslateSite? site = WebTranslateCatalog.FindById(settings.LastSiteId);
        settings.LastSiteId = site?.Id ?? WebTranslateCatalog.All[0].Id;
    }

    public void Save()
    {
        lock (_lock)
        {
            if (_current is null) return;
            PersistLocked(_current);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void PersistLocked(TranslateSettings settings)
    {
        Normalize(settings);
        Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);
        string json = JsonSerializer.Serialize(settings, WriteOptions);
        string temp = _settingsPath + ".tmp";
        File.WriteAllText(temp, json);
        File.Move(temp, _settingsPath, overwrite: true);
    }

    public void UpdateHotkey(string hotkey)
    {
        Current.Hotkey = hotkey;
        Save();
    }

    public void UpdateLastSite(string siteId)
    {
        Current.LastSiteId = siteId;
        Save();
    }

    public void UpdateGeneral(bool minimizeToTray, bool autoStartWithWindows, bool autoCheckUpdates)
    {
        Current.MinimizeToTray = minimizeToTray;
        Current.AutoStartWithWindows = autoStartWithWindows;
        Current.AutoCheckUpdates = autoCheckUpdates;
        Save();
    }
}
