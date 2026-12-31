using System.Globalization;
using System.Text.RegularExpressions;
using AuroraTweaks.Core.Engine;
using AuroraTweaks.Core.Models;
using AuroraTweaks.Core.Providers;
using Microsoft.Win32;

namespace AuroraTweaks.Core.Catalog;

// ---------------------------------------------------------------------------------------------
// NoDelayPlus (Zero Delay Plus) tweak catalog, generated from the Zero Delay Plus 1.0.1 report.
// Keys are zd.<id>. Overlapping tweaks reuse the Aurora card; conflicting ones are left out.
// ---------------------------------------------------------------------------------------------

/// <summary>Base for the generated NoDelayPlus registry tweaks.</summary>
public abstract class ZeroDelayTweakBase : RixsmTweakBase
{
    /// <summary>Minimum Windows build, or null when the tweak runs on any supported Windows.</summary>
    protected virtual int? MinBuild => null;

    /// <summary>HKLM-relative registry key that must exist, or null when there is no check.</summary>
    protected virtual string? RequiresKeyPath => null;

    public override TweakCondition? Condition
    {
        get
        {
            var minBuild = MinBuild;
            var keyPath = RequiresKeyPath;
            if (minBuild is null && string.IsNullOrWhiteSpace(keyPath))
            {
                return null;
            }

            var parts = new List<string>();
            if (minBuild is not null)
            {
                parts.Add($"Requires Windows build {minBuild} or newer.");
            }
            if (!string.IsNullOrWhiteSpace(keyPath))
            {
                parts.Add($@"Only when HKLM\{keyPath} exists on this PC.");
            }
            var description = string.Join(" ", parts);
            var build = minBuild;
            var path = keyPath;
            return TweakCondition.When(description, p =>
                (build is null || p.WindowsBuild is null || p.WindowsBuild.Value >= build.Value) &&
                (string.IsNullOrWhiteSpace(path) || TweakRuntime.Current is null || TweakRuntime.Current.Registry.KeyExists(RegistryHive.LocalMachine, path)));
        }
    }
}

public sealed class ZdMousePrecisionTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.mouse_precision";
    public override string Name => "Raw Mouse Movement";
    public override string ShortDescription => "Turns off \"Enhance pointer precision\" so the cursor moves exactly as far as your hand does.";
    public override string Details => "Windows normally speeds the cursor up when you move the mouse quickly. That makes aim inconsistent, because the same hand movement lands in a different spot depending on speed. With this off, movement is 1:1 and builds reliable muscle memory. Applied instantly.\n\nChanges:\nHKCU\\Control Panel\\Mouse\\MouseSpeed = 0 (STRING)\nHKCU\\Control Panel\\Mouse\\MouseThreshold1 = 0 (STRING)\nHKCU\\Control Panel\\Mouse\\MouseThreshold2 = 0 (STRING)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "The cursor will feel slightly different at first. You may want to adjust your mouse sensitivity.";
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Mouse & Keyboard", "Input"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        S(RegistryHive.CurrentUser, "Control Panel\\Mouse", "MouseSpeed", "0"),
        S(RegistryHive.CurrentUser, "Control Panel\\Mouse", "MouseThreshold1", "0"),
        S(RegistryHive.CurrentUser, "Control Panel\\Mouse", "MouseThreshold2", "0")
    ];
}

public sealed class ZdKeyRepeatTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.key_repeat";
    public override string Name => "Instant Key Repeat";
    public override string ShortDescription => "Held keys start repeating sooner and repeat at the fastest rate Windows allows.";
    public override string Details => "Sets the keyboard repeat delay to its shortest value and the repeat rate to its fastest. Holding a key (for example in menus, chat or building games) responds noticeably quicker. Applied instantly.\n\nChanges:\nHKCU\\Control Panel\\Keyboard\\KeyboardDelay = 0 (STRING)\nHKCU\\Control Panel\\Keyboard\\KeyboardSpeed = 31 (STRING)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Mouse & Keyboard", "Input", "Responsiveness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        S(RegistryHive.CurrentUser, "Control Panel\\Keyboard", "KeyboardDelay", "0"),
        S(RegistryHive.CurrentUser, "Control Panel\\Keyboard", "KeyboardSpeed", "31")
    ];
}

public sealed class ZdShortcutPopupsTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.shortcut_popups";
    public override string Name => "No Accessibility Pop-ups";
    public override string ShortDescription => "Stops the Sticky Keys / Filter Keys prompts that appear when you tap Shift or hold a key mid-game.";
    public override string Details => "Pressing Shift five times or holding the right Shift key can pop up an accessibility prompt that steals focus from your game. This only turns off the keyboard shortcuts that trigger those prompts. The features themselves stay available in Settings. Skipped automatically if you use Sticky Keys or Filter Keys.\n\nChanges:\nHKCU\\Control Panel\\Accessibility\\StickyKeys\\Flags = 506 (STRING)\nHKCU\\Control Panel\\Accessibility\\Keyboard Response\\Flags = 122 (STRING)\nHKCU\\Control Panel\\Accessibility\\ToggleKeys\\Flags = 58 (STRING)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Mouse & Keyboard", "Input"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        S(RegistryHive.CurrentUser, "Control Panel\\Accessibility\\StickyKeys", "Flags", "506"),
        S(RegistryHive.CurrentUser, "Control Panel\\Accessibility\\Keyboard Response", "Flags", "122"),
        S(RegistryHive.CurrentUser, "Control Panel\\Accessibility\\ToggleKeys", "Flags", "58")
    ];
}

public sealed class ZdGameModeTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.game_mode";
    public override string Name => "Game Mode";
    public override string ShortDescription => "Makes sure Windows Game Mode is on, so your game gets priority over background work.";
    public override string Details => "Game Mode tells Windows to favour the game you're playing. It holds back Windows Update installs and driver installs while you play, and gives the game more CPU and GPU priority.\n\nChanges:\nHKCU\\Software\\Microsoft\\GameBar\\AutoGameModeEnabled = 1 (DWORD)\nHKCU\\Software\\Microsoft\\GameBar\\AllowAutoGameMode = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Gaming", "FPS", "Smoothness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\GameBar", "AutoGameModeEnabled", 1),
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\GameBar", "AllowAutoGameMode", 1)
    ];
}

public sealed class ZdGameDvrOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.game_dvr_off";
    public override string Name => "Stop Background Recording";
    public override string ShortDescription => "Turns off Xbox Game Bar's always-on background capture, which records gameplay while you play.";
    public override string Details => "Background recording constantly encodes your gameplay so you can save a clip afterwards. That costs GPU time and can add frame-time spikes. Turning it off frees those resources. Game Bar itself stays installed.\n\nChanges:\nHKCU\\System\\GameConfigStore\\GameDVR_Enabled = 0 (DWORD)\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\GameDVR\\AppCaptureEnabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "Game Bar's \"Record that\" clips won't work until you undo this. NVIDIA / AMD recording is not affected.";
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Gaming", "FPS", "Smoothness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "System\\GameConfigStore", "GameDVR_Enabled", 0),
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\GameDVR", "AppCaptureEnabled", 0)
    ];
}

public sealed class ZdGamebarButtonOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.gamebar_button_off";
    public override string Name => "Xbox Button Won't Open Game Bar";
    public override string ShortDescription => "Stops an accidental tap of the Xbox button on your controller from opening Game Bar mid-game.";
    public override string Details => "By default, pressing the Xbox (guide) button opens the Game Bar overlay on top of your game, which steals focus. This only stops the button from opening it. You can still open Game Bar with Win + G.\n\nChanges:\nHKCU\\Software\\Microsoft\\GameBar\\UseNexusForGameBarEnabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Gaming", "FPS", "Smoothness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\GameBar", "UseNexusForGameBarEnabled", 0)
    ];
}

public sealed class ZdNagleOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.nagle_off";
    public override string Name => "Send Packets Immediately";
    public override string ShortDescription => "Turns off Nagle's algorithm, so small packets are sent right away instead of being bundled together.";
    public override string Details => "Sets TcpAckFrequency = 1 and TCPNoDelay = 1 (DWORD) on every interface under HKLM\\SYSTEM\\CurrentControlSet\\Services\\Tcpip\\Parameters\\Interfaces. Revert restores the old value on each interface. Restart to apply.";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Network", "Ping", "Latency"];

    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        var listing = await ctx.Shell.RunAsync(
            "Get-ChildItem 'HKLM:\\SYSTEM\\CurrentControlSet\\Services\\Tcpip\\Parameters\\Interfaces' | ForEach-Object { $_.PSChildName }",
            30, ct).ConfigureAwait(false);
        if (!listing.Success)
            throw new InvalidOperationException("Could not list the network interfaces: " + listing.Combined);

        var names = (listing.StdOut ?? string.Empty)
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => Regex.IsMatch(line, @"^[A-Za-z0-9_{}-]+$"))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (names.Count == 0)
            throw new InvalidOperationException("No network interfaces found.");

        foreach (var name in names)
        {
            var path = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\" + name;
            await ctx.SetRegistryDwordAsync(RegistryHive.LocalMachine, path, "TcpAckFrequency", 1, ct).ConfigureAwait(false);
            await ctx.SetRegistryDwordAsync(RegistryHive.LocalMachine, path, "TCPNoDelay", 1, ct).ConfigureAwait(false);
        }
    }
}

public sealed class ZdP2pUpdatesOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.p2p_updates_off";
    public override string Name => "No Peer-to-Peer Update Uploads";
    public override string ShortDescription => "Stops Windows from uploading updates to other PCs over your connection while you play.";
    public override string Details => "Delivery Optimization can share downloaded Windows updates with other PCs, which uses your upload bandwidth in the background and can cause lag spikes. This makes Windows download updates directly from Microsoft only. Updates keep working normally.\n\nChanges:\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\DeliveryOptimization\\DODownloadMode = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Network", "Ping"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Windows\\DeliveryOptimization", "DODownloadMode", 0)
    ];
}

public sealed class ZdPowerPlanTweak : ZeroDelayTweakBase
{
    private static readonly Regex GuidPattern = new("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", RegexOptions.Compiled);

