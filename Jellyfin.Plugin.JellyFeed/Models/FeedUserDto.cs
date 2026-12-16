using System;

namespace Jellyfin.Plugin.JellyFeed.Models;

/// <summary>
/// Represents a user shown in feed attribution or the user filter.
/// </summary>
/// <param name="Id">The user ID.</param>
/// <param name="Name">The user display name.</param>
/// <param name="HasPrimaryImage">Whether the user has a profile image.</param>
public sealed record FeedUserDto(
    Guid Id,
    string Name,
    bool HasPrimaryImage);
