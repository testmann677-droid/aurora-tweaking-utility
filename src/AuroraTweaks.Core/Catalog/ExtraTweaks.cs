using System.Globalization;
using AuroraTweaks.Core.Engine;
using AuroraTweaks.Core.Models;
using AuroraTweaks.Core.Providers;
using Microsoft.Win32;

namespace AuroraTweaks.Core.Catalog;

/// <summary>
/// Base for registry-only tweaks that set one or more values in any category.
/// Apply writes each value through the recording helpers; live state checks every value.
/// </summary>
public abstract class RegistrySettingsTweakBase : BaseOptimization
{
    protected enum ValueKind
    {
        Dword,
        Qword,
        String
    }

    protected sealed record Setting(
        RegistryHive Hive,
        string SubKeyPath,
        string ValueName,
        ValueKind Kind,
        int DwordValue = 0,
        long QwordValue = 0,
        string? TextValue = null);

    protected static Setting Dword(RegistryHive hive, string subKeyPath, string valueName, int value) =>
        new(hive, subKeyPath, valueName, ValueKind.Dword, DwordValue: value);

    protected static Setting Str(RegistryHive hive, string subKeyPath, string valueName, string value) =>
        new(hive, subKeyPath, valueName, ValueKind.String, TextValue: value);

    protected abstract IReadOnlyList<Setting> Settings { get; }

    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        foreach (var setting in Settings)
        {
            switch (setting.Kind)
            {
                case ValueKind.Dword:
                    await ctx.SetRegistryDwordAsync(setting.Hive, setting.SubKeyPath, setting.ValueName, setting.DwordValue, ct).ConfigureAwait(false);
                    break;
                case ValueKind.Qword:
                    await ctx.SetRegistryQwordAsync(setting.Hive, setting.SubKeyPath, setting.ValueName, setting.QwordValue, ct).ConfigureAwait(false);
                    break;
                case ValueKind.String:
                    await ctx.SetRegistryStringAsync(setting.Hive, setting.SubKeyPath, setting.ValueName, setting.TextValue ?? string.Empty, ct).ConfigureAwait(false);
                    break;
            }
        }
    }

    protected override async Task<TweakState> ReadStateAsync(ApplyContext ctx, CancellationToken ct)
    {
        var matches = Settings.All(setting => Matches(ctx.Registry, setting));
        var hasRecord = await ctx.Runtime.Reverts.ExistsAsync(Id, ct).ConfigureAwait(false);
        var applied = matches && hasRecord;
        var status = applied ? "Applied" : matches ? "Values present (no revert record)" : "Not applied";
        return new TweakState(Id, applied, true, null, status);
    }

    private static bool Matches(RegistryService registry, Setting setting)
    {
        var snapshot = registry.GetValue(setting.Hive, setting.SubKeyPath, setting.ValueName);
        if (!snapshot.Exists) return false;
        return setting.Kind switch
        {
            ValueKind.Dword => RegistryService.TryGetInt(snapshot) == setting.DwordValue,
            ValueKind.Qword => RegistryService.TryGetLong(snapshot) == setting.QwordValue,
            ValueKind.String => string.Equals(
                Convert.ToString(snapshot.Value, CultureInfo.InvariantCulture),
                setting.TextValue ?? string.Empty,
                StringComparison.Ordinal),
            _ => false
        };
    }
}

// ---------------------------------------------------------------------------------------------
// Extra performance tweaks (Advanced > System)
// ---------------------------------------------------------------------------------------------

public sealed class PerfDisableCrashDumpTweak : RegistrySettingsTweakBase
{
    public override string Key => "perf.disable-crash-dump";
    public override string Name => "Disable Crash Dumps";
    public override string ShortDescription => "Stops Windows from writing a memory dump file when a program or the PC crashes, which frees disk space.";
    public override string Details => @"HKLM\SYSTEM\CurrentControlSet\Control\CrashControl\CrashDumpEnabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["Performance", "Storage"];
    public override string? RiskNote => "No memory dump is saved on a blue screen, so crash diagnosis and some support tools lose their evidence. The kernel dump file is not deleted.";
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\CrashControl", "CrashDumpEnabled", 0)];
}

public sealed class PerfDisableAutoRebootTweak : RegistrySettingsTweakBase
{
    public override string Key => "perf.disable-auto-reboot-on-bugcheck";
    public override string Name => "Keep the Blue Screen on Failure";
    public override string ShortDescription => "Stops Windows from restarting by itself after a blue screen so you can read the stop code.";
    public override string Details => @"HKLM\SYSTEM\CurrentControlSet\Control\CrashControl\AutoReboot = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["Performance", "Stability"];
    public override string? RiskNote => "After a critical error the PC waits on the blue screen until you restart it by hand.";
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\CrashControl", "AutoReboot", 0)];
}

