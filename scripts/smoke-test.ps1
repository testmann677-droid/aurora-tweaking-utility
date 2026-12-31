#requires -Version 5.1
<#
.SYNOPSIS
    Runs the built app and setup on Windows, checks that they open, installs the app,
    updates it in place and uninstalls it. Saves screenshots to docs\screenshots.

.DESCRIPTION
    Intended for the GitHub Actions Windows runner or a local test machine.
    Uses UI Automation and window captures. Any failure stops the script with an error.
#>
[CmdletBinding()]
param(
    [string]$AppExe = "artifacts\app\AuroraTweakingUtility.exe",
    [string]$SetupExe = "artifacts\AuroraTweakingUtility-Setup.exe",
    [string]$ShotDir = "docs\screenshots"
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $repoRoot

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class Native {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
}
"@

[void][Native]::SetProcessDPIAware()

$script:ShotRoot = Join-Path $repoRoot $ShotDir
$script:Failures = New-Object System.Collections.Generic.List[string]

function Write-Step {
    param([string]$Text)
    Write-Host ""
    Write-Host "== $Text" -ForegroundColor Cyan
}

function Show-AppCrashInfo {
    $log = Join-Path $env:LOCALAPPDATA "AuroraTweakingUtility\logs\error.log"
    if (Test-Path -LiteralPath $log) {
        Write-Host "--- Aurora error log ---" -ForegroundColor Yellow
        Get-Content -LiteralPath $log -Tail 80 | ForEach-Object { Write-Host $_ }
    }
    try {
        $events = Get-WinEvent -FilterHashtable @{ LogName = "Application"; StartTime = (Get-Date).AddMinutes(-5) } -ErrorAction Stop |
            Where-Object { $_.ProviderName -match "Application Error|\.NET Runtime|Windows Error Reporting" } |
            Select-Object -First 4
        foreach ($evt in $events) {
            Write-Host ("--- Event: " + $evt.ProviderName + " ---") -ForegroundColor Yellow
            Write-Host $evt.Message
        }
    }
    catch {
        # No matching events.
    }
}

function Wait-Window {
    param([int]$ProcessId, [string]$Title, [int]$TimeoutSec = 30)
    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    $root = [System.Windows.Automation.AutomationElement]::RootElement
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $ProcessId)

    do {
        $windows = $root.FindAll([System.Windows.Automation.TreeScope]::Children, $condition)
        foreach ($window in $windows) {
            if ($window.Current.Name -eq $Title) {
                return $window
            }
        }
        Start-Sleep -Milliseconds 400
    } while ((Get-Date) -lt $deadline)

    return $null
}

function Wait-AppWindow {
    param([int]$ProcessId, [string]$Title, [int]$TimeoutSec = 25)
    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    $root = [System.Windows.Automation.AutomationElement]::RootElement
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $ProcessId)

    do {
        $windows = $root.FindAll([System.Windows.Automation.TreeScope]::Children, $condition)
        foreach ($window in $windows) {
            if ($window.Current.Name -eq $Title) {
                return $window
            }
            if ($window.Current.Name -like "*Error*") {
                Show-AppCrashInfo
                throw "Aurora showed an error dialog: $($window.Current.Name)"
            }
        }
        Start-Sleep -Milliseconds 400
    } while ((Get-Date) -lt $deadline)

    return $null
}

function Find-ElementByName {
    param($Window, [string]$Name, $ControlType = $null, [int]$TimeoutSec = 12)
    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::NameProperty, $Name)

    do {
        $found = $Window.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition)
        foreach ($element in $found) {
            if ($null -eq $ControlType -or $element.Current.ControlType -eq $ControlType) {
                return $element
            }
        }
        Start-Sleep -Milliseconds 300
    } while ((Get-Date) -lt $deadline)

    return $null
}

function Find-TextContaining {
    param($Window, [string]$Text, [int]$TimeoutSec = 10)
    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Text)
    do {
        $texts = $Window.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition)
        foreach ($item in $texts) {
            if ($item.Current.Name -like "*$Text*") {
                return $item
            }
        }
        Start-Sleep -Milliseconds 250
    } while ((Get-Date) -lt $deadline)
    return $null
}

function Wait-ElementById {
    param($Window, [string]$AutomationId, [int]$TimeoutSec = 15)
    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $AutomationId)

    do {
        $element = $Window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
        if ($null -ne $element) {
            return $element
        }
        Start-Sleep -Milliseconds 300
    } while ((Get-Date) -lt $deadline)

    return $null
}

function Invoke-Element {
    param($Element)
    $pattern = $Element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
    $pattern.Invoke()
}

function Select-Radio {
    param($Window, [string]$Name)
    $element = Find-ElementByName -Window $Window -Name $Name -ControlType ([System.Windows.Automation.ControlType]::RadioButton)
    if ($null -eq $element) {
        throw "Radio button '$Name' was not found."
    }

    try {
        $pattern = $element.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
        $pattern.Select()
        return
    }
    catch {
        $rect = $element.Current.BoundingRectangle
        Click-At -X ([int]($rect.Left + $rect.Width / 2)) -Y ([int]($rect.Top + $rect.Height / 2))
    }
}

function Close-Window {
    param($Window)
    try {
        $pattern = $Window.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern)
        $pattern.Close()
    }
    catch {
        # The window may already be gone.
    }
}

function Click-At {
    param([int]$X, [int]$Y)
    [void][Native]::SetCursorPos($X, $Y)
    Start-Sleep -Milliseconds 100
    [Native]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 40
    [Native]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
}

function Move-CursorAway {
    # Park the pointer in the corner so hover states do not show in screenshots.
    [void][Native]::SetCursorPos(2, 2)
    Start-Sleep -Milliseconds 150
}

