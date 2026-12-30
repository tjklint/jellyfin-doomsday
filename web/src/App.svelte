<script lang="ts">
  import { onDestroy, onMount } from 'svelte';
  import { api, homeUrl, HttpError } from './lib/api';
  import { restoreSession, saveSession, signOut } from './lib/auth';
  import Login from './lib/Login.svelte';
  import NodeCard from './lib/NodeCard.svelte';
  import PathMap from './lib/PathMap.svelte';
  import SaveRoute from './lib/SaveRoute.svelte';
  import RouteEditor from './lib/RouteEditor.svelte';
  import Hero from './lib/Hero.svelte';
  import Ticker from './lib/Ticker.svelte';
  import Chapter from './lib/Chapter.svelte';
  import Finale from './lib/Finale.svelte';
  import PackEmblem from './lib/PackEmblem.svelte';
  import FranchisePicker from './lib/FranchisePicker.svelte';
  import FranchiseBar from './lib/FranchiseBar.svelte';
  import FranchiseBuilder from './lib/FranchiseBuilder.svelte';
  import { themeStyle } from './lib/theme';
  import type { NodeState, PackSummary, PathState, Session } from './lib/types';

  let { embedded = false, pack: initialPack }: { embedded?: boolean; pack?: string } = $props();

  const ROUTE_KEY = 'doomsday_route';
  /** The route someone last had open in each franchise, e.g. doomsday_route:starwars. */
  const packRouteKey = (id: string) => `${ROUTE_KEY}:${id}`;
  const PACK_KEY = 'doomsday_pack';
  const TIP_KEY = 'doomsday_franchise_tip';
  /** Franchises built on the server that this person has already been told about. */
  const SEEN_LOCAL_KEY = 'doomsday_seen_local';
  /** Set by a header button just before it opens the app; read once. */
  const OPEN_KEY = 'doomsday_open';
  /** Fired by the header buttons when the app is already open (see Integrations/header.js). */
  const PACK_EVENT = 'doomsday:pack';

  let session = $state<Session | null>(null);
  let phase = $state<'loading' | 'login' | 'pick' | 'ready' | 'error'>('loading');
  let chosen = $state<string[]>([]);
  /** Owned counts for the picker; null until it has asked for them. */
  let owned = $state<Record<string, number> | null>(null);
  let editing = $state(false);
  /** Franchises the tip tells about; none means no tip. */
  let tip = $state<PackSummary[]>([]);
  let error = $state<string | null>(null);
  let packs = $state<PackSummary[]>([]);
  let packId = $state(stored(PACK_KEY) ?? 'mcu');
  let routeId = $state(readRoute());
  let path = $state<PathState | null>(null);
  let selected = $state<NodeState | null>(null);
  let canRequest = $state(false);
  // What Watch Order puts on Jellyfin's Home screen and header, per person.
  type HomeMode = 'off' | 'latest' | 'all';
  type Placement = 'right' | 'left' | 'drawer';
  let homeMode = $state<HomeMode>('latest');
  let homeFold = $state(false);
  let placement = $state<Placement>('right');
  let homeOpen = $state(false);
  let ordering = $state(false);
  let isAdmin = $state(false);
  let userId = $state<string | null>(null);
  /** The franchise builder, open on a franchise to edit or on a new one (pack null). */
  let building = $state<{ pack: PackSummary | null } | null>(null);

  const pack = $derived(packs.find((p) => p.Id === packId) ?? packs[0]);
  // The person's own order for this franchise, if they made one (route id "mine").
  const ownRoute = $derived(pack?.Routes.find((r) => r.Custom));
  // On its own page, the browser tab names the franchise you're looking at.
  $effect(() => {
    if (!embedded && pack) document.title = `${pack.ShortName ?? pack.Name} · Doomsday`;
  });
  // The chosen franchises, plus the open one if a header link opened one that isn't chosen, in
  // the server's order (by shelf, most popular first) so the bar matches the picker.
  const shown = $derived(packs.filter((p) => p.Id === packId || chosen.includes(p.Id)));
  const nextUp = $derived(path?.Nodes.find((n) => n.Key === path?.NextUpKey));
  // Contiguous runs of the same group (phase) become chapters, in route order.
  const chapters = $derived.by(() => {
    const out: { key: string; title: string; nodes: NodeState[]; offset: number }[] = [];
    path?.Nodes.forEach((node, i) => {
      const title = node.Group ?? 'The saga';
      const last = out[out.length - 1];
      if (last && last.title === title) last.nodes.push(node);
      else out.push({ key: `${title}-${i}`, title, nodes: [node], offset: i });
    });
    return out;
  });

  // A character is "met" once you've watched the title they debut in.
  const heroes = $derived.by(() => {
    const all = (path?.Nodes ?? []).flatMap((n) => (n.Introduces ?? []).map(() => n.Status));
    return { met: all.filter((st) => st === 'watched').length, total: all.length };
  });

  function readRoute(): string {
    return stored(ROUTE_KEY) ?? 'release';
  }

  function stored(key: string): string | null {
    try {
      return localStorage.getItem(key);
    } catch {
      return null;
    }
  }

  function store(key: string, value: string) {
    try {
      localStorage.setItem(key, value);
    } catch {
      /* ignore */
    }
  }

  // A franchise someone asked for: a menu link (mount option), the address (?pack=starwars), or a
  // header button (a one-time note in localStorage).
  function requestedPack(): string | null {
    const open = stored(OPEN_KEY);
    if (open !== null) {
      try {
        localStorage.removeItem(OPEN_KEY);
      } catch {
        /* ignore */
      }
    }
    return initialPack ?? new URLSearchParams(location.search).get('pack') ?? open;
  }

  function onPackEvent(e: Event) {
    const id = (e as CustomEvent<string>).detail;
    if (phase === 'ready' && packs.some((p) => p.Id === id) && id !== packId) void openPack(id);
  }

  onDestroy(() => window.removeEventListener(PACK_EVENT, onPackEvent));

  onMount(async () => {
    window.addEventListener(PACK_EVENT, onPackEvent);
    try {
      session = await restoreSession();
      if (!session) {
        phase = 'login';
        return;
      }
      await loadPacks();
    } catch (e) {
      fail(e);
    }
  });

  async function onSignedIn(s: Session) {
    saveSession(s);
    session = s;
    await loadPacks();
  }

  async function loadPacks() {
    phase = 'loading';
    const token = session!.token;
    const [all, choice] = await Promise.all([api.packs(token), api.franchises(token)]);
    packs = all;
    if (!packs.length) throw new Error('No path packs are installed.');
    // Requests only show up when an admin connected Seerr; a failed check just hides them.
    api.me(token).then(
      (me) => {
        canRequest = me.CanRequest === true;
        isAdmin = me.IsAdmin === true;
        userId = me.UserId;
        homeFold = me.HomeFold === true;
        homeMode = me.HomeMode === 'off' || me.HomeMode === 'all' ? me.HomeMode : 'latest';
        placement = me.HeaderPlacement === 'left' || me.HeaderPlacement === 'drawer' ? me.HeaderPlacement : 'right';
      },
      () => (canRequest = false),
    );
    let migrated = false;
    if (choice.Chosen?.length) {
      chosen = choice.Chosen;
    } else if (packs.length === 1) {
      chosen = [packs[0].Id];
    } else if (stored(ROUTE_KEY) !== null) {
      // Someone who used Doomsday before franchises existed keeps the MCU, and gets a tip instead
      // of the picker.
      chosen = [packs.some((p) => p.Id === 'mcu') ? 'mcu' : packs[0].Id];
      migrated = true;
      api.setFranchises(token, chosen).catch(() => {});
    } else {
      // The first pick starts with the franchises they own ticked, so it needs the counts up front.
      await loadOwned();
      phase = 'pick';
      return;
    }

    // People moved over from 1.x hear about every franchise once; everyone hears about franchises
    // an admin built on the server since they last chose.
    const seen = new Set((stored(SEEN_LOCAL_KEY) ?? '').split(',').filter(Boolean));
    const unchosen = packs.filter((p) => !chosen.includes(p.Id));
    tip = migrated && stored(TIP_KEY) === null ? unchosen : unchosen.filter((p) => p.Local && !seen.has(p.Id));
    const asked = requestedPack();
    const last = stored(PACK_KEY);
    const start = [asked, last].find((id) => id && packs.some((p) => p.Id === id) && (id === asked || chosen.includes(id))) ?? chosen[0];
    await openPack(start);
    phase = 'ready';
  }

  // Counting goes through the library, so only the picker asks for it. It works without the counts.
  async function loadOwned() {
    try {
      owned = await api.owned(session!.token);
    } catch (e) {
      if (e instanceof HttpError && e.status === 401) throw e;
    }
  }

  // Saves one Home-screen or header choice; puts it back if the server says no.
  async function saveHome(change: { Mode?: HomeMode; Fold?: boolean; Placement?: Placement }) {
    const before = { homeMode, homeFold, placement };
    if (change.Mode) homeMode = change.Mode;
    if (change.Fold !== undefined) homeFold = change.Fold;
    if (change.Placement) placement = change.Placement;
    try {
      await api.setHome(session!.token, change);
      // The header script reads this on the page that hosts us; tell it so the button moves now.
      try {
        if (change.Placement) localStorage.setItem('doomsday_place_' + userId, change.Placement);
      } catch {
        /* the next page load reads it from the server */
      }
      if (change.Placement) {
        const moved = new CustomEvent('doomsday:placement', { detail: change.Placement });
        window.dispatchEvent(moved);
        if (window.parent !== window) window.parent.dispatchEvent(new CustomEvent('doomsday:placement', { detail: change.Placement }));
      }
    } catch {
      homeMode = before.homeMode;
      homeFold = before.homeFold;
      placement = before.placement;
    }
  }

  function editFranchises() {
    editing = true;
    loadOwned().catch(fail);
  }

  async function openPack(id: string) {
    packId = id;
    selected = null;
    store(PACK_KEY, id);
    // Back to the route you had open in this franchise, else the last one you picked anywhere.
    const p = packs.find((x) => x.Id === id)!;
    routeId = [stored(packRouteKey(id)), routeId].find((r) => r && p.Routes.some((x) => x.Id === r)) ?? p.Routes[0].Id;
    await loadRoute();
  }

  async function saveChoice(ids: string[]) {
    await api.setFranchises(session!.token, ids);
    chosen = ids;
    editing = false;
    dismissTip();
    if (phase === 'pick' || !ids.includes(packId)) {
      phase = 'loading';
      await openPack(ids[0]);
    }
    phase = 'ready';
  }

  // A franchise was built or edited: show it, and make sure it's among the chosen ones.
  async function afterBuild(id: string) {
    const token = session!.token;
    const [all, choice] = await Promise.all([api.packs(token), api.franchises(token)]);
    packs = all;
    chosen = choice.Chosen?.length ? choice.Chosen : [];
    if (!chosen.includes(id)) {
      chosen = [...chosen, id];
      await api.setFranchises(token, chosen);
    }
    building = null;
    editing = false;
    phase = 'loading';
    // Show the order just made, not whichever route was open last somewhere else.
    const first = all.find((p) => p.Id === id)?.Routes[0]?.Id;
    if (first) store(packRouteKey(id), first);
    await openPack(id);
    phase = 'ready';
  }

  /** Fetches new and changed packs, then shows them in the picker. */
  async function checkPacks(): Promise<string> {
    const token = session!.token;
    const r = await api.checkPacks(token);
    packs = await api.packs(token);
    const said = [
      r.Added.length ? `Added ${r.Added.join(', ')}.` : '',
      r.Updated.length ? `Updated ${r.Updated.join(', ')}.` : '',
      r.Failed.length ? `Couldn’t get ${r.Failed.join(', ')}.` : '',
    ].filter(Boolean);
    return said.length ? said.join(' ') : 'Every pack is up to date.';
  }

  /** Imports a pack file and opens it, like a franchise just built. */
  async function importPack(from: { Url?: string; Json?: string }) {
    const { Id } = await api.importPack(session!.token, from);
    await afterBuild(Id);
  }

  /** Copies the open franchise into one built on this server and opens the builder on the copy. */
  let copying = $state(false);
  async function copyFranchise() {
    if (!session || copying) return;
    copying = true;
    try {
      const { Id } = await api.copyFranchise(session.token, packId);
      await afterBuild(Id);
      const copy = packs.find((p) => p.Id === Id);
      if (copy) building = { pack: copy };
    } finally {
      copying = false;
    }
  }

  async function afterDelete() {
    const gone = building?.pack?.Id;
    building = null;
    packs = await api.packs(session!.token);
    chosen = chosen.filter((id) => id !== gone && packs.some((p) => p.Id === id));
    if (!chosen.length) {
      await loadOwned();
      phase = 'pick';
      return;
    }
    if (packId === gone) await openPack(chosen[0]);
  }

  function dismissTip() {
    tip = [];
    store(TIP_KEY, '1');
    store(SEEN_LOCAL_KEY, packs.filter((p) => p.Local).map((p) => p.Id).join(','));
  }

  async function loadRoute() {
    try {
      path = await api.route(session!.token, packId, routeId);
      error = null;
    } catch (e) {
      fail(e);
    }
  }

  // After saving or deleting their own order: refresh the routes, then show the right one.
  async function afterOrder(saved: boolean) {
    ordering = false;
    const base = ownRoute?.Base;
    packs = await api.packs(session!.token);
    const routes = packs.find((p) => p.Id === packId)?.Routes ?? [];
    const next = saved ? 'mine' : routeId === 'mine' ? (base ?? routes[0]?.Id) : routeId;
    await pickRoute(routes.some((r) => r.Id === next) ? next! : routes[0].Id);
  }

  // Mark a title watched (or take it back), then show the route and the card with the new status.
  async function markWatched(watched: boolean) {
    const key = selected!.Key;
    await api.setWatched(session!.token, packId, key, watched);
    path = await api.route(session!.token, packId, routeId);
    selected = path.Nodes.find((n) => n.Key === key) ?? null;
  }

  // Seerr lookups for the open card, when the server has Seerr set up.
  const requests = $derived.by(() => {
    if (!canRequest || !selected) return undefined;
    const token = session!.token;
    const pack = packId;
    const key = selected.Key;
    return {
      status: () => api.requestStatus(token, pack, key),
      request: () => api.requestTitle(token, pack, key),
    };
  });

  async function pickRoute(id: string) {
    routeId = id;
    selected = null;
    store(ROUTE_KEY, id);
    store(packRouteKey(packId), id);
    await loadRoute();
  }

  function fail(e: unknown) {
    if (e instanceof HttpError && e.status === 401) {
      signOut();
      session = null;
      phase = 'login';
      return;
    }
    error = e instanceof Error ? e.message : String(e);
    phase = 'error';
  }

  function doSignOut() {
    signOut();
    session = null;
    path = null;
    phase = 'login';
  }
