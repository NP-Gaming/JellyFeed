using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.JellyFeed.Services;

/// <summary>
/// Resolved Jellyfin video item metadata and visibility/watched state for a requesting user.
/// </summary>
public sealed record ResolvedVideoItem
{
    /// <summary>
    /// Gets the canonical Jellyfin item ID (Movie/MusicVideo/Video ID, or parent Series ID for TV episodes).
    /// </summary>
    public Guid CanonicalItemId { get; init; }

    /// <summary>
    /// Gets the item ID used to fetch the primary poster image.
    /// </summary>
    public Guid PrimaryImageItemId { get; init; }

    /// <summary>
    /// Gets the primary image tag, if available.
    /// </summary>
    public string? PrimaryImageTag { get; init; }

    /// <summary>
    /// Gets the canonical display title.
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
    /// Gets up to 3 genre names.
    /// </summary>
    public IReadOnlyList<string> Genres { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets the collection folder (library) IDs this item belongs to.
    /// </summary>
    public IReadOnlyList<Guid> LibraryIds { get; init; } = Array.Empty<Guid>();

    /// <summary>
    /// Gets a value indicating whether the requesting user has permission to view this item.
    /// </summary>
    public bool IsVisibleToCurrentUser { get; init; }

    /// <summary>
    /// Gets a value indicating whether the requesting user has fully watched this item or series.
    /// </summary>
    public bool IsFullyWatchedByCurrentUser { get; init; }

    /// <summary>
    /// Gets the total runtime of the watched video item (movie or episode) in seconds, if known.
    /// </summary>
    public long? ItemRuntimeSeconds { get; init; }

    /// <summary>
    /// Gets the source episode ID when the resolved record came from a TV episode.
    /// </summary>
    public Guid? EpisodeId { get; init; }

    /// <summary>
    /// Gets the season number when the resolved record came from a TV episode.
    /// </summary>
    public int? SeasonNumber { get; init; }

    /// <summary>
    /// Gets the episode number when the resolved record came from a TV episode.
    /// </summary>
    public int? EpisodeNumber { get; init; }
}
