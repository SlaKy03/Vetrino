using System.Text;

namespace Vetrino.Core.Repairs.Execution;

/// <summary>Helpers that turn the raw output of a tool into readable lines.</summary>
public static class OutputText
{
    private const int SummaryLines = 3;
    private const int SummaryLength = 400;

    /// <summary>Progress lines such as "Verification 23% complete." are rewritten many times by the tools.</summary>
    public static bool IsProgress(string line) => line.Contains('%', StringComparison.Ordinal);

    /// <summary>Adds a line; a progress line replaces the previous one when that was progress too.</summary>
    public static void Add(List<string> lines, string line)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(line);

        if (lines.Count > 0 && IsProgress(line) && IsProgress(lines[^1]))
        {
            lines[^1] = line;
        }
        else
        {
            lines.Add(line);
        }
    }

    /// <summary>The last lines of the output on one line, for the action log.</summary>
    public static string Summarize(string output)
    {
        var lines = output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => !IsProgress(l))
            .TakeLast(SummaryLines);

        var text = string.Join(' ', lines);
        return text.Length <= SummaryLength ? text : "…" + text[^SummaryLength..];
    }

    /// <summary>Removes characters that tools write but nobody should see: NUL, byte order mark, control codes.</summary>
    internal static string Clean(string line)
    {
        var text = new StringBuilder(line.Length);
        foreach (var c in line)
        {
            if (c is '\0' or '﻿' || (char.IsControl(c) && c != '\t'))
            {
                continue;
            }

            text.Append(c);
        }

        return text.ToString().Trim();
    }
}

/// <summary>Cuts a stream of text into lines. Tools end lines with <c>\n</c>, <c>\r\n</c> or only <c>\r</c> (progress).</summary>
internal sealed class LineSplitter(Action<string> emit)
{
    private readonly StringBuilder _pending = new();

    public void Feed(ReadOnlySpan<char> chars)
    {
        foreach (var c in chars)
        {
            if (c is '\r' or '\n')
            {
                Flush();
            }
            else
            {
                _pending.Append(c);
            }
        }
    }

    public void Finish() => Flush();

    private void Flush()
    {
        if (_pending.Length == 0)
        {
            return;
        }

        var line = OutputText.Clean(_pending.ToString());
        _pending.Clear();
        if (line.Length > 0)
        {
            emit(line);
        }
    }
}

/// <summary>
/// Decodes the bytes a tool writes. Most tools use the OEM code page, but SFC writes UTF-16:
/// it is recognized by its byte order mark or by the zero bytes between the letters.
/// </summary>
internal sealed class OutputDecoder(Encoding fallback)
{
    private Decoder? _decoder;

    public string Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty)
        {
            return string.Empty;
        }

        _decoder ??= Choose(bytes, fallback).GetDecoder();
        var chars = new char[_decoder.GetCharCount(bytes, flush: false)];
        var count = _decoder.GetChars(bytes, chars, flush: false);
        return new string(chars, 0, count);
    }

    internal static Encoding Choose(ReadOnlySpan<byte> first, Encoding fallback)
    {
        if (first.Length >= 2 && first[0] == 0xFF && first[1] == 0xFE)
        {
            return Encoding.Unicode;
        }

        // ASCII text in UTF-16 LE has a zero in every second byte.
        var pairs = first.Length / 2;
        var zeros = 0;
        for (var i = 1; i < first.Length; i += 2)
        {
            if (first[i] == 0)
            {
                zeros++;
            }
        }

        return pairs > 0 && zeros * 2 >= pairs ? Encoding.Unicode : fallback;
    }
}
