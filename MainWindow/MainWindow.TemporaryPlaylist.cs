using System.Windows;
using QAMP.Models;
using QAMP.Services;

namespace QAMP;

public partial class MainWindow
{
    
    public async void ShowSearchResultsFromM3U(List<Track> results, string title, string Description)
    {
        if (results.Count == 0)
        {
            string message = Application.Current.Resources["LngNoResultsFound"] as string ?? "No results found";
            await MyToast.ShowAsync(message);
            return;
        }

        string namePL = Application.Current.FindResource("LngSearchResults") as string ?? "Результаты поиска";

        Playlist searchPlaylist = new()
        {
            Name = title ?? namePL,
            Description = Description,
            Id = -10000,
            Tracks = [with(results)],
        };
        RefreshPlaylistNumbers(searchPlaylist.Tracks.ToList());
        ViewModels.MusicLibrary.Instance.CurrentPlaylist = searchPlaylist;
        TracksDataGrid.ItemsSource = searchPlaylist.Tracks;
    }
}