using System;
using System.Globalization;

namespace IntervalTimer.Core
{
    /// <summary>
    /// Key/value persistence. Apps back this with <c>ApplicationData.Current.LocalSettings</c>;
    /// tests use an in-memory dictionary. Only primitive values (int/double/bool/string) are stored.
    /// </summary>
    public interface ISettingsStore
    {
        bool TryGet(string key, out object value);
        void Set(string key, object value);
    }

    /// <summary>User-configurable timer options, with load/save against an <see cref="ISettingsStore"/>.</summary>
    public sealed class TimerSettings
    {
        public const int DefaultIntervalSeconds = 60;
        public const double DefaultVolume = 0.8;
        public const double DefaultSpeechRate = 1.0;
        public const double MinSpeechRate = 0.5;
        public const double MaxSpeechRate = 2.0;

        public int IntervalSeconds { get; set; } = DefaultIntervalSeconds;
        public string SoundKey { get; set; } = SoundCatalog.Default.Key;
        public double Volume { get; set; } = DefaultVolume;

        /// <summary>Whether the timer should auto-start when the app/widget loads.</summary>
        public bool AutoStart { get; set; }

        /// <summary>Game Bar widget: see-through background (show the game behind) vs a solid panel.</summary>
        public bool TransparentBackground { get; set; }

        /// <summary>
        /// Widget panel opacity, 0 = fully see-through, 1 = the normal solid panel.
        /// Overlay callers can ignore this and keep using <see cref="TransparentBackground"/>.
        /// </summary>
        public double BackgroundOpacity { get; set; } = 1.0;

        /// <summary>Sound only (default), speech only, or sound-then-speech on each interval boundary.</summary>
        public AnnouncementMode AnnouncementMode { get; set; } = AnnouncementMode.Sound;

        /// <summary>Phrase template spoken when <see cref="AnnouncementMode"/> includes speech. See <see cref="AnnouncementFormatter"/>.</summary>
        public string SpeechText { get; set; } = AnnouncementFormatter.DefaultTemplate;

        /// <summary>Platform voice identifier. Empty/null means "use the platform default".</summary>
        public string VoiceId { get; set; } = string.Empty;

        /// <summary>Speaking rate multiplier, clamped to [<see cref="MinSpeechRate"/>, <see cref="MaxSpeechRate"/>].</summary>
        public double SpeechRate { get; set; } = DefaultSpeechRate;

        /// <summary>When true, poll AoE4 World and start/stop the timer with the watched player's match.</summary>
        public bool Aoe4AutoStart { get; set; }

        /// <summary>Player name or numeric Profile ID as entered by the user.</summary>
        public string Aoe4PlayerQuery { get; set; } = string.Empty;

        /// <summary>Resolved AoE4 World Profile ID. 0 means unresolved.</summary>
        public long Aoe4ProfileId { get; set; }

        /// <summary>Display name returned by the last successful player lookup.</summary>
        public string Aoe4PlayerName { get; set; } = string.Empty;

        /// <summary>When true, custom lobbies also start/stop the timer (<c>include_custom=true</c>).</summary>
        public bool Aoe4IncludeCustomGames { get; set; }

        /// <summary>
        /// Resolves <see cref="SoundKey"/> against the built-in catalog only. A custom (imported)
        /// key resolves to <see cref="SoundCatalog.Default"/> here — callers that support custom
        /// sounds must resolve via <see cref="SoundCatalog.Resolve"/> with their current custom list.
        /// </summary>
        public SoundInfo Sound => SoundCatalog.FromKey(SoundKey);

        public TimeSpan Interval => TimeSpan.FromSeconds(
            Math.Min(Math.Max(IntervalSeconds, 1), (int)IntervalTimerEngine.MaxInterval.TotalSeconds));

        public static TimerSettings Load(ISettingsStore store)
        {
            var s = new TimerSettings();
            if (store == null) return s;

            object v;
            if (store.TryGet("IntervalSeconds", out v)) s.IntervalSeconds = ToInt(v, s.IntervalSeconds);
            if (store.TryGet("SoundKey", out v) && v is string) s.SoundKey = (string)v;
            if (store.TryGet("Volume", out v)) s.Volume = ToDouble(v, s.Volume);
            if (store.TryGet("AutoStart", out v)) s.AutoStart = ToBool(v, s.AutoStart);
            if (store.TryGet("TransparentBackground", out v)) s.TransparentBackground = ToBool(v, s.TransparentBackground);
            object opacityValue;
            var hasOpacity = store.TryGet("BackgroundOpacity", out opacityValue);
            if (hasOpacity) s.BackgroundOpacity = ToDouble(opacityValue, s.BackgroundOpacity);
            if (store.TryGet("AnnouncementMode", out v)) s.AnnouncementMode = ToMode(v as string, s.AnnouncementMode);
            if (store.TryGet("SpeechText", out v) && v is string) s.SpeechText = (string)v;
            if (store.TryGet("VoiceId", out v) && v is string) s.VoiceId = (string)v;
            if (store.TryGet("SpeechRate", out v)) s.SpeechRate = ToDouble(v, s.SpeechRate);
            if (store.TryGet("Aoe4AutoStart", out v)) s.Aoe4AutoStart = ToBool(v, s.Aoe4AutoStart);
            if (store.TryGet("Aoe4PlayerQuery", out v) && v is string) s.Aoe4PlayerQuery = (string)v;
            if (store.TryGet("Aoe4ProfileId", out v)) s.Aoe4ProfileId = ToLong(v, s.Aoe4ProfileId);
            if (store.TryGet("Aoe4PlayerName", out v) && v is string) s.Aoe4PlayerName = (string)v;
            if (store.TryGet("Aoe4IncludeCustomGames", out v)) s.Aoe4IncludeCustomGames = ToBool(v, s.Aoe4IncludeCustomGames);

            // Older saves only had the on/off flag. Keep a previously transparent panel fully
            // see-through until the user moves the new opacity slider.
            if (!hasOpacity)
                s.BackgroundOpacity = s.TransparentBackground ? 0.0 : 1.0;

            s.Normalize();
            return s;
        }

