namespace Jellyfin.Plugin.JellyFeed.Models;

/// <summary>
/// Status information for the Playback Reporting SQLite database.
/// </summary>
/// <param name="DatabaseExists">Whether the database file exists on disk.</param>
/// <param name="IsReadable">Whether the PlaybackActivity table could be queried.</param>
/// <param name="DatabasePath">The resolved path to playback_reporting.db.</param>
/// <param name="VideoActivityCount">Total video rows found in PlaybackActivity, if readable.</param>
/// <param name="Message">Optional diagnostic message.</param>
public sealed record PlaybackDatabaseStatus(
    bool DatabaseExists,
    bool IsReadable,
    string DatabasePath,
    long VideoActivityCount,
    string? Message);
