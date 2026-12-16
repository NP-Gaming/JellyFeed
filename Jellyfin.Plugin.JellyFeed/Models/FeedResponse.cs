using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.JellyFeed.Models;

/// <summary>
/// Full API response for GET /JellyFeed/Feed.
/// </summary>
public sealed record FeedResponse
{
    /// <summary>
    /// Gets the rolling past-week section (before today back to 7 calendar days ago).
    /// </summary>
    public FeedSectionDto WeekSection { get; init; } = new("week", "Past Week", "Yesterday – 7 days ago", Array.Empty<FeedItemDto>());

    /// <summary>
    /// Gets the non-overlapping rolling past-month section (8-30 calendar days ago).
    /// </summary>
    public FeedSectionDto MonthSection { get; init; } = new("month", "Earlier This Month", "8–30 days ago", Array.Empty<FeedItemDto>());

    /// <summary>
    /// Gets the list of users available in the user filter (empty when attribution is disabled).
    /// </summary>
    public IReadOnlyList<FeedUserDto> AvailableUsers { get; init; } = Array.Empty<FeedUserDto>();

    /// <summary>
    /// Gets the media types present in the current feed for building type filter pills.
    /// </summary>
    public IReadOnlyList<string> AvailableMediaTypes { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Gets a value indicating whether user attribution is enabled in plugin configuration.
    /// </summary>
    public bool ShowUserAttribution { get; init; }

    /// <summary>
    /// Gets the configured calendar-day privacy delay (1 = before today / midnight).
    /// </summary>
    public int MinimumAgeDays { get; init; }

    /// <summary>
    /// Gets the configured minimum watch percentage of item runtime.
    /// </summary>
    public int MinimumPlayPercent { get; init; }

    /// <summary>
    /// Gets a value indicating whether the Playback Reporting database was available and readable.
    /// </summary>
    public bool DatabaseAvailable { get; init; }

    /// <summary>
    /// Gets an optional user-facing status message (e.g. if Playback Reporting is not installed yet).
    /// </summary>
    public string? StatusMessage { get; init; }
}
