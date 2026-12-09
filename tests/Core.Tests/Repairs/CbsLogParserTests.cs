using Vetrino.Core.Repairs.Cbs;

namespace Vetrino.Core.Tests.Repairs;

public class CbsLogParserTests
{
    private const string Prefix = "2026-12-09 20:30:01, Info                  CSI    000005f2 ";

    private static string NotRepaired(string file) =>
        Prefix + $"[SR] Cannot repair member file [l:24{{12}}]\"{file}\" of Microsoft-Windows-X, Version = 10.0.26100.1, pA = PROCESSOR_ARCHITECTURE_AMD64 (9), Culture neutral, VersionScope = 1 nonSxS, PublicKeyToken = 31bf3856ad364e35, Type neutral, TypeName neutral, PublicKey neutral in the store, hash mismatch";

    private static string Repaired(string folder, string file) =>
        Prefix + $"[SR] Repairing corrupted file [ml:520{{260}},l:94{{47}}]\"\\??\\{folder}\"\\\"{file}\" from store";

    [Fact]
    public void NoLines_IsEmpty()
    {
        Assert.True(CbsLogParser.Parse([]).IsEmpty);
    }

    [Fact]
    public void LinesOfOtherComponents_AreIgnored()
    {
        var summary = CbsLogParser.Parse([Prefix + "[SR] Verify complete", "2026-12-09 20:30:02, Info CBS Loaded Servicing Stack"]);

        Assert.True(summary.IsEmpty);
    }

    [Fact]
    public void CannotRepair_NamesTheFirstQuotedText()
    {
        var summary = CbsLogParser.Parse([NotRepaired("ntdll.dll")]);

        Assert.Equal(["ntdll.dll"], summary.NotRepaired);
        Assert.Empty(summary.Repaired);
    }

    [Fact]
    public void Repairing_NamesTheLastQuotedText()
    {
        var summary = CbsLogParser.Parse([Repaired(@"C:\Windows\system32", "kernel32.dll")]);

        Assert.Equal(["kernel32.dll"], summary.Repaired);
        Assert.Empty(summary.NotRepaired);
    }

    [Fact]
    public void ARepeatedFile_IsListedOnce()
    {
        var summary = CbsLogParser.Parse([NotRepaired("a.dll"), NotRepaired("A.DLL"), NotRepaired("b.dll")]);

        Assert.Equal(["a.dll", "b.dll"], summary.NotRepaired);
    }

    [Fact]
    public void AFileRepairedInTheEnd_IsNotListedAsBroken()
    {
        var summary = CbsLogParser.Parse([NotRepaired("a.dll"), Repaired(@"C:\Windows\system32", "a.dll"), NotRepaired("b.dll")]);

        Assert.Equal(["a.dll"], summary.Repaired);
        Assert.Equal(["b.dll"], summary.NotRepaired);
    }

    [Fact]
    public void ALineWithoutQuotes_IsSkippedWithoutFailing()
    {
        var summary = CbsLogParser.Parse([Prefix + "[SR] Cannot repair member file", Prefix + "[SR] Repairing corrupted file"]);

        Assert.True(summary.IsEmpty);
    }
}
