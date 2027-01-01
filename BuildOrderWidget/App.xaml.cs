using System;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.Foundation;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;
using Microsoft.Gaming.XboxGameBar;

namespace BuildOrderWidget
{
    sealed partial class App : Application
    {
        private XboxGameBarWidget _widget;

        public App()
        {
            this.InitializeComponent();
            this.Suspending += OnSuspending;
            this.UnhandledException += OnUnhandledException;
        }

        protected override void OnActivated(IActivatedEventArgs args)
        {
            try
            {
                XboxGameBarWidgetActivatedEventArgs widgetArgs = null;

                if (args.Kind == ActivationKind.Protocol)
                {
                    var protocolArgs = args as IProtocolActivatedEventArgs;
                    if (protocolArgs != null && protocolArgs.Uri.Scheme.Equals("ms-gamebarwidget"))
                    {
                        widgetArgs = args as XboxGameBarWidgetActivatedEventArgs;
                    }
                }

                if (widgetArgs == null)
                    return;

                if (widgetArgs.IsLaunchActivation)
                {
                    var rootFrame = new Frame();
                    rootFrame.NavigationFailed += OnNavigationFailed;
                    Window.Current.Content = rootFrame;

                    // Bootstraps the connection with Game Bar; must live for the process lifetime.
                    _widget = new XboxGameBarWidget(widgetArgs, Window.Current.CoreWindow, rootFrame);

                    rootFrame.Navigate(typeof(WidgetPage), _widget);

                    Window.Current.Closed += OnWidgetWindowClosed;
                    Window.Current.Activate();
                }
            }
            catch (Exception ex)
            {
                WidgetErrorLog.Write("activate", ex);
            }
        }

        private void OnWidgetWindowClosed(object sender, Windows.UI.Core.CoreWindowEventArgs e)
        {
            _widget = null;
            Window.Current.Closed -= OnWidgetWindowClosed;
        }

        /// <summary>
        /// Launched from Start rather than through Game Bar. Same page, ordinary app window,
        /// no <see cref="XboxGameBarWidget"/> - WidgetPage treats a null widget as standalone.
        /// </summary>
        protected override void OnLaunched(LaunchActivatedEventArgs e)
        {
            try
            {
                var rootFrame = Window.Current.Content as Frame;
                if (rootFrame == null)
                {
                    rootFrame = new Frame();
                    rootFrame.NavigationFailed += OnNavigationFailed;
                    Window.Current.Content = rootFrame;
                }
                if (!e.PrelaunchActivated)
                {
                    if (rootFrame.Content == null)
                        rootFrame.Navigate(typeof(WidgetPage), null);

                    ApplicationView.GetForCurrentView().SetPreferredMinSize(new Size(300, 180));
                    ApplicationView.PreferredLaunchViewSize = new Size(360, 280);
                    ApplicationView.PreferredLaunchWindowingMode =
                        ApplicationViewWindowingMode.PreferredLaunchViewSize;

                    Window.Current.Activate();
                }
            }
            catch (Exception ex)
            {
                WidgetErrorLog.Write("launch", ex);
            }
        }

        private void OnNavigationFailed(object sender, NavigationFailedEventArgs e)
        {
            WidgetErrorLog.Write("navigation", e.Exception);
        }

        private void OnSuspending(object sender, SuspendingEventArgs e)
        {
            var deferral = e.SuspendingOperation.GetDeferral();
            _widget = null;
            deferral.Complete();
        }

        private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            WidgetErrorLog.Write("unhandled", e.Exception);
            e.Handled = true;
        }
    }
}
