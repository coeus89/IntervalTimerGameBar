using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using IntervalTimer.Core;
using Windows.Foundation;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

namespace IntervalTimerWidget
{
    public sealed partial class SettingsPage : Page
    {
        private static readonly AnnouncementModeItem[] AnnouncementModeItems =
        {
            new AnnouncementModeItem(AnnouncementMode.Sound, "Sound only"),
            new AnnouncementModeItem(AnnouncementMode.Speech, "Speak only"),
            new AnnouncementModeItem(AnnouncementMode.SoundThenSpeech, "Sound, then speak"),
        };

        private readonly WidgetRuntime _runtime = WidgetRuntime.Current;
        private bool _loading = true;
        private bool _lookingUp;

        public SettingsPage()
        {
            this.InitializeComponent();
            this.Loaded += OnLoaded;
            this.Unloaded += OnUnloaded;
        }

        private sealed class AnnouncementModeItem
        {
            public AnnouncementModeItem(AnnouncementMode mode, string label)
            {
                Mode = mode;
                Label = label;
            }

            public AnnouncementMode Mode { get; }
            public string Label { get; }
            public override string ToString() { return Label; }
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            BackButton.Visibility = Frame != null && Frame.CanGoBack ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
                _runtime.Initialize();
                _runtime.SettingsChanged += OnRuntimeSettingsChanged;
                _runtime.Aoe4StatusChanged += OnAoe4StatusChanged;
                ResizeStandaloneWindow();
                await LoadUiAsync();
            }
            catch (Exception ex)
            {
                WidgetErrorLog.Write("SettingsPage.OnLoaded", ex);
            }
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            CommitSpeechText();
            _runtime.SettingsChanged -= OnRuntimeSettingsChanged;
            _runtime.Aoe4StatusChanged -= OnAoe4StatusChanged;
            _runtime.SaveSettings();
        }

        private async Task LoadUiAsync()
        {
            _loading = true;
            var settings = _runtime.Settings;

            IntervalBox.Text = settings.IntervalSeconds.ToString(CultureInfo.InvariantCulture);
            VolumeSlider.Value = settings.Volume * 100.0;
            BackgroundOpacitySlider.Value = settings.BackgroundOpacity * 100.0;
            AutoStartCheck.IsChecked = settings.AutoStart;

            AnnouncementModeBox.ItemsSource = AnnouncementModeItems;
            AnnouncementModeBox.SelectedItem =
                AnnouncementModeItems.FirstOrDefault(i => i.Mode == settings.AnnouncementMode) ?? AnnouncementModeItems[0];

            var voices = _runtime.SpeechProvider.Voices ?? new VoiceOption[0];
            VoiceBox.ItemsSource = voices;
            VoiceBox.SelectedItem =
                voices.FirstOrDefault(v => v.Id == settings.VoiceId)
                ?? voices.FirstOrDefault();

            SpeechTextBox.Text = settings.SpeechText;
            SpeechRateSlider.Value = settings.SpeechRate * 100.0;
            UpdateSpeechControlsEnabled();

            Aoe4EnabledToggle.IsOn = settings.Aoe4AutoStart;
            Aoe4PlayerBox.Text = settings.Aoe4PlayerQuery;
            Aoe4CustomCheck.IsChecked = settings.Aoe4IncludeCustomGames;
            UpdateAoe4Status();

            _loading = false;
            await RefreshSoundsAsync();
        }

        private async Task RefreshSoundsAsync()
        {
            await _runtime.RefreshSoundsAsync();
            _loading = true;
            SoundBox.ItemsSource = _runtime.AvailableSounds;
            SoundBox.SelectedItem = _runtime.ResolveSelectedSound();
            _loading = false;
            UpdateDeleteSoundButtonState();
        }

        private void OnRuntimeSettingsChanged(object sender, EventArgs e)
        {
            RunOnUi(() =>
            {
                if (_loading) return;
                UpdateAoe4Status();
            });
        }

        private void OnAoe4StatusChanged(object sender, EventArgs e)
        {
            RunOnUi(UpdateAoe4Status);
        }

