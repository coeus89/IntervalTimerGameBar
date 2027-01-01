using System;
using System.Collections.Generic;

namespace IntervalTimer.Core.BuildOrders
{
    /// <summary>One narrator action produced by <see cref="NarrationPlanner"/>.</summary>
    public sealed class NarrationDecision
    {
        public bool Cancel { get; set; }
        public bool Speak { get; set; }
        public string Text { get; set; }
        public int GroupKey { get; set; }

        public static NarrationDecision None()
        {
            return new NarrationDecision { GroupKey = -1 };
        }

        public static NarrationDecision CancelOnly()
        {
            return new NarrationDecision { Cancel = true, GroupKey = -1 };
        }
    }

    /// <summary>
    /// Platform-independent narration planner. Tracks announced groups so redraws and
    /// pause/resume do not repeat them. Lead time looks up the group at now+lead without
    /// changing the displayed step.
    /// </summary>
    public sealed class NarrationPlanner
    {
        private readonly object _gate = new object();
        private readonly IconSpeech _speech;
        private readonly HashSet<int> _announced = new HashSet<int>();

        private BuildOrder _build;
        private bool _timerMode;
        private int _leadTimeSeconds;
        private int _lastManualIndex = -1;
        private int _lastDisplayedGroup = -1;

        public NarrationPlanner()
            : this(new IconSpeech())
        {
        }

        public NarrationPlanner(IconSpeech speech)
        {
            _speech = speech ?? new IconSpeech();
        }

        public int LeadTimeSeconds
        {
            get { lock (_gate) return _leadTimeSeconds; }
            set
            {
                lock (_gate)
                {
                    if (value < 0) value = 0;
                    if (value > 10) value = 10;
                    _leadTimeSeconds = value;
                }
            }
        }

        public void Load(BuildOrder build, bool timerMode)
        {
            lock (_gate)
            {
                _build = build;
                _timerMode = timerMode;
                ClearUnlocked();
            }
        }

        public NarrationDecision Reset()
        {
            lock (_gate)
            {
                ClearUnlocked();
                return NarrationDecision.CancelOnly();
            }
        }

        public NarrationDecision Evaluate(BuildOrderTimer timer)
        {
            if (timer == null) return NarrationDecision.None();
            var snap = timer.Snapshot();
            lock (_gate)
            {
                if (_build == null || !snap.HasBuild) return NarrationDecision.None();

                if (_timerMode)
                    return EvaluateTimerUnlocked(timer, snap);

                return EvaluateManualUnlocked(snap);
            }
        }

        public string UtteranceForGroup(IList<int> indices)
        {
            lock (_gate) return UtteranceForGroupUnlocked(indices);
        }

        private NarrationDecision EvaluateTimerUnlocked(BuildOrderTimer timer, BuildOrderSnapshot snap)
        {
            var displayedKey = GroupKey(snap.CurrentGroupIndices);
            if (_lastDisplayedGroup >= 0 && displayedKey >= 0 && displayedKey < _lastDisplayedGroup)
            {
                // Moved backward: groups that are now in the future may be spoken again.
                ClearFutureUnlocked(displayedKey);
            }
            _lastDisplayedGroup = displayedKey;

            if (!snap.IsRunning && !snap.IsPaused)
            {
                // Not started yet: stay silent until Start, unless we already announced via lead.
            }

            var lookupAt = snap.ElapsedSeconds + _leadTimeSeconds;
            var group = timer.GroupAtElapsed(lookupAt);
            var key = GroupKey(group);
            if (key < 0) return NarrationDecision.None();

            // Speak only while running so a paused redraw stays quiet. Pause/resume must not repeat.
            if (!snap.IsRunning) return NarrationDecision.None();

            if (_announced.Contains(key)) return NarrationDecision.None();

            // If several groups were skipped, mark them announced and speak only the latest.
            MarkSkippedUnlocked(key);

            var text = UtteranceForGroupUnlocked(group);
            _announced.Add(key);
            if (string.IsNullOrWhiteSpace(text)) return NarrationDecision.None();

            return new NarrationDecision
            {
                Speak = true,
                Cancel = true,
                Text = text,
                GroupKey = key
            };
        }

        private NarrationDecision EvaluateManualUnlocked(BuildOrderSnapshot snap)
        {
            var index = snap.CurrentStepIndex;
            if (index < 0) return NarrationDecision.None();

            if (_lastManualIndex < 0)
            {
                _lastManualIndex = index;
                // Announce the first step once the user starts interacting? User said:
                // "In manual mode, announce the destination step only if the index changed."
                // Loading/reset should not auto-speak until next/prev. Stay silent on first draw.
                return NarrationDecision.None();
            }

            if (index == _lastManualIndex) return NarrationDecision.None();

            if (index < _lastManualIndex)
                ClearFutureUnlocked(index);

            _lastManualIndex = index;
            var group = new List<int> { index };
            var text = UtteranceForGroupUnlocked(group);
            _announced.Add(index);
            if (string.IsNullOrWhiteSpace(text)) return NarrationDecision.None();
            return new NarrationDecision
            {
                Speak = true,
                Cancel = true,
                Text = text,
                GroupKey = index
            };
        }

        private void MarkSkippedUnlocked(int latestKey)
        {
            if (_build == null || _build.Steps == null) return;
            var seen = new HashSet<int>();
            for (var i = 0; i < _build.Steps.Count; i++)
            {
                var key = _timerMode ? FirstIndexOfTime(_build.Steps[i].TimeSeconds) : i;
                if (key < 0 || !seen.Add(key)) continue;
                if (key < latestKey) _announced.Add(key);
            }
        }

        private int FirstIndexOfTime(int timeSeconds)
        {
            if (_build == null) return -1;
            for (var i = 0; i < _build.Steps.Count; i++)
            {
                if (_build.Steps[i].TimeSeconds == timeSeconds) return i;
            }
            return -1;
        }

        private void ClearFutureUnlocked(int currentKey)
        {
            var remove = new List<int>();
            foreach (var key in _announced)
            {
                if (key > currentKey) remove.Add(key);
            }
            for (var i = 0; i < remove.Count; i++) _announced.Remove(remove[i]);
        }

        private string UtteranceForGroupUnlocked(IList<int> indices)
        {
            if (_build == null || indices == null || indices.Count == 0) return string.Empty;
            var notes = new List<string>();
            for (var i = 0; i < indices.Count; i++)
            {
                var index = indices[i];
                if (index < 0 || index >= _build.Steps.Count) continue;
                var step = _build.Steps[index];
                if (step.Notes == null) continue;
                for (var n = 0; n < step.Notes.Count; n++)
                {
                    if (!string.IsNullOrWhiteSpace(step.Notes[n])) notes.Add(step.Notes[n]);
                }
            }

            var spoken = _speech.NotesToSpeech(notes);
            if (!string.IsNullOrWhiteSpace(spoken)) return spoken;

            // Empty notes: fall back to non-negative resource counts of the last step in the group.
            var last = indices[indices.Count - 1];
            if (last >= 0 && last < _build.Steps.Count)
                return _speech.ResourceFallback(_build.Steps[last]);
            return string.Empty;
        }

        private static int GroupKey(IList<int> indices)
        {
            if (indices == null || indices.Count == 0) return -1;
            return indices[0];
        }

        private void ClearUnlocked()
        {
            _announced.Clear();
            _lastManualIndex = -1;
            _lastDisplayedGroup = -1;
        }
    }
}
