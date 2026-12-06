using System.Globalization;
using System.Windows;
using System.Windows.Data;
using QAMP.Models;

namespace QAMP.Converters
{
    public class PlaylistNameLocalizationConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Playlist playlist)
            {
                if (playlist.IsSystemPlaylist)
                {
                    string? resourceKey = playlist.Id == SystemPlaylistIds.Favorites
                        ? "LngFavoritesPlaylist"
                        : playlist.DynamicType switch
                    {
                        DynamicPlaylistType.Top50Tracks => "LngTop50Tracks",
                        DynamicPlaylistType.TracksWithoutListening => "LngTrackWithoutListening",
                        _ => null
                    };

                    return resourceKey is not null
                        ? Application.Current.TryFindResource(resourceKey)?.ToString() ?? playlist.Name ?? string.Empty
                        : playlist.Name ?? string.Empty;
                }

                return playlist.Name ?? string.Empty;
            }

            return value?.ToString() ?? string.Empty;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class PlaylistDescriptionLocalizationConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Playlist playlist)
            {
                if (playlist.IsSystemPlaylist)
                {
                    string? resourceKey = playlist.Id == SystemPlaylistIds.Favorites
                        ? "LngFavoritesDescription"
                        : playlist.DynamicType switch
                    {
                        DynamicPlaylistType.Top50Tracks => "LngDescriptionTop50Tracks",
                        DynamicPlaylistType.TracksWithoutListening => "LngDescriptionTracksWithoutListening",
                        _ => null
                    };

                    return resourceKey is not null
                        ? Application.Current.TryFindResource(resourceKey)?.ToString() ?? playlist.Description ?? string.Empty
                        : playlist.Description ?? string.Empty;
                }
                return playlist.Description ?? string.Empty;
            }
            return string.Empty;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}