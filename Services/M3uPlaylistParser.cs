using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using QAMP.Models;

namespace QAMP.Services;

public static class M3uPlaylistParser
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".m3u",
        ".m3u8",
        ".pls",
        ".wpl",
        ".asx",
        ".xspf"
    };

    public static bool IsSupportedPlaylistFile(string path) =>
        SupportedExtensions.Contains(System.IO.Path.GetExtension(path));

    public static Playlist Parse(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        string fullPath = System.IO.Path.GetFullPath(filePath);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException("Playlist file was not found.", fullPath);
        }

        string extension = System.IO.Path.GetExtension(fullPath);
        if (!IsSupportedPlaylistFile(fullPath))
        {
            throw new NotSupportedException($"Playlist format '{extension}' is not supported.");
        }

        Playlist playlist = extension.ToLowerInvariant() switch
        {
            ".m3u" or ".m3u8" => ParseM3u(fullPath),
            ".pls" => ParsePls(fullPath),
            ".wpl" or ".asx" or ".xspf" => ParseXmlPlaylist(fullPath),
            _ => throw new NotSupportedException($"Playlist format '{extension}' is not supported.")
        };

        playlist.Name = string.IsNullOrWhiteSpace(playlist.Name)
            ? System.IO.Path.GetFileNameWithoutExtension(fullPath)
            : playlist.Name.Trim();
        return playlist;
    }

    private static Playlist ParseM3u(string filePath)
    {
        var playlist = new Playlist();
        string? pendingTitle = null;
        string? pendingArtist = null;
        string? pendingDuration = null;
        string? globalArtist = null;

        using var reader = new StreamReader(filePath, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        while (reader.ReadLine() is { } rawLine)
        {
            string line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith('#'))
            {
                if (TryGetTagValue(line, "#PLAYLIST:", out string value))
                {
                    playlist.Name = value;
                }
                else if (TryGetTagValue(line, "#ARTIST:", out value) ||
                         TryGetTagValue(line, "#EXTART:", out value))
                {
                    globalArtist = value;
                }
                else if (TryGetTagValue(line, "#EXTINF:", out value))
                {
                    ParseExtInf(value, out pendingDuration, out pendingArtist, out pendingTitle);
                }
                continue;
            }

            string? resolvedPath = ResolveEntry(filePath, line);
            if (resolvedPath == null)
            {
                continue;
            }

            playlist.Tracks.Add(CreateTrack(
                resolvedPath,
                pendingTitle,
                pendingArtist ?? globalArtist,
                pendingDuration));
            pendingTitle = null;
            pendingArtist = null;
            pendingDuration = null;
        }

        playlist.Description = globalArtist;
        return playlist;
    }

    private static Playlist ParsePls(string filePath)
    {
        var playlist = new Playlist();
        var entries = new SortedDictionary<int, PlsEntry>();

        using var reader = new StreamReader(filePath, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        while (reader.ReadLine() is { } rawLine)
        {
            string line = rawLine.Trim();
            int separator = line.IndexOf('=');
            if (line.Length == 0 || line.StartsWith(';') || separator <= 0)
            {
                continue;
            }

            string key = line[..separator].Trim();
            string value = line[(separator + 1)..].Trim();
            if (key.Equals("Title", StringComparison.OrdinalIgnoreCase))
            {
                playlist.Name = value;
            }
            else if (key.Equals("Artist", StringComparison.OrdinalIgnoreCase))
            {
                playlist.Description = value;
            }
            else if (TryParseIndexedKey(key, "File", out int fileIndex))
            {
                entries.TryGetValue(fileIndex, out PlsEntry? entry);
                entries[fileIndex] = (entry ?? new PlsEntry()) with { File = value };
            }
            else if (TryParseIndexedKey(key, "Title", out int titleIndex))
            {
                entries.TryGetValue(titleIndex, out PlsEntry? entry);
                entries[titleIndex] = (entry ?? new PlsEntry()) with { Title = value };
            }
            else if (TryParseIndexedKey(key, "Length", out int lengthIndex))
            {
                entries.TryGetValue(lengthIndex, out PlsEntry? entry);
                entries[lengthIndex] = (entry ?? new PlsEntry()) with { Duration = ParseDurationSeconds(value) };
            }
        }

        foreach (PlsEntry entry in entries.Values)
        {
            if (string.IsNullOrWhiteSpace(entry.File))
            {
                continue;
            }

            string? resolvedPath = ResolveEntry(filePath, entry.File);
            if (resolvedPath != null)
            {
                playlist.Tracks.Add(CreateTrack(resolvedPath, entry.Title, playlist.Description, entry.Duration));
            }
        }

        return playlist;
    }

    private static Playlist ParseXmlPlaylist(string filePath)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null
        };

        using XmlReader reader = XmlReader.Create(filePath, settings);
        XDocument document = XDocument.Load(reader);
        XElement? root = document.Root;
        var playlist = new Playlist
        {
            Name = GetChildValue(root, "title"),
            Description = GetChildValue(root, "creator") ??
                          GetChildValue(root, "author") ??
                          GetChildValue(root, "artist")
        };

        if (root == null)
        {
            return playlist;
        }

        foreach (XElement element in root.Descendants())
        {
            string? entryPath = element.Name.LocalName.ToLowerInvariant() switch
            {
                "location" => element.Value.Trim(),
                "media" => GetAttributeValue(element, "src"),
                "ref" => GetAttributeValue(element, "href") ?? GetAttributeValue(element, "src"),
                _ => null
            };

            if (string.IsNullOrWhiteSpace(entryPath))
            {
                continue;
            }

            string? resolvedPath = ResolveEntry(filePath, entryPath);
            if (resolvedPath == null)
            {
                continue;
            }

            XElement? trackElement = element.Name.LocalName.Equals("track", StringComparison.OrdinalIgnoreCase)
                ? element
                : element.Parent;
            string? title = GetChildValue(trackElement, "title");
            string? artist = GetChildValue(trackElement, "creator") ??
                             GetChildValue(trackElement, "author") ??
                             GetChildValue(trackElement, "artist");
            string? duration = GetChildValue(trackElement, "duration");

            playlist.Tracks.Add(CreateTrack(resolvedPath, title, artist ?? playlist.Description, duration));
        }

        return playlist;
    }

    private static void ParseExtInf(
        string value,
        out string? duration,
        out string? artist,
        out string? title)
    {
        duration = null;
        artist = null;
        title = null;

        int comma = value.IndexOf(',');
        if (comma < 0)
        {
            title = value.Trim();
            return;
        }

        string durationText = value[..comma].Trim();
        duration = ParseDurationSeconds(durationText);

        title = value[(comma + 1)..].Trim();
        int separator = title.IndexOf(" - ", StringComparison.Ordinal);
        if (separator > 0)
        {
            artist = title[..separator].Trim();
            title = title[(separator + 3)..].Trim();
        }
    }

    private static Track CreateTrack(string path, string? title, string? artist, string? duration)
    {
        Track track = TagReader.ReadTrackFromFile(path) ?? new Track
        {
            Path = path,
            Name = System.IO.Path.GetFileNameWithoutExtension(path),
            Extension = Path.GetExtension(path)
        };
        track.Path = path;

        if (!string.IsNullOrWhiteSpace(title))
        {
            track.Name = title.Trim();
        }

        if (!string.IsNullOrWhiteSpace(artist))
        {
            track.Executor = artist.Trim();
        }

        if (!string.IsNullOrWhiteSpace(duration))
        {
            track.Duration = duration;
        }

        return track;
    }

    private static string? ResolveEntry(string playlistPath, string entry)
    {
        string value = entry.Trim().Trim('"');
        if (value.Length == 0)
        {
            return null;
        }

        if (Uri.TryCreate(value, UriKind.Absolute, out Uri? uri))
        {
            if (uri.IsFile)
            {
                return uri.LocalPath;
            }

            if (uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
                uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return uri.AbsoluteUri;
            }

            if (!System.IO.Path.IsPathRooted(value))
            {
                return null;
            }
        }

        try
        {
            return System.IO.Path.GetFullPath(
                value,
                System.IO.Path.GetDirectoryName(playlistPath)!);
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            return null;
        }
        catch (PathTooLongException)
        {
            return null;
        }
    }

    private static bool TryGetTagValue(string line, string tag, out string value)
    {
        if (line.StartsWith(tag, StringComparison.OrdinalIgnoreCase))
        {
            value = line[tag.Length..].Trim();
            return true;
        }

        value = string.Empty;
        return false;
    }

    private static bool TryParseIndexedKey(string key, string prefix, out int index)
    {
        index = 0;
        return key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
               int.TryParse(key[prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out index);
    }

    private static string? GetChildValue(XElement? element, string localName) =>
        element?.Elements()
            .FirstOrDefault(child => child.Name.LocalName.Equals(localName, StringComparison.OrdinalIgnoreCase))
            ?.Value.Trim();

    private static string? GetAttributeValue(XElement element, string localName) =>
        element.Attributes()
            .FirstOrDefault(attribute => attribute.Name.LocalName.Equals(localName, StringComparison.OrdinalIgnoreCase))
            ?.Value.Trim();

    private static string FormatDuration(TimeSpan duration) =>
        duration.TotalHours >= 1
            ? duration.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
            : duration.ToString(@"m\:ss", CultureInfo.InvariantCulture);

    private static string? ParseDurationSeconds(string value)
    {
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds) &&
            seconds >= 0 &&
            seconds <= TimeSpan.MaxValue.TotalSeconds)
        {
            return FormatDuration(TimeSpan.FromSeconds(seconds));
        }

        return null;
    }

    private sealed record PlsEntry(string? File = null, string? Title = null, string? Duration = null);
}
