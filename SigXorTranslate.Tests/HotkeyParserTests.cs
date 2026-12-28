using SigXorTranslate.Services;

namespace SigXorTranslate.Tests;

/// <summary>全局组合键解析、格式化与校验。</summary>
public sealed class HotkeyParserTests
{
    [Theory]
    [InlineData("Alt+Space", HotkeyModifiers.Alt, 0x20, "Alt+Space")]
    [InlineData("ctrl+shift+t", HotkeyModifiers.Control | HotkeyModifiers.Shift, 0x54, "Ctrl+Shift+T")]
    [InlineData("Ctrl+Alt+`", HotkeyModifiers.Control | HotkeyModifiers.Alt, 0xC0, "Ctrl+Alt+`")]
    public void ParseThenFormatIsCanonical(string input, HotkeyModifiers modifiers, int virtualKey, string canonical)
    {
        Assert.True(HotkeyParser.TryParse(input, out HotkeyGesture gesture));
        Assert.Equal(modifiers, gesture.Modifiers);
        Assert.Equal(virtualKey, gesture.VirtualKey);
        Assert.Equal(canonical, HotkeyParser.FormatCanonical(gesture));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Ctrl+A+B")]
    [InlineData("Ctrl+UnknownKey")]
    public void InvalidTextFailsToParse(string input)
    {
        Assert.False(HotkeyParser.TryParse(input, out _));
    }

    [Fact]
    public void ValidatorRejectsUnmodifiedAndReservedCombinations()
    {
        Assert.False(HotkeyValidator.Validate(new HotkeyGesture(HotkeyModifiers.None, 0x20)).IsValid);
        Assert.False(HotkeyValidator.Validate(new HotkeyGesture(HotkeyModifiers.Alt, 0x73)).IsValid);
        Assert.True(HotkeyValidator.Validate(new HotkeyGesture(HotkeyModifiers.Alt, 0x20)).IsValid);
    }
}
