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

    /// <summary>The longest name a title can be given.</summary>
    public const int MaxTitleLength = 120;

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
    /// <param name="existing">The pack being replaced, if any: what the builder can't edit (debuts, the finale,
    /// other routes) carries over from it, with routes keeping only the titles still in the franchise.</param>
    /// <returns>The pack, or null with <paramref name="error"/> set.</returns>
    public static PathPack? Build(string id, int version, LocalPackDraft draft, IReadOnlyList<PathNode> titles, out string? error, PathPack? existing = null)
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
            : nodes.FirstOrDefault(n => n.Title.Length > MaxTitleLength) is { } longTitle ? $"Keep title names to {MaxTitleLength} characters ('{longTitle.Title[..30]}…')."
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

        // Routes the builder doesn't make (say a copied pack's chronological order) keep their order,
        // minus any title that's gone; one left with nothing is dropped.
        var present = order.ToHashSet(StringComparer.Ordinal);
        foreach (var (routeId, route) in existing?.Routes ?? new Dictionary<string, PathRoute>())
        {
            var kept = route.Keys.Where(present.Contains).Distinct(StringComparer.Ordinal).ToList();
            if (routeId is not (OrderRoute or ReleaseRoute) && kept.Count > 0)
            {
                routes[routeId] = route with { Keys = kept, Chapters = KeepChapters(route.Chapters, kept, k => k) };
            }
        }

        var theme = new PackTheme(draft.Accent?.Trim() ?? string.Empty, emblem);
        var pack = existing is null
            ? new PathPack { Id = id, Name = name, Version = version, Nodes = nodes, Routes = routes }
            : existing with { Id = id, Name = name, Version = version, Nodes = nodes, Routes = routes };
        pack = pack with { ShortName = shortName, Category = PackCategories.Local, Theme = theme };

        var problems = PackValidator.Validate(pack);
        error = problems.Count == 0 ? null : string.Join("; ", problems);
        return error is null ? pack : null;
    }

    /// <summary>
    /// Tidies what a franchise built here can set on a title: its chapter (trimmed, blank means none)
    /// and, for a show, which seasons (sorted, once each; none means all) and which episodes of one
    /// season (from episode 1 to the end means all of it). Debuts a title already had are kept.
    /// </summary>
    internal static PathNode Tidy(PathNode t)
    {
        var seasons = t.Seasons is { Count: > 0 } s ? s.Distinct().Order().ToList() : null;
        var group = string.IsNullOrWhiteSpace(t.Group) ? null : t.Group.Trim();
        var episodes = t.EpisodeRange is { From: <= 1, To: null } ? null : t.EpisodeRange;
        return t with { Key = Key(t.Type, t.Tmdb, seasons, episodes), Seasons = seasons, EpisodeRange = episodes, Group = group };
    }

    /// <summary>
    /// A copy of any pack as one built on this server, to change as the admin likes: its titles keyed
    /// the way the builder keys them, its first route as the order, and its other routes, debuts and
    /// finale kept.
    /// </summary>
    /// <param name="source">The pack to copy.</param>
    /// <param name="id">The copy's id, starting with <see cref="LocalPacks.IdPrefix"/>.</param>
    /// <param name="name">The copy's name.</param>
    /// <param name="error">Why it can't be copied.</param>
    /// <returns>The copy, or null with <paramref name="error"/> set.</returns>
    public static PathPack? Copy(PathPack source, string id, string name, out string? error)
    {
        ArgumentNullException.ThrowIfNull(source);
        var keys = source.Nodes.ToDictionary(n => n.Key, n => Tidy(n).Key, StringComparer.Ordinal);
        var nodes = source.Nodes.Select(n => n with { Key = keys[n.Key] }).ToList();
        var byKey = nodes.GroupBy(n => n.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        // The first route is the order to edit; titles on no route go at the end.
        var first = source.Routes.Values.FirstOrDefault()?.Keys.Select(k => keys.GetValueOrDefault(k)).OfType<string>() ?? [];
        var ordered = first.Concat(nodes.Select(n => n.Key)).Distinct(StringComparer.Ordinal).Select(k => byKey[k]).ToList();
        var routes = source.Routes.ToDictionary(
            r => r.Key,
            r => RemapRoute(r.Value, keys),
            StringComparer.Ordinal);

        var theme = source.Theme ?? PackTheme.Default;
        var draft = new LocalPackDraft(name, source.ShortName, theme.Accent, theme.Emblem);
        return Build(id, 1, draft, ordered, out error, source with { Routes = routes });
    }

    // A copy renames every title's key, so a route's chapters have to follow; ones whose first title is
    // gone are dropped, and the first chapter always starts at the route's first title.
    private static PathRoute RemapRoute(PathRoute route, Dictionary<string, string> keys)
    {
        var mapped = route.Keys.Select(k => keys.GetValueOrDefault(k)).OfType<string>().Distinct(StringComparer.Ordinal).ToList();
        return route with { Keys = mapped, Chapters = KeepChapters(route.Chapters, mapped, k => keys.GetValueOrDefault(k)) };
    }

    private static List<RouteChapter>? KeepChapters(IReadOnlyList<RouteChapter>? chapters, IReadOnlyList<string> keys, Func<string, string?> map)
    {
        if (chapters is not { Count: > 0 } || keys.Count == 0)
        {
            return null;
        }

        var present = keys.ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var kept = new List<RouteChapter>();
        foreach (var chapter in chapters)
        {
            var start = map(chapter.Start);
            if (start is not null && present.Contains(start) && seen.Add(start))
            {
                kept.Add(chapter with { Start = start });
            }
        }

        if (kept.Count > 0 && kept[0].Start != keys[0])
        {
            kept[0] = kept[0] with { Start = keys[0] };
            kept = kept.Where((c, i) => i == 0 || c.Start != keys[0]).ToList();
        }

        return kept.Count > 0 ? kept : null;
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
