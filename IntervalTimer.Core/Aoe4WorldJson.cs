using System;
using System.Collections.Generic;

namespace IntervalTimer.Core
{
    /// <summary>Parses the AoE4 World JSON payloads the match watcher needs.</summary>
    public static class Aoe4WorldJson
    {
        public static Aoe4LastGame ParseLastGame(string json)
        {
            var obj = JsonLite.ParseObject(json);
            long gameId;
            if (!JsonLite.TryGetInt64(obj, "game_id", out gameId) || gameId <= 0)
                throw new FormatException("Last-game JSON is missing game_id.");

            var ongoing = JsonLite.GetBoolean(obj, "ongoing", false);
            var kind = JsonLite.GetString(obj, "kind");
            var leaderboard = JsonLite.GetString(obj, "leaderboard");
            var map = JsonLite.GetString(obj, "map");
            return new Aoe4LastGame(gameId, ongoing, kind, leaderboard, map);
        }

        public static Aoe4PlayerIdentity ParsePlayer(string json)
        {
            var obj = JsonLite.ParseObject(json);
            return ReadPlayer(obj);
        }

        public static List<Aoe4PlayerIdentity> ParsePlayerSearch(string json)
        {
            var obj = JsonLite.ParseObject(json);
            var players = JsonLite.GetArray(obj, "players");
            var list = new List<Aoe4PlayerIdentity>();
            if (players == null) return list;

            for (var i = 0; i < players.Count; i++)
            {
                var playerObj = JsonLite.AsObject(players[i]);
                if (playerObj == null) continue;
                try
                {
                    list.Add(ReadPlayer(playerObj));
                }
                catch (FormatException)
                {
                    // Skip a malformed row rather than failing the whole search.
                }
            }
            return list;
        }

        public static string ParseErrorMessage(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var obj = JsonLite.ParseObject(json);
                return JsonLite.GetString(obj, "error");
            }
            catch (FormatException)
            {
                return null;
            }
        }

        private static Aoe4PlayerIdentity ReadPlayer(Dictionary<string, object> obj)
        {
            long profileId;
            if (!JsonLite.TryGetInt64(obj, "profile_id", out profileId) || profileId <= 0)
                throw new FormatException("Player JSON is missing profile_id.");
            var name = JsonLite.GetString(obj, "name") ?? string.Empty;
            return new Aoe4PlayerIdentity(profileId, name);
        }
    }
}
