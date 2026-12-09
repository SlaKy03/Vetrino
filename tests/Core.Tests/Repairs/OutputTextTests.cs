using System.Text;
using Vetrino.Core.Repairs.Execution;

namespace Vetrino.Core.Tests.Repairs;

public class OutputTextTests
{
    private static List<string> Split(params string[] chunks)
    {
        var lines = new List<string>();
        var splitter = new LineSplitter(lines.Add);
        foreach (var chunk in chunks)
        {
            splitter.Feed(chunk);
        }

        splitter.Finish();
        return lines;
    }

    [Fact]
    public void Splitter_HandlesEveryLineEnding()
    {
        Assert.Equal(["a", "b", "c", "d"], Split("a\nb\r\nc\rd"));
    }

    [Fact]
    public void Splitter_JoinsALineSplitAcrossChunks()
    {
        Assert.Equal(["Verification 10% complete."], Split("Verification 1", "0% comp", "lete.\r"));
    }

    [Fact]
    public void Splitter_DropsEmptyLinesAndInvisibleCharacters()
    {
        Assert.Equal(["ok"], Split("\r\n\0\0\r\n﻿ok\0\r\r\n  \r\n"));
    }

    [Fact]
    public void Add_ReplacesAProgressLineWithTheNextOne()
    {
        var lines = new List<string>();
        foreach (var line in new[] { "Start", "Verification 1% complete.", "Verification 2% complete.", "Done." })
        {
            OutputText.Add(lines, line);
        }

        Assert.Equal(["Start", "Verification 2% complete.", "Done."], lines);
    }

    [Fact]
    public void Summarize_KeepsTheLastLinesWithoutProgress()
    {
        var text = "one\ntwo\nthree\nfour\n[=== 100.0% ===]";

        Assert.Equal("two three four", OutputText.Summarize(text));
    }

    [Fact]
    public void Summarize_CutsAVeryLongText()
    {
        var summary = OutputText.Summarize(new string('x', 2000));

        Assert.Equal(401, summary.Length);
        Assert.StartsWith("…", summary, StringComparison.Ordinal);
    }

    [Fact]
    public void Decoder_ReadsUtf16WithoutAByteOrderMark()
    {
        var decoder = new OutputDecoder(Encoding.ASCII);

        var text = decoder.Decode(Encoding.Unicode.GetBytes("Beginning system scan."));

        Assert.Equal("Beginning system scan.", text);
    }

    [Fact]
    public void Decoder_ReadsUtf16WithAByteOrderMark()
    {
        var decoder = new OutputDecoder(Encoding.ASCII);
        var bytes = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("ok")).ToArray();

        Assert.Equal("﻿ok", decoder.Decode(bytes));
    }

    [Fact]
    public void Decoder_KeepsTheFallbackForPlainText()
    {
        var decoder = new OutputDecoder(Encoding.UTF8);

        Assert.Equal("The operation completed successfully.", decoder.Decode("The operation completed successfully."u8));
    }

    [Fact]
    public void Decoder_SurvivesACharacterSplitBetweenReads()
    {
        var decoder = new OutputDecoder(Encoding.ASCII);
        var bytes = Encoding.Unicode.GetBytes("Scan 50% done");

        var text = decoder.Decode(bytes.AsSpan(0, 5)) + decoder.Decode(bytes.AsSpan(5));

        Assert.Equal("Scan 50% done", text);
    }
}
