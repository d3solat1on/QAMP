using System.Globalization;
using Microsoft.Data.Sqlite;
using QAMP.Models;

namespace QAMP.Services;

public sealed record BrokenTrackInfo(
    int Id,
    string Path,
    string Name,
    string Executor,
    IReadOnlyList<string> PlaylistNames);

public partial class DatabaseService
{
    public static bool IncrementTrackPlayCount(int trackId)
    {
        System.Diagnostics.Debug.WriteLine($"[IncrementTrackPlayCount] BEFORE - Attempting to increment PlayCount for Track ID={trackId}");
        try
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();
            using var transaction = connection.BeginTransaction();

            using var updateCommand = connection.CreateCommand();
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = "UPDATE Tracks SET PlayCount = COALESCE(PlayCount, 0) + 1 WHERE Id = $id";
            updateCommand.Parameters.AddWithValue("$id", trackId);
            if (updateCommand.ExecuteNonQuery() == 0)
            {
                transaction.Rollback();
                return false;
            }

            using var historyCommand = connection.CreateCommand();
            historyCommand.Transaction = transaction;
            historyCommand.CommandText = "INSERT INTO TrackPlayHistory (TrackId, PlayedAtUtc) VALUES ($id, $playedAt)";
            historyCommand.Parameters.AddWithValue("$id", trackId);
            historyCommand.Parameters.AddWithValue("$playedAt", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            historyCommand.ExecuteNonQuery();

            RefreshDynamicPlaylistTracks(connection, transaction);
            transaction.Commit();
            StatisticsChanged?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[IncrementTrackPlayCount] ERROR: {ex.Message}");
            App.LogException(ex, "IncrementPlayCount");
            return false;
        }
    }

    public static List<DateTimeOffset> GetTrackPlayHistory(int trackId)
    {
        var playHistory = new List<DateTimeOffset>();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT PlayedAtUtc FROM TrackPlayHistory WHERE TrackId = $id ORDER BY PlayedAtUtc DESC";
        command.Parameters.AddWithValue("$id", trackId);

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            if (DateTimeOffset.TryParse(reader.GetString(0), CultureInfo.InvariantCulture, DateTimeStyles.None, out var playedAt))
            {
                playHistory.Add(playedAt);
            }
        }

        return playHistory;
    }

    public static void UpdateTrackMetadata(Track track)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        var cmd = connection.CreateCommand();
        cmd.CommandText = @"
        UPDATE Tracks
        SET Name = $name,
            Executor = $exec,
            Album = $album,
            Genre = $genre,
            Year = $year,
            TrackNumber = $trackNum,
            BPM = $bpm
        WHERE Path = $path";
        cmd.Parameters.AddWithValue("$name", (object)track.Name ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$exec", (object)track.Executor ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$album", (object)track.Album ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$genre", (object)track.Genre ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$year", track.Year > 0 ? track.Year : DBNull.Value);
        cmd.Parameters.AddWithValue("$trackNum", track.TrackNumber);
        cmd.Parameters.AddWithValue("$bpm", track.BPM);
        cmd.Parameters.AddWithValue("$path", track.Path);
        cmd.ExecuteNonQuery();
    }
    public static List<BrokenTrackInfo> FindBrokenTracks()
    {
        var tracksById = new Dictionary<int, (string Path, string Name, string Executor, HashSet<string> Playlists)>();

        using (var connection = new SqliteConnection(_connectionString))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = @"
                SELECT t.Id, t.Path, t.Name, t.Executor, p.Name
                FROM Tracks t
                LEFT JOIN PlaylistTracks pt ON pt.TrackId = t.Id
                LEFT JOIN Playlists p ON p.Id = pt.PlaylistId
                ORDER BY t.Id, p.Name";

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                int id = reader.GetInt32(0);
                string path = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                string name = reader.IsDBNull(2) ? string.Empty : reader.GetString(2);
                string executor = reader.IsDBNull(3) ? string.Empty : reader.GetString(3);

                if (!tracksById.TryGetValue(id, out var track))
                {
                    track = (path, name, executor, new HashSet<string>());
                    tracksById.Add(id, track);
                }

                if (!reader.IsDBNull(4))
                    track.Playlists.Add(reader.GetString(4));
            }
        }

        return tracksById
            .Where(static entry => !IsFileAccessible(entry.Value.Path))
            .Select(static entry => new BrokenTrackInfo(
                entry.Key,
                entry.Value.Path,
                entry.Value.Name,
                entry.Value.Executor,
                entry.Value.Playlists.OrderBy(static name => name).ToArray()))
            .OrderBy(static track => track.Name)
            .ThenBy(static track => track.Path)
            .ToList();
    }

    public static List<int> DeleteBrokenTracks(IEnumerable<int> trackIds)
    {
        int[] ids = trackIds.Distinct().ToArray();
        if (ids.Length == 0)
            return [];

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();

        using var pathCommand = connection.CreateCommand();
        pathCommand.Transaction = transaction;
        pathCommand.CommandText = "SELECT Path FROM Tracks WHERE Id = $trackId";
        var pathTrackId = pathCommand.Parameters.Add("$trackId", SqliteType.Integer);

        using var historyCommand = connection.CreateCommand();
        historyCommand.Transaction = transaction;
        historyCommand.CommandText = "DELETE FROM TrackPlayHistory WHERE TrackId = $trackId";
        var historyTrackId = historyCommand.Parameters.Add("$trackId", SqliteType.Integer);

        using var playlistCommand = connection.CreateCommand();
        playlistCommand.Transaction = transaction;
        playlistCommand.CommandText = "DELETE FROM PlaylistTracks WHERE TrackId = $trackId";
        var playlistTrackId = playlistCommand.Parameters.Add("$trackId", SqliteType.Integer);

        using var trackCommand = connection.CreateCommand();
        trackCommand.Transaction = transaction;
        trackCommand.CommandText = "DELETE FROM Tracks WHERE Id = $trackId";
        var trackIdParameter = trackCommand.Parameters.Add("$trackId", SqliteType.Integer);

        var deletedIds = new List<int>(ids.Length);
        foreach (int id in ids)
        {
            pathTrackId.Value = id;
            object? pathValue = pathCommand.ExecuteScalar();
            if (pathValue is not string path || IsFileAccessible(path))
                continue;

            historyTrackId.Value = id;
            historyCommand.ExecuteNonQuery();

            playlistTrackId.Value = id;
            playlistCommand.ExecuteNonQuery();

            trackIdParameter.Value = id;
            if (trackCommand.ExecuteNonQuery() > 0)
                deletedIds.Add(id);
        }

        if (deletedIds.Count > 0)
            RefreshDynamicPlaylistTracks(connection, transaction);
        transaction.Commit();
        if (deletedIds.Count > 0)
            StatisticsChanged?.Invoke();

        return deletedIds;
    }

    private static bool IsFileAccessible(string path)
    {
        return System.IO.File.Exists(path);
    }

    public static void DeleteTrackCompletely(int trackId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM TrackPlayHistory WHERE TrackId = $trackId";
        cmd.Parameters.AddWithValue("$trackId", trackId);
        cmd.ExecuteNonQuery();

        cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM PlaylistTracks WHERE TrackId = $trackId";
        cmd.Parameters.AddWithValue("$trackId", trackId);
        cmd.ExecuteNonQuery();

        cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM Tracks WHERE Id = $trackId";
        cmd.Parameters.AddWithValue("$trackId", trackId);
        cmd.ExecuteNonQuery();
    }
}
