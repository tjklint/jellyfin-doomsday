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
    /// <returns>A show copy that has the node's episodes, or a film copy the user has watched or started; else the first copy.</returns>
    public static BaseItem? Pick(
        PathNode node,
        IReadOnlyList<BaseItem> copies,
        ILookup<Guid, Episode> episodes,
        IReadOnlyDictionary<Guid, UserItemData>? data)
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

        if (data is null)
        {
            return copies[0];
        }

        UserItemData? Of(BaseItem item) => data.TryGetValue(item.Id, out var d) ? d : null;
        return copies.FirstOrDefault(c => Of(c)?.Played == true)
            ?? copies.FirstOrDefault(c => Of(c)?.PlaybackPositionTicks > 0)
            ?? copies[0];
    }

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
