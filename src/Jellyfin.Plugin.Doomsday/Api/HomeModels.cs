namespace Jellyfin.Plugin.Doomsday.Api;

/// <summary>One Home-screen card: the next thing to watch in a franchise, on the route the person follows.</summary>
/// <param name="Pack">Pack id.</param>
/// <param name="PackName">Franchise name.</param>
/// <param name="Route">Route id.</param>
/// <param name="RouteName">Route name.</param>
/// <param name="Kind">"continue" (started, not finished) or "next" (up next).</param>
/// <param name="Title">The title to watch.</param>
/// <param name="Year">Its year.</param>
/// <param name="ItemId">The Jellyfin item to open.</param>
/// <param name="Percent">Progress through the item, for a part-watched movie or show.</param>
public sealed record HomeCard(string Pack, string PackName, string Route, string RouteName, string Kind, string Title, int Year, Guid ItemId, int? Percent)
{
    /// <summary>Gets the library items this tile stands for (when the person asked to fold duplicates into it); null otherwise.</summary>
    public IReadOnlyList<Guid>? FoldIds { get; init; }
}

/// <summary>The signed-in user's Home-screen choices.</summary>
/// <param name="Mode">"off", "latest" or "all"; left as it is when null.</param>
/// <param name="Fold">Whether to hide Jellyfin's own duplicate cards; left as it is when null.</param>
/// <param name="Placement">Where the header button goes: "right", "left" or "drawer"; left as it is when null.</param>
public sealed record HomeModeRequest(string? Mode, bool? Fold = null, string? Placement = null);
