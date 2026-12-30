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

    /// <summary>Gets which copy they prefer when a film is in the library in 4K and regular: "regular" or "4k".</summary>
    public string Variant { get; init; } = "regular";
}
