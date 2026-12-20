using System.Net.Mime;
using Jellyfin.Plugin.Doomsday.Packs;
using Jellyfin.Plugin.Doomsday.Paths;
using MediaBrowser.Common.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.Doomsday.Api;

/// <summary>Franchises admins build on this server from titles in the library.</summary>
public partial class DoomsdayController
{
    /// <summary>The emblems a franchise can use.</summary>
    /// <returns>Emblem names; each is served at /Doomsday/emblems/{name}.svg.</returns>
    [HttpGet("api/emblems")]
    [Authorize]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<string>> GetEmblems() => Ok(LocalFranchises.Emblems());

    /// <summary>Builds a new franchise from library items.</summary>
    /// <param name="request">Name, look and titles.</param>
    /// <returns>The new franchise's id.</returns>
    [HttpPost("api/admin/franchises")]
    [Authorize(Policy = Policies.RequiresElevation)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<LocalFranchiseSaved> CreateFranchise([FromBody] LocalFranchiseRequest request) => SaveFranchise(null, request);

    /// <summary>Replaces a franchise built on this server.</summary>
    /// <param name="packId">Its id.</param>
    /// <param name="request">Name, look and titles.</param>
    /// <returns>The franchise's id.</returns>
    [HttpPut("api/admin/franchises/{packId}")]
    [Authorize(Policy = Policies.RequiresElevation)]
    [Produces(MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<LocalFranchiseSaved> UpdateFranchise([FromRoute] string packId, [FromBody] LocalFranchiseRequest request) =>
        _packs.IsLocal(packId) ? SaveFranchise(packId, request) : NotFound();

    /// <summary>Deletes a franchise built on this server. Curated ones can only be hidden.</summary>
    /// <param name="packId">Its id.</param>
    /// <returns>No content.</returns>
    [HttpDelete("api/admin/franchises/{packId}")]
    [Authorize(Policy = Policies.RequiresElevation)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult DeleteFranchise([FromRoute] string packId) =>
        _packs.IsLocal(packId) && _local.Delete(packId) ? NoContent() : NotFound();

    /// <summary>A franchise built on this server as a file for the repo's packs/ folder, to send upstream.</summary>
    /// <param name="packId">Its id.</param>
    /// <returns>The pack file.</returns>
    [HttpGet("api/admin/franchises/{packId}/export")]
    [Authorize(Policy = Policies.RequiresElevation)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult ExportFranchise([FromRoute] string packId)
    {
        if (!_packs.IsLocal(packId) || _packs.Get(packId) is not { } pack)
        {
            return NotFound();
        }

        var curated = PackExport.ToCurated(pack);
        return File(System.Text.Encoding.UTF8.GetBytes(PackExport.ToJson(pack)), MediaTypeNames.Application.Json, curated.Id + ".json");
    }

    private ActionResult<LocalFranchiseSaved> SaveFranchise(string? packId, LocalFranchiseRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        var draft = new LocalPackDraft(request.Name, request.ShortName, request.Accent, request.Emblem);
        var pack = _local.Save(user, packId, draft, request.Titles ?? [], out var error);
        return pack is null ? BadRequest(error) : new LocalFranchiseSaved(pack.Id);
    }
}
