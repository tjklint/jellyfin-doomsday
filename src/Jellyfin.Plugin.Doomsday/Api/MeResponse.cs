namespace Jellyfin.Plugin.Doomsday.Api;

/// <summary>The signed-in user.</summary>
/// <param name="UserId">Jellyfin user id.</param>
/// <param name="Name">Jellyfin username.</param>
/// <param name="CanManageCollections">Whether they may create and edit collections.</param>
public sealed record MeResponse(Guid UserId, string Name, bool CanManageCollections)
{
    /// <summary>Gets a value indicating whether missing titles can be requested through Seerr.</summary>
    public bool CanRequest { get; init; }

    /// <summary>Gets a value indicating whether they're an admin, who can build franchises.</summary>
    public bool IsAdmin { get; init; }

    /// <summary>Gets how many Home-screen tiles they want: "off", "latest" (one) or "all" (one per franchise).</summary>
    public string HomeMode { get; init; } = "latest";

    /// <summary>Gets a value indicating whether Jellyfin's own duplicate cards are hidden behind the tiles.</summary>
    public bool HomeFold { get; init; }

    /// <summary>Gets where they want the header button: "right" (the default), "left" or "drawer".</summary>
    public string HeaderPlacement { get; init; } = "right";
}
