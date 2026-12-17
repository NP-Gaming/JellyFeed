using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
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
    public void GetStandaloneWebPage_ReturnsEmbeddedHtmlShell()
    {
        var controller = CreateController();

        var result = Assert.IsType<FileStreamResult>(controller.GetStandaloneWebPage());

        Assert.Equal("text/html; charset=utf-8", result.ContentType);
        using var reader = new StreamReader(result.FileStream, Encoding.UTF8);
        var html = reader.ReadToEnd();
        Assert.Contains("jf-standalone-page", html, StringComparison.Ordinal);
        Assert.Contains("Users/AuthenticateByName", html, StringComparison.Ordinal);
    }

    [Fact]
    public void EmbeddedWebAssets_AreAllServedWithExpectedContentTypes()
    {
        var controller = CreateController();

        var page = Assert.IsType<FileStreamResult>(controller.GetPluginPage());
        Assert.Equal("text/html; charset=utf-8", page.ContentType);
        page.FileStream.Dispose();

        var js = Assert.IsType<FileStreamResult>(controller.GetClientScript());
        Assert.Equal("application/javascript; charset=utf-8", js.ContentType);
        js.FileStream.Dispose();

        var css = Assert.IsType<FileStreamResult>(controller.GetClientStylesheet());
        Assert.Equal("text/css; charset=utf-8", css.ContentType);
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
