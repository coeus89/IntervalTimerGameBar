using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using IntervalTimer.Core.BuildOrders;
using Microsoft.Gaming.XboxGameBar;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace BuildOrderWidget
{
    public sealed partial class WidgetPage : Page
    {
        private const double WidgetWidth = 360;
        private const double MinWindowHeight = 180;
        private const double MaxWindowHeight = 640;

        private readonly AppDataSettingsStore _store = new AppDataSettingsStore();
        private readonly BuildOrderTimer _timer = new BuildOrderTimer();
        private readonly NarrationPlanner _planner = new NarrationPlanner();
        private readonly IconSpeech _icons = new IconSpeech();
        private readonly WidgetSpeechPlayer _speech = new WidgetSpeechPlayer();
        private readonly Aoe4GuidesClient _http = new Aoe4GuidesClient();
        private readonly FileBuildOrderCache _cache;

        private XboxGameBarWidget _widget;
        private BuildOrderSettings _settings = new BuildOrderSettings();
        private BuildOrder _build;
        private bool _loading = true;

        public WidgetPage()
        {
            this.InitializeComponent();
            this.Loaded += OnLoaded;
            this.Unloaded += OnUnloaded;

            _cache = new FileBuildOrderCache(
                Path.Combine(ApplicationData.Current.LocalFolder.Path, "BuildCache"));

            _timer.Tick += (s, e) => RunOnUi(RefreshFromTimer);
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _widget = e.Parameter as XboxGameBarWidget;
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
                _loading = true;
                _settings = BuildOrderSettings.Load(_store);
                BuildIdBox.Text = _settings.BuildIdOrUrl ?? string.Empty;
                NarratorCheck.IsChecked = _settings.NarratorEnabled;
                LeadTimeSlider.Value = _settings.LeadTimeSeconds;
                LeadTimeLabel.Text = "Lead time (" + _settings.LeadTimeSeconds + "s)";
                SpeechRateSlider.Value = _settings.SpeechRate * 100.0;
                VolumeSlider.Value = _settings.Volume * 100.0;
                OpacitySlider.Value = _settings.BackgroundOpacity * 100.0;
                _planner.LeadTimeSeconds = _settings.LeadTimeSeconds;

                VoiceBox.ItemsSource = _speech.Voices;
                VoiceBox.SelectedItem =
                    _speech.Voices.FirstOrDefault(v => v.Id == _settings.VoiceId)
                    ?? _speech.Voices.FirstOrDefault();

                _loading = false;
                ApplyBackground();
                SettingsPanel.Visibility = Visibility.Collapsed;
                ResizeToFitContent();

                if (!string.IsNullOrWhiteSpace(_settings.BuildIdOrUrl))
                    await LoadFromInputAsync(_settings.BuildIdOrUrl);
                else
                    RefreshFromTimer();
            }
            catch (Exception ex)
            {
                WidgetErrorLog.Write("loaded", ex);
                SetStatus("Could not start the widget. See widget-error.log.");
            }
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            try
            {
                SaveSettings();
                _timer.Dispose();
                _speech.Dispose();
                _http.Dispose();
            }
            catch (Exception ex)
            {
                WidgetErrorLog.Write("unloaded", ex);
            }
        }

        private void RefreshFromTimer()
        {
            try
            {
                var snap = _timer.Snapshot();
                TimerText.Text = BuildOrderTime.FormatElapsed(snap.ElapsedSeconds);
                ModeBadgeText.Text = snap.HasBuild ? snap.ModeLabel : "Manual";
                StartPauseButton.Content = snap.IsRunning ? "Pause" : "Start";
                PrevButton.IsEnabled = snap.HasBuild && !snap.TimerMode;
                NextButton.IsEnabled = snap.HasBuild && !snap.TimerMode;

                if (!snap.HasBuild || _build == null)
                {
                    CurrentNotesText.Text = "Load a build order to begin.";
                    NextNotesText.Text = string.Empty;
                    StatsText.Text = "Vills —";
                    return;
                }

                CurrentNotesText.Text = FormatGroupNotes(snap.CurrentGroupIndices);
                NextNotesText.Text = snap.NextStep == null
                    ? string.Empty
                    : "Next: " + FormatStepNotes(snap.NextStep);
                StatsText.Text = FormatStats(snap);

                MaybeNarrate();
            }
            catch (Exception ex)
            {
                WidgetErrorLog.Write("refresh", ex);
            }
        }

        private void MaybeNarrate()
        {
            if (!_settings.NarratorEnabled) return;
            var decision = _planner.Evaluate(_timer);
            if (decision.Cancel) _speech.Cancel();
            if (decision.Speak)
            {
                var text = decision.Text;
                var voice = _settings.VoiceId;
                var rate = _settings.SpeechRate;
                var volume = _settings.Volume;
                var ignore = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, async () =>
                {
                    await _speech.SpeakAsync(text, voice, rate, volume);
                });
            }
        }

        private string FormatGroupNotes(IList<int> indices)
        {
            if (_build == null || indices == null || indices.Count == 0) return string.Empty;
            var lines = new List<string>();
            for (var i = 0; i < indices.Count; i++)
            {
                var index = indices[i];
                if (index < 0 || index >= _build.Steps.Count) continue;
                var text = FormatStepNotes(_build.Steps[index]);
                if (!string.IsNullOrEmpty(text)) lines.Add(text);
            }
            return string.Join("\n", lines.ToArray());
        }

        private string FormatStepNotes(BuildOrderStep step)
        {
            var notes = _icons.NotesToDisplay(step.Notes);
            if (!string.IsNullOrWhiteSpace(notes)) return notes;
            return _icons.ResourceFallback(step);
        }

        private static string FormatStats(BuildOrderSnapshot snap)
        {
            var step = snap.CurrentStep;
            if (step == null) return "Vills —";
            var parts = new List<string>();
            if (step.VillagerCount >= 0) parts.Add("Vills " + step.VillagerCount);
            if (step.PopulationCount >= 0) parts.Add("Pop " + step.PopulationCount);
            if (step.Age >= 1) parts.Add("Age " + step.Age);
            if (step.Resources != null)
            {
                if (step.Resources.Food >= 0) parts.Add("F " + step.Resources.Food);
                if (step.Resources.Wood >= 0) parts.Add("W " + step.Resources.Wood);
                if (step.Resources.Gold >= 0) parts.Add("G " + step.Resources.Gold);
                if (step.Resources.Stone >= 0) parts.Add("S " + step.Resources.Stone);
                if (step.Resources.Builder >= 0) parts.Add("B " + step.Resources.Builder);
            }
            if (!string.IsNullOrEmpty(step.TimeText)) parts.Add("ends " + step.TimeText);
            parts.Add("step " + (snap.CurrentStepIndex + 1));
            return string.Join("  ", parts.ToArray());
        }

        private async Task LoadFromInputAsync(string input)
        {
            SetStatus("Loading...");
            var loader = new BuildOrderLoader(_http, _cache);
            var result = await loader.LoadAsync(input);
            ApplyLoadResult(result);
        }

        private void ApplyLoadResult(BuildOrderLoadResult result)
        {
            if (result == null)
            {
                SetStatus("Load failed.");
                return;
            }

            if (!result.Success)
            {
                var message = result.Errors != null && result.Errors.Count > 0
                    ? string.Join(" ", result.Errors.ToArray())
                    : "Could not load that build.";
                SetStatus(message);
                return;
            }

            _build = result.BuildOrder;
            _timer.Load(_build);
            _planner.Load(_build, _timer.TimerMode);
            _speech.Cancel();

            BuildNameText.Text = _build.Name;
            var meta = _build.CivilizationLabel;
            if (!string.IsNullOrEmpty(_build.Author)) meta += " · " + _build.Author;
            if (!string.IsNullOrEmpty(result.Origin)) meta += " · " + result.Origin;
            BuildMetaText.Text = meta;

            if (result.Warnings != null && result.Warnings.Count > 0)
                SetStatus(string.Join(" ", result.Warnings.ToArray()));
            else
                SetStatus(_timer.TimerMode
                    ? "Timer mode: each step stays current until its end time."
                    : "Manual mode: this build is missing usable times.");

            RefreshFromTimer();
        }

        private void SetStatus(string text)
        {
            StatusText.Text = text ?? string.Empty;
        }

        private void RunOnUi(Action action)
        {
            if (Dispatcher.HasThreadAccess) action();
            else
            {
                var ignore = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => action());
            }
        }

        private void ApplyBackground()
        {
            var alpha = (byte)Math.Round(Math.Max(0, Math.Min(1, _settings.BackgroundOpacity)) * 255);
            RootGrid.Background = new SolidColorBrush(Color.FromArgb(alpha, 0x1B, 0x1B, 0x1F));
        }

        private async void ResizeToFitContent()
        {
            try
            {
                double width = WidgetWidth;
                if (_widget != null)
                {
                    var window = Window.Current;
                    if (window != null && window.Bounds.Width > 0) width = window.Bounds.Width;
                }

                RootGrid.UpdateLayout();
                RootGrid.Measure(new Windows.Foundation.Size(width, double.PositiveInfinity));
                var height = Math.Ceiling(RootGrid.DesiredSize.Height);

                var min = _widget != null ? _widget.MinWindowSize.Height : MinWindowHeight;
                var max = _widget != null ? _widget.MaxWindowSize.Height : MaxWindowHeight;
                if (max > 0) height = Math.Min(height, max);
                if (min > 0) height = Math.Max(height, min);

                var size = new Windows.Foundation.Size(width, height);
                if (_widget != null)
                    await _widget.TryResizeWindowAsync(size);
                else
                {
                    var view = ApplicationView.GetForCurrentView();
                    if (view != null) view.TryResizeView(size);
                }
            }
            catch (Exception ex)
            {
                WidgetErrorLog.Write("resize", ex);
            }
        }

        private void SaveSettings()
        {
            if (_loading) return;
            _settings.Save(_store);
        }

        private void OnSettingsToggled(object sender, RoutedEventArgs e)
        {
            try
            {
                var open = SettingsToggle.IsChecked == true;
                SettingsPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                ResizeToFitContent();
            }
            catch (Exception ex)
            {
                WidgetErrorLog.Write("settings-toggle", ex);
            }
        }

        private void OnStartPause(object sender, RoutedEventArgs e)
        {
            try { _timer.ToggleStartPause(); }
            catch (Exception ex) { WidgetErrorLog.Write("start-pause", ex); }
        }

        private void OnReset(object sender, RoutedEventArgs e)
        {
            try
            {
                _timer.Reset();
                var decision = _planner.Reset();
                if (decision.Cancel) _speech.Cancel();
                if (_build != null) _planner.Load(_build, _timer.TimerMode);
                RefreshFromTimer();
            }
            catch (Exception ex) { WidgetErrorLog.Write("reset", ex); }
        }

        private void OnPrev(object sender, RoutedEventArgs e)
        {
            try
            {
                _timer.Previous();
                RefreshFromTimer();
            }
            catch (Exception ex) { WidgetErrorLog.Write("prev", ex); }
        }

        private void OnNext(object sender, RoutedEventArgs e)
        {
            try
            {
                _timer.Next();
                RefreshFromTimer();
            }
            catch (Exception ex) { WidgetErrorLog.Write("next", ex); }
        }

        private async void OnLoadBuild(object sender, RoutedEventArgs e)
        {
            try
            {
                _settings.BuildIdOrUrl = BuildIdBox.Text ?? string.Empty;
                SaveSettings();
                await LoadFromInputAsync(_settings.BuildIdOrUrl);
            }
            catch (Exception ex)
            {
                WidgetErrorLog.Write("load", ex);
                SetStatus("Load failed. See widget-error.log.");
            }
        }

        private void OnBuildIdCommitted(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            _settings.BuildIdOrUrl = BuildIdBox.Text ?? string.Empty;
            SaveSettings();
        }

        private void OnLoadPastedJson(object sender, RoutedEventArgs e)
        {
            try
            {
                var loader = new BuildOrderLoader(_http, _cache);
                ApplyLoadResult(loader.LoadJson(PasteJsonBox.Text, "paste"));
            }
            catch (Exception ex)
            {
                WidgetErrorLog.Write("paste", ex);
                SetStatus("Could not parse pasted JSON.");
            }
        }

        private async void OnLoadFile(object sender, RoutedEventArgs e)
        {
            try
            {
                var picker = new FileOpenPicker();
                picker.FileTypeFilter.Add(".json");
                picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
                var file = await picker.PickSingleFileAsync();
                if (file == null) return;
                var json = await FileIO.ReadTextAsync(file);
                var loader = new BuildOrderLoader(_http, _cache);
                ApplyLoadResult(loader.LoadJson(json, "file"));
            }
            catch (Exception ex)
            {
                WidgetErrorLog.Write("file", ex);
                SetStatus("Could not read that file.");
            }
        }

        private void OnNarratorChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            _settings.NarratorEnabled = NarratorCheck.IsChecked == true;
            if (!_settings.NarratorEnabled) _speech.Cancel();
            SaveSettings();
        }

        private void OnLeadTimeChanged(object sender, Windows.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
        {
            if (_loading) return;
            _settings.LeadTimeSeconds = (int)Math.Round(e.NewValue);
            _planner.LeadTimeSeconds = _settings.LeadTimeSeconds;
            LeadTimeLabel.Text = "Lead time (" + _settings.LeadTimeSeconds + "s)";
            SaveSettings();
        }

        private void OnVoiceChanged(object sender, SelectionChangedEventArgs e)
        {
            var voice = VoiceBox.SelectedItem as VoiceOption;
            if (_loading || voice == null) return;
            _settings.VoiceId = voice.Id;
            SaveSettings();
        }

        private void OnSpeechRateChanged(object sender, Windows.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
        {
            if (_loading) return;
            _settings.SpeechRate = e.NewValue / 100.0;
            SaveSettings();
        }

        private void OnVolumeChanged(object sender, Windows.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
        {
            if (_loading) return;
            _settings.Volume = e.NewValue / 100.0;
            SaveSettings();
        }

        private void OnOpacityChanged(object sender, Windows.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
        {
            if (_loading) return;
            _settings.BackgroundOpacity = e.NewValue / 100.0;
            ApplyBackground();
            SaveSettings();
        }

        private void OnTextEntryPointerPressed(object sender, PointerRoutedEventArgs e)
        {
            try { Window.Current.Activate(); } catch { /* best-effort */ }
        }

        private void OnTextEntryGotFocus(object sender, RoutedEventArgs e)
        {
            (sender as TextBox)?.SelectAll();
        }
    }
}
