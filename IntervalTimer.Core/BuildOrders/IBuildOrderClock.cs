using System;

namespace IntervalTimer.Core.BuildOrders
{
    /// <summary>Clock seam so timer tests can freeze time.</summary>
    public interface IBuildOrderClock
    {
        DateTime UtcNow { get; }
    }

    /// <summary>Wall-clock implementation.</summary>
    public sealed class SystemBuildOrderClock : IBuildOrderClock
    {
        public DateTime UtcNow { get { return DateTime.UtcNow; } }
    }
}
