using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using IntervalTimer.Core;
using Xunit;

namespace IntervalTimer.Core.Tests
{
    public class Aoe4MatchWatcherTests
    {
        private static Aoe4LastGame Game(long id, bool ongoing, string kind = "rm_1v1")
        {
            return new Aoe4LastGame(id, ongoing, kind, kind == "custom" ? "custom" : "rm_solo", "Dry Arabia");
        }

        [Fact]
        public void Default_poll_interval_is_15_seconds()
        {
            Assert.Equal(TimeSpan.FromSeconds(15), Aoe4MatchWatcher.DefaultPollInterval);

            var client = new FakeAoe4WorldClient();
            using var watcher = new Aoe4MatchWatcher(client);
            Assert.Equal(TimeSpan.FromSeconds(15), watcher.PollInterval);
        }

        [Fact]
        public async Task Idle_then_ongoing_raises_MatchStarted()
        {
            var client = new FakeAoe4WorldClient { NextGame = Game(1, false) };
            using var watcher = new Aoe4MatchWatcher(client, TimeSpan.FromSeconds(30));
            var started = 0;
            watcher.MatchStarted += (_, __) => started++;

            watcher.Configure(true, 42, "Player", false);
            await watcher.PollOnceAsync();
            Assert.Equal(0, started);
            Assert.Equal(Aoe4WatchState.Watching, watcher.Status.State);

            client.NextGame = Game(2, true);
            await watcher.PollOnceAsync();

            Assert.Equal(1, started);
            Assert.Equal(Aoe4WatchState.InGame, watcher.Status.State);
            Assert.True(watcher.Status.Ongoing);
        }

        [Fact]
        public async Task First_poll_already_ongoing_starts_the_match()
        {
            var client = new FakeAoe4WorldClient { NextGame = Game(7, true) };
            using var watcher = new Aoe4MatchWatcher(client, TimeSpan.FromSeconds(30));
            Aoe4LastGame? seen = null;
            watcher.MatchStarted += (_, e) => seen = e.Game;

            watcher.Configure(true, 42, "Player", false);
            await watcher.PollOnceAsync();

            Assert.NotNull(seen);
            Assert.Equal(7L, seen.GameId);
            Assert.Equal(Aoe4WatchState.InGame, watcher.Status.State);
        }

        [Fact]
        public async Task Ongoing_then_ended_raises_MatchEnded()
        {
            var client = new FakeAoe4WorldClient { NextGame = Game(3, true) };
            using var watcher = new Aoe4MatchWatcher(client, TimeSpan.FromSeconds(30));
            var ended = 0;
            watcher.MatchEnded += (_, __) => ended++;

            watcher.Configure(true, 42, "Player", false);
            await watcher.PollOnceAsync();

            client.NextGame = Game(3, false);
            await watcher.PollOnceAsync();

            Assert.Equal(1, ended);
            Assert.Equal(Aoe4WatchState.Watching, watcher.Status.State);
            Assert.False(watcher.Status.Ongoing);
        }

        [Fact]
        public async Task Game_id_change_while_ongoing_raises_MatchStarted_again()
        {
            var client = new FakeAoe4WorldClient { NextGame = Game(10, true) };
            using var watcher = new Aoe4MatchWatcher(client, TimeSpan.FromSeconds(30));
            var startedIds = new List<long>();
            watcher.MatchStarted += (_, e) => startedIds.Add(e.Game.GameId);

            watcher.Configure(true, 42, "Player", false);
            await watcher.PollOnceAsync();

            client.NextGame = Game(11, true);
            await watcher.PollOnceAsync();

            Assert.Equal(new[] { 10L, 11L }, startedIds);
        }

        [Fact]
        public async Task Custom_game_is_ignored_when_include_custom_is_off()
        {
            var client = new FakeAoe4WorldClient { NextGame = Game(1, false) };
            using var watcher = new Aoe4MatchWatcher(client, TimeSpan.FromSeconds(30));
            var started = 0;
            watcher.MatchStarted += (_, __) => started++;

            watcher.Configure(true, 42, "Player", false);
            await watcher.PollOnceAsync();

            client.NextGame = Game(2, true, "custom");
            await watcher.PollOnceAsync();

            Assert.Equal(0, started);
            Assert.False(client.LastIncludeCustom);
            Assert.Equal(Aoe4WatchState.Watching, watcher.Status.State);
            Assert.Contains("Custom game ignored", watcher.Status.Message);
        }

