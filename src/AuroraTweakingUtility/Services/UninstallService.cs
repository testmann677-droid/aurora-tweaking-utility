using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace AuroraTweakingUtility.Services;

/// <summary>
/// Removes shortcuts, registry entries and local data, then schedules the install folder for deletion.
/// </summary>
public static class UninstallService
{
    private const string AppName = "Aurora Tweaking Utility";
    private const string UninstallSubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\AuroraTweakingUtility";

    public static string Run()
    {
        var installDir = ReadInstallLocation() ?? AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);

        foreach (var process in Process.GetProcessesByName("AuroraTweakingUtility"))
        {
            try
            {
                if (process.Id == Environment.ProcessId)
                {
                    continue;
                }

                process.Kill(entireProcessTree: true);
                process.WaitForExit(4000);
            }
            catch (Exception)
            {
                // The process may already have exited.
            }
        }

        var commonStartMenu = Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu);
        var commonDesktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
        var userStartMenu = Environment.GetFolderPath(Environment.SpecialFolder.StartMenu);
        var userDesktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

        foreach (var directory in new[]
                 {
                     Path.Combine(commonStartMenu, "Programs"),
                     commonDesktop,
                     Path.Combine(userStartMenu, "Programs"),
                     userDesktop,
                 })
        {
            TryDeleteFile(Path.Combine(directory, AppName + ".lnk"));
        }

        TryDeleteKey(Registry.LocalMachine, UninstallSubKey);
        TryDeleteKey(Registry.CurrentUser, UninstallSubKey);

        var dataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AuroraTweakingUtility");
        TryDeleteDirectory(dataDir);

        return installDir;
    }

    private static string? ReadInstallLocation()
    {
        foreach (var root in new[] { Registry.LocalMachine, Registry.CurrentUser })
        {
            try
            {
                using var key = root.OpenSubKey(UninstallSubKey);
                if (key?.GetValue("InstallLocation") is string location && !string.IsNullOrWhiteSpace(location))
                {
                    return location.TrimEnd(Path.DirectorySeparatorChar);
                }
            }
            catch (Exception)
            {
                // Fall through to the next root.
            }
        }

        return null;
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception)
        {
            // The shortcut may be locked by Explorer. It does not block the uninstall.
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (Exception)
        {
            // Local data is best-effort.
        }
    }

    private static void TryDeleteKey(RegistryKey root, string subKey)
    {
        try
        {
            root.DeleteSubKeyTree(subKey, throwOnMissingSubKey: false);
        }
        catch (Exception)
        {
            // The key may be owned by another user or already removed.
        }
    }

    /// <summary>
    /// Starts a hidden command that waits a moment, then deletes the install folder
    /// after the uninstall window has closed.
    /// </summary>
    public static void ScheduleFolderRemoval(string installDir)
    {
        if (string.IsNullOrWhiteSpace(installDir) || !Directory.Exists(installDir))
        {
            return;
        }

        try
        {
            var info = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c ping 127.0.0.1 -n 3 >nul & rmdir /s /q \"{installDir}\"",
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            Process.Start(info);
        }
        catch (Exception)
        {
            // If the command cannot start, the folder stays. The app is still unregistered.
        }
    }
}
