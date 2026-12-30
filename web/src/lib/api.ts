import type { EpisodeRange } from './parts';
import type { FranchiseChoice, LocalFranchise, PackSummary, PackTitles, PathState, PlaylistSyncResult, RouteSummary, SeerrStatus } from './types';

// The app is served at <jellyfin>/Doomsday/. Everything before /Doomsday is the server's base URL
// (which may include a reverse-proxy prefix like /jellyfin). In `vite dev` it's the dev origin.
export let serverBase: string = (() => {
  const i = location.pathname.toLowerCase().indexOf('/doomsday');
  return location.origin + (i >= 0 ? location.pathname.slice(0, i) : '');
})();

/** Jellyfin web client's API client, present when we run inside the web app. */
interface JellyfinApiClient {
  serverAddress(): string;
  accessToken(): string;
  getCurrentUserId(): string;
  deviceId?(): string;
  getUrl?(path: string, params?: Record<string, unknown>): string;
  ajax?(options: { url: string; type: string; dataType?: string }): Promise<unknown>;
  getItems?(userId: string, params: Record<string, unknown>): Promise<{ Items?: JellyfinItem[] }>;
  getItem?(userId: string, itemId: string): Promise<JellyfinItem>;
}

interface JellyfinItem {
  Id: string;
  ParentIndexNumber?: number;
  IndexNumber?: number;
  UserData?: { PlaybackPositionTicks?: number };
}

export function jellyfinApiClient(): JellyfinApiClient | null {
  const c = (window as unknown as { ApiClient?: JellyfinApiClient }).ApiClient;
  return c && typeof c.accessToken === 'function' ? c : null;
}

/** Inside the web client, talk to the server it's connected to. */
export let embedded = false;

export function configureEmbedded(): void {
  embedded = true;
  const c = jellyfinApiClient();
  if (c) serverBase = c.serverAddress().replace(/\/$/, '');
}

const CLIENT = 'Doomsday';
const VERSION = '2.0.0';

function deviceId(): string {
  const key = 'doomsday_device_id';
  try {
    let id = localStorage.getItem(key);
    if (!id) {
      id = crypto.randomUUID();
      localStorage.setItem(key, id);
    }
    return id;
  } catch {
    return 'doomsday-web';
  }
}

export function authHeader(token?: string): string {
  const parts = [`Client="${CLIENT}"`, `Device="Browser"`, `DeviceId="${deviceId()}"`, `Version="${VERSION}"`];
  if (token) parts.push(`Token="${token}"`);
  return `MediaBrowser ${parts.join(', ')}`;
}

export class HttpError extends Error {
  constructor(public status: number, message: string) {
    super(message);
  }
}

