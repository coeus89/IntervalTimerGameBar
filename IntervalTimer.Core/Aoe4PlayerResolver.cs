using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;

namespace IntervalTimer.Core
{
    /// <summary>
    /// Turns a user-entered player name or numeric Profile ID into an AoE4 World identity.
    /// Numeric input is treated as a Profile ID; otherwise the name is searched.
    /// </summary>
    public static class Aoe4PlayerResolver
    {
        public const int MinSearchLength = 3;

        public static bool TryParseProfileId(string input, out long profileId)
        {
            profileId = 0;
            if (string.IsNullOrWhiteSpace(input)) return false;
            var trimmed = input.Trim();
            if (trimmed.Length == 0) return false;
            for (var i = 0; i < trimmed.Length; i++)
            {
                if (trimmed[i] < '0' || trimmed[i] > '9') return false;
            }
            return long.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out profileId)
                && profileId > 0;
        }

        public static async Task<Aoe4PlayerIdentity> ResolveAsync(IAoe4WorldClient client, string query)
        {
            if (client == null) throw new ArgumentNullException("client");
            if (string.IsNullOrWhiteSpace(query))
                throw new Aoe4ApiException("Enter an AoE4 player name or Profile ID.", 0, false);

            var trimmed = query.Trim();
            long profileId;
            if (TryParseProfileId(trimmed, out profileId))
                return await client.GetPlayerAsync(profileId).ConfigureAwait(false);

            if (trimmed.Length < MinSearchLength)
                throw new Aoe4ApiException("Player names must be at least 3 characters, or enter a numeric Profile ID.", 0, false);

            var results = await client.SearchPlayersAsync(trimmed).ConfigureAwait(false);
            var match = PickBestMatch(results, trimmed);
            if (match == null)
                throw new Aoe4ApiException("No AoE4 World player matched \"" + trimmed + "\".", 404, false);
            return match;
        }

        public static Aoe4PlayerIdentity PickBestMatch(IList<Aoe4PlayerIdentity> results, string query)
        {
            if (results == null || results.Count == 0) return null;
            if (!string.IsNullOrEmpty(query))
            {
                for (var i = 0; i < results.Count; i++)
                {
                    var player = results[i];
                    if (player != null && string.Equals(player.Name, query, StringComparison.OrdinalIgnoreCase))
                        return player;
                }
            }
            return results[0];
        }
    }
}
