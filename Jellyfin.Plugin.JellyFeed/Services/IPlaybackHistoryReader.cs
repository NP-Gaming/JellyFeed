using System;
using System.Collections.Generic;
using Jellyfin.Plugin.JellyFeed.Models;

namespace Jellyfin.Plugin.JellyFeed.Services;

/// <summary>
/// Reads video playback history from Playback Reporting's SQLite database in read-only mode.
/// </summary>
public interface IPlaybackHistoryReader
{
    /// <summary>
    /// Checks whether the Playback Reporting database exists and can be queried.
    /// </summary>
    /// <returns>Database availability and diagnostic information.</returns>
    PlaybackDatabaseStatus GetDatabaseStatus();

    /// <summary>
    /// Reads video playback activity rows whose timestamp falls within [<paramref name="windowStartLocal"/>, <paramref name="windowEndLocal"/>].
    /// </summary>
    /// <param name="windowStartLocal">Inclusive lower bound in server local time.</param>
    /// <param name="windowEndLocal">Inclusive upper bound in server local time.</param>
    /// <param name="minimumPlayDurationSeconds">Minimum play duration in seconds.</param>
    /// <returns>Matching video playback records ordered newest first.</returns>
    IReadOnlyList<PlaybackActivityRecord> ReadVideoActivity(
        DateTime windowStartLocal,
        DateTime windowEndLocal,
        int minimumPlayDurationSeconds);
}
