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
        var todayMidnight = DateTime.Today;
        var rows = reader.ReadVideoActivity(todayMidnight.AddDays(-30), todayMidnight);

        Assert.False(status.DatabaseExists);
        Assert.False(status.IsReadable);
        Assert.NotNull(status.Message);
        Assert.Empty(rows);
    }

    [Fact]
    public void ReadVideoActivity_EnforcesVideoOnlyAndCalendarDayExclusiveCutoff()
    {
        var todayMidnight = new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Local);
        var userA = Guid.NewGuid();
        var movieYesterdayLate = Guid.NewGuid();
        var movieTodayEarly = Guid.NewGuid();
        var episodeWeek = Guid.NewGuid();
        var audioTrack = Guid.NewGuid();
        var zeroDurationMovie = Guid.NewGuid();

        CreateSampleDatabase(conn =>
        {
            // Yesterday at 23:55 (INCLUDED — before today's midnight!)
            InsertRow(conn, todayMidnight.AddMinutes(-5), userA.ToString("N"), movieYesterdayLate.ToString("N"), "Movie", "Dune", 5400);
            // Today at 00:00:00 (EXCLUDED — at or after today's midnight)
            InsertRow(conn, todayMidnight, userA.ToString("N"), movieTodayEarly.ToString("N"), "Movie", "Midnight Play", 3600);
            // Today at 10:30 (EXCLUDED)
            InsertRow(conn, todayMidnight.AddHours(10.5), userA.ToString("N"), Guid.NewGuid().ToString("N"), "Movie", "Morning Play", 3600);
            // 5 days ago episode (INCLUDED, hyphenated GUID format also supported)
            InsertRow(conn, todayMidnight.AddDays(-5).AddHours(20), userA.ToString("D"), episodeWeek.ToString("D"), "Episode", "Show - s01e01", 2400);
            // 3 days ago Audio (EXCLUDED: video-only)
            InsertRow(conn, todayMidnight.AddDays(-3).AddHours(12), userA.ToString("N"), audioTrack.ToString("N"), "Audio", "Song", 300);
            // 4 days ago 0-second play (EXCLUDED)
            InsertRow(conn, todayMidnight.AddDays(-4).AddHours(12), userA.ToString("N"), zeroDurationMovie.ToString("N"), "Movie", "Zero Sec", 0);
        });

        var reader = new PlaybackHistoryReader(_dbPath, NullLogger<PlaybackHistoryReader>.Instance);

        var status = reader.GetDatabaseStatus();
        Assert.True(status.DatabaseExists);
        Assert.True(status.IsReadable);
        Assert.Equal(5, status.VideoActivityCount);

        var rows = reader.ReadVideoActivity(todayMidnight.AddDays(-30), todayMidnight);

        Assert.Equal(2, rows.Count);
        Assert.Equal(movieYesterdayLate, rows[0].ItemId);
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
