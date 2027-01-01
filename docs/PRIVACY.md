# Privacy Policy — Tiberius Interval Timer

**Effective date:** 2026-09-20

This policy covers both apps published from this repository under the publisher **TiberiusCN**:

- **Tiberius Interval Timer** (`IntervalTimerOverlay`) — the standalone desktop overlay.
- **Tiberius Interval Timer Widget** (`IntervalTimerWidget`) — the Xbox Game Bar widget.

They share one codebase and one policy because they share the same data practices: none.

## Summary

Neither app collects, transmits, stores remotely, or shares any personal data. Everything
either app does happens entirely on your own device.

## What data is stored, and where

Both apps save your preferences so they're remembered between launches:

| App | What's stored | Where |
| --- | --- | --- |
| Overlay | interval length, selected sound, volume, auto-start flag, transparent-background flag, window position, announcement mode, spoken-phrase template, voice choice, speaking rate, whether the timer was running | `%LOCALAPPDATA%\IntervalTimerOverlay\settings.json` (plain JSON, on your machine only) |
| Overlay (optional) | any audio file you choose to import as a custom sound | `%LOCALAPPDATA%\IntervalTimerOverlay\Sounds` (on your machine only) |
| Widget | interval length, selected sound, volume, auto-start flag, announcement mode, spoken-phrase template, voice choice, speaking rate, whether the timer was running, AoE4 auto-start flag, AoE4 player name / Profile ID, include-custom-games flag | `settings.json` in the widget's local app data (isolated to the widget's own package, on your machine only) |
| Widget (optional) | any audio file you choose to import as a custom sound | Windows' per-app local storage (`LocalFolder\Sounds`, isolated to the widget's own package) |

None of these fields identify you personally — they're timer configuration (and, if you import
one, a sound file you chose yourself) — nothing else. Nothing is logged, screenshotted, or
recorded beyond this settings file and any imported sound files.

**Text-to-speech:** if you turn on spoken announcements, the typed phrase (in either app) is converted to
audio entirely on your device using Windows' built-in, offline speech synthesis
(`Windows.Media.SpeechSynthesis`). That text is never sent anywhere — there is no cloud speech
service involved.

**Removing this data:**
- Overlay: `.\install-overlay.ps1 -Uninstall` deletes the `%LOCALAPPDATA%\IntervalTimerOverlay`
  folder — `settings.json` and any imported sound — automatically (pass `-KeepSettings` to keep
  it instead), or delete the folder yourself at any time. The "Remove" button next to the sound
  picker deletes an imported sound.
- Widget: uninstalling it through Windows Settings removes its isolated settings storage and any
  imported sound files automatically, standard for all UWP/MSIX apps. You can also remove an
  individual imported sound yourself with the "Remove" button next to the sound picker.

## Network access

The standalone overlay makes no network requests.

The Game Bar widget can optionally contact the public **AoE4 World API**
(`https://aoe4world.com/api`) when you turn on AoE4 auto-start. It sends the player name or
Profile ID you enter so it can resolve the player and poll that player's last game
(`ongoing` true/false). Requests include a descriptive `User-Agent` identifying this app.
No account sign-in is used. The widget does not send timer settings, imported sounds, or
speech text to AoE4 World.

There is no telemetry, no analytics, no crash reporting, no update checker, and no ads.

The widget's app manifest declares the `internetClient` Windows capability so those optional
AoE4 World lookups can run.

## Third-party services and SDKs

Neither app uses any third-party analytics, advertising, or backend service. Dependencies are
limited to Microsoft's own platform libraries (Windows App SDK / WinUI, the classic UWP
framework, and `H.NotifyIcon.WinUI`, a UI-only system-tray-icon control with no network or
telemetry code of its own). The widget's optional AoE4 auto-start talks to the public AoE4
World API described above.

## Permissions

- **Overlay:** none beyond running as a normal desktop app.
- **Widget:** `internetClient` (used only when AoE4 auto-start is enabled) and standard Game
  Bar widget hosting permissions required by the `Microsoft.Gaming.XboxGameBar` SDK to appear
  in the `Win+G` overlay.

## Children's privacy

Neither app is directed at children, and neither collects any information from anyone,
including children, because neither app collects information at all.

## Changes to this policy

If this policy changes, the updated version will be committed to this repository
([docs/PRIVACY.md](PRIVACY.md)) and reflected in the Store listing before the change takes effect.

## Contact

Questions about this policy or the apps: coeus899@gmail.com, or open an issue on this
repository.
