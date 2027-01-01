# IntervalTimer.Core — architecture

The shared library. No UI — the timing engine, the settings model, the sound catalog,
the optional AoE4 World match watcher, and the additive BuildOrders types used by
`BuildOrderWidget`. Referenced by both front ends and by the test project.

- **TFM:** `netstandard2.0`, `LangVersion` 7.3, nullable disabled.
- **Why `netstandard2.0`:** it's the only target that classic-UWP / .NET Native (C# 7.3) and
  modern .NET 8+ can both reference. Keep the code to C# 7.3 features — no records, no
  file-scoped namespaces, no `init` accessors.
- **Fixed `<ProjectGuid>`** `{7A1D9E22-…}` so the non-SDK widget `.csproj` can reference it.

## Files

| File | Contents |
| --- | --- |
| `IntervalTimerEngine.cs` | the scheduler |
| `IntervalTimerEvents.cs` | `IntervalTickEventArgs`, `IntervalElapsedEventArgs` |
| `TimerSettings.cs` | `ISettingsStore` interface + `TimerSettings` POCO with load/save |
| `SoundCatalog.cs` | `SoundInfo` + the static `SoundCatalog` list |
| `ISoundPlayer.cs` | one-method interface, implemented per app |
| `Aoe4MatchWatcher.cs` | polls AoE4 World and raises match start/stop |
| `Aoe4WorldClient.cs` | HttpClient wrapper with a descriptive User-Agent |
| `Aoe4WorldJson.cs` / `JsonLite.cs` | dependency-free JSON parsing for API payloads |
| `Aoe4PlayerResolver.cs` | name or Profile ID → AoE4 World identity |
| `BuildOrders/` | AoE4 overlay JSON parser, aoe4guides loader, timer, narrator |

## `BuildOrders`

Additive `netstandard2.0` / C# 7.3 types used by `BuildOrderWidget`. Existing timer apps do
not call them. See [BuildOrderWidget.md](BuildOrderWidget.md).

## `IntervalTimerEngine`

```csharp
public sealed class IntervalTimerEngine : IDisposable
{
    static readonly TimeSpan MinInterval = 1s;
    static readonly TimeSpan MaxInterval = 24h;

    TimeSpan Interval           { get; set; }   // clamped to [Min,Max]; also IntervalSeconds (int)
    bool     IsRunning          { get; }
    TimeSpan Remaining          { get; }        // full interval while stopped
    DateTime NextFireUtc        { get; }        // persist this across suspend

    event EventHandler<IntervalTickEventArgs>    Tick;      // ~4x/sec + on every state change
    event EventHandler<IntervalElapsedEventArgs> Elapsed;   // once per interval boundary

    void Start();  void Stop();  void Toggle();
    void Reset();                       // restart the current countdown
    void ResumeAt(DateTime nextFireUtc); // restore a schedule after process suspension
    void Dispose();
}
```

### How it keeps time

A `System.Timers.Timer` polls every **250 ms**. On each poll (`OnPoll`):

```
now = UtcNow
lock:
    if not running: return
    while now >= _nextFireUtc:
        missed++
        _nextFireUtc += _interval
        if missed > 1:                       # long gap: sleep / suspend / debugger pause
            _nextFireUtc = now + _interval   # realign to the wall clock, stop the loop
            break
if missed > 0:  raise Elapsed(now, resynced: missed > 1)
raise Tick
```

Consequences:

- **No drift.** The fire schedule is anchored to a wall-clock instant, not to an accumulating
  count of `-1s` operations.
- **Sleep / suspend safe.** If the machine (or a suspended widget) skips 40 intervals, you get
  **one** `Elapsed` with `Resynced = true`, then a clean interval from now — never 40 beeps.
- **250 ms granularity** on the fire time and the countdown redraw. `MinInterval` is 1 s so
  this is always tight enough.

### Threading

`Tick` and `Elapsed` are raised on a **thread-pool thread** (the `Timer.Elapsed` callback).
All mutable state (`_interval`, `_nextFireUtc`, `_running`) is guarded by a single `_gate`
lock. Consumers **must** marshal event handling to their own UI thread. The engine snapshots a
handler into a local before invoking it (`var h = Elapsed; if (h != null) h(...)`) to avoid a
race with unsubscription.

### Setters while running

Setting `Interval` while running rebases `_nextFireUtc = UtcNow + newInterval` — changing the
interval restarts the current countdown, it doesn't retroactively move the next fire.

## `TimerSettings` & `ISettingsStore`

```csharp
interface ISettingsStore
{
    bool TryGet(string key, out object value);   // returns int/double/bool/string, or false
    void Set(string key, object value);
}
```

