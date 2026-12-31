using IntervalTimer.Core.BuildOrders;
using Xunit;

namespace IntervalTimer.Core.Tests.BuildOrders
{
    public class BuildOrderSettingsTests
    {
        [Fact]
        public void Load_from_empty_store_returns_defaults()
        {
            var s = BuildOrderSettings.Load(new DictionarySettingsStore());
            Assert.True(s.NarratorEnabled);
            Assert.Equal(BuildOrderSettings.DefaultLeadTimeSeconds, s.LeadTimeSeconds);
            Assert.Equal(BuildOrderSettings.DefaultVolume, s.Volume);
            Assert.Equal(BuildOrderSettings.DefaultOpacity, s.BackgroundOpacity);
        }

        [Fact]
        public void Save_then_load_round_trips()
        {
            var store = new DictionarySettingsStore();
            var original = new BuildOrderSettings
            {
                BuildIdOrUrl = "abc12345",
                NarratorEnabled = false,
                LeadTimeSeconds = 7,
                VoiceId = "voice",
                SpeechRate = 1.2,
                Volume = 0.4,
                BackgroundOpacity = 0.5
            };
            original.Save(store);

            var loaded = BuildOrderSettings.Load(store);
            Assert.Equal("abc12345", loaded.BuildIdOrUrl);
            Assert.False(loaded.NarratorEnabled);
            Assert.Equal(7, loaded.LeadTimeSeconds);
            Assert.Equal("voice", loaded.VoiceId);
            Assert.Equal(1.2, loaded.SpeechRate);
            Assert.Equal(0.4, loaded.Volume);
            Assert.Equal(0.5, loaded.BackgroundOpacity);
        }
    }
}
