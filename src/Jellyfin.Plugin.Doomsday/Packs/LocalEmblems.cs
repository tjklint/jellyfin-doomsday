using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Xml;

namespace Jellyfin.Plugin.Doomsday.Packs;

/// <summary>
/// Icons admins upload for franchises they build. Like the built-in emblems they're drawn as a
/// silhouette in the franchise's colour, so an SVG, or a PNG or WebP with a transparent background,
/// works best. An SVG is served from Jellyfin's own address, so one that could run anything (script,
/// event attributes, embedded HTML, links out of the file) is refused, and they're served with a
/// policy that blocks scripts anyway. Kept in the plugin's data folder, named by a hash of their content.
/// </summary>
public static partial class LocalEmblems
{
    /// <summary>Every uploaded emblem's name starts with this.</summary>
    public const string Prefix = "upload-";

    /// <summary>The largest file accepted.</summary>
    public const int MaxBytes = 512 * 1024;

    private static readonly (string Extension, string ContentType)[] Kinds = [(".png", "image/png"), (".webp", "image/webp"), (".svg", "image/svg+xml")];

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
            : kind is null ? "Use an SVG, PNG or WebP image."
            : Folder is null ? "Doomsday can't store files here."
            : kind.Value.Extension == ".svg" ? SvgProblem(data)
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

        // SVG is text: an <svg> root, maybe after an XML declaration, a DOCTYPE, comments or a byte order mark.
        var head = System.Text.Encoding.UTF8.GetString(data[..Math.Min(data.Length, 1024)]);
        if (head.Contains("<svg", StringComparison.Ordinal) && SvgStart().IsMatch(head))
        {
            return Kinds[2];
        }

        return null;
    }

    /// <summary>Why an SVG can't be an icon, or null if it's fine: it must parse, and contain nothing that runs or loads.</summary>
    private static string? SvgProblem(ReadOnlySpan<byte> data)
    {
        const string Unsafe = "That SVG has scripts, event handlers or links out of the file; save it as a plain icon.";
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        try
        {
            using var stream = new MemoryStream(data.ToArray());
            using var reader = XmlReader.Create(stream, settings);
            var root = true;
            while (reader.Read())
            {
                // A <style> can load things too: no @import, no url() pointing out of the file.
                if (reader.NodeType is XmlNodeType.Text or XmlNodeType.CDATA
                    && (reader.Value.Contains("@import", StringComparison.OrdinalIgnoreCase) || UrlOutside().IsMatch(reader.Value)))
                {
                    return Unsafe;
                }

                if (reader.NodeType != XmlNodeType.Element)
                {
                    continue;
                }

                if (root && reader.LocalName != "svg")
                {
                    return "That file isn't an SVG image.";
                }

                root = false;
                if (reader.LocalName is "script" or "foreignObject" or "iframe" or "embed" or "object" or "handler" or "listener")
                {
                    return Unsafe;
                }

                for (var more = reader.MoveToFirstAttribute(); more; more = reader.MoveToNextAttribute())
                {
                    var value = reader.Value.Trim();
                    if (reader.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase)
                        || (reader.LocalName == "href" && !value.StartsWith('#'))
                        || value.Contains("javascript:", StringComparison.OrdinalIgnoreCase)
                        || UrlOutside().IsMatch(value))
                    {
                        return Unsafe;
                    }
                }
            }

            return root ? "That file isn't an SVG image." : null;
        }
        catch (XmlException)
        {
            return "That SVG couldn't be read.";
        }
    }

    [GeneratedRegex(@"^\uFEFF?\s*(<\?xml[^>]*\?>\s*)?(<!--.*?-->\s*)*(<!DOCTYPE[^>\[]*(\[.*?\])?\s*>\s*)?(<!--.*?-->\s*)*<svg[\s>]", RegexOptions.Singleline)]
    private static partial Regex SvgStart();

    // url(...) that points anywhere but inside the file, e.g. url(https://...) rather than url(#grad).
    [GeneratedRegex(@"url\(\s*['""]?\s*[^#'""\s)]", RegexOptions.IgnoreCase)]
    private static partial Regex UrlOutside();

    [GeneratedRegex("^upload-[0-9a-f]{16}$")]
    private static partial Regex UploadName();

    [GeneratedRegex("^[0-9a-f]{16}$")]
    private static partial Regex HashName();
}
