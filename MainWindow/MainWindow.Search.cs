using System.Windows;
using System.Windows.Input;
using QAMP.Models;
using QAMP.ViewModels;

namespace QAMP;

public partial class MainWindow
{
    private void SearchButton_Click(object sender, RoutedEventArgs e)
    {
        PerformSearch();
    }
    private void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Return)
        {
            PerformSearch();
            e.Handled = true;
        }

        if (e.Key == Key.Escape)
        {
            ReturnToPrevPlaylist(true);
            e.Handled = true;
        }
    }

    private async void PerformSearch()
    {
        string searchQuery = SearchBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(searchQuery))
        {
            string message = Application.Current.Resources["LngEnterTextToSearch"] as string ?? "Please enter text to search";
            await MyToast.ShowAsync(message);
            return;
        }

        List<Track> results = await Task.Run(() =>
        {
            string query = searchQuery.ToLowerInvariant();
            List<Track> matchedTracks = [];
            HashSet<string> seenPaths = [];

            foreach (Playlist playlist in ViewModels.MusicLibrary.Instance.Playlists)
            {
                foreach (Track track in playlist.Tracks)
                {
                    if (seenPaths.Contains(track.Path)) continue;

                    if ((track.Name?.Contains(query, StringComparison.OrdinalIgnoreCase) == true) ||
                        (track.Executor?.Contains(query, StringComparison.OrdinalIgnoreCase) == true) ||
                        (track.Album?.Contains(query, StringComparison.OrdinalIgnoreCase) == true) ||
                        (track.Genre?.Contains(query, StringComparison.OrdinalIgnoreCase) == true))
                    {
                        seenPaths.Add(track.Path);
                        matchedTracks.Add(track);
                    }
                }
            }

            return matchedTracks;
        });

        ShowSearchResults(results, searchQuery);
    }
    private async void ShowSearchResults(List<Track> results, string searchQuery)
    {
        if (results.Count == 0)
        {
            string message = Application.Current.Resources["LngNoResultsFound"] as string ?? "No results found";
            await MyToast.ShowAsync(message);
            return;
        }

        PlaylistRS.Visibility = Visibility.Collapsed;

        string namePL = Application.Current.FindResource("LngSearchResults") as string ?? "Результаты поиска";

        string descriptionTemplate = Application.Current.FindResource("LngSearchDescription") as string
                                     ?? "По запросу: \"{0}\" найдено \"{1}\" треков";

        string formattedDescription = string.Format(descriptionTemplate, searchQuery, results.Count);
        var searchPlaylist = new Playlist
        {
            Name = namePL,
            Description = formattedDescription,
            Id = -9999,
            Tracks = [with(results)],
        };
        ViewModels.MusicLibrary.Instance.CurrentPlaylist = searchPlaylist;
        TracksDataGrid.ItemsSource = searchPlaylist.Tracks;
    }
    private void ClearSearchButton_Click(object sender, RoutedEventArgs e)
    {
        ReturnToPrevPlaylist(true);
    }
    private void ReturnToPrevPlaylist(bool isNeedToClearSearchBox)
    {
        if (isNeedToClearSearchBox == true)
        {
            SearchBox.Clear();
            PlaylistRS.Visibility = Visibility.Visible;

        }
        var playlists = MusicLibrary.Instance.Playlists;
        Playlist? previousPlaylist = _previousPlaylist == null
            ? null
            : playlists.FirstOrDefault(playlist => playlist.Id == _previousPlaylist.Id);
        Playlist? targetPlaylist = previousPlaylist
            ?? playlists.FirstOrDefault(static playlist => playlist.Id == 0)
            ?? playlists.FirstOrDefault();

        if (targetPlaylist != null)
        {
            _previousPlaylist = targetPlaylist;
            SelectPlaylist(targetPlaylist);
            MusicLibrary.Instance.CurrentPlaylist = targetPlaylist;
            TracksDataGrid.ItemsSource = targetPlaylist.Tracks;
        }
        else
        {
            _previousPlaylist = null;
            MusicLibrary.Instance.CurrentPlaylist = null;
            TracksDataGrid.ItemsSource = null;
        }
    }
}