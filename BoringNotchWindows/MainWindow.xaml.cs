using Microsoft.UI.Xaml;
using Microsoft.UI.Windowing;
using WinRT.Interop;
using Microsoft.UI.Composition.SystemBackdrops;
using System.Runtime.InteropServices;
using WinRT;
using Windows.Media.Control;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;
using Microsoft.UI.Xaml.Input;
using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Media.Animation;

namespace BoringNotchWindows
{
    public sealed partial class MainWindow : Window
    {
        private AppWindow m_AppWindow;
        WindowsSystemDispatcherQueueHelper m_wsdqHelper;
        MicaController m_backdropController;
        SystemBackdropConfiguration m_configurationSource;
        private GlobalSystemMediaTransportControlsSessionManager sessionManager;
        private GlobalSystemMediaTransportControlsSession currentSession;

        // Constants for window size
        private const int WindowWidth = 400;
        private const int WindowHeight = 40;

        public MainWindow()
        {
            this.InitializeComponent();
            m_AppWindow = GetAppWindowForCurrentWindow();

            // Hide system title bar
            var titleBar = m_AppWindow.TitleBar;
            titleBar.ExtendsContentIntoTitleBar = true;

            _ = InitializeMediaSessionManager();
            TrySetSystemBackdrop();

            // Set initial size and position
            ResizeWindow();
            PositionWindow();
            SetAlwaysOnTop();

            AppTitleBar.PointerEntered += AppTitleBar_PointerEntered;
            AppTitleBar.PointerExited += AppTitleBar_PointerExited;
        }

        private void AppTitleBar_PointerEntered(object sender, PointerRoutedEventArgs e)
        {
            // Manually trigger animations or property changes instead of VisualStateManager on Window
            ShowHoverState();
        }

        private void AppTitleBar_PointerExited(object sender, PointerRoutedEventArgs e)
        {
             HideHoverState();
        }

        private void ShowHoverState()
        {
            // Animate opacity to 1
            var fadeIn = new DoubleAnimation { To = 1, Duration = TimeSpan.FromSeconds(0.2) };

            Storyboard.SetTarget(fadeIn, MediaControlsPanel);
            Storyboard.SetTargetProperty(fadeIn, "Opacity");
            var sb1 = new Storyboard();
            sb1.Children.Add(fadeIn);
            sb1.Begin();

            Storyboard.SetTarget(fadeIn, SongInfoPanel); // Reusing animation object might be risky if running same instance, better create new
            var fadeIn2 = new DoubleAnimation { To = 1, Duration = TimeSpan.FromSeconds(0.2) };
            Storyboard.SetTarget(fadeIn2, SongInfoPanel);
            Storyboard.SetTargetProperty(fadeIn2, "Opacity");
            var sb2 = new Storyboard();
            sb2.Children.Add(fadeIn2);
            sb2.Begin();
        }

        private void HideHoverState()
        {
            // Animate opacity to 0
             var fadeOut = new DoubleAnimation { To = 0, Duration = TimeSpan.FromSeconds(0.2) };

            Storyboard.SetTarget(fadeOut, MediaControlsPanel);
            Storyboard.SetTargetProperty(fadeOut, "Opacity");
            var sb1 = new Storyboard();
            sb1.Children.Add(fadeOut);
            sb1.Begin();

            var fadeOut2 = new DoubleAnimation { To = 0, Duration = TimeSpan.FromSeconds(0.2) };
            Storyboard.SetTarget(fadeOut2, SongInfoPanel);
            Storyboard.SetTargetProperty(fadeOut2, "Opacity");
            var sb2 = new Storyboard();
            sb2.Children.Add(fadeOut2);
            sb2.Begin();
        }

        private async void UpdateSongInfo()
        {
            if (currentSession != null)
            {
                var musicProperties = await currentSession.TryGetMediaPropertiesAsync();
                if (musicProperties != null)
                {
                    SongTitleTextBlock.Text = musicProperties.Title;
                    ArtistTextBlock.Text = musicProperties.Artist;
                }
            }
            else
            {
                SongTitleTextBlock.Text = "";
                ArtistTextBlock.Text = "";
            }
        }

        private void SetAlwaysOnTop()
        {
            var presenter = m_AppWindow.Presenter as OverlappedPresenter;
            if (presenter != null)
            {
                presenter.IsAlwaysOnTop = true;
                // Remove borders and other chrome for a clean look
                presenter.SetBorderAndTitleBar(false, false);
            }
        }

        private void ResizeWindow()
        {
             m_AppWindow.Resize(new SizeInt32 { Width = WindowWidth, Height = WindowHeight });
        }

        private void PositionWindow()
        {
            var displayArea = DisplayArea.GetFromWindowId(m_AppWindow.Id, DisplayAreaFallback.Primary);
            var screenWidth = displayArea.WorkArea.Width;
            var newX = (screenWidth - WindowWidth) / 2;
            m_AppWindow.Move(new PointInt32 { X = newX, Y = 0 });
        }

        private async Task InitializeMediaSessionManager()
        {
            sessionManager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            if (sessionManager != null)
            {
                sessionManager.CurrentSessionChanged += SessionManager_CurrentSessionChanged;
                currentSession = sessionManager.GetCurrentSession();
                if (currentSession != null)
                {
                    currentSession.MediaPropertiesChanged += CurrentSession_MediaPropertiesChanged;
                    currentSession.PlaybackInfoChanged += CurrentSession_PlaybackInfoChanged;
                    UpdateSongInfo();
                    UpdatePlayPauseButton();
                }
            }
        }

