using Vetrino.Core.Events;

namespace Vetrino.Core.Tests.Events;

public class EventRulesTests
{
    [Theory]
    [InlineData("Microsoft-Windows-WER-SystemErrorReporting", 1001, EventTopic.BlueScreen)]
    [InlineData("Microsoft-Windows-Kernel-Power", 41, EventTopic.UnexpectedShutdown)]
    [InlineData("EventLog", 6008, EventTopic.UnexpectedShutdown)]
    [InlineData("disk", 7, EventTopic.Disk)]
    [InlineData("DISK", 153, EventTopic.Disk)]
    [InlineData("Ntfs", 55, EventTopic.Disk)]
    [InlineData("Microsoft-Windows-WHEA-Logger", 18, EventTopic.Hardware)]
    [InlineData("Microsoft-Windows-Kernel-PnP", 219, EventTopic.Driver)]
    [InlineData("Display", 4101, EventTopic.Graphics)]
    [InlineData("Service Control Manager", 7034, EventTopic.Service)]
    [InlineData("Application Error", 1000, EventTopic.Application)]
    [InlineData("Application Hang", 1002, EventTopic.Application)]
    [InlineData("Microsoft-Windows-WindowsUpdateClient", 20, EventTopic.Update)]
    public void Match_KnownEvent_GivesItsTopic(string provider, int id, EventTopic expected)
    {
        Assert.Equal(expected, EventRules.Match(EventSamples.At(provider, id)));
    }

    [Theory]
    [InlineData("disk", 1)]
    [InlineData("SomeVendor", 41)]
    [InlineData("Microsoft-Windows-Kernel-Power", 42)]
    public void Match_UnknownEvent_ReturnsNull(string provider, int id)
    {
        Assert.Null(EventRules.Match(EventSamples.At(provider, id)));
    }

    [Fact]
    public void IsNoise_OnlyForDcom10016()
    {
        Assert.True(EventRules.IsNoise(EventSamples.At("Microsoft-Windows-DistributedCOM", 10016)));
        Assert.False(EventRules.IsNoise(EventSamples.At("Microsoft-Windows-DistributedCOM", 10005)));
        Assert.False(EventRules.IsNoise(EventSamples.At("SomeVendor", 10016)));
    }
}
