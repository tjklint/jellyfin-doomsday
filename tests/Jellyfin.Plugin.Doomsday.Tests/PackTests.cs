using System.Text;
using Jellyfin.Plugin.Doomsday.Packs;

namespace Jellyfin.Plugin.Doomsday.Tests;

public class PackTests
{
    private static readonly PackRegistry Registry = new();

    [Fact]
    public void ShippedPacksLoadAndValidate()
    {
        Assert.NotEmpty(Registry.All);
        foreach (var pack in Registry.All)
        {
            Assert.Empty(PackValidator.Validate(pack));
        }
    }

    [Fact]
    public void McuPackHasItsRoutes()
    {
        var mcu = Registry.Get("mcu");
        Assert.NotNull(mcu);
        Assert.Equal(["chronological", "essentials", "narrative", "narrative-core", "release"], mcu.Routes.Keys.Order());
        Assert.Equal(new DateOnly(2027, 12, 17), mcu.Finale!.ReleaseDate);
    }

    [Fact]
    public void FullRoutesCoverEveryNode()
    {
        var mcu = Registry.Get("mcu")!;
        var all = mcu.Nodes.Select(n => n.Key).Order().ToList();
        Assert.Equal(all, mcu.Routes["release"].Keys.Order());
        Assert.Equal(all, mcu.Routes["chronological"].Keys.Order());
    }

    [Fact]
    public void NarrativeRoutesUseEachTitleOnceAndCoreIsASubset()
    {
        var mcu = Registry.Get("mcu")!;
        var nodes = mcu.Nodes.Select(n => n.Key).ToHashSet();
        var narrative = mcu.Routes["narrative"].Keys;
        var core = mcu.Routes["narrative-core"].Keys;
        Assert.Equal(narrative.Count, narrative.Distinct().Count());
        Assert.Equal(core.Count, core.Distinct().Count());
        Assert.All(narrative, k => Assert.Contains(k, nodes));
        Assert.All(core, k => Assert.Contains(k, narrative));
    }

    [Fact]
    public void ReleaseRouteIsInYearOrder()
    {
        var mcu = Registry.Get("mcu")!;
        var byKey = mcu.Nodes.ToDictionary(n => n.Key);
        var years = mcu.Routes["release"].Keys.Select(k => byKey[k].Year).ToList();
        Assert.Equal(years.Order(), years);
    }

    [Fact]
    public void McuNodesHaveImdbAndTvdbIds()
    {
        var mcu = Registry.Get("mcu")!;
        Assert.All(mcu.Nodes, n => Assert.NotNull(n.Imdb));
        Assert.All(mcu.Nodes.Where(n => n.Type == NodeType.Tv), n => Assert.NotNull(n.Tvdb));
        Assert.Equal("tt0371746", mcu.Nodes.Single(n => n.Key == "iron-man").Imdb);
    }

    [Fact]
    public void TvNodesParseSeasons()
    {
        var loki = Registry.Get("mcu")!.Nodes.Single(n => n.Key == "loki-s2");
        Assert.Equal(NodeType.Tv, loki.Type);
        Assert.Equal([2], loki.Seasons!);
    }

