using System;
using System.Collections.Generic;
using Jellyfin.Plugin.JellyFeed.Configuration;
using Jellyfin.Plugin.JellyFeed.Models;
using Jellyfin.Plugin.JellyFeed.Services;
using Xunit;

namespace Jellyfin.Plugin.JellyFeed.Tests;

public sealed class FeedServiceTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 16, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void GetFeed_SeparatesNonOverlappingWeekAndMonthAndGroupsEpisodes()
    {
        var currentUserId = Guid.NewGuid();
        var alice = new FeedUserDto(Guid.NewGuid(), "Alice", true);
        var bob = new FeedUserDto(Guid.NewGuid(), "Bob", false);

        var moviesLib = Guid.NewGuid();
        var showsLib = Guid.NewGuid();

        var movieWeekId = Guid.NewGuid();
        var movieMonthId = Guid.NewGuid();
        var seriesId = Guid.NewGuid();
        var ep1Id = Guid.NewGuid();
        var ep2Id = Guid.NewGuid();
        var ep3Id = Guid.NewGuid();
        var tooRecentId = Guid.NewGuid();
        var tooOldId = Guid.NewGuid();

        var nowLocal = FixedNow.LocalDateTime;

        var records = new List<PlaybackActivityRecord>
        {
            new(nowLocal.AddHours(-6), alice.Id, tooRecentId, "Movie", "Too Recent", 3600),
            new(nowLocal.AddDays(-2), alice.Id, movieWeekId, "Movie", "Arrival", 6000),
            new(nowLocal.AddDays(-3), bob.Id, ep3Id, "Episode", "Severance S1E3", 2800),
            new(nowLocal.AddDays(-4), bob.Id, ep1Id, "Episode", "Severance S1E1", 2900),
            new(nowLocal.AddDays(-4), bob.Id, ep2Id, "Episode", "Severance S1E2", 2700),
            new(nowLocal.AddDays(-12), alice.Id, movieMonthId, "Movie", "Blade Runner 2049", 9000),
            new(nowLocal.AddDays(-35), bob.Id, tooOldId, "Movie", "Way Too Old", 5000)
        };

        var catalog = new FakeCatalog(
            [alice, bob],
            new Dictionary<Guid, ResolvedVideoItem>
            {
                [tooRecentId] = MovieItem(tooRecentId, "Too Recent", moviesLib, visible: true, watched: false),
                [movieWeekId] = MovieItem(movieWeekId, "Arrival", moviesLib, visible: true, watched: true),
                [movieMonthId] = MovieItem(movieMonthId, "Blade Runner 2049", moviesLib, visible: true, watched: false),
                [tooOldId] = MovieItem(tooOldId, "Way Too Old", moviesLib, visible: true, watched: false),
                [ep1Id] = EpisodeItem(seriesId, ep1Id, "Severance", showsLib, 1, 1, visible: true, seriesFullyWatched: false),
                [ep2Id] = EpisodeItem(seriesId, ep2Id, "Severance", showsLib, 1, 2, visible: true, seriesFullyWatched: false),
                [ep3Id] = EpisodeItem(seriesId, ep3Id, "Severance", showsLib, 1, 3, visible: true, seriesFullyWatched: false)
            });

        var service = CreateService(records, catalog, new PluginConfiguration());
        var response = service.GetFeed(currentUserId, new FeedQueryOptions());

        Assert.True(response.DatabaseAvailable);
        Assert.True(response.ShowUserAttribution);
        Assert.Equal("1–7 days ago", response.WeekSection.Subtitle);
        Assert.Equal("8–30 days ago", response.MonthSection.Subtitle);

        // Week section: Arrival (2d ago) + grouped Severance (3d ago, 3 episodes)
        Assert.Equal(2, response.WeekSection.Items.Count);
        Assert.Equal("Arrival", response.WeekSection.Items[0].Title);
        Assert.True(response.WeekSection.Items[0].WatchedByCurrentUser);
        Assert.Equal("Alice", response.WeekSection.Items[0].Watcher?.Name);

        var showCard = response.WeekSection.Items[1];
        Assert.Equal(seriesId, showCard.ItemId);
        Assert.Equal("Series", showCard.MediaType);
        Assert.Equal(3, showCard.EpisodeCount);
        Assert.Equal("S1 E1–E3 (3 eps)", showCard.EpisodeSummary);
        Assert.Equal("Bob", showCard.Watcher?.Name);
        Assert.False(showCard.WatchedByCurrentUser);

        // Month section (non-overlapping 8-30d): Blade Runner 2049 ONLY
        Assert.Single(response.MonthSection.Items);
        Assert.Equal("Blade Runner 2049", response.MonthSection.Items[0].Title);
    }

    [Fact]
    public void GetFeed_RespectsLibraryAllowlistUserAllowlistAndJellyfinVisibility()
    {
        var currentUserId = Guid.NewGuid();
        var allowedUser = new FeedUserDto(Guid.NewGuid(), "AllowedUser", false);
        var excludedUser = new FeedUserDto(Guid.NewGuid(), "ExcludedUser", false);

        var allowedLib = Guid.NewGuid();
        var excludedLib = Guid.NewGuid();

        var okMovie = Guid.NewGuid();
        var excludedLibMovie = Guid.NewGuid();
        var invisibleMovie = Guid.NewGuid();
        var excludedUserMovie = Guid.NewGuid();

        var nowLocal = FixedNow.LocalDateTime;
        var records = new List<PlaybackActivityRecord>
        {
            new(nowLocal.AddDays(-2), allowedUser.Id, okMovie, "Movie", "Visible Movie", 4000),
            new(nowLocal.AddDays(-2), allowedUser.Id, excludedLibMovie, "Movie", "Other Library Movie", 4000),
            new(nowLocal.AddDays(-2), allowedUser.Id, invisibleMovie, "Movie", "Restricted Movie", 4000),
            new(nowLocal.AddDays(-2), excludedUser.Id, excludedUserMovie, "Movie", "Excluded User Movie", 4000)
        };

        var catalog = new FakeCatalog(
            [allowedUser, excludedUser],
            new Dictionary<Guid, ResolvedVideoItem>
            {
                [okMovie] = MovieItem(okMovie, "Visible Movie", allowedLib, visible: true, watched: false),
                [excludedLibMovie] = MovieItem(excludedLibMovie, "Other Library Movie", excludedLib, visible: true, watched: false),
                [invisibleMovie] = MovieItem(invisibleMovie, "Restricted Movie", allowedLib, visible: false, watched: false),
                [excludedUserMovie] = MovieItem(excludedUserMovie, "Excluded User Movie", allowedLib, visible: true, watched: false)
            });

        var config = new PluginConfiguration
        {
            IncludeAllVideoLibraries = false,
            IncludedLibraryIds = [allowedLib.ToString("D")],
            IncludeAllUsers = false,
            IncludedUserIds = [allowedUser.Id.ToString("D")]
        };

        var service = CreateService(records, catalog, config);
        var response = service.GetFeed(currentUserId, new FeedQueryOptions());

        Assert.Single(response.WeekSection.Items);
        Assert.Equal("Visible Movie", response.WeekSection.Items[0].Title);
    }

    [Fact]
    public void GetFeed_WhenAttributionDisabled_StripsUsersAndIgnoresUserFilter()
    {
        var currentUserId = Guid.NewGuid();
        var alice = new FeedUserDto(Guid.NewGuid(), "Alice", false);
        var bob = new FeedUserDto(Guid.NewGuid(), "Bob", false);
        var lib = Guid.NewGuid();
        var sharedMovie = Guid.NewGuid();

        var nowLocal = FixedNow.LocalDateTime;
        var records = new List<PlaybackActivityRecord>
        {
            new(nowLocal.AddDays(-2), alice.Id, sharedMovie, "Movie", "Interstellar", 5000),
            new(nowLocal.AddDays(-3), bob.Id, sharedMovie, "Movie", "Interstellar", 4000)
        };

        var catalog = new FakeCatalog(
            [alice, bob],
            new Dictionary<Guid, ResolvedVideoItem>
            {
                [sharedMovie] = MovieItem(sharedMovie, "Interstellar", lib, visible: true, watched: false)
            });

        var config = new PluginConfiguration { ShowUserAttribution = false };
        var service = CreateService(records, catalog, config);

        // Even if caller supplies a userId query param, attribution-off mode ignores it and exposes no user info.
        var response = service.GetFeed(currentUserId, new FeedQueryOptions(FilterUserId: Guid.NewGuid()));

        Assert.False(response.ShowUserAttribution);
        Assert.Empty(response.AvailableUsers);
        Assert.Single(response.WeekSection.Items);
        Assert.Null(response.WeekSection.Items[0].Watcher);
        Assert.Equal(2, response.WeekSection.Items[0].PlayCount);
    }

    [Fact]
    public void GetFeed_FiltersByUserTypeAndHideFullyWatched()
    {
        var currentUserId = Guid.NewGuid();
        var alice = new FeedUserDto(Guid.NewGuid(), "Alice", false);
        var bob = new FeedUserDto(Guid.NewGuid(), "Bob", false);
        var lib = Guid.NewGuid();

        var watchedMovie = Guid.NewGuid();
        var unwatchedMovie = Guid.NewGuid();
        var partiallyWatchedShow = Guid.NewGuid();
        var epId = Guid.NewGuid();

        var nowLocal = FixedNow.LocalDateTime;
        var records = new List<PlaybackActivityRecord>
        {
            new(nowLocal.AddDays(-2), alice.Id, watchedMovie, "Movie", "Already Seen", 5000),
            new(nowLocal.AddDays(-3), alice.Id, unwatchedMovie, "Movie", "Fresh Movie", 5000),
            new(nowLocal.AddDays(-4), bob.Id, epId, "Episode", "Ongoing Show S1E2", 2500)
        };

        var catalog = new FakeCatalog(
            [alice, bob],
            new Dictionary<Guid, ResolvedVideoItem>
            {
                [watchedMovie] = MovieItem(watchedMovie, "Already Seen", lib, visible: true, watched: true),
                [unwatchedMovie] = MovieItem(unwatchedMovie, "Fresh Movie", lib, visible: true, watched: false),
                [epId] = EpisodeItem(partiallyWatchedShow, epId, "Ongoing Show", lib, 1, 2, visible: true, seriesFullyWatched: false)
            });

        var service = CreateService(records, catalog, new PluginConfiguration());

        // Hide fully watched removes Already Seen, keeps Fresh Movie and Ongoing Show
        var hideWatchedResp = service.GetFeed(currentUserId, new FeedQueryOptions(HideWatched: true));
        Assert.Equal(2, hideWatchedResp.WeekSection.Items.Count);
        Assert.DoesNotContain(hideWatchedResp.WeekSection.Items, i => i.Title == "Already Seen");

        // Type filter = Series returns only Ongoing Show, while AvailableUsers still lists both Alice & Bob
        var seriesOnlyResp = service.GetFeed(currentUserId, new FeedQueryOptions(MediaType: "Series"));
        Assert.Single(seriesOnlyResp.WeekSection.Items);
        Assert.Equal("Ongoing Show", seriesOnlyResp.WeekSection.Items[0].Title);
        Assert.Equal(2, seriesOnlyResp.AvailableUsers.Count);

        // User filter = Alice + HideWatched = true returns only Fresh Movie
        var combinedResp = service.GetFeed(currentUserId, new FeedQueryOptions(FilterUserId: alice.Id, MediaType: "Movie", HideWatched: true));
        Assert.Single(combinedResp.WeekSection.Items);
        Assert.Equal("Fresh Movie", combinedResp.WeekSection.Items[0].Title);
    }

    private static FeedService CreateService(
        IReadOnlyList<PlaybackActivityRecord> records,
        IJellyfinCatalogAdapter catalog,
        PluginConfiguration config)
    {
        return new FeedService(
            new FakeHistoryReader(records),
            catalog,
            () => config,
            new FixedTimeProvider(FixedNow));
    }

    private static ResolvedVideoItem MovieItem(Guid id, string title, Guid libraryId, bool visible, bool watched)
    {
        return new ResolvedVideoItem
        {
            CanonicalItemId = id,
            PrimaryImageItemId = id,
            Title = title,
            MediaType = "Movie",
            ProductionYear = 2024,
            LibraryIds = [libraryId],
            IsVisibleToCurrentUser = visible,
            IsFullyWatchedByCurrentUser = watched
        };
    }

    private static ResolvedVideoItem EpisodeItem(
        Guid seriesId,
        Guid episodeId,
        string seriesTitle,
        Guid libraryId,
        int season,
        int episode,
        bool visible,
        bool seriesFullyWatched)
    {
        return new ResolvedVideoItem
        {
            CanonicalItemId = seriesId,
            PrimaryImageItemId = seriesId,
            Title = seriesTitle,
            MediaType = "Series",
            ProductionYear = 2022,
            LibraryIds = [libraryId],
            IsVisibleToCurrentUser = visible,
            IsFullyWatchedByCurrentUser = seriesFullyWatched,
            EpisodeId = episodeId,
            SeasonNumber = season,
            EpisodeNumber = episode
        };
    }

    private sealed class FixedTimeProvider(DateTimeOffset fixedUtcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => fixedUtcNow;
    }

    private sealed class FakeHistoryReader(IReadOnlyList<PlaybackActivityRecord> records) : IPlaybackHistoryReader
    {
        public PlaybackDatabaseStatus GetDatabaseStatus() =>
            new(true, true, "memory", records.Count, null);

        public IReadOnlyList<PlaybackActivityRecord> ReadVideoActivity(
            DateTime windowStartLocal,
            DateTime windowEndLocal,
            int minimumPlayDurationSeconds)
        {
            return records;
        }
    }

    private sealed class FakeCatalog(
        IReadOnlyList<FeedUserDto> users,
        Dictionary<Guid, ResolvedVideoItem> items) : IJellyfinCatalogAdapter
    {
        public IReadOnlyDictionary<Guid, FeedUserDto> GetUsersById()
        {
            var map = new Dictionary<Guid, FeedUserDto>();
            foreach (var u in users)
            {
                map[u.Id] = u;
            }

            return map;
        }

        public ResolvedVideoItem? ResolveVideoItem(Guid itemId, Guid requestingUserId)
        {
            return items.TryGetValue(itemId, out var resolved) ? resolved : null;
        }

        public IReadOnlyList<AdminLibraryOptionDto> GetVideoLibraries() => Array.Empty<AdminLibraryOptionDto>();
    }
}
