using System.Text.Json;
using SigxorTranslate.Services;

namespace SigxorTranslate.Tests;

/// <summary>网页自动填充脚本生成。</summary>
public sealed class WebFillAutomationTests
{
    [Fact]
    public void BuildFillScriptEmbedsSiteIdAndJsonEscapedText()
    {
        string script = WebFillAutomation.BuildFillScript("youdao", "hello \"world\"\nline2");

        Assert.Contains("var SITE = \"youdao\";", script);
        Assert.Contains("var TEXT = " + JsonSerializer.Serialize("hello \"world\"\nline2") + ";", script);
        Assert.Contains("#js_trans_input", script);
        Assert.DoesNotContain("__TEXT__", script);
        Assert.DoesNotContain("__SITE__", script);

        // 中文按 JSON 转义嵌入，不会破坏脚本字面量
        string chinese = WebFillAutomation.BuildFillScript("baidu", "你好");
        Assert.Contains("var SITE = \"baidu\";", chinese);
        Assert.Contains("var TEXT = ", chinese);
        Assert.DoesNotContain("__TEXT__", chinese);
    }

    [Fact]
    public void BuildFillScriptFallsBackToGenericMatchingForUnknownSite()
    {
        string script = WebFillAutomation.BuildFillScript("unknown", "abc");

        Assert.Contains("var cfg = CONFIGS[SITE] || { inputs: [], button: \"\" };", script);
        Assert.Contains("findGeneric()", script);
        Assert.Contains("not-found", script);
    }
}
