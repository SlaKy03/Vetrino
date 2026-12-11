using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace Vetrino.Core.Safety.Deletion;

/// <summary>
/// An open file, folder or link, reached without following a link at its end, that can be checked and
/// deleted through the handle itself. Once it is open, renaming or replacing a folder on its path can no
/// longer make the deletion land somewhere else: Windows deletes the object that was opened.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsItemHandle : IDisposable
{
    private const uint Delete = 0x00010000;
    private const uint ReadAttributes = 0x0080;
    private const uint WriteAttributes = 0x0100;
    private const uint ShareAll = 0x1 | 0x2 | 0x4;
    private const uint OpenExisting = 3;
    private const uint BackupSemantics = 0x02000000;
    private const uint OpenReparsePoint = 0x00200000;
    private const int FileBasicInfo = 0;
    private const int FileDispositionInfo = 4;
    private const int ErrorFileNotFound = 2;
    private const int ErrorPathNotFound = 3;
    private const int ErrorDirNotEmpty = 145;

    private readonly SafeFileHandle _handle;
    private ByHandleFileInformation _info;

    private WindowsItemHandle(SafeFileHandle handle, ByHandleFileInformation info)
    {
        _handle = handle;
        _info = info;
    }

    /// <summary>
    /// Opens the item for deletion, or returns null when it is no longer there. Other programs may keep
    /// it open, as they could before.
    /// </summary>
    public static WindowsItemHandle? Open(string path)
    {
        var handle = CreateFileW(
            Extended(path), Delete | ReadAttributes | WriteAttributes, ShareAll, IntPtr.Zero, OpenExisting,
            BackupSemantics | OpenReparsePoint, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            var error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            if (error is ErrorFileNotFound or ErrorPathNotFound)
            {
                return null;
            }

            throw Failure(error, path);
        }

        if (!GetFileInformationByHandle(handle, out var info))
        {
            var error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            throw Failure(error, path);
        }

        return new WindowsItemHandle(handle, info);
    }

    public FileAttributes Attributes => (FileAttributes)_info.Attributes;

    public bool IsLink => Attributes.HasFlag(FileAttributes.ReparsePoint);

    public long Length => ((long)_info.SizeHigh << 32) | _info.SizeLow;

    public DateTime LastWriteUtc => DateTime.FromFileTimeUtc(_info.LastWriteTime);

    /// <summary>Where the opened item really is, with every link on the way resolved, for example <c>C:\Windows\Temp\a.tmp</c>.</summary>
    public string FinalPath()
    {
        var buffer = new char[512];
        while (true)
        {
            var length = GetFinalPathNameByHandleW(_handle, buffer, buffer.Length, 0);
            if (length == 0)
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            if (length < buffer.Length)
            {
                return Plain(new string(buffer, 0, (int)length));
            }

            buffer = new char[length + 1];
        }
    }

    /// <summary>Clears the read-only attribute of this item itself; never used on a link, whose target is not touched.</summary>
    public void ClearReadOnly()
    {
        if (IsLink || !Attributes.HasFlag(FileAttributes.ReadOnly))
        {
            return;
        }

        var attributes = _info.Attributes & ~(uint)FileAttributes.ReadOnly;

        // Zero times mean "leave as it is"; zero attributes would also mean that, so "normal" is set instead.
        var basic = new FileBasicInformation { Attributes = attributes == 0 ? (uint)FileAttributes.Normal : attributes };
        if (!SetFileInformationByHandle(_handle, FileBasicInfo, ref basic, Marshal.SizeOf<FileBasicInformation>()))
        {
            throw Failure(Marshal.GetLastPInvokeError(), null);
        }

        _info.Attributes = attributes;
    }

    /// <summary>
    /// Asks Windows to delete the opened item; it is gone once the handle is closed. A folder that is not
    /// empty is refused by Windows and reported with <paramref name="notEmpty"/>.
    /// </summary>
    public void MarkForDeletion(Func<string> notEmpty)
    {
        byte delete = 1;
        if (!SetFileInformationByHandle(_handle, FileDispositionInfo, ref delete, sizeof(byte)))
        {
            var error = Marshal.GetLastPInvokeError();
            throw error == ErrorDirNotEmpty ? new IOException(notEmpty()) : Failure(error, null);
        }
    }

    public void Dispose() => _handle.Dispose();

    /// <summary>The same path as the rest of Vetrino writes it: without the <c>\\?\</c> prefix of long paths.</summary>
    internal static string Plain(string path) =>
        path.StartsWith(@"\\?\UNC\", StringComparison.Ordinal) ? @"\\" + path[8..]
        : path.StartsWith(@"\\?\", StringComparison.Ordinal) ? path[4..]
        : path;

    private static string Extended(string path) =>
        path.StartsWith(@"\\", StringComparison.Ordinal) || !Path.IsPathFullyQualified(path) ? path : @"\\?\" + path;

    private static Exception Failure(int error, string? path)
    {
        var message = new Win32Exception(error).Message;
        message = path is null ? message : $"{message} {path}";
        return error == 5 ? new UnauthorizedAccessException(message) : new IOException(message, error);
    }

    // FILETIME is two 32-bit values, so the times follow the attributes with no gap.
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct ByHandleFileInformation
    {
        public uint Attributes;
        public long CreationTime;
        public long LastAccessTime;
        public long LastWriteTime;
        public uint VolumeSerialNumber;
        public uint SizeHigh;
        public uint SizeLow;
        public uint NumberOfLinks;
        public uint IndexHigh;
        public uint IndexLow;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileBasicInformation
    {
        public long CreationTime;
        public long LastAccessTime;
        public long LastWriteTime;
        public long ChangeTime;
        public uint Attributes;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFileW(
        string fileName, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle handle, out ByHandleFileInformation info);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle handle, [Out] char[] path, int length, uint flags);

    [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetFileInformationByHandle(SafeFileHandle handle, int infoClass, ref FileBasicInformation info, int size);

    [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetFileInformationByHandle(SafeFileHandle handle, int infoClass, ref byte info, int size);
}
