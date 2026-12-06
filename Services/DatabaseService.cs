using System.IO;
using Microsoft.Data.Sqlite;
using QAMP.Models;

namespace QAMP.Services;

public partial class DatabaseService
{
    public static event Action? StatisticsChanged;
    private static readonly string _connectionString = $"Data Source={AppDataManager.DatabasePath}";
    public static string DatabasePath => AppDataManager.DatabasePath;

    public static void EnsureDatabaseCreated()
    {
        AppDataManager.EnsureAppDataFolderExists();

        if (!File.Exists(AppDataManager.DatabasePath))
        {
            InitializeDatabase();
        }
        else
        {
            MigrateDatabase();
            PerformDatabaseMigration();
        }
    }
    public static void InitializeDatabase()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        var cmd = connection.CreateCommand();

        cmd.CommandText = @"
        CREATE TABLE IF NOT EXISTS Settings_V2(
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            LastTrackPath TEXT,
            LastTrackPosition DOUBLE,
            Volume DOUBLE,
            LastPlaylistId INTEGER
        );
        CREATE TABLE IF NOT EXISTS Playlists (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Name TEXT NOT NULL,
            Description TEXT,
            CoverImage BLOB, 
            CreatedDate TEXT,
            IsPinned INTEGER DEFAULT 0,
            SortOrder INTEGER DEFAULT 0,
            SortType INTEGER DEFAULT 0,
            IsSystemPlaylist INTEGER DEFAULT 0,
            IsDynamicPlaylist INTEGER DEFAULT 0,
            DynamicPlaylistType INTEGER DEFAULT 0,
            FolderId INTEGER DEFAULT NULL
        );
        CREATE TABLE IF NOT EXISTS Tracks (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Path TEXT UNIQUE,
            Name TEXT,
            Executor TEXT,
            Duration TEXT,
            Album TEXT,
            Genre TEXT,
            Bitrate INTEGER,
            SampleRate INTEGER,
            Year INTEGER,
            TrackNumber INTEGER DEFAULT 0,
            PlayCount INTEGER DEFAULT 0,
            BPM INTEGER DEFAULT 0
        );
        CREATE TABLE IF NOT EXISTS PlaylistTracks (
            PlaylistId INTEGER,
            TrackId INTEGER,
            AddedDate TEXT,
            OrderIndex INTEGER DEFAULT 0,
            FOREIGN KEY(PlaylistId) REFERENCES Playlists(Id) ON DELETE CASCADE,
            FOREIGN KEY(TrackId) REFERENCES Tracks(Id) ON DELETE CASCADE
        );";
        cmd.ExecuteNonQuery();

        System.Diagnostics.Debug.WriteLine($"Database initialized: {AppDataManager.DatabasePath}");

