using Jellyfin.Data.Enums;
using Jellyfin.Plugin.Doomsday.Packs;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Playlists;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Doomsday.Paths;

/// <summary>
/// Keeps the Doomsday playlists people already made up to date. When movies or episodes are
/// added to or removed from the library, and things have settled for a few minutes, every existing
/// playlist named "Pack · Route" is rebuilt in route order. Playlists nobody made are never created.
/// </summary>
public sealed class PlaylistAutoRefresh : IHostedService, IDisposable
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMinutes(3);

    private readonly ILibraryManager _library;
    private readonly IUserManager _users;
    private readonly IPlaylistManager _playlistManager;
    private readonly PlaylistService _playlists;
    private readonly PackRegistry _packs;
    private readonly PathStateService _paths;
    private readonly ILogger<PlaylistAutoRefresh> _logger;
    private readonly object _gate = new();
    private Timer? _timer;
    private int _running;

    public PlaylistAutoRefresh(ILibraryManager library, IUserManager users, IPlaylistManager playlistManager, PlaylistService playlists, PackRegistry packs, PathStateService paths, ILogger<PlaylistAutoRefresh> logger)
    {
        _library = library;
        _users = users;
        _playlistManager = playlistManager;
        _playlists = playlists;
        _packs = packs;
        _paths = paths;
        _logger = logger;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _library.ItemAdded += OnChanged;
        _library.ItemRemoved += OnChanged;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _library.ItemAdded -= OnChanged;
        _library.ItemRemoved -= OnChanged;
        Dispose();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_gate)
        {
            _timer?.Dispose();
            _timer = null;
        }
    }

    private void OnChanged(object? sender, ItemChangeEventArgs e)
    {
        if (e.Item is not (MediaBrowser.Controller.Entities.Movies.Movie or MediaBrowser.Controller.Entities.TV.Episode or MediaBrowser.Controller.Entities.TV.Series))
        {
            return;
        }

        // Each change pushes the refresh back, so a big scan produces one refresh at the end.
        lock (_gate)
        {
            _timer ??= new Timer(_ => _ = RefreshAsync(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _timer.Change(Quiet, Timeout.InfiniteTimeSpan);
        }
    }

    private async Task RefreshAsync()
    {
        if (Interlocked.Exchange(ref _running, 1) == 1)
        {
            return;
        }

        try
        {
            var refreshed = 0;
            #if JELLYFIN_10
            var users = _users.Users;
#else
            var users = _users.GetUsers();
#endif
            foreach (var user in users)
            {
                var mine = _playlistManager.GetPlaylists(user.Id).Where(p => p.OwnerUserId == user.Id).ToList();
                if (mine.Count == 0)
                {
                    continue;
                }

                foreach (var pack in _packs.All.Where(p => PathStateService.IsVisible(p.Id)))
                {
                    foreach (var (routeId, route) in pack.Routes)
                    {
                        var name = PlaylistService.PlaylistName(pack, route);
                        if (mine.Any(p => string.Equals(p.Name, name, StringComparison.Ordinal)))
                        {
                            await _playlists.SyncAsync(user, pack.Id, routeId).ConfigureAwait(false);
                            refreshed++;
                        }
                    }
                }
            }

            if (refreshed > 0)
            {
                _logger.LogInformation("Doomsday: refreshed {Count} playlist(s) after library changes", refreshed);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Doomsday: playlist auto-refresh failed");
        }
        finally
        {
            Interlocked.Exchange(ref _running, 0);
        }
    }
}
