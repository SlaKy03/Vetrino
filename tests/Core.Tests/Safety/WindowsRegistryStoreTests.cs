using System.Runtime.Versioning;
using Microsoft.Win32;
using Vetrino.Core.Safety.Deletion;
using Vetrino.Core.Safety.Protection;

namespace Vetrino.Core.Tests.Safety;

/// <summary>Uses the real registry, only below HKCU\Software\VetrinoTests.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsRegistryStoreTests : IDisposable
{
    private readonly string _subKey = @"Software\VetrinoTests\" + Guid.NewGuid().ToString("N");
    private readonly TempFolder _temp = new();
    private readonly WindowsRegistryStore _store = new();

    public void Dispose()
    {
        if (OperatingSystem.IsWindows())
        {
            Registry.CurrentUser.DeleteSubKeyTree(_subKey, throwOnMissingSubKey: false);
        }

        _temp.Dispose();
    }

    [Fact]
    public void ExportThenDelete_RemovesTheKeyAndKeepsARegFile()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        using (var key = Registry.CurrentUser.CreateSubKey(_subKey + @"\Child"))
        {
            key.SetValue("Answer", "forty-two");
        }

        var path = RegistryKeyPath.TryParse(@"HKCU\" + _subKey)!;
        var regFile = _temp.Combine("backup.reg");

        Assert.True(_store.KeyExists(path));
        _store.Export(path, regFile);
        _store.DeleteTree(path);

        Assert.False(_store.KeyExists(path));
        var content = File.ReadAllText(regFile);
        Assert.Contains("forty-two", content, StringComparison.Ordinal);
        Assert.Contains(@"VetrinoTests", content, StringComparison.Ordinal);
    }

    [Fact]
    public void Export_OfMissingKey_Throws()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows registry");

        var path = RegistryKeyPath.TryParse(@"HKCU\" + _subKey + @"\Missing")!;

        Assert.ThrowsAny<IOException>(() => _store.Export(path, _temp.Combine("missing.reg")));
    }
}
