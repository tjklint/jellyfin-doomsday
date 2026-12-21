using System.Globalization;
using System.Text;

namespace Jellyfin.Plugin.Doomsday.Packs;

/// <summary>What an admin fills in when building a franchise, apart from its titles.</summary>
/// <param name="Name">Full name, e.g. "The Alien films".</param>
/// <param name="ShortName">Label for tabs and buttons; blank means the name.</param>
/// <param name="Accent">Accent colour, "#rrggbb".</param>
/// <param name="Emblem">One of the plugin's emblems; blank means Doomsday's mask.</param>
public sealed record LocalPackDraft(string? Name, string? ShortName, string? Accent, string? Emblem);

/// <summary>
/// Turns a name, a look and an ordered list of titles into a pack. The order given becomes the
/// "Watch order" route, and release order comes with it when the two differ.
/// </summary>
public static class LocalPackBuilder
{
    /// <summary>The id of the route in the admin's own order.</summary>
    public const string OrderRoute = "order";

    /// <summary>The id of the route sorted by year.</summary>
    public const string ReleaseRoute = "release";

    /// <summary>The longest name allowed.</summary>
    public const int MaxNameLength = 60;

    /// <summary>The longest short name allowed, so it fits a tab.</summary>
    public const int MaxShortNameLength = 20;

    /// <summary>The most titles one franchise can hold.</summary>
    public const int MaxTitles = 300;

    /// <summary>The longest chapter name allowed.</summary>
    public const int MaxGroupLength = 40;

    /// <summary>The key a title gets: stable across edits, so people's own orders and marks survive.</summary>
    /// <param name="type">Movie or TV.</param>
    /// <param name="tmdb">TMDB id.</param>
    /// <param name="seasons">For a show, the seasons this entry covers; null for all of it.</param>
    /// <param name="episodes">For one season, the episodes this entry covers; null for all of it.</param>
    /// <returns>E.g. "movie-348", "tv-84958", "tv-84958-s2", "tv-1412-s3-e1-8" or "tv-1412-s3-e9-end".</returns>
    public static string Key(NodeType type, int tmdb, IReadOnlyList<int>? seasons = null, EpisodeRange? episodes = null) =>
        string.Create(CultureInfo.InvariantCulture, $"{(type == NodeType.Tv ? "tv" : "movie")}-{tmdb}")
        + (seasons is { Count: > 0 } ? "-s" + string.Join('-', seasons) : string.Empty)
        + (episodes is { } e ? string.Create(CultureInfo.InvariantCulture, $"-e{e.From}-{(e.To is int to ? to.ToString(CultureInfo.InvariantCulture) : "end")}") : string.Empty);

    /// <summary>Builds the pack.</summary>
    /// <param name="id">Pack id, starting with <see cref="LocalPacks.IdPrefix"/>.</param>
    /// <param name="version">Version; bump it on every edit.</param>
    /// <param name="draft">Name and look.</param>
    /// <param name="titles">Titles in the admin's order; repeats are dropped.</param>
    /// <param name="error">Why it was refused.</param>
    /// <returns>The pack, or null with <paramref name="error"/> set.</returns>
    public static PathPack? Build(string id, int version, LocalPackDraft draft, IReadOnlyList<PathNode> titles, out string? error)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(titles);

        var name = draft.Name?.Trim() ?? string.Empty;
        var shortName = string.IsNullOrWhiteSpace(draft.ShortName) ? null : draft.ShortName.Trim();
        var emblem = string.IsNullOrWhiteSpace(draft.Emblem) ? PackTheme.DefaultEmblem : draft.Emblem.Trim();
        var nodes = titles
            .Select(Tidy)
            .DistinctBy(t => t.Key)
            .ToList();

