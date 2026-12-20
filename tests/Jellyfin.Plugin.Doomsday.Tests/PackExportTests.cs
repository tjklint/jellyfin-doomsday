using System.Text;
using Jellyfin.Plugin.Doomsday.Packs;

namespace Jellyfin.Plugin.Doomsday.Tests;

public class PackExportTests
{
    private static PathPack Local() => LocalPackBuilder.Build(
        "local-alien",
        4,
        new LocalPackDraft("Alien", null, "#4a9a6a", "alien-skull"),
        [
            new PathNode { Key = "x", Tmdb = 126889, Imdb = "tt2316204", Type = NodeType.Movie, Title = "Alien: Covenant", Year = 2017 },
            new PathNode { Key = "x", Tmdb = 348, Imdb = "tt0078748", Type = NodeType.Movie, Title = "Alien", Year = 1979 },
            new PathNode { Key = "x", Tmdb = 1, Type = NodeType.Tv, Title = "Alien", Year = 2025 },
        ],
        out _)!;

    [Fact]
    public void BecomesACuratedPack()
    {
        var pack = PackExport.ToCurated(Local());
        Assert.Equal("alien", pack.Id);
        Assert.Equal(1, pack.Version);
        Assert.Equal(PackCategories.Other, pack.Category);
        Assert.Equal(["alien-covenant", "alien", "alien-2"], pack.Nodes.Select(n => n.Key));
        Assert.Equal(["alien", "alien-covenant", "alien-2"], pack.Routes["release"].Keys);
        Assert.Equal(["alien-covenant", "alien", "alien-2"], pack.Routes["order"].Keys);
    }

    [Fact]
    public void TheFileLoadsLikeTheOnesInPacks()
    {
        var json = PackExport.ToJson(Local());
        Assert.StartsWith("{\n  \"$schema\": \"./schema.json\",\n  \"id\": \"alien\",", json.Replace("\r\n", "\n", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("\"type\": \"movie\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("seasons", json, StringComparison.Ordinal);

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var pack = PackRegistry.Parse(stream);
        Assert.Equal("tt0078748", pack.Nodes[1].Imdb);
        Assert.Equal("alien-skull", pack.Theme!.Emblem);
    }
}
