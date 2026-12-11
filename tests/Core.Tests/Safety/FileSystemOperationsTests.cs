using System.IO.Compression;
using Vetrino.Core.Safety.Deletion;

namespace Vetrino.Core.Tests.Safety;

public sealed class FileSystemOperationsTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void AFileAddedAfterTheBackup_IsNeverDeleted()
    {
        _temp.CreateFile(@"Old Vendor\a.txt");
        var folder = new DirectoryInfo(_temp.Combine("Old Vendor"));
        var saved = FileSystemOperations.Backup(folder, _temp.Combine("backup.zip"));

        var added = _temp.CreateFile(@"Old Vendor\added later.txt");

        Assert.Throws<IOException>(() => FileSystemOperations.Delete(saved));
        Assert.True(File.Exists(added));
        Assert.True(Directory.Exists(folder.FullName));
    }

    [Fact]
    public void AFileChangedAfterTheBackup_IsKept()
    {
        var file = _temp.CreateFile(@"Old Vendor\settings.ini", "old");
        var saved = FileSystemOperations.Backup(new FileInfo(file), _temp.Combine("backup.zip"));

        File.WriteAllText(file, "changed after the backup");

        Assert.Throws<IOException>(() => FileSystemOperations.Delete(saved));
        Assert.Equal("changed after the backup", File.ReadAllText(file));
    }

    [Fact]
    public void AFolderSwappedForALinkAfterTheBackup_LeavesWhatTheLinkLeadsToAlone()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows links");

        // A look-alike with the same size and time as the file it is meant to get deleted.
        var victim = _temp.CreateFile(@"Elsewhere\sub\app.dll", "precious");
        var planted = _temp.CreateFile(@"Shared\sub\app.dll", "planted!");
        var time = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(victim, time);
        File.SetLastWriteTimeUtc(planted, time);
        var folder = new DirectoryInfo(_temp.Combine("Shared"));
        var saved = FileSystemOperations.Backup(folder, _temp.Combine("backup.zip"));

        Directory.Move(folder.FullName, _temp.Combine("Shared.old"));
        try
        {
            Directory.CreateSymbolicLink(folder.FullName, _temp.Combine("Elsewhere"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("Creating links needs administrator rights or developer mode.");
        }

        Assert.Throws<IOException>(() => FileSystemOperations.Delete(saved));
        Assert.Equal("precious", File.ReadAllText(victim));
    }

    [Fact]
    public void AReadOnlyFileInsideAFolder_IsDeleted()
    {
        var file = _temp.CreateFile(@"Old Vendor\readme.txt");
        File.SetAttributes(file, FileAttributes.ReadOnly);
        var folder = new DirectoryInfo(_temp.Combine("Old Vendor"));
        var saved = FileSystemOperations.Backup(folder, _temp.Combine("backup.zip"));

        FileSystemOperations.Delete(saved);

        Assert.False(Directory.Exists(folder.FullName));
    }

    [Fact]
    public void WhatWasSaved_IsDeletedContentFirst()
    {
        _temp.CreateFile(@"Old Vendor\a.txt");
        _temp.CreateFile(@"Old Vendor\Sub\b.txt");
        var folder = new DirectoryInfo(_temp.Combine("Old Vendor"));
        var zipPath = _temp.Combine("backup.zip");

        var saved = FileSystemOperations.Backup(folder, zipPath);
        FileSystemOperations.Delete(saved);

        Assert.False(Directory.Exists(folder.FullName));
        Assert.Equal(folder.FullName, saved[0].Item.FullName);
        using var zip = ZipFile.OpenRead(zipPath);
        Assert.Contains("Old Vendor/Sub/b.txt", zip.Entries.Select(e => e.FullName));
    }

    [Fact]
    public void AFailedBackup_LeavesNoZipBehind()
    {
        var file = _temp.CreateFile(@"Old Vendor\locked.log");
        var zipPath = _temp.Combine("backup.zip");

        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.ThrowsAny<IOException>(() => FileSystemOperations.Backup(new FileInfo(file), zipPath));
        }

        Assert.False(File.Exists(zipPath));
        Assert.True(File.Exists(file));
    }
}
