using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using AuroraTweaks.Core.Engine;
using AuroraTweaks.Core.Models;

namespace AuroraTweaks.Core.Catalog;

// ---------------------------------------------------------------------------------------------
// NearPing panel: Wi-Fi tuning, game traffic QoS, game region and network tools.
// Every card records undo steps so Revert restores the previous state.
// ---------------------------------------------------------------------------------------------

/// <summary>WLAN interface flags through wlanapi.dll (session only, no registry writes).</summary>
internal static class WlanFlags
{
    public const uint BackgroundScanEnabled = 2;
    public const uint MediaStreamingMode = 3;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WLAN_INTERFACE_INFO
    {
        public Guid InterfaceGuid;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string InterfaceDescription;
        public int isState;
    }

    [DllImport("wlanapi.dll", SetLastError = true)]
    private static extern uint WlanOpenHandle(uint dwClientVersion, IntPtr pReserved, out uint pdwNegotiatedVersion, out IntPtr phClientHandle);

    [DllImport("wlanapi.dll", SetLastError = true)]
    private static extern uint WlanCloseHandle(IntPtr hClientHandle, IntPtr pReserved);

    [DllImport("wlanapi.dll", SetLastError = true)]
    private static extern uint WlanEnumInterfaces(IntPtr hClientHandle, IntPtr pReserved, out IntPtr ppInterfaceList);

    [DllImport("wlanapi.dll", SetLastError = true)]
    private static extern uint WlanQueryInterface(IntPtr hClientHandle, ref Guid pInterfaceGuid, uint opCode, IntPtr pReserved, out uint pdwDataSize, out IntPtr ppData, IntPtr pWlanOpcodeValueType);

    [DllImport("wlanapi.dll", SetLastError = true)]
    private static extern uint WlanSetInterface(IntPtr hClientHandle, ref Guid pInterfaceGuid, uint opCode, uint dwDataSize, ref int pData, IntPtr pReserved);

    [DllImport("wlanapi.dll")]
    private static extern void WlanFreeMemory(IntPtr pMemory);

    /// <summary>Read the flag, set it when it differs, and read it back. Returns true when a change was made.</summary>
    public static bool Set(uint opCode, int target, string settingName)
    {
        if (!OperatingSystem.IsWindows())
            throw new InvalidOperationException("This tweak needs Windows.");

        var open = WlanOpenHandle(2, IntPtr.Zero, out _, out var handle);
        if (open != 0)
            throw new InvalidOperationException($"Could not open the Windows Wi-Fi service (error {open}).");

        try
        {
            var guid = FindInterface(handle)
                ?? throw new InvalidOperationException("No Wi-Fi adapter was found on this PC.");
            var current = Query(handle, guid, opCode, settingName);
            if (current == target)
                return false;

            var value = target;
            var set = WlanSetInterface(handle, ref guid, opCode, 4, ref value, IntPtr.Zero);
            if (set != 0)
                throw new InvalidOperationException($"Could not change {settingName} (error {set}).");

            var check = Query(handle, guid, opCode, settingName);
            if (check != target)
                throw new InvalidOperationException($"Windows did not keep {settingName} at the new value.");
            return true;
        }
        finally
        {
            WlanCloseHandle(handle, IntPtr.Zero);
        }
    }

    private static Guid? FindInterface(IntPtr handle)
    {
        if (WlanEnumInterfaces(handle, IntPtr.Zero, out var list) != 0 || list == IntPtr.Zero)
            return null;
        try
        {
            var count = Marshal.ReadInt32(list, 0);
            var size = Marshal.SizeOf<WLAN_INTERFACE_INFO>();
            Guid? fallback = null;
            for (var i = 0; i < count; i++)
            {
                var info = Marshal.PtrToStructure<WLAN_INTERFACE_INFO>(IntPtr.Add(list, 8 + (i * size)));
                if (info.isState == 1)
                    return info.InterfaceGuid;
                fallback ??= info.InterfaceGuid;
            }
            return fallback;
        }
        finally
        {
            WlanFreeMemory(list);
        }
    }

    private static int Query(IntPtr handle, Guid guid, uint opCode, string settingName)
    {
        var error = WlanQueryInterface(handle, ref guid, opCode, IntPtr.Zero, out var size, out var data, IntPtr.Zero);
        if (error != 0 || data == IntPtr.Zero)
            throw new InvalidOperationException($"Your Wi-Fi driver does not support {settingName} (error {error}).");
        try
        {
            if (size < 4)
                throw new InvalidOperationException($"Windows returned no value for {settingName}.");
            return Marshal.ReadInt32(data);
        }
        finally
        {
            WlanFreeMemory(data);
        }
    }
}
internal static class NearPingData
{
    private static readonly Regex ExePattern = new(@"^[A-Za-z0-9_. -]+\.exe$", RegexOptions.Compiled);

    /// <summary>Split wrapper, torrent, remote and launcher apps for the upload limit cards.</summary>
    public static readonly IReadOnlyList<string> UploadCapApps =
    [
        "OneDrive.exe", "Dropbox.exe", "GoogleDriveFS.exe", "iCloudDrive.exe", "iCloudPhotos.exe",
        "MEGAsync.exe", "Box.exe", "pCloud.exe", "syncthing.exe", "Resilio Sync.exe", "nextcloud.exe",
        "owncloud.exe", "ProtonDrive.exe", "bztransmit64.exe", "cloud-drive-daemon.exe", "GoodSync.exe",
        "qbittorrent.exe", "transmission-qt.exe", "deluged.exe", "uTorrent.exe", "BitTorrent.exe",
        "filezilla.exe", "WinSCP.exe", "Cyberduck.exe", "rclone.exe", "steam.exe", "EADesktop.exe",
        "Battle.net.exe", "upc.exe", "GalaxyClient.exe"
    ];

