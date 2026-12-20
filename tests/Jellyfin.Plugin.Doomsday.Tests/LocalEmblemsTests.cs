using System.Text;
using Jellyfin.Plugin.Doomsday.Packs;

namespace Jellyfin.Plugin.Doomsday.Tests;

[Collection(nameof(LocalEmblemsTests))]
public sealed class LocalEmblemsTests : IDisposable
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];
    private static readonly byte[] Webp = [.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8, 9, 9];

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "doomsday-emblems-" + Guid.NewGuid().ToString("N"));

    public LocalEmblemsTests() => LocalEmblems.Folder = _dir;

    public void Dispose()
    {
        LocalEmblems.Folder = null;
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void SavesPngAndWebpByContent()
    {
        var png = LocalEmblems.Save(Png, out var error);
        Assert.Null(error);
        Assert.Matches("^upload-[0-9a-f]{16}$", png);
        Assert.Equal(png, LocalEmblems.Save(Png, out _));
        Assert.Equal("image/png", LocalEmblems.Find(png)!.Value.ContentType);

        var webp = LocalEmblems.Save(Webp, out _);
        Assert.Equal("image/webp", LocalEmblems.Find(webp)!.Value.ContentType);
        Assert.Equal(2, LocalEmblems.All().Count);
    }

    [Theory]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>", "PNG or WebP")]
    [InlineData("", "empty")]
    public void RefusesOtherFiles(string content, string message)
    {
        Assert.Null(LocalEmblems.Save(Encoding.UTF8.GetBytes(content), out var error));
        Assert.Contains(message, error, StringComparison.Ordinal);
    }

    [Fact]
    public void RefusesBigFiles()
    {
        var big = new byte[LocalEmblems.MaxBytes + 1];
        Png.CopyTo(big, 0);
        Assert.Null(LocalEmblems.Save(big, out var error));
        Assert.Contains("KB", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("upload-../../etc/passwd")]
    [InlineData("upload-0123456789ABCDEF")]
    [InlineData("mask")]
    [InlineData(null)]
    public void OnlyFindsWellFormedNames(string? name) => Assert.Null(LocalEmblems.Find(name));

    [Fact]
    public void PacksCanUseAnUploadedEmblem()
    {
        var name = LocalEmblems.Save(Png, out _)!;
        Assert.True(PackTheme.EmblemExists(name));
        Assert.False(PackTheme.EmblemExists("upload-0000000000000000"));
        var pack = LocalPackBuilder.Build("local-x", 1, new LocalPackDraft("X", null, "#123456", name),
            [new PathNode { Key = "k", Tmdb = 1, Type = NodeType.Movie, Title = "X", Year = 2000 }], out var error);
        Assert.Null(error);
        Assert.Equal(name, pack!.Theme!.Emblem);
    }

    [Fact]
    public void ThePackFileFallsBackToTheMask()
    {
        var name = LocalEmblems.Save(Png, out _)!;
        var pack = LocalPackBuilder.Build("local-x", 1, new LocalPackDraft("X", null, "#123456", name),
            [new PathNode { Key = "k", Tmdb = 1, Type = NodeType.Movie, Title = "X", Year = 2000 }], out _)!;
        Assert.Equal(PackTheme.DefaultEmblem, PackExport.ToCurated(pack).Theme!.Emblem);
    }
}
