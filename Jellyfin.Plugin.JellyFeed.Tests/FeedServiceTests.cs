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
    public void GetFeed_SeparatesCalendarDayWeekAndMonthAndDeduplicatesSeriesIntoPastWeekOnly()
    {
        var currentUserId = Guid.NewGuid();
        var alice = new FeedUserDto(Guid.NewGuid(), "Alice", true);
        var bob = new FeedUserDto(Guid.NewGuid(), "Bob", false);

        var moviesLib = Guid.NewGuid();
        var showsLib = Guid.NewGuid();

        var movieYesterdayLateId = Guid.NewGuid();
        var movieTodayId = Guid.NewGuid();
        var movieMonthId = Guid.NewGuid();
        var ongoingSeriesId = Guid.NewGuid();
        var monthOnlySeriesId = Guid.NewGuid();
        var epMonthOld = Guid.NewGuid();
        var epWeekRecent = Guid.NewGuid();
        var epMonthOnlyShow = Guid.NewGuid();
        var tooOldId = Guid.NewGuid();

        var todayMidnight = FixedNow.LocalDateTime.Date;

        var records = new List<PlaybackActivityRecord>
        {
            // Today at 00:05 -> excluded by default MinimumAgeDays = 1 (before today)
            new(todayMidnight.AddMinutes(5), alice.Id, movieTodayId, "Movie", "Watched Today", 3600),
            // Yesterday at 23:30 -> INCLUDED in Past Week
            new(todayMidnight.AddMinutes(-30), alice.Id, movieYesterdayLateId, "Movie", "Arrival", 6000),
            // Ongoing Series watched BOTH 20 days ago and 3 days ago -> appears ONLY in Past Week!
            new(todayMidnight.AddDays(-3).AddHours(20), bob.Id, epWeekRecent, "Episode", "Severance S1E4", 2800),
            new(todayMidnight.AddDays(-20).AddHours(20), bob.Id, epMonthOld, "Episode", "Severance S1E1", 2900),
            // Month-only Movie & Month-only Series -> appear in Earlier This Month
            new(todayMidnight.AddDays(-12).AddHours(19), alice.Id, movieMonthId, "Movie", "Blade Runner 2049", 9000),
            new(todayMidnight.AddDays(-15).AddHours(19), alice.Id, epMonthOnlyShow, "Episode", "Dark S1E1", 3200),
            // Older than 30 days -> excluded
            new(todayMidnight.AddDays(-35), bob.Id, tooOldId, "Movie", "Way Too Old", 5000)
        };

        var catalog = new FakeCatalog(
            [alice, bob],
            new Dictionary<Guid, ResolvedVideoItem>
            {
                [movieTodayId] = MovieItem(movieTodayId, "Watched Today", moviesLib, visible: true, watched: false, runtimeSeconds: 7200),
                [movieYesterdayLateId] = MovieItem(movieYesterdayLateId, "Arrival", moviesLib, visible: true, watched: true, runtimeSeconds: 7200),
                [movieMonthId] = MovieItem(movieMonthId, "Blade Runner 2049", moviesLib, visible: true, watched: false, runtimeSeconds: 9800),
                [tooOldId] = MovieItem(tooOldId, "Way Too Old", moviesLib, visible: true, watched: false, runtimeSeconds: 6000),
                [epWeekRecent] = EpisodeItem(ongoingSeriesId, epWeekRecent, "Severance", showsLib, 1, 4, visible: true, seriesFullyWatched: false, runtimeSeconds: 3000),
                [epMonthOld] = EpisodeItem(ongoingSeriesId, epMonthOld, "Severance", showsLib, 1, 1, visible: true, seriesFullyWatched: false, runtimeSeconds: 3000),
                [epMonthOnlyShow] = EpisodeItem(monthOnlySeriesId, epMonthOnlyShow, "Dark", showsLib, 1, 1, visible: true, seriesFullyWatched: false, runtimeSeconds: 3300)
            });

        var service = CreateService(records, catalog, new PluginConfiguration());
        var response = service.GetFeed(currentUserId, new FeedQueryOptions());

        Assert.True(response.DatabaseAvailable);
        Assert.True(response.ShowUserAttribution);
        Assert.Equal(1, response.MinimumAgeDays);
        Assert.Equal(10, response.MinimumPlayPercent);
        Assert.Equal("Yesterday – 7 days ago", response.WeekSection.Subtitle);
        Assert.Equal("8–30 days ago", response.MonthSection.Subtitle);

        // Week section: Arrival + Severance
        Assert.Equal(2, response.WeekSection.Items.Count);
        Assert.Equal("Arrival", response.WeekSection.Items[0].Title);
        Assert.True(response.WeekSection.Items[0].WatchedByCurrentUser);
        Assert.Single(response.WeekSection.Items[0].Watchers);
        Assert.Equal("Alice", response.WeekSection.Items[0].Watchers[0].Name);

        var showCard = response.WeekSection.Items[1];
        Assert.Equal(ongoingSeriesId, showCard.ItemId);
        Assert.Equal("Series", showCard.MediaType);
        Assert.Single(showCard.Watchers);
        Assert.Equal("Bob", showCard.Watchers[0].Name);
        Assert.False(showCard.WatchedByCurrentUser);

        // Month section: Blade Runner 2049 + Dark; Severance is NOT duplicated into Month!
        Assert.Equal(2, response.MonthSection.Items.Count);
        Assert.DoesNotContain(response.MonthSection.Items, i => i.ItemId == ongoingSeriesId);
        Assert.Contains(response.MonthSection.Items, i => i.Title == "Blade Runner 2049");
        Assert.Contains(response.MonthSection.Items, i => i.Title == "Dark");
    }

    [Fact]
    public void GetFeed_CombinesMultipleUsersWatchingSameTitleIntoOneCard()
    {
        var currentUserId = Guid.NewGuid();
        var alice = new FeedUserDto(Guid.NewGuid(), "Alice", true);
        var bob = new FeedUserDto(Guid.NewGuid(), "Bob", false);
        var lib = Guid.NewGuid();
        var sharedMovie = Guid.NewGuid();

        var todayMidnight = FixedNow.LocalDateTime.Date;
        var records = new List<PlaybackActivityRecord>
        {
            new(todayMidnight.AddDays(-2), alice.Id, sharedMovie, "Movie", "Dune", 5000),
            new(todayMidnight.AddDays(-3), bob.Id, sharedMovie, "Movie", "Dune", 4500)
        };

        var catalog = new FakeCatalog(
            [alice, bob],
            new Dictionary<Guid, ResolvedVideoItem>
            {
                [sharedMovie] = MovieItem(sharedMovie, "Dune", lib, visible: true, watched: false, runtimeSeconds: 9000)
            });

        var service = CreateService(records, catalog, new PluginConfiguration { ShowUserAttribution = true });
        var response = service.GetFeed(currentUserId, new FeedQueryOptions());

        // Single deduplicated card with both watchers ordered most-recent first (Alice, then Bob)
        Assert.Single(response.WeekSection.Items);
        var card = response.WeekSection.Items[0];
        Assert.Equal("Dune", card.Title);
        Assert.Equal(2, card.Watchers.Count);
        Assert.Equal("Alice", card.Watchers[0].Name);
        Assert.Equal("Bob", card.Watchers[1].Name);
    }

    [Fact]
    public void GetFeed_FiltersByPercentageOfItemRuntime()
    {
        var currentUserId = Guid.NewGuid();
        var alice = new FeedUserDto(Guid.NewGuid(), "Alice", false);
        var lib = Guid.NewGuid();

        var longMovieShortPlay = Guid.NewGuid(); // 120 min (7200s), watched 600s (8.3% < 10%) -> EXCLUDED
        var longMoviePausedResume = Guid.NewGuid(); // 120 min (7200s), watched 400s + 400s = 800s (11.1% >= 10%) -> INCLUDED
        var shortEpisode = Guid.NewGuid(); // 20 min (1200s), watched 150s (12.5% >= 10%) -> INCLUDED
        var seriesId = Guid.NewGuid();

        var todayMidnight = FixedNow.LocalDateTime.Date;
        var records = new List<PlaybackActivityRecord>
        {
            new(todayMidnight.AddDays(-2), alice.Id, longMovieShortPlay, "Movie", "Epic Movie", 600),
            new(todayMidnight.AddDays(-2).AddHours(1), alice.Id, longMoviePausedResume, "Movie", "Resumed Movie", 400),
            new(todayMidnight.AddDays(-2).AddHours(2), alice.Id, longMoviePausedResume, "Movie", "Resumed Movie", 400),
            new(todayMidnight.AddDays(-3), alice.Id, shortEpisode, "Episode", "Anime S1E1", 150)
        };

        var catalog = new FakeCatalog(
            [alice],
            new Dictionary<Guid, ResolvedVideoItem>
            {
                [longMovieShortPlay] = MovieItem(longMovieShortPlay, "Epic Movie", lib, visible: true, watched: false, runtimeSeconds: 7200),
                [longMoviePausedResume] = MovieItem(longMoviePausedResume, "Resumed Movie", lib, visible: true, watched: false, runtimeSeconds: 7200),
                [shortEpisode] = EpisodeItem(seriesId, shortEpisode, "Anime", lib, 1, 1, visible: true, seriesFullyWatched: false, runtimeSeconds: 1200)
            });

        var service = CreateService(records, catalog, new PluginConfiguration { MinimumPlayPercent = 10 });
        var response = service.GetFeed(currentUserId, new FeedQueryOptions());

        Assert.Equal(2, response.WeekSection.Items.Count);
        Assert.Contains(response.WeekSection.Items, i => i.Title == "Resumed Movie");
        Assert.Contains(response.WeekSection.Items, i => i.Title == "Anime");
        Assert.DoesNotContain(response.WeekSection.Items, i => i.Title == "Epic Movie");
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

        var todayMidnight = FixedNow.LocalDateTime.Date;
        var records = new List<PlaybackActivityRecord>
        {
            new(todayMidnight.AddDays(-2), allowedUser.Id, okMovie, "Movie", "Visible Movie", 4000),
            new(todayMidnight.AddDays(-2), allowedUser.Id, excludedLibMovie, "Movie", "Other Library Movie", 4000),
            new(todayMidnight.AddDays(-2), allowedUser.Id, invisibleMovie, "Movie", "Restricted Movie", 4000),
            new(todayMidnight.AddDays(-2), excludedUser.Id, excludedUserMovie, "Movie", "Excluded User Movie", 4000)
        };

        var catalog = new FakeCatalog(
            [allowedUser, excludedUser],
            new Dictionary<Guid, ResolvedVideoItem>
            {
                [okMovie] = MovieItem(okMovie, "Visible Movie", allowedLib, visible: true, watched: false, runtimeSeconds: 6000),
                [excludedLibMovie] = MovieItem(excludedLibMovie, "Other Library Movie", excludedLib, visible: true, watched: false, runtimeSeconds: 6000),
                [invisibleMovie] = MovieItem(invisibleMovie, "Restricted Movie", allowedLib, visible: false, watched: false, runtimeSeconds: 6000),
                [excludedUserMovie] = MovieItem(excludedUserMovie, "Excluded User Movie", allowedLib, visible: true, watched: false, runtimeSeconds: 6000)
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
    public void GetFeed_WhenAttributionDisabled_StripsWatchers()
    {
        var currentUserId = Guid.NewGuid();
        var alice = new FeedUserDto(Guid.NewGuid(), "Alice", false);
        var bob = new FeedUserDto(Guid.NewGuid(), "Bob", false);
        var lib = Guid.NewGuid();
        var sharedMovie = Guid.NewGuid();

        var todayMidnight = FixedNow.LocalDateTime.Date;
        var records = new List<PlaybackActivityRecord>
        {
            new(todayMidnight.AddDays(-2), alice.Id, sharedMovie, "Movie", "Interstellar", 5000),
            new(todayMidnight.AddDays(-3), bob.Id, sharedMovie, "Movie", "Interstellar", 4000)
        };

        var catalog = new FakeCatalog(
            [alice, bob],
            new Dictionary<Guid, ResolvedVideoItem>
            {
                [sharedMovie] = MovieItem(sharedMovie, "Interstellar", lib, visible: true, watched: false, runtimeSeconds: 10000)
            });

        var config = new PluginConfiguration { ShowUserAttribution = false };
        var service = CreateService(records, catalog, config);

        var response = service.GetFeed(currentUserId, new FeedQueryOptions());

        Assert.False(response.ShowUserAttribution);
        Assert.Single(response.WeekSection.Items);
        Assert.Empty(response.WeekSection.Items[0].Watchers);
        Assert.Equal(2, response.WeekSection.Items[0].PlayCount);
    }

    [Fact]
    public void GetFeed_FiltersByTypeAndHideFullyWatched()
    {
        var currentUserId = Guid.NewGuid();
        var alice = new FeedUserDto(Guid.NewGuid(), "Alice", false);
        var bob = new FeedUserDto(Guid.NewGuid(), "Bob", false);
        var lib = Guid.NewGuid();

        var watchedMovie = Guid.NewGuid();
        var unwatchedMovie = Guid.NewGuid();
        var partiallyWatchedShow = Guid.NewGuid();
        var epId = Guid.NewGuid();

        var todayMidnight = FixedNow.LocalDateTime.Date;
        var records = new List<PlaybackActivityRecord>
        {
            new(todayMidnight.AddDays(-2), alice.Id, watchedMovie, "Movie", "Already Seen", 5000),
            new(todayMidnight.AddDays(-3), alice.Id, unwatchedMovie, "Movie", "Fresh Movie", 5000),
            new(todayMidnight.AddDays(-4), bob.Id, epId, "Episode", "Ongoing Show S1E2", 2500)
        };

        var catalog = new FakeCatalog(
            [alice, bob],
            new Dictionary<Guid, ResolvedVideoItem>
            {
                [watchedMovie] = MovieItem(watchedMovie, "Already Seen", lib, visible: true, watched: true, runtimeSeconds: 6000),
                [unwatchedMovie] = MovieItem(unwatchedMovie, "Fresh Movie", lib, visible: true, watched: false, runtimeSeconds: 6000),
                [epId] = EpisodeItem(partiallyWatchedShow, epId, "Ongoing Show", lib, 1, 2, visible: true, seriesFullyWatched: false, runtimeSeconds: 3000)
            });

        var service = CreateService(records, catalog, new PluginConfiguration());

        var hideWatchedResp = service.GetFeed(currentUserId, new FeedQueryOptions(HideWatched: true));
        Assert.Equal(2, hideWatchedResp.WeekSection.Items.Count);
        Assert.DoesNotContain(hideWatchedResp.WeekSection.Items, i => i.Title == "Already Seen");

        var seriesOnlyResp = service.GetFeed(currentUserId, new FeedQueryOptions(MediaType: "Series"));
        Assert.Single(seriesOnlyResp.WeekSection.Items);
        Assert.Equal("Ongoing Show", seriesOnlyResp.WeekSection.Items[0].Title);

        var moviesUnwatchedResp = service.GetFeed(currentUserId, new FeedQueryOptions(MediaType: "Movie", HideWatched: true));
        Assert.Single(moviesUnwatchedResp.WeekSection.Items);
        Assert.Equal("Fresh Movie", moviesUnwatchedResp.WeekSection.Items[0].Title);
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

    private static ResolvedVideoItem MovieItem(Guid id, string title, Guid libraryId, bool visible, bool watched, long runtimeSeconds)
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
            IsFullyWatchedByCurrentUser = watched,
            ItemRuntimeSeconds = runtimeSeconds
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
        bool seriesFullyWatched,
        long runtimeSeconds)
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
            ItemRuntimeSeconds = runtimeSeconds,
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
            DateTime windowEndExclusiveLocal)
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
