namespace Jellyfin.Plugin.Doomsday.Api;

/// <summary>The signed-in user's franchise choice.</summary>
/// <param name="Chosen">Pack ids they chose, or null if they haven't chosen yet.</param>
public sealed record FranchiseChoice(IReadOnlyList<string>? Chosen);

/// <summary>A new franchise choice.</summary>
/// <param name="Packs">Pack ids to show, at least one.</param>
public sealed record FranchiseChoiceRequest(IReadOnlyList<string> Packs);

/// <summary>A franchise as the settings page lists it.</summary>
/// <param name="Id">Pack id.</param>
/// <param name="Name">Full name.</param>
/// <param name="ShortName">Short label.</param>
/// <param name="Category">Heading of the shelf it sits on, e.g. "Superheroes".</param>
public sealed record AdminPack(string Id, string Name, string ShortName, string Category);

/// <summary>A title in a pack, for the order editor.</summary>
public sealed record PackTitle(string Key, string Title, int Year, [property: System.Text.Json.Serialization.JsonConverter(typeof(CamelCaseEnumConverter<Jellyfin.Plugin.Doomsday.Packs.NodeType>))] Jellyfin.Plugin.Doomsday.Packs.NodeType Type, int Tmdb, string? Group, IReadOnlyList<int>? Seasons)
{
    /// <summary>Gets the part of the season this title covers, for a season split by episode.</summary>
    public Jellyfin.Plugin.Doomsday.Packs.EpisodeRange? EpisodeRange { get; init; }
}

/// <summary>A pack's titles and the keys of each of its routes, for the order editor.</summary>
/// <param name="Titles">Every title, in the pack's order.</param>
/// <param name="Routes">Each route's keys, by route id.</param>
public sealed record PackTitles(IReadOnlyList<PackTitle> Titles, IReadOnlyDictionary<string, IReadOnlyList<string>> Routes)
{
    /// <summary>Gets the user's own order for the pack, if they made one.</summary>
    public IReadOnlyList<string>? Mine { get; init; }
}

/// <summary>Someone's own watch order for a pack.</summary>
/// <param name="Name">What to call it; blank means "My order".</param>
/// <param name="Base">The route it started from.</param>
/// <param name="Keys">Title keys in order.</param>
public sealed record CustomRouteRequest(string? Name, string? Base, IReadOnlyList<string> Keys);

/// <summary>Body of the copy-preference request.</summary>
/// <param name="Variant">"regular" or "4k".</param>
public sealed record VariantRequest(string? Variant);
