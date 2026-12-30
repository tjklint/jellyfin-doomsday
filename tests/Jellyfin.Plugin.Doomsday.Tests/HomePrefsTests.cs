using Jellyfin.Plugin.Doomsday.Paths;
using Microsoft.Extensions.Logging.Abstractions;

namespace Jellyfin.Plugin.Doomsday.Tests;

public sealed class HomePrefsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "doomsday-home-" + Guid.NewGuid().ToString("N"));

    private string File => Path.Combine(_dir, "home-mode.json");

    private HomePrefs Open() => new(NullLogger<HomePrefs>.Instance, File);

    [Fact]
    public void DefaultsAreOneTileNoFoldingAndTheHeaderButtonOnTheRight()
    {
        var prefs = Open();
        var user = Guid.NewGuid();
        Assert.Equal(HomePrefs.Latest, prefs.Get(user));
        Assert.False(prefs.Folds(user));
        Assert.Equal(HomePrefs.Right, prefs.Placement(user));
    }

    [Fact]
    public void ChoicesSurviveARestartAndEachPartCanChangeOnItsOwn()
    {
        var user = Guid.NewGuid();
        var prefs = Open();
        Assert.True(prefs.Set(user, HomePrefs.All, null));
        Assert.True(prefs.Set(user, null, true));
        Assert.True(prefs.Set(user, null, null, HomePrefs.Drawer));

        var again = Open();
        Assert.Equal(HomePrefs.All, again.Get(user));
        Assert.True(again.Folds(user));
        Assert.Equal(HomePrefs.Drawer, again.Placement(user));
        Assert.Equal(HomePrefs.Latest, again.Get(Guid.NewGuid()));
    }

    [Fact]
    public void RejectsValuesItDoesNotKnow()
    {
        var user = Guid.NewGuid();
        var prefs = Open();
        Assert.False(prefs.Set(user, "everything", null));
        Assert.False(prefs.Set(user, null, null, "middle"));
        Assert.Equal(HomePrefs.Latest, prefs.Get(user));
        Assert.Equal(HomePrefs.Right, prefs.Placement(user));
    }

    [Fact]
    public void AFileFromBeforePlacementExistedStillLoads()
    {
        var user = Guid.NewGuid();
        Directory.CreateDirectory(_dir);
        System.IO.File.WriteAllText(File, "{\"" + user + "\":{\"Mode\":\"all\",\"Fold\":true}}");
        var prefs = Open();
        Assert.Equal(HomePrefs.All, prefs.Get(user));
        Assert.True(prefs.Folds(user));
        Assert.Equal(HomePrefs.Right, prefs.Placement(user));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }
}