        error = name.Length == 0 ? "Give the franchise a name."
            : name.Length > MaxNameLength ? $"Keep the name to {MaxNameLength} characters."
            : shortName?.Length > MaxShortNameLength ? $"Keep the short name to {MaxShortNameLength} characters."
            : nodes.Count == 0 ? "Add at least one title."
            : nodes.Count > MaxTitles ? $"A franchise can hold up to {MaxTitles} titles."
            : nodes.FirstOrDefault(n => n.Group?.Length > MaxGroupLength) is { } longGroup ? $"Keep chapter names to {MaxGroupLength} characters ('{longGroup.Group}')."
            : nodes.FirstOrDefault(n => n.Seasons is not null && n.Type != NodeType.Tv) is { } movie ? $"'{movie.Title}' is a movie; only shows have seasons."
            : nodes.FirstOrDefault(n => n.Seasons?.Any(x => x < 0) == true) is { } badSeason ? $"'{badSeason.Title}' has a season number below zero."
            : nodes.FirstOrDefault(n => n.EpisodeRange is not null && n.Seasons is not { Count: 1 }) is { } manySeasons ? $"'{manySeasons.Title}' can only be split by episode within one season."
            : nodes.FirstOrDefault(n => n.EpisodeRange is { } r && (r.From < 1 || r.To < r.From)) is { } badRange ? $"'{badRange.Title}' has episodes {badRange.EpisodeRange!.From} to {badRange.EpisodeRange.To}, which isn't a range."
            : !PackTheme.EmblemExists(emblem) ? $"There's no emblem called '{emblem}'."
            : null;
        if (error is not null)
        {
            return null;
        }

        var order = nodes.Select(n => n.Key).ToList();
        var release = nodes.OrderBy(n => n.Year).Select(n => n.Key).ToList();
        var routes = new Dictionary<string, PathRoute>(StringComparer.Ordinal);
        if (!order.SequenceEqual(release, StringComparer.Ordinal))
        {
            routes[OrderRoute] = new PathRoute { Name = "Watch order", Keys = order };
        }

        routes[ReleaseRoute] = new PathRoute { Name = "Release order", Keys = release };

        var pack = new PathPack
        {
            Id = id,
            Name = name,
            ShortName = shortName,
            Version = version,
            Category = PackCategories.Local,
            Theme = new PackTheme(draft.Accent?.Trim() ?? string.Empty, emblem),
            Nodes = nodes,
            Routes = routes,
        };

        var problems = PackValidator.Validate(pack);
        error = problems.Count == 0 ? null : string.Join("; ", problems);
        return error is null ? pack : null;
    }

    /// <summary>
    /// Keeps what a franchise built here can set on a title: its chapter (trimmed, blank means none)
    /// and, for a show, which seasons (sorted, once each; none means all) and which episodes of one
    /// season (from episode 1 to the end means all of it). Debuts and the rest are dropped.
    /// </summary>
    private static PathNode Tidy(PathNode t)
    {
        var seasons = t.Seasons is { Count: > 0 } s ? s.Distinct().Order().ToList() : null;
        var group = string.IsNullOrWhiteSpace(t.Group) ? null : t.Group.Trim();
        var episodes = t.EpisodeRange is { From: <= 1, To: null } ? null : t.EpisodeRange;
        return t with { Key = Key(t.Type, t.Tmdb, seasons, episodes), Seasons = seasons, EpisodeRange = episodes, Group = group, Introduces = null };
    }

    /// <summary>Makes an id for a new franchise from its name, unique among existing packs.</summary>
    /// <param name="name">The franchise's name.</param>
    /// <param name="taken">Whether an id is in use.</param>
    /// <returns>E.g. "local-the-alien-films".</returns>
    public static string NewId(string name, Func<string, bool> taken)
    {
        ArgumentNullException.ThrowIfNull(taken);
        var slug = new StringBuilder();
        foreach (var c in (name ?? string.Empty).Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                slug.Append(c);
            }
            else if (c is '\'' or '\u2019')
            {
                // "Neo's" is "neos", not "neo-s".
                continue;
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && slug.Length > 0 && slug[^1] != '-')
            {
                slug.Append('-');
            }
        }

        var stem = LocalPacks.IdPrefix + (slug.ToString().Trim('-') is { Length: > 0 } s ? s[..Math.Min(s.Length, 40)].TrimEnd('-') : "franchise");
        var id = stem;
        for (var n = 2; taken(id); n++)
        {
            id = string.Create(CultureInfo.InvariantCulture, $"{stem}-{n}");
        }

        return id;
    }
}