    /// <summary>Game executable stems from the Near Ping Games list. ".exe" is added once.</summary>
    public static readonly IReadOnlyList<string> GameApps = BuildGameApps(
    [
        "FortniteClient-Win64-Shipping", "VALORANT-Win64-Shipping", "javaw", "cs2", "RobloxPlayerBeta",
        "GTA5", "GTA5_Enhanced", "r5apex", "r5apex_dx12", "Marvel-Win64-Shipping", "Marvel-Win64-Shipping-External",
        "cod", "ModernWarfare", "RocketLeague", "League of Legends", "Overwatch", "TslGame", "RainbowSix",
        "RainbowSix_DX11", "RainbowSix_Vulkan", "dota2", "Wow", "WowClassic", "Discovery", "Discovery-Win64-Shipping",
        "RustClient", "Among Us", "Terraria", "RDR2", "MCC-Win64-Shipping", "tf_win64", "tf", "left4dead2",
        "DeadByDaylight-Win64-Shipping", "destiny2", "rs2client", "ffxiv_dx11", "ffxiv", "eso64", "D2R",
        "SC2_x64", "Stardew Valley", "portal2", "ItTakesTwo", "bg3", "bg3_dx11", "helldivers2", "SoTGame",
        "ShooterGame", "Phasmophobia", "FallGuys_client_game", "FC25", "FC26", "NBA2K25", "crossfire",
        "GenshinImpact", "YuanShen", "iw4mp", "iw4sp", "Cyberpunk2077", "eldenring", "ForzaHorizon5",
        "HaloInfinite", "Palworld-Win64-Shipping", "Palworld-WinGDK-Shipping", "HogwartsLegacy",
        "BroomstickLeague-Win64-Shipping", "HarryPotterQuidditchChampions-Win64-Shipping", "Borderlands3",
        "Borderlands4", "ReadyOrNot-Win64-Shipping", "Remnant2-Win64-Shipping", "M1-Win64-Shipping",
        "b1-Win64-Shipping", "LOP-Win64-Shipping", "Polaris-Win64-Shipping", "StreetFighter6", "ArkAscended",
        "FactoryGame-Win64-Shipping", "FactoryGameSteam-Win64-Shipping", "SquadGame", "HLL-Win64-Shipping",
        "FSD-Win64-Shipping", "FSD-WinGDK-Shipping", "Chivalry2-Win64-Shipping", "InsurgencyClient-Win64-Shipping",
        "ConanSandbox", "DayZ_x64", "EscapeFromTarkov", "Warframe.x64", "Once_Human",
        "DeltaForceClient-Win64-Shipping", "SolarlandClient-Win64-Shipping", "PortalWars-Win64-Shipping",
        "IndianaEpicGameStore-Win64-Shipping", "Indiana-Win64-Shipping", "Stray-Win64-Shipping",
        "DyingLightGame_x64_rwdi", "HuntGame", "BF2042", "bfv", "Brawlhalla", "valheim", "NMS",
        "Lethal Company", "REPO", "Schedule I", "Bodycam-Win64-Shipping", "GZWClientSteam-Win64-Shipping",
        "ManorLords-Win64-Shipping", "TOTClient-Win64-Shipping", "PioneerGame",
        "PioneerGame-Win64-Shipping", "SwGame-Win64-Shipping", "Maine-Win64-Shipping",
        "Maine-WinGDK-Shipping", "DeadIsland-Win64-Shipping", "DeadIslandSteam-Win64-Shipping",
        "Kena-Win64-Shipping", "Ghostrunner2-Win64-Shipping", "Oregon-Win64-Shipping"
    ]);

    private static IReadOnlyList<string> BuildGameApps(IEnumerable<string> stems) => stems
        .Select(s => (s.Trim() + ".exe").Trim())
        .Where(s => ExePattern.IsMatch(s))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    private static string AppList(IReadOnlyList<string> apps) =>
        string.Join(", ", apps.Select(a => "'" + a.Replace("'", "''") + "'"));

    private const string QosDscpTemplate =
        """
        Import-Module (Join-Path $PSHOME 'Modules\NetQos\NetQos.psd1')
        $apps = @(__APPS__)
        $prefix = '__PREFIX__'
        $made = @()
        try {
          for ($i = 0; $i -lt $apps.Count; $i++) {
            $app = $apps[$i]
            $id = $prefix + $i
            $existing = @(Get-NetQosPolicy -PolicyStore ActiveStore | Where-Object { $_.AppPathNameMatchCondition -eq $app })
            if ($existing | Where-Object { $_.Name -eq $id }) { continue }
            if ($existing.Count -gt 0) { continue }
            New-NetQosPolicy -Name $id -AppPathNameMatchCondition $app -IPProtocolMatchCondition UDP -DSCPAction 40 -PolicyStore ActiveStore | Out-Null
            $made += $id
            $r = @(Get-NetQosPolicy -PolicyStore ActiveStore | Where-Object { $_.Name -eq $id }) | Select-Object -First 1
            if (-not $r -or $r.AppPathNameMatchCondition -ne $app -or $r.DSCPAction -ne 40 -or [int]$r.IPProtocolMatchCondition -ne 2) { throw ('Readback failed for ' + $app) }
          }
          exit 0
        } catch {
          foreach ($id in $made) { Remove-NetQosPolicy -Name $id -PolicyStore ActiveStore -Confirm:$false -ErrorAction SilentlyContinue }
          throw
        }
        """;

