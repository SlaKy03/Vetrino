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
