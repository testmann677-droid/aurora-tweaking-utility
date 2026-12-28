using System.Globalization;
using System.Text.RegularExpressions;
using AuroraTweaks.Core.Engine;
using AuroraTweaks.Core.Models;
using AuroraTweaks.Core.Providers;
using Microsoft.Win32;

namespace AuroraTweaks.Core.Catalog;

// ---------------------------------------------------------------------------------------------
// Shared helpers for the Rixsm packs. Each tweak records its old values so Revert restores them.
// ---------------------------------------------------------------------------------------------

public enum RixsmValueKind
{
    Dword,
    String,
    ExpandString,
    Binary
}

public sealed record RixsmValue(
    RegistryHive Hive,
    string Path,
    string Name,
    RixsmValueKind Kind,
    int Dword = 0,
    string? Text = null,
    byte[]? Bytes = null);

/// <summary>Base for Rixsm registry and composite tweaks. Writes through the recording helpers.</summary>
public abstract class RixsmTweakBase : BaseOptimization
{
    protected static RixsmValue D(RegistryHive hive, string path, string name, int value) =>
        new(hive, path, name, RixsmValueKind.Dword, Dword: value);

    protected static RixsmValue S(RegistryHive hive, string path, string name, string value) =>
        new(hive, path, name, RixsmValueKind.String, Text: value);

    protected static RixsmValue E(RegistryHive hive, string path, string name, string value) =>
        new(hive, path, name, RixsmValueKind.ExpandString, Text: value);

    protected static RixsmValue B(RegistryHive hive, string path, string name, byte[] value) =>
        new(hive, path, name, RixsmValueKind.Binary, Bytes: value);

    /// <summary>When set, {GPU} in a path is replaced with the active AMD/NVIDIA class instance.</summary>
    protected virtual string? GpuPathVendor => null;

    /// <summary>When set, the tweak only applies to a PC with this graphics vendor.</summary>
    protected virtual string? GpuConditionVendor => null;

    protected virtual IReadOnlyList<RixsmValue> Values => [];

    public override TweakCondition? Condition => GpuConditionVendor is null
        ? null
        : TweakCondition.GpuVendorOnly(GpuConditionVendor, $"Only for {GpuConditionVendor} graphics cards.");

    protected string BuildDetails()
    {
        if (Values.Count == 0)
            return "This tweak runs its own steps on Windows.";
        var lines = new List<string>();
        foreach (var v in Values)
        {
            var hive = v.Hive switch
            {
                RegistryHive.CurrentUser => "HKCU",
                RegistryHive.LocalMachine => "HKLM",
                RegistryHive.Users => "HKU",
                _ => "HKLM"
            };
            var path = v.Path.Replace("{GPU}", @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968...}\<active GPU>");
            var text = v.Kind switch
            {
                RixsmValueKind.Dword => v.Dword.ToString(CultureInfo.InvariantCulture),
                RixsmValueKind.Binary => Convert.ToHexString(v.Bytes ?? []),
                RixsmValueKind.ExpandString => v.Text ?? string.Empty,
                _ => v.Text ?? string.Empty
            };
            lines.Add($@"{hive}\\{path}\\{v.Name} = {text} ({v.Kind})");
        }
        return string.Join("\n", lines);
    }

    private static string ResolvePath(string path, string? gpu) =>
        gpu is null ? path : path.Replace("{GPU}", gpu, StringComparison.OrdinalIgnoreCase);

    private async Task<string?> ResolveGpuAsync(ApplyContext ctx, CancellationToken ct) =>
        GpuPathVendor is null
            ? null
            : await GpuClassPathResolver.ResolveSubKeyAsync(ctx, GpuPathVendor, ct).ConfigureAwait(false);

    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        var gpu = await ResolveGpuAsync(ctx, ct).ConfigureAwait(false);
        foreach (var v in Values)
        {
            var path = ResolvePath(v.Path, gpu);
            switch (v.Kind)
            {
                case RixsmValueKind.Dword:
                    await ctx.SetRegistryDwordAsync(v.Hive, path, v.Name, v.Dword, ct).ConfigureAwait(false);
                    break;
                case RixsmValueKind.String:
                    await ctx.SetRegistryStringAsync(v.Hive, path, v.Name, v.Text ?? string.Empty, ct).ConfigureAwait(false);
                    break;
                case RixsmValueKind.ExpandString:
                    await ctx.SetRegistryExpandStringAsync(v.Hive, path, v.Name, v.Text ?? string.Empty, ct).ConfigureAwait(false);
                    break;
                case RixsmValueKind.Binary:
                    await ctx.SetRegistryBinaryAsync(v.Hive, path, v.Name, v.Bytes ?? [], ct).ConfigureAwait(false);
                    break;
            }
        }
    }

    protected override async Task<TweakState> ReadStateAsync(ApplyContext ctx, CancellationToken ct)
    {
        var hasRecord = await ctx.Runtime.Reverts.ExistsAsync(Id, ct).ConfigureAwait(false);
        if (Values.Count == 0)
        {
            return new TweakState(Id, hasRecord, true, null, hasRecord ? "Applied" : "Not applied");
        }

        var gpu = await ResolveGpuAsync(ctx, ct).ConfigureAwait(false);
        var matches = Values.All(v => Matches(ctx.Registry, v, ResolvePath(v.Path, gpu)));
        var applied = matches && hasRecord;
        var status = applied ? "Applied" : matches ? "Values present (no revert record)" : "Not applied";
        return new TweakState(Id, applied, true, null, status);
    }

    private static bool Matches(RegistryService registry, RixsmValue v, string path)
    {
        var snapshot = registry.GetValue(v.Hive, path, v.Name);
        if (!snapshot.Exists) return false;
        return v.Kind switch
        {
            RixsmValueKind.Dword => RegistryService.TryGetInt(snapshot) == v.Dword,
            RixsmValueKind.String or RixsmValueKind.ExpandString =>
                string.Equals(Convert.ToString(snapshot.Value, CultureInfo.InvariantCulture), v.Text ?? string.Empty, StringComparison.Ordinal),
            RixsmValueKind.Binary when snapshot.Value is byte[] bytes && v.Bytes is not null =>
                bytes.AsSpan().SequenceEqual(v.Bytes),
            _ => false
        };
    }
}

/// <summary>Tolerant service and task helpers: missing items and protected services are skipped.</summary>
internal static class RixsmOps
{
    public static async Task DisableServicesAsync(ApplyContext ctx, IReadOnlyList<string> names, CancellationToken ct)
    {
        if (!ctx.IsWritable || ctx.Recorder is null) return;
        var record = ctx.Record;
        var done = new List<string>();
        foreach (var name in names.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var service = name.Trim();
            if (service.Length == 0) continue;
            try
            {
                var current = await ctx.Services.GetStartupTypeAsync(service, ct).ConfigureAwait(false);
                if (current is null) continue;
                if (current.Value == ServiceStartupType.Disabled)
                {
                    done.Add(service);
                    continue;
                }
                if (record.Steps.Any(s => s.Kind == RevertStepKind.ServiceStartup && string.Equals(s.Target, service, StringComparison.OrdinalIgnoreCase)))
                {
                    done.Add(service);
                    continue;
                }
                var step = new RevertStep
                {
                    Kind = RevertStepKind.ServiceStartup,
                    Target = service,
                    Existed = true,
                    Value = current.Value.ToString(),
                    Notes = "New startup type: Disabled"
                };
                await ctx.Recorder.AddAsync(step, ct).ConfigureAwait(false);
                var ok = await ctx.Services.SetStartupTypeAsync(service, ServiceStartupType.Disabled, ct).ConfigureAwait(false);
                if (ok)
                {
                    done.Add(service);
                }
                else
                {
                    record.Steps.Remove(step);
                    await ctx.Recorder.PersistAsync(ct).ConfigureAwait(false);
                }
            }
            catch
            {
                // Missing or protected service: keep going with the rest.
            }
        }
        await ctx.SetDataAsync("servicesDisabled", string.Join(";", done), ct).ConfigureAwait(false);
    }

    public static async Task DisableTasksAsync(ApplyContext ctx, IReadOnlyList<string> fullNames, CancellationToken ct)
    {
        if (!ctx.IsWritable || ctx.Recorder is null) return;
        var record = ctx.Record;
        var done = new List<string>();
        foreach (var raw in fullNames.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var full = raw.Trim().TrimStart('\\');
            var slash = full.LastIndexOf('\\');
            if (slash <= 0) continue;
            var path = "\\" + full[..slash] + "\\";
            var taskName = full[(slash + 1)..];
            try
            {
                var current = await ctx.Tasks.GetEnabledAsync(path, taskName, ct).ConfigureAwait(false);
                if (current is null) continue;
                if (current.Value == false)
                {
                    done.Add(full);
                    continue;
                }
                if (record.Steps.Any(s => s.Kind == RevertStepKind.ScheduledTask
                    && string.Equals(s.Target, path, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(s.Name, taskName, StringComparison.OrdinalIgnoreCase)))
                {
                    done.Add(full);
                    continue;
                }
                var step = new RevertStep
                {
                    Kind = RevertStepKind.ScheduledTask,
                    Target = path,
                    Name = taskName,
                    Existed = true,
                    Value = "True",
                    Notes = "New state: disabled"
                };
                await ctx.Recorder.AddAsync(step, ct).ConfigureAwait(false);
                var ok = await ctx.Tasks.SetEnabledAsync(path, taskName, false, ct).ConfigureAwait(false);
                if (ok)
                {
                    done.Add(full);
                }
                else
                {
                    record.Steps.Remove(step);
                    await ctx.Recorder.PersistAsync(ct).ConfigureAwait(false);
                }
            }
            catch
            {
                // Missing task or access denied: keep going.
            }
        }
        await ctx.SetDataAsync("tasksDisabled", string.Join(";", done), ct).ConfigureAwait(false);
    }
}


public sealed class RixsmProcessBluetoothTweak : RixsmTweakBase
{
    public override string Key => "rixsm.process-bluetooth";
    public override string Name => "Disable Bluetooth Services";
    public override string ShortDescription => "Stops the Bluetooth support services so they use no memory or CPU in the background.";
    public override string Details => "sc config BTAGService start= disabled\nsc config bthserv start= disabled\nRevert restores each service to its previous startup type.";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["Rixsm", "Services", "Bluetooth", "Processes"];
    public override string? RiskNote => "Bluetooth headsets, controllers, mice and file transfers stop working until you revert.";
    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        await RixsmOps.DisableServicesAsync(ctx, ["BTAGService", "bthserv"], ct).ConfigureAwait(false);
    }
}

public sealed class RixsmProcessStoreTweak : RixsmTweakBase
{
    public override string Key => "rixsm.process-store";
    public override string Name => "Disable Store and Windows Update Services";
    public override string ShortDescription => "Disables the Microsoft Store, Windows Update and delivery optimisation services and their scheduled tasks.";
    public override string Details => "Registry: Services\\{ClipSVC,BITS,InstallService,uhssvc,UsoSvc,DoSvc,wuauserv,WaaSMedicSvc,upfc,ossrs}\\Start = 4 (DWORD)\nWindow Update policies: DeferUpdatePeriod, DeferUpgrade, DeferUpgradePeriod, DisableWindowsUpdateAccess\nScheduled tasks: 11 update tasks disabled\nRevert restores every value, service and task.";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Risky;
    public override IReadOnlyList<string> Tags => ["Rixsm", "Services", "Windows Update", "Store", "Processes"];
    public override string? RiskNote => "Windows Update and Microsoft Store updates stop working, including security updates, and Store apps cannot install until you revert. Restart needed for the service changes to take effect.";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\ClipSVC", "Start", 4),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\BITS", "Start", 4),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\InstallService", "Start", 4),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\uhssvc", "Start", 4),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\UsoSvc", "Start", 4),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\DoSvc", "Start", 4),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\wuauserv", "Start", 4),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\WaaSMedicSvc", "Start", 4),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\upfc", "Start", 4),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\ossrs", "Start", 4),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "DeferUpdatePeriod", 1),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "DeferUpgrade", 1),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "DeferUpgradePeriod", 1),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "DisableWindowsUpdateAccess", 1)
    ];
    private static readonly string[] UpdateTasks =
    [
        "Microsoft\\Windows\\InstallService\\ScanForUpdates",
        "Microsoft\\Windows\\InstallService\\ScanForUpdatesAsUser",
        "Microsoft\\Windows\\InstallService\\SmartRetry",
        "Microsoft\\Windows\\InstallService\\WakeUpAndContinueUpdates",
        "Microsoft\\Windows\\InstallService\\WakeUpAndScanForUpdates",
        "Microsoft\\Windows\\UpdateOrchestrator\\Report policies",
        "Microsoft\\Windows\\UpdateOrchestrator\\Schedule Scan",
        "Microsoft\\Windows\\UpdateOrchestrator\\Schedule Scan Static Task",
        "Microsoft\\Windows\\UpdateOrchestrator\\UpdateModelTask",
        "Microsoft\\Windows\\UpdateOrchestrator\\USO_UxBroker",
        "Microsoft\\Windows\\WaaSMedic\\PerformRemediation",
    ];

    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        await base.ApplyCoreAsync(ctx, ct).ConfigureAwait(false);
        await RixsmOps.DisableTasksAsync(ctx, UpdateTasks, ct).ConfigureAwait(false);
    }
}

