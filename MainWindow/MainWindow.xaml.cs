using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using QAMP.Models;
using QAMP.Services;
using QAMP.ViewModels;

namespace QAMP
{
    public partial class MainWindow : Window
    {
        private readonly PlayerService _playService = PlayerService.Instance;
        public static MusicLibrary Library => MusicLibrary.Instance;
        private static PlayerService Player => PlayerService.Instance;
        private double _lastFormattedSeconds = -1;

        private readonly Grid? _playlistsLoadingPlaceholder;
        private readonly Grid? _tracksLoadingPlaceholder;
        private readonly Grid? _nowPlayingLoadingPlaceholder;
        private readonly StackPanel? _nowPlayingPanel;
        private MediaControlsManager? _mediaManager;
        private bool _isClosing = false;

        public MainWindow()
        {
            InitializeComponent();
            _playlistsLoadingPlaceholder = (Grid?)FindName("PlaylistsLoadingPlaceholder");
            _tracksLoadingPlaceholder = (Grid?)FindName("TracksLoadingPlaceholder");
            _nowPlayingLoadingPlaceholder = (Grid?)FindName("NowPlayingLoadingPlaceholder");
            _nowPlayingPanel = (StackPanel?)FindName("NowPlayingPanel");

            this.KeyDown += Window_KeyDown;
            StateChanged += (sender, args) => IconHelper.UpdateStateIcon();
            IsVisibleChanged += (sender, args) => IconHelper.UpdateStateIcon();
            DebugConsoleContainer.Content = new Windows.DebugConsoleView();
            AppConsole.Log("Console initialized.");

            DatabaseService.EnsureDatabaseCreated();

            DataContext = MusicLibrary.Instance;

            Player.TrackChanged += OnTrackChanged;
            Player.PositionChanged += OnPositionChanged;
            Player.PlaybackPaused += OnPlaybackPaused;
            Player.VolumeChanged += OnVolumeChanged;
            Player.DurationChanged += OnDurationChanged;
            _playService.TrackChanged += UpdateNextTrackUI;
            _playService.RepeatModeChanged += OnRepeatModeChanged;
            PreviewKeyDown += Window_PreviewKeyDown;
            PreviewKeyDown += TracksDataGrid_PreviewKeyDown;
            PreviewMouseLeftButtonDown += Window_PreviewMouseLeftButtonDown;
            PlayerService.Instance.AddSpectrumControl(SpectrumViewer);

            Closing += (s, e) => OnClosing(e);
        }
        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            IconHelper.UpdateThemeIcon();
            IconHelper.UpdateStateIcon();
            SetMediaControlsEnabled(SettingsManager.Instance.System.EnableSystemMediaControls);

            double savedVolume = DatabaseService.GetVolume();
            Player.Volume = savedVolume;
            VolumeSlider.Value = savedVolume * 100;
            VolumePercentage?.Text = $"{savedVolume * 100:F0}%";

            var savedSort = SettingsManager.Instance.System.CurrentPlaylistSort;
            ApplyPlaylistSorting(savedSort);
            ApplyPanelLayout();
            ChangeSizeSpectrum(SettingsManager.Instance.Graphics.SpectrumHeight);
            ApplyTrackColumnVisibility();
            _ = InitializePlaylistsAndTracksAsync();
        }

        public void SetMediaControlsEnabled(bool isEnabled)
        {
            if (!isEnabled)
            {
                var manager = _mediaManager;
                _mediaManager = null;
                manager?.Dispose();
                return;
            }

            if (_mediaManager != null)
                return;

            if (new WindowInteropHelper(this).Handle == IntPtr.Zero)
                throw new InvalidOperationException("The main window handle is not available for system media controls.");

            _mediaManager = new MediaControlsManager();
            InitializeMediaControlsManagerHandlers();
            _mediaManager.UpdatePlaybackStatus(Player.IsPlaying);

            if (Player.CurrentTrack is { } currentTrack)
            {
                _mediaManager.UpdateTrackInfo(
                    currentTrack.Name,
                    currentTrack.Executor,
                    currentTrack.Album,
                    currentTrack.CoverImage);
            }
        }

