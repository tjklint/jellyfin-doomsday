using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.Doomsday.Packs;

/// <summary>
/// Icons admins upload for franchises they build. Like the built-in emblems they're drawn as a
/// silhouette in the franchise's colour, so a PNG or WebP with a transparent background works best.
/// SVG isn't accepted: it can carry script, and these are served from Jellyfin's own address.
/// Kept in the plugin's data folder, named by a hash of their content.
/// </summary>
public static partial class LocalEmblems
{
    /// <summary>Every uploaded emblem's name starts with this.</summary>
    public const string Prefix = "upload-";

    /// <summary>The largest file accepted.</summary>
    public const int MaxBytes = 512 * 1024;

    private static readonly (string Extension, string ContentType)[] Kinds = [(".png", "image/png"), (".webp", "image/webp")];

    private static string? _folder;

    /// <summary>Gets or sets the folder they live in: the plugin's data folder, or wherever tests point it.</summary>
    internal static string? Folder
    {
        get => _folder ?? (Plugin.Instance is { } plugin ? Path.Combine(plugin.DataFolderPath, "emblems") : null);
        set => _folder = value;
    }

    /// <summary>Saves an uploaded image.</summary>
    /// <param name="data">The file's bytes.</param>
    /// <param name="error">Why it was refused.</param>
    /// <returns>The emblem's name, or null with <paramref name="error"/> set.</returns>
    public static string? Save(ReadOnlySpan<byte> data, out string? error)
    {
        var kind = Detect(data);
        error = data.Length == 0 ? "That file is empty."
            : data.Length > MaxBytes ? $"Keep the icon under {MaxBytes / 1024} KB."
            : kind is null ? "Use a PNG or WebP image."
            : Folder is null ? "Doomsday can't store files here."
            : null;
        if (error is not null)
        {
            return null;
        }

        var hash = Convert.ToHexString(SHA256.HashData(data))[..16].ToLowerInvariant();
        Directory.CreateDirectory(Folder!);
        var path = Path.Combine(Folder!, hash + kind!.Value.Extension);
        if (!File.Exists(path))
        {
            File.WriteAllBytes(path, data.ToArray());
        }

        return Prefix + hash;
    }

    /// <summary>Finds an uploaded emblem's file.</summary>
    /// <param name="name">Emblem name, e.g. "upload-0123456789abcdef".</param>
    /// <returns>Its path and content type, or null.</returns>
    public static (string Path, string ContentType)? Find(string? name)
    {
        if (name is null || Folder is null || !UploadName().IsMatch(name))
        {
            return null;
        }

        foreach (var (extension, contentType) in Kinds)
        {
            var path = Path.Combine(Folder, name[Prefix.Length..] + extension);
            if (File.Exists(path))
            {
                return (path, contentType);
            }
        }

        return null;
    }

    /// <summary>Whether an uploaded emblem by this name exists.</summary>
    /// <param name="name">Emblem name.</param>
    /// <returns>True if its file is there.</returns>
    public static bool Exists(string? name) => Find(name) is not null;

    /// <summary>Every uploaded emblem, newest first.</summary>
    /// <returns>Emblem names.</returns>
    public static IReadOnlyList<string> All() => Folder is null || !Directory.Exists(Folder)
        ? []
        : new DirectoryInfo(Folder).GetFiles()
            .Where(f => Kinds.Any(k => k.Extension == f.Extension) && HashName().IsMatch(Path.GetFileNameWithoutExtension(f.Name)))
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .Select(f => Prefix + Path.GetFileNameWithoutExtension(f.Name))
            .ToList();

    private static (string Extension, string ContentType)? Detect(ReadOnlySpan<byte> data)
    {
        if (data.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return Kinds[0];
        }

        if (data.Length >= 12 && data[..4].SequenceEqual("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8))
        {
            return Kinds[1];
        }

        return null;
    }

    [GeneratedRegex("^upload-[0-9a-f]{16}$")]
    private static partial Regex UploadName();

    [GeneratedRegex("^[0-9a-f]{16}$")]
    private static partial Regex HashName();
}