    public override string Key => "zd.power_plan";
    public override string Name => "Zero Delay Plus Power Plan";
    public override string ShortDescription => "Adds a low-latency power plan that stops USB, PCIe and CPU power saving from adding wake-up delay.";
    public override string Details => "Creates a separate \"Zero Delay Plus\" plan from Windows' Ultimate Performance or High performance plan, sets processor maximum and minimum state to 100%, PCIe ASPM off, disk idle off and USB selective suspend off on AC power, then makes it active. Revert switches back to the previous plan and removes the Zero Delay Plus plan.";
    public override TweakCategory Category => TweakCategory.Power;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "Uses more power. On laptops it only changes plugged-in behaviour, but it is optional there. Revert restores your previous power plan.";
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Power", "FPS", "Latency"];

    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        var active = await ctx.Shell.RunAsync("powercfg /getactivescheme", 20, ct).ConfigureAwait(false);
        if (!active.Success)
            throw new InvalidOperationException("Could not read the active power plan: " + active.Combined);
        var activeMatch = GuidPattern.Match(active.StdOut ?? string.Empty);
        if (!activeMatch.Success)
            throw new InvalidOperationException("Could not read the active power plan GUID.");
        var previous = activeMatch.Value.ToLowerInvariant();

        var script =
            "$ErrorActionPreference='Stop'; " +
            "$ult='e9a42b02-d5df-448d-aa00-03f14749eb61'; $high='8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c'; " +
            "$list = (& powercfg /list) -join \"`n\"; " +
            "$src = if ($list -match $ult) { $ult } else { $high }; " +
            "$out = (& powercfg /duplicatescheme $src) -join \"`n\"; " +
            "$m = [regex]::Match($out, '[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}'); " +
            "if (-not $m.Success) { throw 'Could not create the power plan.' }; " +
            "$g = $m.Value.ToLowerInvariant(); " +
            "& powercfg /changename $g 'Zero Delay Plus' 'Low-latency gaming plan created by Zero Delay Plus'; " +
            "& powercfg /setacvalueindex $g SUB_PROCESSOR PROCTHROTTLEMAX 100; " +
            "& powercfg /setacvalueindex $g SUB_PROCESSOR PROCTHROTTLEMIN 100; " +
            "& powercfg /setacvalueindex $g SUB_PCIEXPRESS ASPM 0; " +
            "& powercfg /setacvalueindex $g SUB_DISK DISKIDLE 0; " +
            "& powercfg /setacvalueindex $g 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 0; " +
            "& powercfg /setactive $g; " +
            "if ($LASTEXITCODE -ne 0) { throw 'Could not activate the power plan.' }; " +
            "Write-Output $g";

        var applied = await ctx.Shell.RunAsync(script, 90, ct).ConfigureAwait(false);
        if (!applied.Success)
            throw new InvalidOperationException("Could not create the power plan: " + applied.Combined);
        var createdMatch = GuidPattern.Match(applied.StdOut ?? string.Empty);
        if (!createdMatch.Success)
        {
            await ctx.Shell.RunAsync($"powercfg /setactive {previous}", 20, ct).ConfigureAwait(false);
            throw new InvalidOperationException("The power plan was created but its GUID could not be read.");
        }
        var created = createdMatch.Value.ToLowerInvariant();
        await ctx.AddUndoCommandAsync($"powercfg /setactive {previous}; if ($LASTEXITCODE -ne 0) {{ exit 1 }}; powercfg /delete {created}; exit $LASTEXITCODE", ct).ConfigureAwait(false);
        await ctx.SetDataAsync("powerPlanPrevious", previous, ct).ConfigureAwait(false);
        await ctx.SetDataAsync("powerPlanCreated", created, ct).ConfigureAwait(false);
    }
}

public sealed class ZdPowerThrottlingOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.power_throttling_off";
    public override string Name => "No CPU Power Throttling";
    public override string ShortDescription => "Stops Windows from forcing background apps (like Discord or OBS) onto slow, power-saving CPU cores.";
    public override string Details => "Power throttling saves battery by slowing down apps Windows thinks are in the background. That can make tools you rely on while gaming, such as voice chat, overlays and recording software, stutter or lag. Turning it off keeps every app running at full speed.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Control\\Power\\PowerThrottling\\PowerThrottlingOff = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Power;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Power", "FPS", "Smoothness"];
    protected override int? MinBuild => 16299;
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Control\\Power\\PowerThrottling", "PowerThrottlingOff", 1)
    ];
}

public sealed class ZdAnimationsOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.animations_off";
    public override string Name => "Instant Window Switching";
    public override string ShortDescription => "Removes the minimize / maximize animation, so windows and games appear the instant you switch to them.";
    public override string Details => "Every time you minimize, restore or Alt-Tab back into a windowed game, Windows plays a short zoom animation first. Turning it off makes switching feel immediate. Everything else looks the same. Applied instantly.\n\nChanges:\nHKCU\\Control Panel\\Desktop\\WindowMetrics\\MinAnimate = 0 (STRING)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Desktop & Visuals", "Responsiveness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        S(RegistryHive.CurrentUser, "Control Panel\\Desktop\\WindowMetrics", "MinAnimate", "0")
    ];
}

public sealed class ZdWidgetsOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.widgets_off";
    public override string Name => "No Widgets & News Feed";
    public override string ShortDescription => "Turns off the Widgets board and news feed, which load web content in the background.";
    public override string Details => "Widgets (Windows 11) and News and Interests (Windows 10) keep a web-based process running to refresh news, weather and ads. Turning them off frees memory and stops background network use. Set through official Windows policy settings.\n\nChanges:\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Dsh\\AllowNewsAndInterests = 0 (DWORD)\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\Windows Feeds\\EnableFeeds = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Background", "RAM", "No interruptions"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Dsh", "AllowNewsAndInterests", 0),
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Windows\\Windows Feeds", "EnableFeeds", 0)
    ];
}

public sealed class ZdEdgeBackgroundOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.edge_background_off";
    public override string Name => "Edge Stays Closed When Closed";
    public override string ShortDescription => "Stops Microsoft Edge from pre-loading at startup and running in the background after you close it.";
    public override string Details => "Edge's Startup Boost and background mode keep Edge processes running even when no Edge window is open. Turning both off frees memory and CPU for your games. Edge opens a moment slower the first time, but otherwise works the same.\n\nChanges:\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Edge\\StartupBoostEnabled = 0 (DWORD)\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Edge\\BackgroundModeEnabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "Edge's settings will show \"Your browser is managed by your organization\". That's normal for policy settings and goes away when you undo.";
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Background", "RAM", "No interruptions"];
    protected override string? RequiresKeyPath => "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\App Paths\\msedge.exe";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Edge", "StartupBoostEnabled", 0),
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Edge", "BackgroundModeEnabled", 0)
    ];
}

public sealed class ZdTipsOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.tips_off";
    public override string Name => "No Tips & Suggestions";
    public override string ShortDescription => "Stops Windows tip pop-ups and suggested-app notifications from interrupting you.";
    public override string Details => "Windows occasionally shows tips, \"get even more out of Windows\" prompts and app suggestions as notifications, sometimes while you're in a game. This turns those off. Normal notifications from your apps are not affected.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager\\SubscribedContent-338389Enabled = 0 (DWORD)\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager\\SoftLandingEnabled = 0 (DWORD)\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager\\SystemPaneSuggestionsEnabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Background", "RAM", "No interruptions"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager", "SubscribedContent-338389Enabled", 0),
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager", "SoftLandingEnabled", 0),
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager", "SystemPaneSuggestionsEnabled", 0)
    ];
}

public sealed class ZdLangHotkeyOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.lang_hotkey_off";
    public override string Name => "No Accidental Language Switch";
    public override string ShortDescription => "Stops Alt + Shift and Ctrl + Shift from switching your keyboard language or layout mid-game.";
    public override string Details => "In many games you hold Shift and press Alt or Ctrl constantly, which can suddenly switch your keyboard to another language or layout. This removes those shortcuts. You can still switch with Win + Space or from the taskbar.\n\nChanges:\nHKCU\\Keyboard Layout\\Toggle\\Hotkey = 3 (STRING)\nHKCU\\Keyboard Layout\\Toggle\\Language Hotkey = 3 (STRING)\nHKCU\\Keyboard Layout\\Toggle\\Layout Hotkey = 3 (STRING)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Mouse & Keyboard", "Input"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        S(RegistryHive.CurrentUser, "Keyboard Layout\\Toggle", "Hotkey", "3"),
        S(RegistryHive.CurrentUser, "Keyboard Layout\\Toggle", "Language Hotkey", "3"),
        S(RegistryHive.CurrentUser, "Keyboard Layout\\Toggle", "Layout Hotkey", "3")
    ];
}

public sealed class ZdNarratorHotkeyOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.narrator_hotkey_off";
    public override string Name => "No Narrator Shortcut";
    public override string ShortDescription => "Stops Win + Ctrl + Enter from accidentally starting Narrator, the screen reader, mid-game.";
    public override string Details => "Narrator starts talking over your game if you hit Win + Ctrl + Enter by accident. This only removes that shortcut. Narrator itself stays available in Settings › Accessibility.\n\nChanges:\nHKCU\\Software\\Microsoft\\Narrator\\NoRoam\\WinEnterLaunchEnabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Mouse & Keyboard", "Input"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Narrator\\NoRoam", "WinEnterLaunchEnabled", 0)
    ];
}

public sealed class ZdLlmnrOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.llmnr_off";
    public override string Name => "No Multicast Name Broadcasts";
    public override string ShortDescription => "Turns off LLMNR, an old name-lookup method that broadcasts to your whole network.";
    public override string Details => "Link-Local Multicast Name Resolution sends broadcast queries across your local network whenever normal DNS fails. Modern networks don't need it, and turning it off reduces chatter and closes a well-known security weak spot. Normal DNS and web browsing are unaffected.\n\nChanges:\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Windows NT\\DNSClient\\EnableMulticast = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Network", "Ping"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Windows NT\\DNSClient", "EnableMulticast", 0)
    ];
}

public sealed class ZdUpdateBandwidthTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.update_bandwidth";
    public override string Name => "Cap Background Update Speed";
    public override string ShortDescription => "Limits Windows Update background downloads to 30% of your bandwidth, so they can't flood your connection mid-game.";
    public override string Details => "Large Windows updates can download in the background at full speed and cause lag spikes. This caps background update downloads at 30% of available bandwidth. Updates still arrive, just a little more slowly.\n\nChanges:\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\DeliveryOptimization\\DOPercentageMaxBackgroundBandwidth = 30 (DWORD)";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Network", "Ping"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Windows\\DeliveryOptimization", "DOPercentageMaxBackgroundBandwidth", 30)
    ];
}