        /// <summary>
        /// Асинхронно загружает плейлисты и треки, показывая плейсхолдеры во время загрузки
        /// </summary>
        private async Task InitializePlaylistsAndTracksAsync()
        {
            try
            {
                _playlistsLoadingPlaceholder?.Visibility = Visibility.Visible;
                PlaylistsListBox.Visibility = Visibility.Collapsed;

                await MusicLibrary.Instance.RefreshPlaylistsAsync();

                _playlistsLoadingPlaceholder?.Visibility = Visibility.Collapsed;
                PlaylistsListBox.Visibility = Visibility.Visible;

                _tracksLoadingPlaceholder?.Visibility = Visibility.Visible;
                TracksDataGrid.Visibility = Visibility.Collapsed;

                await MusicLibrary.Instance.LoadAllPlaylistsTracksAsync();

                _tracksLoadingPlaceholder?.Visibility = Visibility.Collapsed;
                TracksDataGrid.Visibility = Visibility.Visible;

                _nowPlayingLoadingPlaceholder?.Visibility = Visibility.Visible;
                _nowPlayingPanel?.Visibility = Visibility.Collapsed;

                await RestoreLastPlaylistAndTrackAsync();

                _nowPlayingLoadingPlaceholder?.Visibility = Visibility.Collapsed;
                _nowPlayingPanel?.Visibility = Visibility.Visible;

            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error during initialization: {ex.Message}");
                _playlistsLoadingPlaceholder?.Visibility = Visibility.Collapsed;
                PlaylistsListBox.Visibility = Visibility.Visible;
                _tracksLoadingPlaceholder?.Visibility = Visibility.Collapsed;
                TracksDataGrid.Visibility = Visibility.Visible;
                _nowPlayingLoadingPlaceholder?.Visibility = Visibility.Collapsed;
                _nowPlayingPanel?.Visibility = Visibility.Visible;
            }
            finally
            {
                MemoryOptimizer.RunAsync(Dispatcher);
                _initializationCompleted.TrySetResult(true);
            }
        }

        private void InitializeMediaControlsManagerHandlers()
        {
            if (_mediaManager == null) return;

            _mediaManager.OnPlayRequested += () =>
            {
                Dispatcher.Invoke(() =>
                {
                    System.Diagnostics.Debug.WriteLine("SMTC: Play Requested");
                    if (_playService.CurrentTrack != null)
                    {
                        if (!_playService.IsPlaying)
                        {
                            _playService.Resume();
                        }
                    }
                    else if (MusicLibrary.Instance.PlaybackQueue.Count > 0)
                    {
                        var t = MusicLibrary.Instance.PlaybackQueue[0];
                        _ = _playService.PlayTrack(t);
                    }
                });
            };

            _mediaManager.OnPauseRequested += () =>
            {
                Dispatcher.Invoke(() =>
                {
                    System.Diagnostics.Debug.WriteLine("SMTC: Pause Requested");
                    if (_playService.IsPlaying)
                    {
                        _ = _playService.PauseAsync();
                    }
                });
            };

            _mediaManager.OnNextRequested += () =>
            {
                Dispatcher.Invoke(() =>
                {
                    System.Diagnostics.Debug.WriteLine("SMTC: Next Requested");
                    _playService.PlayNextTrack();
                });
            };

            _mediaManager.OnPreviousRequested += () =>
            {
                Dispatcher.Invoke(() =>
                {
                    System.Diagnostics.Debug.WriteLine("SMTC: Previous Requested");
                    _playService.PlayPreviousTrack();
                });
            };
        }

