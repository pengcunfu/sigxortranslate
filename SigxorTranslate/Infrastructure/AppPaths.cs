using System.IO;

namespace SigxorTranslate.Infrastructure;

/// <summary>应用数据目录：文档\FNSoftware\SigxorTranslate（与 DevEnv / SigXor 同一提供商根目录）。</summary>
public static class AppPaths
{
    public const string VendorName = "FNSoftware";
    public const string ProductName = "SigxorTranslate";

    private static readonly string DocumentsDirectory =
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    public static string DataDirectory { get; } = Path.Combine(DocumentsDirectory, VendorName, ProductName);
    public static string SettingsPath => Path.Combine(DataDirectory, "settings.json");
    public static string CrashLogPath => Path.Combine(DataDirectory, "crash.log");
    public static string WebView2Directory => Path.Combine(DataDirectory, "WebView2");

    /// <summary>标识改名前的旧数据目录 文档\FNSoftware\SigXorTranslate（只读导入 settings.json，不修改、不删除）。</summary>
    public static string LegacyProductDataDirectory { get; } =
        Path.Combine(DocumentsDirectory, VendorName, "SigXorTranslate");

    public static string LegacySettingsPath => Path.Combine(LegacyProductDataDirectory, "settings.json");

    /// <summary>燧岚工具箱（DevEnv）的数据目录，仅用于首次启动时只读导入翻译设置。</summary>
    public static string LegacyDevEnvDirectory { get; } =
        Path.Combine(DocumentsDirectory, VendorName, "DevEnv");

    public static string LegacyTranslatorConfigPath => Path.Combine(LegacyDevEnvDirectory, "Translator", "config.json");
    public static string LegacyDevEnvDataPath => Path.Combine(LegacyDevEnvDirectory, "data.json");

    private static readonly object Sync = new();
    private static bool _ensured;

    public static void EnsureCreated()
    {
        lock (Sync)
        {
            if (_ensured) return;
            Directory.CreateDirectory(DataDirectory);
            _ensured = true;
        }
    }
}