    private const string QosThrottleTemplate =
        """
        Import-Module (Join-Path $PSHOME 'Modules\NetQos\NetQos.psd1')
        $apps = @(__APPS__)
        $prefix = '__PREFIX__'
        $rate = [uint64]__RATE__
        $made = @()
        try {
          for ($i = 0; $i -lt $apps.Count; $i++) {
            $app = $apps[$i]
            $id = $prefix + $i
            $existing = @(Get-NetQosPolicy -PolicyStore ActiveStore | Where-Object { $_.AppPathNameMatchCondition -eq $app })
            if ($existing | Where-Object { $_.Name -eq $id }) { continue }
            if ($existing.Count -gt 0) { continue }
            New-NetQosPolicy -Name $id -AppPathNameMatchCondition $app -ThrottleRateActionBitsPerSecond $rate -PolicyStore ActiveStore | Out-Null
            $made += $id
            $r = @(Get-NetQosPolicy -PolicyStore ActiveStore | Where-Object { $_.Name -eq $id }) | Select-Object -First 1
            if (-not $r -or $r.AppPathNameMatchCondition -ne $app -or [uint64]$r.ThrottleRateAction -ne $rate) { throw ('Readback failed for ' + $app) }
          }
          exit 0
        } catch {
          foreach ($id in $made) { Remove-NetQosPolicy -Name $id -PolicyStore ActiveStore -Confirm:$false -ErrorAction SilentlyContinue }
          throw
        }
        """;

    private const string QosRemoveTemplate =
        """
        Import-Module (Join-Path $PSHOME 'Modules\NetQos\NetQos.psd1')
        $prefix = '__PREFIX__'
        $rules = @(Get-NetQosPolicy -PolicyStore ActiveStore | Where-Object { $_.Name -like ($prefix + '*') })
        foreach ($r in $rules) { Remove-NetQosPolicy -Name $r.Name -PolicyStore ActiveStore -Confirm:$false }
        $left = @(Get-NetQosPolicy -PolicyStore ActiveStore | Where-Object { $_.Name -like ($prefix + '*') })
        if ($left.Count -gt 0) { throw 'QoS rules could not be removed.' }
        exit 0
        """;

    public static string QosDscpApplyScript(string prefix, IReadOnlyList<string> apps) =>
        QosDscpTemplate.Replace("__APPS__", AppList(apps)).Replace("__PREFIX__", prefix);

    public static string QosThrottleApplyScript(string prefix, long bitsPerSecond, IReadOnlyList<string> apps) =>
        QosThrottleTemplate
            .Replace("__APPS__", AppList(apps))
            .Replace("__PREFIX__", prefix)
            .Replace("__RATE__", bitsPerSecond.ToString(CultureInfo.InvariantCulture));

    public static string QosRemoveScript(string prefix) =>
        QosRemoveTemplate.Replace("__PREFIX__", prefix);
}
public sealed class NpWifiDriverSettingsTweak : BaseOptimization
{
    public override string Key => "np.wifi-driver-settings";
    public override string Name => "Wi-Fi Adapter Advanced Settings";
    public override string ShortDescription => "Sets the safe driver options on the active Wi-Fi adapter: power saving off, highest transmit power, U-APSD off, MIMO power save off, packet coalescing off, throughput booster on, interrupt moderation off, A-MSDU and AMPDU aggregation off, frame bursting off, WMM, Bluetooth coexistence, beamforming, MU-MIMO and OFDMA on, 802.11ax mode, medium-low roaming and medium transmit power.";
    public override string Details => "Runs PowerShell NetAdapter commands on the active physical Wi-Fi adapter:\nSet-NetAdapterAdvancedProperty -RegistryKeyword <key> -RegistryValue <new> -NoRestart, then Restart-NetAdapter, and waits up to 30 seconds for the link.\nOnly values the driver lists as valid are written. Old and new values go to %LOCALAPPDATA%\\AuroraTweakingUtility\\nearping\\wifi-driver.txt.\nRevert writes the old driver values back, restarts the adapter and removes the journal.";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["NearPing", "Network", "Wi-Fi", "Latency", "Adapter"];
    public override string? RiskNote => "Restarts the Wi-Fi adapter, so the connection drops for a few seconds. Only values the driver lists as valid are written. Revert restores the old driver values and restarts the adapter again.";