public sealed class RixsmProcessPrinterTweak : RixsmTweakBase
{
    public override string Key => "rixsm.process-printer";
    public override string Name => "Disable Printer Services";
    public override string ShortDescription => "Stops the print spooler and print notification services and turns off the printing maintenance tasks.";
    public override string Details => "sc config PrintNotify start= disabled\nsc config Spooler start= disabled\nDisable scheduled tasks: Microsoft\\Windows\\Printing\\EduPrintProv, PrinterCleanupTask\nRevert restores each service and task.";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["Rixsm", "Services", "Printing", "Processes"];
    public override string? RiskNote => "Printing, scanning to PC and virtual PDF printers stop working until you revert.";
    private static readonly string[] PrintingTasks =
    [
        "Microsoft\\Windows\\Printing\\EduPrintProv",
        "Microsoft\\Windows\\Printing\\PrinterCleanupTask",
    ];

    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        await RixsmOps.DisableServicesAsync(ctx, ["PrintNotify", "Spooler"], ct).ConfigureAwait(false);
        await RixsmOps.DisableTasksAsync(ctx, PrintingTasks, ct).ConfigureAwait(false);
    }
}

public sealed class RixsmProcessUselessTweak : RixsmTweakBase
{
    public override string Key => "rixsm.process-useless";
    public override string Name => "Disable Background Services and Tasks";
    public override string ShortDescription => "The big process-lowering pass: disables dozens of unused services and scheduled tasks and turns Game DVR and Game Mode off.";
    public override string Details => "Registry: GameDVR capture values = 0, GameConfigStore GameDVR values, AllowGameDVR = 0, AutoGameModeEnabled = 0\nServices disabled: wlidsvc, DiagTrack, DusmSvc, RetailDemo, Fax, lfsvc, WpcMonSvc, SessionEnv, MicrosoftEdgeElevationService, edgeupdate, edgeupdatem, autotimesvc, CscService, TermService, SensrSvc, shpamsvc, diagnosticshub.standardcollector.service, PhoneSvc, TapiSrv, UevAgentService, WalletService, TokenBroker, WebClient, MixedRealityOpenXRSvc, stisvc, WbioSrvc, Wecsvc, XboxGipSvc, XblAuthManager, XboxNetApiSvc, XblGameSave, SEMgrSvc, BthAvctpSvc, BDESVC, cbdhsvc, CDPSvc, DevQueryBroker, dmwappushservice, TrkWks, dLauncherLoopback, EFS, fdPHost, FDResPub, IKEEXT, WPDBusEnum, PcaSvc, RasMan, SstpSvc, SSDPSRV, SysMain, OneSyncSvc, FontCache, W32Time, tzautoupdate, DsSvc, diagsvc, DialogBlockingService, PimIndexMaintenanceSvc_5f1ad, MessagingService_5f1ad, AppVClient, MsKeyboardFilter, ssh-agent, OneSyncSvc_5f1ad, wercplsupport, WerSvc, WpnUserService_5f1ad, DsmSvc, PimIndexMaintenanceSvc, BcastDVRUserService, xbgm\nScheduled tasks disabled: Microsoft\\Windows\\WindowsUpdate\\Scheduled Start, Microsoft\\Windows\\Application Experience\\Microsoft Compatibility Appraiser, Microsoft\\Windows\\Application Experience\\PcaPatchDbTask, Microsoft\\Windows\\Application Experience\\ProgramDataUpdater, Microsoft\\Windows\\Application Experience\\StartupAppTask, Microsoft\\Windows\\Autochk\\Proxy, Microsoft\\Windows\\Customer Experience Improvement Program\\Consolidator, Microsoft\\Windows\\Customer Experience Improvement Program\\UsbCeip, Microsoft\\Windows\\Defrag\\ScheduledDefrag, Microsoft\\Windows\\Device Information\\Device User, Microsoft\\Windows\\Diagnosis\\RecommendedTroubleshootingScanner, Microsoft\\Windows\\Diagnosis\\Scheduled, Microsoft\\Windows\\DiskCleanup\\SilentCleanup, Microsoft\\Windows\\DiskDiagnostic\\Microsoft-Windows-DiskDiagnosticDataCollector, Microsoft\\Windows\\DiskFootprint\\Diagnostics, Microsoft\\Windows\\DiskFootprint\\StorageSense, Microsoft\\Windows\\DUSM\\dusmtask, Microsoft\\Windows\\EnterpriseMgmt\\MDMMaintenenceTask, Microsoft\\Windows\\Feedback\\Siuf\\DmClient, Microsoft\\Windows\\Feedback\\Siuf\\DmClientOnScenarioDownload, Microsoft\\Windows\\FileHistory\\File History (maintenance mode), Microsoft\\Windows\\Flighting\\FeatureConfig\\ReconcileFeatures, Microsoft\\Windows\\Flighting\\FeatureConfig\\UsageDataFlushing, Microsoft\\Windows\\Flighting\\FeatureConfig\\UsageDataReporting, Microsoft\\Windows\\Flighting\\OneSettings\\RefreshCache, Microsoft\\Windows\\Input\\LocalUserSyncDataAvailable, Microsoft\\Windows\\Input\\MouseSyncDataAvailable, Microsoft\\Windows\\Input\\PenSyncDataAvailable, Microsoft\\Windows\\Input\\TouchpadSyncDataAvailable, Microsoft\\Windows\\International\\Synchronize Language Settings, Microsoft\\Windows\\LanguageComponentsInstaller\\Installation, Microsoft\\Windows\\LanguageComponentsInstaller\\ReconcileLanguageResources, Microsoft\\Windows\\LanguageComponentsInstaller\\Uninstallation, Microsoft\\Windows\\License Manager\\TempSignedLicenseExchange, Microsoft\\Windows\\Management\\Provisioning\\Cellular, Microsoft\\Windows\\Management\\Provisioning\\Logon, Microsoft\\Windows\\Maintenance\\WinSAT, Microsoft\\Windows\\Maps\\MapsToastTask, Microsoft\\Windows\\Maps\\MapsUpdateTask, Microsoft\\Windows\\Mobile Broadband Accounts\\MNO Metadata Parser, Microsoft\\Windows\\MUI\\LPRemove, Microsoft\\Windows\\NetTrace\\GatherNetworkInfo, Microsoft\\Windows\\PI\\Sqm-Tasks, Microsoft\\Windows\\Power Efficiency Diagnostics\\AnalyzeSystem, Microsoft\\Windows\\PushToInstall\\Registration, Microsoft\\Windows\\Ras\\MobilityManager, Microsoft\\Windows\\RecoveryEnvironment\\VerifyWinRE, Microsoft\\Windows\\RemoteAssistance\\RemoteAssistanceTask, Microsoft\\Windows\\RetailDemo\\CleanupOfflineContent, Microsoft\\Windows\\Servicing\\StartComponentCleanup, Microsoft\\Windows\\SettingSync\\NetworkStateChangeTask, Microsoft\\Windows\\Setup\\SetupCleanupTask, Microsoft\\Windows\\Setup\\SnapshotCleanupTask, Microsoft\\Windows\\SpacePort\\SpaceAgentTask, Microsoft\\Windows\\SpacePort\\SpaceManagerTask, Microsoft\\Windows\\Speech\\SpeechModelDownloadTask, Microsoft\\Windows\\Storage Tiers Management\\Storage Tiers Management Initialization, Microsoft\\Windows\\Sysmain\\ResPriStaticDbSync, Microsoft\\Windows\\Sysmain\\WsSwapAssessmentTask, Microsoft\\Windows\\Task Manager\\Interactive, Microsoft\\Windows\\Time Synchronization\\ForceSynchronizeTime, Microsoft\\Windows\\Time Synchronization\\SynchronizeTime, Microsoft\\Windows\\Time Zone\\SynchronizeTimeZone, Microsoft\\Windows\\TPM\\Tpm-HASCertRetr, Microsoft\\Windows\\TPM\\Tpm-Maintenance, Microsoft\\Windows\\UPnP\\UPnPHostConfig, Microsoft\\Windows\\User Profile Service\\HiveUploadTask, Microsoft\\Windows\\WDI\\ResolutionHost, Microsoft\\Windows\\Windows Filtering Platform\\BfeOnServiceStartTypeChange, Microsoft\\Windows\\WOF\\WIM-Hash-Management, Microsoft\\Windows\\WOF\\WIM-Hash-Validation, Microsoft\\Windows\\Work Folders\\Work Folders Logon Synchronization, Microsoft\\Windows\\Work Folders\\Work Folders Maintenance Work, Microsoft\\Windows\\Workplace Join\\Automatic-Device-Join, Microsoft\\Windows\\WwanSvc\\NotificationTask, Microsoft\\Windows\\WwanSvc\\OobeDiscovery, Microsoft\\XblGameSave\\XblGameSaveTask\nRevert restores every value, service and task.";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Risky;
    public override IReadOnlyList<string> Tags => ["Rixsm", "Services", "Scheduled Tasks", "Processes", "Gaming"];
    public override string? RiskNote => "This disables many Windows services and tasks: Xbox sign-in and Game Pass apps, Windows Hello, typing insights, network detection, time sync, sync with Microsoft accounts, diagnostics and more will stop. It also turns Game DVR and Game Mode off. Review the list in Details and revert if something you use breaks.";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0),
        D(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AudioCaptureEnabled", 0),
        D(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "CursorCaptureEnabled", 0),
        D(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "MicrophoneCaptureEnabled", 0),
        D(RegistryHive.CurrentUser, @"System\GameConfigStore", "GameDVR_FSEBehavior", 2),
        D(RegistryHive.CurrentUser, @"System\GameConfigStore", "GameDVR_HonorUserFSEBehaviorMode", 2),
        D(RegistryHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", 0),
        D(RegistryHive.LocalMachine, @"Software\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", 0),
        D(RegistryHive.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 0)
    ];
    private static readonly string[] Services =
    [
        "wlidsvc",
        "DiagTrack",
        "DusmSvc",
        "RetailDemo",
        "Fax",
        "lfsvc",
        "WpcMonSvc",
        "SessionEnv",
        "MicrosoftEdgeElevationService",
        "edgeupdate",
        "edgeupdatem",
        "autotimesvc",
        "CscService",
        "TermService",
        "SensrSvc",
        "shpamsvc",
        "diagnosticshub.standardcollector.service",
        "PhoneSvc",
        "TapiSrv",
        "UevAgentService",
        "WalletService",
        "TokenBroker",
        "WebClient",
        "MixedRealityOpenXRSvc",
        "stisvc",
        "WbioSrvc",
        "Wecsvc",
        "XboxGipSvc",
        "XblAuthManager",
        "XboxNetApiSvc",
        "XblGameSave",
        "SEMgrSvc",
        "BthAvctpSvc",
        "BDESVC",
        "cbdhsvc",
        "CDPSvc",
        "DevQueryBroker",
        "dmwappushservice",
        "TrkWks",
        "dLauncherLoopback",
        "EFS",
        "fdPHost",
        "FDResPub",
        "IKEEXT",
        "WPDBusEnum",
        "PcaSvc",
        "RasMan",
        "SstpSvc",
        "SSDPSRV",
        "SysMain",
        "OneSyncSvc",
        "FontCache",
        "W32Time",
        "tzautoupdate",
        "DsSvc",
        "diagsvc",
        "DialogBlockingService",
        "PimIndexMaintenanceSvc_5f1ad",
        "MessagingService_5f1ad",
        "AppVClient",
        "MsKeyboardFilter",
        "ssh-agent",
        "OneSyncSvc_5f1ad",
        "wercplsupport",
        "WerSvc",
        "WpnUserService_5f1ad",
        "DsmSvc",
        "PimIndexMaintenanceSvc",
        "BcastDVRUserService",
        "xbgm",
    ];

    private static readonly string[] Tasks =
    [
        "Microsoft\\Windows\\WindowsUpdate\\Scheduled Start",
        "Microsoft\\Windows\\Application Experience\\Microsoft Compatibility Appraiser",
        "Microsoft\\Windows\\Application Experience\\PcaPatchDbTask",
        "Microsoft\\Windows\\Application Experience\\ProgramDataUpdater",
        "Microsoft\\Windows\\Application Experience\\StartupAppTask",
        "Microsoft\\Windows\\Autochk\\Proxy",
        "Microsoft\\Windows\\Customer Experience Improvement Program\\Consolidator",
        "Microsoft\\Windows\\Customer Experience Improvement Program\\UsbCeip",
        "Microsoft\\Windows\\Defrag\\ScheduledDefrag",
        "Microsoft\\Windows\\Device Information\\Device User",
        "Microsoft\\Windows\\Diagnosis\\RecommendedTroubleshootingScanner",
        "Microsoft\\Windows\\Diagnosis\\Scheduled",
        "Microsoft\\Windows\\DiskCleanup\\SilentCleanup",
        "Microsoft\\Windows\\DiskDiagnostic\\Microsoft-Windows-DiskDiagnosticDataCollector",
        "Microsoft\\Windows\\DiskFootprint\\Diagnostics",
        "Microsoft\\Windows\\DiskFootprint\\StorageSense",
        "Microsoft\\Windows\\DUSM\\dusmtask",
        "Microsoft\\Windows\\EnterpriseMgmt\\MDMMaintenenceTask",
        "Microsoft\\Windows\\Feedback\\Siuf\\DmClient",
        "Microsoft\\Windows\\Feedback\\Siuf\\DmClientOnScenarioDownload",
        "Microsoft\\Windows\\FileHistory\\File History (maintenance mode)",
        "Microsoft\\Windows\\Flighting\\FeatureConfig\\ReconcileFeatures",
        "Microsoft\\Windows\\Flighting\\FeatureConfig\\UsageDataFlushing",
        "Microsoft\\Windows\\Flighting\\FeatureConfig\\UsageDataReporting",
        "Microsoft\\Windows\\Flighting\\OneSettings\\RefreshCache",
        "Microsoft\\Windows\\Input\\LocalUserSyncDataAvailable",
        "Microsoft\\Windows\\Input\\MouseSyncDataAvailable",
        "Microsoft\\Windows\\Input\\PenSyncDataAvailable",
        "Microsoft\\Windows\\Input\\TouchpadSyncDataAvailable",
        "Microsoft\\Windows\\International\\Synchronize Language Settings",
        "Microsoft\\Windows\\LanguageComponentsInstaller\\Installation",
        "Microsoft\\Windows\\LanguageComponentsInstaller\\ReconcileLanguageResources",
        "Microsoft\\Windows\\LanguageComponentsInstaller\\Uninstallation",
        "Microsoft\\Windows\\License Manager\\TempSignedLicenseExchange",
        "Microsoft\\Windows\\Management\\Provisioning\\Cellular",
        "Microsoft\\Windows\\Management\\Provisioning\\Logon",
        "Microsoft\\Windows\\Maintenance\\WinSAT",
        "Microsoft\\Windows\\Maps\\MapsToastTask",
        "Microsoft\\Windows\\Maps\\MapsUpdateTask",
        "Microsoft\\Windows\\Mobile Broadband Accounts\\MNO Metadata Parser",
        "Microsoft\\Windows\\MUI\\LPRemove",
        "Microsoft\\Windows\\NetTrace\\GatherNetworkInfo",
        "Microsoft\\Windows\\PI\\Sqm-Tasks",
        "Microsoft\\Windows\\Power Efficiency Diagnostics\\AnalyzeSystem",
        "Microsoft\\Windows\\PushToInstall\\Registration",
        "Microsoft\\Windows\\Ras\\MobilityManager",
        "Microsoft\\Windows\\RecoveryEnvironment\\VerifyWinRE",
        "Microsoft\\Windows\\RemoteAssistance\\RemoteAssistanceTask",
        "Microsoft\\Windows\\RetailDemo\\CleanupOfflineContent",
        "Microsoft\\Windows\\Servicing\\StartComponentCleanup",
        "Microsoft\\Windows\\SettingSync\\NetworkStateChangeTask",
        "Microsoft\\Windows\\Setup\\SetupCleanupTask",
        "Microsoft\\Windows\\Setup\\SnapshotCleanupTask",
        "Microsoft\\Windows\\SpacePort\\SpaceAgentTask",
        "Microsoft\\Windows\\SpacePort\\SpaceManagerTask",
        "Microsoft\\Windows\\Speech\\SpeechModelDownloadTask",
        "Microsoft\\Windows\\Storage Tiers Management\\Storage Tiers Management Initialization",
        "Microsoft\\Windows\\Sysmain\\ResPriStaticDbSync",
        "Microsoft\\Windows\\Sysmain\\WsSwapAssessmentTask",
        "Microsoft\\Windows\\Task Manager\\Interactive",
        "Microsoft\\Windows\\Time Synchronization\\ForceSynchronizeTime",
        "Microsoft\\Windows\\Time Synchronization\\SynchronizeTime",
        "Microsoft\\Windows\\Time Zone\\SynchronizeTimeZone",
        "Microsoft\\Windows\\TPM\\Tpm-HASCertRetr",
        "Microsoft\\Windows\\TPM\\Tpm-Maintenance",
        "Microsoft\\Windows\\UPnP\\UPnPHostConfig",
        "Microsoft\\Windows\\User Profile Service\\HiveUploadTask",
        "Microsoft\\Windows\\WDI\\ResolutionHost",
        "Microsoft\\Windows\\Windows Filtering Platform\\BfeOnServiceStartTypeChange",
        "Microsoft\\Windows\\WOF\\WIM-Hash-Management",
        "Microsoft\\Windows\\WOF\\WIM-Hash-Validation",
        "Microsoft\\Windows\\Work Folders\\Work Folders Logon Synchronization",
        "Microsoft\\Windows\\Work Folders\\Work Folders Maintenance Work",
        "Microsoft\\Windows\\Workplace Join\\Automatic-Device-Join",
        "Microsoft\\Windows\\WwanSvc\\NotificationTask",
        "Microsoft\\Windows\\WwanSvc\\OobeDiscovery",
        "Microsoft\\XblGameSave\\XblGameSaveTask",
    ];

    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        await base.ApplyCoreAsync(ctx, ct).ConfigureAwait(false);
        await RixsmOps.DisableServicesAsync(ctx, Services, ct).ConfigureAwait(false);
        await RixsmOps.DisableTasksAsync(ctx, Tasks, ct).ConfigureAwait(false);
    }
}

