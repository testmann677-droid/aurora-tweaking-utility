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

$appPath = Join-Path $repoRoot $AppExe
$setupPath = Join-Path $repoRoot $SetupExe
if (-not (Test-Path -LiteralPath $appPath)) { throw "App not found: $appPath" }
if (-not (Test-Path -LiteralPath $setupPath)) { throw "Setup not found: $setupPath" }

# ---------------------------------------------------------------------------
Write-Step "1/7 Launch the published app"
# ---------------------------------------------------------------------------
$app = $null
try {
    $app = Start-Process -FilePath $appPath -WorkingDirectory (Split-Path -Parent $appPath) -PassThru
    Start-Sleep -Seconds 3
    Assert-ProcessAlive -Process $app -Name "Aurora Tweaking Utility"

    $mainWindow = Wait-AppWindow -ProcessId $app.Id -Title "Aurora Tweaking Utility" -TimeoutSec 25
    if ($null -eq $mainWindow) {
        Show-AppCrashInfo
        throw "The main window did not appear."
    }

    Start-Sleep -Milliseconds 900
    Move-CursorAway
    Save-WindowShot -Window $mainWindow -FileName "app-home.png"

    # Hover a link and a sidebar item so the hover fades run on Windows.
    $openPerf = Find-ElementByName -Window $mainWindow -Name "Open performance" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 5
    if ($null -eq $openPerf) { throw "The Open performance button was not found." }
    $openPerfRect = $openPerf.Current.BoundingRectangle
    [void][Native]::SetCursorPos([int]($openPerfRect.Left + $openPerfRect.Width / 2), [int]($openPerfRect.Top + $openPerfRect.Height / 2))
    Start-Sleep -Milliseconds 500
    Save-WindowShot -Window $mainWindow -FileName "app-home-hover.png"

    $navPerf = Find-ElementByName -Window $mainWindow -Name "Performance" -ControlType ([System.Windows.Automation.ControlType]::RadioButton) -TimeoutSec 5
    if ($null -eq $navPerf) { throw "The Performance nav item was not found." }
    $navPerfRect = $navPerf.Current.BoundingRectangle
    [void][Native]::SetCursorPos([int]($navPerfRect.Left + $navPerfRect.Width / 2), [int]($navPerfRect.Top + $navPerfRect.Height / 2))
    Start-Sleep -Milliseconds 500
    Save-WindowShot -Window $mainWindow -FileName "app-nav-hover.png"
    Move-CursorAway
    Start-Sleep -Milliseconds 300

    Write-Step "2/7 Open the General page, switch tabs and test both dialogs"
    Select-Radio -Window $mainWindow -Name "General"
    Start-Sleep -Milliseconds 1100
    Move-CursorAway
    Save-WindowShot -Window $mainWindow -FileName "app-general.png"

    # Switch sub-tabs (animated card swap and sliding underline), then return to Core.
    Select-Radio -Window $mainWindow -Name "Privacy"
    Start-Sleep -Milliseconds 900
    Move-CursorAway
    Save-WindowShot -Window $mainWindow -FileName "app-general-privacy.png"
    Select-Radio -Window $mainWindow -Name "Core"
    Start-Sleep -Milliseconds 900

    # Open the first card in the grid by clicking its title.
    $handle = [IntPtr]$mainWindow.Current.NativeWindowHandle
    $windowRect = New-Object Native+RECT
    [void][Native]::GetWindowRect($handle, [ref]$windowRect)
    $cardTitle = Find-ElementByName -Window $mainWindow -Name "Disable Windows Animations" -ControlType ([System.Windows.Automation.ControlType]::Text) -TimeoutSec 6
    if ($null -ne $cardTitle) {
        $titleRect = $cardTitle.Current.BoundingRectangle
        Click-At -X ([int]($titleRect.Left + $titleRect.Width / 2)) -Y ([int]($titleRect.Top + $titleRect.Height / 2))
    }
    else {
        Click-At -X ($windowRect.Left + 430) -Y ($windowRect.Top + 330)
    }
    Start-Sleep -Milliseconds 900
    Save-WindowShot -Window $mainWindow -FileName "app-detail.png"

    [void][Native]::SetForegroundWindow($handle)
    Start-Sleep -Milliseconds 200
    [System.Windows.Forms.SendKeys]::SendWait("{ESC}")
    Start-Sleep -Milliseconds 500

    # Open the Power plan tab, pick a preset value in the dialog and press Apply.
    Select-Radio -Window $mainWindow -Name "Power plan"
    Start-Sleep -Milliseconds 1000
    $powerTitle = Find-ElementByName -Window $mainWindow -Name "Aurora Power Plan" -ControlType ([System.Windows.Automation.ControlType]::Text) -TimeoutSec 6
    if ($null -eq $powerTitle) {
        throw "The Aurora Power Plan card was not found in the Power plan tab."
    }
    $powerRect = $powerTitle.Current.BoundingRectangle
    Click-At -X ([int]($powerRect.Left + $powerRect.Width / 2)) -Y ([int]($powerRect.Top + $powerRect.Height / 2))
    Start-Sleep -Milliseconds 800

    # Scroll the dialog down so the preset values are in view before selecting one.
    $dialogX = [int]($windowRect.Left + $windowRect.Width / 2)
    $dialogY = [int]($windowRect.Top + $windowRect.Height / 2)
    Scroll-At -X $dialogX -Y $dialogY -Delta -360
    Scroll-At -X $dialogX -Y $dialogY -Delta -360
    Scroll-At -X $dialogX -Y $dialogY -Delta -360
    Start-Sleep -Milliseconds 250

    $preset = Find-ElementByName -Window $mainWindow -Name "Balanced" -ControlType ([System.Windows.Automation.ControlType]::RadioButton) -TimeoutSec 5
    if ($null -eq $preset) {
        throw "The Balanced preset option was not found in the detail dialog."
    }
    try {
        $preset.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    }
    catch {
        $presetRect = $preset.Current.BoundingRectangle
        Click-At -X ([int]($presetRect.Left + $presetRect.Width / 2)) -Y ([int]($presetRect.Top + $presetRect.Height / 2))
    }
    Start-Sleep -Milliseconds 500
    Move-CursorAway
    Save-WindowShot -Window $mainWindow -FileName "app-detail-presets.png"

    $applyButton = Find-ElementByName -Window $mainWindow -Name "Apply tweak" -ControlType ([System.Windows.Automation.ControlType]::Button) -TimeoutSec 5
    if ($null -eq $applyButton) {
        throw "The Apply button was not found in the detail dialog."
    }
    Invoke-Element -Element $applyButton
    Start-Sleep -Milliseconds 650
    Save-WindowShot -Window $mainWindow -FileName "app-toast.png"

    $toastSeen = $false
    $textCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Text)
    $texts = $mainWindow.FindAll([System.Windows.Automation.TreeScope]::Descendants, $textCondition)
    foreach ($item in $texts) {
        if ($item.Current.Name -like "Preview build*") {
            $toastSeen = $true
            break
        }
    }
    Write-Host "Apply toast visible: $toastSeen"
    if (-not $toastSeen) {
        throw "The Apply toast did not appear after pressing Apply."
    }
    Start-Sleep -Milliseconds 2400

    Write-Step "3/7 Switch a tweak on, open every page and check the app stays up"
    Select-Radio -Window $mainWindow -Name "Core"
    Start-Sleep -Milliseconds 900
    $toggled = $false
    try {
        $nameCondition = New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::NameProperty, "Disable Windows Animations")
        $named = $mainWindow.FindAll([System.Windows.Automation.TreeScope]::Descendants, $nameCondition)
        foreach ($element in $named) {
            try {
                $togglePattern = $element.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
                $togglePattern.Toggle()
                $toggled = $true
                break
            }
            catch {
                # Not the switch; check the next element with this name.
            }
        }
    }
    catch {
        Write-Host "Toggle automation skipped: $($_.Exception.Message)"
    }
    Write-Host "Toggle flipped: $toggled"
    Start-Sleep -Milliseconds 400

    Select-Radio -Window $mainWindow -Name "Debloat"
    Start-Sleep -Milliseconds 1000
    Move-CursorAway
    Save-WindowShot -Window $mainWindow -FileName "app-debloat.png"
    Select-Radio -Window $mainWindow -Name "Network"
    Start-Sleep -Milliseconds 1000
    Move-CursorAway
    Save-WindowShot -Window $mainWindow -FileName "app-network.png"
    Select-Radio -Window $mainWindow -Name "Performance"
    Start-Sleep -Milliseconds 2400
    Move-CursorAway
    Save-WindowShot -Window $mainWindow -FileName "app-performance.png"
    Assert-ProcessAlive -Process $app -Name "Aurora Tweaking Utility"
    Select-Radio -Window $mainWindow -Name "Advanced"
    Start-Sleep -Milliseconds 1000
    Move-CursorAway
    Save-WindowShot -Window $mainWindow -FileName "app-advanced.png"
    Select-Radio -Window $mainWindow -Name "Home"
    Start-Sleep -Milliseconds 900
    Move-CursorAway
    Save-WindowShot -Window $mainWindow -FileName "app-home-after.png"
    Assert-ProcessAlive -Process $app -Name "Aurora Tweaking Utility"
}
finally {
    Stop-Quietly -Process $app
    Start-Sleep -Milliseconds 500
}