    private const string ApplyScript =
        """
        Import-Module (Join-Path $PSHOME 'Modules\NetAdapter\NetAdapter.psd1')
        $dir = Join-Path $env:LOCALAPPDATA 'AuroraTweakingUtility\nearping'
        New-Item -ItemType Directory -Force -Path $dir | Out-Null
        $journal = Join-Path $dir 'wifi-driver.txt'
        if (Test-Path -LiteralPath $journal) { throw 'A Wi-Fi driver backup already exists. Revert the applied tweak first.' }
        $adapters = @(Get-NetAdapter -Physical | Where-Object { ($_.InterfaceType -eq 71 -or $_.PhysicalMediaType -like 'Native 802.11*') })
        if ($adapters.Count -eq 0) { throw 'No active Wi-Fi adapter.' }
        $adapter = @($adapters | Where-Object { $_.Status -eq 'Up' }) | Select-Object -First 1
        if (-not $adapter) { $adapter = $adapters[0] }
        $name = [WildcardPattern]::Escape([string]$adapter.Name)
        $maps = @{
          'PowerSavingMode' = '^Disabled$'; 'PowerSaving' = '^Disabled$'; 'LowPowerEnable' = '^Disabled$'; 'PowerSaveMode' = '^Disabled$';
          'TxPower' = '^Highest$'; 'TxPowerLevel' = '^Highest$'; 'TransmitPower' = '^Highest$';
          'UAPSDEnable' = '^Disabled$'; 'UAPSDSupport' = '^Disabled$'; 'UAPSD' = '^Disabled$';
          'MIMOPowerSaveMode' = '^(No SMPS|Dynamic SMPS)$'; 'MIMOPowerSave' = '^(No SMPS|Dynamic SMPS)$';
          'PacketCoalescing' = '^Disabled$';
          'ThroughputBooster' = '^Enabled$'; 'ThroughputEnhancement' = '^Enabled$';
          'InterruptModeration' = '^Disabled$';
          'AMSDURx' = '^Disabled$'; 'AMSDUTx' = '^Disabled$'; 'AMPDURx' = '^Disabled$'; 'AMPDUTx' = '^Disabled$';
          'FrameBursting' = '^Disabled$'; 'FrameBurst' = '^Disabled$';
          'BTCoexist' = '^Enabled$'; 'BTCoexistence' = '^Enabled$'; 'BluetoothCoexistence' = '^Enabled$';
          'WMM' = '^Enabled$'; 'WmmCapable' = '^Enabled$'; 'WMMEnable' = '^Enabled$';
          'Beamforming' = '^Enabled$'; 'BeamformCap' = '^Enabled$';
          'MUMIMO' = '^Enabled$'; 'MUMIMOEnable' = '^Enabled$';
          'OFDMA' = '^Enabled$'; 'OFDMAEnable' = '^Enabled$';
          'CurrPhyMode' = '^802\.11ax$'; 'IEEE11nMode' = '^802\.11ax$'; 'WirelessMode' = '^802\.11ax$';
          'RoamIndicateTh' = '^Medium-Low$'; 'RoamAggressiveness' = '^Medium-Low$'; 'RoamingAggressiveness' = '^Medium-Low$'
        }
        $rows = @(Get-NetAdapterAdvancedProperty -Name $name -ErrorAction SilentlyContinue)
        $changes = @()
        foreach ($row in $rows) {
          $kw = [string]$row.RegistryKeyword
          if (-not $maps.ContainsKey($kw)) { continue }
          if ($kw -notmatch '^[*A-Za-z0-9_.-]{1,96}$') { continue }
          $old = [string]$row.RegistryValue
          if ($old -notmatch '^\d{1,6}$') { continue }
          $validValues = @($row.ValidRegistryValues | ForEach-Object { ([string]$_).Trim() } | Where-Object { $_ -ne '' })
          $validDisplay = @($row.ValidDisplayValues | ForEach-Object { ([string]$_).Trim() } | Where-Object { $_ -ne '' })
          $pattern = $maps[$kw]
          $idx = -1
          for ($i = 0; $i -lt $validDisplay.Count; $i++) {
            if ($validDisplay[$i] -match $pattern) { $idx = $i; break }
          }
          if ($idx -lt 0 -or $idx -ge $validValues.Count) { continue }
          $new = [string]$validValues[$idx]
          if ($new -notmatch '^\d{1,6}$') { continue }
          if ($new -eq $old) { continue }
          $changes += ,@($kw, $old, $new)
        }
        if ($changes.Count -eq 0) { exit 0 }
        $lines = @([string]$adapter.InterfaceGuid)
        foreach ($c in $changes) { $lines += ($c[0] + '|' + $c[1] + '|' + $c[2]) }
        [IO.File]::WriteAllLines($journal, $lines)
        $done = @()
        try {
          foreach ($c in $changes) {
            Set-NetAdapterAdvancedProperty -Name $name -RegistryKeyword $c[0] -RegistryValue ([string]$c[2]) -NoRestart -Confirm:$false | Out-Null
            $done += ,$c
          }
          Restart-NetAdapter -Name $name -Confirm:$false
          $ok = $false
          for ($w = 0; $w -lt 30; $w++) {
            Start-Sleep -Seconds 1
            $a = Get-NetAdapter -Name $name -ErrorAction SilentlyContinue
            if ($a -and $a.Status -eq 'Up') {
              $gw = @(Get-NetRoute -InterfaceIndex $a.ifIndex -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue)
              if ($gw.Count -gt 0) { $ok = $true; break }
            }
          }
          if (-not $ok) { throw 'The Wi-Fi link did not come back in time.' }
          $check = @(Get-NetAdapterAdvancedProperty -Name $name)
          foreach ($c in $changes) {
            $r = @($check | Where-Object { $_.RegistryKeyword -eq $c[0] }) | Select-Object -First 1
            if (-not $r -or [string]$r.RegistryValue -ne $c[2]) { throw ('Readback failed for ' + $c[0] + '.') }
          }
          exit 0
        } catch {
          $restored = $false
          try {
            foreach ($c in $done) { Set-NetAdapterAdvancedProperty -Name $name -RegistryKeyword $c[0] -RegistryValue ([string]$c[1]) -NoRestart -Confirm:$false | Out-Null }
            Restart-NetAdapter -Name $name -Confirm:$false
            $restored = $true
          } catch { }
          if ($restored) { Remove-Item -LiteralPath $journal -Force -ErrorAction SilentlyContinue }
          exit 10
        }
        """;

