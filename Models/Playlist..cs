using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;

namespace QAMP.Models
{
    public enum PlaylistSortOrder
    {
        Manual = 0,             // Ручной порядок (по умолчанию)
        NameAZ = 1,            // По названию (A-Z)
        NameZA = 2,            // По названию (Z-A)
        CreatedDateNewest = 3, // По дате создания (новые сверху)
        CreatedDateOldest = 4,  // По дате создания (старые сверху)
        Custom = 5             // Пользовательский порядок (для ручной сортировки)
    }

    public enum TrackSortType
    {
        AddedDate = 0,          // По дате добавления (по умолчанию)
        AlbumAZ = 1,            // По альбому (A-Z)
        ExecutorAZ = 2,         // По исполнителю (A-Z)
        NameAZ = 3,             // По названию (A-Z)
        CustomOrder = 4,       // Пользовательский порядок
        AddedDateOldest = 5,      // По дате добавления (старые сверху)
    }

    public enum DynamicPlaylistType
    {
        None = 0,
        Top50Tracks = 1,
        TracksWithoutListening = 2
    }

    public class ObservableRangeCollection<T> : ObservableCollection<T>
    {
        public ObservableRangeCollection() { }

        public ObservableRangeCollection(IEnumerable<T> items) : base(items) { }

        public void ReplaceAll(IEnumerable<T> items)
        {
            var replacement = items.ToList();
            CheckReentrancy();
            Items.Clear();
            foreach (var item in replacement)
            {
                Items.Add(item);
            }

            OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
            OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
            OnCollectionChanged(new System.Collections.Specialized.NotifyCollectionChangedEventArgs(
                System.Collections.Specialized.NotifyCollectionChangedAction.Reset));
        }
    }

    public class Playlist : INotifyPropertyChanged
    {
        public bool IsSystemPlaylist { get; set; } //True dlya Favorite
        public bool IsDynamicPlaylist { get; set; }
        public DynamicPlaylistType DynamicType { get; set; }
        public double CachedScrollOffset { get; set; } = 0;
        private string? _name;
        private string? _description;
        private int? _folderId;
        private byte[]? _coverImage;
        private ObservableCollection<Track> _tracks = [];
        public int Id { get; set; }
        public int? FolderId
        {
            get => _folderId;
            set
            {
                if (_folderId == value) return;
                _folderId = value;
                OnPropertyChanged(nameof(FolderId));
            }
        }
        public string? Name
        {
            get => _name;
            set
            {
                _name = value;
                OnPropertyChanged(nameof(Name));
            }
        }

        public string? Description
        {
            get => _description;
            set
            {
                _description = value;
                OnPropertyChanged(nameof(Description));
            }
        }
        private bool _isPinned;
        public bool IsPinned
        {
            get => _isPinned;
            set
            {
                _isPinned = value;
                OnPropertyChanged(nameof(IsPinned));
                OnPropertyChanged(nameof(PinnedDisplay));
            }
        }

        public int SortOrder { get; set; }

        // Тип сортировки треков в плейлисте
        private TrackSortType _sortType = TrackSortType.AddedDate;
        public TrackSortType SortType
        {
            get => _sortType;
            set
            {
                _sortType = value;
                OnPropertyChanged(nameof(SortType));
                OnPropertyChanged(nameof(SortTypeDisplay));
            }
        }

        public byte[]? CoverImage
        {
            get => _coverImage;
            set
            {
                _coverImage = value;
                OnPropertyChanged(nameof(CoverImage));
            }
        }

        // Треки в плейлисте
        public ObservableCollection<Track> Tracks
        {
            get => _tracks;
            set
            {
                if (ReferenceEquals(_tracks, value)) return;
                _tracks.CollectionChanged -= Tracks_CollectionChanged;
                _tracks = value;
                _tracks.CollectionChanged += Tracks_CollectionChanged;
                OnPropertyChanged(nameof(Tracks));
                NotifyTrackCollectionChanged();
            }
        }

        public void ReplaceTracks(IEnumerable<Track> tracks)
        {
            if (Tracks is ObservableRangeCollection<Track> range)
            {
                range.ReplaceAll(tracks);
                return;
            }

            var replacement = tracks.ToList();
            Tracks.Clear();
            foreach (var track in replacement)
            {
                Tracks.Add(track);
            }
        }

