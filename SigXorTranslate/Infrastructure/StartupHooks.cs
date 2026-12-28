namespace SigXorTranslate.Infrastructure;

/// <summary>解析更新器重启携带的命令行参数，供 App.OnStartup 提示「已更新 / 已回滚」。</summary>
internal static class StartupHooks
{
    /// <summary>更新成功重启后携带的目标版本（--updated-to）。</summary>
    public static string? UpdatedTo { get; private set; }

    /// <summary>回滚后携带：回滚自哪个失败版本（--rollback-from）。</summary>
    public static string? RolledBackFrom { get; private set; }

    /// <summary>回滚后携带：回滚到了哪个版本（--rollback-to）。</summary>
    public static string? RolledBackTo { get; private set; }

    public static void ParseArgs(string[] args)
    {
        UpdatedTo = GetArg(args, "--updated-to");
        RolledBackFrom = GetArg(args, "--rollback-from");
        RolledBackTo = GetArg(args, "--rollback-to");
    }

    private static string? GetArg(string[] args, string key)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        }
        return null;
    }
}