public sealed class PerfDisableNtfsLastAccessTweak : RegistrySettingsTweakBase
{
    public override string Key => "perf.disable-ntfs-last-access";
    public override string Name => "Disable NTFS Last Access Time";
    public override string ShortDescription => "Stops NTFS from updating the last-access timestamp on every file read, which cuts small disk writes.";
    public override string Details => @"HKLM\SYSTEM\CurrentControlSet\Control\FileSystem\NtfsDisableLastAccessUpdate = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["Performance", "Storage", "Reboot"];
    public override string? RiskNote => "File search tools and backup scripts that rely on last-access times see stale dates. A restart is needed.";
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\FileSystem", "NtfsDisableLastAccessUpdate", 1)];
}

public sealed class PerfDisable8Dot3NamesTweak : RegistrySettingsTweakBase
{
    public override string Key => "perf.disable-8dot3-names";
    public override string Name => "Disable Short 8.3 File Names";
    public override string ShortDescription => "Stops NTFS from creating extra short file names for new files, which speeds up folder writes with many files.";
    public override string Details => @"HKLM\SYSTEM\CurrentControlSet\Control\FileSystem\NtfsDisable8dot3NameCreation = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["Performance", "Storage", "Reboot"];
    public override string? RiskNote => "Very old 16-bit installers and legacy programs that expect short names can fail. A restart is needed.";
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\FileSystem", "NtfsDisable8dot3NameCreation", 1)];
}

public sealed class PerfNtfsMemoryUsageTweak : RegistrySettingsTweakBase
{
    public override string Key => "perf.ntfs-memory-usage";
    public override string Name => "Give NTFS More Cache Memory";
    public override string ShortDescription => "Lets NTFS use more RAM for its metadata cache, which helps folder-heavy work on PCs with plenty of memory.";
    public override string Details => @"HKLM\SYSTEM\CurrentControlSet\Control\FileSystem\NtfsMemoryUsage = 2 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["Performance", "Storage", "Reboot"];
    public override string? RiskNote => "NTFS keeps more memory. On PCs with 8 GB of RAM or less it takes RAM away from apps. A restart is needed.";
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\FileSystem", "NtfsMemoryUsage", 2)];
}

public sealed class PerfEnableLongPathsTweak : RegistrySettingsTweakBase
{
    public override string Key => "perf.enable-long-paths";
    public override string Name => "Enable Long File Paths";
    public override string ShortDescription => "Lets apps and tools that ask for it use paths longer than 260 characters without an error.";
    public override string Details => @"HKLM\SYSTEM\CurrentControlSet\Control\FileSystem\LongPathsEnabled = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["System", "Storage", "Developer"];
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\FileSystem", "LongPathsEnabled", 1)];
}

// ---------------------------------------------------------------------------------------------
// Extra privacy tweaks (General > Privacy)
// ---------------------------------------------------------------------------------------------

