using System;
using IntervalTimer.Core;
using Microsoft.Gaming.XboxGameBar;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace IntervalTimerWidget
{
    public sealed partial class WidgetPage : Page
    {
        private const double WidgetWidth = 300;
        private const double MinWindowWidth = 260;
        private const double MinWindowHeight = 88;
        private const double MaxWindowHeight = 140;

        private const byte PanelRgb = 0x1B;
        private const byte PanelMaxAlpha = 0xEE;

        private readonly WidgetRuntime _runtime = WidgetRuntime.Current;

        private XboxGameBarWidget _widget;

        public WidgetPage()
        {
            this.InitializeComponent();
            this.Loaded += OnLoaded;
            this.Unloaded += OnUnloaded;
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _widget = e.Parameter as XboxGameBarWidget;
            if (_widget != null)
                _widget.SettingsClicked += OnGameBarSettingsClicked;
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            if (_widget != null)
                _widget.SettingsClicked -= OnGameBarSettingsClicked;
            base.OnNavigatedFrom(e);
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _runtime.Initialize();
            _runtime.Tick += OnTick;
            _runtime.SettingsChanged += OnSettingsChanged;

            ApplyBackground();
            UpdateUi(_runtime.Engine.Remaining, _runtime.Engine.IsRunning);
            ResizeToFitContent();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            _runtime.Tick -= OnTick;
            _runtime.SettingsChanged -= OnSettingsChanged;
            _runtime.PersistRunState();
        }

        private void OnTick(object sender, IntervalTickEventArgs e)
        {
            RunOnUi(() => UpdateUi(e.Remaining, e.IsRunning));
        }

        private void OnSettingsChanged(object sender, EventArgs e)
        {
            RunOnUi(() =>
            {
                ApplyBackground();
                UpdateUi(_runtime.Engine.Remaining, _runtime.Engine.IsRunning);
            });
        }

        private void RunOnUi(Action action)
        {
            if (Dispatcher.HasThreadAccess) action();
            else
            {
                var ignored = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => action());
            }
        }

        private void UpdateUi(TimeSpan remaining, bool running)
        {
            CountdownText.Text = Format(remaining);
            StartStopButton.Content = running ? "Stop" : "Start";
        }

        private static string Format(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            return t.TotalHours >= 1
                ? string.Format("{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds)
                : string.Format("{0:00}:{1:00}", t.Minutes, t.Seconds);
        }

        private void ApplyBackground()
        {
            // Fade only the panel. Countdown text and buttons keep their own opacity.
            var opacity = _runtime.Settings.BackgroundOpacity;
            if (opacity < 0) opacity = 0;
            if (opacity > 1) opacity = 1;
            var alpha = (byte)Math.Round(opacity * PanelMaxAlpha);
            // Only RootGrid carries the panel opacity. Painting the same brush on the
            // Page as well would stack two translucent layers and look more opaque
            // than the slider value. Keep the page itself transparent so Game Bar
            // can still composite the game behind the widget.
            RootGrid.Background = new SolidColorBrush(Color.FromArgb(alpha, PanelRgb, PanelRgb, 0x1F));
            Background = new SolidColorBrush(Colors.Transparent);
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
                RootGrid.Measure(new Size(width, double.PositiveInfinity));
                var height = Math.Ceiling(RootGrid.DesiredSize.Height);

                var min = _widget != null ? _widget.MinWindowSize.Height : MinWindowHeight;
                var max = _widget != null ? _widget.MaxWindowSize.Height : MaxWindowHeight;
                if (max > 0) height = Math.Min(height, max);
                if (min > 0) height = Math.Max(height, min);

                var size = new Size(width, height);
                if (_widget != null)
                    await _widget.TryResizeWindowAsync(size);
                else
                {
                    var view = ApplicationView.GetForCurrentView();
                    if (view != null)
                    {
                        // SettingsPage raises the standalone minimum while it is open.
                        // Restore the compact timer minimum before shrinking, or
                        // TryResizeView cannot go below the settings size.
                        view.SetPreferredMinSize(new Size(MinWindowWidth, MinWindowHeight));
                        view.TryResizeView(size);
                    }
                }
            }
            catch
            {
                // Resize is best-effort.
            }
        }

        private void OnStartStop(object sender, RoutedEventArgs e)
        {
            _runtime.ToggleTimerFromUser();
        }

        private async void OnGameBarSettingsClicked(XboxGameBarWidget sender, object args)
        {
            try { await sender.ActivateSettingsAsync(); }
            catch { /* Game Bar refused the settings activation */ }
        }

        private async void OnSettingsClicked(object sender, RoutedEventArgs e)
        {
            if (_widget != null)
            {
                try { await _widget.ActivateSettingsAsync(); }
                catch { /* fall through to in-frame settings if Game Bar cannot open them */ }
                return;
            }

            Frame.Navigate(typeof(SettingsPage));
        }
    }
}
