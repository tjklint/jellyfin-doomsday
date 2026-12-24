// Looks things up in the Jellyfin library for the franchise builder, through Jellyfin's own API.
import { request } from './api';
import type { NodeType, RemoteTitle } from './types';
import type { EpisodeRange } from './parts';

/** A movie, show or collection in the library. */
export interface LibraryItem {
  Id: string;
  Name: string;
  Type: 'Movie' | 'Series' | 'BoxSet' | 'Season' | 'Episode';
  ProductionYear?: number;
  PremiereDate?: string;
  ProviderIds?: Record<string, string>;
  /** How many items a collection holds. */
  ChildCount?: number;
}

/** One title in a franchise being built. */
export interface BuilderTitle {
  /** "movie-603": what the server will key it by, so repeats can be spotted before saving. */
  key: string;
  /** Set for titles the franchise already has, which are sent back by key. */
  existing?: boolean;
  /** For those, the key the server knows them by; key changes when the seasons do. */
  savedKey?: string;
  tmdb: number;
  itemId?: string;
  title: string;
  year: number;
  type: NodeType;
  /** For a show, the seasons this entry covers; none means all of it. */
  seasons?: number[];
  /** For one season, the episodes this entry covers; none means all of it. */
  episodeRange?: EpisodeRange;
  /** Not in the library: found on TMDB, so it shows as missing and can be requested. */
  remote?: boolean;
  /** For a remote title, TMDB's small poster. */
  posterUrl?: string;
  imdb?: string;
}

/** A movie or show TMDB knows, from Jellyfin's own metadata search. */
export interface TmdbResult {
  type: NodeType;
  tmdb: number;
  title: string;
  year: number;
  imdb?: string;
  posterUrl?: string;
}

const FIELDS = 'ProductionYear,PremiereDate,ProviderIds';

/** The TMDB id Jellyfin knows for an item, if any. */
export function tmdbOf(item: LibraryItem): number | null {
  const id = Number(item.ProviderIds?.Tmdb ?? item.ProviderIds?.tmdb);
  return Number.isInteger(id) && id > 0 ? id : null;
}

/** The key the server gives a title, as LocalPackBuilder.Key does: "movie-603", "tv-84958", "tv-84958-s1-2" or "tv-1412-s3-e1-8". */
export function titleKey(type: NodeType, tmdb: number, seasons?: number[], episodes?: EpisodeRange): string {
  return (
    `${type}-${tmdb}` +
    (seasons?.length ? `-s${[...new Set(seasons)].sort((a, b) => a - b).join('-')}` : '') +
    (episodes ? `-e${episodes.From}-${episodes.To ?? 'end'}` : '')
  );
}

/** A season's episodes in the library, in order. */
export async function seasonEpisodes(token: string, userId: string, showId: string, season: number): Promise<{ number: number; name: string }[]> {
  const q = new URLSearchParams({ userId, season: String(season) });
  const res = await request<{ Items: { IndexNumber?: number; ParentIndexNumber?: number; Name: string }[] }>(`/Shows/${encodeURIComponent(showId)}/Episodes?${q}`, { token });
  const seen = new Set<number>();
  return res.Items.filter((e) => e.IndexNumber !== undefined && e.ParentIndexNumber === season && !seen.has(e.IndexNumber) && seen.add(e.IndexNumber))
    .map((e) => ({ number: e.IndexNumber!, name: e.Name }))
    .sort((a, b) => a.number - b.number);
}

/** A show's seasons in the library, in order. */
export async function showSeasons(token: string, userId: string, showId: string): Promise<{ number: number; name: string }[]> {
  const q = new URLSearchParams({ userId });
  const res = await request<{ Items: { IndexNumber?: number; Name: string }[] }>(`/Shows/${encodeURIComponent(showId)}/Seasons?${q}`, { token });
  return res.Items.filter((s) => s.IndexNumber !== undefined).map((s) => ({ number: s.IndexNumber!, name: s.Name }));
}

/** A library movie or show as a franchise title; null without a TMDB id (the server needs it). */
export function toTitle(item: LibraryItem): BuilderTitle | null {
  const tmdb = tmdbOf(item);
  if (tmdb === null || item.Type === 'BoxSet') return null;
  const type: NodeType = item.Type === 'Series' ? 'tv' : 'movie';
  return { key: titleKey(type, tmdb), itemId: item.Id, title: item.Name, year: item.ProductionYear ?? 0, type, tmdb };
}

/** Movies, shows and collections whose name matches. */
export async function searchLibrary(token: string, userId: string, term: string, signal?: AbortSignal): Promise<LibraryItem[]> {
  const q = new URLSearchParams({
    userId,
    searchTerm: term,
    IncludeItemTypes: 'Movie,Series,BoxSet',
    Recursive: 'true',
    Fields: FIELDS,
    Limit: '30',
  });
  const res = await request<{ Items: LibraryItem[] }>(`/Items?${q}`, { token, signal });
  return res.Items;
}

