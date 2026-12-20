using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Doomsday.Packs;

/// <summary>
/// Franchises an admin built on this server from titles in its library. They're ordinary packs,
/// so the map, progress, playlists and collections work the same as for the curated ones. Kept in
/// one small JSON file in the plugin's data folder.
/// </summary>
public sealed class LocalPacks
{
    /// <summary>Every local pack id starts with this, so it can't clash with a curated pack.</summary>
    public const string IdPrefix = "local-";

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly ILogger<LocalPacks> _logger;
    private readonly string? _path;
    private readonly object _lock = new();
    private Dictionary<string, PathPack>? _packs;

    public LocalPacks(ILogger<LocalPacks> logger)
        : this(logger, Plugin.Instance is { } plugin ? Path.Combine(plugin.DataFolderPath, "local-franchises.json") : null)
    {
    }

    internal LocalPacks(ILogger<LocalPacks> logger, string? path)
    {
        _logger = logger;
        _path = path;
    }

    /// <summary>Whether an id belongs to a franchise built on this server.</summary>
    /// <param name="id">Pack id.</param>
    /// <returns>True if it has the <see cref="IdPrefix"/>.</returns>
    public static bool IsLocalId(string? id) => id?.StartsWith(IdPrefix, StringComparison.Ordinal) ?? false;

    /// <summary>Gets every local pack.</summary>
    public IReadOnlyList<PathPack> All
    {
        get
        {
            lock (_lock)
            {
                return Load().Values.ToList();
            }
        }
    }

    /// <summary>Finds a local pack by id.</summary>
    /// <param name="id">Pack id.</param>
    /// <returns>The pack, or null.</returns>
    public PathPack? Get(string id)
    {
        lock (_lock)
        {
            return Load().GetValueOrDefault(id);
        }
    }

    /// <summary>Adds a pack or replaces the one with its id.</summary>
    /// <param name="pack">A valid pack whose id starts with <see cref="IdPrefix"/>.</param>
    /// <exception cref="ArgumentException">The id isn't a local one or the pack fails validation.</exception>
    public void Set(PathPack pack)
    {
        ArgumentNullException.ThrowIfNull(pack);
        if (!IsLocalId(pack.Id))
        {
            throw new ArgumentException($"Local pack ids start with '{IdPrefix}'.", nameof(pack));
        }

        var errors = PackValidator.Validate(pack);
        if (errors.Count > 0)
        {
            throw new ArgumentException(string.Join("; ", errors), nameof(pack));
        }

        lock (_lock)
        {
            var all = Load();
            all[pack.Id] = pack;
            Save(all);
        }
    }

    /// <summary>Deletes a local pack.</summary>
    /// <param name="id">Pack id.</param>
    /// <returns>True if there was one.</returns>
    public bool Remove(string id)
    {
        lock (_lock)
        {
            var all = Load();
            if (!all.Remove(id))
            {
                return false;
            }

            Save(all);
            return true;
        }
    }

    private Dictionary<string, PathPack> Load()
    {
        if (_packs is not null)
        {
            return _packs;
        }

        _packs = new Dictionary<string, PathPack>(StringComparer.OrdinalIgnoreCase);
        if (_path is null || !File.Exists(_path))
        {
            return _packs;
        }

        try
        {
            using var stream = File.OpenRead(_path);
            foreach (var pack in JsonSerializer.Deserialize<List<PathPack>>(stream, JsonOptions) ?? [])
            {
                // A pack that no longer validates (say, its emblem was removed) is skipped, not fatal.
                if (IsLocalId(pack.Id) && PackValidator.Validate(pack) is { Count: 0 })
                {
                    _packs[pack.Id] = pack;
                }
                else
                {
                    _logger.LogWarning("Skipping the local franchise {Id} in {Path}: it isn't valid", pack.Id, _path);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Couldn't read {Path}; franchises built on this server won't show", _path);
        }

        return _packs;
    }

    private void Save(Dictionary<string, PathPack> all)
    {
        if (_path is null)
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(all.Values.OrderBy(p => p.Id, StringComparer.Ordinal).ToList()));
        File.Move(temp, _path, overwrite: true);
    }
}