        PerformDatabaseMigration();
    }
    /// <summary>
    /// Проверяет наличие недостающих колонок и добавляет их при необходимости
    /// </summary>
    private static void MigrateDatabase()
    {
        try
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();

            EnsureTrackPlayHistoryTable(connection);
            EnsurePlaylistFoldersTable(connection);
            EnsureSettingsV2Table(connection);

            MigratePlaylistsTable(connection);
            MigratePlaylistTracksTable(connection);
            MigrateTracksTable(connection);

            RepairPlaylistTrackDates(connection);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error during DB migration: {ex.Message}");
        }
    }
    private static void MigratePlaylistsTable(SqliteConnection connection)
    {
        var playlistColumns = GetTableColumns(connection, "Playlists");

        var columnsToAdd = new Dictionary<string, string>
    {
        { "IsPinned", "INTEGER DEFAULT 0" },
        { "SortOrder", "INTEGER DEFAULT 0" },
        { "SortType", "INTEGER DEFAULT 0" },
        { "CreatedDate", "TEXT" },
        { "IsSystemPlaylist", "INTEGER DEFAULT 0" },
        { "IsDynamicPlaylist", "INTEGER DEFAULT 0" },
        { "DynamicPlaylistType", "INTEGER DEFAULT 0" },
        { "FolderId", "INTEGER DEFAULT NULL" }
    };

        foreach (var column in columnsToAdd)
        {
            if (!playlistColumns.Contains(column.Key))
            {
                AddColumn(connection, "Playlists", column.Key, column.Value);
            }
        }
    }

    private static void MigratePlaylistTracksTable(SqliteConnection connection)
    {
        var columns = GetTableColumns(connection, "PlaylistTracks");

        if (!columns.Contains("AddedDate"))
            AddColumn(connection, "PlaylistTracks", "AddedDate", "TEXT");

        if (!columns.Contains("OrderIndex"))
            AddColumn(connection, "PlaylistTracks", "OrderIndex", "INTEGER DEFAULT 0");

        ReindexPlaylistTrackOrder(connection);
    }

    private static void MigrateTracksTable(SqliteConnection connection)
    {
        var columns = GetTableColumns(connection, "Tracks");

        if (!columns.Contains("TrackNumber"))
            AddColumn(connection, "Tracks", "TrackNumber", "INTEGER DEFAULT 0");

        if (!columns.Contains("PlayCount"))
            AddColumn(connection, "Tracks", "PlayCount", "INTEGER DEFAULT 0");

        if (!columns.Contains("BPM"))
            AddColumn(connection, "Tracks", "BPM", "INTEGER DEFAULT 0");
    }


    private static HashSet<string> GetTableColumns(SqliteConnection connection, string tableName)
    {
        var columns = new HashSet<string>();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"PRAGMA table_info({tableName})";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            columns.Add(reader.GetString(1));
        }
        return columns;
    }

    private static void AddColumn(SqliteConnection connection, string tableName, string columnName, string type)
    {
        System.Diagnostics.Debug.WriteLine($"Adding column {columnName} to {tableName}...");
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"ALTER TABLE {tableName} ADD COLUMN {columnName} {type}";
        cmd.ExecuteNonQuery();
    }

    private static void RepairPlaylistTrackDates(SqliteConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
        UPDATE PlaylistTracks
        SET AddedDate = COALESCE(
            (SELECT NULLIF(CreatedDate, '') FROM Playlists WHERE Id = PlaylistTracks.PlaylistId),
            strftime('%Y-%m-%d %H:%M:%S', 'now'))
        WHERE AddedDate IS NULL
            OR trim(AddedDate) = ''
            OR AddedDate LIKE '0001-%'";

        int repaired = cmd.ExecuteNonQuery();
        if (repaired > 0)
            System.Diagnostics.Debug.WriteLine($"Repaired {repaired} playlist track added dates.");
    }
    private static void EnsurePlaylistFoldersTable(SqliteConnection connection)
    {
        var cmd = connection.CreateCommand();
        cmd.CommandText = @"
            CREATE TABLE IF NOT EXISTS PlaylistFolders (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Title TEXT NOT NULL,
                IsExpanded INTEGER DEFAULT 1,
                IsPinned INTEGER DEFAULT 0
            );
        ";
        cmd.ExecuteNonQuery();
    }
    private static void EnsureSettingsV2Table(SqliteConnection connection)
    {
        var cmd = connection.CreateCommand();
        cmd.CommandText = @"
        CREATE TABLE IF NOT EXISTS Settings_V2 (
            Id INTEGER PRIMARY KEY CHECK (Id = 1),
            LastTrackPath TEXT,
            LastTrackPosition DOUBLE,
            Volume DOUBLE,
            LastPlaylistId INTEGER
        );
        
        INSERT OR IGNORE INTO Settings_V2 (Id, Volume, LastTrackPosition, LastTrackPath, LastPlaylistId) 
        VALUES (1, 0.5, 0, '', -1);
    ";
        cmd.ExecuteNonQuery();
    }
    private static void EnsureTrackPlayHistoryTable(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = @"
            CREATE TABLE IF NOT EXISTS TrackPlayHistory (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                TrackId INTEGER NOT NULL,
                PlayedAtUtc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS IX_TrackPlayHistory_TrackId_PlayedAtUtc
                ON TrackPlayHistory (TrackId, PlayedAtUtc);";
        command.ExecuteNonQuery();
    }

    private static void PerformDatabaseMigration()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        EnsureTrackPlayHistoryTable(connection);
        EnsurePlaylistFoldersTable(connection);
        EnsureSettingsV2Table(connection);

        try
        {
            var columns = GetTableColumns(connection, "Playlists");
            if (!columns.Contains("IsSystemPlaylist"))
            {
                System.Diagnostics.Debug.WriteLine("Column IsSystemPlaylist not found, adding...");
                AddColumn(connection, "Playlists", "IsSystemPlaylist", "INTEGER DEFAULT 0");
                System.Diagnostics.Debug.WriteLine("Column IsSystemPlaylist added successfully");
            }
            if (!columns.Contains("IsDynamicPlaylist"))
            {
                AddColumn(connection, "Playlists", "IsDynamicPlaylist", "INTEGER DEFAULT 0");
            }
            if (!columns.Contains("DynamicPlaylistType"))
            {
                AddColumn(connection, "Playlists", "DynamicPlaylistType", "INTEGER DEFAULT 0");
            }

            using var backfillCommand = connection.CreateCommand();
            backfillCommand.CommandText = @"
                UPDATE Playlists
                SET DynamicPlaylistType = CASE
                    WHEN Name = $top50Name THEN $top50Type
                    WHEN Name = $unlistenedName THEN $unlistenedType
                    ELSE 0
                END
                WHERE (IsSystemPlaylist = 1 OR IsDynamicPlaylist = 1)
                    AND DynamicPlaylistType = 0";
            backfillCommand.Parameters.AddWithValue("$top50Name", Top50PlaylistName);
            backfillCommand.Parameters.AddWithValue("$unlistenedName", TracksWithoutListeningPlaylistName);
            backfillCommand.Parameters.AddWithValue("$top50Type", (int)DynamicPlaylistType.Top50Tracks);
            backfillCommand.Parameters.AddWithValue("$unlistenedType", (int)DynamicPlaylistType.TracksWithoutListening);
            backfillCommand.ExecuteNonQuery();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error during migration: {ex.Message}");
        }

        MigrateSystemPlaylistIds(connection);
    }

    private static void MigrateSystemPlaylistIds(SqliteConnection connection)
    {
        using var transaction = connection.BeginTransaction();
        using (var deferCommand = connection.CreateCommand())
        {
            deferCommand.Transaction = transaction;
            deferCommand.CommandText = "PRAGMA defer_foreign_keys = ON";
            deferCommand.ExecuteNonQuery();
        }

        using (var clearLegacySentinelCommand = connection.CreateCommand())
        {
            clearLegacySentinelCommand.Transaction = transaction;
            clearLegacySentinelCommand.CommandText = @"
                UPDATE Settings_V2
                SET LastPlaylistId = NULL
                WHERE LastPlaylistId = -1
                    AND NOT EXISTS (SELECT 1 FROM Playlists WHERE Id = -1)";
            clearLegacySentinelCommand.ExecuteNonQuery();
        }

        var systemPlaylists = new List<(int Id, string Name, DynamicPlaylistType Type)>();
        using (var selectCommand = connection.CreateCommand())
        {
            selectCommand.Transaction = transaction;
            selectCommand.CommandText = @"
                SELECT Id, Name, DynamicPlaylistType
                FROM Playlists
                WHERE Id > 0 AND (IsSystemPlaylist = 1 OR IsDynamicPlaylist = 1)
                ORDER BY Id";

            using var reader = selectCommand.ExecuteReader();
            while (reader.Read())
            {
                systemPlaylists.Add((
                    reader.GetInt32(0),
                    reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                    reader.IsDBNull(2) ? DynamicPlaylistType.None : (DynamicPlaylistType)reader.GetInt32(2)));
            }
        }

        foreach (var playlist in systemPlaylists)
        {
            int? preferredId = GetPreferredSystemPlaylistId(playlist.Name, playlist.Type);
            int newId = GetAvailableSystemPlaylistId(connection, transaction, preferredId);

            using var updatePlaylistCommand = connection.CreateCommand();
            updatePlaylistCommand.Transaction = transaction;
            updatePlaylistCommand.CommandText = @"
                UPDATE Playlists
                SET Id = $newId, IsSystemPlaylist = 1
                WHERE Id = $oldId";
            updatePlaylistCommand.Parameters.AddWithValue("$newId", newId);
            updatePlaylistCommand.Parameters.AddWithValue("$oldId", playlist.Id);
            updatePlaylistCommand.ExecuteNonQuery();

            using var updateTracksCommand = connection.CreateCommand();
            updateTracksCommand.Transaction = transaction;
            updateTracksCommand.CommandText = "UPDATE PlaylistTracks SET PlaylistId = $newId WHERE PlaylistId = $oldId";
            updateTracksCommand.Parameters.AddWithValue("$newId", newId);
            updateTracksCommand.Parameters.AddWithValue("$oldId", playlist.Id);
            updateTracksCommand.ExecuteNonQuery();

            using var updateSettingsCommand = connection.CreateCommand();
            updateSettingsCommand.Transaction = transaction;
            updateSettingsCommand.CommandText = "UPDATE Settings_V2 SET LastPlaylistId = $newId WHERE LastPlaylistId = $oldId";
            updateSettingsCommand.Parameters.AddWithValue("$newId", newId);
            updateSettingsCommand.Parameters.AddWithValue("$oldId", playlist.Id);
            updateSettingsCommand.ExecuteNonQuery();
        }

        using (var normalizeCommand = connection.CreateCommand())
        {
            normalizeCommand.Transaction = transaction;
            normalizeCommand.CommandText = "UPDATE Playlists SET IsSystemPlaylist = 1 WHERE Id <= 0";
            normalizeCommand.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    private static int? GetPreferredSystemPlaylistId(string name, DynamicPlaylistType type)
    {
        return type switch
        {
            DynamicPlaylistType.Top50Tracks => SystemPlaylistIds.Top50Tracks,
            DynamicPlaylistType.TracksWithoutListening => SystemPlaylistIds.TracksWithoutListening,
            _ when name == SystemPlaylistIds.FavoritesName => SystemPlaylistIds.Favorites,
            _ when name == Top50PlaylistName => SystemPlaylistIds.Top50Tracks,
            _ when name == TracksWithoutListeningPlaylistName => SystemPlaylistIds.TracksWithoutListening,
            _ => null
        };
    }

    private static int GetAvailableSystemPlaylistId(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int? preferredId = null)
    {
        if (preferredId.HasValue)
        {
            if (!SystemPlaylistIds.IsSystemId(preferredId.Value))
                throw new ArgumentOutOfRangeException(nameof(preferredId), "System playlist IDs must be non-positive.");

            if (!PlaylistIdExists(connection, transaction, preferredId.Value))
                return preferredId.Value;
        }

        using var minimumCommand = connection.CreateCommand();
        minimumCommand.Transaction = transaction;
        minimumCommand.CommandText = "SELECT MIN(Id) FROM Playlists WHERE Id < 0";
        object? minimumResult = minimumCommand.ExecuteScalar();

        int candidate = minimumResult is long minimumId
            ? Math.Min(SystemPlaylistIds.FirstGenerated, checked((int)minimumId - 1))
            : SystemPlaylistIds.FirstGenerated;

        while (PlaylistIdExists(connection, transaction, candidate))
            candidate = checked(candidate - 1);

        return candidate;
    }

    private static bool PlaylistIdExists(SqliteConnection connection, SqliteTransaction transaction, int id)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT EXISTS(SELECT 1 FROM Playlists WHERE Id = $id)";
        command.Parameters.AddWithValue("$id", id);
        return Convert.ToInt32(command.ExecuteScalar()) != 0;
    }

    private static bool ColumnExists(SqliteConnection connection, string tableName, string columnName)
    {
        try
        {
            var cmd = connection.CreateCommand();
            cmd.CommandText = $"PRAGMA table_info({tableName})";
            using var reader = cmd.ExecuteReader();

            while (reader.Read())
            {
                string name = reader.GetString(1);
                if (name == columnName)
                    return true;
            }
            return false;
        }
        catch
        {
            return false;
        }
    }

}