        /// <summary>
        /// Восстанавливает последний выбранный плейлист и трек
        /// </summary>
        private async Task RestoreLastPlaylistAndTrackAsync()
        {
            // Загружаем последний выбранный плейлист
            int? lastPlaylistId = DatabaseService.GetLastPlaylistId();
            if (lastPlaylistId.HasValue)
            {
                var playlist = MusicLibrary.Instance.Playlists.FirstOrDefault(p => p.Id == lastPlaylistId.Value);

                if (playlist != null)
                {
                    SelectPlaylist(playlist);
                    MusicLibrary.Instance.PlayingPlaylist = playlist;
                    MusicLibrary.Instance.PlaybackQueue.Clear();
                    foreach (var t in playlist.Tracks)
                    {
                        MusicLibrary.Instance.PlaybackQueue.Add(t);
                    }

                    string lastTrackPath = DatabaseService.GetLastTrackPath();

                    if (!string.IsNullOrEmpty(lastTrackPath))
                    {
                        var lastTrack = playlist.Tracks.FirstOrDefault(t => t.Path == lastTrackPath);
                        if (lastTrack != null)
                        {
                            _playService.LoadTrack(lastTrack);

                            double positionStr = DatabaseService.GetLastTrackPosition();

                            _playService.Seek(positionStr);

                        }
                        else
                        {
                            System.Diagnostics.Debug.WriteLine($"Track with path {lastTrackPath} not found in playlist {playlist.Name}");
                            OnTrackChanged(null);
                        }
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine($"No last track path found for playlist {playlist.Name}");
                        OnTrackChanged(null);
                    }
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"Playlist not found");
                    OnTrackChanged(null);
                }
            }
            else
            {
                System.Diagnostics.Debug.WriteLine($"No last playlist found");
                OnTrackChanged(null);
            }
        }

        private void OnPlaybackPaused(bool isPaused)
        {
            Dispatcher.Invoke(UpdatePlayPauseIconState);
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (_isClosing) return;

            try
            {
                var config = SettingsManager.Instance.System;

                if (config == null || !config.CloseToTray)
                {
                    SaveCurrentState();
                }

                if (config != null && config.CloseToTray)
                {
                    e.Cancel = true;
                    if (this.WindowState == WindowState.Normal)
                    {
                        App.SavedLeft = this.Left;
                        App.SavedTop = this.Top;
                        App.SavedWidth = this.Width;
                        App.SavedHeight = this.Height;
                    }
                    App.SavedState = this.WindowState;
                    Hide();
                    MemoryOptimizer.RunAsync(Dispatcher);
                    return;
                }

                _isClosing = true;
                SetMediaControlsEnabled(false);
                _playService?.Dispose();
                DiscordRpcService.Shutdown();
                LyricsCache.Clear();
            }
            catch (Exception ex)
            {
                App.LogException(ex, "OnClosing");
            }
            finally
            {
                if (!e.Cancel)
                {
                    base.OnClosing(e);
                    Environment.Exit(0);
                }
            }
        }
        public void SaveCurrentState()
        {
            try
            {
                double volume = _playService.Volume;
                double pos = _playService.Position;
                string? path = _playService.CurrentTrack?.Path;
                int? playlistId = MusicLibrary.Instance.CurrentPlaylist?.Id;

                System.Diagnostics.Debug.WriteLine($"[SAVE] Vol: {volume}, Pos: {pos}, Track: {path}");

                DatabaseService.SaveVolume(volume).GetAwaiter().GetResult();
                DatabaseService.SavePosition(pos);

                if (!string.IsNullOrEmpty(path))
                    DatabaseService.SaveLastTrackPath(path).GetAwaiter().GetResult();

                if (playlistId.HasValue)
                    DatabaseService.SaveLastPlaylistId(playlistId.Value).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                App.LogException(ex, "SaveCurrentState");
            }
        }
        private void Close_Click(object sender, RoutedEventArgs e) => Close();
        private void Minimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
            IconHelper.UpdateStateIcon();
        }

        private void Maximize_Click(object sender, RoutedEventArgs e)
        {
            if (WindowState == WindowState.Maximized)
            {
                WindowState = WindowState.Normal;
            }
            else
            {
                WindowState = WindowState.Maximized;
            }
        }
    }
    public partial class MainWindow
    {
        public static readonly DependencyProperty LeftPanelIsOpenProperty =
            DependencyProperty.Register(
                nameof(LeftPanelIsOpen),
                typeof(bool),
                typeof(MainWindow),
                new PropertyMetadata(true));

        public bool LeftPanelIsOpen
        {
            get => (bool)GetValue(LeftPanelIsOpenProperty);
            set => SetValue(LeftPanelIsOpenProperty, value);
        }
    }
}