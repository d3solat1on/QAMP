namespace QAMP.Windows;

using System.Windows;
using System.Threading.Tasks;
using QAMP.Models;

public partial class ShowInfoPlaylist : Window
{
    private readonly Playlist _playlist = null!;

    public ShowInfoPlaylist()
    {
        InitializeComponent();
        MouseLeftButtonDown += (s, e) =>
        {
            if (e.LeftButton == System.Windows.Input.MouseButtonState.Pressed)
                DragMove();
        };
    }

    public ShowInfoPlaylist(Playlist playlist) : this()
    {
        _playlist = playlist;
        DataContext = playlist;
        ChangeTitle();
        ChangeDescription();
        LoadDurationAsync();
    }
    private void ChangeTitle()
    {
        if (!_playlist.IsSystemPlaylist)
        {
            NameTextBlock.Text = _playlist.Name;
            return;
        }
        
        string fallback = "Failed to retrieve data";

        string? resourceKey = _playlist.Id == SystemPlaylistIds.Favorites
            ? "LngFavoritesPlaylist"
            : _playlist.DynamicType switch
            {
                DynamicPlaylistType.Top50Tracks => "LngTop50Tracks",
                DynamicPlaylistType.TracksWithoutListening => "LngTrackWithoutListening",
                _ => null
            };

        NameTextBlock.Text = resourceKey is not null
            ? GetLocalizedResource(resourceKey, fallback)
            : _playlist.Name;
    }

    private void ChangeDescription()
    {
        if (!_playlist.IsSystemPlaylist)
        {
            DescriptionTextBlock.Text = _playlist.Description;
            return;
        }

        string fallback = "Failed to retrieve data";

        string? resourceKey = _playlist.Id == SystemPlaylistIds.Favorites
            ? "LngFavoritesDescription"
            : _playlist.DynamicType switch
            {
                DynamicPlaylistType.Top50Tracks => "LngDescriptionTop50Tracks",
                DynamicPlaylistType.TracksWithoutListening => "LngDescriptionTracksWithoutListening",
                _ => null
            };

        DescriptionTextBlock.Text = resourceKey is not null
            ? GetLocalizedResource(resourceKey, fallback)
            : fallback;
    }
    private static string GetLocalizedResource(string resourceKey, string fallback)
    {
        return Application.Current?.TryFindResource(resourceKey) as string ?? fallback;
    }
    private void LoadDurationAsync()
    {

        TotalDurationValueTextBlock?.Text = "...";

        Task.Run(() =>
        {
            string formattedDuration = _playlist.TotalDurationDisplay;

            Dispatcher.Invoke(() =>
            {
                TotalDurationValueTextBlock?.Text = formattedDuration;
            });
        });
    }

    private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Escape)
        {
            Close();
        }
    }


    public void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}