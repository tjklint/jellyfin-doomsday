<script lang="ts">
  // Lets an admin build a franchise from their own library: find titles, put them in order, give it
  // a name, colour and emblem. It's saved as an ordinary pack, so the map and everything else works.
  import { onMount, untrack } from 'svelte';
  import { api, downloadPackFile, posterUrl } from './api';
  import { lockedPosterUrl } from './art';
  import { collectionTitles, listCollections, remoteTitle, searchLibrary, searchTmdb, seasonEpisodes, showSeasons, titleKey, toRemote, toTitle, type BuilderTitle, type LibraryItem, type TmdbResult } from './library';
  import { partLabel, type EpisodeRange } from './parts';
  import PackEmblem from './PackEmblem.svelte';
  import { themeStyle } from './theme';
  import type { PackSummary } from './types';

  let {
    token,
    userId,
    pack = null,
    onsaved,
    ondeleted,
    oncancel,
  }: {
    token: string;
    userId: string;
    /** The franchise to edit; null to build a new one. */
    pack?: PackSummary | null;
    onsaved: (id: string) => void;
    ondeleted?: () => void;
    oncancel: () => void;
  } = $props();

  const ACCENTS = ['#e62429', '#f4b13e', '#5ce39a', '#3aa0ff', '#a970ff', '#ff6fb1', '#d9d4c7'];

  // The form starts from the franchise being edited; it doesn't follow later changes to the prop.
  const start = untrack(() => pack);
  let name = $state(start?.Name ?? '');
  let shortName = $state(start && start.ShortName !== start.Name ? start.ShortName : '');
  let accent = $state(start?.Theme.Accent ?? ACCENTS[0]);
  let emblem = $state(start?.Theme.Emblem ?? 'mask');
  let emblems = $state<string[]>([]);
  /** A chapter heading in the list; the titles after it, up to the next one, are in that chapter. */
  type Chapter = { chapter: string; id: number };
  type Row = BuilderTitle | Chapter;
  const isChapter = (r: Row): r is Chapter => 'chapter' in r;
  let chapterIds = 0;
  let rows = $state<Row[]>([]);
  const titles = $derived(rows.filter((r): r is BuilderTitle => !isChapter(r)));
  let loading = $state(start !== null);

  let term = $state('');
  let results = $state<LibraryItem[]>([]);
  /** Matches on TMDB that aren't in the library, to add as titles still to get. */
  let elsewhere = $state<TmdbResult[]>([]);
  /** The library's collections, shown until someone searches. */
  let collections = $state<LibraryItem[]>([]);
  const searched = $derived(term.trim().length >= 2);
  const shown = $derived(searched ? results : collections);
  let searching = $state(false);
  let busy = $state(false);
  let error = $state<string | null>(null);
  let confirmDelete = $state(false);
  let dragging = $state<number | null>(null);

  const keys = $derived(new Set(titles.map((t) => t.key)));
  const canSave = $derived(name.trim().length > 0 && titles.length > 0 && !busy && !loading);

  onMount(async () => {
    api.emblems(token).then((e) => (emblems = e), () => (emblems = ['mask']));
    listCollections(token, userId).then((c) => (collections = c), () => (collections = []));
    if (!start) return;
    try {
      // The franchise's own order is its first route.
      const route = await api.route(token, start.Id, start.Routes.find((r) => !r.Custom)!.Id);
      // A heading goes in wherever the chapter changes.
      const loaded: Row[] = [];
      let group: string | undefined;
      for (const n of route.Nodes) {
        if (n.Group && n.Group !== group) loaded.push({ chapter: n.Group, id: ++chapterIds });
        group = n.Group;
        loaded.push({ key: n.Key, savedKey: n.Key, existing: true, itemId: n.ItemId, title: n.Title, year: n.Year, type: n.Type, tmdb: n.Tmdb, seasons: n.Seasons, episodeRange: n.EpisodeRange ?? undefined });
      }
      rows = loaded;
    } catch {
      error = 'Couldn’t load this franchise.';
    } finally {
      loading = false;
    }
  });

  // Search as you type, a moment after the last key; an older search never overwrites a newer one.
  let timer: ReturnType<typeof setTimeout> | undefined;
  let controller: AbortController | undefined;
  $effect(() => {
    const q = term.trim();
    clearTimeout(timer);
    controller?.abort();
    if (q.length < 2) {
      results = [];
      elsewhere = [];
      searching = false;
      return;
    }
    searching = true;
    timer = setTimeout(async () => {
      controller = new AbortController();
      const signal = controller.signal;
      try {
        // The library answers fast; TMDB follows, minus anything the library already has.
        const [found, remote] = await Promise.all([
          searchLibrary(token, userId, q, signal).then((r) => (results = r)),
          searchTmdb(token, q, signal),
        ]);
        const owned = new Set(found.map((r) => toTitle(r)?.key).filter(Boolean));
        elsewhere = remote.filter((r) => !owned.has(titleKey(r.type, r.tmdb))).slice(0, 12);
      } catch (e) {
        if ((e as Error).name !== 'AbortError') {
          results = [];
          elsewhere = [];
        }
      } finally {
        if (!signal.aborted) searching = false;
      }
    }, 250);
  });

  async function add(item: LibraryItem) {
    error = null;
    if (item.Type === 'BoxSet') {
      try {
        const { titles: inside, skipped } = await collectionTitles(token, userId, item.Id);
        const fresh = inside.filter((t) => !keys.has(t.key));
        if (!fresh.length) error = inside.length ? 'Everything in that collection is already here.' : 'That collection has nothing with a TMDB id.';
        else if (skipped) error = `Left out ${skipped} ${skipped === 1 ? 'item' : 'items'} without a TMDB id.`;
        rows = [...rows, ...fresh];
        // "Alien Collection" is a good name for a franchise built from it, without the last word.
        if (fresh.length && !name.trim()) name = item.Name.replace(/\s+(collection|saga|series)$/i, '').trim();
      } catch {
        error = 'Couldn’t open that collection.';
      }
      return;
    }
    const t = toTitle(item);
    // A show split by season is one entry per season; adding it whole again would overlap.
    if (t?.type === 'tv' && titles.some((o) => o.type === 'tv' && o.tmdb === t.tmdb)) {
      error = `${t.title} is already here; use its Seasons to split it.`;
      return;
    }
    if (t && !keys.has(t.key)) rows = [...rows, t];
  }

  function addRemote(r: TmdbResult) {
    error = null;
    const t = remoteTitle(r);
    if (t.type === 'tv' && titles.some((o) => o.type === 'tv' && o.tmdb === t.tmdb)) {
      error = `${t.title} is already here.`;
      return;
    }
    if (!keys.has(t.key)) rows = [...rows, t];
  }

  function move(from: number, to: number) {
    if (to < 0 || to >= rows.length || from === to) return;
    const next = [...rows];
    const [r] = next.splice(from, 1);
    next.splice(to, 0, r);
    rows = next;
  }

  function remove(i: number) {
    rows = rows.filter((_, j) => j !== i);
  }

  /** The row whose seasons are open, by key. */
  let seasonsOpen = $state<string | null>(null);
  /** Each show's seasons in the library, by item id, once looked up. */
  let seasonLists = $state<Record<string, { number: number; name: string }[]>>({});

  async function toggleSeasons(t: BuilderTitle) {
    if (seasonsOpen === t.key) {
      seasonsOpen = null;
      return;
    }
    seasonsOpen = t.key;
    if (t.seasons?.length === 1) loadEpisodes(t);
    if (!t.itemId || seasonLists[t.itemId]) return;
    try {
      seasonLists[t.itemId] = await showSeasons(token, userId, t.itemId);
    } catch {
      error = 'Couldn’t read that show’s seasons.';
    }
  }

  // Splitting a season by episode, say Arrow season 3 around its crossovers with The Flash.

  /** Each season's episodes in the library, by "item id:season", once looked up. */
  let episodeLists = $state<Record<string, { number: number; name: string }[]>>({});
  /** The episode each open row would split after. */
  let splitAt = $state<Record<string, number | undefined>>({});

  const episodesKey = (t: BuilderTitle) => `${t.itemId}:${t.seasons?.[0]}`;

  async function loadEpisodes(t: BuilderTitle) {
    const k = episodesKey(t);
    if (!t.itemId || t.seasons?.length !== 1 || episodeLists[k]) return;
    try {
      episodeLists[k] = await seasonEpisodes(token, userId, t.itemId, t.seasons[0]);
    } catch {
      error = 'Couldn’t read that season’s episodes.';
    }
  }

  /** The episodes this entry covers, of those in the library. */
  function ownEpisodes(t: BuilderTitle) {
    const r = t.episodeRange;
    return (episodeLists[episodesKey(t)] ?? []).filter((e) => !r || (e.number >= r.From && (r.To == null || e.number <= r.To)));
  }

  /** A range from..to, or none when it's the whole season. */
  function range(from: number, to: number | null | undefined): EpisodeRange | undefined {
    return from <= 1 && to == null ? undefined : { From: from, To: to ?? null };
  }

  /** Cuts this entry after an episode; the rest of it becomes a new entry right below, to drag where it goes. */
  function splitAfter(i: number, episode: number) {
    const t = rows[i] as BuilderTitle;
    const from = t.episodeRange?.From ?? 1;
    const to = t.episodeRange?.To;
    if (episode < from || (to != null && episode >= to)) return;
    t.episodeRange = range(from, episode);
    rekey(t);
    const restRange = { From: episode + 1, To: to ?? null };
    const rest: BuilderTitle = { ...t, existing: false, savedKey: undefined, episodeRange: restRange, key: titleKey(t.type, t.tmdb, t.seasons, restRange) };
    rows = [...rows.slice(0, i + 1), rest, ...rows.slice(i + 1)];
    splitAt[t.key] = undefined;
  }

  /** The other part of this season that picks up right where this one ends, or ends where it starts. */
  function neighbour(t: BuilderTitle): BuilderTitle | undefined {
    const r = t.episodeRange;
    if (!r) return undefined;
    return titles.find(
      (o) =>
        o !== t && o.type === 'tv' && o.tmdb === t.tmdb && o.seasons?.length === 1 && o.seasons[0] === t.seasons?.[0] && o.episodeRange &&
        ((r.To != null && o.episodeRange.From === r.To + 1) || (o.episodeRange.To != null && o.episodeRange.To + 1 === r.From)),
    );
  }

  /** Puts two parts of a season back together, in this entry's place. */
  function join(i: number) {
    const t = rows[i] as BuilderTitle;
    const o = neighbour(t);
    if (!o || !t.episodeRange || !o.episodeRange) return;
    const from = Math.min(t.episodeRange.From, o.episodeRange.From);
    const to = t.episodeRange.To == null || o.episodeRange.To == null ? null : Math.max(t.episodeRange.To, o.episodeRange.To);
    t.episodeRange = range(from, to);
    rekey(t);
    rows = rows.filter((r) => r !== o);
  }

  /** Whether another entry of the same show already covers this season. */
  function takenElsewhere(t: BuilderTitle, season: number): boolean {
    return titles.some((o) => o !== t && o.type === 'tv' && o.tmdb === t.tmdb && (!o.seasons?.length || o.seasons.includes(season)));
  }

  function setSeasons(i: number, seasons: number[]) {
    const t = rows[i] as BuilderTitle;
    const sorted = [...new Set(seasons)].sort((a, b) => a - b);
    t.seasons = sorted.length ? sorted : undefined;
    t.episodeRange = undefined;
    rekey(t);
    if (t.seasons?.length === 1) loadEpisodes(t);
  }

  /** The key follows the seasons and episodes; the open panel follows the key. */
  function rekey(t: BuilderTitle) {
    const open = seasonsOpen === t.key;
    t.key = titleKey(t.type, t.tmdb, t.seasons, t.episodeRange);
    if (open) seasonsOpen = t.key;
  }

  function toggleSeason(i: number, season: number) {
    const t = rows[i] as BuilderTitle;
    const now = t.seasons ?? [];
    setSeasons(i, now.includes(season) ? now.filter((x) => x !== season) : [...now, season]);
  }

  /** The seasons of a show no entry covers yet, for a second entry (say Loki 2 in a later chapter). */
  function leftOver(t: BuilderTitle): number[] {
    return (seasonLists[t.itemId ?? ''] ?? []).map((x) => x.number).filter((n) => !t.seasons?.includes(n) && !takenElsewhere(t, n));
  }

  function splitOff(i: number) {
    const t = rows[i] as BuilderTitle;
    const rest = leftOver(t);
    if (!t.seasons?.length || !rest.length) return;
    const copy: BuilderTitle = { ...t, existing: false, savedKey: undefined, seasons: rest, key: titleKey(t.type, t.tmdb, rest) };
    rows = [...rows.slice(0, i + 1), copy, ...rows.slice(i + 1)];
    seasonsOpen = null;
  }

  const seasonLabel = (t: BuilderTitle) => partLabel({ Seasons: t.seasons, EpisodeRange: t.episodeRange }) ?? 'All seasons';

  // A new chapter goes at the end, so the next titles added land in it.
  function addChapter() {
    rows = [...rows, { chapter: '', id: ++chapterIds }];
    requestAnimationFrame(() => document.querySelector<HTMLInputElement>('.builder .chapter-row:last-of-type input')?.focus());
  }

  // Sorts within each chapter; the chapters stay where they are.
  function sortByYear() {
    const out: Row[] = [];
    let run: BuilderTitle[] = [];
    const flush = () => out.push(...run.sort((a, b) => a.year - b.year));
    for (const r of rows) {
      if (isChapter(r)) {
        flush();
        run = [];
        out.push(r);
      } else run.push(r);
    }
    flush();
    rows = out;
  }

  /** Each title with the chapter it falls under, for saving. */
  function withChapters() {
    let group: string | undefined;
    return rows.flatMap((r) => {
      if (isChapter(r)) {
        group = r.chapter.trim() || undefined;
        return [];
      }
      // A title already here goes by its key; its item, when known, dates a season by when it aired.
      const which = r.existing ? { Key: r.savedKey ?? r.key, ItemId: r.itemId } : r.remote ? { Remote: toRemote(r) } : { ItemId: r.itemId! };
      return [{ ...which, Group: group, Seasons: r.seasons, EpisodeRange: r.episodeRange }];
    });
  }

  /** Where each title is counted from 1, skipping chapter headings. */
  const numbers = $derived.by(() => {
    let n = 0;
    return rows.map((r) => (isChapter(r) ? 0 : ++n));
  });

  async function save() {
    busy = true;
    error = null;
    try {
      const saved = await api.saveFranchise(token, pack?.Id ?? null, {
        Name: name.trim(),
        ShortName: shortName?.trim() || undefined,
        Accent: accent,
        Emblem: emblem,
        Titles: withChapters(),
      });
      onsaved(saved.Id);
    } catch (e) {
      error = e instanceof Error ? e.message : 'Couldn’t save that. Try again.';
      busy = false;
    }
  }

  async function remove_franchise() {
    busy = true;
    try {
      await api.deleteFranchise(token, pack!.Id);
      ondeleted?.();
    } catch {
      error = 'Couldn’t delete it. Try again.';
      busy = false;
    }
  }

  let uploading = $state(false);

  // An uploaded icon is drawn like the built-in ones: a silhouette in the franchise's colour.
  async function uploadIcon(e: Event) {
    const input = e.currentTarget as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;
    error = null;
    uploading = true;
    try {
      const { Name } = await api.uploadEmblem(token, file);
      emblems = [Name, ...emblems.filter((x) => x !== Name)];
      emblem = Name;
    } catch (err) {
      error = err instanceof Error ? err.message : 'Couldn’t upload that icon.';
    } finally {
      uploading = false;
    }
  }

  async function exportPack() {
    error = null;
    try {
      await downloadPackFile(token, start!.Id);
    } catch {
      error = 'Couldn’t download it. Try again.';
    }
  }

  const kind = (i: LibraryItem) => (i.Type === 'BoxSet' ? 'Collection' : i.Type === 'Series' ? 'Show' : 'Movie');
