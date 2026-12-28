using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace AuroraTweakingUtility.Services;

public sealed class InstalledApp
{
    public required string DisplayName { get; init; }
    public string Publisher { get; init; } = string.Empty;
    public string Version { get; init; } = string.Empty;
    public string InstallDate { get; init; } = string.Empty;
    public double SizeMb { get; init; }
    public string UninstallString { get; init; } = string.Empty;
    public string QuietUninstallString { get; init; } = string.Empty;
    public string InstallLocation { get; init; } = string.Empty;
    public string RegistryHive { get; init; } = "HKLM";
    public string RegistryView { get; init; } = "64";
    public string KeyPath { get; init; } = string.Empty;
    public string SubKeyName { get; init; } = string.Empty;

    public string SearchText => $"{DisplayName} {Publisher} {Version}".ToLowerInvariant();

    public string DetailLine
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Publisher)) parts.Add(Publisher);
            if (!string.IsNullOrWhiteSpace(Version)) parts.Add("v" + Version);
            if (SizeMb > 0) parts.Add(SizeMb >= 1024 ? $"{SizeMb / 1024:0.0} GB" : $"{SizeMb:0} MB");
            if (!string.IsNullOrWhiteSpace(InstallDate) && InstallDate.Length == 8)
            {
                parts.Add($"{InstallDate[..4]}-{InstallDate[4..6]}-{InstallDate[6..8]}");
            }
            return string.Join(" · ", parts);
        }
    }
}

public sealed class LeftoverItem : INotifyPropertyChanged
{
    private bool _isSelected = true;

    public required string Kind { get; init; }
    public required string Path { get; init; }
    public string Detail { get; init; } = string.Empty;
    public bool IsDirectory { get; init; }
    public bool IsFile { get; init; }
    public string Hive { get; init; } = "HKLM";
    public string View { get; init; } = "64";
    public string KeyPath { get; init; } = string.Empty;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed record UninstallOutcome(
    int ExitCode,
    bool StillListed,
    string Message,
    IReadOnlyList<LeftoverItem> Leftovers,
    bool Success);

public sealed record LeftoverRemovalResult(int Removed, IReadOnlyList<string> Errors);

/// <summary>
/// Lists installed programs from the Windows uninstall registry, runs their uninstallers,
/// then finds registry keys and folders they left behind so the user can remove them.
/// Works like a small Revo Uninstaller: uninstall first, then clean leftovers.
/// </summary>
public sealed class InstalledAppsService
{
    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "microsoft", "windows", "corporation", "corp", "inc", "ltd", "llc", "gmbh", "software", "application",
        "applications", "app", "apps", "program", "programs", "edition", "version", "update", "updates",
        "utility", "utilities", "tool", "tools", "suite", "plus", "pro", "premium", "free", "x64", "x86",
        "runtime", "component", "components", "driver", "drivers", "service", "services", "client", "desktop",
        "studio", "player", "manager", "center", "centre", "online", "official", "technologies", "technology",
        "systems", "system", "labs", "lab", "interactive", "entertainment", "digital", "global", "for", "and",
        "the", "new", "next", "beta", "preview", "classic", "home", "personal", "professional", "enterprise",
        "business", "basic", "standard", "ultimate", "express", "portable", "setup", "installer", "uninstall",
        "package", "engine", "framework", "library", "libraries", "module", "plugin", "addon", "extension",
        "compatibility", "redistributable", "redist", "visual", "community", "open", "source", "project",
        "game", "games", "gaming", "security", "network", "internet", "web", "browser", "mail", "media", "music",
        "video", "photo", "photos", "image", "viewer", "editor", "converter", "downloader", "download", "safe",
        "cleaner", "optimizer", "control", "panel", "settings", "config", "configuration", "data", "files",
        "file", "document", "documents", "office", "pdf", "reader", "notes", "note", "sync", "cloud", "share",
        "sharing", "remote", "server", "host", "device", "devices", "audio", "sound", "voice", "chat",
        "message", "messaging", "camera", "screen", "record", "recorder", "capture", "stream", "streaming",
        "assistant", "search", "store", "marketplace", "hub", "support", "help", "feedback", "insider", "update",
        "updater", "launcher", "start", "menu", "bar", "tray", "widget", "widgets", "theme", "themes", "fonts",
        "font", "language", "languages", "pack", "packs", "bit", "amd", "intel", "nvidia", "realtek",
    };

