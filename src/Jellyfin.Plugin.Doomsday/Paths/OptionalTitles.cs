using System.Text.Json;
using Jellyfin.Plugin.Doomsday.Packs;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Doomsday.Paths;

/// <summary>
/// Titles people marked as optional: they stay on the map but are left out of progress and next-up.
/// Kept per Jellyfin user in one small JSON file in the plugin's data folder. Marks are by title
/// rather than by pack, so a title that sits in two franchises is optional in both. A title's id is
/// the same as for <see cref="WatchedElsewhere"/>.
/// </summary>
public sealed class OptionalTitles
{
    private readonly ILogger<OptionalTitles> _logger;
    private readonly string? _path;
    private readonly object _lock = new();
    private Dictionary<Guid, HashSet<string>>? _marks;

    public OptionalTitles(ILogger<OptionalTitles> logger)
        : this(logger, Plugin.Instance is { } plugin ? Path.Combine(plugin.DataFolderPath, "optional-titles.json") : null)
    {
    }

    internal OptionalTitles(ILogger<OptionalTitles> logger, string? path)
    {
        _logger = logger;
        _path = path;
    }

    /// <summary>The titles a person marked as optional.</summary>
    /// <param name="userId">Jellyfin user id.</param>
    /// <returns>Title ids (see <see cref="WatchedElsewhere.TitleId"/>).</returns>
    public IReadOnlySet<string> For(Guid userId)
    {
        lock (_lock)
        {
            return Load().TryGetValue(userId, out var mine) ? new HashSet<string>(mine, StringComparer.Ordinal) : new HashSet<string>();
        }
    }

    /// <summary>Marks or unmarks a title as optional for a person.</summary>
    /// <param name="userId">Jellyfin user id.</param>
    /// <param name="node">The pack node.</param>
    /// <param name="optional">True to mark, false to unmark.</param>
    public void Set(Guid userId, PathNode node, bool optional)
    {
        var id = WatchedElsewhere.TitleId(node);
        lock (_lock)
        {
            var all = Load();
            if (!all.TryGetValue(userId, out var mine))
            {
                if (!optional)
                {
                    return;
                }

                all[userId] = mine = new HashSet<string>(StringComparer.Ordinal);
            }

            var changed = optional ? mine.Add(id) : mine.Remove(id);
            if (!changed)
            {
                return;
            }

            if (mine.Count == 0)
            {
                all.Remove(userId);
            }

            Save(all);
        }
    }

    private Dictionary<Guid, HashSet<string>> Load()
    {
        if (_marks is not null)
        {
            return _marks;
        }

        _marks = [];
        if (_path is null || !File.Exists(_path))
        {
            return _marks;
        }

        try
        {
            using var stream = File.OpenRead(_path);
            var read = JsonSerializer.Deserialize<Dictionary<Guid, List<string>>>(stream) ?? [];
            _marks = read.ToDictionary(u => u.Key, u => new HashSet<string>(u.Value, StringComparer.Ordinal));
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Couldn't read {Path}; optional marks start over", _path);
        }

        return _marks;
    }

    private void Save(Dictionary<Guid, HashSet<string>> all)
    {
        if (_path is null)
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(all.ToDictionary(u => u.Key, u => u.Value.Order(StringComparer.Ordinal).ToList())));
        File.Move(temp, _path, overwrite: true);
    }
}
