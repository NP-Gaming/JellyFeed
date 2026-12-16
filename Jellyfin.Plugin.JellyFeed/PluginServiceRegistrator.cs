using Jellyfin.Plugin.JellyFeed.Services;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.JellyFeed;

/// <summary>
/// Registers JellyFeed services with Jellyfin's dependency injection container.
/// </summary>
public sealed class PluginServiceRegistrator : IPluginServiceRegistrator
{
    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<IPlaybackHistoryReader, PlaybackHistoryReader>();
        serviceCollection.AddSingleton<IJellyfinCatalogAdapter, JellyfinCatalogAdapter>();
        serviceCollection.AddSingleton<IFeedService, FeedService>();
    }
}
