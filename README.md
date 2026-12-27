<p align="center">
  <img src="assets/icon-512.png" width="96" alt="Aurora Tweaking Utility icon" />
</p>

# Aurora Tweaking Utility

A clean, dark interface for tuning Windows — built as an Apple-style desktop app and paired with its own custom setup.

This is the **new, separate project** for the interface: it is not the older Aurora Tweaks utility and lives in its own repository. The tweak engine is **not connected yet**. Switches, presets and Apply buttons are visual placeholders and do not change Windows.

**[Download the setup](https://github.com/testmann677-droid/aurora-tweaking-utility/releases/latest/download/AuroraTweakingUtility-Setup.exe)** · **[Checksum](https://github.com/testmann677-droid/aurora-tweaking-utility/releases/latest/download/SHA256SUMS.txt)**

## Preview

Screenshots taken on Windows by the smoke test:

<img src="docs/screenshots/app-home.png" width="640" alt="Home page" />

<img src="docs/screenshots/app-general.png" width="640" alt="General page with tweak cards" />

<img src="docs/screenshots/app-detail.png" width="640" alt="Tweak detail dialog" />

<img src="docs/screenshots/setup-welcome.png" width="560" alt="Setup welcome page" />

## What works in this build

- Custom frameless window with rounded corners on Windows 11 and a quiet dark grey theme: `#111113` window, `#161619` sidebar, `#1C1C20` cards, `#ECECF0` light grey accent and white text. No pure black surfaces.
- Sidebar: Home, General, Debloat, Network, Advanced. No account block, no Hardware, Resources or Support pages, no tagline.
- Animated sidebar highlight, page fades with a short rise, sliding sub-tab underline, animated switches, card hover states and modal transitions.
- 87 placeholder tweak cards across 13 tabs, with real copy for every card:
  - **General** — Core, Privacy, QOL, Apps, Power plan
  - **Debloat** — Core, Apps, Windows
  - **Network** — Core, Advanced
  - **Advanced** — System, Services, Gaming
- Each card shows an impact meter (1 to 3 bars) and a risk mark: a lock for safe tweaks, a warning triangle for risky tweaks. Hover the warning to read what the tweak breaks; hover the bars to read its impact.
- Click a card to open a detail dialog with **What it does**, **Good for**, **Keep off if**, a red risk note for risky tweaks and preset values where they apply (Aurora Power Plan, Win32 Priority Separation).
- Toggles flip visually and stay flipped for the session. Apply shows a toast: "Preview build — no system changes were made."
- Home shows the quick start steps and counts the switches you have turned on in this preview. No fake data.
- The app runs without administrator rights. Only the setup and the uninstaller ask for elevation.

## Setup

The installer is a WPF app with its own UI, not a standard Windows wizard.

- Frameless dark window: "Welcome to Aurora" hero, installation folder field with Browse, and a single Install button.
- Progress page with a smooth light grey progress bar, status text and percent.
- Done page with **Open Aurora** and **Close**.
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
4. Writes `artifacts/AuroraTweakingUtility-Setup.exe` and `SHA256SUMS.txt`.

GitHub Actions runs the same script on `windows-latest` for every push to `main` and publishes the release `v1.0.0` with the setup and checksum attached.

A second workflow, `.github/workflows/smoke-test.yml`, runs `scripts/smoke-test.ps1` on a Windows runner after the build. It opens the app, opens the General page and a detail dialog, runs the setup, installs the app, runs the setup again to check the in-place update, launches the installed app, uninstalls it and saves screenshots to `docs/screenshots`.

## Layout

```
assets/                                app icon (ICO + PNG) and logo mark
src/AuroraTweakingUtility/             WPF app (net10.0-windows)
  Theme/                               tokens, line icons, styles
  Models/ Data/                        card model, icon library, placeholder catalog
  Controls/                            ToggleSwitch, ImpactBars, CardPanel, TweakCardView
  Views/                               Home, category tabs, detail dialog
  Windows/                             MainWindow, UninstallDialog
  Services/Interop/                    error log, uninstall cleanup, DWM rounded corners
src/AuroraTweakingUtility.Installer/   WPF setup (net10.0-windows)
  InstallerWindow.xaml                 welcome, progress and done pages
  Services/InstallService.cs           payload extraction, shortcuts, registry, update detection
scripts/smoke-test.ps1                 Windows run-and-check script with screenshots
tools/make_icon.py                    icon set generator
docs/screenshots/                      screenshots from the Windows smoke test
.github/workflows/build-installer.yml  Windows build, artifacts and release
.github/workflows/smoke-test.yml       Windows run, install, update and uninstall check
```

## Design notes

- **Graphite ramp, not black:** `#111113`, `#161619`, `#1C1C20`, `#222227`, card borders `#2A2A30`, hairlines `#242429`. Accent is a light grey `#ECECF0` with dark text. Red `#E0665F` and green `#74BF98` only carry risk meaning; amber `#D9B36A` only fills impact bars.
- **Type:** Segoe UI Variable Display and Text with Segoe UI fallback. Two weights, Medium and SemiBold. No uppercase tracked labels.
- **One icon set:** 24×24 line icons with a 1.7 stroke and round caps.
- **Motion:** one easing curve (cubic ease-out). Only opacity and transforms animate, plus brush colors. No loops, bounce or glow.
- **Icon:** round graphite badge with a light ring and a bold rounded white "A", in the style of the EXM utility icon. The same badge is used in the sidebar, the setup and the window icon. Regenerate it with `python tools/make_icon.py`.
- **No login, account, hardware, resources, support, upgrade or update pages.**

## Not in this build

- Tweak backend, revert records, restore points and real system changes.
- Hardware monitoring, Ping Wall and game tweak profiles.
- Code signing (SmartScreen warning is expected).
- Languages other than English.
