using System;
using System.IO;
using System.Linq;
using System.Net.Mime;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using Jellyfin.Plugin.JellyFeed.Configuration;
using Jellyfin.Plugin.JellyFeed.Models;
using Jellyfin.Plugin.JellyFeed.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.JellyFeed.Controllers;

/// <summary>
/// HTTP API and Plugin Pages endpoints for JellyFeed.
/// </summary>
[ApiController]
[Route("JellyFeed")]
public sealed class JellyFeedController : ControllerBase
{
    private const string EmbeddedResourcePrefix = "Jellyfin.Plugin.JellyFeed.Web.";

    private readonly IFeedService _feedService;
    private readonly IJellyfinCatalogAdapter _catalogAdapter;
    private readonly IPlaybackHistoryReader _historyReader;

    /// <summary>
    /// Initializes a new instance of the <see cref="JellyFeedController"/> class.
    /// </summary>
    /// <param name="feedService">Feed aggregation service.</param>
    /// <param name="catalogAdapter">Jellyfin catalog/user adapter.</param>
    /// <param name="historyReader">Playback Reporting history reader.</param>
    public JellyFeedController(
        IFeedService feedService,
        IJellyfinCatalogAdapter catalogAdapter,
        IPlaybackHistoryReader historyReader)
    {
        ArgumentNullException.ThrowIfNull(feedService);
        ArgumentNullException.ThrowIfNull(catalogAdapter);
        ArgumentNullException.ThrowIfNull(historyReader);

        _feedService = feedService;
        _catalogAdapter = catalogAdapter;
        _historyReader = historyReader;
    }