    private const string UndoScript =
        """
        Import-Module (Join-Path $PSHOME 'Modules\NetAdapter\NetAdapter.psd1')
        $dir = Join-Path $env:LOCALAPPDATA 'AuroraTweakingUtility\nearping'
        $journal = Join-Path $dir 'wifi-driver.txt'
        if (-not (Test-Path -LiteralPath $journal)) { exit 0 }
        $lines = @(Get-Content -LiteralPath $journal | Where-Object { $_.Trim() -ne '' })
        if ($lines.Count -lt 2) { Remove-Item -LiteralPath $journal -Force; exit 0 }
        $adapters = @(Get-NetAdapter -Physical | Where-Object { ($_.InterfaceType -eq 71 -or $_.PhysicalMediaType -like 'Native 802.11*') })
        if ($adapters.Count -eq 0) { throw 'No active Wi-Fi adapter.' }
        $adapter = @($adapters | Where-Object { $_.Status -eq 'Up' }) | Select-Object -First 1
        if (-not $adapter) { $adapter = $adapters[0] }
        $name = [WildcardPattern]::Escape([string]$adapter.Name)
        $restore = @()
        foreach ($line in $lines[1..($lines.Count - 1)]) {
          $p = $line -split '\|'
          if ($p.Count -ne 3) { continue }
          if ($p[0] -notmatch '^[*A-Za-z0-9_.-]{1,96}$') { continue }
          if ($p[1] -notmatch '^\d{1,6}$') { continue }
          $restore += ,@($p[0], $p[1])
        }
        if ($restore.Count -eq 0) { Remove-Item -LiteralPath $journal -Force; exit 0 }
        foreach ($c in $restore) {
          Set-NetAdapterAdvancedProperty -Name $name -RegistryKeyword $c[0] -RegistryValue ([string]$c[1]) -NoRestart -Confirm:$false | Out-Null
        }
        Restart-NetAdapter -Name $name -Confirm:$false
        $ok = $false
        for ($w = 0; $w -lt 30; $w++) {
          Start-Sleep -Seconds 1
          $a = Get-NetAdapter -Name $name -ErrorAction SilentlyContinue
          if ($a -and $a.Status -eq 'Up') {
            $gw = @(Get-NetRoute -InterfaceIndex $a.ifIndex -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue)
            if ($gw.Count -gt 0) { $ok = $true; break }
          }
        }
        if (-not $ok) { throw 'The Wi-Fi link did not come back in time.' }
        $check = @(Get-NetAdapterAdvancedProperty -Name $name)
        foreach ($c in $restore) {
          $r = @($check | Where-Object { $_.RegistryKeyword -eq $c[0] }) | Select-Object -First 1
          if (-not $r -or [string]$r.RegistryValue -ne $c[1]) { throw ('Readback failed for ' + $c[0] + '.') }
        }
        Remove-Item -LiteralPath $journal -Force
        exit 0
        """;

    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        await ctx.RunShellWithUndoAsync(ApplyScript, UndoScript, 180, ct).ConfigureAwait(false);
    }
}
public abstract class NpWifiSessionFlagTweakBase : BaseOptimization
{
    protected abstract uint OpCode { get; }
    protected abstract int ApplyValue { get; }
    protected abstract string SettingName { get; }
    protected abstract string DataKey { get; }

    public override TweakCategory Category => TweakCategory.Network;

    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        var changed = WlanFlags.Set(OpCode, ApplyValue, SettingName);
        await ctx.SetDataAsync(DataKey, changed ? "changed" : "already", ct).ConfigureAwait(false);
    }

    protected override Task RevertCoreAsync(ApplyContext ctx, RevertRecord record, CancellationToken ct)
    {
        if (record.Data.TryGetValue(DataKey, out var state) && state == "changed")
        {
            WlanFlags.Set(OpCode, ApplyValue == 0 ? 1 : 0, SettingName);
        }
        return Task.CompletedTask;
    }
}

public sealed class NpWifiStreamingModeTweak : NpWifiSessionFlagTweakBase
{
    public override string Key => "np.wifi-streaming-mode";
    public override string Name => "Wi-Fi Streaming Mode";
    public override string ShortDescription => "Turns on the WLAN media streaming flag so Windows treats the Wi-Fi link as a streaming connection.";
    public override string Details => "Calls WlanSetInterface in wlanapi.dll with opcode 3 (media_streaming_mode, 4-byte integer) on the active WLAN interface, and reads the flag back.\nThis is a session flag: it is not written to the registry and Windows clears it after a restart.\nRevert turns the flag back off when this tweak changed it.";
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NearPing", "Network", "Wi-Fi", "Streaming", "Latency"];
    protected override uint OpCode => WlanFlags.MediaStreamingMode;
    protected override int ApplyValue => 1;
    protected override string SettingName => "media streaming mode";
    protected override string DataKey => "mediaStreaming";
}

