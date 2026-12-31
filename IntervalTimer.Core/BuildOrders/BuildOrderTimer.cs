using System;
using System.Collections.Generic;
using System.Timers;

namespace IntervalTimer.Core.BuildOrders
{
    /// <summary>
    /// AoE4 build-order clock matching RTS Overlay: each step's time is when the step ENDS.
    /// The current group is the earliest set of steps whose time is &gt;= now. Timer mode is
    /// used only when every step has a parseable, non-decreasing time; otherwise Manual.
    /// Events fire on a thread-pool thread.
    /// </summary>
    public sealed class BuildOrderTimer : IDisposable
    {
        private const double PollMilliseconds = 250;

        private readonly object _gate = new object();
        private readonly IBuildOrderClock _clock;
        private readonly Timer _ticker;

        private BuildOrder _build;
        private bool _timerMode;
        private bool _running;
        private bool _paused;
        private DateTime _startedUtc;
        private int _pausedElapsedSeconds;
        private int _clockOffsetSeconds;
        private int _manualIndex;

        public BuildOrderTimer()
            : this(new SystemBuildOrderClock())
        {
        }

        public BuildOrderTimer(IBuildOrderClock clock)
        {
            _clock = clock ?? new SystemBuildOrderClock();
            _ticker = new Timer(PollMilliseconds) { AutoReset = true };
            _ticker.Elapsed += OnPoll;
        }

        public event EventHandler Tick;

        public BuildOrder Build
        {
            get { lock (_gate) return _build; }
        }

        public bool TimerMode
        {
            get { lock (_gate) return _timerMode; }
        }

        public bool IsRunning
        {
            get { lock (_gate) return _running; }
        }

        /// <summary>
        /// Seconds added to elapsed time so the clock can later be aligned with an AoE4 World
        /// match start that happened before the user pressed Start.
        /// </summary>
        public int ClockOffsetSeconds
        {
            get { lock (_gate) return _clockOffsetSeconds; }
            set
            {
                lock (_gate) _clockOffsetSeconds = value < 0 ? 0 : value;
            }
        }

        public void Load(BuildOrder build)
        {
            lock (_gate)
            {
                _build = build;
                _timerMode = IsTimerCompatible(build);
                ResetUnlocked();
            }
            RaiseTick();
        }

        public void Start()
        {
            lock (_gate)
            {
                if (_build == null || _build.Steps == null || _build.Steps.Count == 0) return;
                if (_running) return;
                if (_paused)
                {
                    ResumeUnlocked();
                }
                else
                {
                    _startedUtc = _clock.UtcNow;
                    _running = true;
                    _paused = false;
                    _ticker.Start();
                }
            }
            RaiseTick();
        }

        public void Pause()
        {
            lock (_gate)
            {
                if (!_running) return;
                _pausedElapsedSeconds = ElapsedUnlocked();
                _running = false;
                _paused = true;
                _ticker.Stop();
            }
            RaiseTick();
        }

        public void Resume()
        {
            lock (_gate) ResumeUnlocked();
            RaiseTick();
        }

        public void ToggleStartPause()
        {
            bool running;
            lock (_gate) running = _running;
            if (running) Pause();
            else Start();
        }

        public void Reset()
        {
            lock (_gate) ResetUnlocked();
            RaiseTick();
        }

        public bool Next()
        {
            var changed = false;
            lock (_gate)
            {
                if (_timerMode || _build == null || _build.Steps.Count == 0) return false;
                if (_manualIndex < _build.Steps.Count - 1)
                {
                    _manualIndex++;
                    changed = true;
                }
            }
            if (changed) RaiseTick();
            return changed;
        }

        public bool Previous()
        {
            var changed = false;
            lock (_gate)
            {
                if (_timerMode || _build == null || _build.Steps.Count == 0) return false;
                if (_manualIndex > 0)
                {
                    _manualIndex--;
                    changed = true;
                }
            }
            if (changed) RaiseTick();
            return changed;
        }

        public BuildOrderSnapshot Snapshot()
        {
            lock (_gate) return SnapshotUnlocked();
        }

        /// <summary>Group lookup at an arbitrary elapsed time, used by narration lead time.</summary>
        public IList<int> GroupAtElapsed(int elapsedSeconds)
        {
            lock (_gate)
            {
                if (_build == null) return new List<int>();
                if (_timerMode) return FindTimerGroupUnlocked(elapsedSeconds);
                var list = new List<int>();
                if (_manualIndex >= 0 && _manualIndex < _build.Steps.Count) list.Add(_manualIndex);
                return list;
            }
        }

