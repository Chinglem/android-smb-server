using System.Collections.Generic;
using System.IO;
using SMBLibrary;
using SmbFileAttributes = SMBLibrary.FileAttributes;

namespace SmbServerAndroid;

/// <summary>
/// 基于普通文件系统路径的 INTFileStore 实现（跨平台，无需 Windows P/Invoke）。
/// 根目录 rootPath 为分享文件夹，所有客户端路径均为相对该根的 NT 风格路径。
/// </summary>
public sealed class AndroidFileStore : INTFileStore
{
    private readonly string _root;
    private readonly bool _readOnly;

    private class Handle
    {
        public string FullPath = "";
        public bool IsDirectory;
        public FileStream? Stream;
        public string DirSearchPattern = "";
        public bool DirEnumDone;
    }

    public AndroidFileStore(string rootPath, bool readOnly = false)
    {
        _root = Path.GetFullPath(rootPath).TrimEnd(Path.DirectorySeparatorChar);
        _readOnly = readOnly;
        if (!Directory.Exists(_root)) Directory.CreateDirectory(_root);
    }

    // 将客户端 NT 路径 (\a\b.txt) 转换为受限的本地绝对路径，防止 ../ 逃逸
    private string ToLocal(string path)
    {
        var rel = (path ?? "").Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        rel = rel.TrimStart(Path.DirectorySeparatorChar);
        var full = Path.GetFullPath(Path.Combine(_root, rel));
        if (!full.Equals(_root, StringComparison.OrdinalIgnoreCase) &&
            !full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            full = _root; // 越界则回退到根目录
        return full;
    }

    private static SmbFileAttributes ToAttrs(FileSystemInfo info)
    {
        var a = SmbFileAttributes.Normal;
        if (info is DirectoryInfo) a |= SmbFileAttributes.Directory;
        if (info.Attributes.HasFlag(System.IO.FileAttributes.ReadOnly)) a |= SmbFileAttributes.ReadOnly;
        if (info.Attributes.HasFlag(System.IO.FileAttributes.Hidden)) a |= SmbFileAttributes.Hidden;
        return a;
    }

    private static DateTime ToSafe(DateTime t) => t.Year < 1601 ? new DateTime(1601, 1, 1) : t;

    public NTStatus CreateFile(out object handle, out FileStatus fileStatus, string path,
        AccessMask desiredAccess, SmbFileAttributes fileAttributes, ShareAccess shareAccess,
        CreateDisposition createDisposition, CreateOptions createOptions, SecurityContext securityContext)
    {
        handle = new Handle();
        fileStatus = FileStatus.FILE_OPENED;
        try
        {
            var full = ToLocal(path);
            bool exists = File.Exists(full) || Directory.Exists(full);
            bool isDirReq = (createOptions & CreateOptions.FILE_DIRECTORY_FILE) != 0;

            // 只读共享：仅允许已存在对象的读取打开
            if (_readOnly)
            {
                if (!exists) return NTStatus.STATUS_ACCESS_DENIED;
                if (createDisposition == CreateDisposition.FILE_OVERWRITE ||
                    createDisposition == CreateDisposition.FILE_OVERWRITE_IF ||
                    createDisposition == CreateDisposition.FILE_SUPERSEDE)
                    return NTStatus.STATUS_ACCESS_DENIED;
            }

            switch (createDisposition)
            {
                case CreateDisposition.FILE_CREATE:
                    if (exists) return NTStatus.STATUS_OBJECT_NAME_COLLISION;
                    break;
                case CreateDisposition.FILE_OPEN:
                    if (!exists) return NTStatus.STATUS_OBJECT_NAME_NOT_FOUND;
                    fileStatus = FileStatus.FILE_OPENED;
                    break;
                case CreateDisposition.FILE_SUPERSEDE:
                case CreateDisposition.FILE_OVERWRITE:
                case CreateDisposition.FILE_OVERWRITE_IF:
                    if (exists && !isDirReq && File.Exists(full))
                    {
                        using var fs = new FileStream(full, FileMode.Truncate, FileAccess.Write, FileShare.ReadWrite);
                        fileStatus = FileStatus.FILE_OVERWRITTEN;
                    }
                    break;
                case CreateDisposition.FILE_OPEN_IF:
                    fileStatus = exists ? FileStatus.FILE_OPENED : FileStatus.FILE_CREATED;
                    break;
            }

            if (Directory.Exists(full) || isDirReq)
            {
                if (!Directory.Exists(full))
                {
                    try { Directory.CreateDirectory(full); fileStatus = FileStatus.FILE_CREATED; }
                    catch { return NTStatus.STATUS_ACCESS_DENIED; }
                }
                handle = new Handle { FullPath = full, IsDirectory = true };
                return NTStatus.STATUS_SUCCESS;
            }

            bool write = !_readOnly &&
                         ((desiredAccess & (AccessMask.GENERIC_WRITE | AccessMask.GENERIC_ALL | AccessMask.WRITE_DAC)) != 0 ||
                         createDisposition == CreateDisposition.FILE_CREATE ||
                         createDisposition == CreateDisposition.FILE_OPEN_IF ||
                         createDisposition == CreateDisposition.FILE_SUPERSEDE ||
                         createDisposition == CreateDisposition.FILE_OVERWRITE_IF);
            var mode = exists ? (write ? FileMode.Open : FileMode.Open) : FileMode.CreateNew;
            var access = write ? FileAccess.ReadWrite : FileAccess.Read;
            var stream = new FileStream(full, mode, access, FileShare.ReadWrite);
            if (!exists) fileStatus = FileStatus.FILE_CREATED;
            handle = new Handle { FullPath = full, Stream = stream };
            return NTStatus.STATUS_SUCCESS;
        }
        catch (UnauthorizedAccessException) { return NTStatus.STATUS_ACCESS_DENIED; }
        catch (DirectoryNotFoundException) { return NTStatus.STATUS_OBJECT_PATH_NOT_FOUND; }
        catch (FileNotFoundException) { return NTStatus.STATUS_OBJECT_NAME_NOT_FOUND; }
        catch { return NTStatus.STATUS_NOT_IMPLEMENTED; }
    }

    public NTStatus CloseFile(object handle)
    {
        try
        {
            if (handle is Handle h) { h.Stream?.Dispose(); h.Stream = null; }
            return NTStatus.STATUS_SUCCESS;
        }
        catch { return NTStatus.STATUS_SUCCESS; }
    }

    public NTStatus ReadFile(out byte[] data, object handle, long offset, int maxCount)
    {
        data = new byte[0];
        try
        {
            if (handle is not Handle h || h.Stream == null) return NTStatus.STATUS_INVALID_HANDLE;
            h.Stream.Flush();
            if (offset < 0 || offset > h.Stream.Length) return NTStatus.STATUS_INVALID_PARAMETER;
            h.Stream.Position = offset;
            int toRead = (int)Math.Min(maxCount, h.Stream.Length - offset);
            data = new byte[toRead];
            int read = 0;
            while (read < toRead)
            {
                int n = h.Stream.Read(data, read, toRead - read);
                if (n == 0) break;
                read += n;
            }
            if (read != toRead) Array.Resize(ref data, read);
            return NTStatus.STATUS_SUCCESS;
        }
        catch { return NTStatus.STATUS_NOT_IMPLEMENTED; }
    }

    public NTStatus WriteFile(out int numberOfBytesWritten, object handle, long offset, byte[] data)
    {
        numberOfBytesWritten = 0;
        if (_readOnly) return NTStatus.STATUS_ACCESS_DENIED;
        try
        {
            if (handle is not Handle h || h.Stream == null) return NTStatus.STATUS_INVALID_HANDLE;
            h.Stream.Position = offset;
            h.Stream.Write(data, 0, data.Length);
            h.Stream.Flush();
            numberOfBytesWritten = data.Length;
            return NTStatus.STATUS_SUCCESS;
        }
        catch { return NTStatus.STATUS_NOT_IMPLEMENTED; }
    }

    public NTStatus FlushFileBuffers(object handle)
    {
        try { if (handle is Handle h) h.Stream?.Flush(); return NTStatus.STATUS_SUCCESS; }
        catch { return NTStatus.STATUS_NOT_IMPLEMENTED; }
    }

    public NTStatus QueryDirectory(out List<QueryDirectoryFileInformation> result, object handle, string fileName,
        FileInformationClass informationClass)
    {
        result = new List<QueryDirectoryFileInformation>();
        try
        {
            if (handle is not Handle h || !h.IsDirectory) return NTStatus.STATUS_INVALID_HANDLE;
            var dir = new DirectoryInfo(h.FullPath);
            if (!dir.Exists) return NTStatus.STATUS_OBJECT_NAME_NOT_FOUND;

            var pattern = string.IsNullOrEmpty(fileName) || fileName == "*" || fileName == "*.*" ? "*" : fileName.Replace('\\', '/');

            // 用 (信息, 显示名) 组合，避免 ReferenceEquals 对新建对象失效导致 ".." 显示成父目录真实名字
            var entries = new List<(FileSystemInfo info, string name)>
            {
                (dir, "."),
            };
            if (dir.Parent != null) entries.Add((dir.Parent, ".."));
            foreach (var d in dir.GetDirectories(pattern)) entries.Add((d, d.Name));
            foreach (var f in dir.GetFiles(pattern)) entries.Add((f, f.Name));

            foreach (var (e, name) in entries)
            {
                bool isDir = e is DirectoryInfo;
                long size = e is FileInfo fi ? fi.Length : 0;
                switch (informationClass)
                {
                    case FileInformationClass.FileDirectoryInformation:
                        result.Add(new FileDirectoryInformation
                        {
                            FileName = name,
                            CreationTime = ToSafe(e.CreationTimeUtc),
                            LastAccessTime = ToSafe(e.LastAccessTimeUtc),
                            LastWriteTime = ToSafe(e.LastWriteTimeUtc),
                            ChangeTime = ToSafe(e.LastWriteTimeUtc),
                            EndOfFile = size,
                            AllocationSize = size,
                            FileAttributes = ToAttrs(e),
                        });
                        break;
                    case FileInformationClass.FileBothDirectoryInformation:
                        result.Add(new FileBothDirectoryInformation
                        {
                            FileName = name,
                            CreationTime = ToSafe(e.CreationTimeUtc),
                            LastAccessTime = ToSafe(e.LastAccessTimeUtc),
                            LastWriteTime = ToSafe(e.LastWriteTimeUtc),
                            ChangeTime = ToSafe(e.LastWriteTimeUtc),
                            EndOfFile = size,
                            AllocationSize = size,
                            FileAttributes = ToAttrs(e),
                        });
                        break;
                    case FileInformationClass.FileNamesInformation:
                        result.Add(new FileNamesInformation { FileName = name });
                        break;
                    default:
                        result.Add(new FileDirectoryInformation
                        {
                            FileName = name,
                            CreationTime = ToSafe(e.CreationTimeUtc),
                            LastAccessTime = ToSafe(e.LastAccessTimeUtc),
                            LastWriteTime = ToSafe(e.LastWriteTimeUtc),
                            ChangeTime = ToSafe(e.LastWriteTimeUtc),
                            EndOfFile = size,
                            AllocationSize = size,
                            FileAttributes = ToAttrs(e),
                        });
                        break;
                }
            }
            return NTStatus.STATUS_SUCCESS;
        }
        catch { return NTStatus.STATUS_NOT_IMPLEMENTED; }
    }

    public NTStatus GetFileInformation(out FileInformation result, object handle, FileInformationClass informationClass)
    {
        result = new FileBasicInformation();
        try
        {
            if (handle is not Handle h) return NTStatus.STATUS_INVALID_HANDLE;
            var full = h.FullPath;
            bool isDir = h.IsDirectory || Directory.Exists(full);
            switch (informationClass)
            {
                case FileInformationClass.FileBasicInformation:
                    result = new FileBasicInformation
                    {
                        CreationTime = ToSafe(File.GetCreationTimeUtc(full)),
                        LastAccessTime = ToSafe(File.GetLastAccessTimeUtc(full)),
                        LastWriteTime = ToSafe(File.GetLastWriteTimeUtc(full)),
                        ChangeTime = ToSafe(File.GetLastWriteTimeUtc(full)),
                        FileAttributes = isDir ? SmbFileAttributes.Directory : SmbFileAttributes.Normal,
                    };
                    break;
                case FileInformationClass.FileStandardInformation:
                    long size = isDir ? 0 : (File.Exists(full) ? new FileInfo(full).Length : 0);
                    result = new FileStandardInformation
                    {
                        EndOfFile = size,
                        AllocationSize = size,
                        Directory = isDir,
                        NumberOfLinks = 1,
                    };
                    break;
                case FileInformationClass.FileNetworkOpenInformation:
                    long sz = isDir ? 0 : (File.Exists(full) ? new FileInfo(full).Length : 0);
                    result = new FileNetworkOpenInformation
                    {
                        CreationTime = ToSafe(File.GetCreationTimeUtc(full)),
                        LastAccessTime = ToSafe(File.GetLastAccessTimeUtc(full)),
                        LastWriteTime = ToSafe(File.GetLastWriteTimeUtc(full)),
                        ChangeTime = ToSafe(File.GetLastWriteTimeUtc(full)),
                        EndOfFile = sz,
                        AllocationSize = sz,
                        FileAttributes = isDir ? SmbFileAttributes.Directory : SmbFileAttributes.Normal,
                    };
                    break;
            }
            return NTStatus.STATUS_SUCCESS;
        }
        catch { return NTStatus.STATUS_NOT_IMPLEMENTED; }
    }

    public NTStatus SetFileInformation(object handle, FileInformation information)
    {
        if (_readOnly) return NTStatus.STATUS_ACCESS_DENIED;
        try
        {
            if (handle is not Handle h) return NTStatus.STATUS_INVALID_HANDLE;
            switch (information)
            {
                case FileBasicInformation basic:
                    if (basic.LastWriteTime.Time.HasValue) File.SetLastWriteTimeUtc(h.FullPath, basic.LastWriteTime.Time.Value);
                    if (basic.CreationTime.Time.HasValue) File.SetCreationTimeUtc(h.FullPath, basic.CreationTime.Time.Value);
                    return NTStatus.STATUS_SUCCESS;
                case FileEndOfFileInformation eof:
                    if (h.Stream != null) h.Stream.SetLength(eof.EndOfFile);
                    return NTStatus.STATUS_SUCCESS;
                case FileRenameInformationType2 rename:
                    var newFull = ToLocal(rename.FileName);
                    if (h.IsDirectory) Directory.Move(h.FullPath, newFull);
                    else File.Move(h.FullPath, newFull);
                    h.FullPath = newFull;
                    return NTStatus.STATUS_SUCCESS;
                case FileDispositionInformation:
                    h.Stream?.Dispose();
                    h.Stream = null;
                    if (Directory.Exists(h.FullPath)) Directory.Delete(h.FullPath, false);
                    else if (File.Exists(h.FullPath)) File.Delete(h.FullPath);
                    return NTStatus.STATUS_SUCCESS;
            }
            return NTStatus.STATUS_SUCCESS;
        }
        catch { return NTStatus.STATUS_ACCESS_DENIED; }
    }

    public NTStatus GetFileSystemInformation(out FileSystemInformation result, FileSystemInformationClass informationClass)
    {
        result = new FileFsVolumeInformation();
        try
        {
            switch (informationClass)
            {
                case FileSystemInformationClass.FileFsVolumeInformation:
                    result = new FileFsVolumeInformation { VolumeLabel = "SMBSERVER" };
                    break;
                case FileSystemInformationClass.FileFsSizeInformation:
                    var drive = new DriveInfo(Path.GetPathRoot(_root) ?? "/");
                    result = new FileFsSizeInformation
                    {
                        TotalAllocationUnits = drive.TotalSize / 4096,
                        AvailableAllocationUnits = drive.AvailableFreeSpace / 4096,
                        SectorsPerAllocationUnit = 8,
                        BytesPerSector = 512,
                    };
                    break;
                case FileSystemInformationClass.FileFsAttributeInformation:
                    result = new FileFsAttributeInformation
                    {
                        FileSystemAttributes = FileSystemAttributes.CaseSensitiveSearch |
                                               FileSystemAttributes.CasePreservedNames |
                                               FileSystemAttributes.UnicodeOnDisk |
                                               FileSystemAttributes.SupportsPOSIXUnlinkRename,
                        MaximumComponentNameLength = 255,
                        FileSystemName = "EXT4",
                    };
                    break;
                case FileSystemInformationClass.FileFsDeviceInformation:
                    result = new FileFsDeviceInformation { DeviceType = DeviceType.Disk, Characteristics = DeviceCharacteristics.IsMounted };
                    break;
            }
            return NTStatus.STATUS_SUCCESS;
        }
        catch { return NTStatus.STATUS_NOT_IMPLEMENTED; }
    }

    public NTStatus SetFileSystemInformation(FileSystemInformation information) => NTStatus.STATUS_NOT_SUPPORTED;

    public NTStatus GetSecurityInformation(out SecurityDescriptor result, object handle, SecurityInformation securityInformation)
    {
        result = new SecurityDescriptor();
        return NTStatus.STATUS_NOT_SUPPORTED;
    }

    public NTStatus SetSecurityInformation(object handle, SecurityInformation securityInformation, SecurityDescriptor securityDescriptor)
        => NTStatus.STATUS_NOT_SUPPORTED;

    public NTStatus LockFile(object handle, long byteOffset, long length, bool exclusiveLock) => NTStatus.STATUS_NOT_SUPPORTED;

    public NTStatus UnlockFile(object handle, long byteOffset, long length) => NTStatus.STATUS_NOT_SUPPORTED;

    public NTStatus NotifyChange(out object ioRequest, object handle, NotifyChangeFilter completionFilter, bool watchTree,
        int outputBufferSize, OnNotifyChangeCompleted onNotifyChangeCompleted, object context)
    {
        ioRequest = new object();
        return NTStatus.STATUS_NOT_SUPPORTED;
    }

    public NTStatus Cancel(object ioRequest) => NTStatus.STATUS_NOT_SUPPORTED;

    public NTStatus DeviceIOControl(object handle, uint ctlCode, byte[] input, out byte[] output, int maxOutputLength)
    {
        output = new byte[0];
        return NTStatus.STATUS_NOT_SUPPORTED;
    }
}
