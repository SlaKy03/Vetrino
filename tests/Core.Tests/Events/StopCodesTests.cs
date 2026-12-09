using Vetrino.Core.Events;

namespace Vetrino.Core.Tests.Events;

public class StopCodesTests
{
    [Theory]
    [InlineData("The bugcheck was: 0x000000d1 (0x0000000000000010, 0x0000000000000002).", 0xD1u)]
    [InlineData("Il computer è stato riavviato dopo un errore. Errore: 0x0000001e (0xffffffffc0000005, 0xfffff80).", 0x1Eu)]
    [InlineData("0xC000021A", 0xC000021Au)]
    [InlineData("bugcheck 0x00000124 and more", 0x124u)]
    public void Extract_FindsTheCode(string message, uint expected)
    {
        Assert.Equal(expected, StopCodes.Extract(message));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("No code here")]
    [InlineData("Only a long value 0x0000000000000010")]
    [InlineData("Too short 0x1234")]
    public void Extract_WithoutCode_ReturnsNull(string? message)
    {
        Assert.Null(StopCodes.Extract(message));
    }

    [Fact]
    public void Format_PadsToEightUpperCaseDigits()
    {
        Assert.Equal("0x000000D1", StopCodes.Format(0xD1));
        Assert.Equal("0xC000021A", StopCodes.Format(0xC000021A));
    }

    [Fact]
    public void Find_ReturnsNameAndCause()
    {
        var info = StopCodes.Find(0xD1);

        Assert.NotNull(info);
        Assert.Equal("DRIVER_IRQL_NOT_LESS_OR_EQUAL", info.Name);
        Assert.Equal(StopCause.Driver, info.Cause);
    }

    [Fact]
    public void Find_UnknownCode_ReturnsNull()
    {
        Assert.Null(StopCodes.Find(0xDEADBEEF));
    }
}
