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
    public void SingleQuotes_AsWrittenByWindows10_AreRead()
    {
        var summary = CbsLogParser.Parse([Prefix + "[SR] Cannot repair member file [l:10]'opencl.dll' of Microsoft-Windows-RemoteFX-clientVM-RemoteFXGPU, Version = 10.0.19041.1"]);

        Assert.Equal(["opencl.dll"], summary.NotRepaired);
    }

    [Fact]
    public void APathWithoutQuotes_GivesItsFileName()
    {
        var summary = CbsLogParser.Parse([Prefix + @"[SR] Repairing corrupted file \??\C:\WINDOWS\SysWOW64\\opencl.dll from store"]);

        Assert.Equal(["opencl.dll"], summary.Repaired);
    }

    [Fact]
    public void AMemberInASubfolder_GivesItsFileName()
    {
        var summary = CbsLogParser.Parse([Prefix + "[SR] Cannot repair member file [l:34{17}]\"Amd64\\CNBJ2530.DPB\" of prncacla.inf, Version = 10.0.1"]);

        Assert.Equal(["CNBJ2530.DPB"], summary.NotRepaired);
    }

    [Fact]
    public void CouldNotReproject_IsAFileThatStaysBroken()
    {
        var summary = CbsLogParser.Parse([Prefix + "[SR] Could not reproject corrupted file [ml:520{260},l:36{18}]\"\\??\\C:\\Windows\\inf\"\\[l:24{12}]\"prncacla.inf\"; source file in store is also corrupted"]);

        Assert.Equal(["prncacla.inf"], summary.NotRepaired);
        Assert.Empty(summary.Repaired);
    }

    [Fact]
    public void ALineWithoutQuotes_IsSkippedWithoutFailing()
    {
        var summary = CbsLogParser.Parse([Prefix + "[SR] Cannot repair member file", Prefix + "[SR] Repairing corrupted file"]);

        Assert.True(summary.IsEmpty);
    }

    [Fact]
    public void AFolderWithOfInItsName_DoesNotCutThePath()
    {
        var summary = CbsLogParser.Parse([Prefix + @"[SR] Repairing corrupted file \??\C:\Program Files\Kit of Tools\x.dll from store"]);

        Assert.Equal(["x.dll"], summary.Repaired);
    }

    [Fact]
    public void BracketsInAName_AreKept()
    {
        var summary = CbsLogParser.Parse([NotRepaired("file[1].dll"), Repaired(@"C:\Windows\system32", "data[2].bin")]);

        Assert.Equal(["file[1].dll"], summary.NotRepaired);
        Assert.Equal(["data[2].bin"], summary.Repaired);
    }
}