public sealed class RixsmMouseExtrasTweak : RixsmTweakBase
{
    public override string Key => "rixsm.mouse-extras";
    public override string Name => "Mouse and Input Response Pack";
    public override string ShortDescription => "The full mouse panel extras list: pointer curves, acceleration off, hover, double-click, cursor magnetism and mouse class thread priority.";
    public override string Details => BuildDetails();
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["Rixsm", "Mouse", "Input", "Gaming"];
    public override string? RiskNote => "Turns mouse acceleration off and changes pointer speed, hover, double-click timing and cursor magnetism. Mouse feel changes at once. Log off or restart to be sure every value is loaded.";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.Users, @".DEFAULT\Control Panel\Desktop", "ForegroundLockTimeout", 0),
        S(RegistryHive.Users, @".DEFAULT\Control Panel\Desktop", "MenuShowDelay", "0"),
        D(RegistryHive.Users, @".DEFAULT\Control Panel\Desktop", "MouseWheelRouting", 0),
        S(RegistryHive.Users, @".DEFAULT\Control Panel\Mouse", "Beep", "No"),
        S(RegistryHive.Users, @".DEFAULT\Control Panel\Mouse", "ExtendedSounds", "No"),
        S(RegistryHive.Users, @".DEFAULT\Control Panel\Sound", "Beep", "no"),
        S(RegistryHive.Users, @".DEFAULT\Control Panel\Sound", "ExtendedSounds", "no"),
        D(RegistryHive.CurrentUser, @"Control Panel\Mouse", "ActiveWindowTracking", 0),
        S(RegistryHive.CurrentUser, @"Control Panel\Mouse", "Beep", "No"),
        S(RegistryHive.CurrentUser, @"Control Panel\Mouse", "DoubleClickHeight", "4"),
        S(RegistryHive.CurrentUser, @"Control Panel\Mouse", "DoubleClickSpeed", "500"),
        S(RegistryHive.CurrentUser, @"Control Panel\Mouse", "DoubleClickWidth", "4"),
        S(RegistryHive.CurrentUser, @"Control Panel\Mouse", "ExtendedSounds", "No"),
        S(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseHoverHeight", "4"),
        S(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseHoverWidth", "4"),
        S(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseSensitivity", "10"),
        S(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseSpeed", "0"),
        S(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseThreshold1", "0"),
        S(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseThreshold2", "0"),
        S(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseTrails", "0"),
        B(RegistryHive.CurrentUser, @"Control Panel\Mouse", "SmoothMouseXCurve", [0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xC0, 0xCC, 0x0C, 0x00, 0x00, 0x00, 0x00, 0x00, 0x80, 0x99, 0x19, 0x00, 0x00, 0x00, 0x00, 0x00, 0x40, 0x66, 0x26, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x33, 0x33, 0x00, 0x00, 0x00, 0x00, 0x00]),
        B(RegistryHive.CurrentUser, @"Control Panel\Mouse", "SmoothMouseYCurve", [0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x38, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x70, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xA8, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xE0, 0x00, 0x00, 0x00, 0x00, 0x00]),
        S(RegistryHive.CurrentUser, @"Control Panel\Mouse", "SnapToDefaultButton", "0"),
        S(RegistryHive.CurrentUser, @"Control Panel\Mouse", "SwapMouseButtons", "0"),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Input\Settings\ControllerProcessor\CursorSpeed", "CursorSensitivity", 10000),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Input\Settings\ControllerProcessor\CursorSpeed", "CursorUpdateInterval", 1),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Input\Settings\ControllerProcessor\CursorSpeed", "IRRemoteNavigationDelta", 1),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Input\Settings\ControllerProcessor\CursorMagnetism", "AttractionRectInsetInDIPS", 5),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Input\Settings\ControllerProcessor\CursorMagnetism", "DistanceThresholdInDIPS", 40),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Input\Settings\ControllerProcessor\CursorMagnetism", "MagnetismDelayInMilliseconds", 50),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Input\Settings\ControllerProcessor\CursorMagnetism", "MagnetismUpdateIntervalInMilliseconds", 16),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Input\Settings\ControllerProcessor\CursorMagnetism", "VelocityInDIPSPerSecond", 360),
        S(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseHoverTime", "8"),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\mouclass\Parameters", "ThreadPriority", 31)
    ];
}

public sealed class RixsmInputQueueTweak : RixsmTweakBase
{
    public override string Key => "rixsm.input-queue";
    public override string Name => "Increase Mouse and Keyboard Data Queue";
    public override string ShortDescription => "Sets the mouse and keyboard queue size to 20 so quick input bursts are not dropped.";
    public override string Details => "HKLM\\SYSTEM\\CurrentControlSet\\Services\\mouclass\\Parameters\\MouseDataQueueSize = 20 (DWORD)\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\kbdclass\\Parameters\\KeyboardDataQueueSize = 20 (DWORD)\nRevert restores the previous sizes. Restart to apply.";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["Rixsm", "Mouse", "Keyboard", "Input", "Gaming"];
    public override string? RiskNote => "This is the value from the mouse guide option 14 (queue 20). Restart Windows to apply the new queue size.";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\mouclass\Parameters", "MouseDataQueueSize", 20),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\kbdclass\Parameters", "KeyboardDataQueueSize", 20)
    ];
}

public sealed class RixsmNetAfdTweak : RixsmTweakBase
{
    public override string Key => "rixsm.net-afd";
    public override string Name => "AFD Network Buffer Tuning";
    public override string ShortDescription => "Tunes the Ancillary Function Driver receive and send windows, fast-copy thresholds and buffering values.";
    public override string Details => BuildDetails();
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["Rixsm", "Network", "Latency"];
    public override string? RiskNote => "Changes the Windows socket buffer defaults. Revert if downloads or games show packet loss or lower throughput.";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\AFD\Parameters", "DefaultReceiveWindow", 16384),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\AFD\Parameters", "DefaultSendWindow", 16384),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\AFD\Parameters", "FastCopyReceiveThreshold", 16384),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\AFD\Parameters", "FastSendDatagramThreshold", 16384),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\AFD\Parameters", "DynamicSendBufferDisable", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\AFD\Parameters", "IgnorePushBitOnReceives", 1),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\AFD\Parameters", "NonBlockingSendSpecialBuffering", 1),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\AFD\Parameters", "DisableRawSecurity", 1)
    ];
}

public sealed class RixsmNetUnlimitedTweak : RixsmTweakBase
{
    public override string Key => "rixsm.net-unlimited";
    public override string Name => "Disable Network Throttling Rule";
    public override string ShortDescription => "Disables TCP heuristics and adds the StopThrottling firewall rule that blocks two remote address ranges.";
    public override string Details => "netsh interface tcp set heuristics disabled\nnetsh advfirewall firewall add rule name=\"StopThrottling\" dir=in action=block remoteip=173.194.55.0/24,206.111.0.0/16 enable=yes\nRevert restores the previous heuristics setting and removes the firewall rule if Aurora added it.";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Risky;
    public override IReadOnlyList<string> Tags => ["Rixsm", "Network", "Firewall", "Latency"];
    public override string? RiskNote => "The firewall rule blocks inbound traffic from 173.194.55.0/24 and 206.111.0.0/16. Some Google or third-party services in those ranges may stop working. The original script also downloads MSI Utility; Aurora does not download or run it.";
    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        var heur = await ctx.Shell.RunAsync("netsh interface tcp show heuristics", 20, ct).ConfigureAwait(false);
        var text = heur.Success ? (heur.Combined ?? string.Empty) : string.Empty;
        var wasEnabled = Regex.IsMatch(text, @"\benabled\b", RegexOptions.IgnoreCase)
            && !Regex.IsMatch(text, @"\bdisabled\b", RegexOptions.IgnoreCase);
        var undoHeur = wasEnabled ? "netsh interface tcp set heuristics enabled" : "netsh interface tcp set heuristics disabled";
        await ctx.RunShellWithUndoAsync("netsh interface tcp set heuristics disabled", undoHeur, 30, ct).ConfigureAwait(false);