public sealed class NpWifiPauseScansTweak : NpWifiSessionFlagTweakBase
{
    public override string Key => "np.wifi-pause-scans";
    public override string Name => "Pause Background Wi-Fi Scans";
    public override string ShortDescription => "Turns off Windows background Wi-Fi scans while you play, so the adapter does not scan and hitch the link.";
    public override string Details => "Calls WlanSetInterface in wlanapi.dll with opcode 2 (background_scan_enabled, 4-byte integer) on the active WLAN interface, and reads the flag back.\nThis is a session flag: it is not written to the registry and Windows clears it after a restart.\nRevert turns the flag back on when this tweak changed it.";
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NearPing", "Network", "Wi-Fi", "Latency", "Scans"];
    protected override uint OpCode => WlanFlags.BackgroundScanEnabled;
    protected override int ApplyValue => 0;
    protected override string SettingName => "background Wi-Fi scans";
    protected override string DataKey => "scanPaused";
}

public sealed class NpQosUdpGamesTweak : BaseOptimization
{
    public override string Key => "np.qos-udp-games";
    public override string Name => "UDP Priority (DSCP 40) for Games";
    public override string ShortDescription => "Tags UDP game traffic with DSCP 40 priority for popular online games, so Windows QoS can schedule it ahead of background traffic.";
    public override string Details => "Creates Windows QoS rules in the ActiveStore (they last until Revert or a restart):\nNew-NetQosPolicy -Name Aurora-NP-<tag>-<i> -AppPathNameMatchCondition <exe> -IPProtocolMatchCondition UDP -DSCPAction 40 -PolicyStore ActiveStore\nOne rule is made for each executable in the Near Ping game list (" + NearPingData.GameApps.Count + " exe names).\nRevert removes the rules this tweak created.";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["NearPing", "Network", "QoS", "Gaming", "Latency"];
    public override string? RiskNote => "Adds QoS rules for ~100 game executable names. The rules last until Revert or a restart (ActiveStore only). Shared exe names (for example javaw.exe) affect every process with that name.";

    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        var tag = Guid.NewGuid().ToString("N");
        var prefix = $"Aurora-NP-{tag}-";
        var apply = NearPingData.QosDscpApplyScript(prefix, NearPingData.GameApps);
        var undo = NearPingData.QosRemoveScript(prefix);
        await ctx.RunShellWithUndoAsync(apply, undo, 180, ct).ConfigureAwait(false);
        await ctx.SetDataAsync("qosTag", tag, ct).ConfigureAwait(false);
    }
}

/// <summary>Shared card data for the four background upload limit cards.</summary>
public abstract class NpUploadCapTweakBase : BaseOptimization
{
    protected abstract int Mbps { get; }

    public override string Key => $"np.upload-cap-{Mbps}";
    public override string Name => $"Background Upload Limit {Mbps} Mbps";
    public override string ShortDescription => $"Limits upload speed to {Mbps} Mbps for 30 sync, torrent, remote and launcher apps while they run in the background.";
    public override string Details => $"Creates Windows QoS throttle rules in the ActiveStore (they last until Revert or a restart):\nNew-NetQosPolicy -Name Aurora-NP-Cap{Mbps}-<tag>-<i> -AppPathNameMatchCondition <exe> -ThrottleRateActionBitsPerSecond {Mbps * 1_000_000L} -PolicyStore ActiveStore\nApps: OneDrive, Dropbox, Google Drive, iCloud Drive and Photos, MEGAsync, Box, pCloud, Syncthing, Resilio Sync, Nextcloud, ownCloud, ProtonDrive, Backblaze, GoodSync, qBittorrent, Transmission, Deluge, uTorrent, BitTorrent, FileZilla, WinSCP, Cyberduck, rclone, Steam, EA Desktop, Battle.net, Ubisoft Connect and Galaxy Client.\nRevert removes the rules this tweak created.";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["NearPing", "Network", "QoS", "Upload", "Bandwidth"];
    public override string? RiskNote => $"Applies Windows QoS throttle rules (ActiveStore) to 30 app executable names until Revert or a restart. Uploads from those apps are capped at {Mbps} Mbps. Shared exe names are also affected.";

    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        var tag = Guid.NewGuid().ToString("N");
        var prefix = $"Aurora-NP-Cap{Mbps}-{tag}-";
        var apply = NearPingData.QosThrottleApplyScript(prefix, Mbps * 1_000_000L, NearPingData.UploadCapApps);
        var undo = NearPingData.QosRemoveScript(prefix);
        await ctx.RunShellWithUndoAsync(apply, undo, 180, ct).ConfigureAwait(false);
        await ctx.SetDataAsync("qosCapTag", tag, ct).ConfigureAwait(false);
    }
}