    /// <summary>
    /// Redirects the base <c>/JellyFeed</c> path to the standalone <c>/JellyFeed/Web</c> page.
    /// </summary>
    /// <returns>Redirect to <c>/JellyFeed/Web</c>.</returns>
    [HttpGet("")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status302Found)]
    public ActionResult RedirectToWeb()
    {
        var basePath = Request?.PathBase.Value?.TrimEnd('/') ?? string.Empty;
        return Redirect($"{basePath}/JellyFeed/Web");
    }

    /// <summary>
    /// Serves the standalone JellyFeed web page at <c>/JellyFeed/Web</c> (works without Plugin Pages or File Transformation).
    /// </summary>
    /// <returns>The standalone HTML page.</returns>
    [HttpGet("Web")]
    [AllowAnonymous]
    [Produces("text/html")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult GetStandaloneWebPage()
    {
        return ServeVersionedHtmlResource("standalone.html");
    }

    /// <summary>
    /// Serves the JellyFeed HTML fragment loaded by Plugin Pages inside Jellyfin's user interface.
    /// </summary>
    /// <returns>The embedded HTML page fragment.</returns>
    [HttpGet("Page")]
    [Authorize]
    [Produces("text/html")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult GetPluginPage()
    {
        return ServeVersionedHtmlResource("jellyfeed.html");
    }

    /// <summary>
    /// Serves the embedded JellyFeed client JavaScript module.
    /// </summary>
    /// <param name="v">Optional plugin version query parameter for immutable caching.</param>
    /// <returns>The embedded JavaScript file.</returns>
    [HttpGet("Client/jellyfeed.js")]
    [AllowAnonymous]
    [Produces("application/javascript")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult GetClientScript([FromQuery] string? v = null)
    {
        return ServeEmbeddedResource("jellyfeed.js", "application/javascript; charset=utf-8", hasVersionQuery: !string.IsNullOrWhiteSpace(v));
    }

    /// <summary>
    /// Serves the embedded JellyFeed client stylesheet.
    /// </summary>
    /// <param name="v">Optional plugin version query parameter for immutable caching.</param>
    /// <returns>The embedded CSS file.</returns>
    [HttpGet("Client/jellyfeed.css")]
    [AllowAnonymous]
    [Produces("text/css")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult GetClientStylesheet([FromQuery] string? v = null)
    {
        return ServeEmbeddedResource("jellyfeed.css", "text/css; charset=utf-8", hasVersionQuery: !string.IsNullOrWhiteSpace(v));
    }

    /// <summary>
    /// Returns minimal public UI settings for the authenticated web client.
    /// </summary>
    /// <returns>Client UI configuration.</returns>
    [HttpGet("Client/Config")]
    [Authorize]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(typeof(ClientConfigDto), StatusCodes.Status200OK)]
    public ActionResult<ClientConfigDto> GetClientConfig()
    {
        var config = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        var label = string.IsNullOrWhiteSpace(config.SidebarLabel) ? "JellyFeed" : config.SidebarLabel.Trim();

        return Ok(new ClientConfigDto(
            config.EnablePluginPage,
            label,
            config.ShowUserAttribution));
    }

    /// <summary>
    /// Returns the delayed rolling Past Week and Earlier This Month video activity feed for the current user.
    /// </summary>
    /// <param name="mediaType">Optional media type filter ("all", "Movie", "Series", "MusicVideo", "Video").</param>
    /// <param name="hideWatched">When true, excludes items that the current user has fully watched.</param>
    /// <returns>The filtered JellyFeed response.</returns>
    [HttpGet("Feed")]
    [Authorize]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(typeof(FeedResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<FeedResponse> GetFeed(
        [FromQuery] string? mediaType = null,
        [FromQuery] bool hideWatched = false)
    {
        if (!TryGetCurrentUserId(out var currentUserId))
        {
            return Unauthorized();
        }

        var response = _feedService.GetFeed(
            currentUserId,
            new FeedQueryOptions(mediaType, hideWatched));

        return Ok(response);
    }

    /// <summary>
    /// Returns available video libraries, Jellyfin users, and companion plugin diagnostics for the admin settings page.
    /// </summary>
    /// <returns>Admin metadata DTO.</returns>
    [HttpGet("Admin/Metadata")]
    [Authorize(Policy = "RequiresElevation")]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(typeof(AdminMetadataDto), StatusCodes.Status200OK)]
    public ActionResult<AdminMetadataDto> GetAdminMetadata()
    {
        var users = _catalogAdapter.GetUsersById()
            .Values
            .OrderBy(u => u.Name, StringComparer.OrdinalIgnoreCase)
            .Select(u => new AdminUserOptionDto(u.Id.ToString("D"), u.Name))
            .ToList();

        var libraries = _catalogAdapter.GetVideoLibraries();
        var dbStatus = _historyReader.GetDatabaseStatus();

        return Ok(new AdminMetadataDto
        {
            PluginPagesDetected = PluginPagesIntegration.IsRegistered,
            PluginPagesStatus = PluginPagesIntegration.RegistrationStatus,
            DatabaseStatus = dbStatus,
            VideoLibraries = libraries,
            Users = users
        });
    }

    private ActionResult ServeVersionedHtmlResource(string fileName)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = EmbeddedResourcePrefix + fileName;
        using var stream = assembly.GetManifestResourceStream(resourceName);

        if (stream is null)
        {
            return NotFound();
        }

        using var reader = new StreamReader(stream, Encoding.UTF8);
        var version = Plugin.Instance?.Version.ToString()
            ?? assembly.GetName().Version?.ToString()
            ?? "1";
        var html = reader.ReadToEnd().Replace("{{JELLYFEED_VERSION}}", version, StringComparison.Ordinal);

        Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
        return Content(html, "text/html; charset=utf-8", Encoding.UTF8);
    }

    private ActionResult ServeEmbeddedResource(string fileName, string contentType, bool hasVersionQuery)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = EmbeddedResourcePrefix + fileName;
        var stream = assembly.GetManifestResourceStream(resourceName);

        if (stream is null)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = hasVersionQuery
            ? "public, max-age=86400"
            : "no-cache";
        return File(stream, contentType);
    }

    private bool TryGetCurrentUserId(out Guid userId)
    {
        var claimValue = User.FindFirst("Jellyfin-UserId")?.Value
            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value;

        return Guid.TryParse(claimValue, out userId);
    }
}
