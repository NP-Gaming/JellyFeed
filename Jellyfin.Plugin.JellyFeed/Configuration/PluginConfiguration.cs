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
        EnablePluginPage = true;
        SidebarLabel = "JellyFeed";
        MinimumAgeDays = 1;
        MinimumPlayPercent = 10;
        ShowUserAttribution = true;
        IncludeAllVideoLibraries = true;
        IncludedLibraryIds = Array.Empty<string>();
        IncludeAllUsers = true;
        IncludedUserIds = Array.Empty<string>();
        MaxItemsPerSection = 30;
    }

    /// <summary>
    /// Gets or sets a value indicating whether the JellyFeed page is enabled in Plugin Pages.
    /// </summary>
    public bool EnablePluginPage { get; set; }

    /// <summary>
    /// Gets or sets the display label shown in the Jellyfin navigation menu via Plugin Pages.
    /// </summary>
    public string SidebarLabel { get; set; }

    /// <summary>
    /// Gets or sets the number of calendar days to delay activity before appearing in the feed.
    /// Defaults to 1 (anything watched before today / midnight). Set to 0 to include today.
    /// </summary>
    public int MinimumAgeDays { get; set; }

    /// <summary>
    /// Gets or sets the minimum percentage (0-100) of an item's total runtime that must be watched for it to appear in the feed.
    /// Defaults to 10%.
    /// </summary>
    public int MinimumPlayPercent { get; set; }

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