        private void RunOnUi(Action action)
        {
            if (Dispatcher.HasThreadAccess) action();
            else
            {
                var ignored = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => action());
            }
        }

        private void UpdateSpeechControlsEnabled()
        {
            var enabled = _runtime.Settings.AnnouncementMode != AnnouncementMode.Sound;
            VoiceBox.IsEnabled = enabled;
            SpeechTextBox.IsEnabled = enabled;
            SpeechRateSlider.IsEnabled = enabled;
        }

        private void UpdateDeleteSoundButtonState()
        {
            var selected = SoundBox.SelectedItem as SoundInfo;
            DeleteSoundButton.IsEnabled = selected != null && selected.IsCustom;
        }

        private void UpdateAoe4Status()
        {
            var settings = _runtime.Settings;
            var status = _runtime.Watcher.Status;
            var resolved = settings.Aoe4ProfileId > 0
                ? ((string.IsNullOrEmpty(settings.Aoe4PlayerName) ? "Profile" : settings.Aoe4PlayerName)
                    + " (" + settings.Aoe4ProfileId.ToString(CultureInfo.InvariantCulture) + ")")
                : "No player verified yet.";
            Aoe4StatusText.Text = resolved + " — " + status.Message;
        }

        private void ResizeStandaloneWindow()
        {
            // Game Bar sizes the Settings widget from the manifest. A Start-menu window does not.
            if (Frame != null && Frame.CanGoBack)
            {
                try
                {
                    var view = ApplicationView.GetForCurrentView();
                    if (view != null)
                    {
                        view.SetPreferredMinSize(new Size(320, 360));
                        view.TryResizeView(new Size(380, 560));
                    }
                }
                catch
                {
                    // Resize is best-effort.
                }
            }
        }

        private void OnBack(object sender, RoutedEventArgs e)
        {
            if (Frame != null && Frame.CanGoBack) Frame.GoBack();
        }

        private void OnTextEntryPointerPressed(object sender, PointerRoutedEventArgs e)
        {
            try { Window.Current?.Activate(); } catch { /* best-effort */ }
        }

        private void OnTextEntryGotFocus(object sender, RoutedEventArgs e)
        {
            (sender as TextBox)?.SelectAll();
        }

        private void CommitInterval(int seconds)
        {
            _runtime.ApplyInterval(seconds);
            _loading = true;
            IntervalBox.Text = _runtime.Settings.IntervalSeconds.ToString(CultureInfo.InvariantCulture);
            _loading = false;
        }

        private int CurrentIntervalInput()
        {
            int v;
            return int.TryParse(IntervalBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)
                ? v
                : _runtime.Settings.IntervalSeconds;
        }

        private void OnIntervalCommitted(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            CommitInterval(CurrentIntervalInput());
        }

        private void OnIntervalKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == Windows.System.VirtualKey.Enter)
            {
                CommitInterval(CurrentIntervalInput());
                e.Handled = true;
            }
        }

        private void OnIntervalUp(object sender, RoutedEventArgs e) { CommitInterval(CurrentIntervalInput() + 1); }

        private void OnIntervalDown(object sender, RoutedEventArgs e) { CommitInterval(CurrentIntervalInput() - 1); }

        private void OnBackgroundOpacityChanged(object sender, Windows.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
        {
            if (_loading) return;
            _runtime.Settings.BackgroundOpacity = e.NewValue / 100.0;
            _runtime.Settings.TransparentBackground = _runtime.Settings.BackgroundOpacity < 0.999;
            _runtime.SaveSettings();
        }

        private void OnAutoStartChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            _runtime.Settings.AutoStart = AutoStartCheck.IsChecked == true;
            _runtime.SaveSettings();
        }

        private void OnSoundChanged(object sender, SelectionChangedEventArgs e)
        {
            var s = SoundBox.SelectedItem as SoundInfo;
            if (_loading || s == null) return;
            _runtime.Settings.SoundKey = s.Key;
            _runtime.SaveSettings();
            UpdateDeleteSoundButtonState();
        }

        private void OnVolumeChanged(object sender, Windows.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
        {
            if (_loading) return;
            _runtime.Settings.Volume = e.NewValue / 100.0;
            _runtime.SaveSettings();
        }

        private void OnTestSound(object sender, RoutedEventArgs e) { _runtime.PlayTestSound(); }

        private async void OnImportSound(object sender, RoutedEventArgs e)
        {
            try
            {
                var imported = await _runtime.CustomSounds.ImportAsync();
                if (imported == null) return;

                _runtime.Settings.SoundKey = imported.Key;
                _runtime.SaveSettings();
                await RefreshSoundsAsync();
            }
            catch (InvalidOperationException ex)
            {
                var dialog = new Windows.UI.Popups.MessageDialog(ex.Message, "Can't use that sound");
                await dialog.ShowAsync();
            }
            catch
            {
                // A picker or copy failure leaves the current sound in place.
            }
        }

        private async void OnDeleteSound(object sender, RoutedEventArgs e)
        {
            var selected = SoundBox.SelectedItem as SoundInfo;
            if (selected == null || !selected.IsCustom) return;

            await _runtime.CustomSounds.DeleteAsync(selected);

            if (string.Equals(_runtime.Settings.SoundKey, selected.Key, StringComparison.OrdinalIgnoreCase))
            {
                _runtime.Settings.SoundKey = SoundCatalog.Default.Key;
                _runtime.SaveSettings();
            }

            await RefreshSoundsAsync();
        }

        private void OnAnnouncementModeChanged(object sender, SelectionChangedEventArgs e)
        {
            var item = AnnouncementModeBox.SelectedItem as AnnouncementModeItem;
            if (_loading || item == null) return;
            _runtime.Settings.AnnouncementMode = item.Mode;
            _runtime.SaveSettings();
            UpdateSpeechControlsEnabled();
        }

        private void OnVoiceChanged(object sender, SelectionChangedEventArgs e)
        {
            var voice = VoiceBox.SelectedItem as VoiceOption;
            if (_loading || voice == null) return;
            _runtime.Settings.VoiceId = voice.Id;
            _runtime.SaveSettings();
        }

        private void OnSpeechTextChanged(object sender, TextChangedEventArgs e) { CommitSpeechText(); }

        private void OnSpeechTextCommitted(object sender, RoutedEventArgs e)
        {
            CommitSpeechText();
            if (_loading) return;
            if (string.IsNullOrWhiteSpace(SpeechTextBox.Text))
                SpeechTextBox.Text = _runtime.Settings.SpeechText;
        }

        private void CommitSpeechText()
        {
            if (_loading) return;
            var text = SpeechTextBox.Text;
            _runtime.Settings.SpeechText = string.IsNullOrWhiteSpace(text) ? AnnouncementFormatter.DefaultTemplate : text;
            _runtime.SaveSettings();
        }

        private void OnSpeechRateChanged(object sender, Windows.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
        {
            if (_loading) return;
            _runtime.Settings.SpeechRate = e.NewValue / 100.0;
            _runtime.SaveSettings();
        }

        private async void OnTestAnnouncement(object sender, RoutedEventArgs e)
        {
            await _runtime.PlayTestAnnouncementAsync();
        }

        private void OnAoe4EnabledToggled(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            _runtime.Settings.Aoe4AutoStart = Aoe4EnabledToggle.IsOn;
            _runtime.SaveSettings();
            UpdateAoe4Status();
        }

        private void OnAoe4CustomChanged(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            _runtime.Settings.Aoe4IncludeCustomGames = Aoe4CustomCheck.IsChecked == true;
            _runtime.SaveSettings();
            UpdateAoe4Status();
        }

        private void OnAoe4PlayerCommitted(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            var text = Aoe4PlayerBox.Text == null ? string.Empty : Aoe4PlayerBox.Text.Trim();
            if (string.Equals(_runtime.Settings.Aoe4PlayerQuery, text, StringComparison.Ordinal)) return;
            _runtime.Settings.Aoe4PlayerQuery = text;
            // Query changed: require a fresh verify before watching a different player.
            _runtime.Settings.Aoe4ProfileId = 0;
            _runtime.Settings.Aoe4PlayerName = string.Empty;
            _runtime.SaveSettings();
            UpdateAoe4Status();
        }

        private async void OnAoe4Lookup(object sender, RoutedEventArgs e)
        {
            if (_lookingUp) return;
            _lookingUp = true;
            Aoe4LookupButton.IsEnabled = false;
                Aoe4StatusText.Text = "Looking up player...";
            try
            {
                var query = Aoe4PlayerBox.Text;
                var player = await _runtime.ResolvePlayerAsync(query);
                _loading = true;
                Aoe4PlayerBox.Text = string.IsNullOrEmpty(player.Name) ? query : player.Name;
                _runtime.Settings.Aoe4PlayerQuery = Aoe4PlayerBox.Text;
                _runtime.SaveSettings();
                _loading = false;
                UpdateAoe4Status();
            }
            catch (Aoe4ApiException ex)
            {
                Aoe4StatusText.Text = ex.Message;
            }
            catch (Exception ex)
            {
                Aoe4StatusText.Text = "Lookup failed. " + ex.Message;
            }
            finally
            {
                _lookingUp = false;
                Aoe4LookupButton.IsEnabled = true;
            }
        }
    }
}
