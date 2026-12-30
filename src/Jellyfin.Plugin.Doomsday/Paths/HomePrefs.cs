using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Doomsday.Paths;

/// <summary>
/// How many Watch Order tiles each person wants on Jellyfin's Home screen: "off", "latest" (one tile, for the
/// franchise they watched most recently) or "all" (one per franchise). One small JSON file in the plugin's
/// data folder, keyed by user id.
/// </summary>
public sealed class HomePrefs
{
    public const string Off = "off";
    public const string Latest = "latest";
    public const string All = "all";

    /// <summary>Header button at the right of the header, before the user menu (the default).</summary>
    public const string Right = "right";

    /// <summary>Header button at the left of the header, next to the menu button.</summary>
    public const string Left = "left";

    /// <summary>No header button; a link in the left-hand menu instead.</summary>
    public const string Drawer = "drawer";

    private readonly ILogger<HomePrefs> _logger;
    private readonly string? _path;
    private readonly object _lock = new();
    private Dictionary<Guid, HomeSetting>? _prefs;

    /// <summary>One person's choices: how many tiles, and whether to hide Jellyfin's own duplicate cards.</summary>
    /// <param name="Mode">"off", "latest" or "all".</param>
    /// <param name="Fold">Whether to hide Jellyfin's own Continue Watching / Next Up cards for titles a tile already covers.</param>
    /// <param name="Placement">Where the header button goes: "right", "left" or "drawer".</param>
    public sealed record HomeSetting(string Mode, bool Fold, string Placement = Right);

    public HomePrefs(ILogger<HomePrefs> logger)
        : this(logger, Plugin.Instance is { } plugin ? Path.Combine(plugin.DataFolderPath, "home-mode.json") : null)
    {
    }

    internal HomePrefs(ILogger<HomePrefs> logger, string? path)
    {
        _logger = logger;
        _path = path;
    }

    /// <summary>Returns "off", "latest" or "all"; latest until the person chooses.</summary>
    /// <param name="userId">Jellyfin user id.</param>
    /// <returns>The preference.</returns>
    public string Get(Guid userId)
    {
        lock (_lock)
        {
            return Load().TryGetValue(userId, out var setting) ? setting.Mode : Latest;
        }
    }

    /// <summary>Whether Jellyfin's own cards for titles a tile covers are hidden; off until the person chooses.</summary>
    /// <param name="userId">Jellyfin user id.</param>
    /// <returns>True to hide the duplicates.</returns>
    public bool Folds(Guid userId)
    {
        lock (_lock)
        {
            return Load().TryGetValue(userId, out var setting) && setting.Fold;
        }
    }

    /// <summary>Returns where the person wants the header button: "right" (the default), "left" or "drawer".</summary>
    /// <param name="userId">Jellyfin user id.</param>
    /// <returns>The placement.</returns>
    public string Placement(Guid userId)
    {
        lock (_lock)
        {
            return Load().TryGetValue(userId, out var setting) && setting.Placement is Left or Drawer ? setting.Placement : Right;
        }
    }

    /// <summary>Saves a choice; null leaves that part as it was.</summary>
    /// <param name="userId">Jellyfin user id.</param>
    /// <param name="mode">"off", "latest" or "all", or null.</param>
    /// <param name="fold">Whether to hide duplicates, or null.</param>
    /// <param name="placement">"right", "left" or "drawer", or null.</param>
    /// <returns>False if the mode or placement isn't one of the allowed values.</returns>
    public bool Set(Guid userId, string? mode, bool? fold, string? placement = null)
    {
        if ((mode is not null && mode is not (Off or Latest or All)) || (placement is not null && placement is not (Right or Left or Drawer)))
        {
            return false;
        }

        lock (_lock)
        {
            var all = Load();
            var now = all.TryGetValue(userId, out var old) ? old : new HomeSetting(Latest, false);
            all[userId] = new HomeSetting(mode ?? now.Mode, fold ?? now.Fold, placement ?? now.Placement);
            Save(all);
        }

        return true;
    }

    private Dictionary<Guid, HomeSetting> Load()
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
            _prefs = JsonSerializer.Deserialize<Dictionary<Guid, HomeSetting>>(stream) ?? [];
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Couldn't read {Path}; everyone gets the latest-only setting until they choose", _path);
        }

        return _prefs;
    }

    private void Save(Dictionary<Guid, HomeSetting> all)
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
