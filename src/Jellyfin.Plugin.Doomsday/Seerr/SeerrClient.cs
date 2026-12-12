using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Jellyfin.Plugin.Doomsday.Packs;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Doomsday.Seerr;

/// <summary>
/// Talks to Seerr (or Overseerr/Jellyseerr) on the server, so the API key never reaches a browser.
/// Requests are made as the person asking (the X-API-User header), so their own permissions, quota
/// and approval rules apply rather than the admin key's.
/// </summary>
public sealed class SeerrClient
{
    private static readonly TimeSpan StatusTtl = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan UserTtl = TimeSpan.FromMinutes(10);

    // Short, so someone the admin just imported into Seerr can request within a minute.
    private static readonly TimeSpan NoUserTtl = TimeSpan.FromMinutes(1);

    private readonly IHttpClientFactory _http;
    private readonly ILogger<SeerrClient> _logger;
    private readonly ConcurrentDictionary<Guid, (int? Id, DateTime At)> _users = new();
    private readonly ConcurrentDictionary<string, (JsonNode Title, DateTime At)> _titles = new();

    public SeerrClient(IHttpClientFactory http, ILogger<SeerrClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    /// <summary>Gets a value indicating whether an admin set Seerr up and left requests on.</summary>
    public static bool Enabled =>
        Plugin.Instance?.Configuration is { EnableRequests: true } c
        && Uri.TryCreate(c.SeerrUrl, UriKind.Absolute, out _)
        && !string.IsNullOrWhiteSpace(c.SeerrApiKey);

    /// <summary>Where a title stands in Seerr for one person.</summary>
    /// <param name="jellyfinUserId">The Jellyfin user asking.</param>
    /// <param name="node">The pack title.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The status.</returns>
    public async Task<SeerrStatus> GetStatusAsync(Guid jellyfinUserId, PathNode node, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (!Enabled)
        {
            return new SeerrStatus(SeerrState.Off);
        }

        try
        {
            var user = await SeerrUserAsync(jellyfinUserId, ct).ConfigureAwait(false);
            if (user is null)
            {
                return new SeerrStatus(SeerrState.NoAccount);
            }

            var title = await TitleAsync(node, user.Value, fresh: false, ct).ConfigureAwait(false);
            return new SeerrStatus(title is null ? SeerrState.Unknown : StateOf(title, node));
        }
        catch (SeerrException ex)
        {
            return new SeerrStatus(SeerrState.Error, ex.Message);
        }
    }

    /// <summary>Requests a title in Seerr as the person asking.</summary>
    /// <param name="jellyfinUserId">The Jellyfin user asking.</param>
    /// <param name="node">The pack title. For a show, only its seasons are requested.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The status after the request, with Seerr's message if it refused.</returns>
    public async Task<SeerrStatus> RequestAsync(Guid jellyfinUserId, PathNode node, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (!Enabled)
        {
            return new SeerrStatus(SeerrState.Off);
        }

        try
        {
            var user = await SeerrUserAsync(jellyfinUserId, ct).ConfigureAwait(false);
            if (user is null)
            {
                return new SeerrStatus(SeerrState.NoAccount);
            }

            var body = new JsonObject
            {
                ["mediaType"] = node.Type == NodeType.Tv ? "tv" : "movie",
                ["mediaId"] = node.Tmdb,
            };
            if (node.Type == NodeType.Tv)
            {
                var seasons = node.Seasons is { Count: > 0 } chosen
                    ? chosen.ToList()
                    : SeasonNumbers(await TitleAsync(node, user.Value, fresh: false, ct).ConfigureAwait(false));
                body["seasons"] = new JsonArray(seasons.Select(s => (JsonNode)s).ToArray());
            }

            using var request = Message(HttpMethod.Post, "api/v1/request", user.Value);
            request.Content = JsonContent.Create(body);
            using var response = await Send(request, ct).ConfigureAwait(false);

            // 201 created; 409 means someone already asked, which is just as good.
            if (response.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK or HttpStatusCode.Conflict)
            {
                var title = await TitleAsync(node, user.Value, fresh: true, ct).ConfigureAwait(false);
                var state = title is null ? SeerrState.Pending : StateOf(title, node);
                return new SeerrStatus(state is SeerrState.None ? SeerrState.Pending : state);
            }

            var message = await MessageOf(response, ct).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.Unauthorized)
            {
                throw new SeerrException("Seerr turned down the server's API key. Ask your admin to check Doomsday's Seerr settings.");
            }

            if (response.StatusCode is HttpStatusCode.Forbidden && message?.Contains("csrf", StringComparison.OrdinalIgnoreCase) == true)
            {
                throw new SeerrException("Seerr has CSRF protection on, which blocks requests from other apps. Ask your admin to turn it off in Seerr.");
            }

            // 403 (quota, blocklist, no permission) and 202 (nothing left to request) carry a message worth showing.
            return new SeerrStatus(SeerrState.Refused, message ?? "Seerr didn't accept the request.");
        }
        catch (SeerrException ex)
        {
            return new SeerrStatus(SeerrState.Error, ex.Message);
        }
    }

