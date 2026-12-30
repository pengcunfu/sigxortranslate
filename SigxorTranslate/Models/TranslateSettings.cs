namespace SigxorTranslate.Models;

/// <summary>翻译助手设置（持久化到 文档\FNSoftware\SigxorTranslate\settings.json）。</summary>
public sealed class TranslateSettings
{
    /// <summary>全局唤起并翻译剪贴板的组合键。</summary>
    public string Hotkey { get; set; } = "Alt+Space";

    /// <summary>上次使用的翻译站 Id（对应 WebTranslateCatalog）。</summary>
    public string LastSiteId { get; set; } = "youdao";

    /// <summary>关闭主窗口时隐藏到托盘而不退出。</summary>
    public bool MinimizeToTray { get; set; } = true;

    public bool AutoStartWithWindows { get; set; }

    /// <summary>启动后自动检查更新。</summary>
    public bool AutoCheckUpdates { get; set; } = true;
}
