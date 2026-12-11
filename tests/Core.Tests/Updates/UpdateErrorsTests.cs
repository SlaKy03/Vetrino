using Vetrino.Core.Updates;

namespace Vetrino.Core.Tests.Updates;

public class UpdateErrorsTests
{
    [Fact]
    public void FormatCode_ShowsTheUnsignedHexValue()
    {
        Assert.Equal("0x8024402C", UpdateErrors.FormatCode(unchecked((int)0x8024402C)));
        Assert.Equal("0x00000000", UpdateErrors.FormatCode(0));
    }

    [Theory]
    [InlineData(0x80070020u)]
    [InlineData(0x80070422u)]
    [InlineData(0x8024001Fu)]
    [InlineData(0x80240034u)]
    [InlineData(0x8024200Bu)]
    [InlineData(0x8024402Cu)]
    [InlineData(0x80246002u)]
    [InlineData(0x80248007u)]
    public void Explain_KnownCode_ReturnsText(uint code)
    {
        var text = UpdateErrors.Explain(unchecked((int)code));

        Assert.False(string.IsNullOrWhiteSpace(text));
        Assert.DoesNotContain("[Updates.Code", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Explain_UnknownCode_ReturnsNull_AndDescribeShowsOnlyTheCode()
    {
        var code = unchecked((int)0x80041234);

        Assert.Null(UpdateErrors.Explain(code));
        Assert.Equal("0x80041234", UpdateErrors.Describe(code));
    }

    [Fact]
    public void Describe_KnownCode_JoinsCodeAndExplanation()
    {
        var text = UpdateErrors.Describe(unchecked((int)0x80070422));

        Assert.StartsWith("0x80070422: ", text, StringComparison.Ordinal);
        Assert.Contains("service", text, StringComparison.OrdinalIgnoreCase);
    }
}
