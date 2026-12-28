using System.ComponentModel;
using System.Windows;

namespace SigXorTranslate.Views;

/// <summary>下载更新时的进度窗口；下载完成前不允许用户关闭。</summary>
public partial class UpdateProgressWindow : Window
{
    public UpdateProgressWindow()
    {
        InitializeComponent();
        Closing += OnClosing;
    }

    /// <summary>下载结束（成功或失败）后由调用方置 true，允许关闭窗口。</summary>
    public bool AllowClose { get; set; }

    public void SetVersion(string version)
    {
        TitleText.Text = $"正在下载 SigXorTranslate {version}…";
    }

    public void Report(int percent)
    {
        int value = Math.Clamp(percent, 0, 100);
        Progress.Value = value;
        PercentText.Text = $"{value}%";
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!AllowClose)
            e.Cancel = true;
    }
}
