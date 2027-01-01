using System;
using System.Globalization;

namespace IntervalTimer.Core.BuildOrders
{
    /// <summary>Persisted overlay/narrator settings for the build-order widget.</summary>
    public sealed class BuildOrderSettings
    {
        public const double DefaultVolume = 0.8;
        public const double DefaultSpeechRate = 1.0;
        public const double MinSpeechRate = 0.5;
        public const double MaxSpeechRate = 2.0;
        public const double DefaultOpacity = 0.85;
        public const int DefaultLeadTimeSeconds = 2;

        public string BuildIdOrUrl { get; set; }
        public bool NarratorEnabled { get; set; }
        public int LeadTimeSeconds { get; set; }
        public string VoiceId { get; set; }
        public double SpeechRate { get; set; }
        public double Volume { get; set; }
        public double BackgroundOpacity { get; set; }

        public BuildOrderSettings()
        {
            BuildIdOrUrl = string.Empty;
            NarratorEnabled = true;
            LeadTimeSeconds = DefaultLeadTimeSeconds;
            VoiceId = string.Empty;
            SpeechRate = DefaultSpeechRate;
            Volume = DefaultVolume;
            BackgroundOpacity = DefaultOpacity;
        }

        public void Normalize()
        {
            if (BuildIdOrUrl == null) BuildIdOrUrl = string.Empty;
            if (VoiceId == null) VoiceId = string.Empty;
            if (LeadTimeSeconds < 0) LeadTimeSeconds = 0;
            if (LeadTimeSeconds > 10) LeadTimeSeconds = 10;
            if (SpeechRate < MinSpeechRate) SpeechRate = MinSpeechRate;
            if (SpeechRate > MaxSpeechRate) SpeechRate = MaxSpeechRate;
            if (Volume < 0) Volume = 0;
            if (Volume > 1) Volume = 1;
            if (BackgroundOpacity < 0) BackgroundOpacity = 0;
            if (BackgroundOpacity > 1) BackgroundOpacity = 1;
        }

        public static BuildOrderSettings Load(ISettingsStore store)
        {
            var s = new BuildOrderSettings();
            if (store == null) return s;

            object v;
            if (store.TryGet("BuildIdOrUrl", out v) && v is string) s.BuildIdOrUrl = (string)v;
            if (store.TryGet("NarratorEnabled", out v)) s.NarratorEnabled = ToBool(v, s.NarratorEnabled);
            if (store.TryGet("LeadTimeSeconds", out v)) s.LeadTimeSeconds = ToInt(v, s.LeadTimeSeconds);
            if (store.TryGet("VoiceId", out v) && v is string) s.VoiceId = (string)v;
            if (store.TryGet("SpeechRate", out v)) s.SpeechRate = ToDouble(v, s.SpeechRate);
            if (store.TryGet("Volume", out v)) s.Volume = ToDouble(v, s.Volume);
            if (store.TryGet("BackgroundOpacity", out v)) s.BackgroundOpacity = ToDouble(v, s.BackgroundOpacity);
            s.Normalize();
            return s;
        }

        public void Save(ISettingsStore store)
        {
            if (store == null) return;
            Normalize();
            store.Set("BuildIdOrUrl", BuildIdOrUrl ?? string.Empty);
            store.Set("NarratorEnabled", NarratorEnabled);
            store.Set("LeadTimeSeconds", LeadTimeSeconds);
            store.Set("VoiceId", VoiceId ?? string.Empty);
            store.Set("SpeechRate", SpeechRate);
            store.Set("Volume", Volume);
            store.Set("BackgroundOpacity", BackgroundOpacity);
        }

        private static int ToInt(object value, int fallback)
        {
            try { return Convert.ToInt32(value, CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }

        private static double ToDouble(object value, double fallback)
        {
            try { return Convert.ToDouble(value, CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }

        private static bool ToBool(object value, bool fallback)
        {
            if (value is bool) return (bool)value;
            bool parsed;
            if (value is string && bool.TryParse((string)value, out parsed)) return parsed;
            return fallback;
        }
    }
}
