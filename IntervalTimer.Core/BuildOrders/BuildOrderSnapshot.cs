using System.Collections.Generic;

namespace IntervalTimer.Core.BuildOrders
{
    /// <summary>Immutable view of the timer/session for the UI and narrator.</summary>
    public sealed class BuildOrderSnapshot
    {
        public bool HasBuild { get; set; }
        public bool TimerMode { get; set; }
        public bool IsRunning { get; set; }
        public bool IsPaused { get; set; }
        public int ElapsedSeconds { get; set; }
        public int CurrentStepIndex { get; set; }
        public IList<int> CurrentGroupIndices { get; set; }
        public int NextStepIndex { get; set; }
        public BuildOrderStep CurrentStep { get; set; }
        public BuildOrderStep NextStep { get; set; }
        public string ModeLabel { get { return TimerMode ? "Timer" : "Manual"; } }

        public BuildOrderSnapshot()
        {
            CurrentGroupIndices = new List<int>();
            CurrentStepIndex = -1;
            NextStepIndex = -1;
        }
    }
}
