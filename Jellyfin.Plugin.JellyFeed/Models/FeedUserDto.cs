using System;

namespace Jellyfin.Plugin.JellyFeed.Models;

/// <summary>
/// Represents a user shown in feed attribution.
/// </summary>
/// <param name="Id">The user ID.</param>
/// <param name="Name">The user display name.</param>
public sealed record FeedUserDto(
    Guid Id,
    string Name);
