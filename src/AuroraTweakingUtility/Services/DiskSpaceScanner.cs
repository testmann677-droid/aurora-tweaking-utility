using System.Diagnostics;
using System.IO;

namespace AuroraTweakingUtility.Services;

/// <summary>One folder or large file in the disk space tree.</summary>
public sealed class DiskNode
{
    public required string Name { get; init; }
    public required string FullPath { get; init; }
    public bool IsDirectory { get; init; }
    public bool IsProtected { get; init; }
    public string ProtectedReason { get; init; } = string.Empty;
    public long SizeBytes { get; set; }
    public DiskNode? Parent { get; init; }
    public List<DiskNode> Children { get; } = new();
    public bool HasChildren => Children.Count > 0;
}

public sealed record DiskScanProgress(string Path, int Folders, int Files);

public sealed record DiskScanResult(
    DiskNode Root,
    int FolderCount,
    int FileCount,
    TimeSpan Elapsed,
    IReadOnlyList<string> TreeRoots);

/// <summary>
/// Scans a drive or folder like TreeSize: every folder is listed with its real size, and every
/// file of 40 MB or more is listed as well. Windows system locations are marked protected so the
/// app never offers to delete them. Junctions and other reparse points are skipped.
/// </summary>
public sealed class DiskSpaceScanner
{
    public const long LargeFileBytes = 40L * 1024 * 1024;

