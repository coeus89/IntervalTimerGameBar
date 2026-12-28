using System;
using System.Threading;
using System.Threading.Tasks;

namespace IntervalTimer.Core
{
    /// <summary>
    /// Polls AoE4 World for a player's last game and raises start/stop when <c>ongoing</c>
    /// transitions. Manual timer control is respected until the next match-state transition
    /// so the watcher does not fight the user.
    /// </summary>
    // TODO: Look at watching AoE4's local directory (Documents\My Games\Age of Empires IV,
    // e.g. warnings.log / playback\temp.rec via a one-time FolderPicker + FutureAccessList
    // in UWP) so match start/end can be detected instantly and for non-online / offline
    // skirmish games too.
    public sealed class Aoe4MatchWatcher : IDisposable
    {
        /// <summary>Matches AoE4 World's official overlay poll cadence for <c>/games/last</c>.</summary>
        public static readonly TimeSpan DefaultPollInterval = TimeSpan.FromSeconds(15);

        private readonly IAoe4WorldClient _client;
        private readonly TimeSpan _pollInterval;
        private readonly object _gate = new object();

        private Timer _timer;
        private int _polling;
        private bool _disposed;
        private bool _enabled;
        private bool _includeCustom;
        private long _profileId;
        private string _playerName = string.Empty;

        private bool _hasSnapshot;
        private bool _lastEffectiveOngoing;
        private long _lastGameId;
        private bool _userOverride;
        private Aoe4WatchStatus _status;

        public Aoe4MatchWatcher(IAoe4WorldClient client)
            : this(client, DefaultPollInterval)
        {
        }

        public Aoe4MatchWatcher(IAoe4WorldClient client, TimeSpan pollInterval)
        {
            if (client == null) throw new ArgumentNullException("client");
            _client = client;
            _pollInterval = pollInterval < TimeSpan.FromSeconds(5) ? TimeSpan.FromSeconds(5) : pollInterval;
            _status = new Aoe4WatchStatus(Aoe4WatchState.Disabled, "AoE4 auto-start is off.", string.Empty, 0, 0, false);
        }

        /// <summary>Fires when a watched match becomes ongoing.</summary>
        public event EventHandler<Aoe4MatchEventArgs> MatchStarted;

        /// <summary>Fires when a watched match is no longer ongoing.</summary>
        public event EventHandler<Aoe4MatchEventArgs> MatchEnded;

        /// <summary>Fires whenever the live status text should refresh.</summary>
        public event EventHandler StatusChanged;

        public Aoe4WatchStatus Status
        {
            get { lock (_gate) { return _status; } }
        }

        public bool IsEnabled
        {
            get { lock (_gate) { return _enabled; } }
        }

        /// <summary>Interval between <c>/games/last</c> polls.</summary>
        public TimeSpan PollInterval
        {
            get { return _pollInterval; }
        }

        /// <summary>
        /// Apply enable/profile/custom-game settings. Restarts polling when watching is possible.
        /// </summary>
        public void Configure(bool enabled, long profileId, string playerName, bool includeCustom)
        {
            lock (_gate)
            {
                ThrowIfDisposed();
                var profileChanged = _profileId != profileId || _includeCustom != includeCustom || _enabled != enabled;
                _enabled = enabled;
                _profileId = profileId;
                _playerName = playerName ?? string.Empty;
                _includeCustom = includeCustom;
                if (profileChanged)
                {
                    _hasSnapshot = false;
                    _lastEffectiveOngoing = false;
                    _lastGameId = 0;
                    _userOverride = false;
                }
            }

            if (!enabled)
            {
                StopTimer();
                SetStatus(Aoe4WatchState.Disabled, "AoE4 auto-start is off.", 0, false);
                return;
            }

            if (profileId <= 0)
            {
                StopTimer();
                SetStatus(Aoe4WatchState.NeedsProfile, "Enter a player name or Profile ID, then verify.", 0, false);
                return;
            }

            SetStatus(Aoe4WatchState.Watching, WatchingMessage(), 0, false);
            StartTimer();
        }

        /// <summary>
        /// Call when the user presses Start/Stop so the next identical poll does not undo them.
        /// Auto control resumes on the next match-state transition.
        /// </summary>
        public void NotifyManualControl()
        {
            lock (_gate)
            {
                if (!_enabled) return;
                _userOverride = true;
            }
        }

        /// <summary>Run one poll immediately. Used by the timer and by unit tests.</summary>
        public async Task PollOnceAsync()
        {
            if (Interlocked.CompareExchange(ref _polling, 1, 0) != 0) return;
            try
            {
                long profileId;
                bool includeCustom;
                bool enabled;
                lock (_gate)
                {
                    if (_disposed) return;
                    enabled = _enabled;
                    profileId = _profileId;
                    includeCustom = _includeCustom;
                }

                if (!enabled || profileId <= 0) return;

                Aoe4LastGame game;
                try
                {
                    game = await _client.GetLastGameAsync(profileId, includeCustom).ConfigureAwait(false);
                }
                catch (Aoe4ApiException ex)
                {
                    var prefix = ex.IsNotFound ? "Player not found. " : "AoE4 World error. ";
                    SetStatus(Aoe4WatchState.Error, prefix + ex.Message, LastGameId(), LastOngoing());
                    return;
                }
                catch (Exception ex)
                {
                    SetStatus(Aoe4WatchState.Error, "AoE4 World error. " + ex.Message, LastGameId(), LastOngoing());
                    return;
                }

                ApplyGame(game, includeCustom);
            }
            finally
            {
                Interlocked.Exchange(ref _polling, 0);
            }
        }

