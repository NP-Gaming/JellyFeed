using System;
using System.Globalization;
using System.IO;
using Jellyfin.Plugin.JellyFeed.Services;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Jellyfin.Plugin.JellyFeed.Tests;

public sealed class PlaybackHistoryReaderTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dbPath;

    public PlaybackHistoryReaderTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "jellyfeed-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _dbPath = Path.Combine(_tempDir, "playback_reporting.db");
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch (IOException)
        {
            // Ignore cleanup lock races in temp directory.
        }
    }

    [Fact]
    public void MissingDatabase_ReturnsUnavailableStatusAndEmptyRecords()
    {
        var reader = new PlaybackHistoryReader(_dbPath, NullLogger<PlaybackHistoryReader>.Instance);

        var status = reader.GetDatabaseStatus();
        var rows = reader.ReadVideoActivity(DateTime.Now.AddDays(-30), DateTime.Now.AddHours(-24), 180);

        Assert.False(status.DatabaseExists);
        Assert.False(status.IsReadable);
        Assert.NotNull(status.Message);
        Assert.Empty(rows);
    }

    [Fact]
    public void ReadVideoActivity_EnforcesVideoOnlyDurationAndTimeWindow()
    {
        var now = new DateTime(2026, 12, 16, 18, 0, 0, DateTimeKind.Local);
        var userA = Guid.NewGuid();
        var movieOld = Guid.NewGuid();
        var movieTooRecent = Guid.NewGuid();
        var episodeWeek = Guid.NewGuid();
        var audioTrack = Guid.NewGuid();
        var shortMovie = Guid.NewGuid();

        CreateSampleDatabase(conn =>
        {
            // 2 days ago (included) - Playback Reporting stores GUIDs in "N" format
            InsertRow(conn, now.AddDays(-2), userA.ToString("N"), movieOld.ToString("N"), "Movie", "Dune", 5400);
            // 12 hours ago (excluded by 24h embargo)
            InsertRow(conn, now.AddHours(-12), userA.ToString("N"), movieTooRecent.ToString("N"), "Movie", "Too Fresh", 3600);
            // 23h59m ago (excluded by 24h embargo)
            InsertRow(conn, now.AddHours(-24).AddMinutes(1), userA.ToString("N"), Guid.NewGuid().ToString("N"), "Movie", "Just Under 24h", 3600);
            // 5 days ago episode (included, hyphenated GUID format also supported)
            InsertRow(conn, now.AddDays(-5), userA.ToString("D"), episodeWeek.ToString("D"), "Episode", "Show - s01e01", 2400);
            // 3 days ago Audio (excluded: video-only)
            InsertRow(conn, now.AddDays(-3), userA.ToString("N"), audioTrack.ToString("N"), "Audio", "Song", 300);
            // 4 days ago Movie under 180s minimum duration (excluded)
            InsertRow(conn, now.AddDays(-4), userA.ToString("N"), shortMovie.ToString("N"), "Movie", "Accidental Click", 45);
        });

        var reader = new PlaybackHistoryReader(_dbPath, NullLogger<PlaybackHistoryReader>.Instance);

        var status = reader.GetDatabaseStatus();
        Assert.True(status.DatabaseExists);
        Assert.True(status.IsReadable);
        Assert.Equal(5, status.VideoActivityCount);

        var rows = reader.ReadVideoActivity(now.AddDays(-30), now.AddHours(-24), minimumPlayDurationSeconds: 180);

        Assert.Equal(2, rows.Count);
        Assert.Equal(movieOld, rows[0].ItemId);
        Assert.Equal("Movie", rows[0].ItemType);
        Assert.Equal(userA, rows[0].UserId);
        Assert.Equal(episodeWeek, rows[1].ItemId);
        Assert.Equal("Episode", rows[1].ItemType);
    }

    private void CreateSampleDatabase(Action<SqliteConnection> seed)
    {
        using var conn = new SqliteConnection($"Data Source={_dbPath};Pooling=False");
        conn.Open();

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                CREATE TABLE PlaybackActivity (
                    DateCreated DATETIME NOT NULL,
                    UserId TEXT,
                    ItemId TEXT,
                    ItemType TEXT,
                    ItemName TEXT,
                    PlaybackMethod TEXT,
                    ClientName TEXT,
                    DeviceName TEXT,
                    PlayDuration INT
                );
                """;
            cmd.ExecuteNonQuery();
        }

        seed(conn);
    }

    private static void InsertRow(
        SqliteConnection conn,
        DateTime dateCreated,
        string userId,
        string itemId,
        string itemType,
        string itemName,
        int duration)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO PlaybackActivity
            (DateCreated, UserId, ItemId, ItemType, ItemName, PlaybackMethod, ClientName, DeviceName, PlayDuration)
            VALUES ($date, $userId, $itemId, $itemType, $itemName, 'DirectPlay', 'Jellyfin Web', 'Browser', $duration);
            """;
        cmd.Parameters.AddWithValue("$date", dateCreated.ToString("yyyy-MM-dd HH:mm:ss.fffffff", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$userId", userId);
        cmd.Parameters.AddWithValue("$itemId", itemId);
        cmd.Parameters.AddWithValue("$itemType", itemType);
        cmd.Parameters.AddWithValue("$itemName", itemName);
        cmd.Parameters.AddWithValue("$duration", duration);
        cmd.ExecuteNonQuery();
    }
}
