using System.IO;

namespace AuroraTweakingUtility.Services;

public sealed record TempCleanResult(long BytesFreed, int FilesRemoved, int ItemsSkipped, IReadOnlyList<string> Folders);

/// <summary>
/// Clears the Windows temp folders: %TEMP% (the folder from the Win+R "temp" shortcut),
/// %TMP%, C:\Windows\Temp and the per-user temp folders. Files in use are skipped.
/// </summary>
public static class TempFilesService
{
    public static IReadOnlyList<string> TempFolders()
    {
        var folders = new List<string>();
        void Add(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }
            try
            {
                var full = Path.GetFullPath(path.Trim());
                if (Directory.Exists(full) && !folders.Contains(full, StringComparer.OrdinalIgnoreCase))
                {
                    folders.Add(full);
                }
            }
            catch
            {
                // Skip a malformed path.
            }
        }

        Add(Path.GetTempPath());
        Add(Environment.GetEnvironmentVariable("TEMP"));
        Add(Environment.GetEnvironmentVariable("TMP"));
        Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp"));
        Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"));
        Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SystemTemp"));
        return folders;
    }

    public static Task<TempCleanResult> ClearAsync(IProgress<string>? progress = null, CancellationToken ct = default) =>
        Task.Run(() => Clear(progress, ct), ct);

    private static TempCleanResult Clear(IProgress<string>? progress, CancellationToken ct)
    {
        var folders = TempFolders();
        long bytes = 0;
        var files = 0;
        var skipped = 0;

        foreach (var folder in folders)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report($"Clearing {folder}…");

            IEnumerable<string> entries;
            try
            {
                entries = Directory.EnumerateFileSystemEntries(folder).ToList();
            }
            catch
            {
                skipped++;
                continue;
            }

            foreach (var entry in entries)
            {
                if (ct.IsCancellationRequested)
                {
                    break;
                }

                try
                {
                    var attributes = File.GetAttributes(entry);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        // Do not follow links out of the temp folder.
                        skipped++;
                        continue;
                    }

                    if ((attributes & FileAttributes.Directory) != 0)
                    {
                        var (dirFiles, dirBytes, dirSkipped) = Measure(entry);
                        try
                        {
                            Directory.Delete(entry, recursive: true);
                            files += dirFiles;
                            bytes += dirBytes;
                            skipped += dirSkipped;
                        }
                        catch
                        {
                            skipped++;
                        }
                    }
                    else
                    {
                        var length = 0L;
                        try { length = new FileInfo(entry).Length; } catch { }
                        try
                        {
                            File.SetAttributes(entry, FileAttributes.Normal);
                        }
                        catch
                        {
                            // Read-only files can still be deleted after this best effort.
                        }
                        try
                        {
                            File.Delete(entry);
                            files++;
                            bytes += length;
                        }
                        catch
                        {
                            skipped++;
                        }
                    }
                }
                catch
                {
                    skipped++;
                }
            }
        }

        progress?.Report("Done.");
        return new TempCleanResult(bytes, files, skipped, folders);
    }

    private static (int Files, long Bytes, int Skipped) Measure(string directory)
    {
        var files = 0;
        var bytes = 0L;
        var skipped = 0;
        try
        {
            foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
            {
                try
                {
                    var attributes = File.GetAttributes(entry);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        skipped++;
                        continue;
                    }
                    if ((attributes & FileAttributes.Directory) != 0)
                    {
                        var nested = Measure(entry);
                        files += nested.Files;
                        bytes += nested.Bytes;
                        skipped += nested.Skipped;
                    }
                    else
                    {
                        files++;
                        bytes += new FileInfo(entry).Length;
                    }
                }
                catch
                {
                    skipped++;
                }
            }
        }
        catch
        {
            skipped++;
        }
        return (files, bytes, skipped);
    }
}
