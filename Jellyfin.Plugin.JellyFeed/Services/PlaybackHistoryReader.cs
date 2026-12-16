using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Jellyfin.Plugin.JellyFeed.Models;
using MediaBrowser.Common.Configuration;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.JellyFeed.Services;

/// <summary>
/// Read-only SQLite reader for Playback Reporting's <c>playback_reporting.db</c>.
/// </summary>
public sealed class PlaybackHistoryReader : IPlaybackHistoryReader
{
    private const string DatabaseFileName = "playback_reporting.db";
    private const string SqlDateTimeFormat = "yyyy-MM-dd HH:mm:ss";

    private static readonly HashSet<string> AllowedVideoItemTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Movie",
        "Episode",
        "MusicVideo",
        "Video"
    };

    private readonly string _databasePath;
    private readonly ILogger<PlaybackHistoryReader> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlaybackHistoryReader"/> class using Jellyfin's data directory.
    /// </summary>
    /// <param name="applicationPaths">Jellyfin application paths.</param>
    /// <param name="logger">Logger instance.</param>
    public PlaybackHistoryReader(IApplicationPaths applicationPaths, ILogger<PlaybackHistoryReader> logger)
    {
        ArgumentNullException.ThrowIfNull(applicationPaths);
        ArgumentNullException.ThrowIfNull(logger);

        _databasePath = Path.Combine(applicationPaths.DataPath, DatabaseFileName);
        _logger = logger;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PlaybackHistoryReader"/> class with an explicit database path (for testing).
    /// </summary>
    /// <param name="databasePath">Full path to <c>playback_reporting.db</c>.</param>
    /// <param name="logger">Logger instance.</param>
    public PlaybackHistoryReader(string databasePath, ILogger<PlaybackHistoryReader> logger)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentNullException.ThrowIfNull(logger);

        _databasePath = databasePath;
        _logger = logger;
    }

    /// <inheritdoc />
    public PlaybackDatabaseStatus GetDatabaseStatus()
    {
        if (!File.Exists(_databasePath))
        {
            return new PlaybackDatabaseStatus(
                DatabaseExists: false,
                IsReadable: false,
                DatabasePath: _databasePath,
                VideoActivityCount: 0,
                Message: "Playback Reporting database (playback_reporting.db) was not found. Install and enable the Playback Reporting plugin.");
        }

        try
        {
            using var connection = OpenReadOnlyConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT COUNT(*)
                FROM PlaybackActivity
                WHERE LOWER(ItemType) IN ('movie', 'episode', 'musicvideo', 'video');
                """;

            var result = command.ExecuteScalar();
            var count = result is null or DBNull ? 0L : Convert.ToInt64(result, CultureInfo.InvariantCulture);

            return new PlaybackDatabaseStatus(
                DatabaseExists: true,
                IsReadable: true,
                DatabasePath: _databasePath,
                VideoActivityCount: count,
                Message: null);
        }
        catch (SqliteException ex)
        {
            _logger.LogWarning(ex, "Unable to query Playback Reporting database at {DatabasePath}", _databasePath);
            return new PlaybackDatabaseStatus(
                DatabaseExists: true,
                IsReadable: false,
                DatabasePath: _databasePath,
                VideoActivityCount: 0,
                Message: $"Playback Reporting database could not be read: {ex.Message}");
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<PlaybackActivityRecord> ReadVideoActivity(
        DateTime windowStartLocal,
        DateTime windowEndLocal,
        int minimumPlayDurationSeconds)
    {
        if (!File.Exists(_databasePath))
        {
            return Array.Empty<PlaybackActivityRecord>();
        }

        if (windowEndLocal < windowStartLocal)
        {
            return Array.Empty<PlaybackActivityRecord>();
        }

        var minDuration = Math.Max(0, minimumPlayDurationSeconds);
        var records = new List<PlaybackActivityRecord>();

        try
        {
            using var connection = OpenReadOnlyConnection();
            using var command = connection.CreateCommand();

            // Pad the SQL string window slightly on both sides to account for fractional seconds or UTC/local suffixes,
            // then perform exact DateTime filtering in C# after parsing.
            command.CommandText = """
                SELECT DateCreated, UserId, ItemId, ItemType, ItemName, PlayDuration
                FROM PlaybackActivity
                WHERE LOWER(ItemType) IN ('movie', 'episode', 'musicvideo', 'video')
                  AND PlayDuration >= @minDuration
                  AND DateCreated >= @sqlStart
                  AND DateCreated <= @sqlEnd
                ORDER BY DateCreated DESC;
                """;

            command.Parameters.AddWithValue("@minDuration", minDuration);
            command.Parameters.AddWithValue("@sqlStart", windowStartLocal.AddDays(-1).ToString(SqlDateTimeFormat, CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("@sqlEnd", windowEndLocal.AddDays(1).ToString(SqlDateTimeFormat, CultureInfo.InvariantCulture));

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                if (reader.IsDBNull(0) || reader.IsDBNull(1) || reader.IsDBNull(2) || reader.IsDBNull(3))
                {
                    continue;
                }

                var rawDate = reader.GetValue(0);
                if (!TryParsePlaybackDate(rawDate, out var parsedLocalDate))
                {
                    continue;
                }

                if (parsedLocalDate < windowStartLocal || parsedLocalDate > windowEndLocal)
                {
                    continue;
                }

                var rawUserId = reader.GetString(1);
                var rawItemId = reader.GetString(2);
                if (!Guid.TryParse(rawUserId, out var userId) || !Guid.TryParse(rawItemId, out var itemId))
                {
                    continue;
                }

                var itemType = reader.GetString(3).Trim();
                if (!AllowedVideoItemTypes.Contains(itemType))
                {
                    continue;
                }

                var itemName = reader.IsDBNull(4) ? string.Empty : reader.GetString(4);
                var playDuration = reader.IsDBNull(5) ? 0 : reader.GetInt32(5);
                if (playDuration < minDuration)
                {
                    continue;
                }

                records.Add(new PlaybackActivityRecord(
                    parsedLocalDate,
                    userId,
                    itemId,
                    itemType,
                    itemName,
                    playDuration));
            }
        }
        catch (SqliteException ex)
        {
            _logger.LogWarning(ex, "Failed to read video playback activity from {DatabasePath}", _databasePath);
            return Array.Empty<PlaybackActivityRecord>();
        }

        return records;
    }

    private static bool TryParsePlaybackDate(object rawValue, out DateTime localDateTime)
    {
        if (rawValue is DateTime dt)
        {
            localDateTime = dt.Kind == DateTimeKind.Utc
                ? dt.ToLocalTime()
                : DateTime.SpecifyKind(dt, DateTimeKind.Local);
            return true;
        }

        var text = Convert.ToString(rawValue, CultureInfo.InvariantCulture);
        if (string.IsNullOrWhiteSpace(text))
        {
            localDateTime = default;
            return false;
        }

        // Playback Reporting stores DateTime.Now as "yyyy-MM-dd HH:mm:ss.fffffff" (or "yyyy-MM-dd HH:mm:ss")
        // without a timezone offset, or occasionally with an explicit 'Z' / offset.
        if (DateTimeOffset.TryParse(
                text,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal,
                out var dto))
        {
            localDateTime = dto.LocalDateTime;
            return true;
        }

        localDateTime = default;
        return false;
    }

    private SqliteConnection OpenReadOnlyConnection()
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Cache = SqliteCacheMode.Shared,
            Pooling = false
        };

        var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }
}
