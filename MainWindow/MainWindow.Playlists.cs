using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using QAMP.Dialogs;
using QAMP.Models;
using QAMP.Services;
using QAMP.ViewModels;
using static QAMP.Dialogs.NotificationWindow;
using Track = QAMP.Models.Track;

namespace QAMP
{
    public partial class MainWindow
    {
        private static readonly HashSet<string> SupportedExtensions =
        [
            with(StringComparer.OrdinalIgnoreCase),
            ".mp3",
            ".wav",
            ".flac",
            ".m4a",
            ".aac",
            ".ogg",
            ".wma",
            ".ape",
            ".opus",
            ".mpc",
            ".alac"
        ];
        private static readonly string[] SupportedPlaylistExtensions =
        [
            ".m3u",
            ".m3u8",
            ".pls",
            ".wpl",
            ".asx",
            ".xspf"
        ];
        private Playlist? _previousPlaylist;
        private readonly TaskCompletionSource<bool> _initializationCompleted =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task OpenExternalPlaylistFilesAsync(string[] paths)
        {
            await _initializationCompleted.Task;
            await ProcessDroppedPaths(paths);
        }

        private async Task ProcessDroppedPaths(string[] paths)
        {
            string[] playlistFiles = paths.Any(Directory.Exists)
                ? []
                : paths.Where(path => File.Exists(path) && M3uPlaylistParser.IsSupportedPlaylistFile(path))
                    .ToArray();

            if (playlistFiles.Length > 0)
            {
                Cursor = Cursors.Wait;
                try
                {
                    List<Playlist> importedPlaylists = await Task.Run(
                        () => playlistFiles.Select(M3uPlaylistParser.Parse).ToList());
                    List<Track> importedTracks = importedPlaylists
                        .SelectMany(playlist => playlist.Tracks)
                        .ToList();
                    string title = importedPlaylists.Count == 1
                        ? importedPlaylists[0].Name ?? string.Empty
                        : string.Join(", ", importedPlaylists.Select(playlist => playlist.Name));
                    string description = importedPlaylists.Count == 1
                        ? importedPlaylists[0].Description ?? string.Empty
                        : string.Empty;

                    ShowSearchResultsFromM3U(importedTracks, title, description);
                }
                catch (Exception ex)
                {
                    App.LogException(ex, "OpenPlaylistFile");
                    string errorLabel = Application.Current.FindResource("LngError") as string ?? "Error:";
                    await MyToast.ShowAsync($"{errorLabel} {ex.Message}");
                }
                finally
                {
                    Cursor = Cursors.Arrow;
                }

                return;
            }

            if (PlaylistsListBox.SelectedItem is not Playlist selectedPlaylist) return;
            if (MusicLibrary.Instance.CurrentPlaylist == null) return;

            Cursor = Cursors.Wait;

            try
            {
                var allFiles = new List<string>();

                foreach (var path in paths)
                {
                    if (Directory.Exists(path))
                    {
                        var folderFiles = Directory.EnumerateFiles(path, "*.*", SearchOption.AllDirectories)
                            .Where(file => SupportedExtensions.Contains(Path.GetExtension(file)));

                        allFiles.AddRange(folderFiles);
                    }
                    else if (File.Exists(path) && SupportedExtensions.Contains(Path.GetExtension(path)))
                    {
                        allFiles.Add(path);
                    }
                }

                if (allFiles.Count == 0) return;

                var (tracksToAdd, addedCount) = await Task.Run(() =>
                {
                    var readTracks = TagReader.ReadTracksFromFiles([.. allFiles]);

                    var existingPaths = new HashSet<string>(
                        MusicLibrary.Instance.CurrentPlaylist.Tracks.Select(t => t.Path),
                        StringComparer.OrdinalIgnoreCase
                    );

                    var filteredTracks = new List<Track>();
                    var playlistId = MusicLibrary.Instance.CurrentPlaylist.Id;

                    foreach (var track in readTracks)
                    {
                        if (track != null && !existingPaths.Contains(track.Path))
                        {
                            DatabaseService.SaveTrackToPlaylist(playlistId, track);
                            filteredTracks.Add(track);
                        }
                    }

                    return (filteredTracks, filteredTracks.Count);
                });

                if (addedCount > 0)
                {
                    foreach (var track in tracksToAdd)
                    {
                        MusicLibrary.Instance.CurrentPlaylist.Tracks.Add(track);
                    }

                    if (MusicLibrary.Instance.PlayingPlaylist?.Id == selectedPlaylist.Id)
                    {
                        Player.AppendTracksToQueue(tracksToAdd);
                    }

                    if (selectedPlaylist.SortType != TrackSortType.AddedDate)
                    {
                        ApplySort(selectedPlaylist.SortType);
                    }
                    else
                    {
                        TracksDataGrid.ItemsSource = null;
                        TracksDataGrid.ItemsSource = selectedPlaylist.Tracks;
                    }
                    Cursor = Cursors.Arrow;
                    UpdateNextTrackUI();
                    string toastTemplate = Application.Current.FindResource("LngTracksAddedToast") as string ?? "Добавлено \"{0}\" треков";
                    string toastMessage = string.Format(toastTemplate, addedCount);
                    await MyToast.ShowAsync(toastMessage);
                }
            }
            catch (Exception ex)
            {
                App.LogException(ex, "ProcessDroppedPaths");
                Cursor = Cursors.Arrow;
            }
        }
        private void AddMusicButton_Click(object sender, RoutedEventArgs e)
        {
            if (PlaylistsListBox.SelectedItem is Playlist selectedPlaylist)
            {
                string filesTemplate = Application.Current.TryFindResource("LngMenuAddFilesTo") as string
                                       ?? "Добавить файлы в \"{0}\"";
                string folderTemplate = Application.Current.TryFindResource("LngMenuAddFolderTo") as string
                                        ?? "Добавить папку в \"{0}\"";

                MenuAddFilesPlaylist.Header = string.Format(filesTemplate, selectedPlaylist.Name);
                MenuAddFolderPlaylist.Header = string.Format(folderTemplate, selectedPlaylist.Name);

                MenuAddFilesPlaylist.Visibility = Visibility.Visible;
                MenuAddFolderPlaylist.Visibility = Visibility.Visible;
            }
            else
            {
                MenuAddFilesPlaylist.Visibility = Visibility.Collapsed;
                MenuAddFolderPlaylist.Visibility = Visibility.Collapsed;
            }

            AddMusicMenu.PlacementTarget = sender as Button;
            AddMusicMenu.IsOpen = true;
        }