</script>

<svelte:window onclick={(e) => !(e.target as HTMLElement)?.closest?.('.homepop') && (homeOpen = false)} onkeydown={(e) => e.key === 'Escape' && (homeOpen = false)} />

<div class="app" class:embedded style={themeStyle(pack?.Theme)}>
  {#if phase === 'login'}
    <Login onsignedin={onSignedIn} />
  {:else if phase === 'error'}
    <section class="message">
      <p class="eyebrow">Doomsday</p>
      <h1>Something went wrong</h1>
      <p>{error}</p>
      <button class="btn" onclick={() => location.reload()}>Try again</button>
    </section>
  {:else if building && session}
    <FranchiseBuilder
      token={session.token}
      userId={userId ?? session.userId ?? ''}
      pack={building.pack}
      onsaved={(id) => afterBuild(id).catch(fail)}
      ondeleted={() => afterDelete().catch(fail)}
      oncancel={() => (building = null)}
    />
  {:else if phase === 'pick' || editing}
    <FranchisePicker
      {packs}
      {owned}
      chosen={editing ? chosen : null}
      onsave={saveChoice}
      oncancel={editing ? () => (editing = false) : undefined}
      onbuild={isAdmin ? () => (building = { pack: null }) : undefined}
      oncheck={isAdmin ? checkPacks : undefined}
      onimport={isAdmin ? importPack : undefined}
    />
  {:else if phase === 'loading' || !path || !pack}
    <section class="message" aria-busy="true">
      <p class="loading">Loading your path</p>
    </section>
  {:else}
    {#if !embedded}
      <nav class="brandbar">
        <span class="lead">
          <a class="home" href={homeUrl()} title="Back to Jellyfin's home screen"><span aria-hidden="true">←</span> Jellyfin</a>
          <span class="brand"><PackEmblem emblem="mask" color="var(--red)" size={26} />Doomsday</span>
        </span>
        {#if session?.userName}
          <button class="who" onclick={doSignOut} title="Sign out">{session.userName}</button>
        {/if}
      </nav>
    {/if}

    <Hero packName={pack.Name} {path} {nextUp} {heroes} onopen={(n) => (selected = n)} />

    <div class="page">
      {#if packs.length > 1}
        <FranchiseBar packs={shown} current={packId} onpick={(id) => openPack(id)} onedit={editFranchises} />
      {/if}
      {#if tip.length}
        <div class="tip" role="status">
          <span><strong>{tip.every((p) => p.Local) ? 'New on this server:' : 'New:'}</strong> {tip.map((p) => p.ShortName).join(', ')}.</span>
          <button class="btn" onclick={() => { dismissTip(); editFranchises(); }}>Choose franchises</button>
          <button class="close" aria-label="Dismiss" onclick={dismissTip}>×</button>
        </div>
      {/if}
      {#if path.Finale}
        <Ticker finale={path.Finale} />
      {/if}

      <div class="controls">
        <div class="routes" role="tablist" aria-label="Routes">
          {#each pack.Routes as r (r.Id)}
            <button role="tab" class:active={r.Id === routeId} class:own={r.Custom} aria-selected={r.Id === routeId} onclick={() => pickRoute(r.Id)} title={r.Custom ? 'Your own order' : r.Description}>
              <span class="r-name">{#if r.Custom}<svg class="pen" viewBox="0 0 16 16" width="14" height="14" aria-hidden="true"><path d="M2 14l1-4 8-8 3 3-8 8zM10 3l3 3" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linejoin="round" /></svg>{/if}{r.Name}</span>
              <span class="r-count">{r.Count}</span>
            </button>
          {/each}
        </div>
        <div class="actions">
          <div class="homepop">
            <button class="btn compact" aria-expanded={homeOpen} aria-haspopup="true" onclick={() => (homeOpen = !homeOpen)} title="Choose what Watch Order puts on Jellyfin's Home screen and header">
              <svg viewBox="0 0 20 20" width="16" height="16" aria-hidden="true"><path d="M3 9.5L10 3l7 6.5V17h-4.5v-5h-5v5H3z" fill="none" stroke="currentColor" stroke-width="2" stroke-linejoin="round" /></svg>
              Home screen
            </button>
            {#if homeOpen}
              <div class="panel" role="group" aria-label="Home screen">
                <div class="switch" role="group" aria-label="Tiles on the Jellyfin Home screen">
                  <span>Tiles</span>
                  <button class:active={homeMode === 'off'} aria-pressed={homeMode === 'off'} onclick={() => saveHome({ Mode: 'off' })}>Off</button>
                  <button class:active={homeMode === 'latest'} aria-pressed={homeMode === 'latest'} onclick={() => saveHome({ Mode: 'latest' })}>Latest</button>
                  <button class:active={homeMode === 'all'} aria-pressed={homeMode === 'all'} onclick={() => saveHome({ Mode: 'all' })}>All</button>
                </div>
                <p class="hint">Latest shows one tile, for the franchise you played most recently.</p>
                <div class="switch" class:dim={homeMode === 'off'} role="group" aria-label="Hide Jellyfin's own duplicate cards">
                  <span>Fold duplicates</span>
                  <button class:active={!homeFold} aria-pressed={!homeFold} disabled={homeMode === 'off'} onclick={() => saveHome({ Fold: false })}>Off</button>
                  <button class:active={homeFold} aria-pressed={homeFold} disabled={homeMode === 'off'} onclick={() => saveHome({ Fold: true })}>On</button>
                </div>
                <p class="hint">Hides Jellyfin's own Continue Watching and Next Up cards for titles a tile already covers.</p>
                <div class="switch" role="group" aria-label="Where the Watch Order button goes">
                  <span>Header button</span>
                  <button class:active={placement === 'right'} aria-pressed={placement === 'right'} onclick={() => saveHome({ Placement: 'right' })}>Right</button>
                  <button class:active={placement === 'left'} aria-pressed={placement === 'left'} onclick={() => saveHome({ Placement: 'left' })}>Left</button>
                  <button class:active={placement === 'drawer'} aria-pressed={placement === 'drawer'} onclick={() => saveHome({ Placement: 'drawer' })}>Menu</button>
                </div>
                <p class="hint">Right is before your user icon, Left is next to the menu button, Menu moves it into the left-hand menu.</p>
              </div>
            {/if}
          </div>
          <button class="btn compact" onclick={() => (ordering = true)} title="Put this franchise in the order you want to watch it">
            <svg viewBox="0 0 20 20" width="16" height="16" aria-hidden="true"><path d="M6 3v14M3 14l3 3 3-3M14 17V3M11 6l3-3 3 3" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" /></svg>
            {ownRoute ? 'Edit my order' : 'Make my own order'}
          </button>
          {#if isAdmin && pack.Local}
            <button class="btn compact" onclick={() => (building = { pack })} title="Change this franchise's titles, order, name or look">
              <svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true"><path d="M2 14l1-4 8-8 3 3-8 8zM10 3l3 3" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linejoin="round" /></svg>
              Edit franchise
            </button>
          {/if}
          {#if isAdmin}
            <button class="btn compact" onclick={() => copyFranchise().catch(fail)} disabled={copying} title="Make your own copy of this franchise to change: titles, names, order and look">
              <svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true"><rect x="5" y="5" width="9" height="9" rx="1.5" fill="none" stroke="currentColor" stroke-width="1.8" /><path d="M3 11V3.5A1.5 1.5 0 0 1 4.5 2H11" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" /></svg>
              {copying ? 'Copying…' : 'Make a copy'}
            </button>
          {/if}
          <SaveRoute token={session!.token} {packId} {routeId} owned={path.Progress.Owned} custom={path.Route.Custom === true} />
        </div>
      </div>

      <section class="board" aria-label="Map">
        {#each chapters as ch, ci (ch.key)}
          <Chapter index={ci} title={ch.title} nodes={ch.nodes} onselect={(n) => (selected = n)} />
          <PathMap
            nodes={ch.nodes}
            offset={ch.offset}
            nextUpKey={path.NextUpKey}
            selectedKey={selected?.Key}
            continues={ci < chapters.length - 1 || !!path.Finale}
            onselect={(n) => (selected = n)}
          />
        {/each}
        {#if path.Finale}
          <Finale finale={path.Finale} characters={path.FinaleIntroduces ?? []} />
        {/if}
      </section>
    </div>

    {#if ordering}
      <RouteEditor
        token={session!.token}
        {pack}
        startFrom={routeId === 'mine' ? (ownRoute?.Base ?? pack.Routes[0].Id) : routeId}
        custom={ownRoute}
        onsaved={() => afterOrder(true)}
        ondeleted={() => afterOrder(false)}
        onclose={() => (ordering = false)}
      />
    {/if}

    {#if selected}
      <NodeCard node={selected} onclose={() => (selected = null)} onmark={markWatched} {requests} />
    {/if}
  {/if}
</div>

<style>
  .app {
    position: relative;
    min-height: 100vh;
    isolation: isolate;
    background: var(--ink);
  }
  .app.embedded {
    min-height: 0;
    border-radius: 8px;
    overflow: hidden;
  }
  /* Room for the brand bar above the hero's first line on the standalone page. */
  .app:not(.embedded) :global(.hero) {
    padding-top: calc(clamp(28px, 6vw, 64px) + 44px);
  }
  .brandbar {
    position: absolute;
    z-index: 3;
    top: 0;
    left: 0;
    right: 0;
    display: flex;
    align-items: center;
    justify-content: space-between;
    padding: max(16px, env(safe-area-inset-top)) max(20px, 4vw) 0;
  }
  .brand {
    display: inline-flex;
    align-items: center;
    gap: 10px;
    font-family: var(--display);
    font-weight: 800;
    font-size: 22px;
    letter-spacing: 0.32em;
    text-transform: uppercase;
  }
  .lead {
    display: inline-flex;
    align-items: center;
    gap: 18px;
    min-width: 0;
  }
  .home {
    flex: none;
    border: 1px solid var(--line-strong);
    background: rgba(10, 10, 11, 0.5);
    border-radius: 4px;
    padding: 6px 12px;
    color: var(--muted);
    text-decoration: none;
    font-size: 13px;
    backdrop-filter: blur(6px);
  }
  .home:hover,
  .home:focus-visible {
    color: var(--fg);
    border-color: var(--red);
  }
  .who {
    border: 1px solid var(--line-strong);
    background: rgba(10, 10, 11, 0.5);
    border-radius: 4px;
    padding: 6px 12px;
    color: var(--muted);
    cursor: pointer;
    font-size: 13px;
    backdrop-filter: blur(6px);
  }
  .page {
    max-width: 1180px;
    margin: 0 auto;
    padding: 26px max(18px, env(safe-area-inset-right)) 72px max(18px, env(safe-area-inset-left));
    display: grid;
    /* minmax(0, …) so no child's minimum width can stretch the page past the screen */
    grid-template-columns: minmax(0, 1fr);
    gap: 26px;
  }
  .controls {
    container: controls / inline-size;
    display: flex;
    align-items: flex-end;
    justify-content: space-between;
    gap: 14px 24px;
    flex-wrap: wrap;
    border-bottom: 1px solid var(--line);
  }
  .routes {
    display: flex;
    gap: 26px;
    max-width: 100%;
    overflow-x: auto;
    scrollbar-width: none;
  }
  .routes button {
    flex: none;
    display: inline-flex;
    align-items: baseline;
    gap: 8px;
    padding: 0 0 12px;
    border: 0;
    border-bottom: 3px solid transparent;
    margin-bottom: -1px;
    background: none;
    color: var(--dim);
    cursor: pointer;
    transition: color 0.15s ease, border-color 0.15s ease;
  }
  .routes button:hover {
    color: var(--muted);
  }
  .routes button.active {
    color: var(--fg);
    border-bottom-color: var(--red);
  }
  .r-name {
    font-family: var(--display);
    font-weight: 800;
    font-size: 22px;
    letter-spacing: 0.06em;
    text-transform: uppercase;
  }
  .r-name .pen {
    margin-right: 6px;
    vertical-align: -1px;
    color: var(--red);
  }
  .actions {
    display: flex;
    align-items: center;
    gap: 8px;
    flex-wrap: wrap;
    padding-bottom: 12px;
  }
  /* The buttons beside the routes: smaller than the page's main ones. */
  .homepop {
    position: relative;
  }
  .homepop .panel {
    position: absolute;
    z-index: 20;
    top: calc(100% + 8px);
    left: 0;
    width: min(340px, calc(100vw - 32px));
    display: grid;
    gap: 6px;
    padding: 14px;
    border-radius: 12px;
    background: #141416;
    border: 1px solid rgba(255, 255, 255, 0.14);
    box-shadow: 0 12px 32px rgba(0, 0, 0, 0.5);
  }
  .homepop .switch {
    display: flex;
    align-items: center;
    gap: 6px;
  }
  .homepop .switch span {
    flex: 1;
    font-size: 14px;
    font-weight: 650;
  }
  .homepop .switch button {
    min-height: 32px;
    padding: 0 12px;
    border-radius: 999px;
    border: 1px solid rgba(255, 255, 255, 0.18);
    background: transparent;
    color: inherit;
    font: inherit;
    font-size: 13px;
    cursor: pointer;
  }
  .homepop .switch button.active {
    background: var(--red);
    border-color: var(--red);
    color: #fff;
  }
  .homepop .switch button:disabled {
    opacity: 0.45;
    cursor: default;
  }
  .homepop .hint {
    margin: 0 0 8px;
    font-size: 12px;
    opacity: 0.65;
  }
  .homepop .dim {
    opacity: 0.6;
  }
  .actions .compact {
    min-height: 36px;
    padding: 0 14px;
    font-size: 14px;
  }
  .r-count {
    font-size: 12px;
    font-weight: 650;
    font-variant-numeric: tabular-nums;
  }
  .controls :global(.playlist) {
    padding-bottom: 12px;
  }
  .actions :global(.save) {
    flex: 1 1 auto;
  }
  /* Narrow: the three routes share the full width instead of scrolling sideways. */
  @container controls (max-width: 680px) {
    .routes {
      width: 100%;
      gap: 10px;
    }
    .routes button {
      flex: 1 1 0;
      min-width: 0;
      justify-content: center;
    }
    .r-name {
      font-size: 16px;
      line-height: 1.05;
      text-align: center;
      white-space: normal;
      text-wrap: balance;
    }
    .r-count {
      display: none;
    }
  }
  .tip {
    display: flex;
    align-items: center;
    flex-wrap: wrap;
    gap: 10px 16px;
    padding: 12px 14px 12px 16px;
    border: 1px solid var(--line-strong);
    border-left: 3px solid var(--red);
    border-radius: var(--radius);
    background: var(--ink-2);
  }
  .tip span {
    flex: 1 1 240px;
    color: var(--muted);
  }
  .tip strong {
    color: var(--fg);
  }
  .tip .close {
    border: 0;
    background: none;
    color: var(--muted);
    font-size: 22px;
    line-height: 1;
    cursor: pointer;
  }
  .board {
    position: relative;
    display: grid;
    grid-template-columns: minmax(0, 1fr);
  }
  .message {
    display: grid;
    justify-items: center;
    gap: 10px;
    max-width: 420px;
    margin: 0 auto;
    padding: 22vh 18px;
    text-align: center;
    color: var(--muted);
  }
  .message h1 {
    margin: 0;
    font-family: var(--display);
    font-weight: 800;
    text-transform: uppercase;
    color: var(--fg);
  }
  .loading {
    font-family: var(--display);
    font-weight: 800;
    font-size: 20px;
    letter-spacing: 0.24em;
    text-transform: uppercase;
    animation: breathe 1.4s ease-in-out infinite;
  }
  @keyframes breathe {
    50% {
      opacity: 0.35;
    }
  }
</style>
