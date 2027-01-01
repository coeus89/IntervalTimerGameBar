using System.Collections.Generic;
using IntervalTimer.Core.BuildOrders;
using Xunit;

namespace IntervalTimer.Core.Tests.BuildOrders
{
    public class NarrationPlannerTests
    {
        [Fact]
        public void Icon_tokens_become_words_and_arrows_become_then()
        {
            var speech = new IconSpeech();
            var spoken = speech.ConvertNote(
                "1 on @resource/gaiatreeprototypetree.png@ gather 10 -> @resource/sheep.png@", true);
            Assert.Equal("1 on tree gather 10 then sheep", spoken);

            var gold = speech.ConvertNote(
                "@resource/resource_gold.png@+@resource/sheep.png@ -&gt; @building_economy/house-1.webp@", true);
            Assert.Equal("gold and sheep then house", gold);

            Assert.Equal("Feudal Age", speech.IconToWords("age/age_2.webp"));
            Assert.Equal("Castle Age", speech.IconToWords("age/age_3.jpg"));
            Assert.Equal("Imperial Age", speech.IconToWords("age/age_4.png"));
            Assert.Equal("builders", speech.IconToWords("resource/repair.webp"));
            Assert.Equal("food", speech.IconToWords("resource/resource_food.webp"));
        }

        [Fact]
        public void Override_table_replaces_defaults()
        {
            var speech = new IconSpeech(new Dictionary<string, string> { ["sheep"] = "sheepies" });
            Assert.Equal("sheepies", speech.IconToWords("resource/sheep.webp"));
        }

        [Fact]
        public void Empty_notes_fall_back_to_resource_counts()
        {
            var step = new BuildOrderStep
            {
                VillagerCount = 6,
                Resources = new BuildOrderResources { Food = 6, Wood = 0, Gold = -1, Stone = 0, Builder = -1 }
            };
            var text = new IconSpeech().ResourceFallback(step);
            Assert.Equal("6 food, 0 wood, 0 stone, 6 villagers", text);
        }

        [Fact]
        public void Timer_narration_uses_lead_time_and_does_not_repeat()
        {
            var build = BuildOrderParser.Parse(TimedJson).BuildOrder;
            var clock = new BuildOrderTimerTests.FakeClock();
            using (var timer = new BuildOrderTimer(clock))
            {
                timer.Load(build);
                var planner = new NarrationPlanner { LeadTimeSeconds = 2 };
                planner.Load(build, true);

                timer.Start();
                var first = planner.Evaluate(timer);
                Assert.True(first.Speak);
                Assert.Contains("sheep", first.Text);

                var repeat = planner.Evaluate(timer);
                Assert.False(repeat.Speak);

                timer.Pause();
                Assert.False(planner.Evaluate(timer).Speak);
                timer.Resume();
                Assert.False(planner.Evaluate(timer).Speak);

                clock.AdvanceSeconds(19); // elapsed 19, lead looks at 21 -> second group
                var lead = planner.Evaluate(timer);
                Assert.True(lead.Speak);
                Assert.Contains("house", lead.Text);
                Assert.Equal(0, timer.Snapshot().CurrentStepIndex);
            }
        }

        [Fact]
        public void Skipped_groups_speak_only_the_latest()
        {
            var build = BuildOrderParser.Parse(TimedJson).BuildOrder;
            var clock = new BuildOrderTimerTests.FakeClock();
            using (var timer = new BuildOrderTimer(clock))
            {
                timer.Load(build);
                var planner = new NarrationPlanner { LeadTimeSeconds = 0 };
                planner.Load(build, true);
                timer.Start();
                planner.Evaluate(timer);

                clock.AdvanceSeconds(200);
                var skipped = planner.Evaluate(timer);
                Assert.True(skipped.Speak);
                Assert.Contains("castle", skipped.Text.ToLowerInvariant());
                Assert.False(planner.Evaluate(timer).Speak);
            }
        }

        [Fact]
        public void Manual_mode_announces_only_when_the_index_changes()
        {
            var parsed = BuildOrderParser.Parse(BuildOrderParserTests.SampleJson);
            parsed.BuildOrder.Steps[0].TimeSeconds = -1;
            parsed.BuildOrder.Steps[1].TimeSeconds = -1;
            using (var timer = new BuildOrderTimer(new BuildOrderTimerTests.FakeClock()))
            {
                timer.Load(parsed.BuildOrder);
                var planner = new NarrationPlanner();
                planner.Load(parsed.BuildOrder, false);

                Assert.False(planner.Evaluate(timer).Speak);
                timer.Next();
                var moved = planner.Evaluate(timer);
                Assert.True(moved.Speak);
                Assert.False(planner.Evaluate(timer).Speak);

                timer.Previous();
                var back = planner.Evaluate(timer);
                Assert.True(back.Speak);
            }
        }

        [Fact]
        public void Reset_clears_state_and_signals_cancel()
        {
            var planner = new NarrationPlanner();
            var decision = planner.Reset();
            Assert.True(decision.Cancel);
            Assert.False(decision.Speak);
        }

        private const string TimedJson = @"{
          ""name"": ""Timed"",
          ""civilization"": ""English"",
          ""build_order"": [
            { ""age"": 1, ""population_count"": -1, ""villager_count"": 6, ""time"": ""0:20"",
              ""resources"": { ""food"": 6, ""wood"": 0, ""gold"": 0, ""stone"": 0 },
              ""notes"": [""6 on @resource/sheep.webp@""] },
            { ""age"": 2, ""population_count"": -1, ""villager_count"": 16, ""time"": ""2:00"",
              ""resources"": { ""food"": 8, ""wood"": 4, ""gold"": 4, ""stone"": 0 },
              ""notes"": [""Build @building_economy/house.png@""] },
            { ""age"": 3, ""population_count"": -1, ""villager_count"": 30, ""time"": ""3:00"",
              ""resources"": { ""food"": 10, ""wood"": 8, ""gold"": 8, ""stone"": 0 },
              ""notes"": [""Go castle""] }
          ]
        }";
    }
}