        private void Tracks_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            NotifyTrackCollectionChanged();
        }

        private void NotifyTrackCollectionChanged()
        {
            OnPropertyChanged(nameof(TrackCount));
            OnPropertyChanged(nameof(TrackCountDisplay));
            OnPropertyChanged(nameof(TotalDurationDisplay));
            OnPropertyChanged(nameof(Tracks));
        }
        // Дата создания
        private DateTime _createdDate;
        public DateTime CreatedDate
        {
            get => _createdDate;
            set
            {
                _createdDate = value;
                OnPropertyChanged(nameof(CreatedDate));
                OnPropertyChanged(nameof(CreatedDateDisplay));
            }
        }
        public string CreatedDateDisplay => $"{CreatedDate:dd.MM.yyyy HH:mm:ss}";

        public string TrackCountDisplay => $"{Tracks.Count}";

        // Количество треков (для отображения)
        public int TrackCount => Tracks.Count;

        // Общая длительность
        public TimeSpan TotalDuration
        {
            get
            {
                TimeSpan total = TimeSpan.Zero;
                foreach (var track in Tracks)
                {
                    if (string.IsNullOrWhiteSpace(track.Duration)) continue;

                    if (TimeSpan.TryParseExact(track.Duration, @"m\:s", null, out TimeSpan duration) ||
                        TimeSpan.TryParseExact(track.Duration, @"mm\:ss", null, out duration))
                    {
                        total += duration;
                    }
                    else if (TimeSpan.TryParse(track.Duration, out duration))
                    {
                        total += duration;
                    }
                }
                return total;
            }
        }
        public string TotalDurationDisplay => TotalDuration.TotalHours >= 1
            ? $"{(int)TotalDuration.TotalHours}:{TotalDuration.Minutes:D2}:{TotalDuration.Seconds:D2}"
            : TotalDuration.ToString(@"mm\:ss");

        public string PinnedDisplay
        {
            get
            {
                if (IsPinned)
                {
                    string result = (string)Application.Current.FindResource("LngYes");
                    return result;
                }
                else
                {
                    string result = (string)Application.Current.FindResource("LngNo");
                    return result;
                }
            }
        }

        public string SystemPlaylistDisplay
        {
            get
            {
                if (IsSystemPlaylist)
                {
                    string result = (string)Application.Current.FindResource("LngYes");
                    return result;
                }
                else
                {
                    string result = (string)Application.Current.FindResource("LngNo");
                    return result;
                }
            }
        }
        public string DynamicPlaylistDisplay
        {
            get
            {
                if (IsDynamicPlaylist)
                {
                    string result = (string)Application.Current.FindResource("LngYes");
                    return result;
                }
                else
                {
                    string result = (string)Application.Current.FindResource("LngNo");
                    return result;
                }
            }
        }

        public string SortTypeDisplay => SortType switch
        {
            TrackSortType.AddedDate => Application.Current.FindResource("LngSortDateNewest") as string ?? "By date added",
            TrackSortType.AddedDateOldest => Application.Current.FindResource("LngSortDateOldest") as string ?? "By date added (oldest first)",
            TrackSortType.AlbumAZ => Application.Current.FindResource("LngSortAlbumAZ") as string ?? "By album (A-Z)",
            TrackSortType.ExecutorAZ => Application.Current.FindResource("LngSortExecutorAZ") as string ?? "By artist (A-Z)",
            TrackSortType.NameAZ => Application.Current.FindResource("LngSortNameAZ") as string ?? "By title (A-Z)",
            TrackSortType.CustomOrder => Application.Current.FindResource("LngSortCustom") as string ?? "Custom Order",
            _ => SortType.ToString()
        };


        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public Playlist()
        {
            _createdDate = DateTime.Now;
            Tracks = new ObservableRangeCollection<Track>();
        }
    }
    public static class SystemPlaylistIds
    {
        public const string FavoritesName = "Favorites";
        public const int Favorites = 0;
        public const int Top50Tracks = -1;
        public const int TracksWithoutListening = -2;
        public const int FirstGenerated = -3;

        public static bool IsSystemId(int id)
        {
            return id <= 0;
        }
    }
}