public sealed class ZdTaskbarAnimOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.taskbar_anim_off";
    public override string Name => "No Taskbar Animations";
    public override string ShortDescription => "Removes the slide and fade animations on taskbar buttons so they respond the instant you click.";
    public override string Details => "Taskbar buttons animate when apps open, close or get attention. Turning this off makes the taskbar snap instantly. Purely visual otherwise.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced\\TaskbarAnimations = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Desktop & Visuals", "Responsiveness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "TaskbarAnimations", 0)
    ];
}

public sealed class ZdSnapFlyoutOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.snap_flyout_off";
    public override string Name => "No Snap Layout Pop-up";
    public override string ShortDescription => "Stops the snap layouts panel from popping up when you hover over a window's maximize button.";
    public override string Details => "On Windows 11, hovering over the maximize button opens a layouts panel after a short delay, which can get in the way when you aim for the button. Snapping with Win + arrow keys and dragging to the edges still work.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced\\EnableSnapAssistFlyout = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Desktop & Visuals", "Responsiveness"];
    protected override int? MinBuild => 22000;
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "EnableSnapAssistFlyout", 0)
    ];
}

public sealed class ZdBgAppsOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.bg_apps_off";
    public override string Name => "No Background Store Apps";
    public override string ShortDescription => "Stops Microsoft Store apps from running in the background when you aren't using them.";
    public override string Details => "Store apps (Weather, Photos, Mail and others) can wake up in the background to refresh content. This stops that globally, freeing memory and CPU. Desktop programs like Discord and Steam are not affected.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\BackgroundAccessApplications\\GlobalUserDisabled = 1 (DWORD)\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Search\\BackgroundAppGlobalToggle = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "Store apps such as Mail or Calendar won't show notifications until you open them.";
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Background", "RAM", "No interruptions"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\BackgroundAccessApplications", "GlobalUserDisabled", 1),
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Search", "BackgroundAppGlobalToggle", 0)
    ];
}

public sealed class ZdNoAutoRestartTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.no_auto_restart";
    public override string Name => "No Forced Update Restarts";
    public override string ShortDescription => "Stops Windows Update from restarting your PC on its own while you're signed in.";
    public override string Details => "Windows can restart automatically to finish installing updates, even in the middle of a session. With this on, updates still download and install, but Windows waits for you to restart when it suits you.\n\nChanges:\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate\\AU\\NoAutoRebootWithLoggedOnUsers = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Background", "No interruptions"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate\\AU", "NoAutoRebootWithLoggedOnUsers", 1)
    ];
}

public sealed class ZdWebSearchOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.web_search_off";
    public override string Name => "Local-Only Start Search";
    public override string ShortDescription => "Stops Start menu search from sending what you type to Bing, so results are local and appear faster.";
    public override string Details => "By default, every search in the Start menu also queries Bing and mixes web results in. Turning web results off makes search faster and keeps your typing private. Searching your apps, files and settings works exactly the same.\n\nChanges:\nHKCU\\Software\\Policies\\Microsoft\\Windows\\Explorer\\DisableSearchBoxSuggestions = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Background", "RAM", "No interruptions"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Policies\\Microsoft\\Windows\\Explorer", "DisableSearchBoxSuggestions", 1)
    ];
}

public sealed class ZdCopilotOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.copilot_off";
    public override string Name => "No Copilot Sidebar";
    public override string ShortDescription => "Turns off the built-in Windows Copilot sidebar and its taskbar button.";
    public override string Details => "This uses the official Windows policy to turn off the Copilot sidebar that's built into Windows 11. The separate Copilot app from the Microsoft Store isn't affected, so you can still install and use that if you want it.\n\nChanges:\nHKCU\\Software\\Policies\\Microsoft\\Windows\\WindowsCopilot\\TurnOffWindowsCopilot = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Background", "RAM", "No interruptions"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Policies\\Microsoft\\Windows\\WindowsCopilot", "TurnOffWindowsCopilot", 1)
    ];
}

public sealed class ZdSilentAppsOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.silent_apps_off";
    public override string Name => "No Sponsored App Installs";
    public override string ShortDescription => "Stops Windows from silently installing suggested apps and games, such as promoted Store titles.";
    public override string Details => "Windows can automatically install sponsored apps and \"suggested\" games in the background. This turns that off. Apps that are already installed are not removed.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager\\SilentInstalledAppsEnabled = 0 (DWORD)\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager\\PreInstalledAppsEnabled = 0 (DWORD)\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager\\OemPreInstalledAppsEnabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Background", "RAM", "No interruptions"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager", "SilentInstalledAppsEnabled", 0),
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager", "PreInstalledAppsEnabled", 0),
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager", "OemPreInstalledAppsEnabled", 0)
    ];
}

public sealed class ZdAdIdOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.ad_id_off";
    public override string Name => "No Advertising ID";
    public override string ShortDescription => "Stops apps from using your Windows advertising ID to show you personalised ads.";
    public override string Details => "Windows gives each user an advertising ID that apps can use to track you across apps. Turning it off resets and disables it. You'll still see ads in some apps, just not personalised ones.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\AdvertisingInfo\\Enabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Privacy"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\AdvertisingInfo", "Enabled", 0)
    ];
}

public sealed class ZdTailoredOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.tailored_off";
    public override string Name => "No Tailored Experiences";
    public override string ShortDescription => "Stops Microsoft from using your diagnostic data to show personalised tips, ads and recommendations.";
    public override string Details => "Tailored experiences use your diagnostic data to personalise tips and offers across Windows. Turning it off doesn't change how Windows works, only what gets suggested to you.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Privacy\\TailoredExperiencesWithDiagnosticDataEnabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Privacy"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0)
    ];
}

public sealed class ZdActivityOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.activity_off";
    public override string Name => "No Activity History";
    public override string ShortDescription => "Stops Windows from recording which apps, files and sites you use and syncing that history.";
    public override string Details => "Activity history keeps a timeline of what you do on your PC and can upload it to your Microsoft account. Turning it off stops that logging and the background work it causes.\n\nChanges:\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\System\\EnableActivityFeed = 0 (DWORD)\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\System\\PublishUserActivities = 0 (DWORD)\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\System\\UploadUserActivities = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Privacy"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Windows\\System", "EnableActivityFeed", 0),
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Windows\\System", "PublishUserActivities", 0),
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Windows\\System", "UploadUserActivities", 0)
    ];
}

public sealed class ZdFeedbackOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.feedback_off";
    public override string Name => "No Feedback Prompts";
    public override string ShortDescription => "Stops Windows from popping up \"How likely are you to recommend Windows?\" style surveys.";
    public override string Details => "Windows occasionally asks for feedback through pop-up surveys. This sets their frequency to never. You can still send feedback yourself through the Feedback Hub.\n\nChanges:\nHKCU\\Software\\Microsoft\\Siuf\\Rules\\NumberOfSIUFInPeriod = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Privacy"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Siuf\\Rules", "NumberOfSIUFInPeriod", 0)
    ];
}

public sealed class ZdTypingDataOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.typing_data_off";
    public override string Name => "No Typing & Inking Collection";
    public override string ShortDescription => "Stops Windows from collecting what you type and write to build a personal dictionary.";
    public override string Details => "Windows can learn from your typing and handwriting to improve suggestions, and send samples to Microsoft. This turns off that collection. Spell check and autocorrect still work.\n\nChanges:\nHKCU\\Software\\Microsoft\\InputPersonalization\\RestrictImplicitTextCollection = 1 (DWORD)\nHKCU\\Software\\Microsoft\\InputPersonalization\\RestrictImplicitInkCollection = 1 (DWORD)\nHKCU\\Software\\Microsoft\\InputPersonalization\\TrainedDataStore\\HarvestContacts = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Privacy"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\InputPersonalization", "RestrictImplicitTextCollection", 1),
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\InputPersonalization", "RestrictImplicitInkCollection", 1),
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\InputPersonalization\\TrainedDataStore", "HarvestContacts", 0)
    ];
}

public sealed class ZdLangListOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.lang_list_off";
    public override string Name => "Hide Language List from Websites";
    public override string ShortDescription => "Stops websites from reading your installed language list to tailor their content.";
    public override string Details => "Windows lets websites see which languages you have installed. Hiding the list is a small privacy improvement. Sites fall back to your browser's language settings.\n\nChanges:\nHKCU\\Control Panel\\International\\User Profile\\HttpAcceptLanguageOptOut = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Privacy"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Control Panel\\International\\User Profile", "HttpAcceptLanguageOptOut", 1)
    ];
}

public sealed class ZdErrorReportingOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.error_reporting_off";
    public override string Name => "No Error Report Uploads";
    public override string ShortDescription => "Stops Windows from collecting and uploading crash reports to Microsoft in the background.";
    public override string Details => "When an app crashes, Windows Error Reporting gathers data and uploads it, which can briefly use CPU and disk right after a game crashes. Turning it off stops that. Crashes are still logged locally in Event Viewer.\n\nChanges:\nHKLM\\SOFTWARE\\Microsoft\\Windows\\Windows Error Reporting\\Disabled = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Privacy"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Microsoft\\Windows\\Windows Error Reporting", "Disabled", 1)
    ];
}

public sealed class ZdSvcDiagtrackTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.svc_diagtrack";
    public override string Name => "Telemetry Service";
    public override string ShortDescription => "Disables \"Connected User Experiences and Telemetry\", the service that uploads diagnostic data in the background.";
    public override string Details => "DiagTrack collects and sends diagnostic data. It isn't needed for Windows, updates or games. Disabling it stops it running in the background.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\DiagTrack\\Start = 4 (DWORD)";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Services", "RAM", "Boot time"];
    protected override string? RequiresKeyPath => "SYSTEM\\CurrentControlSet\\Services\\DiagTrack";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\DiagTrack", "Start", 4)
    ];
}

public sealed class ZdSvcDmwappushTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.svc_dmwappush";
    public override string Name => "Device Management Push Service";
    public override string ShortDescription => "Disables the WAP push routing service, which mainly supports diagnostic data and work-device management.";
    public override string Details => "dmwappushservice routes device-management messages and diagnostic data. Home users almost never need it. Leave it alone if your PC is managed by a school or workplace.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\dmwappushservice\\Start = 4 (DWORD)";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "Don't turn this off on a PC managed by your school or work.";
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Services", "RAM", "Boot time"];
    protected override string? RequiresKeyPath => "SYSTEM\\CurrentControlSet\\Services\\dmwappushservice";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\dmwappushservice", "Start", 4)
    ];
}