/**
 * What a collection holds as franchise titles, in the collection's own order. A season or episode
 * stands for its show (Doomsday's own collections hold seasons), and each title comes once, even
 * when the library has two copies of a film. Anything without a TMDB id is left out.
 */
export async function collectionTitles(token: string, userId: string, collectionId: string): Promise<{ titles: BuilderTitle[]; skipped: number }> {
  // No SortBy: Jellyfin then returns the collection in its own display order.
  const q = new URLSearchParams({
    userId,
    ParentId: collectionId,
    IncludeItemTypes: 'Movie,Series,Season,Episode',
    Fields: `${FIELDS},SeriesId`,
  });
  const inside = (await request<{ Items: (LibraryItem & { SeriesId?: string })[] }>(`/Items?${q}`, { token })).Items;

  const showIds = [...new Set(inside.filter((i) => i.Type !== 'Movie' && i.Type !== 'Series' && i.SeriesId).map((i) => i.SeriesId!))];
  const shows = new Map<string, LibraryItem>();
  if (showIds.length) {
    const s = new URLSearchParams({ userId, Ids: showIds.join(','), Fields: FIELDS });
    for (const show of (await request<{ Items: LibraryItem[] }>(`/Items?${s}`, { token })).Items) shows.set(show.Id, show);
  }

  const titles: BuilderTitle[] = [];
  const seen = new Set<string>();
  let skipped = 0;
  for (const item of inside) {
    const source = item.Type === 'Movie' || item.Type === 'Series' ? item : item.SeriesId ? shows.get(item.SeriesId) : undefined;
    const title = source ? toTitle(source) : null;
    if (!title) {
      skipped++;
      continue;
    }
    if (seen.has(title.key)) continue;
    seen.add(title.key);
    titles.push(title);
  }
  return { titles, skipped };
}

/** Every collection in the library, by name: the quickest way to start a franchise. */
export async function listCollections(token: string, userId: string): Promise<LibraryItem[]> {
  const q = new URLSearchParams({
    userId,
    IncludeItemTypes: 'BoxSet',
    Recursive: 'true',
    Fields: 'ChildCount',
    SortBy: 'SortName',
    Limit: '200',
  });
  const res = await request<{ Items: LibraryItem[] }>(`/Items?${q}`, { token });
  return res.Items;
}

/**
 * Movies and shows on TMDB whose name matches, through Jellyfin's metadata search (admins only,
 * like the builder). Results without a TMDB id, from other metadata providers, are left out.
 */
export async function searchTmdb(token: string, term: string, signal?: AbortSignal): Promise<TmdbResult[]> {
  type Found = { Name: string; ProductionYear?: number; PremiereDate?: string; ProviderIds?: Record<string, string>; ImageUrl?: string };
  const look = (kind: 'Movie' | 'Series') =>
    request<Found[]>(`/Items/RemoteSearch/${kind}`, {
      token,
      signal,
      method: 'POST',
      body: JSON.stringify({ SearchInfo: { Name: term }, IncludeDisabledProviders: true }),
    }).catch((e) => {
      if ((e as Error).name === 'AbortError') throw e;
      return [] as Found[];
    });
  const [movies, shows] = await Promise.all([look('Movie'), look('Series')]);
  const out: TmdbResult[] = [];
  const seen = new Set<string>();
  for (const [type, list] of [['movie', movies], ['tv', shows]] as const) {
    for (const f of list) {
      const tmdb = Number(f.ProviderIds?.Tmdb);
      const year = f.ProductionYear ?? (f.PremiereDate ? new Date(f.PremiereDate).getFullYear() : 0);
      if (!Number.isInteger(tmdb) || tmdb <= 0 || !year || seen.has(`${type}-${tmdb}`)) continue;
      seen.add(`${type}-${tmdb}`);
      out.push({
        type,
        tmdb,
        title: f.Name,
        year,
        imdb: f.ProviderIds?.Imdb,
        // TMDB's full-size poster is megabytes; its w154 size is plenty for a list.
        posterUrl: f.ImageUrl?.replace('/t/p/original/', '/t/p/w154/'),
      });
    }
  }
  return out;
}

/** A TMDB result as a franchise title that isn't in the library. */
export function remoteTitle(r: TmdbResult): BuilderTitle {
  return { key: titleKey(r.type, r.tmdb), tmdb: r.tmdb, title: r.title, year: r.year, type: r.type, remote: true, posterUrl: r.posterUrl, imdb: r.imdb };
}

/** What the server needs to add a title that isn't in the library. */
export function toRemote(t: BuilderTitle): RemoteTitle {
  return { Type: t.type, Tmdb: t.tmdb, Title: t.title, Year: t.year, Imdb: t.imdb };
}
