using AuroraTweaks.Core.Models;
using AuroraTweaks.Core.Providers;

namespace AuroraTweaks.Core.Engine;

/// <summary>
/// Creates real Windows System Restore checkpoints. System Protection is switched on for the
/// system drive when it is off, and the once-a-day creation throttle is lifted for the call,
/// then put back exactly as it was. When Windows still refuses, the session falls back to
/// registry backup folders.
/// </summary>
public class RestorePointService
{
    public const string Description = "Aurora Tweaks";
    public const string DailyLimitMessage = "Daily restore point limit reached — registry backup created instead.";

    private readonly ShellService _shell;
    private readonly BackupService _backups;
    private readonly object _sync = new();
    private RestorePointResult? _sessionOutcome;

    public RestorePointService(ShellService? shell, BackupService backups)
    {
        _shell = shell ?? new ShellService();
        _backups = backups;
    }

    /// <summary>The outcome of the first apply in this session, or null if no apply has happened.</summary>
    public RestorePointResult? SessionOutcome
    {
        get { lock (_sync) return _sessionOutcome; }
    }

    /// <summary>Run once before the first apply in a session.</summary>
    public virtual async Task<RestorePointResult> EnsureSessionAsync(CancellationToken ct = default)
    {
        lock (_sync)
        {
            if (_sessionOutcome is not null) return _sessionOutcome;
        }

        var result = await CreateRestorePointNowAsync(ct).ConfigureAwait(false);
        lock (_sync)
        {
            _sessionOutcome ??= result;
            return _sessionOutcome;
        }
    }

    /// <summary>Attempt a real restore point now. Fall back to a registry backup folder on failure.</summary>
    public virtual async Task<RestorePointResult> CreateRestorePointNowAsync(CancellationToken ct = default)
    {
        var result = OperatingSystem.IsWindows()
            ? await _shell.RunAsync(BuildCheckpointCommand(), 300, ct).ConfigureAwait(false)
            : new ShellResult(-1, "", "System Restore requires Windows.");

        if (result.Success && result.StdOut.Contains("RESTORE_POINT_OK", StringComparison.Ordinal))
        {
            var ok = new RestorePointResult(true, false, "Restore point created: " + Description);
            lock (_sync) _sessionOutcome = ok;
            return ok;
        }

        var dir = _backups.CreateBatchDirectory();
        var raw = string.IsNullOrWhiteSpace(result.StdErr) ? result.Combined : result.StdErr;
        var firstLine = raw.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? string.Empty;
        if (firstLine.Length > 180) firstLine = firstLine[..180] + "…";

        var throttled = raw.Contains("frequency", StringComparison.OrdinalIgnoreCase)
                        || raw.Contains("limit", StringComparison.OrdinalIgnoreCase)
                        || raw.Contains("once per day", StringComparison.OrdinalIgnoreCase)
                        || raw.Contains("24 hour", StringComparison.OrdinalIgnoreCase);
        var message = throttled
            ? DailyLimitMessage
            : string.IsNullOrEmpty(firstLine)
                ? "Restore point failed — registry backup created instead."
                : $"Restore point failed ({firstLine}) — registry backup created instead.";

        var fallback = new RestorePointResult(false, true, message, dir);
        lock (_sync) _sessionOutcome ??= fallback;
        return fallback;
    }

    /// <summary>Clear the once-per-session state. Intended for tests and a new app session.</summary>
    public void ResetSession()
    {
        lock (_sync) _sessionOutcome = null;
    }

    /// <summary>
    /// The PowerShell script that creates the checkpoint. It turns System Protection on for the
    /// system drive when needed, lifts the daily creation throttle for this call, creates the
    /// point, checks that Windows lists it, and restores the throttle setting afterwards.
    /// </summary>
    internal static string BuildCheckpointCommand()
    {
        const string key = @"HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";
        return string.Join("; ",
            "$ErrorActionPreference='Stop'",
            "$ProgressPreference='SilentlyContinue'",
            "$drive = \"$env:SystemDrive\\\"",
            "try { Enable-ComputerRestore -Drive $drive -ErrorAction Stop } catch { }",
            $"$key = '{key}'",
            "$oldFreq = $null; $hadFreq = $false; $changed = $false",
            "try { $p = Get-ItemProperty -Path $key -Name SystemRestorePointCreationFrequency -ErrorAction Stop; $oldFreq = $p.SystemRestorePointCreationFrequency; $hadFreq = $true } catch { }",
            "try { New-ItemProperty -Path $key -Name SystemRestorePointCreationFrequency -Value 0 -PropertyType DWord -Force -ErrorAction Stop | Out-Null; $changed = $true } catch { }",
            "try {",
            "  Checkpoint-Computer -Description '" + Description + "' -RestorePointType 'MODIFY_SETTINGS' -ErrorAction Stop",
            "  $pts = @(Get-ComputerRestorePoint -ErrorAction Stop)",
            "  if ($pts.Count -eq 0) { throw 'Windows did not save a restore point.' }",
            "  $last = $pts | Sort-Object SequenceNumber -Descending | Select-Object -First 1",
            "  Write-Output ('RESTORE_POINT_OK|' + $last.SequenceNumber + '|' + $last.Description)",
            "} finally {",
            "  if ($changed) { try { if ($hadFreq) { New-ItemProperty -Path $key -Name SystemRestorePointCreationFrequency -Value $oldFreq -PropertyType DWord -Force -ErrorAction Stop | Out-Null } else { Remove-ItemProperty -Path $key -Name SystemRestorePointCreationFrequency -ErrorAction Stop } } catch { } }",
            "}");
    }
}
