using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IntervalTimer.Core;

namespace IntervalTimerWidget
{
    /// <summary>
    /// Process-wide timer, audio, and AoE4 watcher. The compact timer widget and the Settings
    /// widget are separate Game Bar windows in the same UWP process, so they share this instance
    /// and setting changes apply live.
    /// </summary>
    internal sealed class WidgetRuntime
    {
        public const string RunningKey = "IsRunning";
        public const string NextFireKey = "NextFireUtcTicks";

        private static readonly object Gate = new object();
        private static WidgetRuntime _current;

        public static WidgetRuntime Current
        {
            get
            {
                lock (Gate)
                {
                    if (_current == null) _current = new WidgetRuntime();
                    return _current;
                }
            }
        }

        private readonly AppDataSettingsStore _store = new AppDataSettingsStore();
        private readonly IntervalTimerEngine _engine = new IntervalTimerEngine();
        private readonly UwpSoundPlayer _sound = new UwpSoundPlayer();
        private readonly CustomSoundStore _customSounds = new CustomSoundStore();
        private readonly WindowsSpeechProvider _speechProvider = new WindowsSpeechProvider();
        private readonly AlertPlayer _alert;
        private readonly Aoe4WorldClient _aoe4Client = new Aoe4WorldClient();
        private readonly Aoe4MatchWatcher _watcher;

        private TimerSettings _settings = new TimerSettings();
        private IReadOnlyList<SoundInfo> _availableSounds = new SoundInfo[0];
        private IReadOnlyList<SoundInfo> _customSoundList = new SoundInfo[0];
        private bool _initialized;
        private int _announceCount;

        private WidgetRuntime()
        {
            _alert = new AlertPlayer(_sound, _speechProvider);
            _watcher = new Aoe4MatchWatcher(_aoe4Client);
            _watcher.MatchStarted += OnMatchStarted;
            _watcher.MatchEnded += OnMatchEnded;
            _watcher.StatusChanged += (s, e) => Raise(Aoe4StatusChanged);

            _engine.Tick += (s, e) => RaiseTick(e);
            _engine.Elapsed += OnElapsed;
        }

        public event EventHandler SettingsChanged;
        public event EventHandler Aoe4StatusChanged;
        public event EventHandler<IntervalTickEventArgs> Tick;

        public AppDataSettingsStore Store { get { return _store; } }
        public IntervalTimerEngine Engine { get { return _engine; } }
        public TimerSettings Settings { get { return _settings; } }
        public CustomSoundStore CustomSounds { get { return _customSounds; } }
        public WindowsSpeechProvider SpeechProvider { get { return _speechProvider; } }
        public Aoe4MatchWatcher Watcher { get { return _watcher; } }
        public IReadOnlyList<SoundInfo> AvailableSounds { get { return _availableSounds; } }
        public IReadOnlyList<SoundInfo> CustomSoundList { get { return _customSoundList; } }
        public int AnnounceCount { get { return _announceCount; } }

        public void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            _settings = TimerSettings.Load(_store);
            _engine.IntervalSeconds = _settings.IntervalSeconds;
            RestoreRunState();
            ApplyAoe4Watcher();
            var ignored = RefreshSoundsAsync();
        }

        public void ReloadSettingsFromStore()
        {
            _settings = TimerSettings.Load(_store);
            _engine.IntervalSeconds = _settings.IntervalSeconds;
            ApplyAoe4Watcher();
            Raise(SettingsChanged);
        }

        public void SaveSettings()
        {
            _settings.Normalize();
            _settings.Save(_store);
            _engine.IntervalSeconds = _settings.IntervalSeconds;
            ApplyAoe4Watcher();
            PersistRunState();
            Raise(SettingsChanged);
        }

        public void ApplyInterval(int seconds)
        {
            seconds = Math.Max(1, Math.Min(seconds, (int)IntervalTimerEngine.MaxInterval.TotalSeconds));
            _settings.IntervalSeconds = seconds;
            _engine.IntervalSeconds = seconds;
            SaveSettings();
        }

