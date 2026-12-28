using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace AuroraTweakingUtility.Installer.Services;

public sealed record InstallStatus(double Percent, string Message);

public sealed record InstallInfo(bool IsUpdate, string? ExistingVersion, string InstallDir);

/// <summary>
/// Installs and updates Aurora Tweaking Utility from the payload embedded in Setup.
/// </summary>
public static class InstallService
{
    public const string AppName = "Aurora Tweaking Utility";
    public const string AppExeName = "AuroraTweakingUtility.exe";
    public const string Version = "1.2.0";
    public const string EditionFileName = "edition.txt";

    private const string UninstallKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\AuroraTweakingUtility";
    private const string PayloadResourceName = "payload.zip";
    private const string ProcessName = "AuroraTweakingUtility";

    public static string DefaultInstallDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), AppName);

    public static InstallInfo Detect()
    {
        var existingDir = ReadInstallLocation();
        if (!string.IsNullOrWhiteSpace(existingDir) && File.Exists(Path.Combine(existingDir, AppExeName)))
        {
            return new InstallInfo(true, ReadDisplayVersion(), existingDir);
        }

        var defaultDir = DefaultInstallDir;
        if (File.Exists(Path.Combine(defaultDir, AppExeName)))
        {
            return new InstallInfo(true, ReadDisplayVersion(), defaultDir);
        }

        return new InstallInfo(false, null, defaultDir);
    }

    /// <summary>Reads which edition was installed before this setup runs. Null when unknown (older 1.0.0 installs).</summary>
    public static string? DetectInstalledEdition(string installDir)
    {
        try
        {
            var path = Path.Combine(installDir, EditionFileName);
            return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
        }
        catch
        {
            return null;
        }
    }

    public static Task InstallAsync(string installDir, IProgress<InstallStatus> progress, CancellationToken cancellationToken = default) =>
        Task.Run(() => Install(installDir, progress, cancellationToken), cancellationToken);

    public static void Launch(string installDir)
    {
        var exePath = Path.Combine(installDir, AppExeName);
        if (!File.Exists(exePath))
        {
            throw new FileNotFoundException("Aurora Tweaking Utility was not found in the install folder.", exePath);
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = exePath,
            WorkingDirectory = installDir,
            UseShellExecute = true,
        });
    }

    private static void Install(string installDir, IProgress<InstallStatus> progress, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(installDir) || !Path.IsPathFullyQualified(installDir))
        {
            throw new InvalidOperationException("Choose a full folder path, such as C:\\Program Files\\Aurora Tweaking Utility.");
        }

        installDir = Path.GetFullPath(installDir).TrimEnd(Path.DirectorySeparatorChar);
        var root = Path.GetPathRoot(installDir)?.TrimEnd(Path.DirectorySeparatorChar);
        if (string.Equals(installDir, root, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Choose a folder for Aurora, not the root of a drive.");
        }

        progress.Report(new InstallStatus(2, "Preparing..."));
        StopRunningApp();
        Directory.CreateDirectory(installDir);

        var zipPath = Path.Combine(Path.GetTempPath(), $"aurora-setup-{Guid.NewGuid():N}.zip");
        try
        {
            progress.Report(new InstallStatus(5, "Preparing files..."));
            using (var payload = Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadResourceName)
                                 ?? throw new InvalidOperationException("The setup payload is missing. Rebuild the installer."))
            using (var file = File.Create(zipPath))
            {
                payload.CopyTo(file);
            }

            cancellationToken.ThrowIfCancellationRequested();
            ExtractPayload(zipPath, installDir, progress, cancellationToken);
            File.WriteAllText(Path.Combine(installDir, EditionFileName), SetupEdition.NameCurrent);

            progress.Report(new InstallStatus(94, "Creating shortcuts..."));
            CreateShortcuts(installDir);

            progress.Report(new InstallStatus(97, "Registering Aurora..."));
            WriteRegistry(installDir);

            progress.Report(new InstallStatus(100, "Done"));
        }
        finally
        {
            try
            {
                if (File.Exists(zipPath))
                {
                    File.Delete(zipPath);
                }
            }
            catch (Exception)
            {
                // Temporary file cleanup is best effort.
            }
        }
    }

    private static void ExtractPayload(string zipPath, string installDir, IProgress<InstallStatus> progress, CancellationToken cancellationToken)
    {
        using var archive = ZipFile.OpenRead(zipPath);
        var entries = archive.Entries.Where(e => !string.IsNullOrEmpty(e.Name)).ToList();
        if (entries.Count == 0)
        {
            throw new InvalidOperationException("The setup payload is empty. Rebuild the installer.");
        }

        var totalBytes = entries.Sum(e => Math.Max(1L, e.Length));
        long doneBytes = 0;
        var lastPercent = 8.0;
        var root = installDir + Path.DirectorySeparatorChar;

        foreach (var entry in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var relative = entry.FullName.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
            var destination = Path.GetFullPath(Path.Combine(installDir, relative));
            if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("The setup payload contains an unexpected path.");
            }

            var directory = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            entry.ExtractToFile(destination, overwrite: true);
            doneBytes += Math.Max(1L, entry.Length);

            var percent = 8 + (double)doneBytes / totalBytes * 84;
            if (percent - lastPercent >= 0.5 || doneBytes >= totalBytes)
            {
                lastPercent = percent;
                progress.Report(new InstallStatus(percent, "Installing files..."));
            }
        }
    }

    private static void StopRunningApp()
    {
        foreach (var process in Process.GetProcessesByName(ProcessName))
        {
            try
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(4000);
            }
            catch (Exception)
            {
                // The process may already be gone, or the user stopped it.
            }
        }
    }

    private static void CreateShortcuts(string installDir)
    {
        var exePath = Path.Combine(installDir, AppExeName);
        var commonStartMenu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs");
        var commonDesktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);

        TryCreateShortcut(Path.Combine(commonStartMenu, AppName + ".lnk"), exePath, installDir);
        TryCreateShortcut(Path.Combine(commonDesktop, AppName + ".lnk"), exePath, installDir);
        NotifyShell();
    }

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

    /// <summary>Tells Explorer that files and icons changed, so the new app icon shows at once.</summary>
    private static void NotifyShell()
    {
        try
        {
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }
        catch
        {
            // Icon refresh is best effort.
        }
    }

    private static void TryCreateShortcut(string shortcutPath, string targetPath, string workingDirectory)
    {
        try
        {
            var directory = Path.GetDirectoryName(shortcutPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            CreateShortcut(shortcutPath, targetPath, workingDirectory);
        }
        catch (Exception)
        {
            // Shortcut creation is best effort. The app still works without a shortcut.
        }
    }

    private static void CreateShortcut(string shortcutPath, string targetPath, string workingDirectory)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell")
                        ?? throw new InvalidOperationException("Windows Script Host is not available on this PC.");
        object? shell = null;
        object? shortcut = null;

        try
        {
            shell = Activator.CreateInstance(shellType)
                    ?? throw new InvalidOperationException("Could not start Windows Script Host.");

            dynamic creator = shell;
            shortcut = creator.CreateShortcut(shortcutPath);
            if (shortcut is null)
            {
                throw new InvalidOperationException("Could not create the Aurora shortcut.");
            }

            dynamic link = shortcut;
            link.TargetPath = targetPath;
            link.WorkingDirectory = workingDirectory;
            link.IconLocation = targetPath + ",0";
            link.Description = AppName;
            link.Save();
        }
        finally
        {
            if (shortcut is not null && Marshal.IsComObject(shortcut))
            {
                Marshal.FinalReleaseComObject(shortcut);
            }

            if (shell is not null && Marshal.IsComObject(shell))
            {
                Marshal.FinalReleaseComObject(shell);
            }
        }
    }

    private static void WriteRegistry(string installDir)
    {
        var exePath = Path.Combine(installDir, AppExeName);
        var uninstallCommand = $"\"{exePath}\" --uninstall";

        using var key = Registry.LocalMachine.CreateSubKey(UninstallKeyPath, writable: true)
                        ?? throw new InvalidOperationException("Could not write the uninstall entry. Run Setup as administrator.");

        key.SetValue("DisplayName", AppName, RegistryValueKind.String);
        key.SetValue("DisplayVersion", Version, RegistryValueKind.String);
        key.SetValue("Publisher", "Aurora", RegistryValueKind.String);
        key.SetValue("DisplayIcon", exePath + ",0", RegistryValueKind.String);
        key.SetValue("InstallLocation", installDir, RegistryValueKind.String);
        key.SetValue("UninstallString", uninstallCommand, RegistryValueKind.String);
        key.SetValue("QuietUninstallString", uninstallCommand, RegistryValueKind.String);
        key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"), RegistryValueKind.String);
        key.SetValue("EstimatedSize", EstimateSizeKb(installDir), RegistryValueKind.DWord);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    private static int EstimateSizeKb(string installDir)
    {
        try
        {
            var bytes = Directory.EnumerateFiles(installDir, "*", SearchOption.AllDirectories).Sum(file => new FileInfo(file).Length);
            return (int)Math.Min(int.MaxValue, bytes / 1024);
        }
        catch (Exception)
        {
            return 0;
        }
    }

    private static string? ReadInstallLocation()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(UninstallKeyPath);
            return key?.GetValue("InstallLocation") as string;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string? ReadDisplayVersion()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(UninstallKeyPath);
            return key?.GetValue("DisplayVersion") as string;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
