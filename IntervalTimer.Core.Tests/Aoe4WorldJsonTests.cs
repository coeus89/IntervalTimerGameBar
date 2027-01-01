using System;
using IntervalTimer.Core;
using Xunit;

namespace IntervalTimer.Core.Tests
{
    public class Aoe4WorldJsonTests
    {
        [Fact]
        public void ParseLastGame_reads_ongoing_match_fields()
        {
            const string json = @"{
                ""game_id"": 267204955,
                ""ongoing"": true,
                ""kind"": ""rm_1v1"",
                ""leaderboard"": ""rm_solo"",
                ""map"": ""Dry Arabia"",
                ""teams"": [[{""player"":{""name"":""x""}}]],
                ""just_finished"": false
            }";

            var game = Aoe4WorldJson.ParseLastGame(json);

            Assert.Equal(267204955L, game.GameId);
            Assert.True(game.Ongoing);
            Assert.Equal("rm_1v1", game.Kind);
            Assert.Equal("rm_solo", game.Leaderboard);
            Assert.Equal("Dry Arabia", game.Map);
            Assert.False(game.IsCustom);
        }

        [Fact]
        public void ParseLastGame_treats_missing_ongoing_as_false()
        {
            var game = Aoe4WorldJson.ParseLastGame(@"{""game_id"": 11, ""kind"": ""qm_1v1""}");
            Assert.False(game.Ongoing);
            Assert.Equal(11L, game.GameId);
        }

        [Fact]
        public void ParseLastGame_detects_custom_kind()
        {
            var game = Aoe4WorldJson.ParseLastGame(
                @"{""game_id"": 9, ""ongoing"": true, ""kind"": ""custom"", ""leaderboard"": ""custom""}");
            Assert.True(game.IsCustom);
            Assert.True(game.Ongoing);
        }

        [Fact]
        public void ParseLastGame_rejects_missing_game_id()
        {
            Assert.Throws<FormatException>(() => Aoe4WorldJson.ParseLastGame(@"{""ongoing"": true}"));
        }

        [Fact]
        public void ParseLastGame_rejects_invalid_json()
        {
            Assert.Throws<FormatException>(() => Aoe4WorldJson.ParseLastGame("not-json"));
        }

        [Fact]
        public void ParsePlayerSearch_reads_nested_players_and_skips_junk()
        {
            const string json = @"{
                ""total_count"": 2,
                ""players"": [
                    { ""name"": ""beastyqt"", ""profile_id"": 10878926, ""leaderboards"": { ""rm_solo"": { ""rating"": 1 } } },
                    { ""name"": ""no-id"" },
                    { ""name"": ""Beastyqt but worse"", ""profile_id"": 2871249 }
                ]
            }";

            var players = Aoe4WorldJson.ParsePlayerSearch(json);

            Assert.Equal(2, players.Count);
            Assert.Equal("beastyqt", players[0].Name);
            Assert.Equal(10878926L, players[0].ProfileId);
            Assert.Equal(2871249L, players[1].ProfileId);
        }

        [Fact]
        public void ParsePlayer_reads_profile()
        {
            var player = Aoe4WorldJson.ParsePlayer(@"{""name"":""Marinelord"",""profile_id"":6943917,""country"":""nl""}");
            Assert.Equal("Marinelord", player.Name);
            Assert.Equal(6943917L, player.ProfileId);
        }

        [Fact]
        public void ParseErrorMessage_reads_api_error()
        {
            Assert.Equal("Player not found", Aoe4WorldJson.ParseErrorMessage(@"{""error"":""Player not found""}"));
            Assert.Null(Aoe4WorldJson.ParseErrorMessage("oops"));
        }

        [Fact]
        public void JsonLite_parses_unicode_and_escapes()
        {
            var obj = JsonLite.ParseObject(@"{""name"":""a\nb\u0041"",""n"":12,""ok"":true}");
            Assert.Equal("a\nbA", JsonLite.GetString(obj, "name"));
            long n;
            Assert.True(JsonLite.TryGetInt64(obj, "n", out n));
            Assert.Equal(12L, n);
            Assert.True(JsonLite.GetBoolean(obj, "ok", false));
        }
    }
}