        private void AddFilesToPlaylist_Click(object sender, RoutedEventArgs e) => AddFilesToCurrentPlaylist();
        private void AddFolderToPlaylist_Click(object sender, RoutedEventArgs e) => AddFolderToCurrentPlaylist();

        private async void AddFolderToCurrentPlaylist()
        {
            if (PlaylistsListBox.SelectedItem is not Playlist) return;
            if (MusicLibrary.Instance.CurrentPlaylist == null) return;

            var folderDialog = new OpenFolderDialog { Multiselect = true };
            if (folderDialog.ShowDialog() == true)
            {
                await ProcessDroppedPaths([folderDialog.FolderName]);
            }
        }
        private async void AddFilesToCurrentPlaylist()
        {
            if (PlaylistsListBox.SelectedItem is not Playlist selectedPlaylist) return;

            string musicExtensionsPattern = string.Join(
                ";",
                SupportedExtensions.Select(ext => $"*{ext}"));
            string playlistExtensionsPattern = string.Join(
                ";",
                SupportedPlaylistExtensions.Select(ext => $"*{ext}"));

            var openFileDialog = new OpenFileDialog
            {
                Multiselect = true,
                Filter = $"Music Files|{musicExtensionsPattern}|Playlist Files|{playlistExtensionsPattern}"
            };
            if (openFileDialog.ShowDialog() == true)
            {
                await ProcessDroppedPaths(openFileDialog.FileNames);
            }
        }
        private async void RemoveFromPlaylist_Click(object sender, RoutedEventArgs e)
        {
            var selectedPlaylist = Library.CurrentPlaylist;
            if (selectedPlaylist == null)
            {
                string message = Application.Current.Resources["LngSelectPlaylistFirst"] as string ?? "Сначала выберите плейлист";
                await MyToast.ShowAsync(message);
                return;
            }

            var selectedTracks = TracksDataGrid.SelectedItems.Cast<Track>().ToList();

            if (selectedTracks.Count > 0)
            {
                string trackName = selectedTracks.Count == 1
                    ? $"\"{selectedTracks[0].Name}\""
                    : $"{selectedTracks.Count} " + (Application.Current.Resources["LngTitlePlaylist"] as string ?? "треков");

                var confirmMessage = (Application.Current.Resources["LngRemoveFromPlaylistConfirm"] as string ?? "Удалить \"{0}\" из плейлиста \"{1}\"?")
                    .Replace("{0}", trackName)
                    .Replace("{1}", selectedPlaylist.Name);

                var result = NotificationWindow.Show(
                    confirmMessage,
                    this,
                    NotificationMode.Confirm);

                if (result == true)
                {
                    int[] trackIds = [.. selectedTracks.Select(track => track.Id)];
                    try
                    {
                        await Task.Run(() =>
                            DatabaseService.RemoveTracksFromPlaylist(
                                selectedPlaylist.Id,
                                trackIds,
                                deleteUnusedTracks: true));

                        var removedTrackIds = trackIds.ToHashSet();
                        selectedPlaylist.ReplaceTracks(
                            selectedPlaylist.Tracks.Where(track => !removedTrackIds.Contains(track.Id)));

                        RemoveTracksFromPlaybackQueue(selectedPlaylist.Id, trackIds);
                        if (Library.CurrentPlaylist?.Id == selectedPlaylist.Id)
                        {
                            TracksDataGrid.ItemsSource = selectedPlaylist.Tracks;
                        }
                        UpdateNextTrackUI();
                    }
                    catch (Exception ex)
                    {
                        string errorMessage = Application.Current.TryFindResource("LngError") as string ?? "Error";
                        App.LogException(ex, "RemoveTracksFromPlaylist");
                        NotificationWindow.Show($"{errorMessage} {ex.Message}", this);
                    }
                }
            }
        }

