using System;
using System.Globalization;
using System.IO;
using Jellyfin.Plugin.LiveCam.Broadcasting;
using MediaBrowser.Controller.LiveTv;
using MediaBrowser.Model.LiveTv;

namespace Jellyfin.Plugin.LiveCam.LiveTv;

/// <summary>
/// The description of the channels, used both for direct publishing and by guide refreshes.
/// </summary>
internal static class ChannelDefinition
{
    public const string ServiceName = "LiveCam";

    public static string ChannelName
    {
        get
        {
            var name = Plugin.Instance?.Configuration.ChannelName?.Trim();
            return string.IsNullOrEmpty(name) ? ServiceName : name;
        }
    }

    // The first channel keeps the id it had when there was only one.
    public static string ChannelId(int slot) => slot == 1 ? "livecam" : "livecam" + slot.ToString(CultureInfo.InvariantCulture);

    public static string NameOf(int slot) => slot == 1 ? ChannelName : ChannelName + " " + slot.ToString(CultureInfo.InvariantCulture);

    // Viewers pick a channel by what it shows.
    public static string NameOf(Broadcast broadcast) => broadcast.Title.Length == 0 ? NameOf(broadcast.Slot) : broadcast.Title;

    public static ChannelInfo CreateChannel(Broadcast broadcast) => new()
    {
        Id = ChannelId(broadcast.Slot),
        Name = NameOf(broadcast),
        ChannelType = ChannelType.TV,
        ImagePath = EnsureImage(),
        HasImage = true,
        IsHD = true
    };

    public static ProgramInfo CreateProgram(Broadcast broadcast) => new()
    {
        Id = "livecam_" + broadcast.Id,
        ChannelId = ChannelId(broadcast.Slot),
        Name = NameOf(broadcast),
        StartDate = broadcast.StartedUtc,
        EndDate = broadcast.StartedUtc.AddHours(12),
        IsLive = true,
        ImagePath = EnsureImage(),
        HasImage = true,
        IsHD = broadcast.Settings.Height >= 720
    };

    /// <summary>
    /// Writes the configured or built-in channel image to the plugin data folder.
    /// The file name changes with the content so Jellyfin picks up a new image.
    /// </summary>
    private static string? EnsureImage()
    {
        var plugin = Plugin.Instance;
        if (plugin is null)
        {
            return null;
        }

        var (bytes, extension) = ReadImage(plugin.Configuration.ChannelImage);
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))[..16];
        var path = Path.Combine(plugin.DataFolderPath, "channel-" + hash + extension);
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(plugin.DataFolderPath);
            File.WriteAllBytes(path, bytes);
        }

        return path;
    }

    private static (byte[] Bytes, string Extension) ReadImage(string? configured)
    {
        if (!string.IsNullOrEmpty(configured) && configured.Length <= 3_000_000)
        {
            var buffer = new byte[configured.Length];
            if (Convert.TryFromBase64String(configured, buffer, out var written) && written > 4)
            {
                var bytes = buffer[..written];
                if (bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47)
                {
                    return (bytes, ".png");
                }

                if (bytes[0] == 0xFF && bytes[1] == 0xD8)
                {
                    return (bytes, ".jpg");
                }
            }
        }

        using var stream = typeof(ChannelDefinition).Assembly.GetManifestResourceStream("Jellyfin.Plugin.LiveCam.Images.channel.png")
            ?? throw new InvalidOperationException("The built-in channel image is missing.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return (memory.ToArray(), ".png");
    }
}