    private static readonly HashSet<string> SystemFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "microsoft", "windows", "windowsapps", "common files", "package cache", "modifiablewindowsapps",
        "windows defender", "windows nt", "windows mail", "windows media player", "windows photo viewer",
        "windows portable devices", "windows security", "windows sidebar", "windows journal", "windows journal viewer",
        "internet explorer", "reference assemblies", "dotnet", "temp", "packages", "programs", "system",
        "system32", "syswow64", "microsoft.net", "microsoft office", "microsoft update", "msbuild", "msocache",
        "uninstall information", "application data", "connected devices", "desktop", "documents", "downloads",
        "favorites", "links", "music", "pictures", "saved games", "searches", "videos", "templates",
    };

    public List<InstalledApp> ReadApps()
    {
        var apps = new List<InstalledApp>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (hive, hiveName) in new[] { (RegistryHive.LocalMachine, "HKLM"), (RegistryHive.CurrentUser, "HKCU") })
        {
            foreach (var (view, viewName) in new[] { (RegistryView.Registry64, "64"), (RegistryView.Registry32, "32") })
            {
                try
                {
                    using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                    using var uninstall = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
                    if (uninstall is null) continue;

                    foreach (var subName in uninstall.GetSubKeyNames())
                    {
                        try
                        {
                            using var key = uninstall.OpenSubKey(subName);
                            if (key is null) continue;

                            var display = Convert.ToString(key.GetValue("DisplayName"))?.Trim() ?? string.Empty;
                            if (display.Length == 0) continue;

                            if (key.GetValue("SystemComponent") is int system && system == 1) continue;
                            if (!string.IsNullOrWhiteSpace(Convert.ToString(key.GetValue("ParentKeyName")))) continue;
                            var releaseType = Convert.ToString(key.GetValue("ReleaseType")) ?? string.Empty;
                            if (releaseType.Contains("Update", StringComparison.OrdinalIgnoreCase) || releaseType.Contains("Hotfix", StringComparison.OrdinalIgnoreCase)) continue;
                            if (display.StartsWith("Update for", StringComparison.OrdinalIgnoreCase) || display.Contains("Security Update", StringComparison.OrdinalIgnoreCase)) continue;

                            var uninstallString = Convert.ToString(key.GetValue("UninstallString"))?.Trim() ?? string.Empty;
                            if (uninstallString.Length == 0) continue;

                            var publisher = Convert.ToString(key.GetValue("Publisher"))?.Trim() ?? string.Empty;
                            var version = Convert.ToString(key.GetValue("DisplayVersion"))?.Trim() ?? string.Empty;
                            var dedupe = $"{display}|{version}|{publisher}";
                            if (!seen.Add(dedupe)) continue;

                            var sizeKb = ToDouble(key.GetValue("EstimatedSize"));
                            apps.Add(new InstalledApp
                            {
                                DisplayName = display,
                                Publisher = publisher,
                                Version = version,
                                InstallDate = Convert.ToString(key.GetValue("InstallDate"))?.Trim() ?? string.Empty,
                                SizeMb = sizeKb / 1024.0,
                                UninstallString = uninstallString,
                                QuietUninstallString = Convert.ToString(key.GetValue("QuietUninstallString"))?.Trim() ?? string.Empty,
                                InstallLocation = Convert.ToString(key.GetValue("InstallLocation"))?.Trim() ?? string.Empty,
                                RegistryHive = hiveName,
                                RegistryView = viewName,
                                KeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + subName,
                                SubKeyName = subName,
                            });
                        }
                        catch
                        {
                            // One damaged entry must not hide the rest.
                        }
                    }
                }
                catch
                {
                    // A locked hive or view must not stop the list.
                }
            }
        }

        return apps.OrderBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public Task<List<InstalledApp>> ListAsync() => Task.Run(ReadApps);

    public async Task<UninstallOutcome> UninstallAsync(InstalledApp app, IProgress<string>? progress = null)
    {
        progress?.Report($"Starting the uninstaller for {app.DisplayName}…");
        Process? process;
        try
        {
            process = Process.Start(BuildStartInfo(app));
        }
        catch (Exception ex)
        {
            return new UninstallOutcome(-1, true, "Could not start the uninstaller: " + ex.Message, Array.Empty<LeftoverItem>(), false);
        }

        if (process is null)
        {
            return new UninstallOutcome(-1, true, "The uninstaller did not start.", Array.Empty<LeftoverItem>(), false);
        }

        var exitCode = -1;
        try
        {
            await process.WaitForExitAsync().ConfigureAwait(false);
            exitCode = process.ExitCode;
        }
        catch (Exception ex)
        {
            progress?.Report("Lost track of the uninstaller: " + ex.Message);
        }
        finally
        {
            process.Dispose();
        }

        progress?.Report("Waiting for files and registry entries to settle…");
        await Task.Delay(1200).ConfigureAwait(false);

        var stillListed = false;
        try
        {
            var after = await ListAsync().ConfigureAwait(false);
            stillListed = after.Any(a =>
                a.RegistryHive == app.RegistryHive &&
                a.RegistryView == app.RegistryView &&
                a.SubKeyName.Equals(app.SubKeyName, StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
            stillListed = false;
        }

        progress?.Report("Scanning for leftovers…");
        var leftovers = await Task.Run(() => FindLeftovers(app, stillListed)).ConfigureAwait(false);

        var message = stillListed
            ? exitCode == 0
                ? "The uninstaller closed, but the app is still listed. It may need a restart or a second run."
                : $"The uninstaller exited with code {exitCode} and the app is still listed."
            : exitCode == 0
                ? $"{app.DisplayName} was uninstalled."
                : $"{app.DisplayName} was removed (uninstaller exit code {exitCode}).";

        return new UninstallOutcome(exitCode, stillListed, message, leftovers, !stillListed);
    }

    public Task<LeftoverRemovalResult> RemoveLeftoversAsync(IEnumerable<LeftoverItem> items) => Task.Run(() =>
    {
        var removed = 0;
        var errors = new List<string>();
        foreach (var item in items)
        {
            try
            {
                if (item.IsDirectory)
                {
                    if (Directory.Exists(item.Path))
                    {
                        Directory.Delete(item.Path, recursive: true);
                    }
                    removed++;
                }
                else if (item.IsFile)
                {
                    if (File.Exists(item.Path))
                    {
                        File.Delete(item.Path);
                    }
                    removed++;
                }
                else
                {
                    var hive = item.Hive.Equals("HKCU", StringComparison.OrdinalIgnoreCase) ? RegistryHive.CurrentUser : RegistryHive.LocalMachine;
                    var view = item.View == "32" ? RegistryView.Registry32 : RegistryView.Registry64;
                    using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                    baseKey.DeleteSubKeyTree(item.KeyPath, throwOnMissingSubKey: false);
                    removed++;
                }
            }
            catch (Exception ex)
            {
                errors.Add($"{item.Path}: {ex.Message}");
            }
        }
        return new LeftoverRemovalResult(removed, errors);
    });

    // ------------------------------------------------------------------ leftover scan

    public List<LeftoverItem> FindLeftovers(InstalledApp app, bool stillListed)
    {
        var items = new List<LeftoverItem>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var displayTokens = BuildTokens(app.DisplayName);
        var allTokens = displayTokens.Concat(BuildTokens(app.Publisher)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var displayNorm = Normalize(app.DisplayName);

        void Add(LeftoverItem item)
        {
            if (items.Count >= 32) return;
            if (seen.Add(item.Kind + "|" + item.Path + "|" + item.KeyPath)) items.Add(item);
        }

        // 0) The app's own Uninstall entry, when the uninstaller left it behind.
        if (stillListed)
        {
            Add(new LeftoverItem
            {
                Kind = "Uninstall entry",
                Path = $@"{app.RegistryHive}\{app.KeyPath}",
                Detail = $"Leftover uninstall entry ({app.RegistryView}-bit)",
                Hive = app.RegistryHive,
                View = app.RegistryView,
                KeyPath = app.KeyPath,
            });
        }

        // 1) Registry keys under HKCU\Software and HKLM\Software (64-bit and 32-bit).
        foreach (var (hive, hiveName) in new[] { (RegistryHive.CurrentUser, "HKCU"), (RegistryHive.LocalMachine, "HKLM") })
        {
            var views = hive == RegistryHive.CurrentUser
                ? new[] { (RegistryView.Registry64, "64") }
                : new[] { (RegistryView.Registry64, "64"), (RegistryView.Registry32, "32") };

            foreach (var (view, viewName) in views)
            {
                try
                {
                    using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                    using var software = baseKey.OpenSubKey("SOFTWARE");
                    if (software is null) continue;

                    foreach (var top in software.GetSubKeyNames())
                    {
                        if (IsSystemName(top)) continue;
                        if (Matches(top, displayTokens, displayNorm))
                        {
                            Add(new LeftoverItem
                            {
                                Kind = "Registry key",
                                Path = $@"{hiveName}\SOFTWARE\{top} ({viewName}-bit)",
                                Detail = "Software key",
                                Hive = hiveName,
                                View = viewName,
                                KeyPath = @"SOFTWARE\" + top,
                            });
                            continue;
                        }

                        // Second level, for example HKCU\Software\Vendor\AppName.
                        try
                        {
                            using var parent = software.OpenSubKey(top);
                            if (parent is null) continue;
                            foreach (var child in parent.GetSubKeyNames())
                            {
                                if (!Matches(child, allTokens, displayNorm)) continue;
                                Add(new LeftoverItem
                                {
                                    Kind = "Registry key",
                                    Path = $@"{hiveName}\SOFTWARE\{top}\{child} ({viewName}-bit)",
                                    Detail = "Software key",
                                    Hive = hiveName,
                                    View = viewName,
                                    KeyPath = $@"SOFTWARE\{top}\{child}",
                                });
                            }
                        }
                        catch
                        {
                            // Skip keys that cannot be enumerated.
                        }
                    }
                }
                catch
                {
                    // Skip hives that cannot be opened.
                }
            }
        }

        // 2) App Paths entries: HKCU/HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths.
        foreach (var (hive, hiveName) in new[] { (RegistryHive.CurrentUser, "HKCU"), (RegistryHive.LocalMachine, "HKLM") })
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
                using var appPaths = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths");
                if (appPaths is null) continue;
                foreach (var sub in appPaths.GetSubKeyNames())
                {
                    var bare = sub.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? sub[..^4] : sub;
                    if (!Matches(bare, displayTokens, displayNorm)) continue;
                    Add(new LeftoverItem
                    {
                        Kind = "Registry key",
                        Path = $@"{hiveName}\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\{sub}",
                        Detail = "App Paths entry in the registry",
                        Hive = hiveName,
                        View = "64",
                        KeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + sub,
                    });
                }
            }
            catch
            {
                // Skip keys that cannot be opened.
            }
        }

        // 3) Start menu shortcuts that point to the removed program or its publisher.
        var startRoots = new (string Path, string Label)[]
        {
            (Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Start menu (all users)"),
            (Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Start menu"),
        };
        foreach (var (root, label) in startRoots)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
            try
            {
                foreach (var file in Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories))
                {
                    var name = System.IO.Path.GetFileNameWithoutExtension(file);
                    if (!Matches(name, allTokens, displayNorm)) continue;
                    Add(new LeftoverItem
                    {
                        Kind = "Shortcut",
                        Path = file,
                        Detail = $"Shortcut in {label}",
                        IsFile = true,
                    });
                }
            }
            catch
            {
                // Skip shortcuts that cannot be listed.
            }
        }

        // 4) Folders left in the usual install and data locations.
        var roots = new (string Path, string Label)[]
        {
            (Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Program Files"),
            (Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Program Files (x86)"),
            (Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "ProgramData"),
            (Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AppData\\Local"),
            (Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AppData\\Roaming"),
        };

        foreach (var (root, label) in roots)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
            try
            {
                foreach (var dir in Directory.EnumerateDirectories(root))
                {
                    var name = System.IO.Path.GetFileName(dir);
                    if (name.Length == 0 || IsSystemName(name)) continue;
                    if (!Matches(name, displayTokens, displayNorm)) continue;
                    Add(new LeftoverItem
                    {
                        Kind = "Folder",
                        Path = dir,
                        Detail = $"Folder in {label}",
                        IsDirectory = true,
                    });
                }
            }
            catch
            {
                // Skip folders that cannot be listed.
            }
        }

        return items;
    }

    private static ProcessStartInfo BuildStartInfo(InstalledApp app)
    {
        var raw = app.UninstallString;
        if (raw.Contains("msiexec", StringComparison.OrdinalIgnoreCase))
        {
            var match = Regex.Match(raw, @"\{[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\}");
            if (match.Success)
            {
                return new ProcessStartInfo
                {
                    FileName = "msiexec.exe",
                    Arguments = $"/x {match.Value} /passive /norestart",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
            }
        }

        return new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = "/c " + raw,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        };
    }

    private static List<string> BuildTokens(string text)
    {
        var tokens = new List<string>();
        foreach (Match match in Regex.Matches(text ?? string.Empty, @"[A-Za-z0-9]+"))
        {
            var token = match.Value.ToLowerInvariant();
            if (token.Length < 4) continue;
            if (token.All(char.IsDigit)) continue;
            if (StopWords.Contains(token)) continue;
            if (!tokens.Contains(token)) tokens.Add(token);
        }
        return tokens;
    }

    private static string Normalize(string text)
    {
        var chars = (text ?? string.Empty).ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray();
        return new string(chars);
    }

    private static bool Matches(string name, IReadOnlyList<string> tokens, string displayNorm)
    {
        var norm = Normalize(name);
        if (norm.Length < 3) return false;
        if (displayNorm.Length >= 4 && norm == displayNorm) return true;

        foreach (var token in tokens)
        {
            if (token.Length < 4) continue;
            if (norm == token) return true;
            if (norm.StartsWith(token, StringComparison.Ordinal) && (token.Length >= 5 || norm.Length - token.Length <= 3)) return true;
            if (token.Length >= 5 && norm.Contains(token, StringComparison.Ordinal)) return true;
            if (token.StartsWith(norm, StringComparison.Ordinal) && norm.Length >= 5 && token.Length - norm.Length <= 3) return true;
        }
        return false;
    }

    private static bool IsSystemName(string name)
    {
        var lower = name.Trim().ToLowerInvariant();
        if (SystemFolders.Contains(lower)) return true;
        return lower.StartsWith("windows", StringComparison.Ordinal) || lower.StartsWith("microsoft.", StringComparison.Ordinal);
    }

    private static double ToDouble(object? value)
    {
        try
        {
            return value is null ? 0 : Convert.ToDouble(value);
        }
        catch
        {
            return 0;
        }
    }
}
