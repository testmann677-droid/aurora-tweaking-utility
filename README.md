<p align="center">
  <img src="assets/icon-512.png" width="96" alt="Aurora Tweaking Utility icon" />
</p>

# Aurora Tweaking Utility

A clean, dark interface for tuning Windows — built as an Apple-style desktop app and paired with its own custom setup.

This is the **new, separate project** for the interface: it is not the older Aurora Tweaks utility and lives in its own repository. The tweak engine is **not connected yet**. Switches, presets and Apply buttons are visual placeholders and do not change Windows.

**[Download the setup](https://github.com/testmann677-droid/aurora-tweaking-utility/releases/latest/download/AuroraTweakingUtility-Setup.exe)** · **[Standalone app exe](https://github.com/testmann677-droid/aurora-tweaking-utility/releases/latest/download/AuroraTweakingUtility-1.0.0-win-x64.exe)** · **[Screenshots zip](https://github.com/testmann677-droid/aurora-tweaking-utility/releases/latest/download/AuroraTweaks-shots.zip)** · **[Checksums](https://github.com/testmann677-droid/aurora-tweaking-utility/releases/latest/download/SHA256SUMS.txt)**

## Preview

Screenshots taken on Windows by the smoke test:

<img src="docs/screenshots/app-home.png" width="640" alt="Home page with live system tiles" />

<img src="docs/screenshots/app-performance.png" width="640" alt="Performance page with live charts" />

<img src="docs/screenshots/app-general.png" width="640" alt="General page with tweak cards" />

<img src="docs/screenshots/app-detail.png" width="640" alt="Tweak detail dialog" />

<img src="docs/screenshots/setup-welcome.png" width="560" alt="Setup welcome page" />

## What works in this build

- Custom frameless window with rounded corners on Windows 11 and a strict monochrome theme: `#0B0B0B` window, `#0F0F0F` sidebar, `#151515` cards, `#1B1B1B` hover, `#232323` borders, `#353535` hover borders, `#1E1E1E` hairlines, white text (`#FFFFFF`, `#A3A3A3`, `#6E6E6E`) and a near-white `#F2F2F2` accent. Only black, dark grey, lighter dark grey and white. Every grey is neutral: no blue and no colour tints anywhere.
- Sidebar: Home, Performance, General, Debloat, Network, Advanced. No account block, no Hardware, Resources or Support pages, no tagline.
- **Live performance monitoring:** the Home page and the Performance page read real data from Windows every second: CPU load, memory use, system drive use and network download and upload rates, plus the CPU name, OS build, logical processors and uptime. Each compact tile shows a value, a caption and a slim usage bar. The Performance page adds a 60-second CPU and memory chart and a This PC panel. Readings are sampled on a worker thread, so the window never stalls while data is collected. No "updates every second" label sits in the headers; the numbers simply glide.
- **Motion everywhere:** the window fades and rises on launch, pages slide and fade, cards enter with a short stagger, cards lift 2 px and brighten on hover, sub-tabs cross-fade their cards while the underline slides and stretches, tab text brightens on the shared curve, every live number glides to its new value, usage bars slide, switches slide with a fading track, every button fades its hover tint, the detail dialog scales and fades, the toast slides in and the sidebar highlight slides between pages. One easing curve (cubic ease-out) for all of it. Nothing loops, bounces or glows.
- 87 placeholder tweak cards across 13 tabs, with real copy for every card:
  - **General** — Core, Privacy, QOL, Apps, Power plan
  - **Debloat** — Core, Apps, Windows
  - **Network** — Core, Advanced
  - **Advanced** — System, Services, Gaming
- Each card shows an impact meter (1 to 3 bars, white on grey) and a monochrome risk mark: a grey lock for safe tweaks, a white warning triangle with a `RISKY` label for risky tweaks. Hover the mark to read what the tweak breaks; hover the bars to read its impact. A switched-on card gets a lighter border and a white icon.
- Click a card to open a detail dialog with an icon, **What it does**, **Good for**, **Keep off if**, a neutral warning banner for risky tweaks and preset values where they apply (Aurora Power Plan, Win32 Priority Separation).
- Toggles flip visually and stay flipped for the session. Apply shows a toast: "Preview build — no system changes were made."
- Home fits one screen without scrolling: four live tiles, a 60-second performance chart, an overview for applied tweaks and backups, and one quiet quick-start strip. The tweak count follows the switches you turn on in this preview. No fake data.
- The app runs without administrator rights. Only the setup and the uninstaller ask for elevation.

## Setup

The installer is a WPF app with its own UI, not a standard Windows wizard.

- Frameless dark window in the same monochrome palette: it fades in, then the stacked Aurora Tweaks logo lockup and the folder row slide up in a short stagger, with an installation folder field with Browse and a single Install button.
- Progress page with a smooth near-white progress bar, status text and percent.
- Done page with an animated check badge, **Open Aurora** and **Close**.
- **Updates in place:** if Aurora is already installed, the setup detects it from the registry, shows the installed version, locks the folder field and its button changes to **Update**. Any running Aurora window closes briefly while files are replaced.
- **What it installs:** files in `C:\Program Files\Aurora Tweaking Utility` by default, a Start Menu shortcut, a Desktop shortcut, and an entry in Windows Settings → Apps.
- **Uninstall:** run `AuroraTweakingUtility.exe --uninstall` (also the registered uninstall command). A small dialog confirms, removes shortcuts, registry entries and `%localappdata%\AuroraTweakingUtility`, then deletes the install folder when the window closes.
- The setup needs administrator rights. It is not code-signed, so SmartScreen may show a warning. Check `SHA256SUMS.txt` before you run it.

## Build

Requirements: .NET 10 SDK on Windows. The setup is a self-contained single executable, so you do not need the Inno Setup compiler.

```powershell
.\build-installer.ps1
```

The script:

1. Publishes `src/AuroraTweakingUtility` for `win-x64`, self-contained, to `artifacts/app`.
2. Packs the output into `src/AuroraTweakingUtility.Installer/Payload/payload.zip`.
3. Publishes the setup as a single compressed executable with the payload embedded.
4. Publishes a standalone single-file app executable as `artifacts/AuroraTweakingUtility-1.0.0-win-x64.exe`.
5. Writes `artifacts/AuroraTweakingUtility-Setup.exe` and `SHA256SUMS.txt` (setup and standalone app). The `-SkipAppPublish` switch reuses `artifacts/app` but still publishes the standalone single-file app exe.

GitHub Actions runs the same script on `windows-latest` for every push to `main` (`.github/workflows/build-installer.yml`) and uploads the setup, the standalone app exe and the checksum file as workflow artifacts.

A second workflow, `.github/workflows/smoke-test.yml`, also builds on `windows-latest`, runs `scripts/smoke-test.ps1`, packs the fresh screenshots into `AuroraTweaks-shots.zip`, writes a `SHA256SUMS.txt` that covers the setup, the standalone app exe and the screenshots zip, and publishes them all to the `v1.0.0` release. The release is published by this workflow only after every check passes, so the setup exe, the standalone app exe, the screenshots zip and `SHA256SUMS.txt` always belong to the same build. The smoke test opens the app, visits every page and several sub-tabs, checks hover states, opens both detail dialogs (plain and with preset values), flips a switch, presses Apply, runs the setup, installs the app, runs the setup again to check the in-place update, launches the installed app, uninstalls it, launches the standalone app exe and saves screenshots to `docs/screenshots`.

## Layout

```
assets/                                app icon (ICO + PNG) and hi-res icon
src/Shared/AuroraMark.cs               vector logo mark and wordmark lockups, shared by the app and setup
src/AuroraTweakingUtility/             WPF app (net10.0-windows)
  Theme/                               tokens, line icons, styles
  Models/ Data/                        card model, icon library, placeholder catalog
  Controls/                            ToggleSwitch, ImpactBars, CardPanel, TweakCardView, Sparkline, MetricTile
  Views/                               Home, Performance, category tabs, detail dialog
  Windows/                             MainWindow, UninstallDialog
  Services/Interop/                    live system monitor, motion helpers, number glide, error log, uninstall cleanup, DWM rounded corners
src/AuroraTweakingUtility.Installer/   WPF setup (net10.0-windows)
  InstallerWindow.xaml                 welcome, progress and done pages
  Services/InstallService.cs           payload extraction, shortcuts, registry, update detection
scripts/smoke-test.ps1                 Windows run-and-check script with screenshots
tools/make_icon.py                    icon set generator
docs/screenshots/                      screenshots from the Windows smoke test
.github/workflows/build-installer.yml  Windows build and workflow artifacts
.github/workflows/smoke-test.yml       Windows run check, screenshots zip and release
```

## Design notes

- **Strict monochrome ramp:** `#0B0B0B` window, `#0F0F0F` sidebar, `#151515` cards, `#1B1B1B` hover, `#232323` borders, `#353535` hover borders, `#1E1E1E` hairlines. Text is `#FFFFFF`, `#A3A3A3` and `#6E6E6E`; the accent is `#F2F2F2` with `#0E0E0E` text. Every value has equal red, green and blue channels, so the whole app reads as black, dark grey, lighter dark grey and white. Risk is a white warning and a `RISKY` label; safe is a grey lock.
- **Type:** Segoe UI Variable Display and Text with Segoe UI fallback. Two weights, Medium and SemiBold. No uppercase tracked labels.
- **One icon set:** 24×24 line icons with a 1.7 stroke and round caps.
- **Motion:** one easing curve (cubic ease-out) and a small set of durations. Only opacity, transforms, brush colors and numbers animate. No bounce, no glow, no looping animations.
- **Logo:** a rounded graphite tile with two diagonal bands, a thin inner rim and a bold slanted white "A". The sidebar shows the horizontal lockup (tile with AURORA over TWEAKS) and the setup welcome page shows the stacked lockup; both are drawn as vectors by `src/Shared/AuroraMark.cs`, so they stay sharp. The tile always paints its own opaque `#171717` background with transparent rounded corners, so it never picks up or clashes with the surface behind it; the wordmark lockups are only placed on the app and setup dark surfaces, which do not follow the Windows light or dark theme. The window, taskbar and setup icon use the same tile, generated by `python tools/make_icon.py`.
- **No login, account, hardware, resources, support, upgrade or update pages.**

## Not in this build

- Tweak backend, revert records, restore points and real system changes.
- Ping test, benchmark and game tweak profiles.
- Code signing (SmartScreen warning is expected).
- Languages other than English.
