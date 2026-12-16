using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Jellyfin.Plugin.JellyFeed.Configuration;
using Jellyfin.Plugin.JellyFeed.Models;

namespace Jellyfin.Plugin.JellyFeed.Services;

/// <summary>
/// Builds non-overlapping calendar-day Past Week and Earlier This Month video activity feeds
/// with percentage-of-runtime watch duration filtering, single-card multi-watcher grouping,
/// and cross-section deduplication so titles appear only in the most recent (top) section.
/// </summary>
public sealed class FeedService : IFeedService
{
    private const int WeekWindowDays = 7;
    private const int MonthWindowDays = 30;
    private const int FallbackMinDurationSecondsWhenRuntimeUnknown = 60;

    private readonly IPlaybackHistoryReader _historyReader;
    private readonly IJellyfinCatalogAdapter _catalog;
    private readonly Func<PluginConfiguration> _configProvider;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="FeedService"/> class for runtime DI.
    /// </summary>
    /// <param name="historyReader">Read-only Playback Reporting history reader.</param>
    /// <param name="catalog">Jellyfin catalog/user adapter.</param>
    public FeedService(IPlaybackHistoryReader historyReader, IJellyfinCatalogAdapter catalog)
        : this(
            historyReader,
            catalog,
            () => Plugin.Instance?.Configuration ?? new PluginConfiguration(),
            TimeProvider.System)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FeedService"/> class with explicit configuration and time providers (for testing).
    /// </summary>
    /// <param name="historyReader">Read-only Playback Reporting history reader.</param>
    /// <param name="catalog">Jellyfin catalog/user adapter.</param>
    /// <param name="configProvider">Configuration delegate.</param>
    /// <param name="timeProvider">Clock provider.</param>
    public FeedService(
        IPlaybackHistoryReader historyReader,
        IJellyfinCatalogAdapter catalog,
        Func<PluginConfiguration> configProvider,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(historyReader);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(configProvider);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _historyReader = historyReader;
        _catalog = catalog;
        _configProvider = configProvider;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public FeedResponse GetFeed(Guid requestingUserId, FeedQueryOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var config = _configProvider();
        var minAgeDays = Math.Clamp(config.MinimumAgeDays, 0, MonthWindowDays - 1);
        var minPlayPercent = Math.Clamp(config.MinimumPlayPercent, 0, 100);
        var maxItemsPerSection = Math.Clamp(config.MaxItemsPerSection, 1, 200);
        var showAttribution = config.ShowUserAttribution;

        var dbStatus = _historyReader.GetDatabaseStatus();
        var weekSubtitle = FormatWeekSubtitle(minAgeDays);
        const string MonthSubtitle = "8–30 days ago";

        if (!dbStatus.IsReadable)
        {
            return new FeedResponse
            {
                WeekSection = new FeedSectionDto("week", "Past Week", weekSubtitle, Array.Empty<FeedItemDto>()),
                MonthSection = new FeedSectionDto("month", "Earlier This Month", MonthSubtitle, Array.Empty<FeedItemDto>()),
                ShowUserAttribution = showAttribution,
                MinimumAgeDays = minAgeDays,
                MinimumPlayPercent = minPlayPercent,
                DatabaseAvailable = false,
                StatusMessage = dbStatus.Message ?? "Playback Reporting database is not available."
            };
        }

        // Calendar-day boundaries in server local time:
        // MinimumAgeDays = 1 => cutoffExclusive = today at 00:00:00 (only activity before today / midnight).
        // MinimumAgeDays = 0 => cutoffExclusive = now + 1 tick (includes today).
        var nowLocal = _timeProvider.GetLocalNow().DateTime;
        var todayMidnight = nowLocal.Date;
        var cutoffExclusiveLocal = minAgeDays == 0
            ? nowLocal.AddTicks(1)
            : todayMidnight.AddDays(-(minAgeDays - 1));
        var weekStartLocal = todayMidnight.AddDays(-WeekWindowDays);
        var monthStartLocal = todayMidnight.AddDays(-MonthWindowDays);

        var rawRecords = _historyReader.ReadVideoActivity(monthStartLocal, cutoffExclusiveLocal);

        var usersById = _catalog.GetUsersById();
        var allowedUserIds = ParseGuidSet(config.IncludedUserIds);
        var allowedLibraryIds = ParseGuidSet(config.IncludedLibraryIds);

        var itemCache = new Dictionary<Guid, ResolvedVideoItem?>();
        var candidateWeek = new List<EnrichedPlay>();
        var candidateMonth = new List<EnrichedPlay>();

        foreach (var record in rawRecords)
        {
            if (record.DateCreated >= cutoffExclusiveLocal || record.DateCreated < monthStartLocal)
            {
                continue;
            }

            if (record.PlayDurationSeconds <= 0)
            {
                continue;
            }

            if (!config.IncludeAllUsers && !allowedUserIds.Contains(record.UserId))
            {
                continue;
            }

            if (!usersById.TryGetValue(record.UserId, out var watcher))
            {
                continue;
            }

            if (!itemCache.TryGetValue(record.ItemId, out var resolved))
            {
                resolved = _catalog.ResolveVideoItem(record.ItemId, requestingUserId);
                itemCache[record.ItemId] = resolved;
            }

            if (resolved is null || !resolved.IsVisibleToCurrentUser)
            {
                continue;
            }

            if (!config.IncludeAllVideoLibraries && !resolved.LibraryIds.Any(allowedLibraryIds.Contains))
            {
                continue;
            }

            var enriched = new EnrichedPlay(record, resolved, watcher);
            if (record.DateCreated >= weekStartLocal)
            {
                candidateWeek.Add(enriched);
            }
            else
            {
                candidateMonth.Add(enriched);
            }
        }

        // Apply minimum watch percentage per (watcher, source video item) within each section so paused/resumed
        // sessions combine cleanly while accidental short plays below MinimumPlayPercent% are excluded.
        var qualifiedWeek = FilterByMinimumWatchPercent(candidateWeek, minPlayPercent);
        var qualifiedMonth = FilterByMinimumWatchPercent(candidateMonth, minPlayPercent);

        var availableTypesSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var play in qualifiedWeek.Concat(qualifiedMonth))
        {
            availableTypesSet.Add(play.Item.MediaType);
        }

        var normalizedTypeFilter = NormalizeMediaTypeFilter(options.MediaType);

        var weekItems = BuildSectionItems(
            qualifiedWeek,
            showAttribution,
            normalizedTypeFilter,
            options.HideWatched,
            excludedCanonicalIds: null,
            maxItemsPerSection);

        // Cross-section deduplication: any Movie or Series already shown in Past Week
        // (e.g., a TV show watched across the past 4 weeks) is omitted from Earlier This Month.
        var weekCanonicalIds = new HashSet<Guid>(weekItems.Select(i => i.ItemId));

        var monthItems = BuildSectionItems(
            qualifiedMonth,
            showAttribution,
            normalizedTypeFilter,
            options.HideWatched,
            excludedCanonicalIds: weekCanonicalIds,
            maxItemsPerSection);

        var orderedTypes = OrderMediaTypes(availableTypesSet);

        return new FeedResponse
        {
            WeekSection = new FeedSectionDto("week", "Past Week", weekSubtitle, weekItems),
            MonthSection = new FeedSectionDto("month", "Earlier This Month", MonthSubtitle, monthItems),
            AvailableMediaTypes = orderedTypes,
            ShowUserAttribution = showAttribution,
            MinimumAgeDays = minAgeDays,
            MinimumPlayPercent = minPlayPercent,
            DatabaseAvailable = true,
            StatusMessage = null
        };
    }

