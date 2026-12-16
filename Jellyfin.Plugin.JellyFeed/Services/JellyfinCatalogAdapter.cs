using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Jellyfin.Plugin.JellyFeed.Models;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.JellyFeed.Services;

/// <summary>
/// Live Jellyfin 12 implementation of <see cref="IJellyfinCatalogAdapter"/>.
/// </summary>
public sealed class JellyfinCatalogAdapter : IJellyfinCatalogAdapter
{
    private static readonly HashSet<CollectionTypeOptions> ExcludedNonVideoLibraryTypes =
    [
        CollectionTypeOptions.music,
        CollectionTypeOptions.books,
        CollectionTypeOptions.boxsets
    ];

    private readonly ILibraryManager _libraryManager;
    private readonly IUserManager _userManager;
    private readonly IUserDataManager _userDataManager;

    /// <summary>
    /// Initializes a new instance of the <see cref="JellyfinCatalogAdapter"/> class.
    /// </summary>
    /// <param name="libraryManager">Jellyfin library manager.</param>
    /// <param name="userManager">Jellyfin user manager.</param>
    /// <param name="userDataManager">Jellyfin user-data manager.</param>
    public JellyfinCatalogAdapter(
        ILibraryManager libraryManager,
        IUserManager userManager,
        IUserDataManager userDataManager)
    {
        ArgumentNullException.ThrowIfNull(libraryManager);
        ArgumentNullException.ThrowIfNull(userManager);
        ArgumentNullException.ThrowIfNull(userDataManager);

        _libraryManager = libraryManager;
        _userManager = userManager;
        _userDataManager = userDataManager;
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<Guid, FeedUserDto> GetUsersById()
    {
        var result = new Dictionary<Guid, FeedUserDto>();
        foreach (var user in _userManager.GetUsers())
        {
            result[user.Id] = new FeedUserDto(
                user.Id,
                user.Username,
                user.ProfileImage is not null);
        }

        return result;
    }

    /// <inheritdoc />
    public ResolvedVideoItem? ResolveVideoItem(Guid itemId, Guid requestingUserId)
    {
        var requestingUser = _userManager.GetUserById(requestingUserId);
        if (requestingUser is null)
        {
            return null;
        }

        var item = _libraryManager.GetItemById(itemId);
        if (item is not Video)
        {
            return null;
        }

        if (item is Episode episode)
        {
            var series = episode.Series;
            if (series is null)
            {
                return null;
            }

            var isVisible = episode.IsVisible(requestingUser) && series.IsVisible(requestingUser);
            var seriesUserData = _userDataManager.GetUserDataDto(series, requestingUser);
            var isFullyWatched = seriesUserData?.Played ?? false;

            var libraryIds = GetLibraryIds(series);
            if (libraryIds.Count == 0)
            {
                libraryIds = GetLibraryIds(episode);
            }

            return new ResolvedVideoItem
            {
                CanonicalItemId = series.Id,
                PrimaryImageItemId = series.Id,
                PrimaryImageTag = GetPrimaryImageTag(series),
                Title = series.Name ?? episode.SeriesName ?? episode.Name ?? "Unknown Series",
                MediaType = "Series",
                ProductionYear = series.ProductionYear,
                CommunityRating = series.CommunityRating,
                Genres = TakeGenres(series.Genres),
                LibraryIds = libraryIds,
                IsVisibleToCurrentUser = isVisible,
                IsFullyWatchedByCurrentUser = isFullyWatched,
                ItemRuntimeSeconds = TicksToSeconds(episode.RunTimeTicks ?? series.RunTimeTicks),
                EpisodeId = episode.Id,
                SeasonNumber = episode.ParentIndexNumber,
                EpisodeNumber = episode.IndexNumber
            };
        }

        var visible = item.IsVisible(requestingUser);
        var userData = _userDataManager.GetUserDataDto(item, requestingUser);
        var fullyWatched = userData?.Played ?? false;

        var mediaType = item switch
        {
            Movie => "Movie",
            MusicVideo => "MusicVideo",
            _ => "Video"
        };

        return new ResolvedVideoItem
        {
            CanonicalItemId = item.Id,
            PrimaryImageItemId = item.Id,
            PrimaryImageTag = GetPrimaryImageTag(item),
            Title = item.Name ?? "Unknown Video",
            MediaType = mediaType,
            ProductionYear = item.ProductionYear,
            CommunityRating = item.CommunityRating,
            Genres = TakeGenres(item.Genres),
            LibraryIds = GetLibraryIds(item),
            IsVisibleToCurrentUser = visible,
            IsFullyWatchedByCurrentUser = fullyWatched,
            ItemRuntimeSeconds = TicksToSeconds(item.RunTimeTicks)
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<AdminLibraryOptionDto> GetVideoLibraries()
    {
        var folders = _libraryManager.GetVirtualFolders();
        var options = new List<AdminLibraryOptionDto>();

        foreach (var folder in folders)
        {
            if (string.IsNullOrWhiteSpace(folder.ItemId))
            {
                continue;
            }

            if (folder.CollectionType.HasValue && ExcludedNonVideoLibraryTypes.Contains(folder.CollectionType.Value))
            {
                continue;
            }

            options.Add(new AdminLibraryOptionDto(
                folder.ItemId,
                folder.Name ?? "Unnamed Library",
                folder.CollectionType?.ToString() ?? "mixed"));
        }

        return options
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static long? TicksToSeconds(long? ticks)
    {
        if (ticks is null or <= 0)
        {
            return null;
        }

        return Math.Max(1L, ticks.Value / TimeSpan.TicksPerSecond);
    }

    private static string? GetPrimaryImageTag(BaseItem item)
    {
        var info = item.GetImageInfo(ImageType.Primary, 0);
        if (info is null || string.IsNullOrEmpty(info.Path))
        {
            return null;
        }

        return info.DateModified.Ticks.ToString(CultureInfo.InvariantCulture);
    }

    private static IReadOnlyList<string> TakeGenres(string[]? genres)
    {
        if (genres is null || genres.Length == 0)
        {
            return Array.Empty<string>();
        }

        return genres
            .Where(g => !string.IsNullOrWhiteSpace(g))
            .Take(3)
            .ToArray();
    }

    private IReadOnlyList<Guid> GetLibraryIds(BaseItem item)
    {
        var folders = _libraryManager.GetCollectionFolders(item);
        if (folders is null || folders.Count == 0)
        {
            return Array.Empty<Guid>();
        }

        return folders.Select(f => f.Id).Distinct().ToArray();
    }
}
