using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using IntervalTimer.Core;

namespace IntervalTimer.Core.Tests
{
    internal sealed class FakeAoe4WorldClient : IAoe4WorldClient
    {
        public Aoe4LastGame? NextGame { get; set; }
        public Aoe4ApiException? NextError { get; set; }
        public Aoe4PlayerIdentity? Player { get; set; }
        public List<Aoe4PlayerIdentity> SearchResults { get; set; } = new List<Aoe4PlayerIdentity>();
        public int LastGameCalls { get; private set; }
        public bool LastIncludeCustom { get; private set; }
        public long LastProfileId { get; private set; }

        public Task<Aoe4PlayerIdentity> GetPlayerAsync(long profileId)
        {
            if (NextError != null) throw NextError;
            if (Player == null || Player.ProfileId != profileId)
                throw new Aoe4ApiException("Player not found", 404, false);
            return Task.FromResult(Player);
        }

        public Task<IList<Aoe4PlayerIdentity>> SearchPlayersAsync(string query)
        {
            if (NextError != null) throw NextError;
            return Task.FromResult((IList<Aoe4PlayerIdentity>)SearchResults);
        }

        public Task<Aoe4LastGame> GetLastGameAsync(long profileId, bool includeCustom)
        {
            LastGameCalls++;
            LastProfileId = profileId;
            LastIncludeCustom = includeCustom;
            if (NextError != null) throw NextError;
            if (NextGame == null) throw new Aoe4ApiException("Player not found", 404, false);
            return Task.FromResult(NextGame);
        }
    }
}
