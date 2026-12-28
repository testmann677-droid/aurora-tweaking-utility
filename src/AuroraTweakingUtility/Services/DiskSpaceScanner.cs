using System.Collections.Concurrent;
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
    TimeSpan Elapsed);

/// <summary>
/// Scans a drive or folder like TreeSize: every folder and every file is listed with its real
/// size. The walk runs on several worker threads, skips junctions and other reparse points,
/// and marks Windows system locations as protected so the app never offers to delete them.
/// </summary>
public sealed class DiskSpaceScanner
{
    public const long LargeFileBytes = 40L * 1024 * 1024;

    private static readonly HashSet<string> ProtectedFileNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "pagefile.sys", "hiberfil.sys", "swapfile.sys", "DumpStack.log", "DumpStack.log.tmp",
        "bootmgr", "BOOTNXT", "bootsect.bak", "ntldr", "NTLDR", "bootTel.dat",
    };

    // Only core Windows locations are critical. Normal installed programs and user folders stay removable.
    private static readonly (string Prefix, string Reason)[] ProtectedFolderPrefixes =
    [
        ("Windows", "Windows system folder"),
        ("System Volume Information", "System protection (Restore Points)"),
        ("Recovery", "Windows Recovery"),
        ("Boot", "Boot files"),
        ("EFI", "Boot files"),
    ];

    public Task<DiskScanResult> ScanAsync(string rootPath, IProgress<DiskScanProgress>? progress, CancellationToken ct) =>
        Task.Run(() => Scan(rootPath, progress, ct), ct);

    private static DiskScanResult Scan(string rootPath, IProgress<DiskScanProgress>? progress, CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        var fullRoot = Path.GetFullPath(rootPath);
        var driveRoot = Path.GetPathRoot(fullRoot) ?? fullRoot;
        var trimmedRoot = fullRoot.TrimEnd(Path.DirectorySeparatorChar);
        var trimmedDrive = driveRoot.TrimEnd(Path.DirectorySeparatorChar);
        var isDriveRoot = string.Equals(trimmedRoot, trimmedDrive, StringComparison.OrdinalIgnoreCase);

        var root = new DiskNode
        {
            Name = isDriveRoot ? driveRoot : Path.GetFileName(trimmedRoot),
            FullPath = fullRoot,
            IsDirectory = true,
            IsProtected = true,
            ProtectedReason = isDriveRoot ? "Drive root" : "Scan root",
        };

        var all = new List<DiskNode> { root };
        var allLock = new object();
        var queue = new ConcurrentQueue<DiskNode>();
        queue.Enqueue(root);
        var remaining = 1;
        var folderCount = 0;
        var fileCount = 0;
        var skipped = 0;
        var lastReportTicks = 0L;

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

        void EnumerateNode(DiskNode node)
        {
            Interlocked.Increment(ref folderCount);
            try
            {
                var info = new DirectoryInfo(node.FullPath);
                foreach (var dirInfo in info.EnumerateDirectories("*", dirOptions))
                {
                    ct.ThrowIfCancellationRequested();
                    var name = dirInfo.Name;
                    if (name.Length == 0) continue;
                    var path = dirInfo.FullName;
                    var (isProtected, reason) = ClassifyRelative(path, name, isDirectory: true, driveRoot);
                    var child = new DiskNode
                    {
                        Name = name,
                        FullPath = path,
                        IsDirectory = true,
                        IsProtected = isProtected,
                        ProtectedReason = reason,
                        Parent = node,
                    };
                    node.Children.Add(child);
                    lock (allLock) all.Add(child);
                    Interlocked.Increment(ref remaining);
                    queue.Enqueue(child);
                }

                foreach (var fileInfo in info.EnumerateFiles("*", fileOptions))
                {
                    ct.ThrowIfCancellationRequested();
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

                    var path = fileInfo.FullName;
                    var (isProtected, reason) = ClassifyRelative(path, name, isDirectory: false, driveRoot);

                    var child = new DiskNode
                    {
                        Name = name,
                        FullPath = path,
                        IsDirectory = false,
                        IsProtected = isProtected,
                        ProtectedReason = reason,
                        SizeBytes = length,
                        Parent = node,
                    };
                    node.Children.Add(child);
                    lock (allLock) all.Add(child);
                    Interlocked.Increment(ref fileCount);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                Interlocked.Increment(ref skipped);
            }

            if (progress is not null)
            {
                var now = stopwatch.ElapsedMilliseconds;
                var last = Interlocked.Read(ref lastReportTicks);
                if (now - last >= 140 && Interlocked.CompareExchange(ref lastReportTicks, now, last) == last)
                {
                    progress.Report(new DiskScanProgress(node.FullPath, Volatile.Read(ref folderCount), Volatile.Read(ref fileCount)));
                }
            }
        }

        var workerCount = Math.Clamp(Environment.ProcessorCount, 2, 8);
        var workers = new Task[workerCount];
        for (var w = 0; w < workerCount; w++)
        {
            workers[w] = Task.Run(() =>
            {
                while (true)
                {
                    ct.ThrowIfCancellationRequested();
                    if (queue.TryDequeue(out var node))
                    {
                        try
                        {
                            EnumerateNode(node);
                        }
                        finally
                        {
                            Interlocked.Decrement(ref remaining);
                        }
                        continue;
                    }

                    if (Volatile.Read(ref remaining) <= 0)
                    {
                        return;
                    }
                    Thread.Sleep(1);
                }
            }, ct);
        }

        try
        {
            Task.WaitAll(workers, ct);
        }
        catch (AggregateException ex) when (ex.InnerExceptions.All(e => e is OperationCanceledException))
        {
            throw new OperationCanceledException(ct);
        }

        ct.ThrowIfCancellationRequested();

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
        return new DiskScanResult(root, folderCount, fileCount, stopwatch.Elapsed);
    }

    /// <summary>Returns true when the path is a Windows system location or file that must not be removed.</summary>
    public static (bool IsProtected, string Reason) Classify(string fullPath, bool isDirectory, string? driveRoot = null)
    {
        var path = Path.GetFullPath(fullPath);
        var root = driveRoot ?? Path.GetPathRoot(path) ?? path;
        var name = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar));
        return ClassifyRelative(path, name, isDirectory, root);
    }

    private static (bool IsProtected, string Reason) ClassifyRelative(string path, string name, bool isDirectory, string driveRoot)
    {
        var trimmedPath = path.TrimEnd(Path.DirectorySeparatorChar);
        var trimmedRoot = driveRoot.TrimEnd(Path.DirectorySeparatorChar);
        if (string.Equals(trimmedPath, trimmedRoot, StringComparison.OrdinalIgnoreCase))
        {
            return (true, "Drive root");
        }

        string relative;
        if (path.Length > driveRoot.Length && path.StartsWith(driveRoot, StringComparison.OrdinalIgnoreCase))
        {
            relative = path[driveRoot.Length..].TrimStart(Path.DirectorySeparatorChar);
        }
        else
        {
            try
            {
                relative = Path.GetRelativePath(driveRoot, path);
            }
            catch
            {
                relative = path;
            }
            if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
            {
                return (false, string.Empty);
            }
        }

        if (relative.Length == 0)
        {
            return (true, "Drive root");
        }

        var systemRoot = Path.GetPathRoot(Environment.SystemDirectory);
        var onSystemDrive = string.IsNullOrEmpty(systemRoot)
            || string.Equals(trimmedRoot, systemRoot.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
        var isDriveRootFile = !relative.Contains(Path.DirectorySeparatorChar) && !relative.Contains(Path.AltDirectorySeparatorChar);
        if (!isDirectory && onSystemDrive && isDriveRootFile && ProtectedFileNames.Contains(name))
        {
            return (true, "Windows system file");
        }

        foreach (var (prefix, reason) in ProtectedFolderPrefixes)
        {
            if (IsUnder(relative, prefix))
            {
                return (true, reason);
            }
        }

        return (false, string.Empty);
    }

    private static bool IsUnder(string relative, string prefix)
    {
        if (!relative.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
        return relative.Length == prefix.Length || relative[prefix.Length] == Path.DirectorySeparatorChar;
    }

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
