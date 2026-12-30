// Mirrors the plugin's JSON (PascalCase; null fields are omitted by Jellyfin's serializer).

import type { EpisodeRange } from './parts';

export type NodeType = 'movie' | 'tv';
export type NodeStatus = 'missing' | 'owned' | 'inProgress' | 'watched';

export interface RouteSummary {
  Id: string;
  Name: string;
  Description?: string;
  Count: number;
  /** The user's own order rather than one of the pack's (route id "mine"). */
  Custom?: boolean;
  /** For a custom order, the pack route it started from. */
  Base?: string;
}

/** A title in a pack, for the order editor. */
export interface PackTitle {
  Key: string;
  Title: string;
  Year: number;
  Type: NodeType;
  Tmdb: number;
  Group?: string;
  Seasons?: number[];
  EpisodeRange?: EpisodeRange | null;
}

export interface PackTitles {
  Titles: PackTitle[];
  /** Each of the pack's routes as keys in order, by route id. */
  Routes: Record<string, string[]>;
  /** The user's own order, if they made one. */
  Mine?: string[];
}

export interface Finale {
  Title: string;
  Tmdb?: number;
  Type: NodeType;
  ReleaseDate: string; // yyyy-mm-dd
  /** Curated TMDB image file for the background. */
  Backdrop?: string;
  Streaming?: boolean;
}

export interface PackTheme {
  /** "#rrggbb" */
  Accent: string;
  /** Emblem file name in web/public/emblems, e.g. "mask". */
  Emblem: string;
}

export interface PackSummary {
  Id: string;
  Name: string;
  ShortName: string;
  Theme: PackTheme;
  /** Distinct movies and shows in the pack. */
  Titles: number;
  /** Heading of the shelf it sits on, e.g. "Superheroes". Packs arrive in shelf order. */
  Category: string;
  Routes: RouteSummary[];
  Finale?: Finale;
  /** Built on this server by an admin, from titles in its library. */
  Local?: boolean;
}

export interface VariantCopy {
  ItemId: string;
  /** "4K", "1080p", "720p" or "SD". */
  Label: string;
  Width: number;
  /** Overall bitrate in megabits per second, when the library knows it. */
  Mbps?: number | null;
  InProgress?: boolean;
  Played?: boolean;
}

export interface NodeState {
  Key: string;
  Title: string;
  Year: number;
  Type: NodeType;
  Group?: string;
  Seasons?: number[];
  /** For part of a season split by episode. */
  EpisodeRange?: EpisodeRange | null;
  Tmdb: number;
  Status: NodeStatus;
  ItemId?: string;
  /** A season's poster to show instead of the show's, for a node of one season. */
  PosterId?: string;
  Episodes?: { Watched: number; Owned: number };
  /** Watched only because the person marked it by hand (seen outside Jellyfin). */
  MarkedWatched?: boolean;
  /** Library copies of a film that exists more than once (e.g. 4K and 1080p), the preferred copy first. */
  Copies?: VariantCopy[];
  Art?: { Backdrop: boolean; Logo: boolean };
  /** Characters who first appear in this title (curated in the pack). */
  Introduces?: Character[];
}

/** Where a missing title stands in Seerr for the signed-in user. */
export type SeerrState =
  | 'Off'
  | 'NoAccount'
  | 'Unknown'
  | 'None'
  | 'Pending'
  | 'Processing'
  | 'Partial'
  | 'Available'
  | 'Blocked'
  | 'Refused'
  | 'Error';

export interface SeerrStatus {
  State: SeerrState;
  /** Seerr's own message, when it said no or couldn't be reached. */
  Message?: string;
}

export interface Character {
  Name: string;
  Actor: string;
  /** Present when the library has the actor's photo. */
  PersonId?: string;
  ActorSlug: string;
  /** Curated TMDB image file shown instead of the actor's headshot (e.g. in costume). */
  Image?: string;
}

export interface PathState {
  PackId: string;
  Route: RouteSummary;
  Nodes: NodeState[];
  Progress: { Total: number; Owned: number; Watched: number };
  NextUpKey?: string;
  Finale?: Finale;
  FinaleIntroduces?: Character[];
}

export interface PlaylistSyncResult {
  PlaylistId?: string;
  Name: string;
  ItemCount: number;
  Outcome: 'created' | 'updated' | 'nothingOwned';
}

export interface Session {
  token: string;
  userId?: string;
  userName?: string;
  source: 'jellyfin-app' | 'web-client' | 'saved' | 'quick-connect' | 'password';
}

export interface FranchiseChoice {
  /** Pack ids the user chose; absent until they choose. */
  Chosen?: string[] | null;
}

/** A franchise an admin builds on this server (api/admin/franchises). */
export interface LocalFranchise {
  Name: string;
  ShortName?: string;
  Accent: string;
  Emblem: string;
  /** In order: a library item to add, or a title the franchise already has, by key. */
  Titles: (({ ItemId: string } | { Key: string; ItemId?: string } | { Remote: RemoteTitle }) & { Group?: string; Seasons?: number[]; EpisodeRange?: EpisodeRange; Title?: string })[];
}

/** A movie or show found on TMDB rather than in the library, for a franchise being built. */
export interface RemoteTitle {
  Type: NodeType;
  Tmdb: number;
  Title: string;
  Year: number;
  Imdb?: string;
}