        var check = await ctx.Shell.RunAsync(
            "$r = Get-NetFirewallRule -DisplayName 'StopThrottling' -ErrorAction SilentlyContinue; if ($r) { exit 0 } else { exit 1 }",
            20, ct).ConfigureAwait(false);
        if (!check.Success)
        {
            await ctx.RunShellWithUndoAsync(
                "netsh advfirewall firewall add rule name=\"StopThrottling\" dir=in action=block remoteip=173.194.55.0/24,206.111.0.0/16 enable=yes",
                "Remove-NetFirewallRule -DisplayName 'StopThrottling' -ErrorAction SilentlyContinue; exit 0",
                30, ct).ConfigureAwait(false);
        }
        await ctx.SetDataAsync("ruleExisted", check.Success ? "true" : "false", ct).ConfigureAwait(false);
    }
}

public sealed class RixsmWinTelemetryTweak : RixsmTweakBase
{
    public override string Key => "rixsm.win-telemetry";
    public override string Name => "Disable Telemetry and Background Tracking";
    public override string ShortDescription => "The full privacy pass: telemetry, error reporting, activity history, tailored experiences, location and app diagnostics denied, plus visual and background settings.";
    public override string Details => BuildDetails();
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Risky;
    public override IReadOnlyList<string> Tags => ["Rixsm", "Privacy", "Telemetry", "Background Apps", "Visuals"];
    public override string? RiskNote => "Also turns off automatic Windows Update, Edge and Chrome background update services, maintenance, sync suggestions, automatic app installs and start-up sound. Revert restores every value.";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting", "Disabled", 1),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting", "DoReport", 0),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting", "LoggingDisabled", 1),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\PCHealth\ErrorReporting", "DoReport", 0),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\Windows Error Reporting", "Disabled", 1),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\FTH", "Enabled", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\MicrosoftEdgeElevationService", "Start", 4),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\edgeupdate", "Start", 4),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\edgeupdatem", "Start", 4),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Google\Chrome", "StartupBoostEnabled", 0),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Google\Chrome", "BackgroundModeEnabled", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\GoogleChromeElevationService", "Start", 4),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\gupdate", "Start", 4),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\gupdatem", "Start", 4),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\DWM", "UseDpiScaling", 0),
        D(RegistryHive.CurrentUser, @"Software\Microsoft\Multimedia\Audio", "User DuckingPreference", 3),
        D(RegistryHive.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\BootAnimation", "DisableStartupSound", 1),
        S(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseSpeed", "0"),
        S(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseThreshold1", "0"),
        S(RegistryHive.CurrentUser, @"Control Panel\Mouse", "MouseThreshold2", "0"),
        S(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "ctfmon", "C:\\Windows\\System32\\ctfmon.exe"),
        D(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\VideoSettings", "VideoQualityOnBattery", 1),
        D(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", 3),
        S(RegistryHive.CurrentUser, @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "0"),
        D(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", 0),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\DWM", "EnableAeroPeek", 0),
        D(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\DWM", "AlwaysHibernateThumbnails", 0),
        D(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "IconsOnly", 0),
        D(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ListviewShadow", 0),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 0),
        D(RegistryHive.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Policies\DataCollection", "AllowTelemetry", 0),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowDeviceNameInTelemetry", 0),
        D(RegistryHive.LocalMachine, @"Software\Policies\Microsoft\Windows\safer\codeidentifiers", "authenticodeenabled", 0),
        D(RegistryHive.LocalMachine, @"Software\Policies\Microsoft\Windows\Windows Error Reporting", "DontSendAdditionalData", 1),
        D(RegistryHive.LocalMachine, @"Software\Wow6432Node\Microsoft\Windows\CurrentVersion\Policies\DataCollection", "AllowTelemetry", 0),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 0),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Personalization\Settings", "AcceptedPrivacyPolicy", 0),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 1),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\InputPersonalization\TrainedDataStore", "HarvestContacts", 0),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Diagnostics\DiagTrack", "ShowedToastAtLevel", 1),
        D(RegistryHive.Users, @"S-1-5-20\Software\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Settings", "DownloadMode", 0),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0),
        D(RegistryHive.CurrentUser, @"Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", 1),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching", "SearchOrderConfig", 0),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Device Metadata", "PreventDeviceMetadataFromNetwork", 1),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoUpdate", 1),
        S(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location", "Value", "Deny"),
        S(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\appDiagnostics", "Value", "Deny"),
        S(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\userAccountInformation", "Value", "Deny"),
        D(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SilentInstalledAppsEnabled", 0),
        D(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SystemPaneSuggestionsEnabled", 0),
        D(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SoftLandingEnabled", 0),
        D(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "RotatingLockScreenEnabled", 0),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities", 0),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\System", "UploadUserActivities", 0),
        D(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1),
        D(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Search", "BackgroundAppGlobalToggle", 0),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\Maintenance", "MaintenanceDisabled", 1),
        D(RegistryHive.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Config", "DownloadMode", 0)
    ];
}

public sealed class RixsmWinSettingsTweak : RixsmTweakBase
{
    public override string Key => "rixsm.win-settings";
    public override string Name => "Windows Privacy and Response Settings";
    public override string ShortDescription => "Turns off remote assistance, Edge startup boost and background mode, search history, sync, Task View button and tunes SMB server and font settings.";
    public override string Details => BuildDetails();
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["Rixsm", "Windows", "Privacy", "Explorer"];
    public override string? RiskNote => "Disables Settings sync across PCs and hides the Task View button. Changes SMB server sharing behaviour (oplock and IRP settings), which can slow file shares on some setups.";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp", 0),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", 0),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDeviceSearchHistoryEnabled", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\services\LanmanServer\Parameters", "autodisconnect", -1),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\services\LanmanServer\Parameters", "Size", 3),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\services\LanmanServer\Parameters", "EnableOplocks", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\services\LanmanServer\Parameters", "IRPStackSize", 32),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\services\LanmanServer\Parameters", "SharingViolationDelay", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\services\LanmanServer\Parameters", "SharingViolationRetries", 0),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "NoLazyMode", 1),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "AlwaysOn", 1),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338393Enabled", 0),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-353694Enabled", 0),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-353696Enabled", 0),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\SettingSync\Groups\Personalization", "Enabled", 0),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\SettingSync\Groups\BrowserSettings", "Enabled", 0),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\SettingSync\Groups\Credentials", "Enabled", 0),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\SettingSync\Groups\Accessibility", "Enabled", 0),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\SettingSync\Groups\Windows", "Enabled", 0),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\SettingSync", "SyncPolicy", 5),
        S(RegistryHive.CurrentUser, @"Control Panel\Desktop", "FontSmoothing", "2"),
        D(RegistryHive.CurrentUser, @"Control Panel\Desktop", "FontSmoothingType", 2),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\MultitaskingView\AllUpView", "AllUpView", 0),
        D(RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\MultitaskingView\AllUpView", "Remove TaskView", 1)
    ];
}

public sealed class RixsmWinIoTweak : RixsmTweakBase
{
    public override string Key => "rixsm.win-io";
    public override string Name => "Kernel IO and Boost Decay Tuning";
    public override string ShortDescription => "Raises the passive real-time worker priority and stops foreground boost decay in the kernel.";
    public override string Details => BuildDetails();
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["Rixsm", "Windows", "Kernel", "Latency"];
    public override string? RiskNote => "Low-level kernel scheduler values. Revert if a game or app stutters after the change.";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Session Manager\I/O System", "PassiveIntRealTimeWorkerPriority", 18),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\KernelVelocity", "DisableFGBoostDecay", 1)
    ];
}

public sealed class RixsmWinKillTimeTweak : RixsmTweakBase
{
    public override string Key => "rixsm.win-kill-time";
    public override string Name => "Fast App Shutdown and Menu Delay";
    public override string ShortDescription => "Shortens app hang and kill timeouts, menu delay and low-level hook timeout so closing apps and menus feels quicker.";
    public override string Details => BuildDetails();
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["Rixsm", "Windows", "Response", "Shutdown"];
    public override string? RiskNote => "Windows ends hung apps faster and may close apps that are still saving work when you shut down. Save before you shut down.";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        S(RegistryHive.CurrentUser, @"Control Panel\Desktop", "AutoEndTasks", "1"),
        S(RegistryHive.CurrentUser, @"Control Panel\Desktop", "HungAppTimeout", "1000"),
        S(RegistryHive.CurrentUser, @"Control Panel\Desktop", "WaitToKillAppTimeout", "2000"),
        S(RegistryHive.CurrentUser, @"Control Panel\Desktop", "LowLevelHooksTimeout", "1000"),
        S(RegistryHive.CurrentUser, @"Control Panel\Desktop", "MenuShowDelay", "0"),
        S(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control", "WaitToKillServiceTimeout", "2000")
    ];
}

public sealed class RixsmCpuTweaksTweak : RixsmTweakBase
{
    public override string Key => "rixsm.cpu-tweaks";
    public override string Name => "CPU Power and C-State Pack";
    public override string ShortDescription => "The full CPU pack: disables C-states and idle states, forces high performance power values, unparks cores and turns power throttling off.";
    public override string Details => BuildDetails();
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Risky;
    public override IReadOnlyList<string> Tags => ["Rixsm", "CPU", "Power", "Gaming", "Latency"];
    public override string? RiskNote => "Stops the CPU from entering low-power states and changes global power policy values. Idle temperatures, fan noise and power use rise sharply, laptops drain faster on battery, and some systems become unstable. Restart needed.";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\PowerSettings\54533251-82be-4824-96c1-47b60b740d00\943c8cb6-6f93-4227-ad87-e9a3feec08d1", "Attributes", 2),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\PowerSettings\2a737441-1930-4402-8d77-b2bebba308a3\d4e98f31-5ffe-4ce1-be31-1b38b384c009\DefaultPowerSchemeValues\381b4222-f694-41f0-9685-ff5bb260df2e", "ACSettingIndex", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\PowerSettings\2a737441-1930-4402-8d77-b2bebba308a3\d4e98f31-5ffe-4ce1-be31-1b38b384c009\DefaultPowerSchemeValues\381b4222-f694-41f0-9685-ff5bb260df2e", "DCSettingIndex", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\PowerSettings\2a737441-1930-4402-8d77-b2bebba308a3\d4e98f31-5ffe-4ce1-be31-1b38b384c009\DefaultPowerSchemeValues\8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", "ACSettingIndex", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\PowerSettings\54533251-82be-4824-96c1-47b60b740d00\3b04d4fd-1cc7-4f23-ab1c-d1337819c4bb\DefaultPowerSchemeValues\381b4222-f694-41f0-9685-ff5bb260df2e", "ACSettingIndex", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\PowerSettings\54533251-82be-4824-96c1-47b60b740d00\3b04d4fd-1cc7-4f23-ab1c-d1337819c4bb\DefaultPowerSchemeValues\381b4222-f694-41f0-9685-ff5bb260df2e", "DCSettingIndex", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\PowerSettings\54533251-82be-4824-96c1-47b60b740d00\3b04d4fd-1cc7-4f23-ab1c-d1337819c4bb\DefaultPowerSchemeValues\8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", "ACSettingIndex", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Processor", "AllowPepPerfStates", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Processor", "Cstates", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Processor", "Capabilities", 516198),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power", "HighPerformance", 1),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power", "HighestPerformance", 1),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power", "MinimumThrottlePercent", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power", "MaximumThrottlePercent", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power", "MaximumPerformancePercent", 100),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power", "Class1InitialUnparkCount", 100),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power", "InitialUnparkCount", 100),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WcmSvc\GroupPolicy", "fDisablePowerManagement", 1),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\PDC\Activators\Default\VetoPolicy", "EA:EnergySaverEngaged", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\PDC\Activators\28\VetoPolicy", "EA:PowerStateDischarging", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\Policy\Settings\Misc", "DeviceIdlePolicy", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\Policy\Settings\Processor", "PerfEnergyPreference", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\Policy\Settings\Processor", "CPMinCores", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\Policy\Settings\Processor", "CPMaxCores", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\Policy\Settings\Processor", "CPMinCores1", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\Policy\Settings\Processor", "CPMaxCores1", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\Policy\Settings\Processor", "CpLatencyHintUnpark1", 100),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\Policy\Settings\Processor", "CPDistribution", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\Policy\Settings\Processor", "CpLatencyHintUnpark", 100),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\Policy\Settings\Processor", "MaxPerformance1", 100),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\Policy\Settings\Processor", "MaxPerformance", 100),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\Policy\Settings\Processor", "CPDistribution1", 0),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\Policy\Settings\Processor", "CPHEADROOM", 0),
        B(RegistryHive.CurrentUser, @"Control Panel\PowerCfg\GlobalPowerPolicy", "Policies", [0x01, 0x00, 0x00, 0x00, 0x02, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x2C, 0x01, 0x00, 0x00, 0x32, 0x32, 0x03, 0x03, 0x04, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x84, 0x03, 0x00, 0x00, 0x2C, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x84, 0x03, 0x00, 0x00, 0x00, 0x01, 0x64, 0x64, 0x64, 0x64, 0x00, 0x00]),
        D(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff", 1)
    ];
}

