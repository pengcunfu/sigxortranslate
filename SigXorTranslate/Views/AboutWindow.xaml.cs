using System.Windows;
using SigXorTranslate.Services;

namespace SigXorTranslate.Views;

/// <summary>关于对话框：版本号、程序简介与手动检查更新。</summary>
public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        VersionText.Text = $"版本 {VersionInfo.Version}";
    }

    private async void OnCheckUpdateClick(object sender, RoutedEventArgs e)
    {
        CheckUpdateButton.IsEnabled = false;
        try
        {
            await UpdateService.CheckAndApplyAsync(silent: false, owner: this);
        }
        finally
        {
            CheckUpdateButton.IsEnabled = true;
        }
    }
}