export async function request<T>(path: string, init: RequestInit & { token?: string } = {}): Promise<T> {
  const headers = new Headers(init.headers);
  headers.set('Authorization', authHeader(init.token));
  if (init.body && !headers.has('Content-Type')) headers.set('Content-Type', 'application/json');
  const res = await fetch(serverBase + path, { ...init, headers });
  if (!res.ok) {
    // A 400 from our API explains itself (as a JSON string); show that rather than the status.
    const said = res.status === 400 ? await res.text().then((t) => { try { return JSON.parse(t); } catch { return t; } }, () => '') : '';
    throw new HttpError(res.status, typeof said === 'string' && said ? said : `${init.method ?? 'GET'} ${path} failed (${res.status})`);
  }
  const text = await res.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

export const api = {
  me: (token: string) =>
    request<{ UserId: string; Name: string; CanManageCollections?: boolean; CanRequest?: boolean; IsAdmin?: boolean }>('/Doomsday/api/me', { token }),
  packs: (token: string) => request<PackSummary[]>('/Doomsday/api/packs', { token }),
  franchises: (token: string) => request<FranchiseChoice>('/Doomsday/api/me/franchises', { token }),
  /** Owned title counts by pack id, for the picker. */
  owned: (token: string) => request<Record<string, number>>('/Doomsday/api/me/franchises/owned', { token }),
  setFranchises: (token: string, packs: string[]) =>
    request<void>('/Doomsday/api/me/franchises', { token, method: 'PUT', body: JSON.stringify({ Packs: packs }) }),
  titles: (token: string, pack: string) => request<PackTitles>(`/Doomsday/api/packs/${encodeURIComponent(pack)}/titles`, { token }),
  saveOwnRoute: (token: string, pack: string, route: { Name: string; Base?: string; Keys: string[] }) =>
    request<RouteSummary>(`/Doomsday/api/me/packs/${encodeURIComponent(pack)}/route`, { token, method: 'PUT', body: JSON.stringify(route) }),
  deleteOwnRoute: (token: string, pack: string) =>
    request<void>(`/Doomsday/api/me/packs/${encodeURIComponent(pack)}/route`, { token, method: 'DELETE' }),
  setWatched: (token: string, pack: string, key: string, watched: boolean) =>
    request<void>(`/Doomsday/api/me/packs/${encodeURIComponent(pack)}/titles/${encodeURIComponent(key)}/watched`, {
      token,
      method: watched ? 'PUT' : 'DELETE',
    }),
  requestStatus: (token: string, pack: string, key: string) =>
    request<SeerrStatus>(`/Doomsday/api/me/packs/${encodeURIComponent(pack)}/titles/${encodeURIComponent(key)}/request`, { token }),
  requestTitle: (token: string, pack: string, key: string) =>
    request<SeerrStatus>(`/Doomsday/api/me/packs/${encodeURIComponent(pack)}/titles/${encodeURIComponent(key)}/request`, {
      token,
      method: 'POST',
    }),
  route: (token: string, pack: string, route: string) =>
    request<PathState>(`/Doomsday/api/packs/${encodeURIComponent(pack)}/routes/${encodeURIComponent(route)}`, { token }),
  syncPlaylist: (token: string, pack: string, route: string) =>
    request<PlaylistSyncResult>(`/Doomsday/api/packs/${encodeURIComponent(pack)}/routes/${encodeURIComponent(route)}/playlist`, {
      token,
      method: 'POST',
    }),
  emblems: (token: string) => request<string[]>('/Doomsday/api/emblems', { token }),
  /** Saves a franchise built on this server; a new one without an id. Admins only. */
  saveFranchise: (token: string, id: string | null, franchise: LocalFranchise) =>
    request<{ Id: string }>(id ? `/Doomsday/api/admin/franchises/${encodeURIComponent(id)}` : '/Doomsday/api/admin/franchises', {
      token,
      method: id ? 'PUT' : 'POST',
      body: JSON.stringify(franchise),
    }),
  /** Uploads an SVG, PNG or WebP icon for franchises; returns its emblem name. Admins only. */
  uploadEmblem: (token: string, file: File) =>
    request<{ Name: string }>('/Doomsday/api/admin/emblems', { token, method: 'POST', body: file, headers: { 'Content-Type': file.type } }),
  /** Copies any franchise into a new one built on this server; returns the copy's id. Admins only. */
  copyFranchise: (token: string, id: string) =>
    request<{ Id: string }>(`/Doomsday/api/admin/franchises/${encodeURIComponent(id)}/copy`, { token, method: 'POST' }),
  /** Fetches new and changed packs from the project's site, and imported links again. Admins only. */
  checkPacks: (token: string) =>
    request<{ Added: string[]; Updated: string[]; Failed: string[] }>('/Doomsday/api/admin/packs/check', { token, method: 'POST' }),
  /** Imports a pack file from a link or its text as a franchise built on this server. Admins only. */
  importPack: (token: string, from: { Url?: string; Json?: string }) =>
    request<{ Id: string }>('/Doomsday/api/admin/packs/import', { token, method: 'POST', body: JSON.stringify(from) }),
  deleteFranchise: (token: string, id: string) =>
    request<void>(`/Doomsday/api/admin/franchises/${encodeURIComponent(id)}`, { token, method: 'DELETE' }),
  syncCollection: (token: string, pack: string, route: string) =>
    request<PlaylistSyncResult>(`/Doomsday/api/packs/${encodeURIComponent(pack)}/routes/${encodeURIComponent(route)}/collection`, {
      token,
      method: 'POST',
    }),
};

/** Downloads a franchise built on this server as a file for the repo's packs/ folder. */
export async function downloadPackFile(token: string, id: string): Promise<void> {
  const res = await fetch(`${serverBase}/Doomsday/api/admin/franchises/${encodeURIComponent(id)}/export`, {
    headers: { Authorization: authHeader(token) },
  });
  if (!res.ok) throw new HttpError(res.status, `Export failed (${res.status})`);
  const name = /filename="?([^";]+)"?/.exec(res.headers.get('Content-Disposition') ?? '')?.[1] ?? `${id}.json`;
  const url = URL.createObjectURL(await res.blob());
  const a = Object.assign(document.createElement('a'), { href: url, download: name });
  document.body.append(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

/** Link to a playlist or collection (or any item) in Jellyfin's web client. */
export function playlistUrl(playlistId: string): string {
  return itemUrl(playlistId);
}

/** Poster URL for an owned item. The image endpoint needs no auth, so plain <img> works. */
export function posterUrl(itemId: string, width = 180): string {
  return `${serverBase}/Items/${itemId}/Images/Primary?fillWidth=${width}&quality=85`;
}

/** Link to the item in Jellyfin's web client. */
export function itemUrl(itemId: string): string {
  // Inside the web client, stay in the app with a hash route instead of reloading it.
  if (embedded) return `#/details?id=${itemId}`;
  return `${serverBase}/web/#/details?id=${itemId}`;
}

/** Jellyfin's home screen, for the standalone page's way back. */
export function homeUrl(): string {
  return `${serverBase}/web/`;
}

/**
 * Starts a title on this browser's own Jellyfin session instead of just opening its page: a movie
 * from its resume point, or a show's in-progress or next unwatched episode (inside the title's
 * seasons and episodes, if it names any). Works when the page runs inside Jellyfin's web client
 * (same origin); returns false when it can't or playback didn't begin, and the caller opens the
 * item's page.
 */
export async function playTitle(
  itemId: string,
  type: 'movie' | 'tv',
  resume: boolean,
  seasons?: number[],
  episodes?: EpisodeRange | null,
): Promise<boolean> {
  try {
    const c = jellyfinApiClient();
    if (!c?.deviceId || !c.getUrl || !c.ajax || !c.getItems || !c.getItem) return false;
    const userId = c.getCurrentUserId();

    let target = itemId;
    let ticks = 0;
    if (type === 'tv') {
      const inNode = (e: JellyfinItem) =>
        (!seasons?.length || seasons.includes(e.ParentIndexNumber ?? -1)) &&
        (!episodes || ((e.IndexNumber ?? -1) >= episodes.From && (episodes.To == null || (e.IndexNumber ?? -1) <= episodes.To)));
      const resumable = await c.getItems(userId, {
        ParentId: itemId, Recursive: true, IncludeItemTypes: 'Episode', Filters: 'IsResumable', SortBy: 'DatePlayed', SortOrder: 'Descending', Fields: 'UserData',
      });
      let ep = (resumable.Items ?? []).find(inNode);
      if (!ep) {
        const unplayed = await c.getItems(userId, {
          ParentId: itemId, Recursive: true, IncludeItemTypes: 'Episode', Filters: 'IsUnplayed', SortBy: 'ParentIndexNumber,IndexNumber', SortOrder: 'Ascending', Fields: 'UserData',
        });
        ep = (unplayed.Items ?? []).find(inNode);
      }
      if (!ep) return false;
      target = ep.Id;
      ticks = ep.UserData?.PlaybackPositionTicks ?? 0;
    } else if (resume) {
      const item = await c.getItem(userId, itemId);
      ticks = item?.UserData?.PlaybackPositionTicks ?? 0;
    }

    const sessions = await c.ajax({ url: c.getUrl('Sessions', { DeviceId: c.deviceId() }), type: 'GET', dataType: 'json' });
    const id = Array.isArray(sessions) ? (sessions[0] as { Id?: string } | undefined)?.Id : null;
    if (!id) return false;
    await c.ajax({ url: c.getUrl(`Sessions/${id}/Playing`, { playCommand: 'PlayNow', itemIds: target, startPositionTicks: ticks }), type: 'POST' });
    // The server accepted the command, so playback is starting. A heavy transcode can take longer
    // than any wait we'd pick, and opening the item page as a "fallback" would put it in the
    // history, so Back from the player would land there instead of here.
    return true;
  } catch {
    return false;
  }
}
