using Jellyfin.Plugin.Doomsday.Packs;
using Jellyfin.Plugin.Doomsday.Paths;

namespace Jellyfin.Plugin.Doomsday.Tests;

public class LocalPackBuilderTests
{
    private static readonly LocalPackDraft Draft = new("  The Alien films ", null, "#4a9a6a", "skull-crack");

    private static PathNode Title(int tmdb, int year, NodeType type = NodeType.Movie) =>
        new() { Key = "ignored", Tmdb = tmdb, Type = type, Title = $"T{tmdb}", Year = year };

    [Fact]
    public void YourOrderComesFirstAndReleaseOrderFollows()
    {
        var pack = LocalPackBuilder.Build("local-alien", 1, Draft, [Title(126889, 2017), Title(348, 1979), Title(679, 1986)], out var error);

        Assert.Null(error);
        Assert.Equal("The Alien films", pack!.Name);
        Assert.Equal(PackCategories.Local, pack.Category);
        Assert.Equal([LocalPackBuilder.OrderRoute, LocalPackBuilder.ReleaseRoute], pack.Routes.Keys);
        Assert.Equal(["movie-126889", "movie-348", "movie-679"], pack.Routes["order"].Keys);
        Assert.Equal(["movie-348", "movie-679", "movie-126889"], pack.Routes["release"].Keys);
    }

    [Fact]
    public void ReleaseOrderAloneWhenTheyMatch()
    {
        var pack = LocalPackBuilder.Build("local-alien", 1, Draft, [Title(348, 1979), Title(679, 1986)], out _);
        Assert.Equal([LocalPackBuilder.ReleaseRoute], pack!.Routes.Keys);
    }

    [Fact]
    public void KeysComeFromTheTitleAndRepeatsAreDropped()
    {
        var pack = LocalPackBuilder.Build("local-x", 1, Draft, [Title(1399, 2011, NodeType.Tv), Title(348, 1979), Title(1399, 2011, NodeType.Tv)], out _);
        Assert.Equal(["tv-1399", "movie-348"], pack!.Nodes.Select(n => n.Key));
    }

    [Theory]
    [InlineData(" ", "#4a9a6a", "mask", "Give the franchise a name.")]
    [InlineData("Alien", "green", "mask", "isn't a colour")]
    [InlineData("Alien", "#4a9a6a", "no-such-emblem", "no emblem called")]
    public void RefusesBadDrafts(string name, string accent, string emblem, string message)
    {
        var pack = LocalPackBuilder.Build("local-x", 1, new LocalPackDraft(name, null, accent, emblem), [Title(348, 1979)], out var error);
        Assert.Null(pack);
        Assert.Contains(message, error, StringComparison.Ordinal);
    }

    [Fact]
    public void RefusesAnEmptyFranchise()
    {
        Assert.Null(LocalPackBuilder.Build("local-x", 1, Draft, [], out var error));
        Assert.Equal("Add at least one title.", error);
    }

    [Fact]
    public void BlankEmblemMeansTheMask()
    {
        var pack = LocalPackBuilder.Build("local-x", 1, Draft with { Emblem = "" }, [Title(348, 1979)], out _);
        Assert.Equal(PackTheme.DefaultEmblem, pack!.Theme!.Emblem);
    }

    [Theory]
    [InlineData("The Alien Films", "local-the-alien-films")]
    [InlineData("  Pokémon: Ash's Journey!! ", "local-pokemon-ashs-journey")]
    [InlineData("???", "local-franchise")]
    [InlineData("Neo’s Matrix", "local-neos-matrix")]
    public void IdsComeFromTheName(string name, string id) =>
        Assert.Equal(id, LocalPackBuilder.NewId(name, _ => false));

    [Fact]
    public void IdsDontClash()
    {
        var taken = new HashSet<string> { "local-alien", "local-alien-2" };
        Assert.Equal("local-alien-3", LocalPackBuilder.NewId("Alien", taken.Contains));
    }

