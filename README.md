<p align="center">
  <img src="assets/icon-512.png" width="96" alt="Aurora Tweaking Utility icon" />
</p>

# Aurora Tweaking Utility

A clean, dark Windows tweaker with a real tweak engine, honest hardware scores and its own custom setup.

This is the **new, separate project** for the interface, rebuilt on the real Aurora tweak engine (`src/AuroraTweaks.Core`, 280+ tweaks with undo records). It is not the older Aurora Tweaks window and lives in its own repository.

**[Download the setup](https://github.com/testmann677-droid/aurora-tweaking-utility/releases/latest/download/AuroraTweakingUtility-Setup.exe)** · **[Standalone app exe](https://github.com/testmann677-droid/aurora-tweaking-utility/releases/latest/download/AuroraTweakingUtility-1.0.0-win-x64.exe)** · **[Screenshots zip](https://github.com/testmann677-droid/aurora-tweaking-utility/releases/latest/download/AuroraTweaks-shots.zip)** · **[Checksums](https://github.com/testmann677-droid/aurora-tweaking-utility/releases/latest/download/SHA256SUMS.txt)**

## Preview

Screenshots taken on Windows by the smoke test:

<img src="docs/screenshots/app-home.png" width="640" alt="Home page with live system tiles" />

<img src="docs/screenshots/app-quick-setup.png" width="640" alt="Quick Setup page with hardware scores" />

<img src="docs/screenshots/app-general.png" width="640" alt="General page with real tweak cards" />

<img src="docs/screenshots/app-cleaning.png" width="640" alt="Cleaning page with the Revo-style uninstaller and the disk space tree" />

<img src="docs/screenshots/app-debloat.png" width="640" alt="Debloat page with Optimize apps and Uninstaller" />

<img src="docs/screenshots/setup-welcome.png" width="560" alt="Setup welcome page" />

## What works in this build

- **Real tweaks:** every card is a real tweak from the Core catalog. General holds Core, Privacy and the Power plan. Debloat holds Apps, Services, Tasks and New users. Network holds Core and Advanced. Advanced holds System, Gaming, GPU and Security. QoL tweaks live in Quick Setup.
- **Impact and risk:** each card shows three impact bars (light, moderate or high boost). A risky tweak shows a red lock and `RISKY`; hover the lock to read what it breaks. Applying a risky or caution tweak opens a confirm dialog that lists what it breaks, with a red danger button for risky ones. Each card can be undone from its switch or its detail dialog.
- **Aurora Performance Plan:** the Power plan tab has one card with three presets: Aurora Performance Plan (recommended), Windows High performance and Windows Balanced. Switching backs up the active plan first.
- **Quick Setup:** reads the real CPU, graphics card, memory, system drive and network adapter. Scores each part out of 10 with a blunt verdict and a reason. Press Optimize on a part and choose Safe, Moderate or Maximum; Maximum shows a red warning about what breaks and extra heat. The sets are generous: CPU Safe adds 12 tweaks, Graphics Safe 6, Memory Safe 7, Storage Safe 3 and Moderate 10, and Misc Safe adds background and privacy tweaks. Applied tweaks appear below the part with switches, and the score rises from the old value to the new one. Misc (Cortana, Copilot, background apps, telemetry, privacy) and Quality of life groups work the same way.
- **Cleaning tab:** the Revo-style app uninstaller runs a program's own uninstaller, then finds leftover registry keys (including App Paths entries and stale uninstall entries), leftover folders and Start menu shortcuts for you to remove. Next to it, a TreeSize-style disk space tree scans any drive or folder you type or pick (start with C:\ or press Scan straight away): every folder shows its real size, largest first, and files of 40 MB or more are listed too. Windows system folders and files (C:\Windows, Program Files\WindowsApps, ProgramData\Microsoft, pagefile.sys and more) are shown in red with a lock and "Do not remove", and have no Delete button. Other items can be opened in Explorer or moved to the Recycle Bin after a confirmation. Percent bars show each item's share of its parent folder.
- **Debloat tools:** Optimize apps applies Light, Standard or Aggressive junk-app and background-task sets. The Uninstaller button opens the same app uninstaller from the Cleaning tab.
- **Undo records and backups:** state loads from `%LocalAppData%\AuroraTweakingUtility\Revert`. The Home page shows the number of applied tweaks and saved backups, and has a Create restore point button. It switches System Protection on for the system drive when needed, lifts the once-a-day creation throttle for the call and puts it back afterwards, creates a real System Restore point named "Aurora Tweaks", and asks Windows to confirm the point exists. If Windows still refuses, it says why and saves a registry backup instead.
- **Look and motion:** frameless dark window with rounded corners on Windows 10 and 11 (DWM rounding plus a rounded window region), one flat surface, larger text with no tiny labels, no helper lines under buttons, and smooth hover fades on the shared cubic ease-out curve. Everything heavy (WMI scan, disk probe, uninstaller, leftovers) runs off the UI thread.
- **Admin rights:** the app manifest requires administrator rights because tweaks change Windows settings. The setup and uninstaller also require elevation.

## Setup

The installer is a WPF app with its own UI, not a standard Windows wizard.

- Frameless dark window with rounded corners, welcome, progress and done pages, and smooth hover fades on every button.
- Detects an installed copy and switches to update mode, replacing files in place.
- Installs to `C:\Program Files\Aurora Tweaking Utility` by default, with Start Menu and Desktop shortcuts and an entry in Windows Settings > Apps.
- Uninstall from Windows Settings > Apps, or run `AuroraTweakingUtility.exe --uninstall`.
- The setup and the app are not code-signed, so SmartScreen may show a warning. Check `SHA256SUMS.txt`.

## Build and test

Requirements: .NET 10 SDK. On Linux or macOS set `EnableWindowsTargeting` (already on in the app project) to compile; publish needs Windows for the single-file setup.

```powershell
.\build-installer.ps1
dotnet test tests\AuroraTweaks.Core.Tests\AuroraTweaks.Tests.csproj -c Release
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\smoke-test.ps1
```

The script publishes the app for `win-x64`, packs the payload, publishes the setup as a single compressed executable and a standalone app exe, and writes `SHA256SUMS.txt`.

GitHub Actions runs `.github/workflows/build-installer.yml` and `.github/workflows/smoke-test.yml` on `windows-latest` for every push to `main`. The smoke test opens the app, creates a restore point from Home, applies and reverts a safe tweak, activates the Aurora Performance Plan, runs Quick Setup Safe on the CPU, opens the Optimize apps dialog and the app uninstaller, scans C:\Program Files on the Cleaning tab and expands an app folder, visits every page with screenshots, installs, updates, uninstalls, and launches the standalone exe. It then packs the screenshots, writes `SHA256SUMS.txt` and publishes all four assets to the `v1.0.0` release.

## Layout

```
assets/                                app icon and hi-res icon
src/Shared/AuroraMark.cs               vector logo lockups for app and setup
src/AuroraTweaks.Core/                 real tweak engine, providers, catalog and Insights (scoring, layout, bundles)
tests/AuroraTweaks.Core.Tests/         Core unit tests
src/AuroraTweakingUtility/             WPF app
  Theme/                               tokens, line icons, styles with animated hover fades
  Models/ Data/ Services/              card model, catalog from Core, engine service, hardware probe, installed apps, motion
  Controls/ Views/ Windows/            cards, toggles, Home, Quick Setup, Cleaning, category tabs, dialogs, uninstaller, MainWindow
  Interop/DwmHelper.cs                 dark title bar, rounded corners (DWM + rounded region)
src/AuroraTweakingUtility.Installer/   WPF setup with its own rounded window
scripts/smoke-test.ps1                 Windows UI Automation smoke test with screenshots
.github/workflows/                     Windows build and smoke-test workflows
```

## Not tested or not included

- Only tested on the GitHub Actions `windows-latest` runner by the smoke test. Risky tweaks, Maximum tiers, Optimize apps apply, actual uninstall and leftover deletion, and deleting items from the disk tree are not run automatically because they change the machine for good. Whether the runner creates a real System Restore point or falls back is recorded in the smoke test log.
- No code signing.
- English only.
- GPU vendor tweaks and debloat app removal depend on the hardware and apps on the PC; unsupported ones are skipped and reported.
