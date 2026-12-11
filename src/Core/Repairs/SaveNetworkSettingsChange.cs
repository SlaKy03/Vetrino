using System.Globalization;
using System.Text;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;
using Vetrino.Core.Safety;
using Vetrino.Core.Safety.Deletion;

namespace Vetrino.Core.Repairs;

/// <summary>
/// Writes the IPv4 settings of every connected adapter (addresses, gateway, DNS servers, whether they come from DHCP)
/// to a text file among the backups, so settings typed by hand can be put back after the network reset. It only
/// reads the settings and writes one new file. When they cannot be read the change fails, and the reset after it does
/// not run.
/// </summary>
public sealed class SaveNetworkSettingsChange : IChange
{
    private readonly Func<NetworkInfo?> _read;
    private readonly BackupStore _backups;
    private readonly RepairEnvironment _environment;
    private readonly NetworkInfo? _seen;

    internal SaveNetworkSettingsChange(Func<NetworkInfo?> read, BackupStore backups, RepairEnvironment environment)
    {
        _read = read;
        _backups = backups;
        _environment = environment;
        _seen = SafeRead(read);
    }

    public ChangeKind Kind => ChangeKind.SaveNetworkSettings;

    /// <summary>What the confirmation shows: how many adapters, and which ones have settings typed by hand.</summary>
    public string Target
    {
        get
        {
            var adapters = _seen?.Adapters ?? [];
            var text = Text.Format(TextKeys.RepairNetworkCopyTarget, adapters.Count);
            var manual = adapters.Where(a => a.DhcpEnabled == false).Select(a => a.Name).ToList();
            return manual.Count == 0 ? text : $"{text} ({Text.Format(TextKeys.RepairNetworkCopyStatic, string.Join(", ", manual))})";
        }
    }

    public ChangeCheck Check() => _environment.IsWindows
        ? ChangeCheck.Ready
        : ChangeCheck.Blocked(Text.Get(TextKeys.SafetyReasonNotWindows));

    public string? Apply()
    {
        NetworkInfo network;
        string file;
        try
        {
            network = _read() ?? throw new InvalidOperationException(Text.Get(TextKeys.SafetyReasonNotWindows));
            file = _backups.NewFile("network-settings", ".txt");
            File.WriteAllText(file, Describe(network), Encoding.UTF8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.Net.NetworkInformation.NetworkInformationException)
        {
            throw new InvalidOperationException(Text.Format(TextKeys.RepairNetworkCopyFailed, ex.Message), ex);
        }

        return Text.Format(TextKeys.RepairNetworkCopySaved, file);
    }

    /// <summary>The settings as plain text, one block per adapter, in English like the log.</summary>
    internal static string Describe(NetworkInfo network)
    {
        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"Network settings, {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}");
        foreach (var adapter in network.Adapters)
        {
            text.AppendLine();
            text.AppendLine(adapter.Name);
            text.AppendLine(CultureInfo.InvariantCulture, $"  Description: {adapter.Description}");
            text.AppendLine(CultureInfo.InvariantCulture, $"  Settings:    {Source(adapter.DhcpEnabled)}");
            text.AppendLine(CultureInfo.InvariantCulture, $"  IPv4:        {string.Join(", ", adapter.IPv4Addresses)}");
            text.AppendLine(CultureInfo.InvariantCulture, $"  Gateway:     {adapter.Gateway ?? "-"}");
            text.AppendLine(CultureInfo.InvariantCulture, $"  DNS:         {(adapter.DnsServers.Count == 0 ? "-" : string.Join(", ", adapter.DnsServers))}");
            text.AppendLine(CultureInfo.InvariantCulture, $"  MAC:         {adapter.MacAddress ?? "-"}");
        }

        return text.ToString();
    }

    private static string Source(bool? dhcp) => dhcp switch
    {
        true => "DHCP",
        false => "set by hand (static)",
        null => "unknown",
    };

    private static NetworkInfo? SafeRead(Func<NetworkInfo?> read)
    {
        try
        {
            return read();
        }
        catch (Exception ex) when (ex is System.Net.NetworkInformation.NetworkInformationException or InvalidOperationException)
        {
            return null;
        }
    }
}