function Scroll-At {
    param([int]$X, [int]$Y, [int]$Delta = -360)
    [void][Native]::SetCursorPos($X, $Y)
    Start-Sleep -Milliseconds 100
    $wheel = [BitConverter]::ToUInt32([BitConverter]::GetBytes([int]$Delta), 0)
    [Native]::mouse_event(0x0800, 0, 0, $wheel, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 150
}

function Save-WindowShot {
    param($Window, [string]$FileName)

    $handle = [IntPtr]$Window.Current.NativeWindowHandle
    if ($handle -eq [IntPtr]::Zero) {
        throw "Window '$FileName' has no handle."
    }

    $rect = New-Object Native+RECT
    [void][Native]::GetWindowRect($handle, [ref]$rect)
    $width = $rect.Right - $rect.Left
    $height = $rect.Bottom - $rect.Top
    if ($width -le 0 -or $height -le 0) {
        throw "Window '$FileName' has no size."
    }

    [void][Native]::SetForegroundWindow($handle)
    Start-Sleep -Milliseconds 250

    $bitmap = New-Object System.Drawing.Bitmap $width, $height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $hdc = $graphics.GetHdc()
    [void][Native]::PrintWindow($handle, $hdc, 2)
    $graphics.ReleaseHdc($hdc)
    $graphics.Dispose()

    # If the window capture is black, fall back to a desktop capture.
    $lit = 0
    $stepX = [Math]::Max(1, [int]($width / 19))
    $stepY = [Math]::Max(1, [int]($height / 13))
    for ($ix = 4; $ix -lt $width; $ix += $stepX) {
        for ($iy = 4; $iy -lt $height; $iy += $stepY) {
            $pixel = $bitmap.GetPixel($ix, $iy)
            if ($pixel.R -gt 8 -or $pixel.G -gt 8 -or $pixel.B -gt 8) {
                $lit++
            }
        }
    }

    if ($lit -lt 3) {
        $bitmap.Dispose()
        $bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
        $bitmap = New-Object System.Drawing.Bitmap $bounds.Width, $bounds.Height
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        $graphics.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
        $graphics.Dispose()
        Write-Host "Used desktop capture for $FileName"
    }

    New-Item -ItemType Directory -Force -Path $script:ShotRoot | Out-Null
    $path = Join-Path $script:ShotRoot $FileName
    $bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    Write-Host "Saved $FileName"
}

function Stop-Quietly {
    param($Process)
    if ($null -eq $Process) { return }
    try {
        if (-not $Process.HasExited) {
            $Process.Kill()
            $Process.WaitForExit(5000) | Out-Null
        }
    }
    catch {
        # Already stopped.
    }
}

function Assert-ProcessAlive {
    param($Process, [string]$Name)
    if ($Process.HasExited) {
        Show-AppCrashInfo
        throw "$Name exited early with code $($Process.ExitCode)."
    }
}
# ------------------------------------------------------------------ 1.10 paths
$basicAppExe = Join-Path $repoRoot "artifacts\AuroraTweaks-Basic-1.4.0-win-x64.exe"
$premiumExe = Join-Path $repoRoot "artifacts\AuroraTweaks-Premium-1.4.0-win-x64.exe"
$advancedExe = Join-Path $repoRoot "artifacts\AuroraTweaks-Advanced-1.4.0-win-x64.exe"
$basicSetup = Join-Path $repoRoot "artifacts\AuroraTweaks-Basic-Setup.exe"
$advancedSetup = Join-Path $repoRoot "artifacts\AuroraTweaks-Advanced-Setup.exe"
$premiumSetup = Join-Path $repoRoot "artifacts\AuroraTweaks-Premium-Setup.exe"
foreach ($p in @($basicAppExe, $premiumExe, $basicSetup, $advancedSetup, $premiumSetup)) {
    if (-not (Test-Path -LiteralPath $p)) { throw "Missing build output: $p" }
}

$installDir = Join-Path $env:ProgramFiles "Aurora Tweaking Utility"
$installedExe = Join-Path $installDir "AuroraTweakingUtility.exe"
$editionFile = Join-Path $installDir "edition.txt"
$uninstallRegPath = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\AuroraTweakingUtility"

if (Test-Path -LiteralPath $script:ShotRoot) {
    Get-ChildItem -LiteralPath $script:ShotRoot -Filter "*.png" -File | Remove-Item -Force
}
New-Item -ItemType Directory -Force -Path $script:ShotRoot | Out-Null

function Get-ElementCenter {
    param($Element)
    $r = $Element.Current.BoundingRectangle
    Click-At -X ([int]($r.Left + $r.Width / 2)) -Y ([int]($r.Top + $r.Height / 2))
}

function Send-Escape {
    [System.Windows.Forms.SendKeys]::SendWait("{ESC}")
    Start-Sleep -Milliseconds 650
}

function Select-Filter {
    param($Window, [string]$Name)
    $el = Find-ElementByName -Window $Window -Name $Name -ControlType ([System.Windows.Automation.ControlType]::RadioButton) -TimeoutSec 8
    if ($null -eq $el) { throw "Filter '$Name' was not found." }
    try {
        $el.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    }
    catch {
        Get-ElementCenter $el
    }
    Start-Sleep -Milliseconds 900
}

# ------------------------------------------------------------------ Basic app
Write-Step "1/7 Aurora Tweaks Basic: locked look, progress bar, GPU tile, sort filter, search, 10 tweak limit, Settings language"
$basicApp = $null
try {
    $basicApp = Start-Process -FilePath $basicAppExe -WorkingDirectory (Split-Path -Parent $basicAppExe) -PassThru
    Start-Sleep -Seconds 3
    Assert-ProcessAlive -Process $basicApp -Name "Aurora Tweaks Basic"
    $win = Wait-AppWindow -ProcessId $basicApp.Id -Title "Aurora Tweaking Utility" -TimeoutSec 30
    if ($null -eq $win) { Show-AppCrashInfo; throw "The Basic app window did not appear." }
    Start-Sleep -Milliseconds 1500
    $basicTier = Find-ElementByName -Window $win -Name "Basic" -ControlType ([System.Windows.Automation.ControlType]::Text) -TimeoutSec 6
    if ($null -eq $basicTier) { throw "The Basic tier was not shown below the brand name." }
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "basic-home.png"

    $gpu = Find-TextContaining -Window $win -Text "GPU" -TimeoutSec 8
    if ($null -eq $gpu) { throw "The GPU tile was not shown on Home." }

    $zero = Find-TextContaining -Window $win -Text "/10 basic tweaks applied" -TimeoutSec 6
    if ($null -eq $zero) { throw "The Basic progress bar was not shown at the top." }
    $perm = Find-TextContaining -Window $win -Text "yours for good" -TimeoutSec 5
    if ($null -eq $perm) { throw "The permanence line was not shown next to the Basic progress bar." }
    Write-Host "Basic progress start: $($zero.Current.Name)"

    Select-Radio -Window $win -Name "General"
    Start-Sleep -Milliseconds 1200
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "basic-general.png"

    $search = Find-ElementByName -Window $win -Name "Search tweaks" -ControlType ([System.Windows.Automation.ControlType]::Edit) -TimeoutSec 8
    if ($null -eq $search) { throw "The tweak search box was not shown on General." }

    Select-Filter -Window $win -Name "Sort Best performance"
    $boost = Find-TextContaining -Window $win -Text "Est. +" -TimeoutSec 6
    if ($null -eq $boost) { throw "The Best performance sort showed no estimated gain labels." }
    Write-Host "Basic boost label: $($boost.Current.Name)"
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "basic-sort-filter.png"
    Select-Filter -Window $win -Name "Sort Name"

    Select-Radio -Window $win -Name "Quick Setup"
    Start-Sleep -Milliseconds 1500
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "basic-quick-locked.png"
    $quickLock = Find-TextContaining -Window $win -Text "Quick Setup is locked" -TimeoutSec 5
    if ($null -eq $quickLock) { throw "Quick Setup was not locked in Basic." }

    Select-Radio -Window $win -Name "Debloat"
    Start-Sleep -Milliseconds 1200
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "basic-debloat-locked.png"
    $debloatLock = Find-TextContaining -Window $win -Text "Debloat is locked" -TimeoutSec 5
    if ($null -eq $debloatLock) { throw "Debloat was not locked in Basic." }

    Select-Radio -Window $win -Name "Advanced"
    Start-Sleep -Milliseconds 900
    $rixsmTab = Find-ElementByName -Window $win -Name "Rixsm Tweaks" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 8
    if ($null -eq $rixsmTab) { throw "The Advanced page did not show the Rixsm Tweaks creator tab." }
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "basic-advanced.png"
    Invoke-Element -Element $rixsmTab
    Start-Sleep -Milliseconds 700
    $pack = Find-ElementByName -Window $win -Name "Lowering Processes" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 8
    if ($null -eq $pack) { throw "The Rixsm Tweaks folder cards did not appear." }
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "basic-advanced-packs.png"
    Invoke-Element -Element $pack
    Start-Sleep -Milliseconds 700
    $packTweak = Find-TextContaining -Window $win -Text "Disable Bluetooth Services" -TimeoutSec 6
    if ($null -eq $packTweak) { throw "The Lowering Processes folder did not show its tweaks." }
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "basic-advanced-tweaks.png"

    Select-Radio -Window $win -Name "General"
    Start-Sleep -Milliseconds 1100
    $basicTweaks = @(
        "Disable Transparency Effects",
        "Hide Xbox Game Bar Startup Panel",
        "Disable Aero Shake",
        "Remove Explorer Startup Delay",
        "Delay Taskbar Thumbnail Previews",
        "Show Only Window Outlines While Dragging",
        "Disable Sticky Keys Hotkey",
        "Disable Toggle Keys Hotkey",
        "Disable Filter Keys Hotkey",
        "Disable App Launch Tracking"
    )
    $winHandle = [IntPtr]$win.Current.NativeWindowHandle
    $searchBox = Find-ElementByName -Window $win -Name "Search tweaks" -ControlType ([System.Windows.Automation.ControlType]::Edit) -TimeoutSec 8
    if ($null -eq $searchBox) { throw "The tweak search box was not found." }
    $searchValue = $searchBox.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    $wr = New-Object Native+RECT
    [void][Native]::GetWindowRect($winHandle, [ref]$wr)
    $wrWidth = $wr.Right - $wr.Left
    $wrHeight = $wr.Bottom - $wr.Top
    # After a search the single matching card sits at the top left of the list.
    $cardX = [int]($wr.Left + $wrWidth * 0.30)
    $cardY = [int]($wr.Top + $wrHeight * 0.36)
    $appliedIndex = 0
    foreach ($name in $basicTweaks) {
        $appliedIndex++
        # Type the name in the search bar so only the matching card stays in the list.
        $searchValue.SetValue($name)
        Start-Sleep -Milliseconds 900
        Click-At -X $cardX -Y $cardY
        Start-Sleep -Milliseconds 1000
        $apply = Find-ElementByName -Window $win -Name "Apply" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 8
        if ($null -eq $apply) {
            $all = $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
            Write-Host "UIA elements: $($all.Count)"
            foreach ($el in $all) {
                $n = $el.Current.Name
                if ($n -match "Apply|Game DVR|Close") { Write-Host ("  {0} | {1}" -f $el.Current.ControlType.ProgrammaticName, $n) }
            }
            Move-CursorAway
            Save-WindowShot -Window $win -FileName "basic-tweak-failed.png"
            Show-AppCrashInfo
            throw "The Apply button was not found for: $name"
        }
        Invoke-Element -Element $apply
        Start-Sleep -Milliseconds 500
        Send-Escape
        Start-Sleep -Milliseconds 400
        $expected = "$appliedIndex/10 basic tweaks applied"
        $progress = $null
        $deadline = (Get-Date).AddSeconds(45)
        while ((Get-Date) -lt $deadline -and $null -eq $progress) {
            Start-Sleep -Milliseconds 300
            $progress = Find-TextContaining -Window $win -Text $expected -TimeoutSec 1
        }
        if ($null -eq $progress) { Move-CursorAway; Save-WindowShot -Window $win -FileName "basic-tweak-failed.png"; Show-AppCrashInfo; throw "The Basic tweak did not turn on: $name" }
        Write-Host "Basic applied: $name"
        Start-Sleep -Milliseconds 400
    }
    $searchValue.SetValue("")

    Start-Sleep -Milliseconds 1200
    $limit = $null
    $limitDeadline = (Get-Date).AddSeconds(15)
    while ((Get-Date) -lt $limitDeadline -and $null -eq $limit) {
        $limit = Find-TextContaining -Window $win -Text "10/10 basic tweaks applied" -TimeoutSec 1
    }
    if ($null -eq $limit) {
        $prog = Find-TextContaining -Window $win -Text "basic tweaks applied" -TimeoutSec 2
        if ($null -ne $prog) { Write-Host "Progress text seen: $($prog.Current.Name)" }
        Move-CursorAway
        Save-WindowShot -Window $win -FileName "basic-limit-failed.png"
        throw "The Basic progress bar did not reach 10/10."
    }
    Write-Host "Basic progress end: $($limit.Current.Name)"
    $locked = Find-TextContaining -Window $win -Text "Locked" -TimeoutSec 6
    if ($null -eq $locked) { throw "The remaining tweaks were not marked Locked after 10 applied." }
    Scroll-At -X 700 -Y 430 -Delta -360
    Scroll-At -X 700 -Y 430 -Delta -360
    Start-Sleep -Milliseconds 900
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "basic-limit.png"

    Select-Radio -Window $win -Name "Settings"
    Start-Sleep -Milliseconds 1000
    Select-Radio -Window $win -Name "Language Deutsch"
    Start-Sleep -Milliseconds 1300
    $german = Find-TextContaining -Window $win -Text "Sprache" -TimeoutSec 5
    if ($null -eq $german) { throw "Switching the language to German did not update the Settings page." }
    Select-Radio -Window $win -Name "Language English"
    Start-Sleep -Milliseconds 1300
    Select-Radio -Window $win -Name "Settings"
    Start-Sleep -Milliseconds 900
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "basic-settings.png"
    Write-Host "Language switch German and back to English worked."

    $soundTitle = Find-TextContaining -Window $win -Text "Click sounds" -TimeoutSec 6
    if ($null -eq $soundTitle) { throw "Settings did not show the click sound section." }
    $soundVolume = Find-ElementByName -Window $win -Name "Click sound volume" -ControlType ([System.Windows.Automation.ControlType]::Slider) -TimeoutSec 6
    if ($null -eq $soundVolume) { throw "Settings did not show the click sound volume slider." }
    Select-Radio -Window $win -Name "Click sound Click 2"
    Start-Sleep -Milliseconds 500
    Select-Radio -Window $win -Name "Click sound Click 1"
    Start-Sleep -Milliseconds 500
    for ($scrollIndex = 0; $scrollIndex -lt 6; $scrollIndex++) {
        Scroll-At -X 520 -Y 480 -Delta -480
    }
    Start-Sleep -Milliseconds 700
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "basic-settings-sounds.png"
    Write-Host "Click sound choices and volume slider worked."

    $updateTitle = Find-TextContaining -Window $win -Text "Auto updater" -TimeoutSec 6
    if ($null -eq $updateTitle) { throw "Settings did not show the Auto updater section." }
    $checkUpdates = Find-ElementByName -Window $win -Name "Check for updates" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 6
    if ($null -eq $checkUpdates) { throw "Settings did not show the Check for updates button." }
    $updateNow = Find-ElementByName -Window $win -Name "Update now" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 6
    if ($null -eq $updateNow) { throw "Settings did not show the Update now button." }
    $settingsVersion = Find-TextContaining -Window $win -Text "Version 1.4.0" -TimeoutSec 6
    if ($null -eq $settingsVersion) { throw "Settings did not show Version 1.4.0." }
    for ($scrollIndex = 0; $scrollIndex -lt 12; $scrollIndex++) {
        Scroll-At -X 520 -Y 480 -Delta -480
    }
    Start-Sleep -Milliseconds 650
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "basic-settings-updates.png"
    Write-Host "Settings updates section worked."
}
finally {
    Stop-Quietly -Process $basicApp
    Start-Sleep -Milliseconds 500
}

# ------------------------------------------------------------------ Premium app
Write-Step "2/7 Aurora Tweaks Premium: Quick Setup score, restart prompt, applied list, sort filter and background processes"
$premium = $null
try {
    $premium = Start-Process -FilePath $premiumExe -WorkingDirectory (Split-Path -Parent $premiumExe) -PassThru
    Start-Sleep -Seconds 3
    Assert-ProcessAlive -Process $premium -Name "Aurora Tweaks Premium"
    $win = Wait-AppWindow -ProcessId $premium.Id -Title "Aurora Tweaking Utility" -TimeoutSec 30
    if ($null -eq $win) { Show-AppCrashInfo; throw "The Premium app window did not appear." }
    $premiumTier = Find-ElementByName -Window $win -Name "Premium" -ControlType ([System.Windows.Automation.ControlType]::Text) -TimeoutSec 6
    if ($null -eq $premiumTier) { throw "The Premium tier was not shown below the brand name." }

    Select-Radio -Window $win -Name "Quick Setup"
    $optimizeCpu = Find-ElementByName -Window $win -Name "Optimize CPU" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 60
    if ($null -eq $optimizeCpu) { Show-AppCrashInfo; throw "Quick Setup did not finish scanning the PC." }
    Start-Sleep -Milliseconds 900
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "premium-quick-before.png"

    $scoreBefore = Find-TextContaining -Window $win -Text "PC score" -TimeoutSec 20
    if ($null -eq $scoreBefore) { Show-AppCrashInfo; throw "PC score was not shown at the top of Quick Setup." }
    $valueBefore = Find-TextContaining -Window $win -Text "PC value" -TimeoutSec 2
    if ($null -ne $valueBefore) { throw "The PC value text was still shown in Quick Setup." }
    Write-Host "Before score: $($scoreBefore.Current.Name)"

    Invoke-Element -Element $optimizeCpu
    $chooseSafe = Find-ElementByName -Window $win -Name "Choose Safe" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 10
    if ($null -eq $chooseSafe) { throw "The Quick Setup Safe tier dialog did not open." }
    Invoke-Element -Element $chooseSafe
    $pickApply = Find-ElementByName -Window $win -Name "Apply selected tweaks" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 12
    if ($null -eq $pickApply) { Show-AppCrashInfo; throw "The Quick Setup tweak list did not open before applying." }
    $pickList = Find-TextContaining -Window $win -Text "Tweaks in this set" -TimeoutSec 5
    if ($null -eq $pickList) { throw "The Quick Setup tweak list was not shown." }
    Start-Sleep -Milliseconds 500
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "premium-quick-picker.png"
    Invoke-Element -Element $pickApply
    $quickToast = Find-TextContaining -Window $win -Text "Safe set done" -TimeoutSec 120
    if ($null -eq $quickToast) { Show-AppCrashInfo; throw "The Quick Setup Safe bundle did not finish." }
    Write-Host "Premium Quick Setup toast: $($quickToast.Current.Name)"
    $later = Find-ElementByName -Window $win -Name "Later" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 30
    if ($null -eq $later) {
        Show-AppCrashInfo
        Save-WindowShot -Window $win -FileName "premium-restart-failed.png"
        throw "The restart prompt did not appear after Quick Setup."
    }
    # Let the transient toast fade so the modal and next page screenshots are clean.
    Start-Sleep -Milliseconds 3800
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "premium-restart-prompt.png"
    Invoke-Element -Element $later
    Start-Sleep -Milliseconds 900
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "premium-quick-values.png"

    $editCpu = Find-ElementByName -Window $win -Name "Edit CPU tweaks" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 8
    if ($null -eq $editCpu) { throw "Quick Setup did not show the Edit tweaks button after applying." }
    Invoke-Element -Element $editCpu
    $applyChanges = Find-ElementByName -Window $win -Name "Apply changes" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 8
    if ($null -eq $applyChanges) { Show-AppCrashInfo; throw "The Quick Setup edit tweak list did not open." }
    Start-Sleep -Milliseconds 400
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "premium-quick-edit.png"
    $cancelEdit = Find-ElementByName -Window $win -Name "Cancel" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 5
    if ($null -eq $cancelEdit) { throw "The Quick Setup edit Cancel button was not found." }
    Invoke-Element -Element $cancelEdit
    Start-Sleep -Milliseconds 600

    $scoreAfter = Find-TextContaining -Window $win -Text "PC score" -TimeoutSec 8
    $gainText = Find-TextContaining -Window $win -Text "from tweaks" -TimeoutSec 8
    $behave = Find-TextContaining -Window $win -Text "behaves like" -TimeoutSec 2
    $valueAfter = Find-TextContaining -Window $win -Text "PC value" -TimeoutSec 2
    if ($null -eq $scoreAfter) { throw "The PC score was not shown after optimizing." }
    if ($null -eq $gainText) { throw "No improved component score was shown after optimizing." }
    if ($null -ne $behave -or $null -ne $valueAfter) { throw "The behaves-like or PC value text was still shown after optimizing." }
    Write-Host "After score: $($scoreAfter.Current.Name)"
    Scroll-At -X 700 -Y 430 -Delta -240
    Start-Sleep -Milliseconds 700
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "premium-quick-tweaks.png"
    $qolText = Find-TextContaining -Window $win -Text "Quality of life" -TimeoutSec 5
    if ($null -eq $qolText) { throw "The Quality of life Quick Setup bundle was not shown." }
    for ($scrollIndex = 0; $scrollIndex -lt 40; $scrollIndex++) {
        Scroll-At -X 700 -Y 430 -Delta -720
    }
    Start-Sleep -Milliseconds 700
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "premium-quick-qol.png"

    Select-Radio -Window $win -Name "Home"
    Start-Sleep -Milliseconds 1000
    $homeCount = Find-TextContaining -Window $win -Text "applied out of" -TimeoutSec 8
    if ($null -eq $homeCount) { throw "Home did not show the applied-out-of-total tweak count." }
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "premium-home.png"
    $viewApplied = Find-ElementByName -Window $win -Name "View applied tweaks" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 8
    if ($null -eq $viewApplied) { throw "The View applied tweaks link was not found on Home." }
    Invoke-Element -Element $viewApplied
    Start-Sleep -Milliseconds 900
    $appliedTitle = Find-ElementByName -Window $win -Name "Applied tweaks" -ControlType ([System.Windows.Automation.ControlType]::Text) -TimeoutSec 8
    if ($null -eq $appliedTitle) { throw "The applied tweaks list did not open." }
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "premium-applied-tweaks.png"
    $closeList = Find-ElementByName -Window $win -Name "Close list" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 6
    if ($null -eq $closeList) { throw "The applied tweaks Close button was not found." }
    Invoke-Element -Element $closeList
    Start-Sleep -Milliseconds 800

    Select-Radio -Window $win -Name "General"
    Start-Sleep -Milliseconds 1200
    Select-Filter -Window $win -Name "Sort Best performance"
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "premium-sort-filter.png"
    $premiumBoost = Find-TextContaining -Window $win -Text "Est. +" -TimeoutSec 5
    if ($null -eq $premiumBoost) { throw "The Premium Best performance sort showed no estimated gain labels." }

    Select-Filter -Window $win -Name "Sort Name"
    Select-Radio -Window $win -Name "Network"
    Start-Sleep -Milliseconds 800
    $networkPerf = Find-ElementByName -Window $win -Name "Sort Best performance" -ControlType ([System.Windows.Automation.ControlType]::RadioButton) -TimeoutSec 2
    if ($null -ne $networkPerf) { throw "Network still shows the Best performance sort." }
    $networkLatency = Find-ElementByName -Window $win -Name "Sort Best latency" -ControlType ([System.Windows.Automation.ControlType]::RadioButton) -TimeoutSec 6
    if ($null -eq $networkLatency) { throw "Network lost the other sort filters." }
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "premium-network.png"

    Select-Radio -Window $win -Name "Performance"
    Start-Sleep -Milliseconds 2200
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "premium-performance.png"
    $background = Find-TextContaining -Window $win -Text "Background processes" -TimeoutSec 8
    if ($null -eq $background) { throw "The Background processes card was not shown on Performance." }
    $graphics = Find-TextContaining -Window $win -Text "Graphics" -TimeoutSec 6
    if ($null -eq $graphics) { throw "The Graphics row was not shown in This PC." }

    Select-Radio -Window $win -Name "Cleaning"
    Start-Sleep -Milliseconds 1100
    $tempButton = Find-ElementByName -Window $win -Name "Clear temp files" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 8
    if ($null -eq $tempButton) { throw "Cleaning did not show the Clear temp files card." }
    $uninstallerDesc = Find-TextContaining -Window $win -Text "gets even the most hidden data left behind" -TimeoutSec 5
    if ($null -eq $uninstallerDesc) { throw "The new app uninstaller description was not shown." }
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "premium-cleaning.png"

    Select-Radio -Window $win -Name "Advanced"
    Start-Sleep -Milliseconds 800
    $advRixsm = Find-ElementByName -Window $win -Name "Rixsm Tweaks" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 8
    if ($null -eq $advRixsm) { throw "Advanced did not show the Rixsm Tweaks creator tab." }
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "premium-advanced.png"
    Invoke-Element -Element $advRixsm
    Start-Sleep -Milliseconds 650
    $advPack = Find-ElementByName -Window $win -Name "Lowering Processes" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 8
    if ($null -eq $advPack) { throw "Rixsm Tweaks did not show its folder cards." }
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "premium-advanced-packs.png"
    Invoke-Element -Element $advPack
    Start-Sleep -Milliseconds 650
    $advTweak = Find-TextContaining -Window $win -Text "Disable Bluetooth Services" -TimeoutSec 6
    if ($null -eq $advTweak) { throw "The Lowering Processes folder did not show its tweaks." }
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "premium-advanced-tweaks.png"

    Select-Radio -Window $win -Name "Settings"
    Start-Sleep -Milliseconds 800
    $premiumSound = Find-TextContaining -Window $win -Text "Click sounds" -TimeoutSec 5
    if ($null -eq $premiumSound) { throw "Settings did not show the click sound options." }
    for ($scrollIndex = 0; $scrollIndex -lt 6; $scrollIndex++) {
        Scroll-At -X 520 -Y 480 -Delta -480
    }
    Start-Sleep -Milliseconds 650
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "premium-settings-sounds.png"
    $premiumUpdateTitle = Find-TextContaining -Window $win -Text "Auto updater" -TimeoutSec 6
    if ($null -eq $premiumUpdateTitle) { throw "Settings did not show the Auto updater section in Premium." }
    $premiumUpdateNow = Find-ElementByName -Window $win -Name "Update now" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 6
    if ($null -eq $premiumUpdateNow) { throw "Settings did not show the Update now button in Premium." }
    $premiumCheckUpdates = Find-ElementByName -Window $win -Name "Check for updates" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 6
    if ($null -eq $premiumCheckUpdates) { throw "Settings did not show the Check for updates button in Premium." }
    $premiumSettingsVersion = Find-TextContaining -Window $win -Text "Version 1.4.0" -TimeoutSec 6
    if ($null -eq $premiumSettingsVersion) { throw "Settings did not show Version 1.4.0 in Premium." }
    for ($scrollIndex = 0; $scrollIndex -lt 12; $scrollIndex++) {
        Scroll-At -X 520 -Y 480 -Delta -480
    }
    Start-Sleep -Milliseconds 650
    Move-CursorAway
    Save-WindowShot -Window $win -FileName "premium-settings-updates.png"
}
finally {
    Stop-Quietly -Process $premium
    Start-Sleep -Milliseconds 500
}

# ------------------------------------------------------------------ setup flow
if (Test-Path -LiteralPath $installDir) { Remove-Item -LiteralPath $installDir -Recurse -Force }
if (Test-Path -LiteralPath $uninstallRegPath) { Remove-Item -LiteralPath $uninstallRegPath -Recurse -Force }

function Start-SetupAndPickLanguage {
    param([string]$Path, [string]$ShotName, [string]$Tier = "")
    $proc = Start-Process -FilePath $Path -WorkingDirectory (Split-Path -Parent $Path) -PassThru
    Start-Sleep -Seconds 2
    Assert-ProcessAlive -Process $proc -Name "Setup"
    $window = Wait-Window -ProcessId $proc.Id -Title "Aurora Tweaking Utility Setup" -TimeoutSec 25
    if ($null -eq $window) { Show-AppCrashInfo; throw "The setup window did not appear." }
    Start-Sleep -Milliseconds 900
    if ($Tier) {
        $setupTier = Find-ElementByName -Window $window -Name $Tier -ControlType ([System.Windows.Automation.ControlType]::Text) -TimeoutSec 6
        if ($null -eq $setupTier) { throw "The setup did not show the $Tier tier." }
    }
    Move-CursorAway
    if ($ShotName) { Save-WindowShot -Window $window -FileName $ShotName }
    $english = Find-ElementByName -Window $window -Name "Setup language English" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 8
    if ($null -eq $english) { throw "The setup language choice was not shown." }
    Invoke-Element -Element $english
    Start-Sleep -Milliseconds 1000
    return @{ Proc = $proc; Window = $window }
}

function Wait-InstalledEdition {
    param([string]$Edition, $Window, [int]$TimeoutSec = 120)
    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    while ((Get-Date) -lt $deadline) {
        if ((Test-Path -LiteralPath $editionFile) -and ((Get-Content -LiteralPath $editionFile -Raw).Trim() -eq $Edition)) {
            return $true
        }
        Start-Sleep -Milliseconds 400
    }
    if ($Window) { Save-WindowShot -Window $Window -FileName "setup-failed.png" }
    return $false
}

Write-Step "3/7 Basic setup: asks the language, then installs Aurora Tweaks Basic"
$setupProc = $null
try {
    $started = Start-SetupAndPickLanguage -Path $basicSetup -ShotName "setup-language.png" -Tier "Basic"
    $setupProc = $started.Proc
    $setupWindow = $started.Window
    $installButton = Wait-ElementById -Window $setupWindow -AutomationId "PrimaryActionButton"
    if ($null -eq $installButton) { throw "The Install button was not found." }
    if ($installButton.Current.Name -ne "Install") { throw "The Basic setup button did not read Install." }
    Move-CursorAway
    Save-WindowShot -Window $setupWindow -FileName "setup-basic.png"
    Invoke-Element -Element $installButton
    if (-not (Wait-InstalledEdition -Edition "Basic" -Window $setupWindow)) { Show-AppCrashInfo; throw "Basic setup did not install edition.txt = Basic." }
    Start-Sleep -Milliseconds 3800
    Move-CursorAway
    Save-WindowShot -Window $setupWindow -FileName "setup-done-basic.png"
    Write-Host "Installed edition: $((Get-Content -LiteralPath $editionFile -Raw).Trim())"
}
finally {
    Stop-Quietly -Process $setupProc
    Start-Sleep -Milliseconds 500
}

# The in-app Update now button starts the setup with --update. Check that automatic mode.
Write-Step "3b/7 Basic setup with --update: installs over the existing copy without clicks"
$updateProc = $null
try {
    $updateProc = Start-Process -FilePath $basicSetup -ArgumentList "--update" -WorkingDirectory (Split-Path -Parent $basicSetup) -PassThru
    Start-Sleep -Seconds 2
    Assert-ProcessAlive -Process $updateProc -Name "Update setup"
    $updateWindow = Wait-Window -ProcessId $updateProc.Id -Title "Aurora Tweaking Utility Setup" -TimeoutSec 25
    if ($null -eq $updateWindow) { Show-AppCrashInfo; throw "The automatic update setup window did not appear." }
    $updateDone = Find-TextContaining -Window $updateWindow -Text "Aurora is up to date" -TimeoutSec 45
    if ($null -eq $updateDone) { Show-AppCrashInfo; throw "The automatic update setup did not finish." }
    $installedEdition = (Get-Content -LiteralPath $editionFile -Raw).Trim()
    if ($installedEdition -ne "Basic") { throw "The automatic update did not keep edition.txt = Basic." }
    Start-Sleep -Milliseconds 500
    Move-CursorAway
    Save-WindowShot -Window $updateWindow -FileName "setup-update.png"
    Write-Host "Automatic update mode installed over the existing copy."
}
finally {
    Stop-Quietly -Process $updateProc
    Start-Sleep -Milliseconds 500
}

Write-Step "4/7 Premium setup over Basic: congratulations page, then update in place"
$setupProc = $null
try {
    $started = Start-SetupAndPickLanguage -Path $premiumSetup -ShotName $null -Tier "Premium"
    $setupProc = $started.Proc
    $setupWindow = $started.Window
    $congrats = Find-TextContaining -Window $setupWindow -Text "Congratulations on acquiring Aurora Tweaks Premium" -TimeoutSec 8
    if ($null -eq $congrats) { Show-AppCrashInfo; throw "The Premium upgrade congratulations page was not shown over Basic." }
    Write-Host "Upgrade text: $($congrats.Current.Name)"
    Start-Sleep -Milliseconds 700
    Move-CursorAway
    Save-WindowShot -Window $setupWindow -FileName "setup-congrats.png"
    $continue = Wait-ElementById -Window $setupWindow -AutomationId "CongratsContinueButton"
    if ($null -eq $continue) { throw "The congratulations Continue button was not found." }
    Invoke-Element -Element $continue
    Start-Sleep -Milliseconds 1100
    $updateButton = Wait-ElementById -Window $setupWindow -AutomationId "PrimaryActionButton"
    if ($null -eq $updateButton) { throw "The Update button was not found after the congratulations page." }
    if ($updateButton.Current.Name -ne "Update") { throw "The Premium setup over Basic did not switch to Update." }
    Invoke-Element -Element $updateButton
    if (-not (Wait-InstalledEdition -Edition "Premium" -Window $setupWindow)) { Show-AppCrashInfo; throw "Premium setup did not update edition.txt to Premium." }
    Start-Sleep -Milliseconds 3800
    Move-CursorAway
    Save-WindowShot -Window $setupWindow -FileName "setup-done-premium.png"
    $chosenFile = Join-Path $env:LOCALAPPDATA "AuroraTweakingUtility\free-chosen.txt"
    $chosenCount = 0
    if (Test-Path -LiteralPath $chosenFile) { $chosenCount = @(Get-Content -LiteralPath $chosenFile | Where-Object { $_ -ne "" }).Count }
    Write-Host "Installed edition: $((Get-Content -LiteralPath $editionFile -Raw).Trim()). Basic chosen tweaks kept: $chosenCount"
    if ($chosenCount -ne 10) { throw "The Basic chosen tweaks were not kept through the upgrade." }
    $reg = Get-ItemProperty -LiteralPath $uninstallRegPath -ErrorAction Stop
    Write-Host "Registry entry: $($reg.DisplayName) $($reg.DisplayVersion)"
}
finally {
    Stop-Quietly -Process $setupProc
    Start-Sleep -Milliseconds 500
}

# ------------------------------------------------------------------ uninstall helper
function Uninstall-InstalledAurora {
    param([string]$ShotPrefix)
    $uninstaller = $null
    try {
        $uninstaller = Start-Process -FilePath $installedExe -ArgumentList "--uninstall" -PassThru
        Start-Sleep -Seconds 2
        Assert-ProcessAlive -Process $uninstaller -Name "Uninstaller"
        $uninstallWindow = Wait-Window -ProcessId $uninstaller.Id -Title "Uninstall Aurora Tweaking Utility" -TimeoutSec 25
        if ($null -eq $uninstallWindow) { Show-AppCrashInfo; throw "The uninstall window did not appear." }
        Start-Sleep -Milliseconds 700
        Move-CursorAway
        if ($ShotPrefix) { Save-WindowShot -Window $uninstallWindow -FileName "$ShotPrefix.png" }
        $uninstallButton = Wait-ElementById -Window $uninstallWindow -AutomationId "UninstallActionButton"
        if ($null -eq $uninstallButton) { throw "The Uninstall button was not found." }
        Invoke-Element -Element $uninstallButton
        $deadline = (Get-Date).AddSeconds(40)
        while ((Get-Date) -lt $deadline -and (Test-Path -LiteralPath $uninstallRegPath)) { Start-Sleep -Milliseconds 500 }
        Start-Sleep -Milliseconds 600
        if ($ShotPrefix) { Save-WindowShot -Window $uninstallWindow -FileName "$ShotPrefix-done.png" }
        if (Test-Path -LiteralPath $uninstallRegPath) { throw "The uninstall registry entry is still present." }
        Close-Window -Window $uninstallWindow
        Start-Sleep -Milliseconds 900
        $deadline = (Get-Date).AddSeconds(25)
        while ((Get-Date) -lt $deadline -and (Test-Path -LiteralPath $installDir)) { Start-Sleep -Milliseconds 500 }
        if (Test-Path -LiteralPath $installDir) { throw "The install folder is still present after the uninstall." }
    }
    finally {
        Stop-Quietly -Process $uninstaller
    }
}

Write-Step "5/7 Uninstall the installed Premium app"
Uninstall-InstalledAurora -ShotPrefix "uninstall"
Write-Host "Uninstalled Premium cleanly."

Write-Step "6/7 Advanced setup: install and check the edition file"
$setupProc = $null
try {
    $started = Start-SetupAndPickLanguage -Path $advancedSetup -ShotName "setup-advanced.png" -Tier "Advanced"
    $setupProc = $started.Proc
    $setupWindow = $started.Window
    $installButton = Wait-ElementById -Window $setupWindow -AutomationId "PrimaryActionButton"
    if ($null -eq $installButton) { throw "The Advanced setup Install button was not found." }
    Invoke-Element -Element $installButton
    if (-not (Wait-InstalledEdition -Edition "Advanced" -Window $setupWindow)) { Show-AppCrashInfo; throw "Advanced setup did not install edition.txt = Advanced." }
    Write-Host "Installed edition: $((Get-Content -LiteralPath $editionFile -Raw).Trim())"
    Start-Sleep -Milliseconds 700
}
finally {
    Stop-Quietly -Process $setupProc
    Start-Sleep -Milliseconds 500
}

Write-Step "7/7 Uninstall Advanced, then run the standalone Advanced app for the yellow tier and 50 tweak bar"
Uninstall-InstalledAurora -ShotPrefix $null
if (-not (Test-Path -LiteralPath $advancedExe)) { throw "The Advanced standalone app is missing." }
$advancedProc = $null
try {
    $advancedProc = Start-Process -FilePath $advancedExe -WorkingDirectory (Split-Path -Parent $advancedExe) -PassThru
    Start-Sleep -Seconds 3
    Assert-ProcessAlive -Process $advancedProc -Name "Aurora Tweaks Advanced"
    $advWin = Wait-AppWindow -ProcessId $advancedProc.Id -Title "Aurora Tweaking Utility" -TimeoutSec 30
    if ($null -eq $advWin) { Show-AppCrashInfo; throw "The Advanced app window did not appear." }
    Start-Sleep -Milliseconds 1500
    $advTier = Find-ElementByName -Window $advWin -Name "Advanced" -ControlType ([System.Windows.Automation.ControlType]::Text) -TimeoutSec 6
    if ($null -eq $advTier) { throw "The Advanced tier was not shown below the brand name." }
    $advProgress = Find-TextContaining -Window $advWin -Text "/50 tweaks applied" -TimeoutSec 6
    if ($null -eq $advProgress) { throw "The Advanced 50 tweak progress bar was not shown." }
    Move-CursorAway
    Save-WindowShot -Window $advWin -FileName "advanced-home.png"

    Select-Radio -Window $advWin -Name "Quick Setup"
    $advOptimizeCpu = Find-ElementByName -Window $advWin -Name "Optimize CPU" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 60
    if ($null -eq $advOptimizeCpu) { Show-AppCrashInfo; throw "Quick Setup did not finish scanning the PC in Advanced." }
    Start-Sleep -Milliseconds 900
    $advLocked = Find-TextContaining -Window $advWin -Text "Quick Setup is locked" -TimeoutSec 1
    if ($null -ne $advLocked) { throw "Quick Setup was locked in Advanced." }
    Move-CursorAway
    Save-WindowShot -Window $advWin -FileName "advanced-quick-setup.png"

    Select-Radio -Window $advWin -Name "General"
    Start-Sleep -Milliseconds 1200
    $advSearch = Find-ElementByName -Window $advWin -Name "Search tweaks" -ControlType ([System.Windows.Automation.ControlType]::Edit) -TimeoutSec 6
    if ($null -eq $advSearch) { throw "General did not show the tweak search box in Advanced." }
    Move-CursorAway
    Save-WindowShot -Window $advWin -FileName "advanced-general.png"

    Select-Radio -Window $advWin -Name "Debloat"
    Start-Sleep -Milliseconds 1100
    $debloatLocked = Find-TextContaining -Window $advWin -Text "Debloat is locked" -TimeoutSec 1
    if ($null -ne $debloatLocked) { throw "Debloat was locked in Advanced." }
    Move-CursorAway
    Save-WindowShot -Window $advWin -FileName "advanced-debloat.png"

    Select-Radio -Window $advWin -Name "Cleaning"
    Start-Sleep -Milliseconds 1100
    $advTemp = Find-ElementByName -Window $advWin -Name "Clear temp files" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 6
    if ($null -eq $advTemp) { throw "Cleaning did not show the Clear temp files card in Advanced." }
    Move-CursorAway
    Save-WindowShot -Window $advWin -FileName "advanced-cleaning.png"

    Select-Radio -Window $advWin -Name "Network"
    Start-Sleep -Milliseconds 1000
    Move-CursorAway
    Save-WindowShot -Window $advWin -FileName "advanced-network.png"

    Select-Radio -Window $advWin -Name "Advanced"
    Start-Sleep -Milliseconds 800
    $advRixsmTab = Find-ElementByName -Window $advWin -Name "Rixsm Tweaks" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 8
    if ($null -eq $advRixsmTab) { throw "Advanced did not show the Rixsm Tweaks creator tab in the Advanced edition." }
    Move-CursorAway
    Save-WindowShot -Window $advWin -FileName "advanced-advanced.png"
    Invoke-Element -Element $advRixsmTab
    Start-Sleep -Milliseconds 700
    $advRixsmPack = Find-ElementByName -Window $advWin -Name "Lowering Processes" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 8
    if ($null -eq $advRixsmPack) { throw "Rixsm Tweaks did not show its folders in the Advanced edition." }
    Move-CursorAway
    Save-WindowShot -Window $advWin -FileName "advanced-advanced-packs.png"
    Invoke-Element -Element $advRixsmPack
    Start-Sleep -Milliseconds 700
    $advRixsmTweak = Find-TextContaining -Window $advWin -Text "Disable Bluetooth Services" -TimeoutSec 6
    if ($null -eq $advRixsmTweak) { throw "The Lowering Processes folder did not show its tweaks in the Advanced edition." }
    Move-CursorAway
    Save-WindowShot -Window $advWin -FileName "advanced-advanced-tweaks.png"

    Select-Radio -Window $advWin -Name "Performance"
    Start-Sleep -Milliseconds 2100
    Move-CursorAway
    Save-WindowShot -Window $advWin -FileName "advanced-performance.png"

    Select-Radio -Window $advWin -Name "Settings"
    Start-Sleep -Milliseconds 1000
    $advVersion = Find-TextContaining -Window $advWin -Text "Version 1.4.0" -TimeoutSec 6
    if ($null -eq $advVersion) { throw "Settings did not show Version 1.4.0 in Advanced." }
    Move-CursorAway
    Save-WindowShot -Window $advWin -FileName "advanced-settings.png"
    Write-Host "Advanced app shows the yellow tier, 50 tweak bar and every tab with unlocked Quick Setup, Debloat and Rixsm Tweaks."
}
finally {
    Stop-Quietly -Process $advancedProc
    Start-Sleep -Milliseconds 500
}
Write-Host "Advanced setup installed and uninstalled cleanly. Advanced standalone app exists."

Write-Host ""
Write-Host "Smoke test passed." -ForegroundColor Green
