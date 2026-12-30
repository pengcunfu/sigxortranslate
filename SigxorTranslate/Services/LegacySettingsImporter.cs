using System.IO;
using System.Text.Json;

namespace SigxorTranslate.Services;

/// <summary>首次启动时从燧岚工具箱（DevEnv）的配置导入快捷键与上次使用的翻译站。</summary>
public static class LegacySettingsImporter
{
    public sealed record LegacyValues(string? Hotkey, string? LastSiteId);

    /// <summary>
    /// 读取 DevEnv 的 data.json（Config.TranslatorHotkey）与 Translator/config.json
    /// （general.hotkey、general.lastWebSiteId）。任一路径不存在或损坏时忽略该项。
    /// </summary>
    public static LegacyValues Read(string? translatorConfigPath, string? devEnvDataPath)
    {
        string? hotkey = null;
        string? lastSiteId = null;

        if (!string.IsNullOrWhiteSpace(devEnvDataPath) && File.Exists(devEnvDataPath))
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(devEnvDataPath));
                if (TryGetObject(doc.RootElement, "Config", out JsonElement config)
                    && TryGetProperty(config, "TranslatorHotkey", out JsonElement value)
                    && value.ValueKind == JsonValueKind.String)
                {
                    hotkey = value.GetString();
                }
            }
            catch
            {
                // data.json 损坏时忽略，继续尝试翻译站配置
            }
        }

        if (!string.IsNullOrWhiteSpace(translatorConfigPath) && File.Exists(translatorConfigPath))
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(translatorConfigPath));
                if (TryGetObject(doc.RootElement, "General", out JsonElement general))
                {
                    if (TryGetProperty(general, "LastWebSiteId", out JsonElement site)
                        && site.ValueKind == JsonValueKind.String)
                    {
                        lastSiteId = site.GetString();
                    }

                    if (string.IsNullOrWhiteSpace(hotkey)
                        && TryGetProperty(general, "Hotkey", out JsonElement legacyHotkey)
                        && legacyHotkey.ValueKind == JsonValueKind.String)
                    {
                        hotkey = legacyHotkey.GetString();
                    }
                }
            }
            catch
            {
                // 翻译站配置损坏时使用默认值
            }
        }

        return new LegacyValues(hotkey, lastSiteId);
    }

    private static bool TryGetObject(JsonElement root, string name, out JsonElement value)
    {
        if (TryGetProperty(root, name, out value) && value.ValueKind == JsonValueKind.Object)
            return true;
        value = default;
        return false;
    }

    private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }
}
