using System;
using Jellyfin.Plugin.JellyFeed.Models;

namespace Jellyfin.Plugin.JellyFeed.Services;

/// <summary>
/// Aggregates and filters Playback Reporting video history into JellyFeed rolling sections.
/// </summary>
public interface IFeedService
{
    /// <summary>
    /// Builds the JellyFeed response for <paramref name="requestingUserId"/>.
    /// </summary>
    /// <param name="requestingUserId">The currently signed-in Jellyfin user ID.</param>
    /// <param name="options">Filter options supplied by the UI.</param>
    /// <returns>Populated <see cref="FeedResponse"/>.</returns>
    FeedResponse GetFeed(Guid requestingUserId, FeedQueryOptions options);
}
