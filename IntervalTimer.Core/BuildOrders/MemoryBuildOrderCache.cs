using System;
using System.Collections.Generic;

namespace IntervalTimer.Core.BuildOrders
{
    /// <summary>In-memory cache used by tests and as a fallback.</summary>
    public sealed class MemoryBuildOrderCache : IBuildOrderCache
    {
        private readonly Dictionary<string, string> _map =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public bool TryGet(string buildId, out string json)
        {
            json = null;
            if (string.IsNullOrEmpty(buildId)) return false;
            return _map.TryGetValue(buildId, out json);
        }

        public void Set(string buildId, string json)
        {
            if (string.IsNullOrEmpty(buildId) || json == null) return;
            _map[buildId] = json;
        }
    }
}
