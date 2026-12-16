using System;
using Jellyfin.Plugin.JellyFeed.Services;
using Xunit;

namespace Jellyfin.Plugin.JellyFeed.Tests;

public sealed class IndexHtmlTransformationTests
{
    private const string SampleHtml = "<!DOCTYPE html><html><head><title>Jellyfin</title></head><body><div id=\"root\"></div></body></html>";

    [Fact]
    public void ApplyTransformation_InjectsCssAndJsBeforeClosingBody()
    {
        var result = IndexHtmlTransformation.ApplyTransformation(SampleHtml, baseUrl: null, version: "0.1.0.0", enableInjection: true);

        Assert.Contains("data-plugin=\"JellyFeed\"", result, StringComparison.Ordinal);
        Assert.Contains("/JellyFeed/Client/jellyfeed.css?v=0.1.0.0", result, StringComparison.Ordinal);
        Assert.Contains("/JellyFeed/Client/jellyfeed.js?v=0.1.0.0", result, StringComparison.Ordinal);
        Assert.EndsWith("</body></html>", result, StringComparison.Ordinal);
    }

    [Fact]
    public void ApplyTransformation_PrependsNormalizedBaseUrl()
    {
        var result = IndexHtmlTransformation.ApplyTransformation(SampleHtml, baseUrl: "/jellyfin/", version: "1.0.0", enableInjection: true);

        Assert.Contains("href=\"/jellyfin/JellyFeed/Client/jellyfeed.css?v=1.0.0\"", result, StringComparison.Ordinal);
        Assert.Contains("src=\"/jellyfin/JellyFeed/Client/jellyfeed.js?v=1.0.0\"", result, StringComparison.Ordinal);
    }

    [Fact]
    public void ApplyTransformation_IsIdempotent()
    {
        var once = IndexHtmlTransformation.ApplyTransformation(SampleHtml, baseUrl: string.Empty, version: "0.1.0.0", enableInjection: true);
        var twice = IndexHtmlTransformation.ApplyTransformation(once, baseUrl: string.Empty, version: "0.1.0.0", enableInjection: true);

        Assert.Equal(once, twice);
    }

    [Fact]
    public void ApplyTransformation_ReturnsUnchangedWhenDisabledOrMissingBody()
    {
        var disabled = IndexHtmlTransformation.ApplyTransformation(SampleHtml, baseUrl: null, version: "0.1.0.0", enableInjection: false);
        Assert.Equal(SampleHtml, disabled);

        const string Fragment = "<div>no closing body</div>";
        var missingBody = IndexHtmlTransformation.ApplyTransformation(Fragment, baseUrl: null, version: "0.1.0.0", enableInjection: true);
        Assert.Equal(Fragment, missingBody);

        var empty = IndexHtmlTransformation.ApplyTransformation(null, baseUrl: null, version: "0.1.0.0", enableInjection: true);
        Assert.Equal(string.Empty, empty);
    }
}
