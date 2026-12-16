using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Jellyfin.Plugin.JellyFeed.Configuration;
using Jellyfin.Plugin.JellyFeed.Models;

namespace Jellyfin.Plugin.JellyFeed.Services;

/// <summary>
/// Builds non-overlapping rolling Past Week (1-7 days) and Earlier This Month (8-30 days) video activity feeds.
/// </summary>
public sealed class FeedService : IFeedService
{
    private const int WeekWindowDays = 7;
    private const int MonthWindowDays = 30;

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
        var minAgeHours = Math.Clamp(config.MinimumAgeHours, 0, 24 * (MonthWindowDays - 1));
        var maxItemsPerSection = Math.Clamp(config.MaxItemsPerSection, 1, 200);
        var minDuration = Math.Max(0, config.MinimumPlayDurationSeconds);
        var showAttribution = config.ShowUserAttribution;

        var dbStatus = _historyReader.GetDatabaseStatus();
        var weekSubtitle = FormatWeekSubtitle(minAgeHours);
        const string MonthSubtitle = "8–30 days ago";

        if (!dbStatus.IsReadable)
        {
            return new FeedResponse
            {
                WeekSection = new FeedSectionDto("week", "Past Week", weekSubtitle, Array.Empty<FeedItemDto>()),
                MonthSection = new FeedSectionDto("month", "Earlier This Month", MonthSubtitle, Array.Empty<FeedItemDto>()),
                ShowUserAttribution = showAttribution,
                MinimumAgeHours = minAgeHours,
                DatabaseAvailable = false,
                StatusMessage = dbStatus.Message ?? "Playback Reporting database is not available."
            };
        }

        var nowLocal = _timeProvider.GetLocalNow().DateTime;
        var cutoffLocal = nowLocal.AddHours(-minAgeHours);
        var weekStartLocal = nowLocal.AddDays(-WeekWindowDays);
        var monthStartLocal = nowLocal.AddDays(-MonthWindowDays);

        var rawRecords = _historyReader.ReadVideoActivity(monthStartLocal, cutoffLocal, minDuration);

        var usersById = _catalog.GetUsersById();
        var allowedUserIds = ParseGuidSet(config.IncludedUserIds);
        var allowedLibraryIds = ParseGuidSet(config.IncludedLibraryIds);

