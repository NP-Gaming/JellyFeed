namespace Jellyfin.Plugin.JellyFeed.Models;

/// <summary>
/// Video library option returned to the admin plugin settings page.
/// </summary>
/// <param name="Id">The library item ID.</param>
/// <param name="Name">The library display name.</param>
/// <param name="CollectionType">The Jellyfin collection type (movies, tvshows, etc.).</param>
public sealed record AdminLibraryOptionDto(
    string Id,
    string Name,
    string CollectionType);