    [Fact]
    public void ValidatorCatchesUnknownAndDuplicateKeys()
    {
        var pack = Parse("""
            {"id":"t","name":"T","version":1,
             "nodes":[{"key":"a","tmdb":1,"type":"movie","title":"A","year":2000},
                      {"key":"a","tmdb":2,"type":"movie","title":"A2","year":2001}],
             "routes":{"r":{"name":"R","keys":["a","b","a"]}}}
            """, validate: false);
        var errors = PackValidator.Validate(pack);
        Assert.Contains(errors, e => e.Contains("duplicate node key 'a'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("unknown key 'b'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("lists 'a' twice", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidatorChecksRouteChapters()
    {
        const string Nodes = """
            "nodes":[{"key":"a","tmdb":1,"type":"movie","title":"A","year":2000},
                     {"key":"b","tmdb":2,"type":"movie","title":"B","year":2001},
                     {"key":"c","tmdb":3,"type":"movie","title":"C","year":2002}]
            """;
        var fine = Parse("{\"id\":\"t\",\"name\":\"T\",\"version\":1," + Nodes
            + ",\"routes\":{\"r\":{\"name\":\"R\",\"keys\":[\"a\",\"b\",\"c\"],\"chapters\":[{\"title\":\"One\",\"start\":\"a\"},{\"title\":\"Two\",\"start\":\"c\"}]}}}", validate: false);
        Assert.Empty(PackValidator.Validate(fine));

        var bad = Parse("{\"id\":\"t\",\"name\":\"T\",\"version\":1," + Nodes
            + ",\"routes\":{\"r\":{\"name\":\"R\",\"keys\":[\"a\",\"b\",\"c\"],\"chapters\":[{\"title\":\"One\",\"start\":\"b\"},{\"title\":\"Two\",\"start\":\"a\"},{\"title\":\"Three\",\"start\":\"z\"}]}}}", validate: false);
        var errors = PackValidator.Validate(bad);
        Assert.Contains(errors, e => e.Contains("first chapter must start at its first title 'a'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("chapter 'Two' is out of order", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("starting at 'z', which isn't on the route", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidatorChecksExternalIds()
    {
        var pack = Parse("""
            {"id":"t","name":"T","version":1,
             "nodes":[{"key":"m","tmdb":1,"imdb":"nm123","tvdb":9,"type":"movie","title":"M","year":2000},
                      {"key":"s1","tmdb":5,"imdb":"tt0000005","tvdb":50,"type":"tv","seasons":[1],"title":"S","year":2000},
                      {"key":"s2","tmdb":5,"imdb":"tt0000005","tvdb":51,"type":"tv","seasons":[2],"title":"S","year":2001}],
             "routes":{"r":{"name":"R","keys":["m","s1","s2"]}}}
            """, validate: false);
        var errors = PackValidator.Validate(pack);
        Assert.Contains(errors, e => e.Contains("invalid IMDb id 'nm123'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("'m' has a TVDB id but is not tv", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("different IMDb or TVDB ids", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidatorKeepsTheCustomRouteIdFree()
    {
        var pack = Parse("""
            {"id":"t","name":"T","version":1,
             "nodes":[{"key":"a","tmdb":1,"type":"movie","title":"A","year":2000}],
             "routes":{"mine":{"name":"Mine","keys":["a"]}}}
            """, validate: false);
        Assert.Contains(PackValidator.Validate(pack), e => e.Contains("route id 'mine' is kept", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidatorChecksCategoryAndPopularity()
    {
        var pack = Parse("""
            {"id":"t","name":"T","version":1,"category":"westerns","popularity":120,
             "nodes":[{"key":"a","tmdb":1,"type":"movie","title":"A","year":2000}],
             "routes":{"r":{"name":"R","keys":["a"]}}}
            """, validate: false);
        var errors = PackValidator.Validate(pack);
        Assert.Contains(errors, e => e.Contains("unknown category 'westerns'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("popularity 120", StringComparison.Ordinal));
    }

    [Fact]
    public void PacksAreListedByShelfThenPopularity()
    {
        var all = Registry.All;
        Assert.Equal("mcu", all[0].Id);
        Assert.All(all, p => Assert.NotNull(p.Category));
        var ranks = all.Select(p => PackCategories.Rank(p.Category)).ToList();
        Assert.Equal(ranks.Order().ToList(), ranks);
        foreach (var shelf in all.GroupBy(p => p.Category))
        {
            var pops = shelf.Select(p => p.Popularity).ToList();
            Assert.Equal(pops.OrderDescending().ToList(), pops);
        }
    }

    [Fact]
    public void CategoryLabelsFallBackToTheLastShelf()
    {
        Assert.Equal("Superheroes", PackCategories.Label("superheroes"));
        Assert.Equal("More franchises", PackCategories.Label(null));
        Assert.Equal("More franchises", PackCategories.Label("nope"));
    }

    [Fact]
    public void ValidatorAllowsSameShowWithDistinctSeasons()
    {
        var pack = Parse("""
            {"id":"t","name":"T","version":1,
             "nodes":[{"key":"s1","tmdb":5,"type":"tv","seasons":[1],"title":"S","year":2000},
                      {"key":"s2","tmdb":5,"type":"tv","seasons":[2],"title":"S","year":2001}],
             "routes":{"r":{"name":"R","keys":["s1","s2"]}}}
            """, validate: false);
        Assert.Empty(PackValidator.Validate(pack));
    }

    [Fact]
    public void ValidatorAllowsASeasonSplitByEpisode()
    {
        var pack = Parse("""
            {"id":"t","name":"T","version":1,
             "nodes":[{"key":"a","tmdb":5,"type":"tv","seasons":[3],"episodeRange":{"from":1,"to":8},"title":"S","year":2014},
                      {"key":"b","tmdb":5,"type":"tv","seasons":[3],"episodeRange":{"from":9},"title":"S","year":2014}],
             "routes":{"r":{"name":"R","keys":["a","b"]}}}
            """, validate: false);
        Assert.Empty(PackValidator.Validate(pack));
        Assert.Equal(new EpisodeRange(1, 8), pack.Nodes[0].EpisodeRange);
        Assert.Null(pack.Nodes[1].EpisodeRange!.To);
    }

    [Theory]
    [InlineData("""{"from":1,"to":8}""", """{"from":8}""", "without distinct seasons or episodes")]
    [InlineData("""{"from":1,"to":8}""", null, "without distinct seasons or episodes")]
    [InlineData("""{"from":5,"to":2}""", """{"from":6}""", "isn't a range")]
    [InlineData("""{"from":0,"to":2}""", """{"from":3}""", "isn't a range")]
    public void ValidatorRejectsEpisodeRangesThatDontFit(string first, string? second, string expected)
    {
        var b = second is null ? string.Empty : ",\"episodeRange\":" + second;
        var pack = Parse("""
            {"id":"t","name":"T","version":1,
             "nodes":[{"key":"a","tmdb":5,"type":"tv","seasons":[3],"episodeRange":FIRST,"title":"S","year":2014},
                      {"key":"b","tmdb":5,"type":"tv","seasons":[3]SECOND,"title":"S","year":2014}],
             "routes":{"r":{"name":"R","keys":["a","b"]}}}
            """.Replace("FIRST", first, StringComparison.Ordinal).Replace("SECOND", b, StringComparison.Ordinal), validate: false);
        Assert.Contains(PackValidator.Validate(pack), e => e.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void ValidatorWantsOneSeasonForAnEpisodeRange()
    {
        var pack = Parse("""
            {"id":"t","name":"T","version":1,
             "nodes":[{"key":"a","tmdb":5,"type":"tv","seasons":[2,3],"episodeRange":{"from":1,"to":8},"title":"S","year":2014}],
             "routes":{"r":{"name":"R","keys":["a"]}}}
            """, validate: false);
        Assert.Contains(PackValidator.Validate(pack), e => e.Contains("doesn't cover exactly one season", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(1, 8, 9, null, false)]
    [InlineData(1, 8, 8, null, true)]
    [InlineData(5, null, 1, 4, false)]
    [InlineData(5, null, 1, null, true)]
    public void EpisodeRangesOverlap(int a, int? aTo, int b, int? bTo, bool expected)
    {
        Assert.Equal(expected, new EpisodeRange(a, aTo).Overlaps(new EpisodeRange(b, bTo)));
        Assert.Equal(expected, new EpisodeRange(b, bTo).Overlaps(new EpisodeRange(a, aTo)));
    }

    [Fact]
    public void ValidatorRejectsACharacterIntroducedTwice()
    {
        var pack = Parse("""
            {"id":"t","name":"T","version":1,
             "nodes":[{"key":"a","tmdb":1,"type":"movie","title":"A","year":2000,"introduces":[{"name":"Hulk","actor":"Edward Norton"}]},
                      {"key":"b","tmdb":2,"type":"movie","title":"B","year":2001,"introduces":[{"name":"hulk","actor":"Mark Ruffalo"}]}],
             "routes":{"r":{"name":"R","keys":["a","b"]}}}
            """, validate: false);
        Assert.Contains(PackValidator.Validate(pack), e => e.Contains("'Hulk' is introduced more than once (a, b)", StringComparison.Ordinal));
    }

    [Fact]
    public void McuDebutsAreWhereTheyHappened()
    {
        var mcu = Registry.Get("mcu")!;
        string DebutOf(string name) => mcu.Nodes.Single(n => (n.Introduces ?? []).Any(c => c.Name == name)).Key;
        Assert.Equal("incredible-hulk", DebutOf("Hulk"));
        Assert.Equal("iron-man-2", DebutOf("Black Widow"));
        Assert.Equal("civil-war", DebutOf("Black Panther"));
        Assert.Equal("civil-war", DebutOf("Spider-Man"));
        Assert.Equal("guardians", DebutOf("Thanos"));
        Assert.Equal("what-if-s2", DebutOf("Kahhori"));
        Assert.Equal("visionquest", DebutOf("Jocasta"));
        Assert.Equal("doomsday", DebutOf("Doctor Doom"));
        Assert.Equal("doomsday", DebutOf("Magneto"));
    }

    [Theory]
    [InlineData("https://evil.example/x.jpg")]
    [InlineData("../art/x.jpg")]
    [InlineData("abc.gif")]
    public void CuratedImagesMustBeTmdbFileNames(string file)
    {
        var pack = Parse("""
            {"id":"t","name":"T","version":1,
             "finale":{"title":"F","type":"movie","releaseDate":"2030-01-01","backdrop":"FILE"},
             "nodes":[{"key":"a","tmdb":1,"type":"movie","title":"A","year":2000}],
             "routes":{"r":{"name":"R","keys":["a"]}}}
            """.Replace("FILE", file, StringComparison.Ordinal), validate: false);
        Assert.Contains(PackValidator.Validate(pack), e => e.Contains("invalid TMDB image", StringComparison.Ordinal));
    }

    [Fact]
    public void CuratedImagesAreTheOnlyOnesServed()
    {
        var mcu = Registry.Get("mcu")!;
        Assert.True(Registry.HasTmdbImage(mcu.Finale!.Backdrop!));
        var doom = mcu.Nodes.Single(n => n.Key == "doomsday").Introduces!.Single(c => c.Name == "Doctor Doom");
        Assert.True(Registry.HasTmdbImage(doom.Image!));
        Assert.False(Registry.HasTmdbImage("aaaaaaaaaaaaaaaa.jpg"));
    }

    [Fact]
    public void ValidatorChecksTheme()
    {
        var pack = Parse("""
            {"id":"t","name":"T","version":1,"theme":{"accent":"red","emblem":"logo"},
             "nodes":[{"key":"a","tmdb":1,"type":"movie","title":"A","year":2000}],
             "routes":{"r":{"name":"R","keys":["a"]}}}
            """, validate: false);
        var errors = PackValidator.Validate(pack);
        Assert.Contains(errors, e => e.Contains("accent 'red'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("emblem 'logo'", StringComparison.Ordinal));
    }

    [Fact]
    public void ThemeEmblemDefaultsToTheMask()
    {
        var pack = Parse("""
            {"id":"t","name":"T","version":1,"theme":{"accent":"#123456"},
             "nodes":[{"key":"a","tmdb":1,"type":"movie","title":"A","year":2000}],
             "routes":{"r":{"name":"R","keys":["a"]}}}
            """);
        Assert.Equal(PackTheme.DefaultEmblem, pack.Theme!.Emblem);
        Assert.True(PackTheme.EmblemExists(pack.Theme.Emblem));
    }

    [Fact]
    public void NoTwoFranchisesShareAnEmblem()
    {
        // Only Doomsday's own mask may repeat; anything else would make two header buttons look alike.
        var shared = Registry.All
            .Select(p => (p.Theme ?? PackTheme.Default).Emblem)
            .Where(e => e != PackTheme.DefaultEmblem)
            .GroupBy(e => e)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key);
        Assert.Empty(shared);
    }

    [Fact]
    public void EveryShippedRouteHasBothCovers()
    {
        // Covers are rendered by scripts/covers.sh in CI, not committed, so a local build may have none.
        if (Environment.GetEnvironmentVariable("CI") is null)
        {
            return;
        }

        foreach (var pack in Registry.All)
        {
            foreach (var route in pack.Routes.Keys)
            {
                Assert.True(Covers.RouteCovers.Exists(pack.Id, route, Covers.CoverShape.Square), $"{pack.Id}/{route} square");
                Assert.True(Covers.RouteCovers.Exists(pack.Id, route, Covers.CoverShape.Poster), $"{pack.Id}/{route} poster");
            }
        }
    }

    [Fact]
    public void ParseRejectsInvalidPack()
    {
        var ex = Assert.Throws<InvalidDataException>(() => Parse("""
            {"id":"t","name":"T","version":1,
             "nodes":[{"key":"a","tmdb":1,"type":"movie","title":"A","year":2000}],
             "routes":{"r":{"name":"R","keys":["missing"]}}}
            """));
        Assert.Contains("unknown key 'missing'", ex.Message, StringComparison.Ordinal);
    }

    private static PathPack Parse(string json, bool validate = true)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        if (validate)
        {
            return PackRegistry.Parse(stream);
        }

        return System.Text.Json.JsonSerializer.Deserialize<PathPack>(stream, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }
}
