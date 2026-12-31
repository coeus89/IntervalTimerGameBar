# BuildOrderWidget — architecture

A starter Xbox Game Bar widget that shows an Age of Empires IV build order and speaks each
step. Platform-independent parsing, loading, timing, and narration live in
`IntervalTimer.Core/BuildOrders`. The UWP project is a thin Game Bar host.

- **Type:** classic UWP, **.NET Native** toolchain, non-SDK `.csproj` (same constraints as
  `IntervalTimerWidget`).
- **TFM:** `UAP 10.0`, `TargetPlatformVersion 10.0.26100.0`, min `10.0.17763.0`, C# 7.3.
- **Solution:** `IntervalTimerWidget.sln` (VS 2022 + UWP workload). Built by
  `build-build-order-widget.ps1`.
- **Settings:** in-widget panel, persisted as `LocalFolder\settings.json`. A separate Game Bar
  settings widget is intentionally not used.

## Layout

```
IntervalTimer.Core/BuildOrders/     parser, loader, timer, narrator (netstandard2.0 / C# 7.3)
IntervalTimer.Core.Tests/BuildOrders/
BuildOrderWidget/                   classic UWP Game Bar widget
  App.xaml(.cs)                     Game Bar protocol activation
  WidgetPage.xaml(.cs)              overlay UI, in-widget settings, narration wiring
  WidgetSpeechPlayer.cs             SpeechSynthesizer + MediaPlayer, cancel/replace
  AppDataSettingsStore.cs           LocalFolder JSON
  WidgetErrorLog.cs                 LocalFolder\widget-error.log
  Package.appxmanifest              TODO package identity + Game Bar proxy/stub list
  Directory.Build.props             opt out of repo-root SDK props
build-build-order-widget.ps1        VS 2022 restore/build/deploy
```

## Build and deploy

Same prerequisites as `IntervalTimerWidget`: Visual Studio 2022 with the UWP workload,
Windows 11 SDK 10.0.26100, Developer Mode, Xbox Game Bar.

```powershell
.\build-build-order-widget.ps1
.\build-build-order-widget.ps1 -Deploy
dotnet test IntervalTimer.Core.Tests
```

`-Deploy` registers the loose AppX layout (`Add-AppxPackage -Register`) and restarts Game Bar.
Then press `Win+G`, open the widget menu, and pick **AoE4 Build Order**. Pin the widget to keep
it visible after the overlay closes. The app also launches from Start as a normal window.

Package identity values in `Package.appxmanifest` are **TODO placeholders** until Partner
Center reservation. Side-load deploy still works with those placeholders; a Store upload does
not.

This Linux environment cannot compile classic UWP. The csproj includes, XAML handlers, and
manifest were checked by inspection only.

## Using the overlay

1. Open settings (gear).
2. Paste an aoe4guides build ID or URL, or paste overlay JSON, or load a `.json` file.
3. Press **Load**.
4. Press **Start**. In timer mode the current group advances when each step's end time is
   reached. In manual mode use **Prev** / **Next**.
5. **Reset** returns to the start and cancels speech.

Timer mode is used only when every step has a parseable `m:ss` time and the times are
non-decreasing. Otherwise the widget falls back to manual mode. Each step's time is when the
step **ends**, matching RTS Overlay for AoE4.

The narrator can speak a configurable number of seconds early (lead time 0–10). Icon tokens
are spoken as words. Drawing icons is a TODO.

## JSON format

The widget consumes the RTS Overlay AoE4 overlay format, which aoe4guides returns from:

```
GET https://aoe4guides.com/api/builds/{ID}?overlay=true
```

Top level: `name`, `civilization` (string or list), optional `author` and `source`, and
`build_order[]`. Each step has `population_count`, `villager_count`, `age`,
`resources` (`food`, `wood`, `gold`, `stone`, optional `builder`), `notes` (array of strings),
and an optional `time` of the form `m:ss`. Negative numbers mean "hide this value". Notes
embed icons as `@path/name.webp@` (`.webp` / `.png` / `.jpg` are interchangeable).

Fetched builds are cached under `LocalFolder\BuildCache`. Requests send:

```
User-Agent: IntervalTimerGameBar/1.0 (+https://github.com/coeus89/IntervalTimerGameBar; discord: https://discord.com/users/224923545455558656)
```

## Attribution

Build orders downloaded from [aoe4guides.com](https://aoe4guides.com) belong to their authors.
Keep the `author` and `source` fields when you share a build, and follow aoe4guides' terms.
This project is not affiliated with aoe4guides, RTS Overlay, or Microsoft.

The overlay JSON format is the community format used by RTS Overlay
([CraftySalamander/RTS_Overlay](https://github.com/CraftySalamander/RTS_Overlay)).
