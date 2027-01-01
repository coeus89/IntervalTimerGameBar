using System.Globalization;
using IntervalTimer.Core;
using Xunit;

namespace IntervalTimer.Core.Tests
{
    public class TimerSettingsTests
    {
        [Fact]
        public void Load_from_empty_store_returns_defaults()
        {
            var s = TimerSettings.Load(new DictionarySettingsStore());

            Assert.Equal(TimerSettings.DefaultIntervalSeconds, s.IntervalSeconds);
            Assert.Equal(SoundCatalog.Default.Key, s.SoundKey);
            Assert.Equal(TimerSettings.DefaultVolume, s.Volume);
            Assert.False(s.AutoStart);
            Assert.False(s.TransparentBackground);
            Assert.Equal(1.0, s.BackgroundOpacity);
            Assert.Equal(AnnouncementMode.Sound, s.AnnouncementMode);
            Assert.Equal(AnnouncementFormatter.DefaultTemplate, s.SpeechText);
            Assert.Equal(string.Empty, s.VoiceId);
            Assert.Equal(TimerSettings.DefaultSpeechRate, s.SpeechRate);
            Assert.False(s.Aoe4AutoStart);
            Assert.Equal(string.Empty, s.Aoe4PlayerQuery);
            Assert.Equal(0L, s.Aoe4ProfileId);
            Assert.Equal(string.Empty, s.Aoe4PlayerName);
            Assert.False(s.Aoe4IncludeCustomGames);
        }

        [Fact]
        public void Save_then_Load_round_trips_every_field()
        {
            var store = new DictionarySettingsStore();
            var original = new TimerSettings
            {
                IntervalSeconds = 45,
                SoundKey = "chime",
                Volume = 0.33,
                AutoStart = true,
                TransparentBackground = true,
                BackgroundOpacity = 0.35,
                AnnouncementMode = AnnouncementMode.SoundThenSpeech,
                SpeechText = "{count}: {interval} elapsed, it's {time}",
                VoiceId = "Microsoft David Desktop",
                SpeechRate = 1.25,
                Aoe4AutoStart = true,
                Aoe4PlayerQuery = "Marinelord",
                Aoe4ProfileId = 6943917,
                Aoe4PlayerName = "Marinelord",
                Aoe4IncludeCustomGames = true,
            };

            original.Save(store);
            var loaded = TimerSettings.Load(store);

            Assert.Equal(45, loaded.IntervalSeconds);
            Assert.Equal("chime", loaded.SoundKey);
            Assert.Equal(0.33, loaded.Volume, 3);
            Assert.True(loaded.AutoStart);
            Assert.True(loaded.TransparentBackground);
            Assert.Equal(0.35, loaded.BackgroundOpacity, 3);
            Assert.Equal(AnnouncementMode.SoundThenSpeech, loaded.AnnouncementMode);
            Assert.Equal("{count}: {interval} elapsed, it's {time}", loaded.SpeechText);
            Assert.Equal("Microsoft David Desktop", loaded.VoiceId);
            Assert.Equal(1.25, loaded.SpeechRate, 3);
            Assert.True(loaded.Aoe4AutoStart);
            Assert.Equal("Marinelord", loaded.Aoe4PlayerQuery);
            Assert.Equal(6943917L, loaded.Aoe4ProfileId);
            Assert.Equal("Marinelord", loaded.Aoe4PlayerName);
            Assert.True(loaded.Aoe4IncludeCustomGames);
        }

        [Fact]
        public void Legacy_transparent_flag_maps_to_zero_background_opacity()
        {
            var s = TimerSettings.Load(new DictionarySettingsStore(("TransparentBackground", true)));
            Assert.True(s.TransparentBackground);
            Assert.Equal(0.0, s.BackgroundOpacity);
        }

        [Fact]
        public void Legacy_opaque_flag_maps_to_full_background_opacity()
        {
            var s = TimerSettings.Load(new DictionarySettingsStore(("TransparentBackground", false)));
            Assert.False(s.TransparentBackground);
            Assert.Equal(1.0, s.BackgroundOpacity);
        }

        [Theory]
        [InlineData(-0.2, 0.0)]
        [InlineData(1.4, 1.0)]
        [InlineData(0.4, 0.4)]
        public void Normalize_clamps_background_opacity(double input, double expected)
        {
            var s = new TimerSettings { BackgroundOpacity = input };
            s.Normalize();
            Assert.Equal(expected, s.BackgroundOpacity);
        }

