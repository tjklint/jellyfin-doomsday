using Jellyfin.Plugin.Doomsday.Packs;
using Jellyfin.Plugin.Doomsday.Paths;

namespace Jellyfin.Plugin.Doomsday.Tests;

public sealed class RemoteTitleTests
{
    [Fact]
    public void AMovieFromTmdbIsKeyedLikeALibraryOne()
    {
        var node = LocalFranchises.FromRemote(new RemoteTitle("movie", 603, " The Matrix ", 1999, "tt0133093"), out var error);
        Assert.Null(error);
        Assert.Equal("movie-603", node!.Key);
        Assert.Equal(NodeType.Movie, node.Type);
        Assert.Equal("The Matrix", node.Title);
        Assert.Equal(1999, node.Year);
        Assert.Equal("tt0133093", node.Imdb);
    }

    [Fact]
    public void AShowFromTmdbDropsABadImdbId()
    {
        var node = LocalFranchises.FromRemote(new RemoteTitle("tv", 72710, "Stargate Universe", 2009, "nm123"), out _);
        Assert.Equal("tv-72710", node!.Key);
        Assert.Null(node.Imdb);
    }

    [Theory]
    [InlineData("film", 603, "The Matrix", 1999)]
    [InlineData("movie", 0, "The Matrix", 1999)]
    [InlineData("movie", 603, " ", 1999)]
    [InlineData("movie", 603, "The Matrix", 0)]
    public void RefusesTitlesMissingWhatTheMapNeeds(string type, int tmdb, string title, int year)
    {
        Assert.Null(LocalFranchises.FromRemote(new RemoteTitle(type, tmdb, title, year), out var error));
        Assert.NotNull(error);
    }
}