        private void SessionManager_CurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
        {
            if (currentSession != null)
            {
                currentSession.MediaPropertiesChanged -= CurrentSession_MediaPropertiesChanged;
                currentSession.PlaybackInfoChanged -= CurrentSession_PlaybackInfoChanged;
            }

            currentSession = sender.GetCurrentSession();

            if (currentSession != null)
            {
                currentSession.MediaPropertiesChanged += CurrentSession_MediaPropertiesChanged;
                currentSession.PlaybackInfoChanged += CurrentSession_PlaybackInfoChanged;

                DispatcherQueue.TryEnqueue(() =>
                {
                    UpdateSongInfo();
                    UpdatePlayPauseButton();
                });
            }
            else
            {
                 DispatcherQueue.TryEnqueue(() =>
                {
                    SongTitleTextBlock.Text = "";
                    ArtistTextBlock.Text = "";
                    PlayPauseButton.Content = "Play";
                });
            }
        }

        private void CurrentSession_PlaybackInfoChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                UpdatePlayPauseButton();
            });
        }

        private void CurrentSession_MediaPropertiesChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                UpdateSongInfo();
            });
        }

        private void UpdatePlayPauseButton()
        {
            if (currentSession != null)
            {
                var playbackInfo = currentSession.GetPlaybackInfo();
                if (playbackInfo != null)
                {
                    switch (playbackInfo.PlaybackStatus)
                    {
                        case GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing:
                            PlayPauseButton.Content = "Pause";
                            break;
                        default:
                            PlayPauseButton.Content = "Play";
                            break;
                    }
                }
            }
            else
            {
                PlayPauseButton.Content = "Play";
            }
        }

        private AppWindow GetAppWindowForCurrentWindow()
        {
            System.IntPtr hWnd = WindowNative.GetWindowHandle(this);
            Microsoft.UI.WindowId wndId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hWnd);
            return AppWindow.GetFromWindowId(wndId);
        }

        bool TrySetSystemBackdrop()
        {
            if (MicaController.IsSupported())
            {
                m_wsdqHelper = new WindowsSystemDispatcherQueueHelper();
                m_wsdqHelper.EnsureWindowsSystemDispatcherQueueController();

                m_configurationSource = new SystemBackdropConfiguration();
                this.Activated += Window_Activated;
                this.Closed += Window_Closed;
                ((FrameworkElement)this.Content).ActualThemeChanged += Window_ThemeChanged;

                m_configurationSource.IsInputActive = true;
                SetConfigurationSourceTheme();

                m_backdropController = new MicaController();

                m_backdropController.AddSystemBackdropTarget(this.As<Microsoft.UI.Composition.ICompositionSupportsSystemBackdrop>());
                m_backdropController.SetSystemBackdropConfiguration(m_configurationSource);
                return true;
            }
            return false;
        }

        private void Window_Activated(object sender, WindowActivatedEventArgs args)
        {
            m_configurationSource.IsInputActive = args.WindowActivationState != WindowActivationState.Deactivated;
        }

        private void Window_Closed(object sender, WindowEventArgs args)
        {
            if (m_backdropController != null)
            {
                m_backdropController.Dispose();
                m_backdropController = null;
            }
            this.Activated -= Window_Activated;
            m_configurationSource = null;
        }

        private void Window_ThemeChanged(FrameworkElement sender, object args)
        {
            if (m_configurationSource != null)
            {
                SetConfigurationSourceTheme();
            }
        }

        private void SetConfigurationSourceTheme()
        {
            switch (((FrameworkElement)this.Content).ActualTheme)
            {
                case ElementTheme.Dark: m_configurationSource.Theme = Microsoft.UI.Composition.SystemBackdrops.SystemBackdropTheme.Dark; break;
                case ElementTheme.Light: m_configurationSource.Theme = Microsoft.UI.Composition.SystemBackdrops.SystemBackdropTheme.Light; break;
                case ElementTheme.Default: m_configurationSource.Theme = Microsoft.UI.Composition.SystemBackdrops.SystemBackdropTheme.Default; break;
            }
        }

        private async void PreviousButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentSession != null)
            {
                await currentSession.TrySkipPreviousAsync();
            }
        }

        private async void PlayPauseButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentSession != null)
            {
                var playbackInfo = currentSession.GetPlaybackInfo();
                if (playbackInfo != null && playbackInfo.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                {
                    await currentSession.TryPauseAsync();
                }
                else
                {
                    await currentSession.TryPlayAsync();
                }
            }
        }

        private async void NextButton_Click(object sender, RoutedEventArgs e)
        {
            if (currentSession != null)
            {
                await currentSession.TrySkipNextAsync();
            }
        }
    }

    class WindowsSystemDispatcherQueueHelper
    {
        [StructLayout(LayoutKind.Sequential)]
        struct DispatcherQueueOptions
        {
            internal int dwSize;
            internal int threadType;
            internal int apartmentType;
        }

        [DllImport("CoreMessaging.dll")]
        private static extern int CreateDispatcherQueueController([In] DispatcherQueueOptions options, [In, Out, MarshalAs(UnmanagedType.IUnknown)] ref object dispatcherQueueController);

        object m_dispatcherQueueController = null;
        public void EnsureWindowsSystemDispatcherQueueController()
        {
            if (Windows.System.DispatcherQueue.GetForCurrentThread() != null)
            {
                return;
            }

            if (m_dispatcherQueueController == null)
            {
                DispatcherQueueOptions options;
                options.dwSize = Marshal.SizeOf(typeof(DispatcherQueueOptions));
                options.threadType = 2;
                options.apartmentType = 2;

                CreateDispatcherQueueController(options, ref m_dispatcherQueueController);
            }
        }
    }
}
