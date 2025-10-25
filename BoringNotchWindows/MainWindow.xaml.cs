using Microsoft.UI.Xaml;
using Microsoft.UI.Windowing;
using WinRT.Interop;
using Microsoft.UI.Composition.SystemBackdrops;
using System.Runtime.InteropServices;
using WinRT;
using Windows.Media;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;
using Microsoft.UI.Xaml.Input;

namespace BoringNotchWindows
{
    public sealed partial class MainWindow : Window
    {
        private AppWindow m_AppWindow;
        WindowsSystemDispatcherQueueHelper m_wsdqHelper;
        MicaController m_backdropController;
        SystemBackdropConfiguration m_configurationSource;
        private SystemMediaTransportControls smtc;

        public MainWindow()
        {
            this.InitializeComponent();
            m_AppWindow = GetAppWindowForCurrentWindow();
            var titleBar = m_AppWindow.TitleBar;
            titleBar.ExtendsContentIntoTitleBar = true;
            InitializeSmtc();
            TrySetSystemBackdrop();
            PositionWindow();
            SetAlwaysOnTop();
            AppTitleBar.PointerEntered += AppTitleBar_PointerEntered;
            AppTitleBar.PointerExited += AppTitleBar_PointerExited;
        }

        private void AppTitleBar_PointerEntered(object sender, PointerRoutedEventArgs e)
        {
            VisualStateManager.GoToState(this, "Hover", true);
        }

        private void AppTitleBar_PointerExited(object sender, PointerRoutedEventArgs e)
        {
            VisualStateManager.GoToState(this, "Normal", true);
        }

        private async void UpdateSongInfo()
        {
            var musicProperties = await smtc.DisplayUpdater.GetMusicPropertiesAsync();
            SongTitleTextBlock.Text = musicProperties.Title;
            ArtistTextBlock.Text = musicProperties.Artist;
        }

        private void SetAlwaysOnTop()
        {
            var presenter = m_AppWindow.Presenter as OverlappedPresenter;
            presenter.IsAlwaysOnTop = true;
        }

        private void PositionWindow()
        {
            var displayArea = DisplayArea.GetFromWindowId(m_AppWindow.Id, DisplayAreaFallback.Primary);
            var screenWidth = displayArea.WorkArea.Width;
            var windowWidth = m_AppWindow.Size.Width;
            var newX = (screenWidth - windowWidth) / 2;
            m_AppWindow.Move(new PointInt32 { X = newX, Y = 0 });
        }

        private void InitializeSmtc()
        {
            smtc = SystemMediaTransportControls.GetForCurrentView();
            smtc.IsPlayEnabled = true;
            smtc.IsPauseEnabled = true;
            smtc.IsNextEnabled = true;
            smtc.IsPreviousEnabled = true;
            smtc.ButtonPressed += Smtc_ButtonPressed;
            smtc.PlaybackStatusChanged += Smtc_PlaybackStatusChanged;
        }

        private async void Smtc_PlaybackStatusChanged(SystemMediaTransportControls sender, PlaybackStatusChangedEventArgs args)
        {
            await DispatcherQueue.TryEnqueueAsync(() =>
            {
                UpdatePlayPauseButton();
                UpdateSongInfo();
            });
        }

        private async void Smtc_ButtonPressed(SystemMediaTransportControls sender, SystemMediaTransportControlsButtonPressedEventArgs args)
        {
            await DispatcherQueue.TryEnqueueAsync(() =>
            {
                UpdatePlayPauseButton();
            });
        }

        private void UpdatePlayPauseButton()
        {
            switch (smtc.PlaybackStatus)
            {
                case MediaPlaybackStatus.Playing:
                    PlayPauseButton.Content = "Pause";
                    break;
                case MediaPlaybackStatus.Paused:
                case MediaPlaybackStatus.Stopped:
                case MediaPlaybackStatus.Closed:
                    PlayPauseButton.Content = "Play";
                    break;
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
            await smtc.SendPreviousAsync();
        }

        private async void PlayPauseButton_Click(object sender, RoutedEventArgs e)
        {
            if (smtc.PlaybackStatus == MediaPlaybackStatus.Playing)
            {
                await smtc.SendPauseAsync();
            }
            else
            {
                await smtc.SendPlayAsync();
            }
            UpdatePlayPauseButton();
        }

        private async void NextButton_Click(object sender, RoutedEventArgs e)
        {
            await smtc.SendNextAsync();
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
