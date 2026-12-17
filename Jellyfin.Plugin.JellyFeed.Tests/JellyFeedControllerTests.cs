using System;
using System.Collections.Generic;
using Jellyfin.Plugin.JellyFeed.Controllers;
using Jellyfin.Plugin.JellyFeed.Models;
using Jellyfin.Plugin.JellyFeed.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Jellyfin.Plugin.JellyFeed.Tests;

public sealed class JellyFeedControllerTests
{
    [Fact]
    public void RedirectToWeb_RedirectsToStandaloneUrlWithPathBase()
    {
        var controller = CreateController(pathBase: "/jellyfin");

        var result = Assert.IsType<RedirectResult>(controller.RedirectToWeb());

        Assert.Equal("/jellyfin/JellyFeed/Web", result.Url);
    }

    [Fact]
    public void GetStandaloneWebPage_ReturnsVersionedHtmlWithNoCache()
    {
        var controller = CreateController();

        var result = Assert.IsType<ContentResult>(controller.GetStandaloneWebPage());

        Assert.Equal("text/html; charset=utf-8", result.ContentType);
        Assert.NotNull(result.Content);
        Assert.Contains("jf-standalone-page", result.Content, StringComparison.Ordinal);
        Assert.Contains("Users/AuthenticateByName", result.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("{{JELLYFEED_VERSION}}", result.Content, StringComparison.Ordinal);
        Assert.Contains("no-cache", controller.Response.Headers.CacheControl.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void EmbeddedWebAssets_AreAllServedWithExpectedContentTypesAndCaching()
    {
        var controller = CreateController();

        var page = Assert.IsType<ContentResult>(controller.GetPluginPage());
        Assert.Equal("text/html; charset=utf-8", page.ContentType);
        Assert.NotNull(page.Content);
        Assert.DoesNotContain("{{JELLYFEED_VERSION}}", page.Content, StringComparison.Ordinal);
        Assert.Contains("no-cache", controller.Response.Headers.CacheControl.ToString(), StringComparison.Ordinal);

        var jsUnversioned = Assert.IsType<FileStreamResult>(controller.GetClientScript());
        Assert.Equal("application/javascript; charset=utf-8", jsUnversioned.ContentType);
        Assert.Equal("no-cache", controller.Response.Headers.CacheControl.ToString());
        jsUnversioned.FileStream.Dispose();

        var jsVersioned = Assert.IsType<FileStreamResult>(controller.GetClientScript("1.1.1.0"));
        Assert.Equal("application/javascript; charset=utf-8", jsVersioned.ContentType);
        Assert.Contains("max-age=", controller.Response.Headers.CacheControl.ToString(), StringComparison.Ordinal);
        jsVersioned.FileStream.Dispose();

        var css = Assert.IsType<FileStreamResult>(controller.GetClientStylesheet("1.1.1.0"));
        Assert.Equal("text/css; charset=utf-8", css.ContentType);
        Assert.Contains("max-age=", controller.Response.Headers.CacheControl.ToString(), StringComparison.Ordinal);
        css.FileStream.Dispose();
    }

    private static JellyFeedController CreateController(string pathBase = "")
    {
        var controller = new JellyFeedController(
            new StubFeedService(),
            new StubCatalogAdapter(),
            new StubHistoryReader())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    Request =
                    {
                        PathBase = new PathString(pathBase)
                    }
                }
            }
        };

        return controller;
    }

    private sealed class StubFeedService : IFeedService
    {
        public FeedResponse GetFeed(Guid requestingUserId, FeedQueryOptions options) => new();
    }

    private sealed class StubCatalogAdapter : IJellyfinCatalogAdapter
    {
        public IReadOnlyDictionary<Guid, FeedUserDto> GetUsersById() => new Dictionary<Guid, FeedUserDto>();

        public ResolvedVideoItem? ResolveVideoItem(Guid itemId, Guid requestingUserId) => null;

        public IReadOnlyList<AdminLibraryOptionDto> GetVideoLibraries() => Array.Empty<AdminLibraryOptionDto>();
    }

    private sealed class StubHistoryReader : IPlaybackHistoryReader
    {
        public PlaybackDatabaseStatus GetDatabaseStatus() => new(false, false, string.Empty, 0, null);

        public IReadOnlyList<PlaybackActivityRecord> ReadVideoActivity(DateTime windowStartLocal, DateTime windowEndExclusiveLocal)
            => Array.Empty<PlaybackActivityRecord>();
    }
}