public sealed class NpUploadCap1Tweak : NpUploadCapTweakBase { protected override int Mbps => 1; }
public sealed class NpUploadCap2Tweak : NpUploadCapTweakBase { protected override int Mbps => 2; }
public sealed class NpUploadCap5Tweak : NpUploadCapTweakBase { protected override int Mbps => 5; }
public sealed class NpUploadCap10Tweak : NpUploadCapTweakBase { protected override int Mbps => 10; }
public sealed class NpSiegeRegionDefaultTweak : BaseOptimization
{
    public override string Key => "np.siege-region-default";
    public override string Name => "Rainbow Six Siege: Ping-Based Region";
    public override string ShortDescription => "Sets DataCenterHint to default in Siege's GameSettings.ini so the game picks the lowest-ping region instead of a fixed data center.";
    public override string Details => "Edits %USERPROFILE%\\Documents\\My Games\\Rainbow Six - Siege\\<profile>\\GameSettings.ini under [ONLINE]: DataCenterHint = default.\nClose Siege before you apply. A full backup of the original file is kept in %LOCALAPPDATA%\\AuroraTweakingUtility\\nearping\\Siege until you revert.\nRevert copies the original file back and removes the backup.";
    public override TweakCategory Category => TweakCategory.UserExperience;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["NearPing", "Gaming", "Siege", "Region", "Latency"];
    public override string? RiskNote => "Edits your Siege GameSettings.ini. Close Siege before you apply. A full backup of the original file is kept until you revert; revert puts the old value back.";

