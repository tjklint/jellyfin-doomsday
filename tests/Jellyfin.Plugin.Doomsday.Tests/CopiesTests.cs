using Jellyfin.Plugin.Doomsday.Packs;
using Jellyfin.Plugin.Doomsday.Paths;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;

namespace Jellyfin.Plugin.Doomsday.Tests;

public sealed class CopiesTests
{
    private static readonly PathNode SeasonThree = new() { Key = "s3", Tmdb = 1412, Type = NodeType.Tv, Title = "Arrow", Year = 2014, Seasons = [3] };
    private static readonly PathNode Film = new() { Key = "f", Tmdb = 1726, Type = NodeType.Movie, Title = "Iron Man", Year = 2008 };

    private static Episode Ep(Series series, int season, int number) =>
        new() { Id = Guid.NewGuid(), SeriesId = series.Id, ParentIndexNumber = season, IndexNumber = number };

    [Fact]
    public void AShowUsesTheCopyThatHasTheNodesSeason()
    {
        // A 4K library with only season 1, found first, and the main library with every season.
        var fourK = new Series { Id = Guid.NewGuid(), Name = "Arrow" };
        var main = new Series { Id = Guid.NewGuid(), Name = "Arrow" };
        var episodes = new[] { Ep(fourK, 1, 1), Ep(main, 1, 1), Ep(main, 3, 1) }.ToLookup(e => e.SeriesId);

        Assert.Same(main, Copies.Pick(SeasonThree, [fourK, main], episodes, null));
        Assert.Same(fourK, Copies.Pick(SeasonThree with { Seasons = [1] }, [fourK, main], episodes, null));
    }

    [Fact]
    public void AShowNoCopyHasFallsBackToTheFirst()
    {
        var a = new Series { Id = Guid.NewGuid() };
        var b = new Series { Id = Guid.NewGuid() };
        Assert.Same(a, Copies.Pick(SeasonThree, [a, b], Array.Empty<Episode>().ToLookup(e => e.SeriesId), null));
    }

    [Fact]
    public void OneOrNoCopiesNeedNoChoice()
    {
        var only = new Movie { Id = Guid.NewGuid() };
        var none = Array.Empty<Episode>().ToLookup(e => e.SeriesId);
        Assert.Same(only, Copies.Pick(Film, [only], none, null));
        Assert.Null(Copies.Pick(Film, [], none, null));
    }

    [Fact]
    public void AFilmWithoutWatchDataUsesTheFirstCopy()
    {
        var a = new Movie { Id = Guid.NewGuid() };
        var b = new Movie { Id = Guid.NewGuid() };
        Assert.Same(a, Copies.Pick(Film, [a, b], Array.Empty<Episode>().ToLookup(e => e.SeriesId), null));
    }

    [Fact]
    public void AFilmUsesTheCopyTheUserWatched()
    {
        var fourK = new Movie { Id = Guid.NewGuid() };
        var hd = new Movie { Id = Guid.NewGuid() };
        var data = new Dictionary<Guid, UserItemData> { [hd.Id] = new() { Key = "hd", Played = true } };
        Assert.Same(hd, Copies.Pick(Film, [fourK, hd], Array.Empty<Episode>().ToLookup(e => e.SeriesId), data));
    }

    [Fact]
    public void AFilmInFourKAndHdUsesTheCopyThePersonPrefers()
    {
        var fourK = new Movie { Id = Guid.NewGuid(), Width = 3840 };
        var hd = new Movie { Id = Guid.NewGuid(), Width = 1920 };
        var low = new Movie { Id = Guid.NewGuid(), Width = 1280 };
        var none = Array.Empty<Episode>().ToLookup(e => e.SeriesId);

        // Regular means the sharpest copy below 4K, whatever order the library lists them in.
        Assert.Same(hd, Copies.Pick(Film, [fourK, low, hd], none, null));
        Assert.Same(fourK, Copies.Pick(Film, [hd, low, fourK], none, null, prefer4K: true));
        Assert.Equal([hd, low, fourK], Copies.Ordered([fourK, low, hd], prefer4K: false));
        Assert.Equal([fourK, hd, low], Copies.Ordered([low, hd, fourK], prefer4K: true));
    }

    [Fact]
    public void AWatchedCopyBeatsThePreference()
    {
        var fourK = new Movie { Id = Guid.NewGuid(), Width = 3840 };
        var hd = new Movie { Id = Guid.NewGuid(), Width = 1920 };
        var data = new Dictionary<Guid, UserItemData> { [hd.Id] = new() { Key = "hd", PlaybackPositionTicks = 5_000_000_000 } };
        Assert.Same(hd, Copies.Pick(Film, [fourK, hd], Array.Empty<Episode>().ToLookup(e => e.SeriesId), data, prefer4K: true));
    }

    [Theory]
    [InlineData(3840, "4K")]
    [InlineData(1920, "1080p")]
    [InlineData(1280, "720p")]
    [InlineData(720, "SD")]
    [InlineData(0, "Unknown")]
    public void CopiesAreLabelledByWidth(int width, string label) => Assert.Equal(label, Copies.Label(width));

    [Fact]
    public void EpisodesBelongToANodeBySeasonAndRange()
    {
        var show = new Series { Id = Guid.NewGuid() };
        var part = SeasonThree with { EpisodeRange = new EpisodeRange(9) };
        Assert.True(Copies.InNode(part, Ep(show, 3, 9)));
        Assert.False(Copies.InNode(part, Ep(show, 3, 8)));
        Assert.False(Copies.InNode(part, Ep(show, 2, 9)));
        Assert.True(Copies.InNode(part with { Seasons = null, EpisodeRange = null }, Ep(show, 7, 1)));
    }
}
