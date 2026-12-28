using System.Reflection;
using System.Windows;

namespace SigXorTranslate.Views;

/// <summary>关于对话框：版本号与程序简介。</summary>
public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        VersionText.Text = $"版本 {ResolveVersion()}";
    }

    private static string ResolveVersion()
    {
        Assembly assembly = Assembly.GetExecutingAssembly();
        string? info = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
            return info;
        Version? version = assembly.GetName().Version;
        return version is null ? "0.1.0" : $"{version.Major}.{version.Minor}.{version.Build}";
    }
}
