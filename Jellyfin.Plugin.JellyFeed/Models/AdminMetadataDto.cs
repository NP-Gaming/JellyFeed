using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.JellyFeed.Models;

/// <summary>
/// Diagnostic and option metadata returned to the admin plugin settings page.
/// </summary>
public sealed record AdminMetadataDto
{
    /// <summary>
    /// Gets a value indicating whether the File Transformation plugin was detected and registered.
    /// </summary>
    public bool FileTransformationDetected { get; init; }

    /// <summary>
    /// Gets a status message describing the File Transformation integration state.
    /// </summary>
    public string FileTransformationStatus { get; init; } = string.Empty;

    /// <summary>
    /// Gets the Playback Reporting SQLite database status.
    /// </summary>
    public PlaybackDatabaseStatus DatabaseStatus { get; init; } = new(false, false, string.Empty, 0, null);

    /// <summary>
    /// Gets the available video-capable libraries on the server.
    /// </summary>
    public IReadOnlyList<AdminLibraryOptionDto> VideoLibraries { get; init; } = Array.Empty<AdminLibraryOptionDto>();

    /// <summary>
    /// Gets the available Jellyfin users on the server.
    /// </summary>
    public IReadOnlyList<AdminUserOptionDto> Users { get; init; } = Array.Empty<AdminUserOptionDto>();
}