        private T? FindVisualChild<T>(DependencyObject parent, string name) where T : FrameworkElement
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T element && element.Name == name)
                    return element;

                var result = FindVisualChild<T>(child, name);
                if (result != null)
                    return result;
            }
            return null;
        }
        // ?
        private void PlaylistsListBox_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (Mouse.RightButton == MouseButtonState.Pressed)
            {
                return;
            }
            if (_previousPlaylist != null)
            {
                var scrollViewer = FindVisualChild<ScrollViewer>(TracksDataGrid);
                if (scrollViewer != null)
                {
                    _previousPlaylist.CachedScrollOffset = scrollViewer.VerticalOffset;
                }
            }

            if (PlaylistsListBox.SelectedItem is Playlist selected)
            {
                _previousPlaylist = selected;
                selected.Tracks.CollectionChanged += CurrentPlaylistTracks_CollectionChanged;
                MusicLibrary.Instance.CurrentPlaylist = selected;

                ApplySort(selected.SortType);

                if (selected.IsSystemPlaylist || selected.CoverImage == null)
                {
                    UpdateUpperPanelGradientForFavorites();
                }
                else
                {
                    var bitmap = CoverImageCacheService.GetImage(
                        $"playlist_{selected.Id}",
                        selected.CoverImage,
                        200);

                    if (bitmap != null)
                    {
                        UpdateUpperPanelGradient(bitmap);
                    }
                    else
                    {
                        UpdateUpperPanelGradientForFavorites();
                    }
                }

                if (Player.CurrentTrack != null)
                {
                    UpdateFavoriteIcon(Player.CurrentTrack);
                    UpdatePlayPauseIconState();
                    UpdateShuffleUI();
                }

                Dispatcher.BeginInvoke(() =>
                {
                    ScrollViewer? scrollViewer = FindVisualChild<ScrollViewer>(TracksDataGrid);
                    scrollViewer?.ScrollToVerticalOffset(selected.CachedScrollOffset);
                }, System.Windows.Threading.DispatcherPriority.Loaded);
            }
        }
        private void CurrentPlaylistTracks_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            if (Library.CurrentPlaylist != null)
            {
                RefreshPlaylistNumbers([.. Library.CurrentPlaylist.Tracks]);
            }
        }
    }
}