public sealed class ZdSvcMapsTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.svc_maps";
    public override string Name => "Offline Maps Manager";
    public override string ShortDescription => "Sets the Downloaded Maps Manager to start only when the Maps app needs it.";
    public override string Details => "MapsBroker starts automatically to keep offline maps updated. Switching it to Manual means it only runs when you open Maps, so it doesn't load at every startup.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\MapsBroker\\Start = 3 (DWORD)";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Services", "RAM", "Boot time"];
    protected override string? RequiresKeyPath => "SYSTEM\\CurrentControlSet\\Services\\MapsBroker";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\MapsBroker", "Start", 3)
    ];
}

public sealed class ZdSvcRetaildemoTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.svc_retaildemo";
    public override string Name => "Retail Demo Service";
    public override string ShortDescription => "Disables the service that's only used for store display PCs in demo mode.";
    public override string Details => "RetailDemo powers the shop-floor demo mode on display PCs. It has no use on your own PC.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\RetailDemo\\Start = 4 (DWORD)";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Services", "RAM", "Boot time"];
    protected override string? RequiresKeyPath => "SYSTEM\\CurrentControlSet\\Services\\RetailDemo";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\RetailDemo", "Start", 4)
    ];
}

public sealed class ZdSvcFaxTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.svc_fax";
    public override string Name => "Fax Service";
    public override string ShortDescription => "Disables the Windows fax service. You almost certainly don't send faxes from your gaming PC.";
    public override string Details => "The Fax service handles sending and receiving faxes through a fax modem. Disabling it simply means it can never start in the background.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\Fax\\Start = 4 (DWORD)";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Services", "RAM", "Boot time"];
    protected override string? RequiresKeyPath => "SYSTEM\\CurrentControlSet\\Services\\Fax";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\Fax", "Start", 4)
    ];
}

public sealed class ZdSvcTrkwksTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.svc_trkwks";
    public override string Name => "Link Tracking Client";
    public override string ShortDescription => "Sets Distributed Link Tracking to manual. It tracks shortcuts to files moved across network drives.";
    public override string Details => "TrkWks keeps shortcuts working when files move between NTFS drives on a network domain. On a home PC it rarely does anything. Manual means it only starts if something asks for it.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\TrkWks\\Start = 3 (DWORD)";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Services", "RAM", "Boot time"];
    protected override string? RequiresKeyPath => "SYSTEM\\CurrentControlSet\\Services\\TrkWks";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\TrkWks", "Start", 3)
    ];
}

public sealed class ZdSvcWmpnetworkTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.svc_wmpnetwork";
    public override string Name => "Media Player Network Sharing";
    public override string ShortDescription => "Disables Windows Media Player's library sharing service, which streams your media to other devices.";
    public override string Details => "WMPNetworkSvc shares your Windows Media Player library over the network. If you don't stream music or videos from this PC to other devices, it isn't needed.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\WMPNetworkSvc\\Start = 4 (DWORD)";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Services", "RAM", "Boot time"];
    protected override string? RequiresKeyPath => "SYSTEM\\CurrentControlSet\\Services\\WMPNetworkSvc";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\WMPNetworkSvc", "Start", 4)
    ];
}

public sealed class ZdSvcSpoolerTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.svc_spooler";
    public override string Name => "Print Spooler";
    public override string ShortDescription => "Disables printing support. Only turn this on if you never print from this PC.";
    public override string Details => "The Print Spooler runs all the time to manage printers. If you never print, disabling it frees a little memory and removes a service that has had security issues in the past.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\Spooler\\Start = 4 (DWORD)";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "You won't be able to print until you undo this.";
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Services", "RAM", "Boot time"];
    protected override string? RequiresKeyPath => "SYSTEM\\CurrentControlSet\\Services\\Spooler";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\Spooler", "Start", 4)
    ];
}

public sealed class ZdSnapDefaultOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.snap_default_off";
    public override string Name => "No Cursor Jump to Buttons";
    public override string ShortDescription => "Stops the cursor from leaping onto the default button whenever a dialog box opens.";
    public override string Details => "With \"Snap To\" on, every new dialog yanks your cursor to its OK button, which can make you click something by accident when a prompt appears mid-game. This keeps the cursor exactly where you left it.\n\nChanges:\nHKCU\\Control Panel\\Mouse\\SnapToDefaultButton = 0 (STRING)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Mouse & Keyboard", "Input"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        S(RegistryHive.CurrentUser, "Control Panel\\Mouse", "SnapToDefaultButton", "0")
    ];
}

public sealed class ZdPrtscSnipOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.prtsc_snip_off";
    public override string Name => "PrtSc Won't Open Snipping Tool";
    public override string ShortDescription => "Stops the Print Screen key from freezing the screen with the Snipping Tool overlay.";
    public override string Details => "On recent Windows builds, Print Screen opens the Snipping Tool overlay, which steals focus from fullscreen games. With this off, Print Screen goes back to copying the screen silently, and games or capture tools that bind the key get it directly.\n\nChanges:\nHKCU\\Control Panel\\Keyboard\\PrintScreenKeyForSnippingEnabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Mouse & Keyboard", "Input"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Control Panel\\Keyboard", "PrintScreenKeyForSnippingEnabled", 0)
    ];
}

public sealed class ZdHwkbSuggestOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.hwkb_suggest_off";
    public override string Name => "No Typing Suggestion Pop-ups";
    public override string ShortDescription => "Stops text suggestions from popping up above what you type on a physical keyboard.";
    public override string Details => "Windows can show a strip of word suggestions while you type on a hardware keyboard. It's easy to trigger by accident in chat boxes and can cover part of the screen. This turns it off. Spell check is unaffected.\n\nChanges:\nHKCU\\Software\\Microsoft\\input\\Settings\\EnableHwkbTextPrediction = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Mouse & Keyboard", "Input"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\input\\Settings", "EnableHwkbTextPrediction", 0)
    ];
}

public sealed class ZdMoreHotkeysOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.more_hotkeys_off";
    public override string Name => "No Mouse Keys & High Contrast Shortcuts";
    public override string ShortDescription => "Stops Left Alt + Left Shift + Num Lock / PrtSc from switching on Mouse Keys or High Contrast mid-game.";
    public override string Details => "Gamers hold Alt and Shift constantly. Add Num Lock or Print Screen and Windows can switch on Mouse Keys or flip the whole screen to High Contrast. This only removes those two shortcuts. Both features stay available in Settings › Accessibility.\n\nChanges:\nHKCU\\Control Panel\\Accessibility\\MouseKeys\\Flags = 58 (STRING)\nHKCU\\Control Panel\\Accessibility\\HighContrast\\Flags = 122 (STRING)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Mouse & Keyboard", "Input"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        S(RegistryHive.CurrentUser, "Control Panel\\Accessibility\\MouseKeys", "Flags", "58"),
        S(RegistryHive.CurrentUser, "Control Panel\\Accessibility\\HighContrast", "Flags", "122")
    ];
}

public sealed class ZdNumlockOnTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.numlock_on";
    public override string Name => "Num Lock On at Sign-in";
    public override string ShortDescription => "Turns Num Lock on automatically when you sign in, so the number pad always works.";
    public override string Details => "Windows often starts with Num Lock off, so keybinds and PINs on the number pad don't register until you press it. This sets Num Lock on for your account at every sign-in.\n\nChanges:\nHKCU\\Control Panel\\Keyboard\\InitialKeyboardIndicators = 2 (STRING)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Mouse & Keyboard", "Input"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        S(RegistryHive.CurrentUser, "Control Panel\\Keyboard", "InitialKeyboardIndicators", "2")
    ];
}

public sealed class ZdGamebarTipsOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.gamebar_tips_off";
    public override string Name => "No Game Bar Start-up Tips";
    public override string ShortDescription => "Stops the \"Press Win + G to open Game Bar\" tip from appearing when a game launches.";
    public override string Details => "Game Bar can show a small tip panel over a game when it starts. It's a distraction, and on some systems it briefly interrupts fullscreen. This turns the tip off. Game Bar still opens with Win + G.\n\nChanges:\nHKCU\\Software\\Microsoft\\GameBar\\ShowStartupPanel = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Gaming", "FPS", "Smoothness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\GameBar", "ShowStartupPanel", 0)
    ];
}

public sealed class ZdReplayBufferOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.replay_buffer_off";
    public override string Name => "No Instant Replay Buffer";
    public override string ShortDescription => "Stops Game Bar from keeping a rolling recording of the last few minutes of gameplay.";
    public override string Details => "Historical capture keeps the last 30 seconds or more of gameplay in memory so you can save a clip after something happens. That means continuous video encoding while you play. This turns the buffer off. You can still record manually with Win + Alt + R.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\GameDVR\\HistoricalCaptureEnabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Gaming", "FPS", "Smoothness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\GameDVR", "HistoricalCaptureEnabled", 0)
    ];
}

public sealed class ZdGameDvrPolicyTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.game_dvr_policy";
    public override string Name => "Game Recording Off for All Users";
    public override string ShortDescription => "Uses the official Windows policy to switch Game Bar recording off for every account on this PC.";
    public override string Details => "Stop Background Recording only affects your own account. This machine-wide policy turns Windows game recording and broadcasting off for everyone, so a sibling's or second account's settings can't turn it back on.\n\nChanges:\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\GameDVR\\AllowGameDVR = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "Game Bar's capture widget won't work for any account until you undo this. NVIDIA / AMD recording is not affected.";
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Gaming", "FPS", "Smoothness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Windows\\GameDVR", "AllowGameDVR", 0)
    ];
}

public sealed class ZdWindowedOptTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.windowed_opt";
    public override string Name => "Optimizations for Windowed Games";
    public override string ShortDescription => "Upgrades older DirectX 10/11 games running windowed or borderless to the modern low-latency presentation model.";
    public override string Details => "Windows 11 can switch windowed and borderless games to the flip presentation model, which lowers latency and enables features like Auto HDR and variable refresh rate in windowed mode. This turns that on globally. Games that already use flip model are unaffected.\n\nChanges:\nHKCU\\Software\\Microsoft\\DirectX\\UserGpuPreferences\\DirectXUserGlobalSettings = SwapEffectUpgradeEnable=1; (STRING)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "This replaces Windows' other global graphics preferences (such as Auto HDR) with this single setting. Undo restores them exactly.";
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Gaming", "Latency"];
    protected override int? MinBuild => 22000;
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        S(RegistryHive.CurrentUser, "Software\\Microsoft\\DirectX\\UserGpuPreferences", "DirectXUserGlobalSettings", "SwapEffectUpgradeEnable=1;")
    ];
}

