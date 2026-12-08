using System.Globalization;
using Vetrino.Core.Overview;

namespace Vetrino.Core.Tests.Overview;

public class ByteSizeTests
{
    [Theory]
    [InlineData(0L, "0 B")]
    [InlineData(1023L, "1023 B")]
    [InlineData(1024L, "1 KB")]
    [InlineData(1536L, "1.5 KB")]
    [InlineData(1073741824L, "1 GB")]
    [InlineData(512110190592L, "476.9 GB")]
    [InlineData(1099511627776L, "1 TB")]
    [InlineData(-5L, "0 B")]
    public void Format_UsesBinaryUnits(long bytes, string expected)
    {
        Assert.Equal(expected, ByteSize.Format(bytes, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Format_UsesTheCultureDecimalSeparator()
    {
        Assert.Equal("1,5 KB", ByteSize.Format(1536, CultureInfo.GetCultureInfo("it-IT")));
    }
}