    [Fact]
    public void EveryEmblemIsListed()
    {
        var emblems = LocalFranchises.Emblems();
        Assert.Contains(PackTheme.DefaultEmblem, emblems);
        Assert.All(new PackRegistry().All, p => Assert.Contains(p.Theme?.Emblem ?? PackTheme.DefaultEmblem, emblems));
    }

    [Fact]
    public void KeepsChaptersAndSeasons()
    {
        var pack = LocalPackBuilder.Build("local-x", 1, Draft,
        [
            Title(1726, 2008) with { Group = " Phase One " },
            Title(84958, 2021, NodeType.Tv) with { Group = "Phase Four", Seasons = [1] },
            Title(84958, 2021, NodeType.Tv) with { Group = "Phase Five", Seasons = [2, 2] },
            Title(24428, 2012) with { Group = " " },
        ], out var error);

        Assert.Null(error);
        Assert.Equal(["movie-1726", "tv-84958-s1", "tv-84958-s2", "movie-24428"], pack!.Nodes.Select(n => n.Key));
        Assert.Equal(["Phase One", "Phase Four", "Phase Five", null], pack.Nodes.Select(n => n.Group));
        Assert.Equal([2], pack.Nodes[2].Seasons);
    }

    [Fact]
    public void RefusesSeasonsThatDontFit()
    {
        Assert.Null(LocalPackBuilder.Build("local-x", 1, Draft, [Title(348, 1979) with { Seasons = [1] }], out var error));
        Assert.Contains("only shows have seasons", error, StringComparison.Ordinal);

        // A whole show and one of its seasons overlap.
        Assert.Null(LocalPackBuilder.Build("local-x", 1, Draft, [Title(84958, 2021, NodeType.Tv), Title(84958, 2021, NodeType.Tv) with { Seasons = [1] }], out error));
        Assert.Contains("appears more than once", error, StringComparison.Ordinal);

        Assert.Null(LocalPackBuilder.Build("local-x", 1, Draft, [Title(1, 2000) with { Group = new string('x', 41) }], out error));
        Assert.Contains("chapter names", error, StringComparison.Ordinal);
    }

    [Fact]
    public void SplitsASeasonByEpisode()
    {
        var arrow = Title(1412, 2012, NodeType.Tv) with { Seasons = [3] };
        var pack = LocalPackBuilder.Build("local-x", 1, Draft,
        [
            arrow with { EpisodeRange = new EpisodeRange(1, 8) },
            Title(60735, 2014, NodeType.Tv) with { Seasons = [1] },
            arrow with { EpisodeRange = new EpisodeRange(9) },
            Title(1412, 2012, NodeType.Tv) with { Seasons = [4], EpisodeRange = new EpisodeRange(1) },
        ], out var error);

        Assert.Null(error);
        Assert.Equal(["tv-1412-s3-e1-8", "tv-60735-s1", "tv-1412-s3-e9-end", "tv-1412-s4"], pack!.Nodes.Select(n => n.Key));

        // From episode 1 to the end is the whole season.
        Assert.Null(pack.Nodes[3].EpisodeRange);
    }

    [Fact]
    public void RefusesEpisodeRangesThatDontFit()
    {
        var arrow = Title(1412, 2012, NodeType.Tv) with { Seasons = [3] };
        Assert.Null(LocalPackBuilder.Build("local-x", 1, Draft, [arrow with { EpisodeRange = new EpisodeRange(1, 8) }, arrow with { EpisodeRange = new EpisodeRange(8) }], out var error));
        Assert.Contains("appears more than once", error, StringComparison.Ordinal);

        Assert.Null(LocalPackBuilder.Build("local-x", 1, Draft, [arrow with { Seasons = [2, 3], EpisodeRange = new EpisodeRange(1, 8) }], out error));
        Assert.Contains("within one season", error, StringComparison.Ordinal);

        Assert.Null(LocalPackBuilder.Build("local-x", 1, Draft, [arrow with { EpisodeRange = new EpisodeRange(9, 2) }], out error));
        Assert.Contains("isn't a range", error, StringComparison.Ordinal);
    }
}
