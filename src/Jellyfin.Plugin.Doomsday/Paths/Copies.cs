using Jellyfin.Plugin.Doomsday.Packs;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;

namespace Jellyfin.Plugin.Doomsday.Paths;

/// <summary>
/// Picks which library item stands for a title when several are the same title: a film in both a
/// 4K and an HD library, or a show whose seasons are split across libraries.
/// </summary>
public static class Copies
{
    /// <summary>Returns the copy to use for a node, or null when there is none.</summary>
    /// <param name="node">The pack title.</param>
    /// <param name="copies">Every library item that matched it, in the order they were found.</param>
    /// <param name="episodes">Episodes by series id, for shows.</param>
    /// <param name="data">The user's watch data by item id, if read.</param>
    /// <param name="prefer4K">Whether the user prefers the 4K copy of a film; otherwise the sharpest copy below 4K.</param>
    /// <returns>A show copy that has the node's episodes, or a film copy the user has watched or started; else the preferred film copy.</returns>
    public static BaseItem? Pick(
        PathNode node,
        IReadOnlyList<BaseItem> copies,
        ILookup<Guid, Episode> episodes,
        IReadOnlyDictionary<Guid, UserItemData>? data,
        bool prefer4K = false)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(copies);
        ArgumentNullException.ThrowIfNull(episodes);
        if (copies.Count <= 1)
        {
            return copies.Count == 0 ? null : copies[0];
        }

        if (node.Type == NodeType.Tv)
        {
            return copies.OfType<Series>().FirstOrDefault(s => episodes[s.Id].Any(e => InNode(node, e))) ?? copies[0];
        }

        var preferred = Ordered(copies, prefer4K)[0];
        if (data is null)
        {
            return preferred;
        }

        UserItemData? Of(BaseItem item) => data.TryGetValue(item.Id, out var d) ? d : null;
        return copies.FirstOrDefault(c => Of(c)?.Played == true)
            ?? copies.FirstOrDefault(c => Of(c)?.PlaybackPositionTicks > 0)
            ?? preferred;
    }

    /// <summary>The copies of a film, the preferred one first: 4K first for people who prefer it, else the sharpest copy below 4K.</summary>
    /// <param name="copies">Every library item that matched the title.</param>
    /// <param name="prefer4K">Whether the user prefers the 4K copy.</param>
    /// <returns>The copies, best first; the higher bitrate wins between two of the same resolution.</returns>
    public static IReadOnlyList<BaseItem> Ordered(IReadOnlyList<BaseItem> copies, bool prefer4K)
    {
        ArgumentNullException.ThrowIfNull(copies);
        return [.. copies.OrderByDescending(i => Score((i as Video)?.Width ?? 0, prefer4K)).ThenByDescending(i => i.TotalBitrate ?? 0)];
    }

    /// <summary>Sort score for a copy: the preferred kind first, the sharper copy first within it.</summary>
    /// <param name="width">Video width in pixels, 0 if unknown.</param>
    /// <param name="prefer4K">Whether the user prefers 4K.</param>
    /// <returns>A score; higher sorts first.</returns>
    internal static int Score(int width, bool prefer4K) => prefer4K || width >= 3000 ? width : 100_000 + width;

    /// <summary>Names a copy by its width.</summary>
    /// <param name="width">Video width in pixels, 0 if unknown.</param>
    /// <returns>"4K", "1080p", "720p", "SD" or "Unknown".</returns>
    internal static string Label(int width) => width >= 3000 ? "4K" : width >= 1800 ? "1080p" : width >= 1200 ? "720p" : width > 0 ? "SD" : "Unknown";

    /// <summary>Whether an episode is part of a node: in one of its seasons, and its episode range if it has one.</summary>
    /// <param name="node">The pack title.</param>
    /// <param name="episode">The episode.</param>
    /// <returns>True if the node covers the episode.</returns>
    public static bool InNode(PathNode node, Episode episode)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(episode);
        return node.Seasons is null
            || (episode.ParentIndexNumber is int s && node.Seasons.Contains(s)
                && (node.EpisodeRange is not { } range || (episode.IndexNumber is int e && range.Contains(e))));
    }
}
