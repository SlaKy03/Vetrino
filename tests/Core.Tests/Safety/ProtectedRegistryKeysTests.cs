using Vetrino.Core.Safety.Protection;

namespace Vetrino.Core.Tests.Safety;

public class ProtectedRegistryKeysTests
{
    private static readonly ProtectedRegistryKeys Keys = new();

    [Theory]
    [InlineData("HKLM")]
    [InlineData(@"HKEY_LOCAL_MACHINE\")]
    [InlineData(@"HKLM\SOFTWARE")]
    [InlineData(@"HKLM\Software\Microsoft")]
    [InlineData(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")]
    [InlineData(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run")]
    [InlineData(@"HKLM\SYSTEM")]
    [InlineData(@"HKLM\SYSTEM\CurrentControlSet\Services\Tcpip")]
    [InlineData(@"HKLM\SAM\SAM")]
    [InlineData(@"HKLM\SOFTWARE\Policies\Vendor")]
    [InlineData(@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon")]
    [InlineData(@"HKLM\SOFTWARE\Microsoft\Windows Defender\Exclusions")]
    [InlineData(@"HKLM\SOFTWARE\Classes\.txt")]
    [InlineData(@"HKLM\SOFTWARE\Classes\CLSID")]
    [InlineData(@"HKCR\CLSID\{00000000-0000-0000-0000-000000000000}")]
    [InlineData(@"HKCU\Software")]
    [InlineData(@"HKCU\Software\Microsoft")]
    [InlineData(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Run")]
    [InlineData(@"HKCU\Environment")]
    [InlineData(@"HKCU\Software\Classes\exefile")]
    [InlineData(@"HKU")]
    [InlineData(@"HKU\S-1-5-21-1-2-3-1001")]
    [InlineData(@"HKU\S-1-5-21-1-2-3-1001\Software")]
    [InlineData(@"HKU\S-1-5-21-1-2-3-1001\Software\Microsoft")]
    [InlineData(@"HKU\S-1-5-21-1-2-3-1001_Classes\.txt")]
    [InlineData(@"HKCC\System")]
    [InlineData(@"Computer\HKEY_LOCAL_MACHINE\SOFTWARE")]
    [InlineData(@"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\app.exe")]
    [InlineData(@"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\RunOnce")]
    [InlineData(@"HKLM\SOFTWARE\WOW6432Node\Policies\Vendor")]
    [InlineData(@"HKLM\SOFTWARE\WOW6432Node\Classes\.txt")]
    [InlineData(@"HKLM\SOFTWARE\Classes\Wow6432Node\CLSID")]
    [InlineData(@"HKCU\Software\Classes\Wow6432Node\exefile")]
    [InlineData(@"HKU\S-1-5-21-1-2-3-1001_Classes\Wow6432Node\CLSID")]
    [InlineData(@"HKLM\SOFTWARE\Microsoft\Office\16.0")]
    [InlineData(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders")]
    [InlineData(@"HKLM\SOFTWARE\WOW6432Node\Microsoft\Office")]
    [InlineData(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths")]
    [InlineData(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced")]
    [InlineData(@"HKCU\Software\Microsoft\Windows\CurrentVersion\App Paths")]
    [InlineData(@"HKU\S-1-5-21-1-2-3-1001\Software\Microsoft\Office\16.0\Outlook")]
    public void ProtectedKeys_AreBlocked(string key)
    {
        var verdict = Keys.Check(key, out _);

        Assert.False(verdict.IsAllowed, key);
        Assert.False(string.IsNullOrWhiteSpace(verdict.Reason));
    }

    [Theory]
    [InlineData(@"HKLM\SOFTWARE\Old Vendor")]
    [InlineData(@"HKLM\SOFTWARE\WOW6432Node\Old Vendor\App")]
    [InlineData(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{12345678-ABCD}")]
    [InlineData(@"HKLM\SOFTWARE\Classes\CLSID\{12345678-ABCD}")]
    [InlineData(@"HKCU\Software\Old Vendor")]
    [InlineData(@"HKEY_CURRENT_USER\Software\Old Vendor\Settings")]
    [InlineData(@"HKU\S-1-5-21-1-2-3-1001\Software\Old Vendor")]
    [InlineData(@"HKU\S-1-5-21-1-2-3-1001_Classes\CLSID\{12345678-ABCD}")]
    [InlineData(@"Computer\HKEY_CURRENT_USER\Software\Old Vendor")]
    [InlineData(@"HKLM\SOFTWARE\WOW6432Node\Classes\CLSID\{12345678-ABCD}")]
    [InlineData(@"HKLM\SOFTWARE\Classes\Wow6432Node\CLSID\{12345678-ABCD}")]
    [InlineData(@"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{12345678-ABCD}")]
    [InlineData(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\oldapp.exe")]
    [InlineData(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\OldApp")]
    [InlineData(@"HKU\S-1-5-21-1-2-3-1001\Software\Microsoft\Windows\CurrentVersion\Uninstall\OldApp")]
    public void LeftoverKeys_AreAllowed(string key)
    {
        Assert.True(Keys.Check(key, out _).IsAllowed, key);
    }

    [Fact]
    public void Reason_NamesTheMostPreciseTree()
    {
        var verdict = new ProtectedRegistryKeys().Check(@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon\Notify", out _);

        Assert.Contains("Winlogon", verdict.Reason, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(@"HKLM\SOFTWARE\WOW6432Node\Vendor\App", @"HKLM\SOFTWARE\Vendor\App")]
    [InlineData(@"HKCU\Software\Classes\Wow6432Node\CLSID\{1}", @"HKCU\Software\Classes\CLSID\{1}")]
    [InlineData(@"HKLM\SOFTWARE\WOW6432Node", null)]
    [InlineData(@"HKLM\SOFTWARE\Vendor\WOW6432Node\App", null)]
    [InlineData(@"HKLM\SOFTWARE\Vendor", null)]
    public void NativeEquivalent_RemovesTheThirtyTwoBitView(string key, string? expected)
    {
        var native = ProtectedRegistryKeys.NativeEquivalent(RegistryKeyPath.TryParse(key)!);

        Assert.Equal(expected, native?.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData(@"Software\Vendor")]
    [InlineData(@"HKXX\Software")]
    [InlineData(@"HKCU\Software\\Vendor")]
    [InlineData(@"C:\Windows")]
    public void InvalidKeys_AreBlocked(string key)
    {
        var verdict = Keys.Check(key, out var parsed);

        Assert.False(verdict.IsAllowed);
        Assert.Null(parsed);
    }

    [Theory]
    [InlineData(@"HKEY_CURRENT_USER\Software\Vendor\", @"HKCU\Software\Vendor")]
    [InlineData(@"hklm\software\vendor", @"HKLM\software\vendor")]
    [InlineData(@"Computer\HKEY_USERS\S-1\Software", @"HKU\S-1\Software")]
    public void TryParse_ProducesTheShortForm(string input, string expected)
    {
        Assert.Equal(expected, RegistryKeyPath.TryParse(input)?.ToString());
    }

    [Theory]
    [InlineData(@"HKCU\Software\Vendor", true)]
    [InlineData(@"HKEY_LOCAL_MACHINE", true)]
    [InlineData(@"C:\Temp", false)]
    [InlineData(@"HKCUX\Software", false)]
    public void LooksLikeKey_RecognizesHiveNames(string text, bool expected)
    {
        Assert.Equal(expected, RegistryKeyPath.LooksLikeKey(text));
    }

    [Fact]
    public void Equality_IgnoresCase()
    {
        Assert.Equal(RegistryKeyPath.TryParse(@"HKCU\Software\A"), RegistryKeyPath.TryParse(@"hkey_current_user\software\a"));
    }
}
