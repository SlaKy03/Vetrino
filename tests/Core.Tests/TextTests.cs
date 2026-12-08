using System.Globalization;
using System.Reflection;
using Vetrino.Core.Localization;

namespace Vetrino.Core.Tests;

public class TextTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

    public static TheoryData<string> AllKeys()
    {
        var data = new TheoryData<string>();
        foreach (var key in TextKeys.All)
        {
            data.Add(key);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllKeys))]
    public void EveryKey_HasEnglishText(string key)
    {
        var value = Text.TryGet(key, English);

        Assert.False(string.IsNullOrWhiteSpace(value), $"Missing English text for '{key}'.");
    }

    [Fact]
    public void All_ContainsEveryDeclaredKey()
    {
        var declared = typeof(TextKeys)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .Order(StringComparer.Ordinal);

        Assert.Equal(declared, TextKeys.All.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void All_HasNoDuplicates()
    {
        Assert.Equal(TextKeys.All.Count, TextKeys.All.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Get_MissingKey_ReturnsKeyInBrackets()
    {
        Assert.Equal("[Does.Not.Exist]", Text.Get("Does.Not.Exist", English));
    }

    [Fact]
    public void Get_UnknownCulture_FallsBackToEnglish()
    {
        var japanese = CultureInfo.GetCultureInfo("ja-JP");

        Assert.Equal(Text.Get(TextKeys.MainWindowWelcome, English), Text.Get(TextKeys.MainWindowWelcome, japanese));
    }

    [Fact]
    public void Format_InsertsArguments()
    {
        var text = Text.Format(TextKeys.CliUnknownCommand, "foo");

        Assert.Contains("foo", text, StringComparison.Ordinal);
    }
}