</script>

<section class="builder" style="--c: {accent}; {themeStyle({ Accent: accent, Emblem: emblem })}">
  <p class="eyebrow">Made on this server</p>
  <div class="title">
    <h1>{pack ? 'Edit franchise' : 'Build a franchise'}</h1>
    {#if pack && ondeleted}
      <div class="delete" role="group" aria-label="Delete this franchise">
        {#if confirmDelete}
          <span>Delete it for everyone? This can’t be undone.</span>
          <button class="btn danger" type="button" onclick={remove_franchise} disabled={busy}>Delete</button>
          <button class="btn" type="button" onclick={() => (confirmDelete = false)} disabled={busy}>Keep it</button>
        {:else}
          <button class="btn danger" type="button" onclick={() => (confirmDelete = true)} disabled={busy}>Delete franchise</button>
        {/if}
      </div>
    {/if}
  </div>
  <p class="hint">Pick titles from your library, and ones you don't have yet, and put them in the order to watch them. Everyone on the server can choose it.</p>

  <div class="look">
    <span class="preview"><PackEmblem {emblem} color="var(--c)" size={40} /></span>
    <label class="field name">
      <span>Name</span>
      <input bind:value={name} maxlength="60" placeholder="The Alien films" required />
    </label>
    <label class="field short">
      <span>Short name <i>optional</i></span>
      <input bind:value={shortName} maxlength="20" placeholder={name.trim() || 'Alien'} />
    </label>
  </div>

  <div class="swatches" role="radiogroup" aria-label="Colour">
    {#each ACCENTS as c (c)}
      <button type="button" class="swatch" style:background={c} role="radio" aria-checked={accent === c} aria-label={c} onclick={() => (accent = c)}></button>
    {/each}
    <label class="swatch custom" title="Any colour">
      <input type="color" bind:value={accent} aria-label="Any colour" />
    </label>
  </div>

  <div class="icon-head">
    <span>Icon</span>
    <label class="upload" aria-busy={uploading}>
      <input type="file" accept="image/svg+xml,.svg,image/png,image/webp" onchange={uploadIcon} disabled={uploading} />
      <svg viewBox="0 0 16 16" width="14" height="14" aria-hidden="true"><path d="M8 11V2M4 6l4-4 4 4M2 11v3h12v-3" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" /></svg>
      {uploading ? 'Uploading…' : 'Upload your own'}
    </label>
    <i>SVG, PNG or WebP, drawn in the franchise’s colour</i>
  </div>
  {#if emblems.length > 1}
    <div class="emblems" role="radiogroup" aria-label="Icon">
      {#each emblems as e (e)}
        <button type="button" class="emblem" role="radio" aria-checked={emblem === e} aria-label={e} title={e} onclick={() => (emblem = e)}>
          <PackEmblem emblem={e} color={emblem === e ? 'var(--c)' : 'var(--muted)'} size={24} />
        </button>
      {/each}
    </div>
  {/if}

  <div class="cols">
    <section class="find" aria-label="Find titles">
      <h2>Find titles</h2>
      <input class="search" type="search" bind:value={term} placeholder="Search your movies, shows and collections, or anything on TMDB" autocomplete="off" />
      {#if !searched && collections.length}
        <p class="sub">Or start from one of your collections:</p>
      {/if}
      <ul class="results" aria-busy={searching}>
        {#each shown as r (r.Id)}
          {@const t = r.Type === 'BoxSet' ? null : toTitle(r)}
          {@const added = t !== null && keys.has(t.key)}
          <li>
            <img src={posterUrl(r.Id, 80)} alt="" loading="lazy" />
            <span class="what">
              <span class="t">{r.Name}</span>
              <span class="m">{kind(r)}{r.Type === 'BoxSet' && r.ChildCount ? ` · ${r.ChildCount} ${r.ChildCount === 1 ? 'title' : 'titles'}` : r.ProductionYear ? ` · ${r.ProductionYear}` : ''}</span>
            </span>
            {#if r.Type !== 'BoxSet' && !t}
              <span class="no" title="Identify it in Jellyfin so it has a TMDB id">No TMDB id</span>
            {:else}
              <button type="button" class="add" disabled={added} onclick={() => add(r)}>{added ? 'Added' : r.Type === 'BoxSet' ? 'Add all' : 'Add'}</button>
            {/if}
          </li>
        {:else}
          {#if searched && !searching && !elsewhere.length}<li class="empty">Nothing in your library matches.</li>{/if}
        {/each}
        {#if searched && elsewhere.length}
          <li class="heading">Not in your library <span>Shows as missing, and can be requested</span></li>
          {#each elsewhere as r (`${r.type}-${r.tmdb}`)}
            {@const added = keys.has(titleKey(r.type, r.tmdb))}
            <li class="away">
              {#if r.posterUrl}<img src={r.posterUrl} alt="" loading="lazy" referrerpolicy="no-referrer" />{:else}<span class="ph"></span>{/if}
              <span class="what">
                <span class="t">{r.title}</span>
                <span class="m">{r.type === 'tv' ? 'Show' : 'Movie'} · {r.year}</span>
              </span>
              <button type="button" class="add" disabled={added} onclick={() => addRemote(r)}>{added ? 'Added' : 'Add'}</button>
            </li>
          {/each}
        {/if}
      </ul>
    </section>

    <section class="order" aria-label="Titles in order">
      <header>
        <h2>In this franchise <span class="n">{titles.length}</span></h2>
        <span class="tools">
          <button type="button" class="link" onclick={addChapter} title="Split the franchise into chapters, like Phase One and Phase Two">Add chapter</button>
          {#if titles.length > 1}<button type="button" class="link" onclick={sortByYear}>Sort by year</button>{/if}
        </span>
      </header>
      {#if loading}
        <p class="empty">Loading…</p>
      {:else if !rows.length}
        <p class="empty">Nothing yet. Search for movies, shows or a whole collection and add them.</p>
      {:else}
        <ol>
          {#each rows as t, i (isChapter(t) ? `chapter-${t.id}` : t.key)}
            {#if isChapter(t)}
              <li
                class="chapter-row"
                draggable="true"
                class:dragging={dragging === i}
                ondragstart={() => (dragging = i)}
                ondragover={(e) => { e.preventDefault(); if (dragging !== null && dragging !== i) { move(dragging, i); dragging = i; } }}
                ondragend={() => (dragging = null)}
              >
                <input bind:value={t.chapter} maxlength="40" placeholder="Chapter name, e.g. Phase One" aria-label="Chapter name" />
                <span class="ctl">
                  <button type="button" aria-label="Move chapter up" disabled={i === 0} onclick={() => move(i, i - 1)}>↑</button>
                  <button type="button" aria-label="Move chapter down" disabled={i === rows.length - 1} onclick={() => move(i, i + 1)}>↓</button>
                  <button type="button" aria-label="Remove chapter (its titles stay)" title="Remove the chapter; its titles stay" onclick={() => remove(i)}>×</button>
                </span>
              </li>
            {:else}
            <li
              draggable="true"
              class:dragging={dragging === i}
              ondragstart={() => (dragging = i)}
              ondragover={(e) => { e.preventDefault(); if (dragging !== null && dragging !== i) { move(dragging, i); dragging = i; } }}
              ondragend={() => (dragging = null)}
            >
              <span class="num">{numbers[i]}</span>
              {#if t.itemId}<img src={posterUrl(t.itemId, 80)} alt="" loading="lazy" />{:else if t.posterUrl}<img src={t.posterUrl} alt="" loading="lazy" referrerpolicy="no-referrer" />{:else if t.existing}<img src={lockedPosterUrl(t.type, t.tmdb)} alt="" loading="lazy" />{:else}<span class="ph"></span>{/if}
              <span class="what">
                <span class="t">{t.title}</span>
                <span class="m">
                  {t.type === 'tv' ? 'Show' : 'Movie'}{t.year ? ` · ${t.year}` : ''}
                  {#if t.remote || (t.existing && !t.itemId)}<span class="missing">· Not in your library</span>{/if}
                  {#if t.type === 'tv'}
                    · {#if t.itemId}<button type="button" class="pick-seasons" aria-expanded={seasonsOpen === t.key} onclick={() => toggleSeasons(t)}>{seasonLabel(t)} ▾</button>{:else}{seasonLabel(t)}{/if}
                  {/if}
                </span>
              </span>
              <span class="ctl">
                <button type="button" aria-label="Move {t.title} up" disabled={i === 0} onclick={() => move(i, i - 1)}>↑</button>
                <button type="button" aria-label="Move {t.title} down" disabled={i === rows.length - 1} onclick={() => move(i, i + 1)}>↓</button>
                <button type="button" aria-label="Remove {t.title}" onclick={() => remove(i)}>×</button>
              </span>
              {#if seasonsOpen === t.key && t.itemId}
                {@const list = seasonLists[t.itemId]}
                <div class="seasons" role="group" aria-label="Seasons of {t.title}">
                  {#if !list}
                    <span class="hint-s">Loading seasons…</span>
                  {:else}
                    <button type="button" class="chip" aria-pressed={!t.seasons?.length} disabled={!!t.episodeRange || list.some((x) => takenElsewhere(t, x.number))} onclick={() => setSeasons(i, [])}>All</button>
                    {#each list as season (season.number)}
                      <button type="button" class="chip" aria-pressed={t.seasons?.includes(season.number) ?? false} disabled={!!t.episodeRange || takenElsewhere(t, season.number)} title={season.name} onclick={() => toggleSeason(i, season.number)}>
                        {season.number === 0 ? 'Specials' : season.number}
                      </button>
                    {/each}
                    {#if t.seasons?.length && !t.episodeRange && leftOver(t).length}
                      <button type="button" class="link split" onclick={() => splitOff(i)}>{leftOver(t).length === 1 ? `Put season ${leftOver(t)[0]} in its own entry` : 'Put the other seasons in their own entry'}</button>
                    {/if}
                  {/if}
                </div>
                {#if list && t.seasons?.length === 1}
                  {@const eps = ownEpisodes(t)}
                  {@const other = neighbour(t)}
                  <div class="episodes" role="group" aria-label="Episodes of {t.title} season {t.seasons[0]}">
                    {#if !episodeLists[episodesKey(t)]}
                      <span class="hint-s">Loading episodes…</span>
                    {:else if eps.length > 1}
                      <label>
                        <span>Split after</span>
                        <select bind:value={splitAt[t.key]} aria-label="Episode to split {t.title} after">
                          <option value={undefined}>episode…</option>
                          {#each eps.slice(0, -1) as ep (ep.number)}
                            <option value={ep.number}>{ep.number} · {ep.name}</option>
                          {/each}
                        </select>
                      </label>
                      <button type="button" class="chip" disabled={splitAt[t.key] === undefined} onclick={() => splitAfter(i, splitAt[t.key]!)}>Split</button>
                    {/if}
                    {#if other}
                      <button type="button" class="link" onclick={() => join(i)}>Join with {partLabel({ Seasons: other.seasons, EpisodeRange: other.episodeRange })?.replace(/^(Season \d+|Specials), /, '')}</button>
                    {/if}
                    <span class="hint-s">{t.episodeRange ? 'Drag the parts to where they go, like around a crossover.' : 'For crossovers: split the season and put the parts where they go.'}</span>
                  </div>
                {:else if list && !t.seasons?.length && list.length > 1}
                  <p class="hint-s episodes">Pick one season to split it by episode, say around a crossover.</p>
                {/if}
              {/if}
            </li>
            {/if}
          {/each}
        </ol>
      {/if}
    </section>
  </div>

  {#if start}
    <p class="share">
      Good enough for everyone? <button type="button" class="link" onclick={exportPack}>Download it as a pack file</button> and send it to
      <a href="https://github.com/tjklint/jellyfin-doomsday/blob/main/CONTRIBUTING.md" target="_blank" rel="noopener">Doomsday</a>.
    </p>
  {/if}

  <div class="bar">
    <span class="msg" aria-live="polite" class:err={error}>
      {#if error}{error}{:else if !name.trim()}Give it a name{:else if !titles.length}Add at least one title{:else}{titles.length} {titles.length === 1 ? 'title' : 'titles'}{/if}
    </span>
    <div class="actions">
      <button class="btn" type="button" onclick={oncancel} disabled={busy}>Cancel</button>
      <button class="btn primary" type="button" onclick={save} disabled={!canSave}>{busy ? 'Saving…' : pack ? 'Save' : 'Build it'}</button>
    </div>
  </div>
</section>

<style>
  .builder {
    max-width: 1080px;
    margin: 0 auto;
    padding: max(72px, 10vh) max(18px, env(safe-area-inset-right)) 64px max(18px, env(safe-area-inset-left));
  }
  h1 {
    margin: 8px 0 6px;
    font-family: var(--display);
    font-weight: 800;
    font-size: clamp(36px, 7vw, 60px);
    line-height: 0.95;
    text-transform: uppercase;
  }
  .title {
    display: flex;
    flex-wrap: wrap;
    align-items: flex-end;
    justify-content: space-between;
    gap: 12px 20px;
  }
  .delete {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 10px;
    margin-bottom: 6px;
  }
  .delete span {
    color: var(--danger);
    font-size: 14px;
  }
  .hint {
    margin: 0 0 24px;
    color: var(--muted);
  }
  h2 {
    margin: 0 0 10px;
    font-family: var(--display);
    font-weight: 800;
    font-size: 15px;
    letter-spacing: 0.22em;
    text-transform: uppercase;
    color: var(--muted);
  }
  .n {
    margin-left: 6px;
    letter-spacing: 0;
    color: var(--fg);
  }
  .look {
    display: flex;
    flex-wrap: wrap;
    align-items: flex-end;
    gap: 12px;
  }
  .preview {
    display: grid;
    place-items: center;
    width: 64px;
    height: 64px;
    border-radius: 10px;
    background: color-mix(in srgb, var(--c) 18%, transparent);
    border: 2px solid var(--c);
  }
  .field {
    display: grid;
    gap: 6px;
    font-size: 13px;
    color: var(--muted);
  }
  .field.name {
    flex: 2 1 260px;
  }
  .field.short {
    flex: 1 1 160px;
  }
  .field i {
    font-style: normal;
    color: var(--dim);
  }
  input:not([type='color']) {
    width: 100%;
    min-height: 46px;
    padding: 0 14px;
    border: 1px solid var(--line-strong);
    border-radius: 6px;
    background: var(--ink-2);
    color: var(--fg);
    font: inherit;
    font-size: 16px;
  }
  input:focus {
    outline: none;
    border-color: var(--c);
  }
  .swatches,
  .emblems {
    display: flex;
    flex-wrap: wrap;
    gap: 8px;
    margin-top: 14px;
  }
  .emblems {
    margin-top: 10px;
  }
  .swatch {
    position: relative;
    width: 30px;
    height: 30px;
    border-radius: 50%;
    border: 2px solid transparent;
    cursor: pointer;
    box-shadow: inset 0 0 0 2px var(--ink);
  }
  .swatch[aria-checked='true'] {
    border-color: var(--fg);
  }
  .swatch.custom {
    overflow: hidden;
    background: conic-gradient(#e62429, #f4b13e, #5ce39a, #3aa0ff, #a970ff, #e62429);
  }
  .swatch.custom input {
    position: absolute;
    inset: 0;
    opacity: 0;
    cursor: pointer;
  }
  .emblem {
    display: grid;
    place-items: center;
    width: 40px;
    height: 40px;
    border-radius: 8px;
    border: 1px solid var(--line);
    background: var(--ink-2);
    cursor: pointer;
  }
  .icon-head {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 6px 12px;
    margin-top: 18px;
    font-size: 13px;
    color: var(--muted);
  }
  .icon-head i {
    font-style: normal;
    color: var(--dim);
  }
  .upload {
    position: relative;
    display: inline-flex;
    align-items: center;
    gap: 6px;
    min-height: 32px;
    padding: 0 12px;
    border: 1px dashed var(--line-strong);
    border-radius: 6px;
    color: var(--fg);
    cursor: pointer;
  }
  .upload:hover,
  .upload:focus-within {
    border-color: var(--c);
    background: color-mix(in srgb, var(--c) 12%, transparent);
  }
  .upload input {
    position: absolute;
    inset: 0;
    opacity: 0;
    cursor: pointer;
  }
  .emblem[aria-checked='true'] {
    border-color: var(--c);
    background: color-mix(in srgb, var(--c) 14%, var(--ink-2));
  }
  .cols {
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 20px;
    margin-top: 28px;
  }
  .find,
  .order {
    min-width: 0;
    padding: 16px;
    border: 1px solid var(--line);
    border-radius: 10px;
    background: var(--ink-2);
  }
  .order header {
    display: flex;
    align-items: baseline;
    justify-content: space-between;
  }
  .order li {
    flex-wrap: wrap;
  }
  .pick-seasons {
    padding: 0;
    border: 0;
    background: none;
    color: var(--fg);
    font: inherit;
    text-decoration: underline;
    text-decoration-style: dotted;
    text-underline-offset: 3px;
    cursor: pointer;
  }
  .seasons {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 6px;
    flex-basis: 100%;
    padding: 4px 0 6px 62px;
  }
  .chip {
    min-width: 34px;
    min-height: 30px;
    padding: 0 10px;
    border: 1px solid var(--line-strong);
    border-radius: 15px;
    background: transparent;
    color: var(--fg);
    font-size: 13px;
    cursor: pointer;
  }
  .chip[aria-pressed='true'] {
    border-color: var(--c);
    background: color-mix(in srgb, var(--c) 25%, transparent);
  }
  .chip:disabled {
    opacity: 0.35;
    cursor: default;
  }
  .hint-s {
    font-size: 13px;
    color: var(--muted);
  }
  .split {
    margin-left: 4px;
  }
  .episodes {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 8px 10px;
    flex-basis: 100%;
    margin: 0;
    padding: 0 0 8px 62px;
  }
  .episodes label {
    display: inline-flex;
    align-items: center;
    gap: 8px;
    font-size: 13px;
  }
  .episodes select {
    max-width: 260px;
    min-height: 30px;
    padding: 0 8px;
    border: 1px solid var(--line-strong);
    border-radius: 8px;
    background: var(--ink);
    color-scheme: dark;
    color: var(--fg);
    font: inherit;
    font-size: 13px;
  }
  .episodes .hint-s {
    flex-basis: 100%;
  }
  .tools {
    display: flex;
    gap: 14px;
  }
  li.chapter-row {
    margin-top: 8px;
    background: transparent;
    border-bottom: 2px solid var(--c);
    border-radius: 0;
  }
  li.chapter-row:first-child {
    margin-top: 0;
  }
  .chapter-row input {
    flex: 1;
    min-width: 0;
    min-height: 36px;
    padding: 0 6px;
    border: 0;
    background: transparent;
    font-family: var(--display);
    font-weight: 800;
    font-size: 17px;
    letter-spacing: 0.06em;
    text-transform: uppercase;
  }
  .link {
    padding: 2px;
    border: 0;
    background: none;
    color: var(--muted);
    font-size: 13px;
    text-decoration: underline;
    text-underline-offset: 3px;
    cursor: pointer;
  }
  .link:hover {
    color: var(--fg);
  }
  ul,
  ol {
    list-style: none;
    margin: 12px 0 0;
    padding: 0;
    display: grid;
    gap: 6px;
  }
  .sub {
    margin: 14px 0 0;
    font-size: 13px;
    color: var(--muted);
  }
  .results {
    max-height: 480px;
    overflow-y: auto;
  }
  .order ol {
    max-height: 560px;
    overflow-y: auto;
  }
  li {
    display: flex;
    align-items: center;
    gap: 10px;
    min-height: 52px;
    padding: 4px 6px;
    border-radius: 6px;
    background: var(--ink-3);
  }
  .order li {
    cursor: grab;
  }
  li.dragging {
    opacity: 0.5;
  }
  li img,
  .ph {
    flex: none;
    width: 30px;
    height: 45px;
    border-radius: 3px;
    object-fit: cover;
    background: var(--ink);
  }
  .num {
    flex: none;
    width: 22px;
    text-align: right;
    color: var(--muted);
    font-variant-numeric: tabular-nums;
    font-size: 13px;
  }
  .what {
    display: grid;
    flex: 1;
    min-width: 0;
  }
  .t {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
  .m {
    font-size: 12px;
    color: var(--muted);
  }
  .add {
    flex: none;
    min-width: 64px;
    min-height: 34px;
    padding: 0 12px;
    border: 1px solid var(--c);
    border-radius: 4px;
    background: transparent;
    color: var(--fg);
    cursor: pointer;
  }
  .add:hover:not(:disabled) {
    background: color-mix(in srgb, var(--c) 25%, transparent);
  }
  .add:disabled {
    border-color: var(--line);
    color: var(--muted);
    cursor: default;
  }
  .no {
    flex: none;
    font-size: 12px;
    color: var(--dim);
  }
  .ctl {
    display: flex;
    flex: none;
    gap: 2px;
  }
  .ctl button {
    width: 32px;
    height: 32px;
    border: 0;
    border-radius: 4px;
    background: transparent;
    color: var(--muted);
    cursor: pointer;
    font-size: 16px;
  }
  .ctl button:hover:not(:disabled) {
    background: var(--ink-2);
    color: var(--fg);
  }
  .ctl button:disabled {
    opacity: 0.3;
    cursor: default;
  }
  .heading {
    display: block;
    min-height: 0;
    margin-top: 10px;
    padding: 6px 2px 2px;
    background: none;
    font-size: 12px;
    font-weight: 600;
    letter-spacing: 0.04em;
    text-transform: uppercase;
    color: var(--muted);
  }
  .heading span {
    margin-left: 6px;
    font-weight: 400;
    letter-spacing: 0;
    text-transform: none;
    color: var(--dim);
  }
  .away img {
    filter: grayscale(0.6);
  }
  .missing {
    color: var(--dim);
  }
  .empty {
    display: block;
    margin: 12px 0 0;
    padding: 10px;
    background: none;
    color: var(--muted);
    font-size: 14px;
  }
  .bar {
    display: flex;
    flex-wrap: wrap;
    gap: 12px 20px;
    align-items: center;
    justify-content: space-between;
    margin-top: 22px;
    padding-top: 18px;
    border-top: 1px solid var(--line);
  }
  .share {
    margin: 18px 0 0;
    font-size: 14px;
    color: var(--muted);
  }
  .share a {
    color: var(--muted);
  }
  .msg {
    color: var(--muted);
  }
  .msg.err {
    color: var(--danger);
  }
  .actions {
    display: flex;
    flex-wrap: wrap;
    gap: 10px;
  }
  .btn.danger {
    border-color: var(--danger);
    color: var(--danger);
  }
  @media (max-width: 760px) {
    .cols {
      grid-template-columns: 1fr;
    }
    .results {
      max-height: 320px;
    }
  }
</style>
