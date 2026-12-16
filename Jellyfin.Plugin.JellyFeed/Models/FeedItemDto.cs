using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.JellyFeed.Models;

/// <summary>
/// Represents a single movie, TV series, or video card in JellyFeed.
/// </summary>
public sealed record FeedItemDto
{
    /// <summary>
    /// Gets the canonical Jellyfin item ID to open on click (Movie ID, MusicVideo ID, or Series ID for TV).
    /// </summary>
    public Guid ItemId { get; init; }

    /// <summary>
    /// Gets the item ID whose primary poster image should be displayed.
    /// </summary>
    public Guid PrimaryImageItemId { get; init; }

    /// <summary>
    /// Gets the primary image tag for browser cache busting, if available.
    /// </summary>
    public string? PrimaryImageTag { get; init; }

    /// <summary>
    /// Gets the display title of the movie, show, or video.
    /// </summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>
    /// Gets the normalized media type ("Movie", "Series", "MusicVideo", or "Video").
    /// </summary>
    public string MediaType { get; init; } = string.Empty;

    /// <summary>
    /// Gets the release year, if known.
    /// </summary>
    public int? ProductionYear { get; init; }

    /// <summary>
    /// Gets the community rating, if known.
    /// </summary>
    public float? CommunityRating { get; init; }

    /// <summary>
    /// Gets the item's genres (up to 3).
    /// </summary>
    public IReadOnlyList<string> Genres { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets the most recent playback timestamp for this grouped card in UTC.
    /// </summary>
    public DateTime ActivityDateUtc { get; init; }

    /// <summary>
    /// Gets the total recorded watch duration in seconds for this card within the section window.
    /// </summary>
    public int TotalPlayDurationSeconds { get; init; }

    /// <summary>
    /// Gets the number of distinct episodes watched (for TV Series cards).
    /// </summary>
    public int EpisodeCount { get; init; }

    /// <summary>
    /// Gets the formatted episode summary (e.g. "S1 E4" or "S1 E1–E4") for TV Series cards.
    /// </summary>
    public string? EpisodeSummary { get; init; }

    /// <summary>
    /// Gets the number of times this item was played in this window.
    /// </summary>
    public int PlayCount { get; init; }

    /// <summary>
    /// Gets the user who watched this item when user attribution is enabled; null when attribution is disabled.
    /// </summary>
    public FeedUserDto? Watcher { get; init; }

    /// <summary>
    /// Gets a value indicating whether the currently signed-in user has fully watched this item/series.
    /// </summary>
    public bool WatchedByCurrentUser { get; init; }
}
