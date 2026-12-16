using System;

namespace Jellyfin.Plugin.JellyFeed.Models;

/// <summary>
/// Query parameters for fetching the JellyFeed activity feed.
/// </summary>
/// <param name="FilterUserId">Optional user ID filter (only applied when attribution is enabled).</param>
/// <param name="MediaType">Optional media type filter ("all", "Movie", "Series", "MusicVideo", "Video").</param>
/// <param name="HideWatched">When true, excludes items that the requesting user has fully watched.</param>
public sealed record FeedQueryOptions(
    Guid? FilterUserId = null,
    string? MediaType = null,
    bool HideWatched = false);
