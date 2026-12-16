using System;
using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.JellyFeed.Configuration;

/// <summary>
/// Configuration options for the JellyFeed plugin.
/// </summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PluginConfiguration"/> class.
    /// </summary>
    public PluginConfiguration()
    {
        EnableSidebarInjection = true;
        SidebarLabel = "JellyFeed";
        MinimumAgeHours = 24;
        MinimumPlayDurationSeconds = 180;
        ShowUserAttribution = true;
        IncludeAllVideoLibraries = true;
        IncludedLibraryIds = Array.Empty<string>();
        IncludeAllUsers = true;
        IncludedUserIds = Array.Empty<string>();
        MaxItemsPerSection = 30;
    }

    /// <summary>
    /// Gets or sets a value indicating whether to inject the JellyFeed sidebar link via File Transformation.
    /// </summary>
    public bool EnableSidebarInjection { get; set; }

    /// <summary>
    /// Gets or sets the display label shown in the Jellyfin navigation sidebar.
    /// </summary>
    public string SidebarLabel { get; set; }

    /// <summary>
    /// Gets or sets the minimum age in hours that playback records must reach before appearing in the feed.
    /// Defaults to 24 hours (1 day) for semi-private delayed discovery.
    /// </summary>
    public int MinimumAgeHours { get; set; }

    /// <summary>
    /// Gets or sets the minimum playback duration in seconds required for a playback event to be included.
    /// </summary>
    public int MinimumPlayDurationSeconds { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to show which user watched each item and enable the user filter.
    /// </summary>
    public bool ShowUserAttribution { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether all video libraries are included.
    /// When false, only libraries listed in <see cref="IncludedLibraryIds"/> are included.
    /// </summary>
    public bool IncludeAllVideoLibraries { get; set; }

    /// <summary>
    /// Gets or sets the IDs of video libraries explicitly included in the feed when <see cref="IncludeAllVideoLibraries"/> is false.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "XML serialization by Jellyfin BasePluginConfiguration requires array/mutable collection support.")]
    public string[] IncludedLibraryIds { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether all Jellyfin users are included in the feed.
    /// When false, only users listed in <see cref="IncludedUserIds"/> are included.
    /// </summary>
    public bool IncludeAllUsers { get; set; }

    /// <summary>
    /// Gets or sets the IDs of Jellyfin users explicitly included in the feed when <see cref="IncludeAllUsers"/> is false.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "XML serialization by Jellyfin BasePluginConfiguration requires array/mutable collection support.")]
    public string[] IncludedUserIds { get; set; }

    /// <summary>
    /// Gets or sets the maximum number of cards returned in each rolling section.
    /// </summary>
    public int MaxItemsPerSection { get; set; }
}
