using Jellyfin.Plugin.Doomsday.Packs;
using Jellyfin.Plugin.Doomsday.Paths;
using Microsoft.Extensions.Logging.Abstractions;

namespace Jellyfin.Plugin.Doomsday.Tests;

public sealed class OptionalTitlesTests : IDisposable
{
    private static readonly PathNode Movie = new() { Key = "fd", Tmdb = 9532, Type = NodeType.Movie, Title = "Final Destination", Year = 2000 };
    private static readonly PathNode SeasonOne = new() { Key = "s1", Tmdb = 1403, Type = NodeType.Tv, Title = "Show", Year = 2013, Seasons = [1] };

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "doomsday-marks-" + Guid.NewGuid().ToString("N"));

    private string File => Path.Combine(_dir, "optional-titles.json");

    [Fact]
    public void MarksSurviveARestartAndCanBeTakenBack()
    {
        var user = Guid.NewGuid();
        var store = new OptionalTitles(NullLogger<OptionalTitles>.Instance, File);
        store.Set(user, Movie, true);
        store.Set(user, SeasonOne, true);

        var reloaded = new OptionalTitles(NullLogger<OptionalTitles>.Instance, File);
        Assert.Equal(["movie:9532", "tv:1403:1"], reloaded.For(user).Order());
        Assert.Empty(reloaded.For(Guid.NewGuid()));

        reloaded.Set(user, SeasonOne, false);
        Assert.Equal(["movie:9532"], new OptionalTitles(NullLogger<OptionalTitles>.Instance, File).For(user));
    }

    [Fact]
    public void ACorruptFileMeansNoMarks()
    {
        Directory.CreateDirectory(_dir);
        System.IO.File.WriteAllText(File, "{ nope");
        Assert.Empty(new OptionalTitles(NullLogger<OptionalTitles>.Instance, File).For(Guid.NewGuid()));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }
}
