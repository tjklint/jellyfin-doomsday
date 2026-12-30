using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Doomsday.Paths;

/// <summary>
/// The route each person opened last in each franchise, so Home can point at their next title on
/// the order they are actually following. One JSON file in the plugin's data folder.
/// </summary>
public sealed class LastRoutes
{
    private readonly ILogger<LastRoutes> _logger;
    private readonly string? _path;
    private readonly object _lock = new();
    private Dictionary<Guid, Dictionary<string, string>>? _routes;

    public LastRoutes(ILogger<LastRoutes> logger)
        : this(logger, Plugin.Instance is { } plugin ? Path.Combine(plugin.DataFolderPath, "last-routes.json") : null)
    {
    }

    internal LastRoutes(ILogger<LastRoutes> logger, string? path)
    {
        _logger = logger;
        _path = path;
    }

    /// <summary>Gets the route a person opened last in a pack.</summary>
    /// <param name="userId">Jellyfin user id.</param>
    /// <param name="packId">Pack id.</param>
    /// <returns>The route id, or null if they never opened the pack.</returns>
    public string? Get(Guid userId, string packId)
    {
        lock (_lock)
        {
            return Load().TryGetValue(userId, out var mine) && mine.TryGetValue(packId, out var route) ? route : null;
        }
    }

    /// <summary>Gets every pack a person has opened, with the route they opened last.</summary>
    /// <param name="userId">Jellyfin user id.</param>
    /// <returns>Route ids by pack id.</returns>
    public IReadOnlyDictionary<string, string> For(Guid userId)
    {
        lock (_lock)
        {
            return Load().TryGetValue(userId, out var mine) ? new Dictionary<string, string>(mine, StringComparer.Ordinal) : new Dictionary<string, string>();
        }
    }

    /// <summary>Remembers the route a person opened.</summary>
    /// <param name="userId">Jellyfin user id.</param>
    /// <param name="packId">Pack id.</param>
    /// <param name="routeId">Route id.</param>
    public void Set(Guid userId, string packId, string routeId)
    {
        lock (_lock)
        {
            var all = Load();
            if (!all.TryGetValue(userId, out var mine))
            {
                all[userId] = mine = new Dictionary<string, string>(StringComparer.Ordinal);
            }

            if (mine.TryGetValue(packId, out var current) && string.Equals(current, routeId, StringComparison.Ordinal))
            {
                return;
            }

            mine[packId] = routeId;
            Save(all);
        }
    }

    private Dictionary<Guid, Dictionary<string, string>> Load()
    {
        if (_routes is not null)
        {
            return _routes;
        }

        _routes = [];
        if (_path is null || !File.Exists(_path))
        {
            return _routes;
        }

        try
        {
            using var stream = File.OpenRead(_path);
            _routes = JsonSerializer.Deserialize<Dictionary<Guid, Dictionary<string, string>>>(stream) ?? [];
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Couldn't read {Path}; last-opened routes start over", _path);
        }

        return _routes;
    }

    private void Save(Dictionary<Guid, Dictionary<string, string>> all)
    {
        if (_path is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var temp = _path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(all));
            File.Move(temp, _path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Couldn't save {Path}", _path);
        }
    }
}
