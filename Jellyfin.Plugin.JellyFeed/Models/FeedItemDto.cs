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
    /// Gets the most recent playback timestamp for this title in UTC.
    /// </summary>
    public DateTime ActivityDateUtc { get; init; }

    /// <summary>
    /// Gets the total recorded watch duration in seconds for this card within the section window.
    /// </summary>
    public int TotalPlayDurationSeconds { get; init; }

    /// <summary>
    /// Gets the number of qualifying play events for this title in this window.
    /// </summary>
    public int PlayCount { get; init; }

    /// <summary>
    /// Gets the distinct users who watched this title (ordered by most recent watcher first)
    /// when user attribution is enabled; empty when attribution is disabled.
    /// </summary>
    public IReadOnlyList<FeedUserDto> Watchers { get; init; } = Array.Empty<FeedUserDto>();

    /// <summary>
    /// Gets a value indicating whether the currently signed-in user has fully watched this item/series.
    /// </summary>
    public bool WatchedByCurrentUser { get; init; }
}
