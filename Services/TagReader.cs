using System.IO;
using QAMP.Models;
using File = System.IO.File;

namespace QAMP.Services
{
    public static class TagReader
    {
        private static readonly ParallelOptions _scanParallelOptions = new()
        {
            MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 2, 6)
        };
        public static Track? ReadTrackFromFile(string filePath)
        {
            if (!File.Exists(filePath)) return null;

            string extension = Path.GetExtension(filePath);
            string cleanExtension = extension.Length > 1 ? extension[1..].ToLowerInvariant() : "unknown";

            try
            {
                using var file = TagLib.File.Create(filePath);

                return new Track
                {
                    Path = Path.GetFullPath(filePath),
                    Name = string.IsNullOrEmpty(file.Tag.Title) ? Path.GetFileNameWithoutExtension(filePath) : file.Tag.Title,
                    Executor = file.Tag.FirstPerformer ?? "Unknown artist",
                    Album = file.Tag.Album ?? "Unknown album",
                    Duration = file.Properties.Duration.ToString(@"mm\:ss"),
                    Bitrate = file.Properties.AudioBitrate,
                    SampleRate = file.Properties.AudioSampleRate,
                    Genre = file.Tag.FirstGenre ?? "Unknown genre",
                    Extension = cleanExtension,
                    Year = (int)file.Tag.Year,
                    TrackNumber = (int)file.Tag.Track,
                    BPM = (int)file.Tag.BeatsPerMinute,
                    AddedDate = DateTime.Now
                };
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error reading {filePath}: {ex.Message}");
                return new Track
                {
                    Name = Path.GetFileNameWithoutExtension(filePath),
                    Path = filePath,
                    Extension = cleanExtension,
                    AddedDate = DateTime.Now
                };
            }
        }

        public static Track? GetFullTrackInfo(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return null;

            try
            {
                string fullPath = Path.GetFullPath(filePath);
                var fileInfo = new FileInfo(fullPath);

                using var file = TagLib.File.Create(fullPath);
                string extension = Path.GetExtension(fullPath);
                string cleanExtension = extension.Length > 1 ? extension[1..].ToUpperInvariant() : "unknown";

                string performers = file.Tag.Performers is { Length: > 0 }
                    ? string.Join(", ", file.Tag.Performers)
                    : "Unknown artist";

                string genres;
                if (file.Tag.Genres is { Length: > 0 })
                {
                    genres = string.Join(", ", file.Tag.Genres);
                }
                else
                {
                    genres = "Unknown genre";
                }
                double durationSeconds = file.Properties.Duration.TotalSeconds;
                int sampleRate = file.Properties.AudioSampleRate;
                long totalSamples;
                if (durationSeconds > 0 && sampleRate > 0)
                {
                    totalSamples = (long)Math.Round(durationSeconds * sampleRate);
                }
                else
                {
                    totalSamples = 0;
                }

                Track track = new()
                {
                    Path = fullPath,
                    Extension = cleanExtension,
                    Name = string.IsNullOrWhiteSpace(file.Tag.Title)
                        ? Path.GetFileNameWithoutExtension(fullPath)
                        : file.Tag.Title,
                    Executor = performers,
                    Album = string.IsNullOrWhiteSpace(file.Tag.Album)
                        ? "Unknown album"
                        : file.Tag.Album,
                    Year = (int)file.Tag.Year,
                    Genre = genres,
                    BPM = (int)file.Tag.BeatsPerMinute,

                    Bitrate = file.Properties.AudioBitrate,
                    SampleRate = file.Properties.AudioSampleRate,
                    Duration = file.Properties.Duration.ToString(@"mm\:ss"),
                    Channels = file.Properties.AudioChannels > 1 ? "Stereo" : "Mono",
                    Description = file.Properties.Description,
                    BitsPerSample = file.Properties.BitsPerSample,

                    Comment = file.Tag.Comment ?? "",
                    Lyrics = string.IsNullOrWhiteSpace(file.Tag.Lyrics)
                        ? "Lyrics are missing"
                        : file.Tag.Lyrics,
                    TrackNumber = (int)file.Tag.Track,
                    TrackCount = (int)file.Tag.TrackCount,
                    DiscNumber = (int)file.Tag.Disc,
                    DiscCount = (int)file.Tag.DiscCount,
                    Composer = string.IsNullOrWhiteSpace(file.Tag.FirstComposer)
                        ? "Unknown composer"
                        : file.Tag.FirstComposer,
                    AlbumArtist = file.Tag.FirstAlbumArtist ?? "N/A",
                    Copyright = file.Tag.Copyright ?? "N/A",
                    Grouping = file.Tag.Grouping ?? "N/A",
                    Conductor = file.Tag.Conductor ?? "N/A",
                    ISRC = file.Tag.ISRC ?? "N/A",
                    FileCreatedDate = fileInfo.Exists ? fileInfo.CreationTime : null,
                    FileLastModified = fileInfo.Exists ? fileInfo.LastWriteTime : null,
                    TotalSamples = totalSamples,
                    AddedDate = DateTime.Now
                };

                if (file.Tag.Pictures is { Length: > 0 })
                {
                    track.CoverImage = file.Tag.Pictures[0].Data.Data;
                }
#if DEBUG
                if (file.GetTag(TagLib.TagTypes.Id3v2) is TagLib.Id3v2.Tag id3v2)
                {
                    foreach (var frame in id3v2.GetFrames())
                    {
                        System.Diagnostics.Debug.WriteLine($"ID3v2 Frame {frame.FrameId}: {frame}");
                    }
                }
                if (file.GetTag(TagLib.TagTypes.Xiph) is TagLib.Ogg.XiphComment xiph)
                {
                    foreach (string field in xiph)
                    {
                        System.Diagnostics.Debug.WriteLine($"Xiph {field}: {string.Join(", ", xiph.GetField(field))}");
                    }
                }
#endif
                return track;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error reading tags: {ex.Message}");
                return null;
            }
        }

        public static Track[] ReadTracksFromFiles(string[] filePaths)
        {
            if (filePaths == null || filePaths.Length == 0)
                return [];

            var tracksList = new System.Collections.Concurrent.ConcurrentBag<Track>();

            Parallel.ForEach(filePaths, _scanParallelOptions, filePath =>
            {
                var track = ReadTrackFromFile(filePath);
                if (track != null)
                {
                    tracksList.Add(track);
                }
            });

            return [.. tracksList];
        }
    }
}