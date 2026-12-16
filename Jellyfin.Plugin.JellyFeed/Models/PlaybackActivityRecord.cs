using System;

namespace Jellyfin.Plugin.JellyFeed.Models;

/// <summary>
/// Represents a single video playback record read from Playback Reporting's SQLite database.
/// </summary>
/// <param name="DateCreated">The timestamp when playback was recorded (server local time or UTC).</param>
/// <param name="UserId">The Jellyfin user ID.</param>
/// <param name="ItemId">The Jellyfin item ID.</param>
/// <param name="ItemType">The recorded Jellyfin item type (e.g. Movie, Episode, MusicVideo, Video).</param>
/// <param name="ItemName">The recorded display name fallback.</param>
/// <param name="PlayDurationSeconds">The recorded play duration in seconds.</param>
public sealed record PlaybackActivityRecord(
    DateTime DateCreated,
    Guid UserId,
    Guid ItemId,
    string ItemType,
    string ItemName,
    int PlayDurationSeconds);
