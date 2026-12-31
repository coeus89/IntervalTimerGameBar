using System;
using IntervalTimer.Core.BuildOrders;
using Xunit;

namespace IntervalTimer.Core.Tests.BuildOrders
{
    public class BuildOrderTimerTests
    {
        [Fact]
        public void Timer_mode_requires_every_step_to_have_non_decreasing_times()
        {
            var timed = BuildOrderParser.Parse(BuildOrderParserTests.SampleJson).BuildOrder;
            Assert.True(BuildOrderTimer.IsTimerCompatible(timed));

            timed.Steps[1].TimeSeconds = 5;
            timed.Steps[1].TimeText = "0:05";
            Assert.False(BuildOrderTimer.IsTimerCompatible(timed));

            var manual = BuildOrderParser.Parse(BuildOrderParserTests.SampleJson).BuildOrder;
            manual.Steps[0].TimeSeconds = -1;
            Assert.False(BuildOrderTimer.IsTimerCompatible(manual));
        }

        [Fact]
        public void Current_group_is_the_earliest_steps_whose_end_time_is_still_ahead()
        {
            var build = TimedBuild();
            var clock = new FakeClock();
            using (var timer = new BuildOrderTimer(clock))
            {
                timer.Load(build);
                Assert.True(timer.TimerMode);
                timer.Start();

                var atStart = timer.Snapshot();
                Assert.Equal(0, atStart.CurrentStepIndex);
                Assert.Equal(new[] { 0, 1 }, atStart.CurrentGroupIndices);

                clock.AdvanceSeconds(20);
                var atTwenty = timer.Snapshot();
                Assert.Equal(0, atTwenty.CurrentStepIndex);

                clock.AdvanceSeconds(1);
                var afterFirst = timer.Snapshot();
                Assert.Equal(2, afterFirst.CurrentStepIndex);

                clock.AdvanceSeconds(1000);
                var afterLast = timer.Snapshot();
                Assert.Equal(2, afterLast.CurrentStepIndex);
            }
        }

        [Fact]
        public void Manual_next_previous_clamp_to_the_ends()
        {
            var parsed = BuildOrderParser.Parse(BuildOrderParserTests.SampleJson);
            parsed.BuildOrder.Steps[0].TimeSeconds = -1;
            using (var timer = new BuildOrderTimer(new FakeClock()))
            {
                timer.Load(parsed.BuildOrder);
                Assert.False(timer.TimerMode);
                Assert.False(timer.Previous());
                Assert.Equal(0, timer.Snapshot().CurrentStepIndex);
                Assert.True(timer.Next());
                Assert.Equal(1, timer.Snapshot().CurrentStepIndex);
                Assert.False(timer.Next());
                Assert.True(timer.Previous());
                Assert.Equal(0, timer.Snapshot().CurrentStepIndex);
            }
        }

        [Fact]
        public void Pause_resume_reset_and_clock_offset()
        {
            var clock = new FakeClock();
            using (var timer = new BuildOrderTimer(clock))
            {
                timer.Load(TimedBuild());
                timer.ClockOffsetSeconds = 10;
                timer.Start();
                Assert.Equal(10, timer.Snapshot().ElapsedSeconds);

                clock.AdvanceSeconds(5);
                Assert.Equal(15, timer.Snapshot().ElapsedSeconds);

                timer.Pause();
                clock.AdvanceSeconds(20);
                Assert.Equal(15, timer.Snapshot().ElapsedSeconds);
                Assert.True(timer.Snapshot().IsPaused);

                timer.Resume();
                clock.AdvanceSeconds(2);
                Assert.Equal(17, timer.Snapshot().ElapsedSeconds);

                timer.Reset();
                Assert.False(timer.Snapshot().IsRunning);
                Assert.Equal(10, timer.Snapshot().ElapsedSeconds);
            }
        }

        private static BuildOrder TimedBuild()
        {
            var json = @"{
              ""name"": ""Timed"",
              ""civilization"": ""English"",
              ""build_order"": [
                { ""age"": 1, ""population_count"": -1, ""villager_count"": 6, ""time"": ""0:20"",
                  ""resources"": { ""food"": 6, ""wood"": 0, ""gold"": 0, ""stone"": 0 },
                  ""notes"": [""A""] },
                { ""age"": 1, ""population_count"": -1, ""villager_count"": 7, ""time"": ""0:20"",
                  ""resources"": { ""food"": 6, ""wood"": 1, ""gold"": 0, ""stone"": 0 },
                  ""notes"": [""B""] },
                { ""age"": 2, ""population_count"": -1, ""villager_count"": 16, ""time"": ""2:00"",
                  ""resources"": { ""food"": 8, ""wood"": 4, ""gold"": 4, ""stone"": 0 },
                  ""notes"": [""C""] }
              ]
            }";
            return BuildOrderParser.Parse(json).BuildOrder;
        }

        internal sealed class FakeClock : IBuildOrderClock
        {
            public DateTime UtcNow { get; private set; } = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

            public void AdvanceSeconds(int seconds)
            {
                UtcNow = UtcNow.AddSeconds(seconds);
            }
        }
    }
}
