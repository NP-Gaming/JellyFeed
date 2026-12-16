using System;
using System.Text.RegularExpressions;
using MediaBrowser.Common.Net;

namespace Jellyfin.Plugin.JellyFeed.Services;

/// <summary>
/// Non-destructive in-memory <c>index.html</c> patch invoked by the File Transformation plugin.
/// </summary>
public static class IndexHtmlTransformation
{
    private const string MarkerAttribute = "data-plugin=\"JellyFeed\"";
    private static readonly Regex ClosingBodyRegex = new("</body>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Callback invoked by File Transformation via reflection when <c>index.html</c> is served.
    /// </summary>
    /// <param name="payload">Incoming file content payload.</param>
    /// <returns>Transformed HTML content, or the original content unchanged when skipped.</returns>
    public static string TransformIndexHtml(FileTransformationPatchPayload? payload)
    {
        if (payload?.Contents is null)
        {
            return string.Empty;
        }

        var plugin = Plugin.Instance;
        if (plugin is null || !plugin.Configuration.EnableSidebarInjection)
        {
            return payload.Contents;
        }

        var baseUrl = plugin.ServerConfigurationManager.GetNetworkConfiguration().BaseUrl;
        var version = plugin.Version.ToString();

        return ApplyTransformation(payload.Contents, baseUrl, version, enableInjection: true);
    }

    /// <summary>
    /// Pure, idempotent transformation helper for injecting JellyFeed client assets into <c>index.html</c>.
    /// </summary>
    /// <param name="html">Original HTML content.</param>
    /// <param name="baseUrl">Optional Jellyfin BaseUrl path prefix.</param>
    /// <param name="version">Plugin version string for cache busting.</param>
    /// <param name="enableInjection">Whether injection is enabled.</param>
    /// <returns>Transformed HTML or the original string unchanged.</returns>
    public static string ApplyTransformation(string? html, string? baseUrl, string version, bool enableInjection)
    {
        if (string.IsNullOrEmpty(html) || !enableInjection)
        {
            return html ?? string.Empty;
        }

        if (html.Contains(MarkerAttribute, StringComparison.OrdinalIgnoreCase))
        {
            return html;
        }

        if (!ClosingBodyRegex.IsMatch(html))
        {
            return html;
        }

        var prefix = NormalizeBaseUrl(baseUrl);
        var encodedVersion = Uri.EscapeDataString(string.IsNullOrWhiteSpace(version) ? "1" : version);

        var injection =
            $"<link rel=\"stylesheet\" {MarkerAttribute} href=\"{prefix}/JellyFeed/Client/jellyfeed.css?v={encodedVersion}\" />" +
            $"<script defer {MarkerAttribute} src=\"{prefix}/JellyFeed/Client/jellyfeed.js?v={encodedVersion}\"></script>";

        return ClosingBodyRegex.Replace(html, $"{injection}$0", 1);
    }

    private static string NormalizeBaseUrl(string? baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return string.Empty;
        }

        var trimmed = baseUrl.Trim().Trim('/');
        return trimmed.Length == 0 ? string.Empty : $"/{trimmed}";
    }
}