public sealed class RixsmCleanTempTweak : RixsmTweakBase
{
    public override string Key => "rixsm.clean-temp";
    public override string Name => "Clean Temp Files and Update Cache";
    public override string ShortDescription => "Clears Windows and user temp folders, Prefetch files and the SoftwareDistribution cache, then flushes the DNS cache.";
    public override string Details => "PowerShell cleanup:\n- Delete files in %TEMP% and C:\\Windows\\Temp\n- Delete files in C:\\Windows\\Prefetch\n- Clear C:\\Windows\\SoftwareDistribution and recreate it\n- ipconfig /flushdns\nRevert removes the record; deleted temp files cannot be restored.";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["Rixsm", "Cleanup", "Storage"];
    public override string? RiskNote => "Deleted temp files, Prefetch data and the Windows Update download cache cannot be restored by Revert. Files in use are skipped. Windows rebuilds the cache when it needs it.";
    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        var cmd =
            "$ErrorActionPreference = 'SilentlyContinue'; " +
            "Get-ChildItem -LiteralPath $env:TEMP -Force | Remove-Item -Force -Recurse; " +
            "Get-ChildItem -LiteralPath 'C:\\Windows\\Temp' -Force | Remove-Item -Force -Recurse; " +
            "Get-ChildItem -LiteralPath 'C:\\Windows\\Prefetch' -Force -File | Remove-Item -Force; " +
            "Remove-Item -LiteralPath 'C:\\Windows\\SoftwareDistribution' -Recurse -Force; " +
            "New-Item -ItemType Directory -Force -Path 'C:\\Windows\\SoftwareDistribution' | Out-Null; " +
            "ipconfig.exe /flushdns | Out-Null; exit 0";
        await ctx.RunShellWithUndoAsync(cmd, "exit 0", 180, ct).ConfigureAwait(false);
        await ctx.SetDataAsync("cleaned", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture), ct).ConfigureAwait(false);
    }
}

public sealed class RixsmDebloatAppsTweak : AppxRemovalTweak
{
    public RixsmDebloatAppsTweak() : base(
        "rixsm.debloat-apps",
        "Remove 17 Preinstalled Apps",
        "Removes the apps from the Rixsm debloat list in one switch: 3D Builder, Alarms, Mail and Calendar, Camera, Groove Music, Movies & TV, OneNote, People, Photos, Solitaire, Sticky Notes, Xbox apps, Paint 3D, Your Phone and Mixed Reality Portal.",
        [
            "Microsoft.3DBuilder",
            "Microsoft.WindowsAlarms",
            "microsoft.windowscommunicationsapps",
            "Microsoft.WindowsCamera",
            "Microsoft.ZuneMusic",
            "Microsoft.ZuneVideo",
            "Microsoft.Office.OneNote",
            "Microsoft.People",
            "Microsoft.Windows.Photos",
            "Microsoft.MicrosoftSolitaireCollection",
            "Microsoft.MicrosoftStickyNotes",
            "Microsoft.XboxApp",
            "Microsoft.GamingApp",
            "Microsoft.XboxGamingOverlay",
            "Microsoft.XboxIdentityProvider",
            "Microsoft.MSPaint",
            "Microsoft.YourPhone",
            "Microsoft.MixedReality.Portal"
        ],
        RiskLevel.Moderate,
        ["Rixsm", "Debloat", "AppX", "Apps"],
        "Removed apps can be put back with Revert while their package files remain. If the files are gone, reinstall from the Microsoft Store. Save your work before you continue.") { }
}

public sealed class RixsmDebloatEdgeTweak : RixsmTweakBase
{
    public override string Key => "rixsm.debloat-edge";
    public override string Name => "Remove Microsoft Edge (Permanent)";
    public override string ShortDescription => "Closes Edge and permanently deletes the Edge, EdgeCore, EdgeUpdate, EdgeWebView and Temp folders.";
    public override string Details => "Stop msedge.exe processes\\nDelete C:\\Program Files (x86)\\Microsoft\\Edge\\nDelete C:\\Program Files (x86)\\Microsoft\\EdgeCore\\nDelete C:\\Program Files (x86)\\Microsoft\\EdgeUpdate\\nDelete C:\\Program Files (x86)\\Microsoft\\EdgeWebView\\nDelete C:\\Program Files (x86)\\Microsoft\\Temp\\nRevert only clears the record. Deleted files cannot be restored by Aurora; reinstall Edge from Microsoft.";
    public override TweakCategory Category => TweakCategory.Debloat;
    public override RiskLevel Risk => RiskLevel.Risky;
    public override IReadOnlyList<string> Tags => ["Rixsm", "Debloat", "Edge", "Browser"];
    public override string? RiskNote => "This is permanent. Edge and the WebView2 runtime are deleted, so other apps that embed web views can stop working. Aurora cannot undo the deletion; reinstall Edge from Microsoft if needed.";

    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        var cmd =
            "$ErrorActionPreference = 'SilentlyContinue'; " +
            "Get-Process msedge -ErrorAction SilentlyContinue | Stop-Process -Force; " +
            "foreach ($p in @('C:\\Program Files (x86)\\Microsoft\\Edge', 'C:\\Program Files (x86)\\Microsoft\\EdgeCore', 'C:\\Program Files (x86)\\Microsoft\\EdgeUpdate', 'C:\\Program Files (x86)\\Microsoft\\EdgeWebView', 'C:\\Program Files (x86)\\Microsoft\\Temp')) { " +
            "if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Recurse -Force } }; exit 0";
        await ctx.RunShellWithUndoAsync(cmd, "exit 0", 180, ct).ConfigureAwait(false);
        await ctx.SetDataAsync("removed", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture), ct).ConfigureAwait(false);
    }
}