        private void ApplyGame(Aoe4LastGame game, bool includeCustom)
        {
            if (game == null)
            {
                SetStatus(Aoe4WatchState.Error, "AoE4 World returned no last game.", LastGameId(), LastOngoing());
                return;
            }

            var customIgnored = game.IsCustom && !includeCustom;
            var effectiveOngoing = game.Ongoing && !customIgnored;

            bool raiseStart = false;
            bool raiseEnd = false;
            Aoe4LastGame eventGame = game;

            lock (_gate)
            {
                if (!_hasSnapshot)
                {
                    _hasSnapshot = true;
                    if (effectiveOngoing && !_userOverride) raiseStart = true;
                }
                else if (!_lastEffectiveOngoing && effectiveOngoing)
                {
                    if (_userOverride) _userOverride = false;
                    else raiseStart = true;
                }
                else if (_lastEffectiveOngoing && !effectiveOngoing)
                {
                    if (_userOverride) _userOverride = false;
                    else raiseEnd = true;
                }
                else if (_lastEffectiveOngoing && effectiveOngoing && game.GameId != _lastGameId)
                {
                    // Missed the idle gap between two matches: keep/ensure the timer is running.
                    if (_userOverride) _userOverride = false;
                    else raiseStart = true;
                }

                _lastEffectiveOngoing = effectiveOngoing;
                _lastGameId = game.GameId;
            }

            if (customIgnored && game.Ongoing)
            {
                SetStatus(Aoe4WatchState.Watching,
                    WatchingMessage() + " Custom game ignored.",
                    game.GameId, false);
            }
            else if (effectiveOngoing)
            {
                SetStatus(Aoe4WatchState.InGame, InGameMessage(game), game.GameId, true);
            }
            else
            {
                SetStatus(Aoe4WatchState.Watching, WatchingMessage(), game.GameId, false);
            }

            if (raiseStart) RaiseMatchStarted(eventGame);
            if (raiseEnd) RaiseMatchEnded(eventGame);
        }

        private string WatchingMessage()
        {
            var who = FormatPlayer();
            return string.IsNullOrEmpty(who) ? "Watching for a match." : "Watching " + who + ".";
        }

        private string InGameMessage(Aoe4LastGame game)
        {
            var who = FormatPlayer();
            var detail = string.IsNullOrEmpty(game.Kind) ? "match" : game.Kind;
            if (!string.IsNullOrEmpty(game.Map)) detail += " on " + game.Map;
            return (string.IsNullOrEmpty(who) ? "In game" : who + " is in game") + " (" + detail + ").";
        }

        private string FormatPlayer()
        {
            lock (_gate)
            {
                if (!string.IsNullOrEmpty(_playerName) && _profileId > 0)
                    return _playerName + " (" + _profileId + ")";
                if (_profileId > 0) return "profile " + _profileId;
                return _playerName;
            }
        }

        private long LastGameId()
        {
            lock (_gate) { return _lastGameId; }
        }

        private bool LastOngoing()
        {
            lock (_gate) { return _lastEffectiveOngoing; }
        }

        private void StartTimer()
        {
            lock (_gate)
            {
                ThrowIfDisposed();
                if (_timer == null)
                    _timer = new Timer(OnTimer, null, _pollInterval, _pollInterval);
                else
                    _timer.Change(_pollInterval, _pollInterval);
            }
        }

        private void StopTimer()
        {
            lock (_gate)
            {
                if (_timer != null) _timer.Change(Timeout.Infinite, Timeout.Infinite);
            }
        }

        private void OnTimer(object state)
        {
            var ignored = PollOnceAsync();
        }

        private void SetStatus(Aoe4WatchState state, string message, long gameId, bool ongoing)
        {
            Aoe4WatchStatus next;
            bool changed;
            lock (_gate)
            {
                next = new Aoe4WatchStatus(state, message, _playerName, _profileId, gameId, ongoing);
                changed = _status == null
                    || _status.State != next.State
                    || !string.Equals(_status.Message, next.Message, StringComparison.Ordinal)
                    || _status.GameId != next.GameId
                    || _status.Ongoing != next.Ongoing
                    || _status.ProfileId != next.ProfileId
                    || !string.Equals(_status.PlayerName, next.PlayerName, StringComparison.Ordinal);
                _status = next;
            }
            if (!changed) return;
            var handler = StatusChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private void RaiseMatchStarted(Aoe4LastGame game)
        {
            var handler = MatchStarted;
            if (handler != null) handler(this, new Aoe4MatchEventArgs(game));
        }

        private void RaiseMatchEnded(Aoe4LastGame game)
        {
            var handler = MatchEnded;
            if (handler != null) handler(this, new Aoe4MatchEventArgs(game));
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException("Aoe4MatchWatcher");
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
                if (_timer != null)
                {
                    _timer.Dispose();
                    _timer = null;
                }
            }
        }
    }
}