public sealed class ZdMpoOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.mpo_off";
    public override string Name => "Fix Flicker & Stutter (No MPO)";
    public override string ShortDescription => "Turns off Multi-Plane Overlay, a fix NVIDIA recommends for flickering, black screens or stutter with multiple monitors.";
    public override string Details => "Multi-Plane Overlay lets the GPU compose some windows in hardware. On some driver and monitor combinations it causes flicker, brief black screens or stutter, especially with a video playing on a second screen. NVIDIA's documented fix is this Desktop Window Manager setting. Only use it if you see those symptoms.\n\nChanges:\nHKLM\\SOFTWARE\\Microsoft\\Windows\\Dwm\\OverlayTestMode = 5 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "Only helps if you actually have flicker or stutter. Some newer Windows 11 builds ignore it.";
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Gaming", "Fix", "Smoothness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Microsoft\\Windows\\Dwm", "OverlayTestMode", 5)
    ];
}

public sealed class ZdDnsNegCacheOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.dns_neg_cache_off";
    public override string Name => "Don't Cache Failed DNS Lookups";
    public override string ShortDescription => "Stops Windows from remembering failed lookups, so a server that was briefly unreachable works again right away.";
    public override string Details => "When a name lookup fails, Windows caches the failure for a while and keeps reporting the server as unreachable even after it's back. With this off, Windows retries immediately. Successful lookups are still cached normally.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\Dnscache\\Parameters\\MaxNegativeCacheTtl = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Network", "Ping"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\Dnscache\\Parameters", "MaxNegativeCacheTtl", 0)
    ];
}

public sealed class ZdSmbThrottleOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.smb_throttle_off";
    public override string Name => "Full-Speed Network File Copies";
    public override string ShortDescription => "Stops Windows from throttling file copies to and from network shares and NAS drives.";
    public override string Details => "The SMB client can deliberately slow transfers on high-latency links. On a home network that just makes copying game installs or videos from a NAS slower. This turns the throttling off.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\LanmanWorkstation\\Parameters\\DisableBandwidthThrottling = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Network", "Ping"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\LanmanWorkstation\\Parameters", "DisableBandwidthThrottling", 1)
    ];
}

public sealed class ZdUpdateFgBandwidthTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.update_fg_bandwidth";
    public override string Name => "Cap Foreground Update Speed";
    public override string ShortDescription => "Limits Windows Update to 60% of your bandwidth even when you start an update yourself.";
    public override string Details => "Updates you start manually download at full speed and can starve a game or a call running at the same time. This caps them at 60% of available bandwidth, leaving room for everything else.\n\nChanges:\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\DeliveryOptimization\\DOPercentageMaxForegroundBandwidth = 60 (DWORD)";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Network", "Ping"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Windows\\DeliveryOptimization", "DOPercentageMaxForegroundBandwidth", 60)
    ];
}

public sealed class ZdMdnsOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.mdns_off";
    public override string Name => "No mDNS Broadcasts";
    public override string ShortDescription => "Stops Windows' built-in multicast DNS responder from announcing your PC on the local network.";
    public override string Details => "Multicast DNS lets devices find each other by name without a DNS server. It adds constant small broadcasts to your network. Turn it off if you don't cast to smart TVs or find printers by name from this PC.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\Dnscache\\Parameters\\EnableMDNS = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "Casting to some TVs and discovering some printers may stop working until you undo this.";
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Network", "Ping"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\Dnscache\\Parameters", "EnableMDNS", 0)
    ];
}

public sealed class ZdSmartDnsOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.smart_dns_off";
    public override string Name => "One DNS Query at a Time";
    public override string ShortDescription => "Stops Windows from sending every DNS lookup out over all network adapters at once.";
    public override string Details => "Smart multi-homed name resolution sends each lookup over every connected adapter (Wi-Fi, Ethernet, VPN) and takes the fastest answer. That adds duplicate traffic and can leak lookups outside a VPN. With this off, Windows uses your preferred adapter.\n\nChanges:\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Windows NT\\DNSClient\\DisableSmartNameResolution = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Network", "Ping"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Windows NT\\DNSClient", "DisableSmartNameResolution", 1)
    ];
}

public sealed class ZdTcpTimedWaitTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.tcp_timed_wait";
    public override string Name => "Faster Port Reuse";
    public override string ShortDescription => "Frees closed network connections after 30 seconds instead of up to 2 minutes.";
    public override string Details => "After a TCP connection closes, Windows keeps its port reserved for a while in case late packets arrive. Shortening this to 30 seconds, the lowest value Microsoft documents, helps launchers and apps that open many connections quickly.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\Tcpip\\Parameters\\TcpTimedWaitDelay = 30 (DWORD)";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Network", "Ping"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\Tcpip\\Parameters", "TcpTimedWaitDelay", 30)
    ];
}

public sealed class ZdHibernateOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.hibernate_off";
    public override string Name => "No Hibernation";
    public override string ShortDescription => "Turns hibernation off and frees the hidden hiberfil.sys file, which can be many gigabytes on your system drive.";
    public override string Details => "Hibernation saves memory to a file the size of a large part of your RAM. Desktops rarely use it. Turning it off reclaims that disk space after a restart. Sleep still works. Fast Startup also turns off, since it relies on hibernation.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Control\\Power\\HibernateEnabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Power;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "Laptops won't be able to hibernate when the battery runs low until you undo this.";
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Power", "Storage", "Boot time"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Control\\Power", "HibernateEnabled", 0)
    ];
}

public sealed class ZdUsbSuspendOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.usb_suspend_off";
    public override string Name => "USB Devices Never Sleep";
    public override string ShortDescription => "Stops Windows from putting USB devices to sleep on any power plan, so your mouse and headset never take time to wake.";
    public override string Details => "The Zero Delay Plus power plan turns USB selective suspend off for itself. This is the global switch, which keeps it off whichever plan you use. Your mouse, keyboard and USB audio never have to wake up before responding.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\USB\\DisableSelectiveSuspend = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Power;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Power", "Input", "Latency"];
    protected override string? RequiresKeyPath => "SYSTEM\\CurrentControlSet\\Services\\USB";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\USB", "DisableSelectiveSuspend", 1)
    ];
}

public sealed class ZdMaintWakeOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.maint_wake_off";
    public override string Name => "No Wake-ups for Maintenance";
    public override string ShortDescription => "Stops Windows from waking your PC in the middle of the night to run automatic maintenance.";
    public override string Details => "Automatic maintenance (disk optimization, scans and updates) can wake a sleeping PC, typically around 2 AM. This stops the wake-ups. Maintenance still runs whenever the PC is on and idle.\n\nChanges:\nHKLM\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Schedule\\Maintenance\\WakeUp = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Power;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Power", "Latency"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Schedule\\Maintenance", "WakeUp", 0)
    ];
}

public sealed class ZdPagingExecOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.paging_exec_off";
    public override string Name => "Keep Windows Core in RAM";
    public override string ShortDescription => "Stops Windows from paging its own kernel and drivers out to disk, so they never have to be read back mid-game.";
    public override string Details => "By default Windows may move parts of the kernel and drivers to the page file when memory gets tight, and reading them back later causes a hitch. With 16 GB or more of RAM there's plenty of room to keep them resident.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Control\\Session Manager\\Memory Management\\DisablePagingExecutive = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "Best on PCs with 16 GB of RAM or more.";
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "System & Memory", "Smoothness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Control\\Session Manager\\Memory Management", "DisablePagingExecutive", 1)
    ];
}

public sealed class ZdFthOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.fth_off";
    public override string Name => "No Fault Tolerant Heap";
    public override string ShortDescription => "Stops Windows from permanently slowing down a game's memory handling after it crashes a few times.";
    public override string Details => "When an app crashes repeatedly, the Fault Tolerant Heap quietly applies compatibility fixes to it that make memory allocation slower, and they stay applied. Turning it off keeps games running at full speed. Crashes themselves aren't hidden.\n\nChanges:\nHKLM\\SOFTWARE\\Microsoft\\FTH\\Enabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "System & Memory", "FPS"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Microsoft\\FTH", "Enabled", 0)
    ];
}

public sealed class ZdVerboseStatusTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.verbose_status";
    public override string Name => "Detailed Start-up Messages";
    public override string ShortDescription => "Shows what Windows is actually doing during sign-in, sign-out and shutdown instead of just \"Please wait\".";
    public override string Details => "If start-up or shutdown seems slow, detailed messages show which step it's stuck on, such as a group policy or a service. Purely informational.\n\nChanges:\nHKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Policies\\System\\VerboseStatus = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "System & Memory", "Responsiveness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Policies\\System", "VerboseStatus", 1)
    ];
}

public sealed class ZdDuckingOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.ducking_off";
    public override string Name => "No Automatic Volume Ducking";
    public override string ShortDescription => "Stops Windows from turning your game down whenever a voice call or chat app uses the microphone.";
    public override string Details => "By default Windows lowers other sounds by 80% during \"communications activity\", so a Discord call can make your game suddenly quiet. This tells Windows to leave volumes alone.\n\nChanges:\nHKCU\\Software\\Microsoft\\Multimedia\\Audio\\UserDuckingPreference = 3 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Audio", "No interruptions"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Multimedia\\Audio", "UserDuckingPreference", 3)
    ];
}

public sealed class ZdStartupSoundOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.startup_sound_off";
    public override string Name => "No Start-up Sound";
    public override string ShortDescription => "Silences the Windows start-up chime.";
    public override string Details => "Turns off the sound that plays when Windows starts. Handy if your headset is always on and the volume is up.\n\nChanges:\nHKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Authentication\\LogonUI\\BootAnimation\\DisableStartupSound = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Audio"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Authentication\\LogonUI\\BootAnimation", "DisableStartupSound", 1)
    ];
}

public sealed class ZdNotifSoundOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.notif_sound_off";
    public override string Name => "Silent Notifications";
    public override string ShortDescription => "Keeps notification banners but mutes their sounds, so pings don't cut through your game audio.";
    public override string Details => "Every notification plays a sound by default, which is easy to mistake for an in-game cue. This mutes notification sounds globally. Notifications themselves still appear.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Notifications\\Settings\\NOC_GLOBAL_SETTING_ALLOW_NOTIFICATION_SOUND = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Audio", "No interruptions"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Notifications\\Settings", "NOC_GLOBAL_SETTING_ALLOW_NOTIFICATION_SOUND", 0)
    ];
}

public sealed class ZdBtAbsVolumeOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.bt_abs_volume_off";
    public override string Name => "Separate Bluetooth Volume";
    public override string ShortDescription => "Gives Bluetooth headphones their own volume, fixing headsets that are too quiet even at 100%.";
    public override string Details => "Absolute Volume ties Windows' volume slider to the headset's own volume. With some headsets that caps the maximum level or makes volume jump. Turning it off lets Windows and the headset adjust volume independently.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Control\\Bluetooth\\Audio\\AVRCP\\CT\\DisableAbsoluteVolume = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Audio"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Control\\Bluetooth\\Audio\\AVRCP\\CT", "DisableAbsoluteVolume", 1)
    ];
}

public sealed class ZdDvrAudioOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.dvr_audio_off";
    public override string Name => "Game Bar Doesn't Capture Audio";
    public override string ShortDescription => "Stops Game Bar captures from recording game audio and your microphone.";
    public override string Details => "If you keep Game Bar recording available, this makes it record video only. That saves a little encoding work and keeps your voice out of clips you didn't mean to share.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\GameDVR\\AudioCaptureEnabled = 0 (DWORD)\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\GameDVR\\MicrophoneCaptureEnabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Audio"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\GameDVR", "AudioCaptureEnabled", 0),
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\GameDVR", "MicrophoneCaptureEnabled", 0)
    ];
}

public sealed class ZdAeroPeekOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.aero_peek_off";
    public override string Name => "No Peek at Desktop";
    public override string ShortDescription => "Stops all your windows going see-through when the mouse lands on the bottom-right corner of the taskbar.";
    public override string Details => "Aero Peek fades every window to glass when you hover over the far corner of the taskbar, which is easy to do by accident when going for the clock or notifications. This turns the hover effect off. Clicking the corner still shows the desktop.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\DWM\\EnableAeroPeek = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Desktop & Visuals", "Responsiveness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\DWM", "EnableAeroPeek", 0)
    ];
}

public sealed class ZdIconShadowOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.icon_shadow_off";
    public override string Name => "Crisp Desktop Icon Labels";
    public override string ShortDescription => "Removes the drop shadow behind desktop icon text for sharper labels and a little less drawing work.";
    public override string Details => "Windows draws a soft shadow under every desktop icon label. Turning it off gives clean, sharp text and removes one more effect the compositor has to draw.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced\\ListviewShadow = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Desktop & Visuals", "Responsiveness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "ListviewShadow", 0)
    ];
}

public sealed class ZdAlphaSelectOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.alpha_select_off";
    public override string Name => "Solid Selection Rectangle";
    public override string ShortDescription => "Draws the click-and-drag selection box as a simple outline instead of a translucent blue fill.";
    public override string Details => "The translucent selection rectangle is blended in real time as you drag. A plain outline is simpler and snappier when selecting lots of files.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced\\ListviewAlphaSelect = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Desktop & Visuals", "Responsiveness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "ListviewAlphaSelect", 0)
    ];
}

public sealed class ZdWallpaperQualityTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.wallpaper_quality";
    public override string Name => "Full-Quality Wallpaper";
    public override string ShortDescription => "Stops Windows from recompressing your wallpaper to 85% JPEG quality, so it stays sharp with no artifacts.";
    public override string Details => "Windows quietly recompresses JPEG wallpapers, which adds blockiness and banding, most visible on gradients and high-resolution screens. This keeps them at 100% quality. Set your wallpaper again afterwards to see the difference.\n\nChanges:\nHKCU\\Control Panel\\Desktop\\JPEGImportQuality = 100 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Desktop & Visuals", "Responsiveness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Control Panel\\Desktop", "JPEGImportQuality", 100)
    ];
}

public sealed class ZdDarkModeTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.dark_mode";
    public override string Name => "Dark Mode Everywhere";
    public override string ShortDescription => "Switches Windows and your apps to dark mode, easier on the eyes in a dark room between matches.";
    public override string Details => "Sets both the Windows theme (taskbar, Start, Action Center) and the app theme to dark. Apps that follow the system theme switch automatically.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize\\AppsUseLightTheme = 0 (DWORD)\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize\\SystemUsesLightTheme = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Desktop & Visuals", "Responsiveness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize", "AppsUseLightTheme", 0),
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize", "SystemUsesLightTheme", 0)
    ];
}

public sealed class ZdShowExtensionsTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.show_extensions";
    public override string Name => "Show File Extensions";
    public override string ShortDescription => "Always shows the file type at the end of file names, such as .exe, .zip or .png.";
    public override string Details => "Hidden extensions make \"cheats.txt.exe\" look like a harmless text file. Seeing the real extension is a simple, effective protection against disguised malware, and makes it clear what you're opening.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced\\HideFileExt = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Explorer & Taskbar", "Responsiveness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "HideFileExt", 0)
    ];
}

public sealed class ZdLaunchThisPcTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.launch_this_pc";
    public override string Name => "Explorer Opens to This PC";
    public override string ShortDescription => "File Explorer opens straight to your drives instead of Home / Quick access.";
    public override string Details => "Opening to This PC shows your drives and free space right away, and skips loading recent and frequent file lists, so Explorer opens a little faster.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced\\LaunchTo = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Explorer & Taskbar", "Responsiveness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "LaunchTo", 1)
    ];
}

public sealed class ZdQuickAccessPrivateTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.quick_access_private";
    public override string Name => "No Recent Files in Explorer";
    public override string ShortDescription => "Stops File Explorer from listing your recently opened files and frequent folders.";
    public override string Details => "Explorer's Home page lists files and folders you've used recently, which anyone looking at your screen (or your stream) can see. This hides those lists. Pinned folders stay.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\ShowRecent = 0 (DWORD)\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\ShowFrequent = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Explorer & Taskbar", "Responsiveness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer", "ShowRecent", 0),
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer", "ShowFrequent", 0)
    ];
}

public sealed class ZdFolderDiscoveryOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.folder_discovery_off";
    public override string Name => "Faster Folder Loading";
    public override string ShortDescription => "Stops Explorer from scanning folder contents to guess their type, the cause of slow-loading Downloads folders.";
    public override string Details => "Explorer inspects files in each folder to decide whether to show it as Pictures, Music or Documents. In big folders that scan makes the green loading bar crawl. This makes every folder open as a general folder, instantly.\n\nChanges:\nHKCU\\Software\\Classes\\Local Settings\\Software\\Microsoft\\Windows\\Shell\\Bags\\AllFolders\\Shell\\FolderType = NotSpecified (STRING)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Explorer & Taskbar", "Responsiveness", "Fix"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        S(RegistryHive.CurrentUser, "Software\\Classes\\Local Settings\\Software\\Microsoft\\Windows\\Shell\\Bags\\AllFolders\\Shell", "FolderType", "NotSpecified")
    ];
}

public sealed class ZdTaskbarEndTaskTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.taskbar_end_task";
    public override string Name => "End Task from the Taskbar";
    public override string ShortDescription => "Adds \"End task\" to the taskbar right-click menu, so you can kill a frozen game without opening Task Manager.";
    public override string Details => "A built-in Windows 11 developer setting. Right-click any app on the taskbar and choose End task to force-close it immediately, which is ideal for a game that's stuck in fullscreen.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced\\TaskbarDeveloperSettings\\TaskbarEndTask = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Explorer & Taskbar", "Responsiveness"];
    protected override int? MinBuild => 22631;
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced\\TaskbarDeveloperSettings", "TaskbarEndTask", 1)
    ];
}

public sealed class ZdExplorerSeparateTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.explorer_separate";
    public override string Name => "Explorer Windows in Own Process";
    public override string ShortDescription => "Runs File Explorer windows separately from the taskbar, so a hung folder can't freeze your taskbar and Start menu.";
    public override string Details => "Normally every Explorer window shares one process with the taskbar and desktop. If a network drive or bad file hangs a window, the taskbar freezes too. This isolates them. Uses a little more memory.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced\\SeparateProcess = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Explorer & Taskbar", "Responsiveness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "SeparateProcess", 1)
    ];
}

public sealed class ZdClockSecondsTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.clock_seconds";
    public override string Name => "Seconds on the Taskbar Clock";
    public override string ShortDescription => "Shows seconds on the taskbar clock, handy for timers, drops and respawns.";
    public override string Details => "Adds seconds to the clock in the corner of the taskbar. Windows 11 supports this natively. It updates once a second, so it uses a tiny bit more power.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced\\ShowSecondsInSystemClock = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Explorer & Taskbar", "Responsiveness"];
    protected override int? MinBuild => 22621;
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "ShowSecondsInSystemClock", 1)
    ];
}

public sealed class ZdNeverCombineTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.never_combine";
    public override string Name => "Never Combine Taskbar Buttons";
    public override string ShortDescription => "Shows every open window as its own labelled taskbar button, so switching takes one click instead of two.";
    public override string Details => "With grouped buttons you hover, wait for the previews, then click. With labels and no grouping, each window is one click away.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced\\TaskbarGlomLevel = 2 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Explorer & Taskbar", "Responsiveness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "TaskbarGlomLevel", 2)
    ];
}

public sealed class ZdStartRecsOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.start_recs_off";
    public override string Name => "No Start Menu Promotions";
    public override string ShortDescription => "Removes tips, app promotions and \"new\" shortcuts from the Start menu's Recommended section.";
    public override string Details => "Windows 11 can use the Recommended area of Start to promote apps and features. This turns those promotions off. Your own recent files still show unless you hide them separately.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced\\Start_IrisRecommendations = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Explorer & Taskbar", "Responsiveness"];
    protected override int? MinBuild => 22000;
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "Start_IrisRecommendations", 0)
    ];
}

public sealed class ZdStartAccountOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.start_account_off";
    public override string Name => "No Account Nags in Start";
    public override string ShortDescription => "Stops the Start menu from badging your profile picture with Microsoft account and backup reminders.";
    public override string Details => "Windows 11 shows notifications on your account picture in Start, urging you to sign in, back up or finish setting up. This turns those badges off.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced\\Start_AccountNotifications = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Explorer & Taskbar", "Responsiveness"];
    protected override int? MinBuild => 22621;
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "Start_AccountNotifications", 0)
    ];
}

public sealed class ZdFullPathTitleTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.full_path_title";
    public override string Name => "Full Path in Explorer Title";
    public override string ShortDescription => "Shows the full folder path, such as C:\\Games\\Steam, in the Explorer window title instead of just the folder name.";
    public override string Details => "Makes it obvious exactly where you are when you have several Explorer windows open or are hunting for a game's config folder.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\CabinetState\\FullPath = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Explorer & Taskbar", "Responsiveness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\CabinetState", "FullPath", 1)
    ];
}

