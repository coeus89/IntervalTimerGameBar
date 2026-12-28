using System.Collections.Generic;
using System.Threading.Tasks;

namespace IntervalTimer.Core
{
    /// <summary>AoE4 World HTTP API used by the match watcher. Tests substitute a fake.</summary>
    public interface IAoe4WorldClient
    {
        Task<Aoe4PlayerIdentity> GetPlayerAsync(long profileId);
        Task<IList<Aoe4PlayerIdentity>> SearchPlayersAsync(string query);
        Task<Aoe4LastGame> GetLastGameAsync(long profileId, bool includeCustom);
    }
}
