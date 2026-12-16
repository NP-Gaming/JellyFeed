using System.Collections.Generic;

namespace Jellyfin.Plugin.JellyFeed.Models;

/// <summary>
/// A rolling time-window section returned in the JellyFeed payload.
/// </summary>
/// <param name="Key">Stable section key ("week" or "month").</param>
/// <param name="Title">Display title for the section.</param>
/// <param name="Subtitle">Human-readable rolling window subtitle.</param>
/// <param name="Items">Ordered feed items in this section.</param>
public sealed record FeedSectionDto(
    string Key,
    string Title,
    string Subtitle,
    IReadOnlyList<FeedItemDto> Items);
