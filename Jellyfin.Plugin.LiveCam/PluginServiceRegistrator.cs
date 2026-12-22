using Jellyfin.Plugin.LiveCam.Broadcasting;
using Jellyfin.Plugin.LiveCam.LiveTv;
using Jellyfin.Plugin.LiveCam.Recording;
using MediaBrowser.Controller;
using MediaBrowser.Controller.LiveTv;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.LiveCam;

/// <summary>
/// Registers the plugin services.
/// </summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<IChannelPublisher, ChannelPublisher>();
        serviceCollection.AddSingleton<IEncoderFactory, FfmpegEncoderFactory>();
        serviceCollection.AddSingleton<BroadcastManager>();
        serviceCollection.AddSingleton<RecordingService>();
        serviceCollection.AddHostedService<BroadcastLifetimeService>();
        serviceCollection.AddHostedService<SegmentJanitor>();
        serviceCollection.AddSingleton<ILiveTvService, LiveCamTvService>();
    }
}
