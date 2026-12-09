using System.Text.RegularExpressions;
using Vetrino.Core.Localization;

namespace Vetrino.Core.Tests;

/// <summary>Guards the window: every <c>{loc:Text Key}</c> in the XAML must be a real, translated key.</summary>
public partial class XamlTextKeysTests
{
    [GeneratedRegex(@"\{loc:Text\s+([^}\s]+)\s*\}")]
    private static partial Regex TextReference();

    private static string? FindAppFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "App");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    [Fact]
    public void EveryTextReferenceInXaml_IsAKnownKey()
    {
        var app = FindAppFolder();
        Assert.NotNull(app);

        var references = Directory.EnumerateFiles(app, "*.xaml", SearchOption.AllDirectories)
            .SelectMany(file => TextReference().Matches(File.ReadAllText(file)).Select(m => (file, key: m.Groups[1].Value)))
            .ToList();

        Assert.NotEmpty(references);
        foreach (var (file, key) in references)
        {
            Assert.True(TextKeys.All.Contains(key), $"Unknown text key '{key}' in {Path.GetFileName(file)}.");
        }
    }
}
