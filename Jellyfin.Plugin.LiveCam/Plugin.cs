using System;
using System.Collections.Generic;
using System.Globalization;
using Jellyfin.Plugin.LiveCam.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.LiveCam;

/// <summary>
/// The LiveCam plugin: live webcam broadcasting from the browser into Jellyfin Live TV.
/// </summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Plugin"/> class.
    /// </summary>
    /// <param name="applicationPaths">The application paths.</param>
    /// <param name="xmlSerializer">The XML serializer.</param>
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    /// <summary>
    /// Gets the current plugin instance.
    /// </summary>
    public static Plugin? Instance { get; private set; }

    /// <inheritdoc />
    public override string Name => "LiveCam";

    /// <inheritdoc />
    public override Guid Id => Guid.Parse("7b0c7a52-3a1f-4f0a-9d2e-5c6b1a9e4d31");

    /// <inheritdoc />
    public override string Description => "Stream your webcam from the browser to your Jellyfin users as a Live TV channel.";

    /// <inheritdoc />
    public IEnumerable<PluginPageInfo> GetPages()
    {
        var ns = GetType().Namespace;

        // The first page is the one opened from the plugin catalogue ("Settings").
        return
        [
            new PluginPageInfo
            {
                Name = "LiveCamSettings",
                EmbeddedResourcePath = string.Format(CultureInfo.InvariantCulture, "{0}.Configuration.configPage.html", ns)
            },
            new PluginPageInfo
            {
                Name = "LiveCamSettingsJs",
                EmbeddedResourcePath = string.Format(CultureInfo.InvariantCulture, "{0}.Configuration.configPage.js", ns)
            },
            new PluginPageInfo
            {
                Name = "LiveCam",
                DisplayName = "LiveCam",
                EnableInMainMenu = true,
                MenuIcon = "videocam",
                EmbeddedResourcePath = string.Format(CultureInfo.InvariantCulture, "{0}.Web.broadcastPage.html", ns)
            },
            new PluginPageInfo
            {
                Name = "LiveCamBroadcastJs",
                EmbeddedResourcePath = string.Format(CultureInfo.InvariantCulture, "{0}.Web.broadcastPage.js", ns)
            }
        ];
    }
}
