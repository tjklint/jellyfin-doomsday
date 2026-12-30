using Jellyfin.Plugin.Doomsday.Paths;
using Microsoft.Extensions.Logging.Abstractions;

namespace Jellyfin.Plugin.Doomsday.Tests;

public sealed class LastRoutesTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "doomsday-last-" + Guid.NewGuid().ToString("N"));

    private string File => Path.Combine(_dir, "last-routes.json");

    [Fact]
    public void RemembersTheRouteLastOpenedPerFranchiseAcrossRestarts()
    {
        var user = Guid.NewGuid();
        var routes = new LastRoutes(NullLogger<LastRoutes>.Instance, File);
        routes.Set(user, "mcu", "release");
        routes.Set(user, "mcu", "narrative");
        routes.Set(user, "starwars", "chronological");

        var again = new LastRoutes(NullLogger<LastRoutes>.Instance, File);
        Assert.Equal("narrative", again.Get(user, "mcu"));
        Assert.Equal(2, again.For(user).Count);
        Assert.Null(again.Get(user, "alien"));
        Assert.Empty(again.For(Guid.NewGuid()));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }
}