# ---------------------------------------------------------------------------
Write-Step "4/7 Run the setup and install the app"
# ---------------------------------------------------------------------------
$installDir = Join-Path $env:ProgramFiles "Aurora Tweaking Utility"
$installedExe = Join-Path $installDir "AuroraTweakingUtility.exe"
$uninstallRegPath = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\AuroraTweakingUtility"

if (Test-Path -LiteralPath $installDir) {
    Remove-Item -LiteralPath $installDir -Recurse -Force
}
if (Test-Path -LiteralPath $uninstallRegPath) {
    Remove-Item -LiteralPath $uninstallRegPath -Recurse -Force
}

$setup = $null
try {
    $setup = Start-Process -FilePath $setupPath -WorkingDirectory (Split-Path -Parent $setupPath) -PassThru
    Start-Sleep -Seconds 2
    Assert-ProcessAlive -Process $setup -Name "Setup"

    $setupWindow = Wait-Window -ProcessId $setup.Id -Title "Aurora Tweaking Utility Setup" -TimeoutSec 25
    if ($null -eq $setupWindow) {
        Show-AppCrashInfo
        throw "The setup window did not appear."
    }

    Start-Sleep -Milliseconds 800
    Move-CursorAway
    Save-WindowShot -Window $setupWindow -FileName "setup-welcome.png"

    $installButton = Wait-ElementById -Window $setupWindow -AutomationId "PrimaryActionButton"
    if ($null -eq $installButton) {
        throw "The Install button was not found."
    }

    # Hover the Install button so its hover fade runs before the click.
    $installRect = $installButton.Current.BoundingRectangle
    [void][Native]::SetCursorPos([int]($installRect.Left + $installRect.Width / 2), [int]($installRect.Top + $installRect.Height / 2))
    Start-Sleep -Milliseconds 500
    Save-WindowShot -Window $setupWindow -FileName "setup-welcome-hover.png"
    Move-CursorAway
    Start-Sleep -Milliseconds 250

    Invoke-Element -Element $installButton

    $deadline = (Get-Date).AddSeconds(120)
    while ((Get-Date) -lt $deadline -and -not (Test-Path -LiteralPath $installedExe)) {
        Start-Sleep -Milliseconds 500
    }

    if (-not (Test-Path -LiteralPath $installedExe)) {
        Save-WindowShot -Window $setupWindow -FileName "setup-failed.png"
        Show-AppCrashInfo
        throw "The app was not installed to $installedExe."
    }

    Start-Sleep -Seconds 4
    Move-CursorAway
    Save-WindowShot -Window $setupWindow -FileName "setup-done.png"

    $reg = Get-ItemProperty -LiteralPath $uninstallRegPath -ErrorAction Stop
    Write-Host "Registry entry: $($reg.DisplayName) $($reg.DisplayVersion) -> $($reg.InstallLocation)"
    if ($reg.InstallLocation.TrimEnd('\') -ne $installDir.TrimEnd('\')) {
        throw "Registry InstallLocation does not match: $($reg.InstallLocation)"
    }

    $startLnk = Join-Path $env:ProgramData "Microsoft\Windows\Start Menu\Programs\Aurora Tweaking Utility.lnk"
    $deskLnk = Join-Path ([Environment]::GetFolderPath("CommonDesktopDirectory")) "Aurora Tweaking Utility.lnk"
    Write-Host "Start Menu shortcut: $(Test-Path -LiteralPath $startLnk); Desktop shortcut: $(Test-Path -LiteralPath $deskLnk)"
    if (-not (Test-Path -LiteralPath $startLnk)) { throw "The Start Menu shortcut was not created." }
    if (-not (Test-Path -LiteralPath $deskLnk)) { throw "The Desktop shortcut was not created." }

    Write-Step "5/7 Open Aurora from setup, then run setup again for an in-place update"
    $openButton = Wait-ElementById -Window $setupWindow -AutomationId "OpenAppButton"
    if ($null -eq $openButton) { throw "The Open Aurora button was not found." }
    Invoke-Element -Element $openButton

    $deadline = (Get-Date).AddSeconds(25)
    $launched = $null
    while ((Get-Date) -lt $deadline) {
        $launched = Get-Process -Name "AuroraTweakingUtility" -ErrorAction SilentlyContinue |
            Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
        if ($null -ne $launched) { break }
        Start-Sleep -Milliseconds 500
    }

    if ($null -eq $launched) { throw "Open Aurora did not start the app." }

    $launchedWindow = Wait-AppWindow -ProcessId $launched.Id -Title "Aurora Tweaking Utility" -TimeoutSec 20
    if ($null -eq $launchedWindow) { throw "The window opened by setup did not appear." }
    Start-Sleep -Milliseconds 900
    Move-CursorAway
    Save-WindowShot -Window $launchedWindow -FileName "app-installed.png"
    Stop-Quietly -Process $launched
    Start-Sleep -Milliseconds 700
}
finally {
    Stop-Quietly -Process $setup
    Start-Sleep -Milliseconds 400
}

# ---------------------------------------------------------------------------

$updater = $null
try {
    $updater = Start-Process -FilePath $setupPath -WorkingDirectory (Split-Path -Parent $setupPath) -PassThru
    Start-Sleep -Seconds 2
    Assert-ProcessAlive -Process $updater -Name "Setup (update)"

    $updateWindow = Wait-Window -ProcessId $updater.Id -Title "Aurora Tweaking Utility Setup" -TimeoutSec 25
    if ($null -eq $updateWindow) {
        throw "The setup window did not appear on the second run."
    }

    Start-Sleep -Milliseconds 800
    $updateButton = Wait-ElementById -Window $updateWindow -AutomationId "PrimaryActionButton"
    if ($null -eq $updateButton) {
        throw "The setup action button was not found on the second run."
    }

    Write-Host "Second-run button name: $($updateButton.Current.Name)"
    Move-CursorAway
    Save-WindowShot -Window $updateWindow -FileName "setup-update.png"
    if ($updateButton.Current.Name -ne "Update") {
        throw "The second setup run did not switch to update mode."
    }

    Invoke-Element -Element $updateButton
    Start-Sleep -Seconds 7
    Move-CursorAway
    Save-WindowShot -Window $updateWindow -FileName "setup-updated.png"
    if (-not (Test-Path -LiteralPath $installedExe)) {
        throw "The app is missing after the in-place update."
    }

    Close-Window -Window $updateWindow
    Start-Sleep -Milliseconds 900
}
finally {
    Stop-Quietly -Process $updater
    Start-Sleep -Milliseconds 400
}

# ---------------------------------------------------------------------------
Write-Step "6/7 Uninstall with the app"
# ---------------------------------------------------------------------------
$uninstaller = $null
try {
    $uninstaller = Start-Process -FilePath $installedExe -ArgumentList "--uninstall" -PassThru
    Start-Sleep -Seconds 2
    Assert-ProcessAlive -Process $uninstaller -Name "Uninstaller"

    $uninstallWindow = Wait-Window -ProcessId $uninstaller.Id -Title "Uninstall Aurora Tweaking Utility" -TimeoutSec 25
    if ($null -eq $uninstallWindow) {
        Show-AppCrashInfo
        throw "The uninstall window did not appear."
    }

    Start-Sleep -Milliseconds 700
    Move-CursorAway
    Save-WindowShot -Window $uninstallWindow -FileName "uninstall.png"

    $uninstallButton = Wait-ElementById -Window $uninstallWindow -AutomationId "UninstallActionButton"
    if ($null -eq $uninstallButton) {
        throw "The Uninstall button was not found."
    }

    Invoke-Element -Element $uninstallButton

    $deadline = (Get-Date).AddSeconds(40)
    while ((Get-Date) -lt $deadline -and (Test-Path -LiteralPath $uninstallRegPath)) {
        Start-Sleep -Milliseconds 500
    }

    Start-Sleep -Milliseconds 600
    Save-WindowShot -Window $uninstallWindow -FileName "uninstall-done.png"

    if (Test-Path -LiteralPath $uninstallRegPath) {
        throw "The uninstall registry entry is still present."
    }

    Close-Window -Window $uninstallWindow
    Start-Sleep -Milliseconds 900

    $deadline = (Get-Date).AddSeconds(25)
    while ((Get-Date) -lt $deadline -and (Test-Path -LiteralPath $installDir)) {
        Start-Sleep -Milliseconds 500
    }

    if (Test-Path -LiteralPath $installDir) {
        throw "The install folder is still present after the uninstall."
    }
}
finally {
    Stop-Quietly -Process $uninstaller
}

# ---------------------------------------------------------------------------
Write-Step "7/7 Launch the standalone single-file app exe"
# ---------------------------------------------------------------------------
$singleApps = @(Get-ChildItem -LiteralPath (Join-Path $repoRoot "artifacts") -File -Filter "AuroraTweakingUtility-*-win-x64.exe")
if ($singleApps.Count -ne 1) {
    throw "Expected one standalone app exe in artifacts, found $($singleApps.Count)."
}
$singleExePath = $singleApps[0].FullName
$standalone = $null
try {
    $standalone = Start-Process -FilePath $singleExePath -WorkingDirectory (Split-Path -Parent $singleExePath) -PassThru
    Start-Sleep -Seconds 3
    Assert-ProcessAlive -Process $standalone -Name "Standalone app exe"
    $standaloneWindow = Wait-AppWindow -ProcessId $standalone.Id -Title "Aurora Tweaking Utility" -TimeoutSec 30
    if ($null -eq $standaloneWindow) {
        Show-AppCrashInfo
        throw "The standalone app window did not appear."
    }
    Start-Sleep -Milliseconds 1200
    Assert-ProcessAlive -Process $standalone -Name "Standalone app exe"
    Move-CursorAway
    Save-WindowShot -Window $standaloneWindow -FileName "app-standalone.png"
}
finally {
    Stop-Quietly -Process $standalone
    Start-Sleep -Milliseconds 400
}

Write-Host ""
Write-Host "Smoke test passed." -ForegroundColor Green