public sealed class ZdCompactModeTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.compact_mode";
    public override string Name => "Compact File Explorer";
    public override string ShortDescription => "Tightens the spacing between items in File Explorer so more files fit on screen.";
    public override string Details => "Windows 11 adds touch-friendly padding between files and folders. Compact view brings back the denser Windows 10 layout, better for mouse and keyboard.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced\\UseCompactMode = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Explorer & Taskbar", "Responsiveness"];
    protected override int? MinBuild => 22000;
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "UseCompactMode", 1)
    ];
}

public sealed class ZdLockscreenFunOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.lockscreen_fun_off";
    public override string Name => "No Lock Screen Tips & Facts";
    public override string ShortDescription => "Removes the \"fun facts\", tips and promotions overlaid on the lock screen.";
    public override string Details => "The lock screen can download and show trivia, tips and suggestions over your background picture. This turns them off. Your lock screen picture stays the same.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager\\RotatingLockScreenOverlayEnabled = 0 (DWORD)\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager\\SubscribedContent-338387Enabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Background", "RAM", "No interruptions"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager", "RotatingLockScreenOverlayEnabled", 0),
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager", "SubscribedContent-338387Enabled", 0)
    ];
}

public sealed class ZdSettingsSuggestOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.settings_suggest_off";
    public override string Name => "No Suggestions in Settings";
    public override string ShortDescription => "Stops the Settings app from showing suggested content and promotions.";
    public override string Details => "Settings can display suggested features, apps and Microsoft services at the top of pages. This turns that content off. All settings remain where they are.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager\\SubscribedContent-338393Enabled = 0 (DWORD)\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager\\SubscribedContent-353694Enabled = 0 (DWORD)\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager\\SubscribedContent-353696Enabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Background", "RAM", "No interruptions"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager", "SubscribedContent-338393Enabled", 0),
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager", "SubscribedContent-353694Enabled", 0),
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager", "SubscribedContent-353696Enabled", 0)
    ];
}

public sealed class ZdWelcomeOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.welcome_off";
    public override string Name => "No \"What's New\" Screen";
    public override string ShortDescription => "Stops Windows from showing a full-screen welcome / what's new experience after updates.";
    public override string Details => "After some updates Windows shows a full-screen \"Welcome\" or \"What's new\" page on sign-in before you can use your PC. This turns it off.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager\\SubscribedContent-310093Enabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Background", "RAM", "No interruptions"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager", "SubscribedContent-310093Enabled", 0)
    ];
}

public sealed class ZdCortanaOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.cortana_off";
    public override string Name => "No Cortana";
    public override string ShortDescription => "Uses the official policy to turn Cortana off so it never runs in the background.";
    public override string Details => "Cortana is retired on most systems but can still be present and start in the background on Windows 10. This policy turns it off completely. Windows Search keeps working.\n\nChanges:\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\Windows Search\\AllowCortana = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Background", "RAM", "No interruptions"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Windows\\Windows Search", "AllowCortana", 0)
    ];
}

public sealed class ZdMapsUpdateOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.maps_update_off";
    public override string Name => "No Automatic Map Downloads";
    public override string ShortDescription => "Stops Windows from automatically downloading updates for offline maps in the background.";
    public override string Details => "If offline maps were ever downloaded, Windows keeps updating them automatically, sometimes hundreds of megabytes. This stops the automatic updates. You can still update maps manually in Settings.\n\nChanges:\nHKLM\\SYSTEM\\Maps\\AutoUpdateEnabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Background", "RAM", "No interruptions"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\Maps", "AutoUpdateEnabled", 0)
    ];
}

public sealed class ZdEdgeSidebarOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.edge_sidebar_off";
    public override string Name => "No Edge Sidebar";
    public override string ShortDescription => "Turns off the Edge sidebar, which loads Copilot, shopping and tools panels alongside every page.";
    public override string Details => "The sidebar keeps extra web panels ready to go, which uses memory. This uses Edge's official policy to turn it off.\n\nChanges:\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Edge\\HubsSidebarEnabled = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "Edge's settings will show \"Your browser is managed by your organization\". That's normal for policy settings and goes away when you undo.";
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Background", "RAM", "No interruptions"];
    protected override string? RequiresKeyPath => "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\App Paths\\msedge.exe";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Edge", "HubsSidebarEnabled", 0)
    ];
}

public sealed class ZdOnlineTipsOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.online_tips_off";
    public override string Name => "No Online Tips in Settings";
    public override string ShortDescription => "Stops Settings from downloading tips and help content from Microsoft's servers.";
    public override string Details => "Settings pages can fetch online tips and help articles in the background. This official policy turns that off. Settings work exactly the same.\n\nChanges:\nHKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer\\AllowOnlineTips = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Background", "RAM", "No interruptions"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer", "AllowOnlineTips", 0)
    ];
}

public sealed class ZdRecallOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.recall_off";
    public override string Name => "No Recall Snapshots";
    public override string ShortDescription => "Stops Windows Recall from taking snapshots of your screen on Copilot+ PCs.";
    public override string Details => "Recall periodically saves snapshots of everything on screen so you can search it later. This official policy turns snapshot saving off. On PCs without Recall it simply has no effect.\n\nChanges:\nHKCU\\Software\\Policies\\Microsoft\\Windows\\WindowsAI\\DisableAIDataAnalysis = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Privacy"];
    protected override int? MinBuild => 26100;
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Policies\\Microsoft\\Windows\\WindowsAI", "DisableAIDataAnalysis", 1)
    ];
}

public sealed class ZdSpeechOnlineOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.speech_online_off";
    public override string Name => "No Online Speech Recognition";
    public override string ShortDescription => "Stops voice input from being sent to Microsoft's cloud for recognition.";
    public override string Details => "Online speech recognition uploads your voice to improve dictation and voice typing. Turning it off keeps voice processing on your PC. Voice typing may be less accurate, and in-game voice chat is unaffected.\n\nChanges:\nHKCU\\Software\\Microsoft\\Speech_OneCore\\Settings\\OnlineSpeechPrivacy\\HasAccepted = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Privacy"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Speech_OneCore\\Settings\\OnlineSpeechPrivacy", "HasAccepted", 0)
    ];
}

public sealed class ZdCloudClipboardOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.cloud_clipboard_off";
    public override string Name => "No Cloud Clipboard Sync";
    public override string ShortDescription => "Stops what you copy from being synced to your other devices through Microsoft's cloud.";
    public override string Details => "Cloud clipboard uploads copied text and images so they're available on your other devices. That includes passwords you copy. This official policy turns it off. Local clipboard history (Win + V) still works.\n\nChanges:\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\System\\AllowCrossDeviceClipboard = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Privacy"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Windows\\System", "AllowCrossDeviceClipboard", 0)
    ];
}

public sealed class ZdCeipOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.ceip_off";
    public override string Name => "No Customer Experience Program";
    public override string ShortDescription => "Opts this PC out of the Customer Experience Improvement Program, which collects usage statistics.";
    public override string Details => "CEIP gathers information about how you use Windows and sends it to Microsoft periodically. This official policy opts you out.\n\nChanges:\nHKLM\\SOFTWARE\\Policies\\Microsoft\\SQMClient\\Windows\\CEIPEnable = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Privacy"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\SQMClient\\Windows", "CEIPEnable", 0)
    ];
}

public sealed class ZdAppcompatTelemetryOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.appcompat_telemetry_off";
    public override string Name => "No App Compatibility Telemetry";
    public override string ShortDescription => "Stops Windows from inventorying your installed apps and sending compatibility data in the background.";
    public override string Details => "The Application Impact Telemetry agent and inventory collector scan installed programs and report them to Microsoft. These official policies turn that off. The scans can cause noticeable disk and CPU spikes.\n\nChanges:\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\AppCompat\\AITEnable = 0 (DWORD)\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\AppCompat\\DisableInventory = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Privacy"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Windows\\AppCompat", "AITEnable", 0),
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Windows\\AppCompat", "DisableInventory", 1)
    ];
}

public sealed class ZdHandwritingReportsOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.handwriting_reports_off";
    public override string Name => "No Handwriting Error Reports";
    public override string ShortDescription => "Stops Windows from sending handwriting recognition error reports to Microsoft.";
    public override string Details => "When handwriting recognition makes mistakes, Windows can send samples to Microsoft. This official policy turns that off.\n\nChanges:\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\HandwritingErrorReports\\PreventHandwritingErrorReports = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Privacy"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Windows\\HandwritingErrorReports", "PreventHandwritingErrorReports", 1)
    ];
}

public sealed class ZdRemoteAssistOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.remote_assist_off";
    public override string Name => "No Remote Assistance";
    public override string ShortDescription => "Stops other people from being invited to view or control this PC through Windows Remote Assistance.";
    public override string Details => "Remote Assistance is a common tool in tech-support scams. If you never use it, turning it off removes the risk. Remote Desktop and tools like Discord screen share are unaffected.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Control\\Remote Assistance\\fAllowToGetHelp = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Privacy"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Control\\Remote Assistance", "fAllowToGetHelp", 0)
    ];
}

public sealed class ZdLocationOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.location_off";
    public override string Name => "Location Services Off";
    public override string ShortDescription => "Turns off location access for the whole device, so no app can determine where you are.";
    public override string Details => "Sets the device-wide location switch in Settings › Privacy › Location to off. Apps lose access to your location, and Windows stops the location service from running.\n\nChanges:\nHKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\CapabilityAccessManager\\ConsentStore\\location\\Value = Deny (STRING)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "Weather, Maps, Find my device and automatic time zone won't be able to use your location until you undo this.";
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Privacy"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        S(RegistryHive.LocalMachine, "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\CapabilityAccessManager\\ConsentStore\\location", "Value", "Deny")
    ];
}

public sealed class ZdAppDiagOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.app_diag_off";
    public override string Name => "No App Diagnostic Access";
    public override string ShortDescription => "Stops apps from reading diagnostic information about your other running apps.";
    public override string Details => "With this permission, Store apps can see which other apps are running and details about them. Turning it off keeps that information private.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\CapabilityAccessManager\\ConsentStore\\appDiagnostics\\Value = Deny (STRING)";
    public override TweakCategory Category => TweakCategory.Privacy;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Privacy"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        S(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\CapabilityAccessManager\\ConsentStore\\appDiagnostics", "Value", "Deny")
    ];
}