    private static List<EnrichedPlay> FilterByMinimumWatchPercent(List<EnrichedPlay> plays, int minPlayPercent)
    {
        if (plays.Count == 0 || minPlayPercent <= 0)
        {
            return plays;
        }

        var qualifying = new List<EnrichedPlay>();

        // Group by (WatcherId, SourceItemId) where SourceItemId is the specific movie or episode.
        foreach (var group in plays.GroupBy(p => (p.Watcher.Id, p.Record.ItemId)))
        {
            var groupList = group.ToList();
            long totalPlayedSeconds = groupList.Sum(p => (long)Math.Max(0, p.Record.PlayDurationSeconds));
            var runtimeSeconds = groupList[0].Item.ItemRuntimeSeconds;

            bool meetsThreshold;
            if (runtimeSeconds is > 0)
            {
                meetsThreshold = (totalPlayedSeconds * 100.0) >= (runtimeSeconds.Value * (double)minPlayPercent);
            }
            else
            {
                meetsThreshold = totalPlayedSeconds >= FallbackMinDurationSecondsWhenRuntimeUnknown;
            }

            if (meetsThreshold)
            {
                qualifying.AddRange(groupList);
            }
        }

        return qualifying;
    }

    private static List<FeedItemDto> BuildSectionItems(
        List<EnrichedPlay> plays,
        bool showAttribution,
        string? filterMediaType,
        bool hideWatched,
        HashSet<Guid>? excludedCanonicalIds,
        int maxItems)
    {
        IEnumerable<EnrichedPlay> filtered = plays;

        if (!string.IsNullOrEmpty(filterMediaType))
        {
            filtered = filtered.Where(p => string.Equals(p.Item.MediaType, filterMediaType, StringComparison.OrdinalIgnoreCase));
        }

        if (hideWatched)
        {
            filtered = filtered.Where(p => !p.Item.IsFullyWatchedByCurrentUser);
        }

        if (excludedCanonicalIds is { Count: > 0 })
        {
            filtered = filtered.Where(p => !excludedCanonicalIds.Contains(p.Item.CanonicalItemId));
        }

        // Group by CanonicalItemId so a Movie or TV Series appears once per section,
        // combining multiple users who watched the same title onto one card.
        var items = new List<FeedItemDto>();

        foreach (var group in filtered.GroupBy(p => p.Item.CanonicalItemId))
        {
            var orderedPlays = group.OrderByDescending(p => p.Record.DateCreated).ToList();
            var latest = orderedPlays[0];
            var totalDuration = orderedPlays.Sum(p => Math.Max(0, p.Record.PlayDurationSeconds));
            var latestUtc = latest.Record.DateCreated.Kind == DateTimeKind.Utc
                ? latest.Record.DateCreated
                : DateTime.SpecifyKind(latest.Record.DateCreated, DateTimeKind.Local).ToUniversalTime();

            IReadOnlyList<FeedUserDto> watchers = showAttribution
                ? orderedPlays
                    .GroupBy(p => p.Watcher.Id)
                    .Select(g => g.First().Watcher)
                    .ToList()
                : Array.Empty<FeedUserDto>();

            items.Add(new FeedItemDto
            {
                ItemId = latest.Item.CanonicalItemId,
                PrimaryImageItemId = latest.Item.PrimaryImageItemId,
                PrimaryImageTag = latest.Item.PrimaryImageTag,
                Title = latest.Item.Title,
                MediaType = latest.Item.MediaType,
                ProductionYear = latest.Item.ProductionYear,
                CommunityRating = latest.Item.CommunityRating,
                Genres = latest.Item.Genres,
                ActivityDateUtc = latestUtc,
                TotalPlayDurationSeconds = totalDuration,
                PlayCount = orderedPlays.Count,
                Watchers = watchers,
                WatchedByCurrentUser = latest.Item.IsFullyWatchedByCurrentUser
            });
        }

        return items
            .OrderByDescending(i => i.ActivityDateUtc)
            .ThenBy(i => i.Title, StringComparer.OrdinalIgnoreCase)
            .Take(maxItems)
            .ToList();
    }

