using System.Reflection;

namespace SigXorTranslate;

/// <summary>
/// 版本信息单一来源：运行时从程序集文件版本读取（由 csproj &lt;FileVersion&gt; 构建时注入），
/// 避免手工维护常量与 csproj 版本不同步。
/// </summary>
public static class VersionInfo
{
    /// <summary>当前程序集版本，如 "0.2.0"。</summary>
    public static string Version
    {
        get
        {
            string? raw = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version;
            if (string.IsNullOrEmpty(raw))
                return "0.0.0";

            // "0.2.0.0" -> "0.2.0"（去掉第 4 段 revision）
            string[] parts = raw.Split('.');
            if (parts.Length > 3)
                parts = parts[..3];
            return string.Join('.', parts);
        }
    }
}
