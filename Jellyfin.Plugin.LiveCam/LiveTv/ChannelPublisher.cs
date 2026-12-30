using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Plugin.LiveCam.Broadcasting;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.LiveTv;
using MediaBrowser.Controller.Session;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.LiveCam.LiveTv;

/// <summary>
/// Writes only the LiveCam channels and programmes into the library. A full guide refresh would
/// refresh every other Live TV source as well, which is slow on large setups.
/// </summary>
public class ChannelPublisher : IChannelPublisher
{
    // Must match Jellyfin.LiveTv.LiveTvDtoService, so that a later guide refresh finds the same items.
    private const string InternalVersionNumber = "4";
    private const string ProgramServiceName = "Emby";
    private const string ExternalServiceTag = "ExternalServiceId";

    private readonly ILibraryManager _libraryManager;
    private readonly IServiceProvider _services;
    private readonly ILogger<ChannelPublisher> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChannelPublisher"/> class.
    /// </summary>
    /// <param name="libraryManager">The library manager.</param>
    /// <param name="services">Used to resolve the Live TV manager late; it depends on all Live TV services.</param>
    /// <param name="logger">The logger.</param>
    public ChannelPublisher(ILibraryManager libraryManager, IServiceProvider services, ILogger<ChannelPublisher> logger)
    {
        _libraryManager = libraryManager;
        _services = services;
        _logger = logger;
    }

    private Guid InternalChannelId(int slot) => _libraryManager.GetNewItemId(
        (ChannelDefinition.ServiceName + ChannelDefinition.ChannelId(slot) + InternalVersionNumber).ToLowerInvariant(),
        typeof(LiveTvChannel));

    /// <inheritdoc />
    public async Task PublishAsync(Broadcast broadcast)
    {
        ArgumentNullException.ThrowIfNull(broadcast);

        var info = ChannelDefinition.CreateProgram(broadcast);
        var programId = _libraryManager.GetNewItemId(
            (ProgramServiceName + info.Id + InternalVersionNumber).ToLowerInvariant(),
            typeof(LiveTvProgram));
        var channelId = InternalChannelId(broadcast.Slot);

        var channel = _libraryManager.GetItemById(channelId) as LiveTvChannel;
        if (channel is null)
        {
            var folder = _services.GetRequiredService<ILiveTvManager>().GetInternalLiveTvFolder(CancellationToken.None);
            var channelInfo = ChannelDefinition.CreateChannel(broadcast);
            channel = new LiveTvChannel
            {
                Id = channelId,
                Name = channelInfo.Name,
                DateCreated = DateTime.UtcNow,
                ParentId = folder.Id,
                ChannelType = channelInfo.ChannelType,
                ServiceName = ChannelDefinition.ServiceName,
                ExternalId = channelInfo.Id
            };
            channel.SetProviderId(ExternalServiceTag, ChannelDefinition.ServiceName);
            if (channelInfo.ImagePath is not null)
            {
                channel.SetImagePath(ImageType.Primary, channelInfo.ImagePath);
            }

            _libraryManager.CreateItem(channel, folder);
            await channel.UpdateToRepositoryAsync(ItemUpdateType.MetadataImport, CancellationToken.None).ConfigureAwait(false);
        }

        if (_libraryManager.GetItemById(programId) is null)
        {
            var program = new LiveTvProgram
            {
                Id = programId,
                Name = info.Name,
                ParentId = channel.Id,
                ChannelId = channel.Id,
                ExternalId = info.Id,
                StartDate = info.StartDate,
                EndDate = info.EndDate,
                DateCreated = DateTime.UtcNow,
                DateModified = DateTime.UtcNow,
                Tags = ["Live"]
            };
            if (info.ImagePath is not null)
            {
                program.SetImagePath(ImageType.Primary, info.ImagePath);
            }

            _libraryManager.CreateItems([program], channel, CancellationToken.None);
        }
    }

    /// <inheritdoc />
    public async Task AnnounceAsync(string text, Guid senderId)
    {
        var users = _services.GetRequiredService<IUserManager>();
        var sessionManager = _services.GetRequiredService<ISessionManager>();
        var sessions = sessionManager.Sessions
            .Where(s => s.SupportsRemoteControl && s.UserId != senderId && s.UserId != Guid.Empty)
            .Where(s => users.GetUserById(s.UserId)?.HasPermission(PermissionKind.EnableLiveTvAccess) ?? false)
            .ToArray();
        foreach (var session in sessions)
        {
            try
            {
                await sessionManager.SendMessageCommand(
                    string.Empty,
                    session.Id,
                    new MessageCommand { Header = "LiveCam", Text = text, TimeoutMs = 10000 },
                    CancellationToken.None).ConfigureAwait(false);
            }
#pragma warning disable CA1031 // A session that cannot be reached must not affect the broadcast.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                _logger.LogDebug(ex, "Could not announce the LiveCam broadcast to a session");
            }
        }
    }

    /// <inheritdoc />
    public int CountViewers(int slot) => Viewers(InternalChannelId(slot)).Length;

    /// <inheritdoc />
    public async Task RemoveAsync(int slot)
    {
        var channelId = InternalChannelId(slot);

        // Removing an item that is being played leaves players hanging and makes their
        // progress reports fail, so stop them first and give them a moment to react.
        await StopViewersAsync(channelId).ConfigureAwait(false);
        var programs = _libraryManager.GetItemList(new InternalItemsQuery
        {
            IncludeItemTypes = [BaseItemKind.LiveTvProgram],
            ChannelIds = [channelId]
        });

        var options = new DeleteOptions { DeleteFileLocation = false, DeleteFromExternalProvider = false };
        foreach (var program in programs)
        {
            _libraryManager.DeleteItem(program, options, false);
        }

        var channel = _libraryManager.GetItemById(channelId);
        if (channel is not null)
        {
            _libraryManager.DeleteItem(channel, options, false);
        }
    }

    private SessionInfo[] Viewers(Guid channelId)
        => _services.GetRequiredService<ISessionManager>().Sessions
            .Where(s => s.FullNowPlayingItem?.Id == channelId)
            .ToArray();

    private async Task StopViewersAsync(Guid channelId)
    {
        var viewers = Viewers(channelId);
        if (viewers.Length == 0)
        {
            return;
        }

        var sessionManager = _services.GetRequiredService<ISessionManager>();
        foreach (var viewer in viewers)
        {
            try
            {
                await sessionManager.SendPlaystateCommand(
                    string.Empty,
                    viewer.Id,
                    new PlaystateRequest { Command = PlaystateCommand.Stop },
                    CancellationToken.None).ConfigureAwait(false);
            }
#pragma warning disable CA1031 // A viewer that cannot be reached must not keep the broadcast alive.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                _logger.LogDebug(ex, "Could not stop playback for a LiveCam viewer");
            }
        }

        // Jellyfin Web needs about six seconds until it reports the stop.
        for (var i = 0; i < 48 && Viewers(channelId).Length > 0; i++)
        {
            await Task.Delay(250).ConfigureAwait(false);
        }
    }
}
