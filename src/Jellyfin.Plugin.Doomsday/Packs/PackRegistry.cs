using System.Reflection;
using System.Text.Json;

namespace Jellyfin.Plugin.Doomsday.Packs;

/// <summary>
/// The path packs: the curated ones embedded in the plugin (from the repo's packs/ folder), plus any
/// an admin built on this server (see <see cref="LocalPacks"/>).
/// </summary>
public sealed class PackRegistry
{
    private const string ResourcePrefix = "packs/";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private readonly Dictionary<string, PathPack> _embedded;
    private readonly LocalPacks? _local;

    public PackRegistry()
        : this(typeof(PackRegistry).Assembly, null)
    {
    }

    public PackRegistry(LocalPacks local)
        : this(typeof(PackRegistry).Assembly, local)
    {
    }

    internal PackRegistry(Assembly assembly, LocalPacks? local = null)
    {
        _embedded = LoadEmbedded(assembly).ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);
        _local = local;
    }

    /// <summary>Gets all packs by shelf, then most popular first, then by name.</summary>
    public IReadOnlyList<PathPack> All => Packs
        .OrderBy(p => PackCategories.Rank(p.Category))
        .ThenByDescending(p => p.Popularity)
        .ThenBy(p => p.Name, StringComparer.Ordinal)
        .ToList();

    /// <summary>Finds a pack by id.</summary>
    /// <param name="id">Pack id, e.g. "mcu".</param>
    /// <returns>The pack, or null.</returns>
    public PathPack? Get(string id) => _embedded.GetValueOrDefault(id) ?? _local?.Get(id);

    /// <summary>Whether a pack was built on this server rather than shipped with the plugin.</summary>
    /// <param name="id">Pack id.</param>
    /// <returns>True for a local pack that exists.</returns>
    public bool IsLocal(string id) => LocalPacks.IsLocalId(id) && _local?.Get(id) is not null;

    /// <summary>Finds the actor behind a slug, if any pack lists them (keeps the endpoint bounded).</summary>
    /// <param name="slug">Actor slug, e.g. "chadwick-boseman".</param>
    /// <returns>The actor's name, or null.</returns>
    public string? FindActor(string slug) =>
        Packs
            .SelectMany(p => p.Nodes.SelectMany(n => n.Introduces ?? []).Concat(p.Finale?.Introduces ?? []))
            .Select(c => c.Actor)
            .FirstOrDefault(a => Paths.Actors.Slug(a) == slug);

    /// <summary>Whether any pack lists this title (keeps the artwork endpoint from being an open proxy).</summary>
    /// <param name="type">Movie or TV.</param>
    /// <param name="tmdb">TMDB id.</param>
    /// <returns>True if a pack node uses it.</returns>
    public bool HasTitle(NodeType type, int tmdb) =>
        Packs.Any(p => p.Nodes.Any(n => n.Type == type && n.Tmdb == tmdb));

    /// <summary>Whether any pack curates this TMDB image (keeps the artwork endpoint bounded).</summary>
    /// <param name="file">TMDB image file name, e.g. "abc.jpg".</param>
    /// <returns>True if a pack uses it.</returns>
    public bool HasTmdbImage(string file) =>
        Packs.Any(p => p.Finale?.Backdrop == file
            || p.Nodes.SelectMany(n => n.Introduces ?? []).Concat(p.Finale?.Introduces ?? []).Any(c => c.Image == file));

    private IEnumerable<PathPack> Packs => _local is null ? _embedded.Values : _embedded.Values.Concat(_local.All);

    /// <summary>Parses and validates one pack.</summary>
    /// <param name="json">Pack JSON.</param>
    /// <returns>The pack.</returns>
    /// <exception cref="InvalidDataException">The pack is malformed or fails validation.</exception>
    public static PathPack Parse(Stream json)
    {
        PathPack? pack;
        try
        {
            pack = JsonSerializer.Deserialize<PathPack>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Pack JSON is malformed: {ex.Message}", ex);
        }

        if (pack is null)
        {
            throw new InvalidDataException("Pack JSON is empty.");
        }

        var errors = PackValidator.Validate(pack);
        if (errors.Count > 0)
        {
            throw new InvalidDataException($"Pack '{pack.Id}' is invalid: {string.Join("; ", errors)}");
        }

        return pack;
    }

    private static IEnumerable<PathPack> LoadEmbedded(Assembly assembly)
    {
        foreach (var name in assembly.GetManifestResourceNames())
        {
            if (!name.StartsWith(ResourcePrefix, StringComparison.Ordinal)
                || !name.EndsWith(".json", StringComparison.Ordinal)
                || name.EndsWith("schema.json", StringComparison.Ordinal))
            {
                continue;
            }

            using var stream = assembly.GetManifestResourceStream(name)!;
            yield return Parse(stream);
        }
    }
}