public sealed class RixsmFortniteSettingsTweak : FortniteIniTweakBase
{
    public override string Key => "rixsm.game-fortnite-settings";
    public override string Name => "Fortnite: Low Latency GameUserSettings";
    public override string ShortDescription => "Writes the Rixsm competitive GameUserSettings.ini values: low input latency, lowest scalability groups, 360 FPS cap, VSync off and 1750x1080 fullscreen.";
    public override string Details => BuildDetails();
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "Replaces the video, input and scalability settings in GameUserSettings.ini with the Rixsm competitive profile. The original file is backed up and restored on Revert. Check the resolution and frame cap fit your monitor.";
    protected override string ConfigFileName => "GameUserSettings.ini";
    protected override string BackupLabel => "Rixsm-GameUserSettings";
    private static readonly (string Section, string Key, string Value)[] RixsmValues =
    [
        ("/Script/FortniteGame.FortGameUserSettings", "CosmeticStreamingEnabled", "CodeSet_Disabled"),
        ("/Script/FortniteGame.FortGameUserSettings", "FortniteReleaseVersion", "11"),
        ("/Script/FortniteGame.FortGameUserSettings", "UnlockConsoleFPS", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "SubGameSelectCount_Athena", "12"),
        ("/Script/FortniteGame.FortGameUserSettings", "SubGameLastSelectedTime_Athena", "2025.11.04-20.17.14"),
        ("/Script/FortniteGame.FortGameUserSettings", "SubGameSelectCount_Campaign", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "SubGameLastSelectedTime_Campaign", "0001.01.01-00.00.00"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastTimeSettingsSnapshotUploaded", "0001.01.01-00.00.00"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastTimeLockerPresetCountUploaded", "2025.11.05-01.12.15"),
        ("/Script/FortniteGame.FortGameUserSettings", "FirstLoginOnDevice", "2025.09.27-18.00.06"),
        ("/Script/FortniteGame.FortGameUserSettings", "SafeZone", "1.000000"),
        ("/Script/FortniteGame.FortGameUserSettings", "bIsSafeZoneSet", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "CachedPlayerLevel", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "bShowActorsWithSeasonItemTagMapIndicators", "True"),
        ("/Script/FortniteGame.FortGameUserSettings", "CachedBattleStars", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "CachedAlienStylePoints", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "CachedStylePoints", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "CachedClaimableRewards", "()"),
        ("/Script/FortniteGame.FortGameUserSettings", "CachedHighestBattlePassUnlockedPage", "1"),
        ("/Script/FortniteGame.FortGameUserSettings", "bShowCareerTabBang", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bArmASREnabled", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "CustomVoiceChatInputDevice", ""),
        ("/Script/FortniteGame.FortGameUserSettings", "CustomVoiceChatOutputDevice", ""),
        ("/Script/FortniteGame.FortGameUserSettings", "CustomVoiceChatInputDeviceId", ""),
        ("/Script/FortniteGame.FortGameUserSettings", "CustomVoiceChatOutputDeviceId", ""),
        ("/Script/FortniteGame.FortGameUserSettings", "bMotionBlur", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bAllowUIParallax", "True"),
        ("/Script/FortniteGame.FortGameUserSettings", "bShowGrass", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bShowFPS", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bUseGPUCrashDebugging", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bStopRenderingInBackground", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bLatencyTweak1", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "LatencyTweak2", "2"),
        ("/Script/FortniteGame.FortGameUserSettings", "bLatencyFlash", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "FortAntiAliasingMethod", "Disabled"),
        ("/Script/FortniteGame.FortGameUserSettings", "bEnableDLSSFrameGeneration", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "TemporalSuperResolutionQuality", "Recommended"),
        ("/Script/FortniteGame.FortGameUserSettings", "DLSSQuality", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "XeSSQuality", "2"),
        ("/Script/FortniteGame.FortGameUserSettings", "PotentiallyUpscaledResolutionQuality", "100.000000"),
        ("/Script/FortniteGame.FortGameUserSettings", "NeverUpscaledResolutionQuality", "100.000000"),
        ("/Script/FortniteGame.FortGameUserSettings", "bUseNanite", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "DesiredGlobalIlluminationQuality", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "DesiredReflectionQuality", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "PreNaniteGlobalIlluminationQuality", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "PreNaniteReflectionQuality", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "bRayTracing", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "b120FpsMode", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "FrontendFrameRateLimit", "120"),
        ("/Script/FortniteGame.FortGameUserSettings", "bIsEnergySavingEnabledIdle", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bIsEnergySavingEnabledFocusLoss", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "EnergySavingLevelFocusLoss", "1"),
        ("/Script/FortniteGame.FortGameUserSettings", "DisplayGamma", "2.200000"),
        ("/Script/FortniteGame.FortGameUserSettings", "UserInterfaceContrast", "1.000000"),
        ("/Script/FortniteGame.FortGameUserSettings", "NamedTimes", "()"),
        ("/Script/FortniteGame.FortGameUserSettings", "NamedCounts", "((\"lastfrontendflow_Fortnite\", 38),(\"lastfrontendflow_Fortnite_HotfixVer\", 0),(\"UEnableMultiFactorModal::ShouldShowMFASplashScreen\", 38),(\"UEnableMultiFactorModal::ShouldShowMFASplashScreen_HotfixVer\", 0))"),
        ("/Script/FortniteGame.FortGameUserSettings", "BattlePassOverrideTracker", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "NewestProgressiveCosmeticSetSeen", ""),
        ("/Script/FortniteGame.FortGameUserSettings", "CurrentLockerSortsByTag", "()"),
        ("/Script/FortniteGame.FortGameUserSettings", "ArchetypeShuffleSelectionBias", "()"),
        ("/Script/FortniteGame.FortGameUserSettings", "bLockerHideUnsupportedItems", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bLockerSortItemsByRelevance", "True"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasUsedBattlePassCrewUpsellNavButton", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastExpectedShopRefreshTime", "2025.11.03-00.00.00"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasSeenItemShop", "True"),
        ("/Script/FortniteGame.FortGameUserSettings", "AboutShopModalVersionSeen", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "HasSeenAboutItemModalTypes", "()"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasSeenJunoOutfitsFTUE", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "JunoFTUEQuestTrackingDisabledVersion", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasSeenDonutShopSequence", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "DonutIdleGameHighScore", "0.000000"),
        ("/Script/FortniteGame.FortGameUserSettings", "RowIdToOfferSeenLevel", "((\"MrSavage-NEW.99\", ItemShopVisited),(\"MrSavage-NEW.98\", ItemShopVisited),(\"MrSavage-NEW.97\", ItemShopVisited),(\"MrSavage-NEW.96\", ItemShopVisited),(\"BestSellers.1\", OfferSectionVisited),(\"Vans2xNEW.99\", ItemShopVisited),(\"DPJuno.99\", ItemShopVisited),(\"DPJuno.98\", ItemShopVisited),(\"DPJuno.97\", ItemShopVisited),(\"DPJuno.96\", ItemShopVisited),(\"DPJuno.95\", ItemShopVisited),(\"Deadpool&Wolverine1.99\", ItemShopVisited),(\"Deadpool&Wolverine1.98\", ItemShopVisited),(\"VictoryVibes0926.99\", ItemShopVisited),(\"VictoryVibes0926.98\", ItemShopVisited),(\"Jamtracks0927.99\", ItemShopVisited),(\"Jamtracks0927.98\", ItemShopVisited),(\"Jamtracks0927.97\", ItemShopVisited),(\"Jamtracks0927.96\", ItemShopVisited),(\"DeathZeroBatLaughHarley.99\", ItemShopVisited),(\"DeathZeroBatLaughHarley.98\", ItemShopVisited),(\"DeathZeroBatLaughHarley.97\", ItemShopVisited),(\"Porsche918Spyder.99\", ItemShopVisited),(\"Porsche918Spyder.98\", ItemShopVisited),(\"BattleReady0927.99\", ItemShopVisited),(\"BattleReady0927.98\", ItemShopVisited),(\"BattleReady0927.97\", ItemShopVisited),(\"BattleReady0927.96\", ItemShopVisited),(\"BattleReady0927.95\", ItemShopVisited),(\"BattleReady0927.94\", ItemShopVisited),(\"BattleReady0927.93\", ItemShopVisited),(\"CyberInfiltration.1\", ItemShopVisited),(\"Boundless.99\", ItemShopVisited),(\"Boundless.98\", ItemShopVisited),(\"Boundless.97\", ItemShopVisited),(\"Invincible1.99\", ItemShopVisited),(\"Invincible1.98\", ItemShopVisited),(\"Invincible1.97\", ItemShopVisited),(\"Invincible1.96\", ItemShopVisited),(\"Invincible1.95\", ItemShopVisited),(\"Invincible1.94\", ItemShopVisited),(\"Invincible1.93\", ItemShopVisited),(\"MHANEW.99\", ItemShopVisited),(\"MHANEW.98\", ItemShopVisited),(\"MHANEW.97\", ItemShopVisited),(\"MHANEW.96\", ItemShopVisited),(\"MHANEW.95\", ItemShopVisited),(\"MHANEW.94\", ItemShopVisited),(\"MHANEW.93\", ItemShopVisited),(\"VANESSUH\\'SLOCKER.99\", ItemShopVisited),(\"VANESSUH\\'SLOCKER.98\", ItemShopVisited),(\"LordZedd.99\", ItemShopVisited),(\"ShocknAwesome.99\", ItemShopVisited),(\"ShocknAwesome.98\", ItemShopVisited),(\"ShocknAwesome.97\", ItemShopVisited),(\"Boarderlands4.99\", ItemShopVisited),(\"Boarderlands4.98\", ItemShopVisited),(\"BatmobileOnly.99\", ItemShopVisited),(\"DieselCar.99\", ItemShopVisited),(\"SlitheryHotSpriteful.99\", ItemShopVisited),(\"Gorillaz.99\", ItemShopVisited),(\"Gorillaz.98\", ItemShopVisited),(\"Gorillaz.97\", ItemShopVisited),(\"Gorillaz.96\", ItemShopVisited),(\"BattlePassCrew.1\", ItemShopVisited),(\"BattlePassCrew.2\", ItemShopVisited),(\"BattlePassCrew.3\", ItemShopVisited),(\"BattlePassCrew.4\", ItemShopVisited),(\"BattlePassCrew.5\", ItemShopVisited),(\"LimitedTime.1\", ItemShopVisited),(\"LimitedTime.2\", ItemShopVisited),(\"LimitedTime.3\", ItemShopVisited),(\"LimitedTime.4\", ItemShopVisited),(\"LimitedTime.5\", ItemShopVisited),(\"MrSavage.99\", ItemShopVisited),(\"MrSavage.98\", OfferSectionVisited),(\"MrSavage.97\", ItemShopVisited),(\"MrSavage.96\", ItemShopVisited),(\"BattleReady0928.99\", OfferSectionVisited),(\"BattleReady0928.98\", ItemShopVisited),(\"BattleReady0928.97\", OfferSectionVisited),(\"BattleReady0928.96\", ItemShopVisited),(\"BattleReady0928.95\", ItemShopVisited),(\"BattleReady0928.94\", ItemShopVisited),(\"BattleReady0928.93\", OfferSectionVisited),(\"DeadWolvXmenGambitRogue.99\", ItemShopVisited),(\"DeadWolvXmenGambitRogue.98\", ItemShopVisited),(\"DeadWolvXmenGambitRogue.97\", ItemShopVisited),(\"DeadWolvXmenGambitRogue.96\", ItemShopVisited),(\"DeadWolvXmenGambitRogue.95\", ItemShopVisited),(\"DeadWolvXmenGambitRogue.94\", ItemShopVisited),(\"Rejekun.99\", ItemShopVisited),(\"Rejekun.98\", ItemShopVisited),(\"ZeroBatLaughHarley.99\", ItemShopVisited),(\"ZeroBatLaughHarley.98\", ItemShopVisited),(\"Vans2x.99\", ItemShopVisited),(\"Jamtracks0928.99\", ItemShopVisited),(\"Jamtracks0928.98\", ItemShopVisited),(\"Jamtracks0928.97\", ItemShopVisited),(\"Jamtracks0928.96\", OfferSectionVisited),(\"Masamune.99\", ItemShopVisited),(\"NoSweat0930.99\", ItemShopVisited),(\"NoSweat0930.98\", ItemShopVisited),(\"VictoryVibes0929.99\", ItemShopVisited),(\"VictoryVibes0929.98\", ItemShopVisited),(\"DeadWolvXmenGambitCuddle.99\", ItemShopVisited),(\"DeadWolvXmenGambitCuddle.98\", ItemShopVisited),(\"DeadWolvXmenGambitCuddle.97\", ItemShopVisited),(\"DeadWolvXmenGambitCuddle.96\", ItemShopVisited),(\"DeadWolvXmenGambitCuddle.95\", ItemShopVisited),(\"DeadWolvXmenGambitCuddle.94\", ItemShopVisited),(\"DeadWolvXmenGambitCuddle.93\", ItemShopVisited),(\"DeadWolvXmenGambitCuddle.92\", ItemShopVisited),(\"DeadWolvXmenGambitCuddle.91\", ItemShopVisited),(\"DeadWolvXmenGambitCuddle.90\", ItemShopVisited),(\"DeadWolvXmenGambitCuddle.89\", ItemShopVisited),(\"DeadWolvXmenGambitCuddle.88\", ItemShopVisited),(\"BattleReady0930.99\", ItemShopVisited),(\"BattleReady0930.98\", ItemShopVisited),(\"BattleReady0930.97\", ItemShopVisited),(\"BattleReady0930.96\", ItemShopVisited),(\"BattleReady0930.95\", ItemShopVisited),(\"BattleReady0930.94\", ItemShopVisited),(\"BattleReady0930.93\", ItemShopVisited),(\"BattleReady0930.92\", ItemShopVisited),(\"InkvilleGangT.99\", ItemShopVisited),(\"BirdsofAFeather.99\", ItemShopVisited),(\"BirdsofAFeather.98\", ItemShopVisited),(\"BirdsofAFeather.97\", ItemShopVisited),(\"BirdsofAFeather.96\", ItemShopVisited),(\"Jamtracks0930.99\", ItemShopVisited),(\"Jamtracks0930.98\", ItemShopVisited),(\"Jamtracks0930.97\", ItemShopVisited),(\"Jamtracks0930.96\", ItemShopVisited),(\"SimpsonsBartNEW.99\", ItemShopVisited),(\"SimpsonsBartNEW.98\", ItemShopVisited),(\"SimpsonsBartNEW.97\", ItemShopVisited),(\"SimpsonsBartNEW.96\", ItemShopVisited),(\"Dayofthedead2NEW.99\", ItemShopVisited),(\"Dayofthedead2NEW.98\", ItemShopVisited),(\"MariahCarey.99\", ItemShopVisited),(\"MariahCarey.98\", ItemShopVisited),(\"KPop.99\", ItemShopVisited),(\"KPop.98\", ItemShopVisited),(\"KPop.97\", ItemShopVisited),(\"KPop.96\", ItemShopVisited),(\"FND1102.99\", ItemShopVisited),(\"Alien.99\", ItemShopVisited),(\"Alien.98\", ItemShopVisited),(\"VV1031.99\", ItemShopVisited),(\"VV1031.98\", ItemShopVisited),(\"NS1028.99\", Purchased),(\"NS1028.98\", ItemShopVisited),(\"BR1102.99\", ItemShopVisited),(\"BR1102.98\", ItemShopVisited),(\"BR1102.97\", ItemShopVisited),(\"JT01031.99\", ItemShopVisited),(\"JT01031.98\", ItemShopVisited),(\"JT01031.97\", ItemShopVisited),(\"JT01031.96\", ItemShopVisited),(\"Wednesday.99\", ItemShopVisited),(\"Wednesday.98\", ItemShopVisited),(\"Wednesday.97\", ItemShopVisited),(\"Wednesday.96\", ItemShopVisited),(\"ScoobyAll.99\", ItemShopVisited),(\"ScoobyAll.98\", ItemShopVisited),(\"ScoobyAll.97\", ItemShopVisited),(\"ScoobyAll.96\", OfferSectionVisited),(\"ScoobyAll.95\", ItemShopVisited),(\"ScoobyAll.94\", ItemShopVisited),(\"ScoobyAll.93\", ItemShopVisited),(\"ScoobyAll.92\", ItemShopVisited),(\"Billy.99\", ItemShopVisited),(\"Billy.98\", ItemShopVisited),(\"DodgeChargerSRTHellcat.99\", ItemShopVisited),(\"Endo.99\", ItemShopVisited),(\"Cristiano.99\", ItemShopVisited),(\"DojaCatIcons.99\", ItemShopVisited),(\"DojaCatIcons.98\", ItemShopVisited),(\"DojaCatIcons.97\", ItemShopVisited),(\"DojaCatIcons.96\", ItemShopVisited),(\"DojaCatIcons.95\", ItemShopVisited),(\"LimitedTime.6\", ItemShopVisited))"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastSelectedIsland", "(LinkId=(Mnemonic=\"0761-8037-1605\",Version=-1),Session=(ID=\"\",JoinInfo=(Joinability=CanNotBeJoinedOrWatched,SessionKey=\"\")),World=(ID=\"\",OwnerId=INVALID,Name=\"\",bIsJoinable=False),ProductModes=,Privacy=Private,RegionId=\"NAE\")"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastPlayedIsland", "(LinkId=(Mnemonic=\"0761-8037-1605\",Version=-1),Session=(ID=\"\",JoinInfo=(Joinability=CanNotBeJoinedOrWatched,SessionKey=\"\")),World=(ID=\"\",OwnerId=INVALID,Name=\"\",bIsJoinable=False),ProductModes=,Privacy=Private,RegionId=\"NAE\")"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastSelectedPlaylist", "(PlaylistName=\"NoPlaylist\",TournamentID=\"\",EventWindowId=\"\",LinkId=(Mnemonic=\"0761-8037-1605\",Version=-1),ProductModes=)"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastSelectedFillOption", "True"),
        ("/Script/FortniteGame.FortGameUserSettings", "bLastSelectedPrivateMatchOption", "True"),
        ("/Script/FortniteGame.FortGameUserSettings", "CustomMatchOptions", "()"),
        ("/Script/FortniteGame.FortGameUserSettings", "CreativeOptions", "()"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasSeenCreativePhoneTutorial", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasSeenCreativeHeatmapTutorial", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "CreativeOptionLastUsedCategory", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "CreativeOptionLastUsedIndexInCategory", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastSelectedChildActivityMap", "()"),
        ("/Script/FortniteGame.FortGameUserSettings", "ClamOneDMVersion", "1"),
        ("/Script/FortniteGame.FortGameUserSettings", "ClamOneDMPreviousVersion", "1"),
        ("/Script/FortniteGame.FortGameUserSettings", "ClamOneDMMaxEvents", "200"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastNewsVersionViewedBR", ""),
        ("/Script/FortniteGame.FortGameUserSettings", "LastNewsVersionViewedCreative", ""),
        ("/Script/FortniteGame.FortGameUserSettings", "LastNewsVersionViewedSTW", ""),
        ("/Script/FortniteGame.FortGameUserSettings", "LastPRMEtag", ""),
        ("/Script/FortniteGame.FortGameUserSettings", "LastFrontEndBackPlateStageUsed[0]", "season3800"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastFrontEndBackPlateStageUsed[1]", "default"),
        ("/Script/FortniteGame.FortGameUserSettings", "bEulaAccepted", "True"),
        ("/Script/FortniteGame.FortGameUserSettings", "EulaAcceptedUserId", "714a9c4ede8845a592a28fd1a527310b"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastEulaCheckTime", "2025.11.05-01.17.11"),
        ("/Script/FortniteGame.FortGameUserSettings", "HUDLayoutData[0]", "(LayoutEntries=)"),
        ("/Script/FortniteGame.FortGameUserSettings", "HUDLayoutData[1]", "(LayoutEntries=)"),
        ("/Script/FortniteGame.FortGameUserSettings", "HUDLayoutData[2]", "(LayoutEntries=)"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasBeenNotifiedAboutLegacyLayoutDeprecation", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "ActiveHUDProfileIdentifier", "(HUDProfileType=(TagName=\"\"),Guid=00000000000000000000000000000000)"),
        ("/Script/FortniteGame.FortGameUserSettings", "bTimesSeenBacchusLoadTutorial", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasSeenTapToShoot", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "NumTimesSeeingPanningTip", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "FireModeData", "(bAutoFireIsEnabled=True,b3DTouchEnabled=False,bTapToShootEnabled=False,bAlwaysShowDedicatedButton=True,FireModeType=Unset)"),
        ("/Script/FortniteGame.FortGameUserSettings", "SimpleMobileStats", "(GamesPlayed=4,SecondsPlayed=2400,KillCount=11,BestResult=100,LastReviewPromptDay=0001.01.01-00.00.00,CampaignGamesPlayed=0)"),
        ("/Script/FortniteGame.FortGameUserSettings", "SelectedAndroidAppStore", "Unset"),
        ("/Script/FortniteGame.FortGameUserSettings", "AudioOutputDeviceId", ""),
        ("/Script/FortniteGame.FortGameUserSettings", "bUseHeadphoneMode", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "InitialBenchmarkState", "1"),
        ("/Script/FortniteGame.FortGameUserSettings", "bDisableMouseAcceleration", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "ChosenLoginType", "None"),
        ("/Script/FortniteGame.FortGameUserSettings", "SocialImportOptedOutVersion", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "VKImportOptedOutVersion", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasSeenErebusSocialImport", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasSeenFriendImportToast", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastSocialImportPromptTime", "0001.01.01-00.00.00"),
        ("/Script/FortniteGame.FortGameUserSettings", "bAutoImportFriendEnabled", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bSeenLetoSellModal", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "SocialImportPromptCountCurrentVersion", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "SocialImportPromptCountAllVersions", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "VKImportPromptCountCurrentVersion", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "VKImportPromptCountAllVersions", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastAccountItemWarningTime", "0001.01.01-00.00.00"),
        ("/Script/FortniteGame.FortGameUserSettings", "bMultiFactorAuthModalOpOut", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastEnableMFAModalPromptTime", "0001.01.01-00.00.00"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastVKImportPromptTime", "0001.01.01-00.00.00"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastAffiliateToastTime", "0001.01.01-00.00.00"),
        ("/Script/FortniteGame.FortGameUserSettings", "FailedInviteMap", "()"),
        ("/Script/FortniteGame.FortGameUserSettings", "MobileRecommendationDismissedVersion", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "ShowLiveStreamPictureInPictureInMatchV2", "Default"),
        ("/Script/FortniteGame.FortGameUserSettings", "CurrentLivePiPStreamOverrideCounter", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "SelectedFrontEnd", ""),
        ("/Script/FortniteGame.FortGameUserSettings", "bNeverShowMobileLink", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasMigratedDownloadSettings", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bSendAppsFlyerEventOnInstallation", "True"),
        ("/Script/FortniteGame.FortGameUserSettings", "bAllowFullGameDownload", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "ReducedDataUsage", "UnSet"),
        ("/Script/FortniteGame.FortGameUserSettings", "bAllowCellularDownload", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastAutoDownloadHighResTextureReminder", "638979023751550000"),
        ("/Script/FortniteGame.FortGameUserSettings", "bOverrideMobileScalabilityForNewUser", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bShouldTryShowMobileDefaultSettingsChanged", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bAutoLaunchFullGame", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bAllowDownloadHighResMips", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "ContentQualityLevelSelected", "Unset"),
        ("/Script/FortniteGame.FortGameUserSettings", "bAllowLowPowerMode", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bAllowVideoPlayback", "True"),
        ("/Script/FortniteGame.FortGameUserSettings", "MobileFPSMode", "Mode_30Fps"),
        ("/Script/FortniteGame.FortGameUserSettings", "MobileQualitySettingsResetDefaultsGUID", ""),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasSeenSamsungPressureSensorWarning", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bNeverDisplaySamsungPressureSensorWarning", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasRecentlySeenBadMatchPopup", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "MatchesSinceLastBadMatchPopup", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasAlreadyRatedOnGooglePlay", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "DaysToSnoozeBeforeNextGooglePlayRating", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "GooglePlayRatingDelayedOccurences", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "ParsleyIdleTime", "Never"),
        ("/Script/FortniteGame.FortGameUserSettings", "bShowTemperature", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastGameStartNotificationSentTime", "0001.01.01-00.00.00"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastYearForcedDisplayWinterfestInfoButton", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastYearWinterfestWasSeen", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasSeenSidekickWelcomePopup", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasSeenLobbyModeSetNotification", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasSeenLobbyModeChangedNotification", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasSeenDiscoveryDetailsModeSetNotification", "True"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasSeenDiscoveryCCUModal", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bHasSeenCreatorPageFirstTimeTooltip", "True"),
        ("/Script/FortniteGame.FortGameUserSettings", "LowInputLatencyModeIsEnabled", "True"),
        ("/Script/FortniteGame.FortGameUserSettings", "bNeedsToSeeFireModeSelectionReminder", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "MatchesSinceInitialFireModeSelection", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastLaunchPushNotificationState", "NotSet"),
        ("/Script/FortniteGame.FortGameUserSettings", "bIsPushNotificationConsentValid", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "SavedVariantOverridesMap", "()"),
        ("/Script/FortniteGame.FortGameUserSettings", "bUseVSync", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "bUseDynamicResolution", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "ResolutionSizeX", "1750"),
        ("/Script/FortniteGame.FortGameUserSettings", "ResolutionSizeY", "1080"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastUserConfirmedResolutionSizeX", "1750"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastUserConfirmedResolutionSizeY", "1080"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastConfirmedFullscreenMode", "1"),
        ("/Script/FortniteGame.FortGameUserSettings", "PreferredFullscreenMode", "1"),
        ("/Script/FortniteGame.FortGameUserSettings", "AudioQualityLevel", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastConfirmedAudioQualityLevel", "0"),
        ("/Script/FortniteGame.FortGameUserSettings", "FrameRateLimit", "360.000000"),
        ("/Script/FortniteGame.FortGameUserSettings", "DesiredScreenWidth", "1750"),
        ("/Script/FortniteGame.FortGameUserSettings", "DesiredScreenHeight", "1080"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastUserConfirmedDesiredScreenWidth", "1750"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastUserConfirmedDesiredScreenHeight", "1080"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastRecommendedScreenWidth", "-1.000000"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastRecommendedScreenHeight", "-1.000000"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastCPUBenchmarkResult", "263.837250"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastGPUBenchmarkResult", "787.820801"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastGPUBenchmarkMultiplier", "1.000000"),
        ("/Script/FortniteGame.FortGameUserSettings", "bUseHDRDisplayOutput", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "HDRDisplayOutputNits", "1000"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastCPUBenchmarkSteps", "279.922333"),
        ("/Script/FortniteGame.FortGameUserSettings", "LastGPUBenchmarkSteps", "1834.946289"),
        ("/Script/FortniteGame.FortGameUserSettings", "ClamOneDMViewedEvents", "13012480271557544748"),
        ("/Script/FortniteGame.FortGameUserSettings", "bShowCareerV3TabBang", "False"),
        ("/Script/FortniteGame.FortGameUserSettings", "GlobalConfigData", "()"),
        ("ScalabilityGroups", "sg.ResolutionQuality", "100"),
        ("ScalabilityGroups", "sg.ViewDistanceQuality", "0"),
        ("ScalabilityGroups", "sg.AntiAliasingQuality", "0"),
        ("ScalabilityGroups", "sg.ShadowQuality", "0"),
        ("ScalabilityGroups", "sg.GlobalIlluminationQuality", "0"),
        ("ScalabilityGroups", "sg.ReflectionQuality", "0"),
        ("ScalabilityGroups", "sg.PostProcessQuality", "0"),
        ("ScalabilityGroups", "sg.TextureQuality", "0"),
        ("ScalabilityGroups", "sg.EffectsQuality", "0"),
        ("ScalabilityGroups", "sg.FoliageQuality", "0"),
        ("ScalabilityGroups", "sg.ShadingQuality", "0"),
        ("ScalabilityGroups", "sg.LandscapeQuality", "0"),
        ("/Script/FortniteUIAudio.FortAudioUserMixSubsystem", "UserMixCurrentValues", "(BusName=\"CB_Slider_LobbyMusic\",Volume=0.700000)"),
        ("ChatSettings", "HideSocialName", "False"),
        ("ChatSettings", "AutoImportFriends", "False"),
        ("ChatSettings", "ShowNotifications", "True"),
        ("ChatSettings", "NeverFadeMessages", "False"),
        ("ChatSettings", "ShowTimeStamps", "True"),
        ("ChatSettings", "ShowWhispersInAllTabs", "False"),
        ("ChatSettings", "ShowCustomTab", "True"),
        ("ChatSettings", "ShowWhispersTab", "False"),
        ("ChatSettings", "ShowGlobalTab", "True"),
        ("ChatSettings", "ShowCombatAndEventsTab", "True"),
        ("ChatSettings", "ShowClanTabs", "True"),
        ("ChatSettings", "HideOffline", "False"),
        ("ChatSettings", "HideOutgoing", "False"),
        ("ChatSettings", "HideSuggestions", "False"),
        ("ChatSettings", "HideRecent", "False"),
        ("ChatSettings", "HideBlocked", "True"),
        ("ChatSettings", "FilterMatureLanguage", "True"),
        ("ChatSettings", "DisplayCharacterNames", "False"),
        ("ChatSettings", "FriendInviteReceivedCueEnabled", "True"),
        ("ChatSettings", "GameOrPartyInviteReceivedCueEnabled", "False"),
        ("ChatSettings", "MessageReceivedCueEnabled", "True"),
        ("ChatSettings", "SoundEnabled", "False"),
        ("ChatSettings", "ShowTextChat", "True"),
        ("ChatSettings", "FontSize", "1"),
        ("ChatSettings", "WindowHeight", "0"),
        ("ChatSettings", "WindowOpacity", "0.5"),
        ("D3DRHIPreference", "PreferredRHI", "dx11"),
        ("D3DRHIPreference", "PreferredFeatureLevel", "es31"),
        ("DriverCache", "LastSeasonClear", "38")
    ];
    protected override IReadOnlyList<(string Section, string Key, string Value)> Settings => RixsmValues;
}

public sealed class RixsmNvidiaDebloatTweak : RixsmTweakBase
{
    public override string Key => "rixsm.nvidia-debloat";
    public override string Name => "NVIDIA: Debloat Services, Software and Caches";
    public override string ShortDescription => "The full NVIDIA debloat: disables the container and network services, uninstalls NVIDIA telemetry, update and Control Panel packages, and removes NVIDIA folders and registry keys.";
    public override string Details => "Uninstall Win32_Product packages matching NVIDIA Telemetry, NVIDIA Update and NVIDIA Control Panel\nsc config NvContainerLocalSystem start= disabled\nsc config NvContainerNetworkService start= disabled\nsc config NvNetworkService start= disabled\nDelete C:\\Program Files\\NVIDIA Corporation, C:\\Program Files (x86)\\NVIDIA Corporation, %LOCALAPPDATA%\\NVIDIA, %APPDATA%\\NVIDIA\nDelete HKLM\\SOFTWARE\\NVIDIA Corporation and HKLM\\SOFTWARE\\WOW6432Node\\NVIDIA Corporation\nRevert restores the services only; uninstalled software, deleted folders and registry keys cannot be restored by Aurora.";
    public override TweakCategory Category => TweakCategory.Gpu;
    public override RiskLevel Risk => RiskLevel.Risky;
    public override IReadOnlyList<string> Tags => ["Rixsm", "GPU", "NVIDIA", "Services", "Cleanup"];
    public override string? RiskNote => "This is mostly permanent. It uninstalls NVIDIA telemetry, update and Control Panel software, deletes NVIDIA folders and registry keys, and disables three services; Aurora can revert only the services. Reinstall the NVIDIA driver from nvidia.com if the card or Control Panel misbehaves. Save your work before you continue.";
    protected override string? GpuConditionVendor => "NVIDIA";

    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        await RixsmOps.DisableServicesAsync(ctx, ["NvContainerLocalSystem", "NvContainerNetworkService", "NvNetworkService"], ct).ConfigureAwait(false);
        var cmd =
            "$ErrorActionPreference = 'SilentlyContinue'; " +
            "Get-CimInstance Win32_Product -ErrorAction SilentlyContinue | Where-Object { $_.Name -like '*NVIDIA*Telemetry*' -or $_.Name -like '*NVIDIA*Update*' -or $_.Name -like '*NVIDIA*Control Panel*' } | ForEach-Object { try { $_.Uninstall() | Out-Null } catch {} }; " +
            "foreach ($p in @('C:\\Program Files\\NVIDIA Corporation', 'C:\\Program Files (x86)\\NVIDIA Corporation', (Join-Path $env:LOCALAPPDATA 'NVIDIA'), (Join-Path $env:APPDATA 'NVIDIA'))) { " +
            "if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Recurse -Force } }; " +
            "Remove-Item -Path 'HKLM:\\SOFTWARE\\NVIDIA Corporation' -Recurse -Force; " +
            "Remove-Item -Path 'HKLM:\\SOFTWARE\\WOW6432Node\\NVIDIA Corporation' -Recurse -Force; exit 0";
        await ctx.Shell.RunAsync(cmd, 240, ct).ConfigureAwait(false);
        await ctx.SetDataAsync("debloatDone", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture), ct).ConfigureAwait(false);
    }
}

public sealed class RixsmAmdPowerTweak : RixsmTweakBase
{
    public override string Key => "rixsm.amd-power";
    public override string Name => "AMD: Power Gating and ULPS";
    public override string ShortDescription => "Disables AMD GPU power gating, ULPS, ASPM, frame buffer compression, deep sleep and thermal throttling values.";
    public override string Details => BuildDetails();
    public override TweakCategory Category => TweakCategory.Gpu;
    public override RiskLevel Risk => RiskLevel.Risky;
    public override IReadOnlyList<string> Tags => ["Rixsm", "GPU", "AMD"];
    public override string? RiskNote => "Stops the card from entering low-power states. Idle power draw, heat, fan noise and laptop battery drain rise sharply. Some cards show artifacts, black screens or driver crashes; revert if that happens. Restart needed.";
    protected override string? GpuPathVendor => "AMD";
    protected override string? GpuConditionVendor => "AMD";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, @"{GPU}", "DalDisableDeepSleep", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DalForceMaxDisplayClock", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableAcpPowerGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableAspmL0s", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableAspmL1", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableCpPowerGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableDrmdmaPowerGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableDynamicGfxMGPowerGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableFBCForFullScreenApp", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableFBCSupport", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableGDSPowerGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableGFXPipelinePowerGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableGfxCGPowerGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableHdpClockPowerGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisablePowerGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableQuickGfxMGPowerGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableSAMUPowerGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableStaticGfxMGPowerGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableXdmaPowerGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "EnableAspmL0s", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "EnableAspmL1", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "EnableAspmL1SS", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "EnableUlps", 0),
        S(RegistryHive.LocalMachine, @"{GPU}", "EnableUlps_NA", "0"),
        D(RegistryHive.LocalMachine, @"{GPU}", "GCOOPTION_DisableGPIOPowerSaveMode", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "KMD_EnableULPS", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "KMD_ForceD3ColdSupport", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "PP_DisableULPS", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "PP_Force3DPerformanceMode", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "PP_ForceHighDPMLevel", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "PP_GPUPowerDownEnabled", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "PP_GfxOffControl", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "PP_SclkDeepSleepDisable", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "PP_ThermalAutoThrottlingEnable", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "SMU_DisableAthubPowerGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "SMU_DisableMmhubPowerGating", 1)
    ];
}

public sealed class RixsmAmdClockGatingTweak : RixsmTweakBase
{
    public override string Key => "rixsm.amd-clock-gating";
    public override string Name => "AMD: Clock Gating Off";
    public override string ShortDescription => "Turns off AMD graphics clock gating, medium and fine grain gating, MGLS and spread spectrum values.";
    public override string Details => BuildDetails();
    public override TweakCategory Category => TweakCategory.Gpu;
    public override RiskLevel Risk => RiskLevel.Risky;
    public override IReadOnlyList<string> Tags => ["Rixsm", "GPU", "AMD"];
    public override string? RiskNote => "Keeps GPU clock domains active at all times. This raises idle power draw and heat, mainly on laptops. Some driver builds ignore these values. Restart needed.";
    protected override string? GpuPathVendor => "AMD";
    protected override string? GpuConditionVendor => "AMD";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, @"{GPU}", "DalDisableClockGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DalDisableDiv2", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DalFineGrainClockGating", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableGfxClockGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableGfxCoarseGrainClockGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableGfxFineGrainClockGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableGfxMGLS", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableGfxMediumGrainClockGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableHdpMGClockGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableMcMediumGrainClockGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableNbioMediumGrainClockGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableRomMGCGClockGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableRomMediumGrainClockGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableSamuClockGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "EnableGfxClockGatingThruSmu", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "EnableSpreadSpectrum", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "EnableSysClockGatingThruSmu", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "IRQMgrDisableIHClockGating", 1)
    ];
}

public sealed class RixsmAmdLatencyTweak : RixsmTweakBase
{
    public override string Key => "rixsm.amd-latency";
    public override string Name => "AMD: Latency and Frame Pacing";
    public override string ShortDescription => "Turns off AMD Chill, Radeon Boost, frame pacing, stutter and display switching features and tunes activity and stutter thresholds.";
    public override string Details => BuildDetails();
    public override TweakCategory Category => TweakCategory.Gpu;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["Rixsm", "GPU", "AMD"];
    public override string? RiskNote => "Changes driver power and frame pacing behaviour. Radeon Chill, Boost and some display power features stop working. Revert if a game shows stutter or flicker. Restart needed.";
    protected override string? GpuPathVendor => "AMD";
    protected override string? GpuConditionVendor => "AMD";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, @"{GPU}", "DalAllowDPrefSwitchingForGLSync", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "DalAllowDirectMemoryAccessTrig", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DalDisableStutter", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableBlockWrite", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableDMACopy", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableEarlySamuInit", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableXdmaSclkGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "KMD_ChillEnabled", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "KMD_DeLagEnabled", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "KMD_FRTEnabled", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "KMD_FramePacingSupport", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "KMD_RadeonBoostEnabled", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "PP_ActivityTarget", 30),
        D(RegistryHive.LocalMachine, @"{GPU}", "PP_AllGraphicLevel_DownHyst", 20),
        D(RegistryHive.LocalMachine, @"{GPU}", "PP_AllGraphicLevel_UpHyst", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "PP_EnableRaceToIdle", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "PP_MCLKStutterModeThreshold", 4096),
        D(RegistryHive.LocalMachine, @"{GPU}", "PP_ODNFeatureEnable", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "StutterMode", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "TVEnableOverscan", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "WmAgpMaxIdleClk", 32)
    ];
}

public sealed class RixsmAmdMediaTweak : RixsmTweakBase
{
    public override string Key => "rixsm.amd-media";
    public override string Name => "AMD: Video Engine Clock Control";
    public override string ShortDescription => "Keeps AMD VCE and UVD video engines out of power gating and clock gating and raises the UVD session limit.";
    public override string Details => BuildDetails();
    public override TweakCategory Category => TweakCategory.Gpu;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["Rixsm", "GPU", "AMD"];
    public override string? RiskNote => "Raises idle video-engine power draw and heat, mainly on laptops. Video playback and capture stay clocked. Restart needed.";
    protected override string? GpuPathVendor => "AMD";
    protected override string? GpuConditionVendor => "AMD";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableUVDPowerGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableUVDPowerGatingDynamic", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableVCEPowerGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "DisableVceClockGating", 1),
        D(RegistryHive.LocalMachine, @"{GPU}", "EnableUvdClockGating", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "EnableVcePllSpreadSpectrum", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "EnableVceSwClockGating", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "KMD_MaxUVDSessions", 32)
    ];
}

public sealed class RixsmAmdUmdTweak : RixsmTweakBase
{
    public override string Key => "rixsm.amd-umd";
    public override string Name => "AMD: UMD 3D Quality Pack";
    public override string ShortDescription => "The full UMD driver defaults pack: anisotropic filtering, tessellation, texture and shader cache, Z-buffer depth, triple buffering, TFQ and flip queue.";
    public override string Details => BuildDetails();
    public override TweakCategory Category => TweakCategory.Gpu;
    public override RiskLevel Risk => RiskLevel.Risky;
    public override IReadOnlyList<string> Tags => ["Rixsm", "GPU", "AMD", "Gaming"];
    public override string? RiskNote => "Writes 40 driver defaults in the UMD key. Some games ignore them and the AMD app may overwrite them when you change 3D settings. Quality can drop or rise depending on the game. Restart needed.";
    protected override string? GpuPathVendor => "AMD";
    protected override string? GpuConditionVendor => "AMD";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "MLF", [0x30, 0x00]),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "EQAA", [0x30, 0x00]),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "PowerState", [0x30, 0x00]),
        S(RegistryHive.LocalMachine, @"{GPU}\UMD", "AreaAniso_DEF", "8"),
        S(RegistryHive.LocalMachine, @"{GPU}\UMD", "SurfaceFormatReplacements_DEF", "1"),
        S(RegistryHive.LocalMachine, @"{GPU}\UMD", "Main3D_DEF", "1"),
        S(RegistryHive.LocalMachine, @"{GPU}\UMD", "AnisoType_DEF", "0"),
        S(RegistryHive.LocalMachine, @"{GPU}\UMD", "AnisoDegree_DEF", "4"),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "ForceTripleBuffering", [0x30, 0x00]),
        S(RegistryHive.LocalMachine, @"{GPU}\UMD", "ForceTripleBuffering_DEF", "0"),
        S(RegistryHive.LocalMachine, @"{GPU}\UMD", "TextureOpt_DEF", "1"),
        S(RegistryHive.LocalMachine, @"{GPU}\UMD", "TextureLod_DEF", "1"),
        S(RegistryHive.LocalMachine, @"{GPU}\UMD", "TruformMode_DEF", "2"),
        S(RegistryHive.LocalMachine, @"{GPU}\UMD", "LodAdj", "0"),
        S(RegistryHive.LocalMachine, @"{GPU}\UMD", "ForceZBufferDepth_DEF", "1"),
        S(RegistryHive.LocalMachine, @"{GPU}\UMD", "Tessellation_OPTION_DEF", "0"),
        S(RegistryHive.LocalMachine, @"{GPU}\UMD", "NoOSPowerOptions", "1"),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "ForceZBufferDepth", [0x31, 0x00]),
        S(RegistryHive.LocalMachine, @"{GPU}\UMD", "Tessellation_DEF", "0"),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "Main3D", [0x31, 0x00]),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "AnisoType", [0x32, 0x00, 0x00, 0x00]),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "AnisotropyOptimise", [0x31, 0x00]),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "TrilinearOptimise", [0x31, 0x00]),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "AnisoDegree", [0x34, 0x00]),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "TextureLod", [0x31, 0x00, 0x00, 0x00]),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "TextureOpt", [0x31, 0x00, 0x00, 0x00]),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "TruformMode_NA", [0x32, 0x00]),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "Tessellation_OPTION", [0x32, 0x00]),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "Tessellation", [0x31, 0x00]),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "Main3D_SET", [0x30, 0x20, 0x31, 0x20, 0x32, 0x20, 0x33, 0x20, 0x34, 0x20, 0x35, 0x00]),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "ForceZBufferDepth_SET", [0x30, 0x20, 0x31, 0x36, 0x20, 0x32, 0x34, 0x00]),
        S(RegistryHive.LocalMachine, @"{GPU}\UMD", "FlipQueueSize", "1"),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "SurfaceFormatReplacements", [0x30, 0x00]),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "TFQ", [0x32, 0x00]),
        S(RegistryHive.LocalMachine, @"{GPU}\UMD", "TFQ_DEF", "1"),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "ZFormats_NA", [0x31, 0x00]),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "AntiStuttering", [0x30, 0x00]),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "TurboSync", [0x30, 0x00]),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "HighQualityAF", [0x33, 0x00]),
        B(RegistryHive.LocalMachine, @"{GPU}\UMD", "ShaderCache", [0x32, 0x00])
    ];
}

