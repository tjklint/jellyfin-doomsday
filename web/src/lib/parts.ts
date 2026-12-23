// Which part of a show a title covers: some seasons, or some episodes of one season.

export interface EpisodeRange {
  From: number;
  /** Last episode; none for the rest of the season. */
  To?: number | null;
}

interface Part {
  Seasons?: number[];
  EpisodeRange?: EpisodeRange | null;
}

/**
 * "Season 3, episodes 1–8", "Season 3, episodes 9 on", "Seasons 1, 2", or null for a whole show.
 * Season 0 is a show's specials: "Specials, episode 83".
 */
export function partLabel(t: Part): string | null {
  if (!t.Seasons?.length) return null;
  const seasons = t.Seasons.length === 1 && t.Seasons[0] === 0 ? 'Specials' : `Season${t.Seasons.length > 1 ? 's' : ''} ${t.Seasons.join(', ')}`;
  const r = t.EpisodeRange;
  if (!r) return seasons;
  if (r.To == null) return `${seasons}, episodes ${r.From} on`;
  return r.To === r.From ? `${seasons}, episode ${r.From}` : `${seasons}, episodes ${r.From}–${r.To}`;
}

/** The same, short enough for the map on a phone: "S3 E1–8", "S3 E9+", "S2", "S1, S2", "Special". */
export function shortPartLabel(t: Part): string | null {
  if (!t.Seasons?.length) return null;
  const r = t.EpisodeRange;
  if (t.Seasons.length === 1 && t.Seasons[0] === 0) return r && r.To === r.From ? 'Special' : 'Specials';
  if (!r) return t.Seasons.map((n) => `S${n}`).join(', ');
  const s = `S${t.Seasons[0]}`;
  if (r.To == null) return `${s} E${r.From}+`;
  return r.To === r.From ? `${s} E${r.From}` : `${s} E${r.From}–${r.To}`;
}
