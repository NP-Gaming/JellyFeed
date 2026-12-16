using System;
using System.Collections.Generic;
using Jellyfin.Plugin.JellyFeed.Models;

namespace Jellyfin.Plugin.JellyFeed.Services;

/// <summary>
/// Abstraction over Jellyfin's user, library, and user-data managers for testability.
/// </summary>
public interface IJellyfinCatalogAdapter
{
    /// <summary>
    /// Returns all Jellyfin users indexed by their GUID.
    /// </summary>
    /// <returns>Dictionary mapping user GUID to <see cref="FeedUserDto"/>.</returns>
    IReadOnlyDictionary<Guid, FeedUserDto> GetUsersById();

    /// <summary>
    /// Resolves a Playback Reporting item ID to canonical video metadata, visibility, and watched state for <paramref name="requestingUserId"/>.
    /// Returns <see langword="null"/> if the item no longer exists or is not video-based content.
    /// </summary>
    /// <param name="itemId">The Jellyfin item ID from Playback Reporting.</param>
    /// <param name="requestingUserId">The currently signed-in Jellyfin user ID.</param>
    /// <returns>Resolved video metadata, or <see langword="null"/>.</returns>
    ResolvedVideoItem? ResolveVideoItem(Guid itemId, Guid requestingUserId);

    /// <summary>
    /// Returns all video-capable libraries configured on the Jellyfin server.
    /// </summary>
    /// <returns>List of video library options.</returns>
    IReadOnlyList<AdminLibraryOptionDto> GetVideoLibraries();
}
