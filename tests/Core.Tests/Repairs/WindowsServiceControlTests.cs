using System.Runtime.Versioning;
using Vetrino.Core.Repairs.Services;

namespace Vetrino.Core.Tests.Repairs;

// Only reads: no test stops or starts a real service.
[SupportedOSPlatform("windows")]
public class WindowsServiceControlTests
{
    [Fact]
    public void GetStatus_ReadsARealService()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        var status = new WindowsServiceControl().GetStatus("EventLog");

        Assert.NotNull(status);
        Assert.Equal(ServiceState.Running, status.State);
        Assert.False(status.IsDisabled);
    }

    [Fact]
    public void GetStatus_FindsAServiceWhateverTheCase()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.NotNull(new WindowsServiceControl().GetStatus("CRYPTSVC"));
    }

    [Fact]
    public void GetStatus_OfAMissingService_IsNull()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");

        Assert.Null(new WindowsServiceControl().GetStatus("VetrinoNoSuchService"));
    }
}
