namespace IntervalTimer.Core.BuildOrders
{
    /// <summary>Local cache of fetched overlay JSON, keyed by aoe4guides build ID.</summary>
    public interface IBuildOrderCache
    {
        bool TryGet(string buildId, out string json);
        void Set(string buildId, string json);
    }
}