    /// <summary>Turns Seerr's media status for a title into one state, per season for a partial show.</summary>
    /// <param name="title">Seerr's movie or tv details.</param>
    /// <param name="node">The pack title.</param>
    /// <returns>The state.</returns>
    internal static SeerrState StateOf(JsonNode title, PathNode node)
    {
        var info = title["mediaInfo"];
        if (info is null)
        {
            return SeerrState.None;
        }

        if (node.Type == NodeType.Tv && node.Seasons is { Count: > 0 } wanted && info["seasons"] is JsonArray seasons)
        {
            var states = wanted
                .Select(n => seasons.FirstOrDefault(s => s?["seasonNumber"]?.GetValue<int>() == n)?["status"]?.GetValue<int>() ?? 1)
                .Select(FromMediaStatus)
                .ToList();
            if (states.All(s => s == SeerrState.Available))
            {
                return SeerrState.Available;
            }

            // A season without its own status may still be covered by a request for the whole show.
            var show = FromMediaStatus(info["status"]?.GetValue<int>() ?? 1);
            return states.Contains(SeerrState.Processing) ? SeerrState.Processing
                : states.Contains(SeerrState.Pending) || show is SeerrState.Pending ? SeerrState.Pending
                : show is SeerrState.Processing ? SeerrState.Processing
                : states.Contains(SeerrState.Blocked) ? SeerrState.Blocked
                : SeerrState.None;
        }

        return FromMediaStatus(info["status"]?.GetValue<int>() ?? 1);
    }

    /// <summary>Seerr's MediaStatus: 1 unknown, 2 pending, 3 processing, 4 partly available, 5 available, 6 blocklisted, 7 deleted.</summary>
    /// <param name="status">The number.</param>
    /// <returns>The state.</returns>
    internal static SeerrState FromMediaStatus(int status) => status switch
    {
        2 => SeerrState.Pending,
        3 => SeerrState.Processing,
        4 => SeerrState.Partial,
        5 => SeerrState.Available,
        6 => SeerrState.Blocked,
        _ => SeerrState.None,
    };

    /// <summary>A show's regular seasons (no specials), from Seerr's tv details.</summary>
    /// <param name="title">Seerr's tv details.</param>
    /// <returns>Season numbers.</returns>
    internal static List<int> SeasonNumbers(JsonNode? title) =>
        (title?["seasons"] as JsonArray ?? [])
            .Select(s => s?["seasonNumber"]?.GetValue<int>() ?? 0)
            .Where(n => n > 0)
            .ToList();

    private async Task<int?> SeerrUserAsync(Guid jellyfinUserId, CancellationToken ct)
    {
        if (_users.TryGetValue(jellyfinUserId, out var cached) && DateTime.UtcNow - cached.At < (cached.Id is null ? NoUserTtl : UserTtl))
        {
            return cached.Id;
        }

        using var request = Message(HttpMethod.Get, "api/v1/user/jellyfin/" + jellyfinUserId.ToString("N"), null);
        using var response = await Send(request, ct).ConfigureAwait(false);
        int? id = null;
        if (response.IsSuccessStatusCode)
        {
            var user = await response.Content.ReadFromJsonAsync<JsonNode>(ct).ConfigureAwait(false);
            id = user?["id"]?.GetValue<int>();
        }
        else if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new SeerrException("Seerr turned down the server's API key. Ask your admin to check Doomsday's Seerr settings.");
        }
        else if (response.StatusCode is not HttpStatusCode.NotFound)
        {
            throw new SeerrException($"Seerr answered {(int)response.StatusCode}. Try again in a bit.");
        }

        _users[jellyfinUserId] = (id, DateTime.UtcNow);
        return id;
    }

    private async Task<JsonNode?> TitleAsync(PathNode node, int seerrUser, bool fresh, CancellationToken ct)
    {
        var path = (node.Type == NodeType.Tv ? "api/v1/tv/" : "api/v1/movie/") + node.Tmdb.ToString(CultureInfo.InvariantCulture);
        if (!fresh && _titles.TryGetValue(path, out var cached) && DateTime.UtcNow - cached.At < StatusTtl)
        {
            return cached.Title;
        }

        using var request = Message(HttpMethod.Get, path, seerrUser);
        using var response = await Send(request, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var title = await response.Content.ReadFromJsonAsync<JsonNode>(ct).ConfigureAwait(false);
        if (title is not null)
        {
            _titles[path] = (title, DateTime.UtcNow);
        }

        return title;
    }

    private static HttpRequestMessage Message(HttpMethod method, string path, int? seerrUser)
    {
        var config = Plugin.Instance!.Configuration;
        var request = new HttpRequestMessage(method, new Uri(new Uri(config.SeerrUrl.TrimEnd('/') + "/"), path));
        request.Headers.Add("X-Api-Key", config.SeerrApiKey.Trim());
        if (seerrUser is { } id)
        {
            request.Headers.Add("X-API-User", id.ToString(CultureInfo.InvariantCulture));
        }

        return request;
    }

    private async Task<HttpResponseMessage> Send(HttpRequestMessage request, CancellationToken ct)
    {
        try
        {
            var client = _http.CreateClient(nameof(SeerrClient));
            client.Timeout = TimeSpan.FromSeconds(15);
            return await client.SendAsync(request, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Couldn't reach Seerr at {Url}", request.RequestUri?.GetLeftPart(UriPartial.Authority));
            throw new SeerrException("Couldn't reach Seerr. Ask your admin to check that it's running.");
        }
    }

    private static async Task<string?> MessageOf(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var body = await response.Content.ReadFromJsonAsync<JsonNode>(ct).ConfigureAwait(false);
            return body?["message"]?.GetValue<string>();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