    private static readonly Regex LinePattern = new(
        @"^([ \t]*DataCenterHint[ \t]*=[ \t]*)([A-Za-z0-9/_-]+)(?=[ \t]*(?:;[^\r\n]*)?\r?$)",
        RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SectionPattern = new(
        @"^[ \t]*\[([^\]\r\n]+)\]",
        RegexOptions.Multiline | RegexOptions.Compiled);

    private static readonly Regex ProfilePattern = new(@"^[A-Za-z0-9_. -]+$", RegexOptions.Compiled);

    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        foreach (var process in Process.GetProcesses())
        {
            string name;
            try
            {
                name = process.ProcessName;
            }
            catch
            {
                process.Dispose();
                continue;
            }
            process.Dispose();
            if (name.StartsWith("RainbowSix", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Close Rainbow Six Siege before you apply this tweak.");
        }

        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var baseDir = Path.Combine(documents, "My Games", "Rainbow Six - Siege");
        if (!Directory.Exists(baseDir) || IsReparse(baseDir))
            throw new InvalidOperationException("The Siege settings folder was not found in Documents.");

        var candidates = new List<(string Profile, string File)>();
        foreach (var dir in Directory.GetDirectories(baseDir))
        {
            var name = Path.GetFileName(dir);
            if (IsReparse(dir)) continue;
            var ini = Path.Combine(dir, "GameSettings.ini");
            if (File.Exists(ini) && !IsReparse(ini)) candidates.Add((name, ini));
        }
        if (candidates.Count != 1)
            throw new InvalidOperationException(candidates.Count == 0
                ? "No Siege GameSettings.ini was found."
                : "More than one Siege profile folder was found. Open Siege once with the profile you use and try again.");

        var (profile, file) = candidates[0];
        if (new FileInfo(file).Length > 4 * 1024 * 1024)
            throw new InvalidOperationException("GameSettings.ini is larger than 4 MB. It was not changed.");

        var original = File.ReadAllBytes(file);
        if (Array.IndexOf(original, (byte)0) >= 0)
            throw new InvalidOperationException("GameSettings.ini is not a text file. It was not changed.");
        var text = Encoding.Latin1.GetString(original);
        var match = SingleDataCenterMatch(text);
        if (match.Groups[2].Value.Equals("default", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("DataCenterHint is already default.");

        var backupDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AuroraTweakingUtility", "nearping", "Siege");
        Directory.CreateDirectory(backupDir);
        var safeProfile = ProfilePattern.IsMatch(profile) ? profile : "profile";
        var backup = Path.Combine(backupDir, safeProfile + ".bak");
        if (File.Exists(backup))
            throw new InvalidOperationException("A previous Siege backup exists. Revert the applied tweak first.");

        using (var backupStream = new FileStream(backup, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            backupStream.Write(original, 0, original.Length);
            backupStream.Flush(true);
        }

        try
        {
            var recorder = ctx.Recorder ?? throw new InvalidOperationException("This apply context is read-only.");
            await recorder.AddAsync(new RevertStep
            {
                Kind = RevertStepKind.FileRestore,
                Target = file,
                BackupPath = backup,
                Notes = "Restore the original Siege GameSettings.ini"
            }, ct).ConfigureAwait(false);
            await ctx.SetDataAsync("siegeProfile", profile, ct).ConfigureAwait(false);
            await ctx.SetDataAsync("siegeFile", file, ct).ConfigureAwait(false);
            await ctx.SetDataAsync("siegeBackup", backup, ct).ConfigureAwait(false);

            var newText = text[..match.Groups[2].Index] + "default" + text[(match.Groups[2].Index + match.Groups[2].Length)..];
            var newBytes = Encoding.Latin1.GetBytes(newText);
            AtomicWrite(file, original, newBytes);
        }
        catch
        {
            // No revert step was recorded, so do not leave an orphan backup that blocks the next apply.
            try { if (File.Exists(backup)) File.Delete(backup); } catch { /* best effort */ }
            throw;
        }
    }

    protected override Task RevertCoreAsync(ApplyContext ctx, RevertRecord record, CancellationToken ct)
    {
        if (record.Data.TryGetValue("siegeBackup", out var backup)
            && record.Data.TryGetValue("siegeFile", out var file)
            && !string.IsNullOrWhiteSpace(backup)
            && File.Exists(backup))
        {
            // Delete the backup only when the original file is really back in place. If the
            // file restore failed, keep the backup so the user can still recover.
            try
            {
                if (File.Exists(file) && File.ReadAllBytes(file).AsSpan().SequenceEqual(File.ReadAllBytes(backup)))
                {
                    File.Delete(backup);
                }
            }
            catch
            {
                // Keep the backup on any read error.
            }
        }
        return Task.CompletedTask;
    }

    private static Match SingleDataCenterMatch(string text)
    {
        var matches = LinePattern.Matches(text);
        if (matches.Count != 1)
            throw new InvalidOperationException(matches.Count == 0
                ? "DataCenterHint was not found under [ONLINE] in GameSettings.ini."
                : "More than one DataCenterHint line was found in GameSettings.ini. It was not changed.");
        var match = matches[0];
        var header = SectionPattern.Matches(text).Cast<Match>()
            .Where(m => m.Index < match.Index)
            .OrderByDescending(m => m.Index)
            .FirstOrDefault();
        if (header is null || !header.Groups[1].Value.Trim().Equals("ONLINE", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("DataCenterHint is not under [ONLINE] in GameSettings.ini. It was not changed.");
        return match;
    }

    private static bool IsReparse(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

    private static void AtomicWrite(string file, byte[] expectedOriginal, byte[] newBytes)
    {
        var current = File.ReadAllBytes(file);
        if (!current.AsSpan().SequenceEqual(expectedOriginal))
            throw new InvalidOperationException("GameSettings.ini changed while it was being edited. No changes were made.");

        var temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(newBytes, 0, newBytes.Length);
                stream.Flush(true);
            }
            File.Replace(temp, file, null);
            if (!File.ReadAllBytes(file).AsSpan().SequenceEqual(newBytes))
                throw new InvalidOperationException("GameSettings.ini could not be verified after the edit.");
        }
        finally
        {
            if (File.Exists(temp))
            {
                try { File.Delete(temp); } catch { /* best effort */ }
            }
        }
    }
}
public sealed class NpWifiReconnectTweak : BaseOptimization
{
    public override string Key => "np.wifi-reconnect";
    public override string Name => "Reconnect Wi-Fi Adapter";
    public override string ShortDescription => "Restarts the active Wi-Fi adapter and waits for the link to come back.";
    public override string Details => "Runs PowerShell NetAdapter commands on the active physical Wi-Fi adapter:\nRestart-NetAdapter -Name <adapter> -Confirm:$false, then waits up to 30 seconds for the adapter to be Up with a gateway.\nThis is a one-time action: Revert only clears the card and does not undo the restart.";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Moderate;
    public override IReadOnlyList<string> Tags => ["NearPing", "Network", "Wi-Fi", "Tools"];
    public override string? RiskNote => "The Wi-Fi connection drops for a few seconds while the adapter restarts. Saved networks stay on the PC.";

    private const string ApplyScript =
        """
        Import-Module (Join-Path $PSHOME 'Modules\NetAdapter\NetAdapter.psd1')
        $adapters = @(Get-NetAdapter -Physical | Where-Object { ($_.InterfaceType -eq 71 -or $_.PhysicalMediaType -like 'Native 802.11*') })
        if ($adapters.Count -eq 0) { throw 'No active Wi-Fi adapter.' }
        $adapter = @($adapters | Where-Object { $_.Status -eq 'Up' }) | Select-Object -First 1
        if (-not $adapter) { $adapter = $adapters[0] }
        $name = [WildcardPattern]::Escape([string]$adapter.Name)
        Restart-NetAdapter -Name $name -Confirm:$false
        $ok = $false
        for ($w = 0; $w -lt 30; $w++) {
          Start-Sleep -Seconds 1
          $a = Get-NetAdapter -Name $name -ErrorAction SilentlyContinue
          if ($a -and $a.Status -eq 'Up') {
            $gw = @(Get-NetRoute -InterfaceIndex $a.ifIndex -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue)
            if ($gw.Count -gt 0) { $ok = $true; break }
          }
        }
        if (-not $ok) { throw 'The Wi-Fi link did not come back in time.' }
        exit 0
        """;

    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        await ctx.RunShellWithUndoAsync(ApplyScript, "exit 0", 60, ct).ConfigureAwait(false);
    }
}

public sealed class NpFlushDnsTweak : BaseOptimization
{
    public override string Key => "np.flush-dns";
    public override string Name => "Flush DNS Cache";
    public override string ShortDescription => "Clears the Windows DNS cache so new lookups use fresh records.";
    public override string Details => "Runs ipconfig.exe /flushdns.\nThis is a one-time action: Revert only clears the card and does not undo the flush.";
    public override TweakCategory Category => TweakCategory.Network;
    public override RiskLevel Risk => RiskLevel.Safe;
    public override IReadOnlyList<string> Tags => ["NearPing", "Network", "DNS", "Tools"];

    protected override async Task ApplyCoreAsync(ApplyContext ctx, CancellationToken ct)
    {
        const string apply = "& (Join-Path $env:SystemRoot 'System32\\ipconfig.exe') /flushdns | Out-Null; exit $LASTEXITCODE";
        await ctx.RunShellWithUndoAsync(apply, "exit 0", 30, ct).ConfigureAwait(false);
    }
}
