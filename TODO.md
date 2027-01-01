# Planned features

Follow-ups that are not implemented yet.

## Interval timer

Follow-ups after AoE4 World auto-start.

- **Local AoE4 directory watcher.** Watch `Documents\My Games\Age of Empires IV` (`warnings.log` / `playback\temp.rec`, via a one-time `FolderPicker` + `FutureAccessList` in UWP) for instant match start/end detection, including offline/skirmish games.
- **Multiple staggered timers and rotating TTS phrases.** Support 2–3 independent repeating reminders (for example 20s villager check, 60s minimap/scout, 3m lumber camp/upgrades) and cycle varied spoken phrases so a single repeating beep is harder to tune out.
- **Game-clock milestone cues.** One-shot alerts at specific match timestamps (for example `04:30` scout enemy Feudal, `08:00` prep for relics), anchored to live match elapsed time from `started_at`.
- **Auto-switching presets by civ or map.** Use player civ, opponent civ, and map from AoE4 World `/games/last` to load a matching timer preset or speak a short matchup note at match start.
- **Build-order import to timed cues.** Import build orders (for example `aoe4guides.com` / `age4builder.com` JSON or text) and convert timestamped steps into scheduled TTS/sound cues.
- **Estimated villager count display (optional).** Optional compact readout next to the countdown showing expected villager count based on match elapsed time assuming 1 TC (`6 + floor(elapsed / 20s)`), anchored to `started_at` (or manual timer start for offline games), as a quick idle-TC reality check. Optionally support a 2-TC toggle or civ-specific training-rate presets later.

## Build-order widget

Follow-ups after the starter AoE4 build-order overlay.

- **Auto-start from AoE4 World or the local AoE4 log.** Align the build-order clock with a live match (`started_at` from AoE4 World, or `Documents\My Games\Age of Empires IV`) using `BuildOrderTimer.ClockOffsetSeconds`.
- **Icon images.** Render `@path/name.webp@` tokens as pictures. The starter overlay currently turns those tokens into words.
- **Build picker or library.** Browse cached / favourite aoe4guides builds instead of pasting an ID each time.
- **Global hotkey for next/previous.** Advance manual-mode steps while the game has focus.
- **Civ-based defaults.** Pre-fill a default build ID from the player's civilization.