public sealed class PrivacyDisableHandwritingSharingTweak : RegistrySettingsTweakBase
{
    public override string Key => "privacy.disable-handwriting-sharing";
    public override string Name => "Stop Handwriting and Typing Data Sharing";
    public override string ShortDescription => "Stops Windows from sending your typed and inked words to Microsoft to improve its language models.";
    public override string Details =>
        @"HKCU\Software\Microsoft\InputPersonalization\RestrictImplicitTextCollection = 1 (DWORD)" + "\n" +
        @"HKCU\Software\Microsoft\InputPersonalization\RestrictImplicitInkCollection = 1 (DWORD)" + "\n" +
        @"HKCU\Software\Microsoft\InputPersonalization\TrainedDataStore\HarvestContacts = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["Privacy", "Input"];
    protected override IReadOnlyList<Setting> Settings =>
    [
        Dword(RegistryHive.CurrentUser, @"Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1),
        Dword(RegistryHive.CurrentUser, @"Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 1),
        Dword(RegistryHive.CurrentUser, @"Software\Microsoft\InputPersonalization\TrainedDataStore", "HarvestContacts", 0),
    ];
}

public sealed class PrivacyDisableInputPersonalizationTweak : RegistrySettingsTweakBase
{
    public override string Key => "privacy.disable-input-personalization";
    public override string Name => "Turn Off Typing Personalization";
    public override string ShortDescription => "Stops Windows from building a personal dictionary from your typing and handwriting.";
    public override string Details =>
        @"HKLM\SOFTWARE\Policies\Microsoft\InputPersonalization\AllowInputPersonalization = 0 (DWORD)" + "\n" +
        @"HKCU\Software\Microsoft\InputPersonalization\RestrictImplicitTextCollection = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["Privacy", "Input"];
    protected override IReadOnlyList<Setting> Settings =>
    [
        Dword(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\InputPersonalization", "AllowInputPersonalization", 0),
    ];
}

public sealed class PrivacyDisableEdgeMetricsTweak : RegistrySettingsTweakBase
{
    public override string Key => "privacy.disable-edge-metrics";
    public override string Name => "Turn Off Edge Usage Reports";
    public override string ShortDescription => "Stops Microsoft Edge from sending usage, crash and site information to Microsoft.";
    public override string Details =>
        @"HKLM\SOFTWARE\Policies\Microsoft\Edge\MetricsReportingEnabled = 0 (DWORD)" + "\n" +
        @"HKLM\SOFTWARE\Policies\Microsoft\Edge\SendSiteInfoToImproveServices = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["Privacy", "Edge", "Telemetry"];
    protected override IReadOnlyList<Setting> Settings =>
    [
        Dword(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge", "MetricsReportingEnabled", 0),
        Dword(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Edge", "SendSiteInfoToImproveServices", 0),
    ];
}

public sealed class PrivacyDisableAppCompatTelemetryTweak : RegistrySettingsTweakBase
{
    public override string Key => "privacy.disable-app-compat-telemetry";
    public override string Name => "Turn Off App Compatibility Data Collection";
    public override string ShortDescription => "Stops the Application Compatibility engine from collecting application usage data.";
    public override string Details => @"HKLM\SOFTWARE\Policies\Microsoft\Windows\AppCompat\AITEnable = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["Privacy", "Telemetry"];
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "AITEnable", 0)];
}

public sealed class PrivacyDisableRemoteAssistanceTweak : RegistrySettingsTweakBase
{
    public override string Key => "privacy.disable-remote-assistance";
    public override string Name => "Block Incoming Remote Assistance";
    public override string ShortDescription => "Stops other people from connecting to this PC with Windows Remote Assistance invitations.";
    public override string Details =>
        @"HKLM\SYSTEM\CurrentControlSet\Control\Remote Assistance\fAllowToGetHelp = 0 (DWORD)" + "\n" +
        @"HKLM\SYSTEM\CurrentControlSet\Control\Remote Assistance\fAllowFullControl = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["Privacy", "Security"];
    public override string? RiskNote => "Nobody can offer you Remote Assistance from another PC. Support that uses it must be turned back on first.";
    protected override IReadOnlyList<Setting> Settings =>
    [
        Dword(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp", 0),
        Dword(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowFullControl", 0),
    ];
}

public sealed class PrivacyDisableRemoteDesktopTweak : RegistrySettingsTweakBase
{
    public override string Key => "privacy.disable-remote-desktop";
    public override string Name => "Turn Off Remote Desktop";
    public override string ShortDescription => "Blocks other devices from connecting to this PC with Remote Desktop (RDP).";
    public override string Details => @"HKLM\SYSTEM\CurrentControlSet\Control\Terminal Server\fDenyTSConnections = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["Privacy", "Security", "Network"];
    public override string? RiskNote => "You can no longer connect to this PC with Remote Desktop until you revert it. Local sign-in still works.";
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Terminal Server", "fDenyTSConnections", 1)];
}

public sealed class PrivacyDisableInsecureGuestAuthTweak : RegistrySettingsTweakBase
{
    public override string Key => "privacy.block-insecure-smb-guest";
    public override string Name => "Block Insecure SMB Guest Sign-In";
    public override string ShortDescription => "Stops Windows from signing in to file shares with an unauthenticated guest account.";
    public override string Details => @"HKLM\SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters\AllowInsecureGuestAuth = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["Privacy", "Security", "Network"];
    public override string? RiskNote => "Older NAS drives, routers and printers that only allow guest access disappear from File Explorer. Enter a username and password instead.";
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters", "AllowInsecureGuestAuth", 0)];
}

// ---------------------------------------------------------------------------------------------
// Extra network tweaks (Network > Advanced)
// ---------------------------------------------------------------------------------------------

public sealed class NetDisableIpForwardingTweak : NetworkDwordTweakBase
{
    public override string Key => "net.disable-ip-forwarding";
    public override string Name => "Disable IP Routing";
    public override string ShortDescription => "Makes sure this PC does not route traffic between network adapters like a router.";
    public override string Details => @"HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\IPEnableRouter = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["Network", "Security"];
    protected override RegistryHive Hive => RegistryHive.LocalMachine;
    protected override string SubKey => @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters";
    protected override string ValueName => "IPEnableRouter";
    protected override int TargetValue => 0;
}

public sealed class NetDnsMaxCacheTtlTweak : NetworkDwordTweakBase
{
    public override string Key => "net.dns-max-cache-ttl";
    public override string Name => "Longer DNS Cache Lifetime";
    public override string ShortDescription => "Keeps resolved domain names in the DNS cache for up to 24 hours, so repeat lookups skip the network.";
    public override string Details => @"HKLM\SYSTEM\CurrentControlSet\Services\Dnscache\Parameters\MaxCacheTtl = 86400 (DWORD)";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["Network", "DNS", "Latency"];
    protected override RegistryHive Hive => RegistryHive.LocalMachine;
    protected override string SubKey => @"SYSTEM\CurrentControlSet\Services\Dnscache\Parameters";
    protected override string ValueName => "MaxCacheTtl";
    protected override int TargetValue => 86400;
}

public sealed class NetDnsNegativeCacheTtlTweak : NetworkDwordTweakBase
{
    public override string Key => "net.dns-negative-cache-ttl";
    public override string Name => "Do Not Cache Failed DNS Lookups";
    public override string ShortDescription => "Stops Windows from remembering a failed domain lookup, so a retry asks the DNS server again right away.";
    public override string Details => @"HKLM\SYSTEM\CurrentControlSet\Services\Dnscache\Parameters\MaxNegativeCacheTtl = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["Network", "DNS"];
    protected override RegistryHive Hive => RegistryHive.LocalMachine;
    protected override string SubKey => @"SYSTEM\CurrentControlSet\Services\Dnscache\Parameters";
    protected override string ValueName => "MaxNegativeCacheTtl";
    protected override int TargetValue => 0;
}

public sealed class NetTcpTimedWaitDelayTweak : NetworkDwordTweakBase
{
    public override string Key => "net.tcp-timed-wait-delay";
    public override string Name => "Shorter TCP Time-Wait";
    public override string ShortDescription => "Lets Windows reuse closed TCP connections sooner, which helps busy game servers and browsers.";
    public override string Details => @"HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\TcpTimedWaitDelay = 30 (DWORD)";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["Network", "TCP", "Latency"];
    public override string? RiskNote => "Ports free up faster. On very poor or lossy links old packets can arrive late and confuse a new connection.";
    protected override RegistryHive Hive => RegistryHive.LocalMachine;
    protected override string SubKey => @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters";
    protected override string ValueName => "TcpTimedWaitDelay";
    protected override int TargetValue => 30;
}

public sealed class NetQosReservedBandwidthTweak : NetworkDwordTweakBase
{
    public override string Key => "net.qos-reserved-bandwidth";
    public override string Name => "Release Reserved QoS Bandwidth";
    public override string ShortDescription => "Removes the old 20 percent QoS reservation so programs can use the full link.";
    public override string Details => @"HKLM\SOFTWARE\Policies\Microsoft\Windows\Psched\NonBestEffortLimit = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["Network", "QoS"];
    protected override RegistryHive Hive => RegistryHive.LocalMachine;
    protected override string SubKey => @"SOFTWARE\Policies\Microsoft\Windows\Psched";
    protected override string ValueName => "NonBestEffortLimit";
    protected override int TargetValue => 0;
}

// ---------------------------------------------------------------------------------------------
// Extra quality-of-life tweaks (they appear automatically in Quick Setup > Quality of life)
// ---------------------------------------------------------------------------------------------

public sealed class UxHideTaskViewButtonTweak : RegistrySettingsTweakBase
{
    public override string Key => "ux.hide-task-view-button";
    public override string Name => "Hide Task View Button";
    public override string ShortDescription => "Removes the Task View button from the taskbar. Win+Tab still opens Task View.";
    public override string Details => @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\ShowTaskViewButton = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["UX", "Taskbar"];
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowTaskViewButton", 0)];
}

public sealed class UxAlignTaskbarLeftTweak : RegistrySettingsTweakBase
{
    public override string Key => "ux.align-taskbar-left";
    public override string Name => "Align the Taskbar to the Left";
    public override string ShortDescription => "Moves Start, search and app icons to the left edge of the Windows 11 taskbar.";
    public override string Details => @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarAl = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["UX", "Taskbar", "Windows11"];
    public override TweakCondition? Condition => TweakCondition.WindowsBuildAtLeast(22000, "Taskbar alignment applies to Windows 11 (build 22000) and newer.");
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAl", 0)];
}

public sealed class UxHideTaskbarSearchTweak : RegistrySettingsTweakBase
{
    public override string Key => "ux.hide-taskbar-search";
    public override string Name => "Hide the Taskbar Search Box";
    public override string ShortDescription => "Removes the search box from the taskbar. The Windows key still opens Start search.";
    public override string Details => @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\SearchboxTaskbarMode = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["UX", "Taskbar", "Search"];
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "SearchboxTaskbarMode", 0)];
}

public sealed class UxShowAllTrayIconsTweak : RegistrySettingsTweakBase
{
    public override string Key => "ux.show-all-tray-icons";
    public override string Name => "Show Every Tray Icon";
    public override string ShortDescription => "Shows all notification-area icons in the corner instead of hiding new ones behind the arrow.";
    public override string Details => @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\EnableAutoTray = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["UX", "Taskbar"];
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer", "EnableAutoTray", 0)];
}

public sealed class UxDisableRecentlyAddedAppsTweak : RegistrySettingsTweakBase
{
    public override string Key => "ux.disable-recently-added-apps";
    public override string Name => "Hide Recently Added Apps";
    public override string ShortDescription => "Stops the Start menu from showing a Recently added list.";
    public override string Details => @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\Start_TrackProgs = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["UX", "Start"];
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackProgs", 0)];
}

public sealed class UxDisableFileExplorerAdsTweak : RegistrySettingsTweakBase
{
    public override string Key => "ux.disable-file-explorer-ads";
    public override string Name => "Turn Off File Explorer Ads";
    public override string ShortDescription => "Removes OneDrive and Microsoft 365 promotion banners from File Explorer.";
    public override string Details => @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\ShowSyncProviderNotifications = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["UX", "Explorer"];
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSyncProviderNotifications", 0)];
}

public sealed class UxDisableWindowsSearchHighlightsTweak : RegistrySettingsTweakBase
{
    public override string Key => "ux.disable-search-highlights";
    public override string Name => "Turn Off Search Highlights";
    public override string ShortDescription => "Removes rotating trivia, holidays and news cards from the Windows search box.";
    public override string Details => @"HKCU\Software\Microsoft\Windows\CurrentVersion\SearchSettings\IsDynamicSearchBoxEnabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["UX", "Search", "Privacy"];
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDynamicSearchBoxEnabled", 0)];
}

public sealed class UxDisableSettingsSuggestionsTweak : RegistrySettingsTweakBase
{
    public override string Key => "ux.disable-settings-suggestions";
    public override string Name => "Turn Off Settings Suggestions";
    public override string ShortDescription => "Stops Windows from showing tips and suggestions cards inside the Settings app.";
    public override string Details => @"HKCU\Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement\ScoobeSystemSettingEnabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["UX", "Settings"];
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement", "ScoobeSystemSettingEnabled", 0)];
}

public sealed class UxEnableEndTaskTweak : RegistrySettingsTweakBase
{
    public override string Key => "ux.enable-end-task-button";
    public override string Name => "Add End Task to the Taskbar Menu";
    public override string ShortDescription => "Adds End task to the right-click menu of taskbar icons so you can close a stuck window in one click.";
    public override string Details => @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarEndTask = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["UX", "Taskbar", "Windows11"];
    public override TweakCondition? Condition => TweakCondition.WindowsBuildAtLeast(22621, "The taskbar End task item applies to Windows 11 22H2 (build 22621) and newer.");
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarEndTask", 1)];
}

public sealed class UxDisableLockScreenTweak : RegistrySettingsTweakBase
{
    public override string Key => "ux.disable-lock-screen";
    public override string Name => "Turn Off the Lock Screen";
    public override string ShortDescription => "Skips the picture and clock screen and goes straight to the sign-in prompt after sleep or lock.";
    public override string Details => @"HKLM\SOFTWARE\Policies\Microsoft\Windows\Personalization\NoLockScreen = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["UX", "Lock screen"];
    public override string? RiskNote => "The lock screen with clock, date and notifications no longer appears. Sign-in is still required, and Win+L goes straight to the password prompt.";
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\Personalization", "NoLockScreen", 1)];
}

public sealed class UxDisableAutoplayTweak : RegistrySettingsTweakBase
{
    public override string Key => "ux.disable-autoplay";
    public override string Name => "Turn Off AutoPlay";
    public override string ShortDescription => "Stops Windows from asking what to do or opening a window when you plug in a USB drive or disc.";
    public override string Details => @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\AutoplayHandlers\DisableAutoplay = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["UX", "Devices"];
    public override string? RiskNote => "Devices no longer open automatically when plugged in. Open them from File Explorer instead.";
    protected override IReadOnlyList<Setting> Settings => [Dword(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\AutoplayHandlers", "DisableAutoplay", 1)];
}
