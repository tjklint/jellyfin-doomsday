using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.Doomsday.Packs;

/// <summary>
/// Turns a franchise built on this server into a file for the repo's packs/ folder, so a good one
/// can be sent upstream: the local id prefix goes, keys become readable, and the shelf is "other".
/// Debuts, groups and the finale are left for the contributor to add.
/// </summary>
public static class PackExport
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true,
    };

    /// <summary>The pack as a curated one.</summary>
    /// <param name="pack">A local pack.</param>
    /// <returns>The pack, ready for packs/.</returns>
    public static PathPack ToCurated(PathPack pack)
    {
        ArgumentNullException.ThrowIfNull(pack);
        var keys = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var node in pack.Nodes)
        {
            var stem = LocalPackBuilder.NewId(node.Title, _ => false)[LocalPacks.IdPrefix.Length..];
            var key = stem;
            for (var n = 2; keys.ContainsValue(key); n++)
            {
                key = $"{stem}-{n}";
            }

            keys[node.Key] = key;
        }

        var id = pack.Id.StartsWith(LocalPacks.IdPrefix, StringComparison.Ordinal) ? pack.Id[LocalPacks.IdPrefix.Length..] : pack.Id;
        return pack with
        {
            Id = id,
            Version = 1,
            Category = PackCategories.Other,
            Popularity = 50,
            // An uploaded icon only exists on this server; the pack file falls back to the mask.
            Theme = pack.Theme is { } theme && theme.Emblem.StartsWith(LocalEmblems.Prefix, StringComparison.Ordinal)
                ? theme with { Emblem = PackTheme.DefaultEmblem }
                : pack.Theme,
            Nodes = pack.Nodes.Select(n => n with { Key = keys[n.Key] }).ToList(),
            Routes = pack.Routes.ToDictionary(
                r => r.Key,
                r => r.Value with { Keys = r.Value.Keys.Select(k => keys[k]).ToList() },
                StringComparer.Ordinal),
        };
    }

    /// <summary>The pack file, as packs/ has them.</summary>
    /// <param name="pack">A local pack.</param>
    /// <returns>Indented JSON.</returns>
    public static string ToJson(PathPack pack)
    {
        var curated = ToCurated(pack);
        var fields = JsonSerializer.SerializeToNode(curated, Options)!.AsObject();
        var file = new System.Text.Json.Nodes.JsonObject { ["$schema"] = "./schema.json" };
        foreach (var (name, value) in fields.ToList())
        {
            // A node can only have one parent, so move each field over rather than copy it.
            fields.Remove(name);
            file[name] = value;
        }

        return file.ToJsonString(Options) + "\n";
    }
}
