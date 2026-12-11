using System.Globalization;
using Vetrino.Core.Localization;

namespace Vetrino.Core.Updates;

/// <summary>
/// Turns the error code of an update into the usual code text and a plain explanation. Only codes whose
/// meaning is documented by Microsoft (Windows Update error codes reference) are explained; any other code
/// is shown as it is, without a guess.
/// </summary>
public static class UpdateErrors
{
    private static readonly Dictionary<uint, string> Explanations = new()
    {
        [0x80070020] = TextKeys.UpdatesCode80070020,
        [0x80070422] = TextKeys.UpdatesCode80070422,
        [0x80240009] = TextKeys.UpdatesCode80240009,
        [0x80240016] = TextKeys.UpdatesCode80240016,
        [0x8024001F] = TextKeys.UpdatesCode8024001F,
        [0x80240021] = TextKeys.UpdatesCode80240021,
        [0x80240022] = TextKeys.UpdatesCode80240022,
        [0x80240025] = TextKeys.UpdatesCode80240025,
        [0x8024002F] = TextKeys.UpdatesCode8024002F,
        [0x80240034] = TextKeys.UpdatesCode80240034,
        [0x8024200B] = TextKeys.UpdatesCode8024200B,
        [0x80242014] = TextKeys.UpdatesCode80242014,
        [0x80242017] = TextKeys.UpdatesCode80242017,
        [0x8024402C] = TextKeys.UpdatesCode8024402C,
        [0x80244022] = TextKeys.UpdatesCode80244022,
        [0x80246002] = TextKeys.UpdatesCode80246002,
        [0x80246005] = TextKeys.UpdatesCode80246005,
        [0x80248007] = TextKeys.UpdatesCode80248007,
    };

    /// <summary>The code as Windows documents it, for example <c>0x8024402C</c>.</summary>
    public static string FormatCode(int code) =>
        "0x" + unchecked((uint)code).ToString("X8", CultureInfo.InvariantCulture);

    /// <summary>What the code means in plain words, or null when it is not one of the documented codes listed here.</summary>
    public static string? Explain(int code) =>
        Explanations.TryGetValue(unchecked((uint)code), out var key) ? Text.Get(key) : null;

    /// <summary>The code and, when known, what it means: <c>0x8024402C: The proxy or server name could not be resolved.</c></summary>
    public static string Describe(int code)
    {
        var text = FormatCode(code);
        return Explain(code) is { } explanation ? $"{text}: {explanation}" : text;
    }
}
