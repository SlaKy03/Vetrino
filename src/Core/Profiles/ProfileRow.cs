using System.Globalization;
using Vetrino.Core.Localization;
using Vetrino.Core.Overview;

namespace Vetrino.Core.Profiles;

/// <summary>One line of the profiles table as it is shown: the same texts in the window and in the console.</summary>
public sealed record ProfileRow(
    UserProfile Profile,
    string Account,
    string Folder,
    string SizeText,
    long SizeSort,
    string LastUsedText,
    DateTime LastUsedSort,
    string Status)
{
    /// <summary>The people's profiles, biggest first. Service profiles are not part of it.</summary>
    public static IReadOnlyList<ProfileRow> Build(ProfileList list, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        return [.. list.Users
            .OrderByDescending(p => p.SizeBytes ?? 0)
            .ThenBy(p => p.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .Select(p => For(p, culture))];
    }

    public static ProfileRow For(UserProfile p, CultureInfo culture) => new(
        p,
        p.DisplayName,
        p.Path,
        FormatSize(p, culture),
        p.SizeBytes ?? 0,
        FormatLastUsed(p, culture),
        p.LastUse ?? DateTime.MinValue,
        FormatStatus(p));

    private static string FormatSize(UserProfile p, CultureInfo culture)
    {
        if (p.SizeBytes is not { } bytes)
        {
            return string.Empty;
        }

        var size = ByteSize.Format(bytes, culture);
        return p.SizeComplete ? size : Text.Format(TextKeys.ProfilesSizeAtLeast, size);
    }

    private static string FormatLastUsed(UserProfile p, CultureInfo culture) =>
        p.IsSignedIn ? Text.Get(TextKeys.ProfilesStatusSignedIn)
        : p.LastUse is { } at ? at.ToString("g", culture)
        : Text.Get(TextKeys.ProfilesNever);

    private static string FormatStatus(UserProfile p)
    {
        var notes = new List<string>();
        if (p.IsCurrent)
        {
            notes.Add(Text.Get(TextKeys.ProfilesStatusCurrent));
        }
        else if (p.IsSignedIn)
        {
            notes.Add(Text.Get(TextKeys.ProfilesStatusSignedIn));
        }

        if (!p.FolderExists)
        {
            notes.Add(Text.Get(TextKeys.ProfilesStatusMissing));
        }

        if (p.IsLeftover)
        {
            notes.Add(Text.Get(TextKeys.ProfilesStatusTemporary));
        }

        if (p.Account.Length == 0)
        {
            notes.Add(Text.Get(TextKeys.ProfilesStatusUnknownAccount));
        }

        return string.Join("; ", notes);
    }
}