        public void ToggleTimerFromUser()
        {
            _watcher.NotifyManualControl();
            if (!_engine.IsRunning) _announceCount = 0;
            _engine.Toggle();
            PersistRunState();
        }

        public void PersistRunState()
        {
            _store.Set(RunningKey, _engine.IsRunning);
            _store.Set(NextFireKey, _engine.NextFireUtc.Ticks);
        }

        public async Task RefreshSoundsAsync()
        {
            IReadOnlyList<SoundInfo> custom;
            try { custom = await _customSounds.ListAsync(_settings.SoundKey); }
            catch { custom = new SoundInfo[0]; }

            _customSoundList = custom;
            var imported = custom.Where(s => s.IsCustom).Take(1);
            _availableSounds = SoundCatalog.All.Concat(imported).ToList();
            Raise(SettingsChanged);
        }

        public SoundInfo ResolveSelectedSound()
        {
            return SoundCatalog.Resolve(_settings.SoundKey, _customSoundList);
        }

        public void PlayTestSound()
        {
            _sound.Play(ResolveSelectedSound(), _settings.Volume);
        }

        public async Task PlayTestAnnouncementAsync()
        {
            var context = new AnnouncementContext(_engine.Interval, Math.Max(_announceCount, 1), DateTime.Now);
            await _alert.PlayAsync(_settings, context);
        }

        public async Task<Aoe4PlayerIdentity> ResolvePlayerAsync(string query)
        {
            var player = await Aoe4PlayerResolver.ResolveAsync(_aoe4Client, query);
            _settings.Aoe4PlayerQuery = query == null ? string.Empty : query.Trim();
            _settings.Aoe4ProfileId = player.ProfileId;
            _settings.Aoe4PlayerName = player.Name;
            SaveSettings();
            await _watcher.PollOnceAsync();
            return player;
        }

        private void RestoreRunState()
        {
            object runningObj, nextObj;
            var wasRunning = _store.TryGet(RunningKey, out runningObj) && runningObj is bool && (bool)runningObj;
            if (wasRunning && _store.TryGet(NextFireKey, out nextObj))
            {
                try
                {
                    var next = new DateTime(Convert.ToInt64(nextObj), DateTimeKind.Utc);
                    if (next > DateTime.UtcNow)
                        _engine.ResumeAt(next);
                    else
                        _engine.Start();
                }
                catch { _engine.Start(); }
            }
            else if (_settings.AutoStart)
            {
                _engine.Start();
            }
        }

        private void ApplyAoe4Watcher()
        {
            _watcher.Configure(
                _settings.Aoe4AutoStart,
                _settings.Aoe4ProfileId,
                string.IsNullOrEmpty(_settings.Aoe4PlayerName) ? _settings.Aoe4PlayerQuery : _settings.Aoe4PlayerName,
                _settings.Aoe4IncludeCustomGames);
            if (_settings.Aoe4AutoStart && _settings.Aoe4ProfileId > 0)
            {
                var ignored = _watcher.PollOnceAsync();
            }
        }

        private void OnMatchStarted(object sender, Aoe4MatchEventArgs e)
        {
            if (!_engine.IsRunning)
            {
                _announceCount = 0;
                _engine.Start();
                PersistRunState();
            }
        }

        private void OnMatchEnded(object sender, Aoe4MatchEventArgs e)
        {
            if (_engine.IsRunning)
            {
                _engine.Stop();
                PersistRunState();
            }
        }

        private async void OnElapsed(object sender, IntervalElapsedEventArgs e)
        {
            _announceCount++;
            var context = new AnnouncementContext(_engine.Interval, _announceCount, DateTime.Now);
            try { await _alert.PlayAsync(_settings, context); }
            catch { /* playback is best-effort */ }
            PersistRunState();
        }

        private void RaiseTick(IntervalTickEventArgs e)
        {
            var handler = Tick;
            if (handler != null) handler(this, e);
        }

        private static void Raise(EventHandler handler)
        {
            if (handler != null) handler(Current, EventArgs.Empty);
        }
    }
}