        [Fact]
        public void Missing_aoe4_keys_keep_safe_defaults_for_existing_callers()
        {
            var s = TimerSettings.Load(new DictionarySettingsStore(
                ("IntervalSeconds", 30),
                ("SoundKey", "bell")));

            Assert.Equal(30, s.IntervalSeconds);
            Assert.False(s.Aoe4AutoStart);
            Assert.Equal(0L, s.Aoe4ProfileId);
            Assert.False(s.Aoe4IncludeCustomGames);
        }

        [Fact]
        public void Normalize_clears_negative_aoe4_profile_id()
        {
            var s = new TimerSettings { Aoe4ProfileId = -5, Aoe4PlayerQuery = null, Aoe4PlayerName = null };
            s.Normalize();
            Assert.Equal(0L, s.Aoe4ProfileId);
            Assert.Equal(string.Empty, s.Aoe4PlayerQuery);
            Assert.Equal(string.Empty, s.Aoe4PlayerName);
        }

        [Fact]
        public void Normalize_preserves_a_custom_sound_key()
        {
            var s = new TimerSettings { SoundKey = "custom:my-sound.mp3" };
            s.Normalize();
            Assert.Equal("custom:my-sound.mp3", s.SoundKey);
        }

        [Theory]
        [InlineData(0.1, TimerSettings.MinSpeechRate)]
        [InlineData(5.0, TimerSettings.MaxSpeechRate)]
        [InlineData(1.25, 1.25)]
        public void Normalize_clamps_speech_rate(double input, double expected)
        {
            var s = new TimerSettings { SpeechRate = input };
            s.Normalize();
            Assert.Equal(expected, s.SpeechRate, 3);
        }

        [Fact]
        public void Normalize_restores_blank_speech_text_to_default()
        {
            var s = new TimerSettings { SpeechText = "   " };
            s.Normalize();
            Assert.Equal(AnnouncementFormatter.DefaultTemplate, s.SpeechText);
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(-5, 1)]
        [InlineData(999_999, 86_400)]
        [InlineData(120, 120)]
        public void Normalize_clamps_interval(int input, int expected)
        {
            var s = new TimerSettings { IntervalSeconds = input };
            s.Normalize();
            Assert.Equal(expected, s.IntervalSeconds);
        }

        [Theory]
        [InlineData(-0.5, 0.0)]
        [InlineData(1.5, 1.0)]
        [InlineData(0.5, 0.5)]
        public void Normalize_clamps_volume(double input, double expected)
        {
            var s = new TimerSettings { Volume = input };
            s.Normalize();
            Assert.Equal(expected, s.Volume);
        }

        [Fact]
        public void Unknown_sound_key_falls_back_to_default()
        {
            var s = TimerSettings.Load(new DictionarySettingsStore(("SoundKey", "does-not-exist")));
            Assert.Equal(SoundCatalog.Default.Key, s.SoundKey);
        }

        [Fact]
        public void Corrupt_values_fall_back_to_defaults()
        {
            var s = TimerSettings.Load(new DictionarySettingsStore(
                ("IntervalSeconds", "not-a-number"),
                ("Volume", new object()),
                ("AutoStart", "maybe")));

            Assert.Equal(TimerSettings.DefaultIntervalSeconds, s.IntervalSeconds);
            Assert.Equal(TimerSettings.DefaultVolume, s.Volume);
            Assert.False(s.AutoStart);
        }

        [Fact]
        public void String_values_parse_with_invariant_culture()
        {
            // A comma-locale machine must still read "0.8" as 0.8, not 8.
            var prev = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            try
            {
                var s = TimerSettings.Load(new DictionarySettingsStore(
                    ("Volume", "0.8"), ("IntervalSeconds", "90"), ("AutoStart", "true")));

                Assert.Equal(0.8, s.Volume, 3);
                Assert.Equal(90, s.IntervalSeconds);
                Assert.True(s.AutoStart);
            }
            finally
            {
                CultureInfo.CurrentCulture = prev;
            }
        }

        [Fact]
        public void Interval_property_is_clamped_independently_of_Normalize()
        {
            var s = new TimerSettings { IntervalSeconds = 5_000_000 };
            Assert.Equal(IntervalTimerEngine.MaxInterval, s.Interval);
        }
    }
}