    private static readonly HashSet<string> ProtectedFileNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "pagefile.sys", "hiberfil.sys", "swapfile.sys", "DumpStack.log", "DumpStack.log.tmp",
        "bootmgr", "BOOTNXT", "bootsect.bak", "ntldr", "NTLDR", "bootTel.dat",
    };

    private static readonly (string Prefix, string Reason)[] ProtectedFolderPrefixes =
    [
        ("Windows", "Windows system folder"),
        (@"Program Files\WindowsApps", "Microsoft Store apps"),
        (@"Program Files\Windows Defender", "Windows security"),
        (@"Program Files\Windows NT", "Windows system folder"),
        (@"Program Files\Windows Media Player", "Windows system folder"),
        (@"Program Files\Windows Photo Viewer", "Windows system folder"),
        (@"Program Files\Windows Sidebar", "Windows system folder"),
        (@"Program Files\Common Files", "Shared Windows components"),
        (@"Program Files (x86)\WindowsApps", "Microsoft Store apps"),
        (@"Program Files (x86)\Windows Defender", "Windows security"),
        (@"Program Files (x86)\Windows NT", "Windows system folder"),
        (@"Program Files (x86)\Windows Media Player", "Windows system folder"),
        (@"Program Files (x86)\Common Files", "Shared Windows components"),
        (@"ProgramData\Microsoft", "Windows data"),
        (@"ProgramData\Package Cache", "Windows installer cache"),
        ("System Volume Information", "System protection (Restore Points)"),
        ("$Recycle.Bin", "Recycle Bin"),
        ("Recovery", "Windows Recovery"),
        ("Boot", "Boot files"),
        ("EFI", "Boot files"),
        ("PerfLogs", "Windows performance logs"),
        ("MSOCache", "Microsoft Office cache"),
        ("Config.Msi", "Windows installer rollback data"),
        ("Documents and Settings", "Windows compatibility junction"),
        ("OneDriveTemp", "OneDrive system cache"),
    ];

    public Task<DiskScanResult> ScanAsync(string rootPath, IProgress<DiskScanProgress>? progress, CancellationToken ct) =>
        Task.Run(() => Scan(rootPath, progress, ct), ct);

    private static DiskScanResult Scan(string rootPath, IProgress<DiskScanProgress>? progress, CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        var fullRoot = Path.GetFullPath(rootPath);
        var driveRoot = Path.GetPathRoot(fullRoot) ?? fullRoot;
        var isDriveRoot = string.Equals(
            fullRoot.TrimEnd(Path.DirectorySeparatorChar),
            driveRoot.TrimEnd(Path.DirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase);

        var root = new DiskNode
        {
            Name = isDriveRoot ? driveRoot : Path.GetFileName(fullRoot.TrimEnd(Path.DirectorySeparatorChar)),
            FullPath = fullRoot,
            IsDirectory = true,
            IsProtected = true,
            ProtectedReason = isDriveRoot ? "Drive root" : "Scan root",
        };

        var all = new List<DiskNode> { root };
        var stack = new Stack<DiskNode>();
        stack.Push(root);
        var folderCount = 0;
        var fileCount = 0;
        var skipped = 0;
        var lastReport = 0L;

        var dirOptions = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
            ReturnSpecialDirectories = false,
            RecurseSubdirectories = false,
        };
        var fileOptions = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
            ReturnSpecialDirectories = false,
        };

        while (stack.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var node = stack.Pop();
            folderCount++;

            try
            {
                var info = new DirectoryInfo(node.FullPath);
                foreach (var dirInfo in info.EnumerateDirectories("*", dirOptions))
                {
                    ct.ThrowIfCancellationRequested();
                    var dir = dirInfo.FullName;
                    var name = dirInfo.Name;
                    if (name.Length == 0) continue;
                    var (isProtected, reason) = Classify(dir, isDirectory: true, driveRoot);
                    var child = new DiskNode
                    {
                        Name = name,
                        FullPath = dir,
                        IsDirectory = true,
                        IsProtected = isProtected,
                        ProtectedReason = reason,
                        Parent = node,
                    };
                    node.Children.Add(child);
                    all.Add(child);
                    stack.Push(child);
                }

                foreach (var fileInfo in info.EnumerateFiles("*", fileOptions))
                {
                    var file = fileInfo.FullName;
                    var name = fileInfo.Name;
                    if (name.Length == 0) continue;
                    long length;
                    try
                    {
                        length = fileInfo.Length;
                    }
                    catch
                    {
                        continue;
                    }

                    var (isProtected, reason) = Classify(file, isDirectory: false, driveRoot);
                    if (length < LargeFileBytes && !isProtected) continue;

                    var child = new DiskNode
                    {
                        Name = name,
                        FullPath = file,
                        IsDirectory = false,
                        IsProtected = isProtected,
                        ProtectedReason = reason,
                        SizeBytes = length,
                        Parent = node,
                    };
                    node.Children.Add(child);
                    all.Add(child);
                    fileCount++;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                skipped++;
            }

            var now = stopwatch.ElapsedMilliseconds;
            if (progress is not null && now - lastReport >= 140)
            {
                lastReport = now;
                progress.Report(new DiskScanProgress(node.FullPath, folderCount, fileCount));
            }
        }

        // Roll sizes up from the leaves. Children always come after their parent in the list.
        for (var i = all.Count - 1; i >= 1; i--)
        {
            var node = all[i];
            if (node.Parent is not null)
            {
                node.Parent.SizeBytes += node.SizeBytes;
            }
        }

        foreach (var node in all)
        {
            if (node.Children.Count > 1)
            {
                node.Children.Sort(static (a, b) =>
                {
                    var bySize = b.SizeBytes.CompareTo(a.SizeBytes);
                    if (bySize != 0) return bySize;
                    var byKind = b.IsDirectory.CompareTo(a.IsDirectory);
                    if (byKind != 0) return byKind;
                    return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                });
            }
        }

        stopwatch.Stop();
        return new DiskScanResult(root, folderCount, fileCount, stopwatch.Elapsed, Array.Empty<string>());
    }

    /// <summary>Returns true when the path is a Windows system location or file that must not be removed.</summary>
    public static (bool IsProtected, string Reason) Classify(string fullPath, bool isDirectory, string? driveRoot = null)
    {
        var path = Path.GetFullPath(fullPath);
        var root = driveRoot ?? Path.GetPathRoot(path) ?? path;
        var trimmedPath = path.TrimEnd(Path.DirectorySeparatorChar);
        var trimmedRoot = root.TrimEnd(Path.DirectorySeparatorChar);

        if (string.Equals(trimmedPath, trimmedRoot, StringComparison.OrdinalIgnoreCase))
        {
            return (true, "Drive root");
        }

        var name = Path.GetFileName(trimmedPath);

        if (!isDirectory && ProtectedFileNames.Contains(name))
        {
            return (true, "Windows system file");
        }

        string relative;
        try
        {
            relative = Path.GetRelativePath(root, path);
        }
        catch
        {
            relative = path;
        }

        if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
        {
            return (false, string.Empty);
        }

        foreach (var (prefix, reason) in ProtectedFolderPrefixes)
        {
            if (IsUnder(relative, prefix))
            {
                return (true, reason);
            }
        }

        // Windows keeps system and app data inside every user profile; protect those subtrees.
        if (relative.Contains(@"\AppData\Local\Microsoft\Windows", StringComparison.OrdinalIgnoreCase)
            || relative.Contains(@"\AppData\Roaming\Microsoft\Windows", StringComparison.OrdinalIgnoreCase))
        {
            return (true, "Windows user data");
        }

        if (relative.Contains(@"\AppData\Local\Packages", StringComparison.OrdinalIgnoreCase))
        {
            return (true, "Installed app data");
        }

        return (false, string.Empty);
    }

    private static bool IsUnder(string relative, string prefix) =>
        relative.Equals(prefix, StringComparison.OrdinalIgnoreCase)
        || relative.StartsWith(prefix + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    public static string FormatSize(long bytes)
    {
        if (bytes >= 1L << 30) return $"{bytes / (double)(1L << 30):0.0} GB";
        if (bytes >= 1L << 20) return $"{bytes / (double)(1L << 20):0} MB";
        return $"{Math.Max(0, bytes / 1024)} KB";
    }
}

/// <summary>Sends files and folders to the Recycle Bin through the .NET file system helper.</summary>
public static class RecycleBin
{
    public static void Delete(string path, bool isDirectory)
    {
        if (isDirectory)
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(
                path,
                Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,
                Microsoft.VisualBasic.FileIO.UICancelOption.DoNothing);
        }
        else
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(
                path,
                Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,
                Microsoft.VisualBasic.FileIO.UICancelOption.DoNothing);
        }
    }
}
