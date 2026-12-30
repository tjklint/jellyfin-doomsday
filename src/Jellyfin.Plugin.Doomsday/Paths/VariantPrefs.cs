using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Doomsday.Paths;

/// <summary>
/// Which copy of a title each person prefers when the library has more than one ("regular", the
/// sharpest copy below 4K, or "4k"). One small JSON file in the plugin's data folder, keyed by user id.
/// </summary>
public sealed class VariantPrefs
{
    public const string Regular = "regular";
    public const string FourK = "4k";

    private readonly ILogger<VariantPrefs> _logger;
    private readonly string? _path;
    private readonly object _lock = new();
    private Dictionary<Guid, string>? _prefs;

    public VariantPrefs(ILogger<VariantPrefs> logger)
        : this(logger, Plugin.Instance is { } plugin ? Path.Combine(plugin.DataFolderPath, "variants.json") : null)
    {
    }

    internal VariantPrefs(ILogger<VariantPrefs> logger, string? path)
    {
        _logger = logger;
        _path = path;
    }

    /// <summary>Returns "regular" or "4k"; regular until the person chooses.</summary>
    /// <param name="userId">Jellyfin user id.</param>
    /// <returns>The preference.</returns>
    public string Get(Guid userId)
    {
        lock (_lock)
        {
            return Load().GetValueOrDefault(userId) ?? Regular;
        }
    }

    /// <summary>Whether the person prefers the 4K copy.</summary>
    /// <param name="userId">Jellyfin user id.</param>
    /// <returns>True for 4K.</returns>
    public bool Prefers4K(Guid userId) => Get(userId) == FourK;

    /// <summary>Saves a preference ("regular" or "4k").</summary>
    /// <param name="userId">Jellyfin user id.</param>
    /// <param name="value">The preference.</param>
    /// <returns>False if the value isn't one of the two.</returns>
    public bool Set(Guid userId, string value)
    {
        if (value is not (Regular or FourK))
        {
            return false;
        }

        lock (_lock)
        {
            var all = Load();
            all[userId] = value;
            Save(all);
        }

        return true;
    }

    private Dictionary<Guid, string> Load()
    {
        if (_prefs is not null)
        {
            return _prefs;
        }

        _prefs = [];
        if (_path is null || !File.Exists(_path))
        {
            return _prefs;
        }

        try
        {
            using var stream = File.OpenRead(_path);
            _prefs = JsonSerializer.Deserialize<Dictionary<Guid, string>>(stream) ?? [];
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Couldn't read {Path}; everyone gets the regular copy until they choose", _path);
        }

        return _prefs;
    }

    private void Save(Dictionary<Guid, string> all)
    {
        if (_path is null)
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(all));
        File.Move(temp, _path, overwrite: true);
    }
}