        public void Save(ISettingsStore store)
        {
            if (store == null) return;
            Normalize();
            store.Set("IntervalSeconds", IntervalSeconds);
            store.Set("SoundKey", SoundKey);
            store.Set("Volume", Volume);
            store.Set("AutoStart", AutoStart);
            store.Set("TransparentBackground", TransparentBackground);
            store.Set("BackgroundOpacity", BackgroundOpacity);
            store.Set("AnnouncementMode", AnnouncementMode.ToString());
            store.Set("SpeechText", SpeechText);
            store.Set("VoiceId", VoiceId ?? string.Empty);
            store.Set("SpeechRate", SpeechRate);
            store.Set("Aoe4AutoStart", Aoe4AutoStart);
            store.Set("Aoe4PlayerQuery", Aoe4PlayerQuery ?? string.Empty);
            store.Set("Aoe4ProfileId", Aoe4ProfileId);
            store.Set("Aoe4PlayerName", Aoe4PlayerName ?? string.Empty);
            store.Set("Aoe4IncludeCustomGames", Aoe4IncludeCustomGames);
        }

        public void Normalize()
        {
            if (IntervalSeconds < 1) IntervalSeconds = 1;
            var max = (int)IntervalTimerEngine.MaxInterval.TotalSeconds;
            if (IntervalSeconds > max) IntervalSeconds = max;
            if (Volume < 0) Volume = 0;
            if (Volume > 1) Volume = 1;
            if (BackgroundOpacity < 0) BackgroundOpacity = 0;
            if (BackgroundOpacity > 1) BackgroundOpacity = 1;

            // A custom (imported) key can't be validated here — it depends on which files
            // currently exist, which only the app layer knows. Leave it as-is; SoundCatalog.Resolve
            // falls back to Default at playback/UI time if the file is gone. Only re-snap a
            // non-custom key to a known built-in.
            if (!SoundCatalog.IsCustomKey(SoundKey))
                SoundKey = SoundCatalog.FromKey(SoundKey).Key;

            if (string.IsNullOrWhiteSpace(SpeechText)) SpeechText = AnnouncementFormatter.DefaultTemplate;
            if (SpeechRate < MinSpeechRate) SpeechRate = MinSpeechRate;
            if (SpeechRate > MaxSpeechRate) SpeechRate = MaxSpeechRate;
            if (VoiceId == null) VoiceId = string.Empty;
            if (Aoe4PlayerQuery == null) Aoe4PlayerQuery = string.Empty;
            if (Aoe4PlayerName == null) Aoe4PlayerName = string.Empty;
            if (Aoe4ProfileId < 0) Aoe4ProfileId = 0;
        }

        // Values may arrive as a boxed primitive (ApplicationData) or a string (JSON, INI).
        // Always parse with the invariant culture so "0.8" never becomes 8 on a comma locale.
        private static int ToInt(object v, int fallback)
        {
            try { return Convert.ToInt32(v, CultureInfo.InvariantCulture); } catch { return fallback; }
        }

        private static long ToLong(object v, long fallback)
        {
            try { return Convert.ToInt64(v, CultureInfo.InvariantCulture); } catch { return fallback; }
        }

        private static double ToDouble(object v, double fallback)
        {
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return fallback; }
        }

        private static bool ToBool(object v, bool fallback)
        {
            if (v is string s) return bool.TryParse(s, out var b) ? b : fallback;
            try { return Convert.ToBoolean(v, CultureInfo.InvariantCulture); } catch { return fallback; }
        }

        private static AnnouncementMode ToMode(string v, AnnouncementMode fallback)
        {
            if (string.IsNullOrEmpty(v)) return fallback;
            return Enum.TryParse(v, true, out AnnouncementMode m) ? m : fallback;
        }
    }
}