        // Resolve and authorize every candidate record once so filter options reflect all accessible data.
        var itemCache = new Dictionary<Guid, ResolvedVideoItem?>();
        var enrichedWeek = new List<EnrichedPlay>();
        var enrichedMonth = new List<EnrichedPlay>();
        var availableUsersMap = new Dictionary<Guid, FeedUserDto>();
        var availableTypesSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var record in rawRecords)
        {
            // Strictly re-enforce the semi-private age embargo and 30-day rolling window.
            if (record.DateCreated > cutoffLocal || record.DateCreated < monthStartLocal)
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

            if (showAttribution)
            {
                availableUsersMap[watcher.Id] = watcher;
            }

            availableTypesSet.Add(resolved.MediaType);

            var enriched = new EnrichedPlay(record, resolved, watcher);
            if (record.DateCreated >= weekStartLocal)
            {
                enrichedWeek.Add(enriched);
            }
            else
            {
                enrichedMonth.Add(enriched);
            }
        }

        var effectiveUserFilter = showAttribution ? options.FilterUserId : null;
        var normalizedTypeFilter = NormalizeMediaTypeFilter(options.MediaType);

        var weekItems = BuildSectionItems(
            enrichedWeek,
            showAttribution,
            effectiveUserFilter,
            normalizedTypeFilter,
            options.HideWatched,
            maxItemsPerSection);

        var monthItems = BuildSectionItems(
            enrichedMonth,
            showAttribution,
            effectiveUserFilter,
            normalizedTypeFilter,
            options.HideWatched,
            maxItemsPerSection);

        var orderedTypes = OrderMediaTypes(availableTypesSet);
        var availableUsers = showAttribution
            ? availableUsersMap.Values.OrderBy(u => u.Name, StringComparer.OrdinalIgnoreCase).ToList()
            : new List<FeedUserDto>();

        return new FeedResponse
        {
            WeekSection = new FeedSectionDto("week", "Past Week", weekSubtitle, weekItems),
            MonthSection = new FeedSectionDto("month", "Earlier This Month", MonthSubtitle, monthItems),
            AvailableUsers = availableUsers,
            AvailableMediaTypes = orderedTypes,
            ShowUserAttribution = showAttribution,
            MinimumAgeHours = minAgeHours,
            DatabaseAvailable = true,
            StatusMessage = null
        };
    }

    private static List<FeedItemDto> BuildSectionItems(
        List<EnrichedPlay> plays,
        bool showAttribution,
        Guid? filterUserId,
        string? filterMediaType,
        bool hideWatched,
        int maxItems)
    {
        IEnumerable<EnrichedPlay> filtered = plays;

        if (filterUserId.HasValue)
        {
            filtered = filtered.Where(p => p.Watcher.Id == filterUserId.Value);
        }

        if (!string.IsNullOrEmpty(filterMediaType))
        {
            filtered = filtered.Where(p => string.Equals(p.Item.MediaType, filterMediaType, StringComparison.OrdinalIgnoreCase));
        }

        if (hideWatched)
        {
            filtered = filtered.Where(p => !p.Item.IsFullyWatchedByCurrentUser);
        }

        var grouped = showAttribution
            ? filtered.GroupBy(p => (p.Item.CanonicalItemId, WatcherId: p.Watcher.Id))
            : filtered.GroupBy(p => (p.Item.CanonicalItemId, WatcherId: Guid.Empty));

        var items = new List<FeedItemDto>();

        foreach (var group in grouped)
        {
            var orderedPlays = group.OrderByDescending(p => p.Record.DateCreated).ToList();
            var latest = orderedPlays[0];
            var totalDuration = orderedPlays.Sum(p => Math.Max(0, p.Record.PlayDurationSeconds));
            var latestUtc = latest.Record.DateCreated.Kind == DateTimeKind.Utc
                ? latest.Record.DateCreated
                : DateTime.SpecifyKind(latest.Record.DateCreated, DateTimeKind.Local).ToUniversalTime();

            var episodeCount = 0;
            string? episodeSummary = null;
            if (string.Equals(latest.Item.MediaType, "Series", StringComparison.OrdinalIgnoreCase))
            {
                var distinctEpisodes = orderedPlays
                    .Where(p => p.Item.EpisodeId.HasValue)
                    .GroupBy(p => p.Item.EpisodeId!.Value)
                    .Select(g => g.First().Item)
                    .ToList();

                episodeCount = Math.Max(1, distinctEpisodes.Count);
                episodeSummary = FormatEpisodeSummary(distinctEpisodes);
            }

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
                EpisodeCount = episodeCount,
                EpisodeSummary = episodeSummary,
                PlayCount = orderedPlays.Count,
                Watcher = showAttribution ? latest.Watcher : null,
                WatchedByCurrentUser = latest.Item.IsFullyWatchedByCurrentUser
            });
        }

        return items
            .OrderByDescending(i => i.ActivityDateUtc)
            .ThenBy(i => i.Title, StringComparer.OrdinalIgnoreCase)
            .Take(maxItems)
            .ToList();
    }

    private static string? FormatEpisodeSummary(List<ResolvedVideoItem> episodes)
    {
        var numbered = episodes
            .Where(e => e.SeasonNumber.HasValue && e.EpisodeNumber.HasValue)
            .OrderBy(e => e.SeasonNumber!.Value)
            .ThenBy(e => e.EpisodeNumber!.Value)
            .ToList();

        if (numbered.Count == 0)
        {
            return episodes.Count == 1
                ? "1 episode"
                : string.Format(CultureInfo.InvariantCulture, "{0} episodes", episodes.Count);
        }

        if (numbered.Count == 1)
        {
            var ep = numbered[0];
            return string.Format(CultureInfo.InvariantCulture, "S{0} E{1}", ep.SeasonNumber!.Value, ep.EpisodeNumber!.Value);
        }

        var first = numbered[0];
        var last = numbered[^1];
        if (first.SeasonNumber == last.SeasonNumber)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "S{0} E{1}–E{2} ({3} eps)",
                first.SeasonNumber!.Value,
                first.EpisodeNumber!.Value,
                last.EpisodeNumber!.Value,
                episodes.Count);
        }

        return string.Format(
            CultureInfo.InvariantCulture,
            "S{0} E{1}–S{2} E{3} ({4} eps)",
            first.SeasonNumber!.Value,
            first.EpisodeNumber!.Value,
            last.SeasonNumber!.Value,
            last.EpisodeNumber!.Value,
            episodes.Count);
    }

    private static string FormatWeekSubtitle(int minAgeHours)
    {
        if (minAgeHours <= 0)
        {
            return "Last 7 days";
        }

        if (minAgeHours % 24 == 0)
        {
            var days = minAgeHours / 24;
            return string.Format(CultureInfo.InvariantCulture, "{0}–7 days ago", days);
        }

        return string.Format(CultureInfo.InvariantCulture, "{0}h–7 days ago", minAgeHours);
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