    private static string FormatWeekSubtitle(int minAgeDays)
    {
        return minAgeDays switch
        {
            0 => "Today – 7 days ago",
            1 => "Yesterday – 7 days ago",
            _ => string.Format(CultureInfo.InvariantCulture, "{0}–7 days ago", minAgeDays)
        };
    }

    private static string? NormalizeMediaTypeFilter(string? rawType)
    {
        if (string.IsNullOrWhiteSpace(rawType) || string.Equals(rawType, "all", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return rawType.Trim() switch
        {
            var t when t.Equals("movie", StringComparison.OrdinalIgnoreCase) || t.Equals("movies", StringComparison.OrdinalIgnoreCase) => "Movie",
            var t when t.Equals("series", StringComparison.OrdinalIgnoreCase) || t.Equals("show", StringComparison.OrdinalIgnoreCase) || t.Equals("shows", StringComparison.OrdinalIgnoreCase) || t.Equals("episode", StringComparison.OrdinalIgnoreCase) => "Series",
            var t when t.Equals("musicvideo", StringComparison.OrdinalIgnoreCase) || t.Equals("musicvideos", StringComparison.OrdinalIgnoreCase) => "MusicVideo",
            var t when t.Equals("video", StringComparison.OrdinalIgnoreCase) || t.Equals("videos", StringComparison.OrdinalIgnoreCase) => "Video",
            _ => rawType.Trim()
        };
    }

    private static List<string> OrderMediaTypes(HashSet<string> types)
    {
        string[] preferredOrder = ["Movie", "Series", "MusicVideo", "Video"];
        var ordered = new List<string>();
        foreach (var candidate in preferredOrder)
        {
            if (types.Contains(candidate))
            {
                ordered.Add(candidate);
            }
        }

        return ordered;
    }

    private static HashSet<Guid> ParseGuidSet(string[]? rawIds)
    {
        var set = new HashSet<Guid>();
        if (rawIds is null)
        {
            return set;
        }

        foreach (var raw in rawIds)
        {
            if (Guid.TryParse(raw, out var parsed))
            {
                set.Add(parsed);
            }
        }

        return set;
    }

    private sealed record EnrichedPlay(
        PlaybackActivityRecord Record,
        ResolvedVideoItem Item,
        FeedUserDto Watcher);
}