        public static bool IsTimerCompatible(BuildOrder build)
        {
            if (build == null || build.Steps == null || build.Steps.Count == 0) return false;
            var last = -1;
            for (var i = 0; i < build.Steps.Count; i++)
            {
                var seconds = build.Steps[i].TimeSeconds;
                if (seconds < 0) return false;
                if (seconds < last) return false;
                last = seconds;
            }
            return true;
        }

        public void Dispose()
        {
            _ticker.Stop();
            _ticker.Dispose();
        }

        private void ResumeUnlocked()
        {
            if (_build == null || _running) return;
            var elapsed = _paused ? _pausedElapsedSeconds : 0;
            var offset = _clockOffsetSeconds;
            var adjusted = elapsed - offset;
            if (adjusted < 0) adjusted = 0;
            _startedUtc = _clock.UtcNow.AddSeconds(-adjusted);
            _running = true;
            _paused = false;
            _ticker.Start();
        }

        private void ResetUnlocked()
        {
            _running = false;
            _paused = false;
            _pausedElapsedSeconds = 0;
            _manualIndex = 0;
            _startedUtc = _clock.UtcNow;
            _ticker.Stop();
        }

        private int ElapsedUnlocked()
        {
            if (_build == null) return 0;
            if (_running)
            {
                var seconds = (int)Math.Floor((_clock.UtcNow - _startedUtc).TotalSeconds) + _clockOffsetSeconds;
                return seconds < 0 ? 0 : seconds;
            }
            if (_paused) return _pausedElapsedSeconds;
            return _clockOffsetSeconds;
        }

        private BuildOrderSnapshot SnapshotUnlocked()
        {
            var snap = new BuildOrderSnapshot();
            if (_build == null || _build.Steps == null || _build.Steps.Count == 0) return snap;

            snap.HasBuild = true;
            snap.TimerMode = _timerMode;
            snap.IsRunning = _running;
            snap.IsPaused = _paused;
            snap.ElapsedSeconds = ElapsedUnlocked();

            IList<int> group;
            if (_timerMode)
            {
                group = FindTimerGroupUnlocked(snap.ElapsedSeconds);
            }
            else
            {
                if (_manualIndex < 0) _manualIndex = 0;
                if (_manualIndex >= _build.Steps.Count) _manualIndex = _build.Steps.Count - 1;
                group = new List<int> { _manualIndex };
            }

            snap.CurrentGroupIndices = group;
            snap.CurrentStepIndex = group.Count > 0 ? group[0] : 0;
            snap.CurrentStep = _build.Steps[snap.CurrentStepIndex];

            var nextIndex = group.Count > 0 ? group[group.Count - 1] + 1 : snap.CurrentStepIndex + 1;
            if (nextIndex >= 0 && nextIndex < _build.Steps.Count)
            {
                snap.NextStepIndex = nextIndex;
                snap.NextStep = _build.Steps[nextIndex];
            }
            return snap;
        }

        private IList<int> FindTimerGroupUnlocked(int elapsedSeconds)
        {
            var steps = _build.Steps;
            var selectedTime = -1;
            var found = false;
            for (var i = 0; i < steps.Count; i++)
            {
                var t = steps[i].TimeSeconds;
                if (t >= elapsedSeconds)
                {
                    selectedTime = t;
                    found = true;
                    break;
                }
            }

            var group = new List<int>();
            if (!found)
            {
                // After the last timestamp, the last step (and any others sharing that time) stay current.
                var lastTime = steps[steps.Count - 1].TimeSeconds;
                for (var i = 0; i < steps.Count; i++)
                {
                    if (steps[i].TimeSeconds == lastTime) group.Add(i);
                }
                return group;
            }

            for (var i = 0; i < steps.Count; i++)
            {
                if (steps[i].TimeSeconds == selectedTime) group.Add(i);
            }
            return group;
        }

        private void OnPoll(object sender, ElapsedEventArgs e)
        {
            RaiseTick();
        }

        private void RaiseTick()
        {
            var handler = Tick;
            if (handler != null) handler(this, EventArgs.Empty);
        }
    }
}
