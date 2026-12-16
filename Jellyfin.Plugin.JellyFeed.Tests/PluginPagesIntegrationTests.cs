using System.Text.Json;
using Jellyfin.Plugin.JellyFeed.Configuration;
using Jellyfin.Plugin.JellyFeed.Services;
using Xunit;

namespace Jellyfin.Plugin.JellyFeed.Tests;

public sealed class PluginPagesIntegrationTests
{
    [Fact]
    public void BuildRegistrationPayloadJson_ProducesValidPluginPagesV3Schema()
    {
        var config = new PluginConfiguration
        {
            SidebarLabel = "  Watch Feed  "
        };

        var json = PluginPagesIntegration.BuildRegistrationPayloadJson(config);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.Equal(PluginPagesIntegration.PageId, root.GetProperty("Id").GetString());
        Assert.Equal(PluginPagesIntegration.PageUrl, root.GetProperty("Url").GetString());
        Assert.Equal("Watch Feed", root.GetProperty("DisplayText").GetString());
        Assert.Equal(PluginPagesIntegration.PageIcon, root.GetProperty("Icon").GetString());
        Assert.Equal("Jellyfin.Plugin.JellyFeed", root.GetProperty("IsEnabledAssembly").GetString());
        Assert.Equal(nameof(PluginPagesIntegration), root.GetProperty("IsEnabledClass").GetString());
        Assert.Equal(nameof(PluginPagesIntegration.IsPageEnabled), root.GetProperty("IsEnabledMethod").GetString());
    }

    [Fact]
    public void BuildRegistrationPayloadJson_FallsBackToDefaultLabelWhenBlank()
    {
        var config = new PluginConfiguration
        {
            SidebarLabel = "   "
        };

        var json = PluginPagesIntegration.BuildRegistrationPayloadJson(config);
        using var doc = JsonDocument.Parse(json);

        Assert.Equal("JellyFeed", doc.RootElement.GetProperty("DisplayText").GetString());
    }

    [Fact]
    public void IsPageEnabled_RejectsMismatchedPageId()
    {
        Assert.True(PluginPagesIntegration.IsPageEnabled(PluginPagesIntegration.PageId));
        Assert.False(PluginPagesIntegration.IsPageEnabled("Some.Other.Plugin"));
    }
}