public sealed class RixsmAmdServicesTweak : RixsmTweakBase
{
    public override string Key => "rixsm.amd-services";
    public override string Name => "AMD: Telemetry Services, MPO Fix and Memory Mode";
    public override string ShortDescription => "Turns off AMD analytics and subscription values, disables the AMD Crash Defender services, sets the MPO overlay fix and switches fsutil memory usage to system cache mode.";
    public override string Details => "AMD class key values: AllowSubscription, KMD_EnableAmdFendrOptions, NotifySubscription, ReportAnalytics, ShowReleaseNotes\nHKLM\\SOFTWARE\\Microsoft\\Windows\\Dwm\\OverlayTestMode = 5 (DWORD)\nServices disabled: AMD Crash Defender Service, amdfendr, amdfendrmgr, amdlog\nfsutil behavior set memoryusage 2\nRevert restores every value and service, and puts fsutil memory usage back.";
    public override TweakCategory Category => TweakCategory.Gpu;
    public override RiskLevel Risk => RiskLevel.Risky;
    public override IReadOnlyList<string> Tags => ["Rixsm", "GPU", "AMD", "Services", "Display"];
    public override string? RiskNote => "Disables AMD Crash Defender, which can make driver crash recovery worse, turns off MPO (multi-plane overlay), which can break some multi-monitor or HDR setups, and changes system memory caching. Restart needed.";
    protected override string? GpuPathVendor => "AMD";
    protected override string? GpuConditionVendor => "AMD";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, @"{GPU}", "AllowSubscription", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "KMD_EnableAmdFendrOptions", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "NotifySubscription", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "ReportAnalytics", 0),
        D(RegistryHive.LocalMachine, @"{GPU}", "ShowReleaseNotes", 0),
        D(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode", 5)
    ];
    private static readonly string[] Services = ["AMD Crash Defender Service", "amdfendr", "amdfendrmgr", "amdlog"];

    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        await base.ApplyCoreAsync(ctx, ct).ConfigureAwait(false);
        await RixsmOps.DisableServicesAsync(ctx, Services, ct).ConfigureAwait(false);

        var original = 1;
        var query = await ctx.Shell.RunAsync("fsutil behavior query memoryusage", 20, ct).ConfigureAwait(false);
        if (query.Success)
        {
            var m = Regex.Match(query.Combined ?? string.Empty, @"=\s*(\d+)");
            if (m.Success && int.TryParse(m.Groups[1].Value, out var parsed)) original = parsed;
        }
        await ctx.RunShellWithUndoAsync(
            "fsutil behavior set memoryusage 2",
            $"fsutil behavior set memoryusage {original.ToString(CultureInfo.InvariantCulture)}",
            30, ct).ConfigureAwait(false);
    }
}