        [Fact]
        public async Task Custom_game_starts_timer_when_include_custom_is_on()
        {
            var client = new FakeAoe4WorldClient { NextGame = Game(5, true, "custom") };
            using var watcher = new Aoe4MatchWatcher(client, TimeSpan.FromSeconds(30));
            var started = 0;
            watcher.MatchStarted += (_, __) => started++;

            watcher.Configure(true, 42, "Player", true);
            await watcher.PollOnceAsync();

            Assert.Equal(1, started);
            Assert.True(client.LastIncludeCustom);
            Assert.Equal(Aoe4WatchState.InGame, watcher.Status.State);
        }

        [Fact]
        public async Task Transient_error_does_not_stop_or_start_and_keeps_last_state()
        {
            var client = new FakeAoe4WorldClient { NextGame = Game(8, true) };
            using var watcher = new Aoe4MatchWatcher(client, TimeSpan.FromSeconds(30));
            var started = 0;
            var ended = 0;
            watcher.MatchStarted += (_, __) => started++;
            watcher.MatchEnded += (_, __) => ended++;

            watcher.Configure(true, 42, "Player", false);
            await watcher.PollOnceAsync();
            Assert.Equal(1, started);

            client.NextError = new Aoe4ApiException("timeout", 0, true);
            await watcher.PollOnceAsync();

            Assert.Equal(1, started);
            Assert.Equal(0, ended);
            Assert.Equal(Aoe4WatchState.Error, watcher.Status.State);
            Assert.True(watcher.Status.Ongoing);

            client.NextError = null;
            client.NextGame = Game(8, true);
            await watcher.PollOnceAsync();
            Assert.Equal(1, started);
            Assert.Equal(Aoe4WatchState.InGame, watcher.Status.State);
        }

        [Fact]
        public async Task Missing_profile_reports_error_without_match_events()
        {
            var client = new FakeAoe4WorldClient
            {
                NextError = new Aoe4ApiException("Player not found", 404, false)
            };
            using var watcher = new Aoe4MatchWatcher(client, TimeSpan.FromSeconds(30));
            var started = 0;
            watcher.MatchStarted += (_, __) => started++;

            watcher.Configure(true, 99, "Ghost", false);
            await watcher.PollOnceAsync();

            Assert.Equal(0, started);
            Assert.Equal(Aoe4WatchState.Error, watcher.Status.State);
            Assert.Contains("Player not found", watcher.Status.Message);
        }

        [Fact]
        public async Task Manual_stop_is_not_undone_until_the_match_ends_and_a_new_one_starts()
        {
            var client = new FakeAoe4WorldClient { NextGame = Game(20, true) };
            using var watcher = new Aoe4MatchWatcher(client, TimeSpan.FromSeconds(30));
            var started = 0;
            var ended = 0;
            watcher.MatchStarted += (_, __) => started++;
            watcher.MatchEnded += (_, __) => ended++;

            watcher.Configure(true, 42, "Player", false);
            await watcher.PollOnceAsync();
            Assert.Equal(1, started);

            watcher.NotifyManualControl();
            client.NextGame = Game(20, true);
            await watcher.PollOnceAsync();
            Assert.Equal(1, started);

            client.NextGame = Game(20, false);
            await watcher.PollOnceAsync();
            Assert.Equal(0, ended);

            client.NextGame = Game(21, true);
            await watcher.PollOnceAsync();
            Assert.Equal(2, started);
        }

        [Fact]
        public async Task Disabled_or_missing_profile_does_not_poll()
        {
            var client = new FakeAoe4WorldClient { NextGame = Game(1, true) };
            using var watcher = new Aoe4MatchWatcher(client, TimeSpan.FromSeconds(30));

            watcher.Configure(false, 42, "Player", false);
            await watcher.PollOnceAsync();
            Assert.Equal(0, client.LastGameCalls);
            Assert.Equal(Aoe4WatchState.Disabled, watcher.Status.State);

            watcher.Configure(true, 0, "", false);
            await watcher.PollOnceAsync();
            Assert.Equal(0, client.LastGameCalls);
            Assert.Equal(Aoe4WatchState.NeedsProfile, watcher.Status.State);
        }

        [Fact]
        public async Task Repeated_identical_errors_do_not_need_to_change_status_spam()
        {
            var client = new FakeAoe4WorldClient
            {
                NextError = new Aoe4ApiException("timeout", 0, true)
            };
            using var watcher = new Aoe4MatchWatcher(client, TimeSpan.FromSeconds(30));
            var changes = 0;
            watcher.StatusChanged += (_, __) => changes++;

            watcher.Configure(true, 42, "Player", false);
            var afterConfigure = changes;
            await watcher.PollOnceAsync();
            var afterFirstError = changes;
            await watcher.PollOnceAsync();

            Assert.True(afterFirstError > afterConfigure);
            Assert.Equal(afterFirstError, changes);
        }
    }
}