`TimerSettings` fields: `IntervalSeconds` (default 60), `SoundKey` (default `"beep"`),
`Volume` (0–1, default 0.8), `AutoStart` (default false), `TransparentBackground` (default
false — used only by the widget), `BackgroundOpacity` (0–1, default 1; missing values are
derived from `TransparentBackground`), plus AoE4 fields that default off so existing callers
stay unaffected: `Aoe4AutoStart`, `Aoe4PlayerQuery`, `Aoe4ProfileId`, `Aoe4PlayerName`,
`Aoe4IncludeCustomGames`.

- `Load(store)` reads the five keys, coerces each with `Convert.ToInt32/ToDouble/ToBoolean`
  **using `CultureInfo.InvariantCulture`** inside a try/catch (a bad value falls back to the
  default), then `Normalize()`. Invariant parsing means a stringified `"0.8"` never becomes
  `8` on a comma-decimal locale.
- `Save(store)` calls `Normalize()` then writes the five keys as their native types.
- `Normalize()` clamps the interval to `[1, 86400]`, volume to `[0,1]`, and resolves
  `SoundKey` through `SoundCatalog.FromKey` (an unknown key becomes `"beep"`).

Keys used across the codebase: `IntervalSeconds`, `SoundKey`, `Volume`, `AutoStart`
(all apps); `WindowX`, `WindowY` (overlay only); `IsRunning`, `NextFireUtcTicks` (widget only);
`Aoe4AutoStart`, `Aoe4PlayerQuery`, `Aoe4ProfileId`, `Aoe4PlayerName`,
`Aoe4IncludeCustomGames` (widget; overlay ignores them unless present).

## `SoundCatalog`

```csharp
sealed class SoundInfo { string Key; string DisplayName; string FileName; string AppxUri; }
static class SoundCatalog {
    ReadOnlyCollection<SoundInfo> All;   // beep, doublebeep, chime, bell, alarm
    SoundInfo Default;                   // All[0] == "beep"
    SoundInfo FromKey(string key);       // case-insensitive; unknown -> Default
}
```

`SoundInfo.ToString()` returns `DisplayName`, so a `ComboBox` bound directly to `All` shows
friendly names without a `DisplayMemberPath` (which matters for the widget — `DisplayMemberPath`
uses reflection). `AppxUri` (`ms-appx:///Assets/Sounds/<file>`) is used by the packaged widget;
the unpackaged overlay builds a filesystem path instead.

**To add a sound:** add a `.wav` to both apps' `Assets/Sounds/`, add a `SoundInfo` line here,
and add the `<Content Include>` line to `IntervalTimerWidget.csproj` (the overlay globs
`Assets\Sounds\*.wav` automatically).

## `ISoundPlayer`

```csharp
interface ISoundPlayer { void Play(SoundInfo sound, double volume); }
```

Not implemented in Core because the audio APIs (`Windows.Media.Playback`) aren't in
`netstandard2.0`. See `MediaSoundPlayer` (overlay) and `UwpSoundPlayer` (widget).

## Tests — `IntervalTimer.Core.Tests`

xUnit, `net10.0`, in `IntervalTimerWinUI.sln` (or `dotnet test IntervalTimer.Core.Tests`).
Tests cover the engine, settings, sound catalog, JSON helpers, and the AoE4 watcher:

- **`IntervalTimerEngineTests.cs`** — interval clamping; `Remaining` while stopped;
  `Elapsed` fires ~once per interval without drift; a long gap (`ResumeAt` 5 min ago) produces
  one `Resynced` beep. Timing tests use real wall-clock sleeps → assert ranges, not exact
  counts.
- **`TimerSettingsTests.cs`** — defaults from an empty store; full Save→Load round-trip;
  `Normalize` clamps interval / volume; unknown `SoundKey` → default; corrupt values fall
  back; `"0.8"` parses as `0.8` under `de-DE`; `Interval` property clamps independently.
- **`SoundCatalogTests.cs`** — the five keys and order; `Default` is `beep`; `FromKey`
  case-insensitivity; blank/unknown → `Default`; `AppxUri` / `ToString()` shape.
- **`Aoe4WorldJsonTests.cs`** — last-game / player-search parsing, custom-game detection,
  missing fields, invalid JSON.
- **`Aoe4MatchWatcherTests.cs`** — idle → ongoing → ended, game_id changes, custom-game
  filtering, transient errors, missing profiles, manual start/stop override.
- **`Aoe4PlayerResolverTests.cs`** — numeric Profile ID vs name search, exact-name preference.
- **`BuildOrders/`** — overlay JSON parsing, aoe4guides ID/URL loading and cache, timer/manual
  grouping, narration planning, and build-order settings round-trips.

`DictionarySettingsStore` (test project) is the in-memory `ISettingsStore` used by the
settings tests.
