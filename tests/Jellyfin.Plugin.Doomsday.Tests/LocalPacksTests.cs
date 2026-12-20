using Jellyfin.Plugin.Doomsday.Packs;
using Microsoft.Extensions.Logging.Abstractions;

namespace Jellyfin.Plugin.Doomsday.Tests;

public sealed class LocalPacksTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "doomsday-local-" + Guid.NewGuid().ToString("N"));

    private string File => Path.Combine(_dir, "local-franchises.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    internal static PathPack Pack(string id = "local-alien", string name = "Alien") => new()
    {
        Id = id,
        Name = name,
        Version = 1,
        Theme = new PackTheme("#4a9a6a"),
        Nodes =
        [
            new PathNode { Key = "movie-348", Tmdb = 348, Type = NodeType.Movie, Title = "Alien", Year = 1979 },
            new PathNode { Key = "movie-679", Tmdb = 679, Type = NodeType.Movie, Title = "Aliens", Year = 1986 },
        ],
        Routes = new Dictionary<string, PathRoute>
        {
            ["release"] = new() { Name = "Release order", Keys = ["movie-348", "movie-679"] },
        },
    };

    [Fact]
    public void SavedPacksSurviveARestart()
    {
        new LocalPacks(NullLogger<LocalPacks>.Instance, File).Set(Pack());

        var read = new LocalPacks(NullLogger<LocalPacks>.Instance, File).Get("local-alien");
        Assert.NotNull(read);
        Assert.Equal("Alien", read.Name);
        Assert.Equal(NodeType.Movie, read.Nodes[0].Type);
        Assert.Equal(["movie-348", "movie-679"], read.Routes["release"].Keys);
        Assert.Equal("#4a9a6a", read.Theme!.Accent);
    }

    [Fact]
    public void SetReplacesAndRemoveDeletes()
    {
        var store = new LocalPacks(NullLogger<LocalPacks>.Instance, File);
        store.Set(Pack());
        store.Set(Pack(name: "Alien saga"));
        Assert.Single(store.All);
        Assert.Equal("Alien saga", store.Get("local-alien")!.Name);

        Assert.True(store.Remove("local-alien"));
        Assert.False(store.Remove("local-alien"));
        Assert.Empty(new LocalPacks(NullLogger<LocalPacks>.Instance, File).All);
    }

    [Fact]
    public void RefusesCuratedIdsAndInvalidPacks()
    {
        var store = new LocalPacks(NullLogger<LocalPacks>.Instance, File);
        Assert.Throws<ArgumentException>(() => store.Set(Pack(id: "mcu")));
        Assert.Throws<ArgumentException>(() => store.Set(Pack() with { Theme = new PackTheme("red") }));
        Assert.Empty(store.All);
    }

    [Fact]
    public void ABrokenFileMeansNoLocalPacks()
    {
        Directory.CreateDirectory(_dir);
        System.IO.File.WriteAllText(File, "{not json");
        Assert.Empty(new LocalPacks(NullLogger<LocalPacks>.Instance, File).All);
    }
}
