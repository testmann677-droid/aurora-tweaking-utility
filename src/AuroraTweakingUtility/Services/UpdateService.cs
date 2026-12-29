using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace AuroraTweakingUtility.Services;

/// <summary>A newer release found on GitHub, ready to download and install.</summary>
public sealed record UpdateInfo(
    string Version,
    string Tag,
    string AssetName,
    Uri AssetUrl,
    Uri? ChecksumsUrl,
    string ReleaseUrl);

/// <summary>
/// Checks the public GitHub release feed, downloads the setup that matches this
/// edition and starts it in update mode. All network work is async.
/// </summary>
public static class UpdateService
{
    private const string RepoUrl = "https://github.com/testmann677-droid/aurora-tweaking-utility";
    private const string LatestReleaseApi = "https://api.github.com/repos/testmann677-droid/aurora-tweaking-utility/releases/latest";
    private const string ChecksumsAssetName = "SHA256SUMS.txt";

    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AuroraTweakingUtility",
        "update-settings.txt");

    private static readonly HttpClient ApiClient = CreateApiClient();
    private static readonly HttpClient DownloadClient = CreateDownloadClient();
    private static readonly SemaphoreSlim CheckGate = new(1, 1);

    private static bool _autoLoaded;
    private static bool _autoEnabled = true;

    /// <summary>Latest available update from the last check, when there is one.</summary>
    public static UpdateInfo? AvailableUpdate { get; private set; }

    /// <summary>When the last check finished, or null when no check has run.</summary>
    public static DateTime? LastCheckedUtc { get; private set; }

    /// <summary>Short friendly text for the last failed check, or null on success.</summary>
    public static string? LastError { get; private set; }

    /// <summary>True after the first check finishes, even when the PC is up to date.</summary>
    public static bool HasChecked { get; private set; }

    /// <summary>Raised when a check finishes. May come from a worker thread.</summary>
    public static event Action? Changed;

    private static HttpClient CreateApiClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("AuroraTweaks-Updater/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    private static HttpClient CreateDownloadClient()
    {
        var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("AuroraTweaks-Updater/1.0");
        return client;
    }

    // ------------------------------------------------------------------ auto updater setting

    public static bool IsAutoUpdateEnabled()
    {
        EnsureAutoLoaded();
        return _autoEnabled;
    }

    public static void SetAutoUpdateEnabled(bool enabled)
    {
        EnsureAutoLoaded();
        if (_autoEnabled == enabled)
        {
            return;
        }

        _autoEnabled = enabled;
        try
        {
            var dir = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(SettingsPath, "auto=" + (_autoEnabled ? "true" : "false"));
        }
        catch
        {
            // Best effort; the setting still holds for this session.
        }
    }

    private static void EnsureAutoLoaded()
    {
        if (_autoLoaded)
        {
            return;
        }
        _autoLoaded = true;
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return;
            }
            foreach (var line in File.ReadAllLines(SettingsPath))
            {
                var parts = line.Split('=', 2);
                if (parts.Length != 2 || !parts[0].Trim().Equals("auto", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                var value = parts[1].Trim();
                _autoEnabled = !value.Equals("false", StringComparison.OrdinalIgnoreCase) && value != "0";
            }
        }
        catch
        {
            // Use the default when the file is broken.
        }
    }

    // ------------------------------------------------------------------ check

    /// <summary>
    /// Asks GitHub for the latest release. Returns the newer update, or null when this
    /// copy is current or the release has no setup for this edition.
    /// Throws InvalidOperationException with a short friendly message when the check fails.
    /// </summary>
    public static async Task<UpdateInfo?> CheckForUpdatesAsync(CancellationToken ct = default)
    {
        // Startup auto check and a manual button press never run two checks at once.
        await CheckGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await CheckCoreAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            CheckGate.Release();
        }
    }

    private static async Task<UpdateInfo?> CheckCoreAsync(CancellationToken ct = default)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApi);
            using var response = await ApiClient
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException("Could not check for updates. The update server did not answer.");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
            var root = document.RootElement;

            var tag = root.TryGetProperty("tag_name", out var tagElement)
                ? tagElement.GetString()?.Trim() ?? string.Empty
                : string.Empty;
            var releaseUrl = root.TryGetProperty("html_url", out var urlElement)
                ? urlElement.GetString()?.Trim() ?? string.Empty
                : string.Empty;

            var versionText = NormalizeVersion(tag);
            if (versionText is null || !Version.TryParse(versionText, out var remoteVersion)
                || !Version.TryParse(AppEdition.Version, out var currentVersion))
            {
                throw new InvalidOperationException("Could not check for updates. The update server sent an unexpected answer.");
            }

            if (remoteVersion <= currentVersion)
            {
                RecordSuccess(null);
                return null;
            }

            var wantedAsset = $"AuroraTweaks-{AppEdition.Name}-Setup.exe";
            Uri? assetUri = null;
            Uri? checksumsUri = null;

            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    if (asset.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    var name = asset.TryGetProperty("name", out var nameElement)
                        ? nameElement.GetString()?.Trim() ?? string.Empty
                        : string.Empty;
                    var downloadUrl = asset.TryGetProperty("browser_download_url", out var downloadElement)
                        ? downloadElement.GetString()?.Trim() ?? string.Empty
                        : string.Empty;

                    if (name.Equals(wantedAsset, StringComparison.OrdinalIgnoreCase)
                        && Uri.TryCreate(downloadUrl, UriKind.Absolute, out var parsedAsset))
                    {
                        assetUri = parsedAsset;
                    }
                    else if (name.Equals(ChecksumsAssetName, StringComparison.OrdinalIgnoreCase)
                             && Uri.TryCreate(downloadUrl, UriKind.Absolute, out var parsedChecksums))
                    {
                        checksumsUri = parsedChecksums;
                    }
                }
            }

            // A release without the setup for this edition is not an update we can install.
            if (assetUri is null)
            {
                RecordSuccess(null);
                return null;
            }

            var info = new UpdateInfo(
                versionText,
                tag,
                wantedAsset,
                assetUri,
                checksumsUri,
                string.IsNullOrWhiteSpace(releaseUrl) ? RepoUrl + "/releases/latest" : releaseUrl);
            RecordSuccess(info);
            return info;
        }
        catch (InvalidOperationException ex)
        {
            // Already carries the friendly message. Keep the recorded error state in sync.
            RecordFailure(string.IsNullOrWhiteSpace(ex.Message) ? "Could not check for updates. Try again later." : ex.Message);
            throw;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            var message = "The update check was cancelled.";
            RecordFailure(message);
            throw new InvalidOperationException(message);
        }
        catch (OperationCanceledException)
        {
            var message = "The update check timed out. Try again.";
            RecordFailure(message);
            throw new InvalidOperationException(message);
        }
        catch (HttpRequestException)
        {
            var message = "Could not reach the update server. Check your internet connection.";
            RecordFailure(message);
            throw new InvalidOperationException(message);
        }
        catch (JsonException)
        {
            var message = "Could not check for updates. The update server sent an unexpected answer.";
            RecordFailure(message);
            throw new InvalidOperationException(message);
        }
        catch (Exception)
        {
            var message = "Could not check for updates. Try again later.";
            RecordFailure(message);
            throw new InvalidOperationException(message);
        }
    }

    private static void RecordSuccess(UpdateInfo? info)
    {
        AvailableUpdate = info;
        LastCheckedUtc = DateTime.UtcNow;
        LastError = null;
        HasChecked = true;
        Changed?.Invoke();
    }

    private static void RecordFailure(string message)
    {
        AvailableUpdate = null;
        LastCheckedUtc = DateTime.UtcNow;
        LastError = message;
        HasChecked = true;
        Changed?.Invoke();
    }

    private static string? NormalizeVersion(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return null;
        }

        var text = tag.Trim();
        if (text.StartsWith('v') || text.StartsWith('V'))
        {
            text = text[1..];
        }

        var cut = text.IndexOfAny(['-', '+', ' ']);
        if (cut >= 0)
        {
            text = text[..cut];
        }
        return text.Length == 0 ? null : text;
    }

    // ------------------------------------------------------------------ download

    /// <summary>
    /// Downloads the setup for this edition to a temp folder, checks its SHA-256 when the
    /// release publishes SHA256SUMS.txt and returns the full path of the downloaded file.
    /// </summary>
    public static async Task<string> DownloadUpdateAsync(UpdateInfo update, IProgress<double>? progress, CancellationToken ct = default)
    {
        var folder = Path.Combine(Path.GetTempPath(), "AuroraTweaks-Update");
        var assetName = Path.GetFileName(update.AssetName);
        var finalPath = Path.Combine(folder, assetName);
        var tempPath = finalPath + ".download";

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(10));

        try
        {
            Directory.CreateDirectory(folder);
            progress?.Report(0);

            using (var response = await DownloadClient
                       .GetAsync(update.AssetUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                       .ConfigureAwait(false))
            {
                if (!response.IsSuccessStatusCode)
                {
                    throw new InvalidOperationException("The update download failed. Try again later.");
                }

                var totalBytes = response.Content.Headers.ContentLength ?? -1;
                await using var input = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
                await using var output = new FileStream(
                    tempPath,
                    FileMode.Create,
                    FileAccess.Write,
                    FileShare.None,
                    81920,
                    useAsync: true);

                var buffer = new byte[81920];
                long doneBytes = 0;
                var lastPercent = -1;
                int read;
                while ((read = await input.ReadAsync(buffer.AsMemory(), timeout.Token).ConfigureAwait(false)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read), timeout.Token).ConfigureAwait(false);
                    doneBytes += read;
                    if (totalBytes > 0)
                    {
                        var percent = Math.Clamp(doneBytes * 100.0 / totalBytes, 0, 100);
                        var rounded = (int)Math.Floor(percent);
                        if (rounded != lastPercent)
                        {
                            lastPercent = rounded;
                            progress?.Report(percent);
                        }
                    }
                }
            }

            if (update.ChecksumsUrl is not null)
            {
                await VerifyChecksumAsync(tempPath, assetName, update.ChecksumsUrl, timeout.Token).ConfigureAwait(false);
            }

            File.Move(tempPath, finalPath, overwrite: true);
            progress?.Report(100);
            return finalPath;
        }
        catch (InvalidOperationException)
        {
            DeleteQuietly(tempPath);
            throw;
        }
        catch (OperationCanceledException)
        {
            DeleteQuietly(tempPath);
            if (ct.IsCancellationRequested)
            {
                throw;
            }
            throw new InvalidOperationException("The update download took too long. Try again.");
        }
        catch (HttpRequestException ex)
        {
            DeleteQuietly(tempPath);
            throw new InvalidOperationException("The update download failed. Check your internet connection.", ex);
        }
        catch (IOException ex)
        {
            DeleteQuietly(tempPath);
            throw new InvalidOperationException("The update file could not be saved. Try again.", ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            DeleteQuietly(tempPath);
            throw new InvalidOperationException("The update file could not be saved. Try again.", ex);
        }
    }

    private static async Task VerifyChecksumAsync(string filePath, string assetName, Uri checksumsUrl, CancellationToken ct)
    {
        string text;
        using (var response = await DownloadClient.GetAsync(checksumsUrl, ct).ConfigureAwait(false))
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException("The update file did not pass its safety check.");
            }
            text = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        }

        string? expected = null;
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }
            var parts = line.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                continue;
            }
            var listedName = parts[1].Trim().TrimStart('*').Trim();
            if (listedName.Equals(assetName, StringComparison.OrdinalIgnoreCase))
            {
                expected = parts[0].Trim().ToLowerInvariant();
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(expected))
        {
            throw new InvalidOperationException("The update file did not pass its safety check.");
        }

        string actual;
        await using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true))
        {
            actual = Convert.ToHexString(await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false)).ToLowerInvariant();
        }

        if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The update file did not pass its safety check.");
        }
    }

    private static void DeleteQuietly(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Temporary file cleanup is best effort.
        }
    }

    // ------------------------------------------------------------------ install

    /// <summary>Starts the downloaded setup in update mode. The setup replaces this copy in place.</summary>
    public static void LaunchInstaller(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("The update file was not found.", path);
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = path,
            Arguments = "--update",
            UseShellExecute = true,
        });
    }
}
