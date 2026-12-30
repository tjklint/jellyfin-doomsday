using Jellyfin.Plugin.Doomsday.Paths;
using Microsoft.Extensions.Logging.Abstractions;

namespace Jellyfin.Plugin.Doomsday.Tests;

public sealed class VariantPrefsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "doomsday-variants-" + Guid.NewGuid().ToString("N"));

    private string File => Path.Combine(_dir, "variants.json");

    [Fact]
    public void EveryoneStartsOnRegularAndTheChoiceSurvivesARestart()
    {
        var user = Guid.NewGuid();
        var prefs = new VariantPrefs(NullLogger<VariantPrefs>.Instance, File);
        Assert.Equal("regular", prefs.Get(user));
        Assert.False(prefs.Prefers4K(user));

        Assert.True(prefs.Set(user, "4k"));
        var reloaded = new VariantPrefs(NullLogger<VariantPrefs>.Instance, File);
        Assert.True(reloaded.Prefers4K(user));
        Assert.Equal("regular", reloaded.Get(Guid.NewGuid()));
    }

    [Fact]
    public void OnlyRegularAnd4kAreAccepted()
    {
        var prefs = new VariantPrefs(NullLogger<VariantPrefs>.Instance, File);
        Assert.False(prefs.Set(Guid.NewGuid(), "8k"));
        Assert.False(prefs.Set(Guid.NewGuid(), string.Empty));
    }

    [Fact]
    public void ACorruptFileMeansEveryoneIsOnRegular()
    {
        Directory.CreateDirectory(_dir);
        System.IO.File.WriteAllText(File, "{ nope");
        Assert.Equal("regular", new VariantPrefs(NullLogger<VariantPrefs>.Instance, File).Get(Guid.NewGuid()));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }
}