public sealed class ZdSvcSysmainTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.svc_sysmain";
    public override string Name => "SysMain (Superfetch)";
    public override string ShortDescription => "Disables SysMain, which pre-loads frequently used apps into memory and can cause disk activity spikes.";
    public override string Details => "SysMain watches what you use and pre-loads it into RAM. On a fast SSD the benefit is small, and its background reads can cause hitches on some systems. Keep it if Windows is installed on a hard drive.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\SysMain\\Start = 4 (DWORD)";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "Leave this on if Windows runs from a hard drive (HDD). Apps may start slower.";
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Services", "Smoothness"];
    protected override string? RequiresKeyPath => "SYSTEM\\CurrentControlSet\\Services\\SysMain";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\SysMain", "Start", 4)
    ];
}

public sealed class ZdSvcWsearchTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.svc_wsearch";
    public override string Name => "Windows Search Indexer";
    public override string ShortDescription => "Disables background indexing of your files. Saves disk and CPU activity, but makes file search slower.";
    public override string Details => "The indexer constantly catalogs file contents so searches return instantly. Disabling it stops that background disk work, which can matter on slower drives. Searching apps and settings in Start still works.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\WSearch\\Start = 4 (DWORD)";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "File search in Explorer, Outlook and Start becomes much slower until you undo this.";
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Services", "Smoothness"];
    protected override string? RequiresKeyPath => "SYSTEM\\CurrentControlSet\\Services\\WSearch";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\WSearch", "Start", 4)
    ];
}

public sealed class ZdSvcPcasvcTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.svc_pcasvc";
    public override string Name => "Program Compatibility Assistant";
    public override string ShortDescription => "Disables the service that watches programs for known compatibility problems and shows fix-it prompts.";
    public override string Details => "PcaSvc monitors every program you run and may show \"This program might not have installed correctly\" prompts. Modern games don't need it.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\PcaSvc\\Start = 4 (DWORD)";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Services", "RAM", "Boot time"];
    protected override string? RequiresKeyPath => "SYSTEM\\CurrentControlSet\\Services\\PcaSvc";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\PcaSvc", "Start", 4)
    ];
}

public sealed class ZdSvcWersvcTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.svc_wersvc";
    public override string Name => "Error Reporting Service";
    public override string ShortDescription => "Disables the Windows Error Reporting service, so crash data is never processed in the background.";
    public override string Details => "Pairs with No Error Report Uploads. With the service disabled, Windows doesn't gather crash data at all. Crashes are still logged in Event Viewer.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\WerSvc\\Start = 4 (DWORD)";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Services", "RAM", "Boot time"];
    protected override string? RequiresKeyPath => "SYSTEM\\CurrentControlSet\\Services\\WerSvc";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\WerSvc", "Start", 4)
    ];
}

public sealed class ZdSvcRemoteregTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.svc_remotereg";
    public override string Name => "Remote Registry Locked";
    public override string ShortDescription => "Makes sure the Remote Registry service is disabled, so nobody on the network can edit this PC's registry.";
    public override string Details => "Remote Registry lets other computers read and change your registry over the network. It's disabled by default on most PCs. This makes sure it stays that way.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\RemoteRegistry\\Start = 4 (DWORD)";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Services", "RAM", "Boot time"];
    protected override string? RequiresKeyPath => "SYSTEM\\CurrentControlSet\\Services\\RemoteRegistry";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\RemoteRegistry", "Start", 4)
    ];
}

public sealed class ZdSvcAdobearmTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.svc_adobearm";
    public override string Name => "Adobe Acrobat Update Service";
    public override string ShortDescription => "Sets Adobe's updater service to manual, so it doesn't run at every startup.";
    public override string Details => "Adobe Acrobat and Reader install an always-running update service. Set to Manual, you can still update from Help › Check for updates inside Acrobat.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\AdobeARMservice\\Start = 3 (DWORD)";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Services", "RAM", "Boot time"];
    protected override string? RequiresKeyPath => "SYSTEM\\CurrentControlSet\\Services\\AdobeARMservice";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\AdobeARMservice", "Start", 3)
    ];
}

public sealed class ZdSvcNvtelemetryTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.svc_nvtelemetry";
    public override string Name => "NVIDIA Telemetry Container";
    public override string ShortDescription => "Disables NVIDIA's telemetry service, installed by older GeForce drivers.";
    public override string Details => "Older NVIDIA drivers install a telemetry container that reports usage data. Disabling it doesn't affect your graphics driver, games or the NVIDIA app. Only shown if the service exists on this PC.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\NvTelemetryContainer\\Start = 4 (DWORD)";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Services", "RAM", "Boot time"];
    protected override string? RequiresKeyPath => "SYSTEM\\CurrentControlSet\\Services\\NvTelemetryContainer";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\NvTelemetryContainer", "Start", 4)
    ];
}

public sealed class ZdInkWorkspaceOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.ink_workspace_off";
    public override string Name => "No Windows Ink Workspace";
    public override string ShortDescription => "Stops the pen button or a stray tap from opening the Windows Ink Workspace over your game.";
    public override string Details => "Pen tablets and some touch screens can open the Ink Workspace panel with a button press. This official policy turns the workspace off. Pen input itself keeps working everywhere.\n\nChanges:\nHKLM\\SOFTWARE\\Policies\\Microsoft\\WindowsInkWorkspace\\AllowWindowsInkWorkspace = 0 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Mouse & Keyboard", "Input"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\WindowsInkWorkspace", "AllowWindowsInkWorkspace", 0)
    ];
}

public sealed class ZdGamesLatencySensitiveTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.games_latency_sensitive";
    public override string Name => "Latency-Sensitive Game Scheduling";
    public override string ShortDescription => "Marks the multimedia scheduler's \"Games\" profile as latency-sensitive, so its threads are woken with less delay.";
    public override string Details => "The Windows multimedia scheduler (MMCSS) has a built-in \"Latency Sensitive\" flag for each task profile. Setting it for Games tells the scheduler to prioritise waking game threads quickly. Works alongside Game Scheduling Priority.\n\nChanges:\nHKLM\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile\\Tasks\\Games\\Latency Sensitive = True (STRING)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Gaming", "FPS", "Smoothness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        S(RegistryHive.LocalMachine, "SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Multimedia\\SystemProfile\\Tasks\\Games", "Latency Sensitive", "True")
    ];
}

public sealed class ZdLockBlurOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.lock_blur_off";
    public override string Name => "Sharp Sign-in Screen";
    public override string ShortDescription => "Removes the frosted blur over your picture on the Windows sign-in screen.";
    public override string Details => "Windows blurs the background picture behind the password box. This official policy shows it sharp instead, and saves a little GPU work while the sign-in screen is up.\n\nChanges:\nHKLM\\SOFTWARE\\Policies\\Microsoft\\Windows\\System\\DisableAcrylicBackgroundOnLogon = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Desktop & Visuals", "Responsiveness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SOFTWARE\\Policies\\Microsoft\\Windows\\System", "DisableAcrylicBackgroundOnLogon", 1)
    ];
}

public sealed class ZdAccentTitlebarsTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.accent_titlebars";
    public override string Name => "Accent Colour on Title Bars";
    public override string ShortDescription => "Paints window title bars and borders in your Windows accent colour, making the active window easy to spot.";
    public override string Details => "By default, title bars are plain white or black, so it's hard to tell which window is active. This colours them with your accent colour from Settings › Personalization › Colours.\n\nChanges:\nHKCU\\Software\\Microsoft\\Windows\\DWM\\ColorPrevalence = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Desktop & Visuals", "Responsiveness"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\DWM", "ColorPrevalence", 1)
    ];
}

public sealed class ZdThirdPartySuggestOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.third_party_suggest_off";
    public override string Name => "No Third-Party App Suggestions";
    public override string ShortDescription => "Stops Windows from suggesting apps from other publishers in Start, Settings and notifications.";
    public override string Details => "Windows can promote apps from other companies as \"suggestions\". This official policy turns third-party suggestions off for your account.\n\nChanges:\nHKCU\\Software\\Policies\\Microsoft\\Windows\\CloudContent\\DisableThirdPartySuggestions = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Background", "RAM", "No interruptions"];
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Policies\\Microsoft\\Windows\\CloudContent", "DisableThirdPartySuggestions", 1)
    ];
}

public sealed class ZdSpotlightIconOffTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.spotlight_icon_off";
    public override string Name => "No Spotlight Desktop Icon";
    public override string ShortDescription => "Removes the \"Learn about this picture\" icon that Windows Spotlight puts on your desktop.";
    public override string Details => "When Windows Spotlight sets your wallpaper, it adds a desktop icon that links to Bing. This official policy removes the Spotlight collection from the desktop.\n\nChanges:\nHKCU\\Software\\Policies\\Microsoft\\Windows\\CloudContent\\DisableSpotlightCollectionOnDesktop = 1 (DWORD)";
    public override TweakCategory Category => TweakCategory.Performance;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Background", "RAM", "No interruptions"];
    protected override int? MinBuild => 22621;
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.CurrentUser, "Software\\Policies\\Microsoft\\Windows\\CloudContent", "DisableSpotlightCollectionOnDesktop", 1)
    ];
}

public sealed class ZdSvcWpcmonTweak : ZeroDelayTweakBase
{
    public override string Key => "zd.svc_wpcmon";
    public override string Name => "Parental Controls Service";
    public override string ShortDescription => "Disables the Microsoft Family Safety monitoring service on a PC that isn't used by a child account.";
    public override string Details => "WpcMonSvc enforces Microsoft Family Safety screen-time and content limits. If no child account uses this PC, it isn't needed.\n\nChanges:\nHKLM\\SYSTEM\\CurrentControlSet\\Services\\WpcMonSvc\\Start = 4 (DWORD)";
    public override TweakCategory Category => TweakCategory.Services;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override string? RiskNote => "Don't turn this off if a child account on this PC uses Microsoft Family Safety.";
    public override bool RequiresReboot => true;
    public override IReadOnlyList<string> Tags => ["NoDelayPlus", "Services", "RAM", "Boot time"];
    protected override string? RequiresKeyPath => "SYSTEM\\CurrentControlSet\\Services\\WpcMonSvc";
    protected override IReadOnlyList<RixsmValue> Values =>
    [
        D(RegistryHive.LocalMachine, "SYSTEM\\CurrentControlSet\\Services\\WpcMonSvc", "Start", 4)
    ];
}
