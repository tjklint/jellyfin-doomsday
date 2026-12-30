// Adds Doomsday buttons to the Jellyfin web app's header: the main "Doomsday" button and any
// franchise buttons an admin switched on. Injected into index.html through the File Transformation
// plugin; the server fills in IN_APP (whether Plugin Pages hosts the page) and BUTTONS.
(function () {
  'use strict';
  var IN_APP = __IN_APP__;
  // [{ pack: null | "starwars", label, accent: "#rrggbb", emblem }]
  var BUTTONS = __BUTTONS__;
  var ROUTE = '#/userpluginsettings.html?pageUrl=/Doomsday/embed';
  var PACK_KEY = 'doomsday_pack';
  // Read once by the app on its next start, so a franchise button opens that franchise.
  var OPEN_KEY = 'doomsday_open';
  var MASK =
    '<svg viewBox="0 0 64 64" aria-hidden="true"><path fill="currentColor" fill-rule="evenodd" d="' +
    'M32 2C17 2 8 13 7 28L6 47C10 55 20 61 32 62C44 61 54 55 58 47L57 28C56 13 47 2 32 2Z' +
    'M32 10C22 10 16 17 15.5 27L15.5 43C18 50 25 54.5 32 55.5C39 54.5 46 50 48.5 43L48.5 27C48 17 42 10 32 10Z"/>' +
    '<path fill="currentColor" fill-rule="evenodd" d="' +
    'M32 13.5C24.5 13.5 19.5 19 19.5 27L19.5 41.5C21.5 47.5 26.5 51 32 52C37.5 51 42.5 47.5 44.5 41.5L44.5 27C44.5 19 39.5 13.5 32 13.5Z' +
    'M21.5 25.5L29.5 27.5L29.5 30.5L22 29.5Z M42.5 25.5L34.5 27.5L34.5 30.5L42 29.5Z' +
    'M29 32L30.2 32L30.6 40L29.4 40Z M35 32L33.8 32L33.4 40L34.6 40Z M25 42H39V44H25Z M26.5 46H37.5V48H26.5Z"/></svg>';

  var PLAY = '<svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="11" fill="currentColor" opacity=".18"/><path fill="currentColor" d="M9 6.5v11l9-5.5z"/></svg>';

  // Nothing to do without buttons, unless menu links (Plugin Pages) may need rescuing.
  if (!BUTTONS.length && !IN_APP) return;

  var css =
    '.doomsdayHeaderButtons{display:inline-flex;align-self:center;align-items:center;flex:none;gap:.4em;margin-right:.4em}' +
    '.doomsdayHeaderButton{--c:#5ce39a;display:inline-flex;align-items:center;flex:none;gap:.45em;padding:0 .8em 0 .55em;' +
    'height:2.2em;border-radius:999px;color:var(--c);text-decoration:none;font-weight:700;letter-spacing:.08em;' +
    'text-transform:uppercase;font-size:.85em;border:1px solid color-mix(in srgb,var(--c) 45%,transparent);' +
    'background:rgba(7,10,12,.55);transition:background .15s,border-color .15s}' +
    '.doomsdayHeaderButton:hover,.doomsdayHeaderButton:focus-visible,.doomsdayHeaderButton.active{' +
    'background:color-mix(in srgb,var(--c) 16%,transparent);border-color:var(--c)}' +
    '.doomsdayHeaderButton svg,.doomsdayHeaderButton i{width:1.45em;height:1.45em;flex:none;' +
    'filter:drop-shadow(0 0 4px color-mix(in srgb,var(--c) 60%,transparent))}' +
    '.doomsdayHeaderButton i{background:currentColor;-webkit-mask:var(--m) center/contain no-repeat;mask:var(--m) center/contain no-repeat}' +
    // Icon-only franchise buttons when there are several, or on narrower screens; the name stays as a tooltip.
    '.doomsdayHeaderButtons.compact .doomsdayHeaderButton[data-pack]{padding:0;width:2.2em;justify-content:center}' +
    '.doomsdayHeaderButtons.compact .doomsdayHeaderButton[data-pack] span{display:none}' +
    '@media (max-width:1100px){.doomsdayHeaderButton[data-pack]{padding:0;width:2.2em;justify-content:center}.doomsdayHeaderButton[data-pack] span{display:none}}' +
    '@media (max-width:600px){.doomsdayHeaderButton{padding:0 .45em}.doomsdayHeaderButton span{display:none}}' +
    '.doomsdayFolded{display:none!important}' +
    '.doomsdayPlay{display:inline-flex;flex:none;cursor:pointer;border-radius:50%;transition:transform .12s}' +
    '.doomsdayPlay:hover{transform:scale(1.18)}.doomsdayPlay.busy{animation:ddpulse 1s ease-in-out infinite}' +
    '@keyframes ddpulse{50%{opacity:.35}}' +
    // Keep Jellyfin's page backdrop (and add-on backdrops) from showing behind the Watch Order page.
    'body.doomsdayOpen .backdropContainer,body.doomsdayOpen .backgroundContainer,body.doomsdayOpen #backdropContainer{display:none!important}' +
    'body.doomsdayOpen,body.doomsdayOpen .skinBody,body.doomsdayOpen .mainAnimatedPages,body.doomsdayOpen .page{background:#0a0a0b!important;background-image:none!important}' +
    '.doomsdayHomeTag{position:absolute;right:.6em;top:.6em;z-index:1;pointer-events:none;padding:.15em .6em;border-radius:999px;font-size:.78em;font-weight:700;' +
    'letter-spacing:.06em;text-transform:uppercase;color:#5ce39a;background:rgba(7,10,12,.78);border:1px solid rgba(92,227,154,.5)}';

  // More than two franchise buttons don't fit with their names next to Jellyfin's own icons.
  var ADMIN = /^#!?\/(dashboard|configurationpage|metadata|addplugin|plugins|availableplugins|networking|playback|wizard|serveractivity|log|tasks|scheduledtasks|devices|users|userprofiles|useredit|library|librarysettings|edititemmetadata|encodingsettings|apikeys|branding|notificationsettings|dlnasettings|livetvsettings)/i;
  var COMPACT = BUTTONS.filter(function (b) { return b.pack; }).length > 2;

  function url(path) {
    return window.ApiClient ? window.ApiClient.getUrl(path) : '../' + path;
  }

  // Set when Jellyfin answered "Page not found" for Plugin Pages' route: Plugin Pages is installed
  // on the server, but this browser is running a cached copy of the web app from before it was.
  var NO_PAGES_KEY = 'doomsday_no_plugin_pages';

  function standalone(pack) {
    return url('Doomsday/') + (pack ? '?pack=' + encodeURIComponent(pack) : '');
  }

  function inApp() {
    if (!IN_APP) return false;
    try {
      return sessionStorage.getItem(NO_PAGES_KEY) !== '1';
    } catch (e) {
      return true;
    }
  }

  function href(b) {
    return inApp() ? ROUTE : standalone(b.pack);
  }

  // If Jellyfin shows its not-found page for a Doomsday link (ours or Plugin Pages' menu link),
  // open the standalone page instead, on the same franchise, and link there from now on.
  function rescue() {
    var m = location.hash.match(/[?&]pageUrl=\/Doomsday\/embed(?:\?pack=([a-z0-9-]+))?/);
    if (!m || !document.getElementById('fallbackPage')) return false;
    try {
      sessionStorage.setItem(NO_PAGES_KEY, '1');
    } catch (e) {
      /* the redirect still works */
    }
    location.replace(standalone(m[1] || stored(PACK_KEY)));
    return true;
  }

  function stored(key) {
    try {
      return localStorage.getItem(key);
    } catch (e) {
      return null;
    }
  }

  function open(b) {
    if (!b.pack) return;
    try {
      localStorage.setItem(PACK_KEY, b.pack);
      localStorage.setItem(OPEN_KEY, b.pack);
    } catch (e) {
      /* the app falls back to your first franchise */
    }
    // Already on the page: the app switches without a reload.
    window.dispatchEvent(new CustomEvent('doomsday:pack', { detail: b.pack }));
  }

  function make(b) {
    var a = document.createElement('a');
    a.className = 'doomsdayHeaderButton';
    a.title = b.label;
    a.style.setProperty('--c', b.accent);
    if (b.pack) {
      a.dataset.pack = b.pack;
      a.innerHTML = '<i aria-hidden="true"></i><span></span>';
      a.querySelector('i').style.setProperty('--m', 'url("' + url('Doomsday/emblems/' + encodeURIComponent(b.emblem) + '.svg') + '")');
    } else {
      a.innerHTML = '<b class="doomsdayPlay" role="button" aria-label="Play what\'s next" title="Play what\'s next">' + PLAY + '</b><span></span>';
      a.querySelector('.doomsdayPlay').addEventListener('click', function (e) {
        e.preventDefault();
        e.stopPropagation();
        playNext(e.currentTarget, a);
      });
    }
    a.querySelector('span').textContent = b.label;
    a.addEventListener('click', function () {
      open(b);
    });
    return a;
  }

  // Where the person wants the buttons: "right" (before the user menu, the default), "left" (next to
  // the menu button) or "drawer" (links in the left-hand menu instead). Saved on the server, from the
  // Home screen popover on the Watch Order page, and kept here per user so the button doesn't jump on load.
  var PLACE_KEY = 'doomsday_place_';
  var placement = 'right';
  var placementUser = null;

  function cleanPlacement(v) {
    return v === 'left' || v === 'drawer' ? v : 'right';
  }

  function loadPlacement() {
    var c = window.ApiClient;
    var uid = c && c.getCurrentUserId && c.getCurrentUserId();
    if (!uid || uid === placementUser) return;
    placementUser = uid;
    placement = cleanPlacement(stored(PLACE_KEY + uid));
    c.ajax({ url: c.getUrl('Doomsday/api/me'), type: 'GET', dataType: 'json' }).then(function (me) {
      var v = cleanPlacement(me && me.HeaderPlacement);
      try { localStorage.setItem(PLACE_KEY + uid, v); } catch (e) { /* just not cached */ }
      if (v !== placement) { placement = v; ensure(); }
    }).catch(function () { /* keep what we have */ });
  }

  window.addEventListener('doomsday:placement', function (e) {
    placement = cleanPlacement(e.detail);
    ensure();
  });

  // The classic web app's left-hand menu; null when this layout has none we know how to add to.
  function drawerList() {
    return document.querySelector('.mainDrawer-scrollContainer .scrollContainer, .mainDrawer .scrollContainer');
  }

  // Where the buttons go in the header: before the user menu in the app bar (the default layout in
  // 12.x) or at the start of the classic header's right side; "left" puts them next to the menu button.
  function slot() {
    if (placement === 'left') {
      var bar = document.querySelector('.MuiAppBar-root .MuiToolbar-root');
      if (bar && bar.firstElementChild) {
        return { parent: bar, before: bar.firstElementChild.nextSibling };
      }
      var left = document.querySelector('.skinHeader .headerLeft');
      if (left && left.offsetParent !== null) {
        return { parent: left, before: null };
      }
    }
    var user = document.querySelector('.MuiAppBar-root [aria-controls="app-user-menu"]');
    if (user && user.parentElement && user.parentElement.parentElement) {
      return { parent: user.parentElement.parentElement, before: user.parentElement };
    }
    var right = document.querySelector('.skinHeader .headerRight');
    return right && right.offsetParent !== null ? { parent: right, before: right.firstChild } : null;
  }

  // "drawer": one link per button in the left-hand menu, after Home. Returns false when there is no menu.
  function syncDrawer(show) {
    var list = drawerList();
    var links = document.querySelectorAll('.doomsdayDrawerLink');
    if (!show || !list) {
      Array.prototype.forEach.call(links, function (a) { a.remove(); });
      return show && !!list;
    }
    var after = list.querySelector('a.navMenuOption');
    BUTTONS.forEach(function (b, i) {
      var a = links[i];
      if (!a) {
        // A copy of Home's own entry, so spacing and hover match the theme, with our icon and label.
        a = after ? after.cloneNode(true) : document.createElement('a');
        a.className = (after ? after.className.replace(/\b(navMenuOption-selected|lnkMediaFolder)\b/g, '') : 'navMenuOption') + ' doomsdayDrawerLink';
        a.removeAttribute('id');
        a.removeAttribute('data-itemid');
        a.innerHTML = '<span class="material-icons navMenuOptionIcon" aria-hidden="true">play_circle</span><span class="navMenuOptionText"></span>';
        if (after) {
          var icon = after.querySelector('.navMenuOptionIcon');
          if (icon) a.querySelector('.navMenuOptionIcon').className = icon.className.replace(/\b(home|play_circle)\b/g, '').trim();
        }
        a.querySelector('.navMenuOptionText').textContent = b.label;
        a.addEventListener('click', function () { open(b); });
        if (after && after.parentNode) after.parentNode.insertBefore(a, after.nextSibling);
        else list.insertBefore(a, list.firstChild);
        after = a;
      }
      a.href = href(b);
    });
    return true;
  }

  // Plays what's next in the franchise route used most recently (the part-watched one first).
  function playNext(el, link) {
    var c = window.ApiClient;
    if (!c || el.classList.contains('busy')) return;
    el.classList.add('busy');
    var done = function (ok) {
      el.classList.remove('busy');
      if (!ok) location.href = link.href;
    };
    var cards = homeCards && homeCards.length ? Promise.resolve(homeCards) : c.ajax({ url: c.getUrl('Doomsday/api/me/home', { forPlay: true }), type: 'GET', dataType: 'json' });
    cards.then(function (list) {
      list = Array.isArray(list) ? list : [];
      var card = list.filter(function (x) { return x.Kind === 'continue'; })[0] || list[0];
      if (!card) return done(false);
      return playItem(card.ItemId).then(done);
    }).catch(function () { done(false); });
  }

  function playItem(id) {
    var c = window.ApiClient;
    var uid = c.getCurrentUserId();
    return c.getItem(uid, id).then(function (item) {
      if (item.Type === 'Series') {
        return c.getItems(uid, { ParentId: id, Recursive: true, IncludeItemTypes: 'Episode', Filters: 'IsResumable', SortBy: 'DatePlayed', SortOrder: 'Descending', Fields: 'UserData' }).then(function (r) {
          if (r.Items && r.Items.length) return r.Items[0];
          return c.getItems(uid, { ParentId: id, Recursive: true, IncludeItemTypes: 'Episode', Filters: 'IsUnplayed', SortBy: 'ParentIndexNumber,IndexNumber', SortOrder: 'Ascending', Limit: 1, Fields: 'UserData' }).then(function (u) { return u.Items && u.Items[0]; });
        });
      }
      return item;
    }).then(function (target) {
      if (!target) return false;
      var ticks = (target.UserData && target.UserData.PlaybackPositionTicks) || 0;
      return c.ajax({ url: c.getUrl('Sessions', { DeviceId: c.deviceId() }), type: 'GET', dataType: 'json' }).then(function (ss) {
        var sid = Array.isArray(ss) && ss[0] && ss[0].Id;
        if (!sid) return false;
        // Accepted means playback is starting; a slow transcode must not trigger the item-page fallback.
        return c.ajax({ url: c.getUrl('Sessions/' + sid + '/Playing', { playCommand: 'PlayNow', itemIds: target.Id, startPositionTicks: ticks }), type: 'POST' }).then(function () { return true; });
      });
    }).catch(function () { return false; });
  }

  function ensure() {
    document.body.classList.toggle('doomsdayOpen', location.hash.indexOf('pageUrl=/Doomsday/') !== -1);
    if (IN_APP && rescue()) return;
    if (!BUTTONS.length) return;
    loadPlacement();
    // In the menu instead of the header, unless this layout has no menu we can add to.
    var inMenu = syncDrawer(placement === 'drawer');
    var target = slot();
    if (!target) return;
    var group = document.querySelector('.doomsdayHeaderButtons');
    if (!group) {
      group = document.createElement('span');
      group.className = 'doomsdayHeaderButtons' + (COMPACT ? ' compact' : '');
      BUTTONS.forEach(function (b) {
        group.appendChild(make(b));
      });
    }
    if (group.parentElement !== target.parent) {
      target.parent.insertBefore(group, target.before);
    }
    // Not on admin screens (dashboard, plugin settings, metadata manager): the buttons only add clutter there.
    group.style.display = ADMIN.test(location.hash) || inMenu ? 'none' : '';
    var onPage = inApp() && location.hash.indexOf('pageUrl=/Doomsday/') !== -1;
    var current = stored(PACK_KEY);
    var packActive = false;
    // Only our own buttons: other plugins (Jellyfin Enhanced's tray) can end up inside the group,
    // and counting their elements would shift every index past the end of BUTTONS.
    var own = Array.prototype.filter.call(group.children, function (el) {
      return el.classList.contains('doomsdayHeaderButton');
    });
    own.forEach(function (a, i) {
      var b = BUTTONS[i];
      if (!b) return;
      a.href = href(b);
      var active = onPage && !!b.pack && b.pack === current;
      packActive = packActive || active;
      a.classList.toggle('active', active);
    });
    // The main button lights up when the page is open on a franchise without its own button.
    own.forEach(function (a, i) {
      if (BUTTONS[i] && !BUTTONS[i].pack) a.classList.toggle('active', onPage && !packActive);
    });
  }


  // ---- Home screen: one "next in this franchise" card per franchise, in Continue Watching / Next Up ----
  var HOME_HASH = /^#!?\/home(\.html)?(\?|$)/i;
  var homeCards = null; // null = not loaded yet, [] = nothing to show
  var homeLoading = false;
  var homeLoadedAt = 0;
  var homeLogged = false;
  var homeRetry = false;
  var homeChecked = false;
  var homeEnteredAt = Date.now();

  function homeCacheKey() {
    try { return 'doomsday_home_' + window.ApiClient.getCurrentUserId(); } catch (e) { return null; }
  }

  function loadHome() {
    if (homeLoading || !window.ApiClient) return;
    if (homeCards && Date.now() - homeLoadedAt < 60000) return;
    // Show the last answer at once (it is refreshed right behind it), so the tile doesn't wait for the server.
    var key = homeCacheKey();
    if (homeCards === null && key) {
      try {
        var saved = JSON.parse(sessionStorage.getItem(key) || 'null');
        if (Array.isArray(saved)) {
          homeCards = saved;
          ensureHome();
        }
      } catch (e) { /* no saved answer */ }
    }
    homeLoading = true;
    window.ApiClient.ajax({ url: window.ApiClient.getUrl('Doomsday/api/me/home'), type: 'GET', dataType: 'json' })
      .then(function (cards) {
        homeCards = Array.isArray(cards) ? cards : [];
        homeLoadedAt = Date.now();
        homeLoading = false;
        try { if (key) sessionStorage.setItem(key, JSON.stringify(homeCards)); } catch (e) { /* storage full or blocked */ }
        ensureHome();
      })
      .catch(function () {
        homeCards = homeCards || [];
        homeLoadedAt = Date.now();
        homeLoading = false;
      });
  }

  function t(key, fallback) {
    try {
      var v = window.Globalize && window.Globalize.translate(key);
      return v && v !== key ? v : fallback;
    } catch (e) {
      return fallback;
    }
  }

  function esc(v) {
    var d = document.createElement('div');
    d.textContent = v == null ? '' : String(v);
    return d.innerHTML;
  }

  function homeCardHtml(c) {
    var id = encodeURIComponent(c.ItemId);
    var href = '#/details?id=' + id;
    var img = window.ApiClient.getUrl('Items/' + id + '/Images/Backdrop') + '?fillWidth=640&quality=85';
    var thumb = window.ApiClient.getUrl('Items/' + id + '/Images/Primary') + '?fillWidth=640&quality=85';
    var bar = c.Percent != null
      ? '<div class="innerCardFooter fullInnerCardFooter innerCardFooterClear"><div class="itemProgressBar"><div class="itemProgressBarForeground" style="width:' + Math.max(3, c.Percent) + '%"></div></div></div>'
      : '';
    var tag = c.Kind === 'continue' ? 'Continue' : 'Next up';
    return (
      '<div class="card overflowBackdropCard card-hoverable doomsdayHomeCard" data-doomsday-kind="' + esc(c.Kind) + '">' +
      '<div class="cardBox cardBox-bottompadded">' +
      '<div class="cardScalable"><div class="cardPadder cardPadder-overflowBackdrop"></div>' +
      '<a class="cardImageContainer cardContent itemAction" href="' + href + '" aria-label="' + esc(c.Title) + '" ' +
      'style="background-image:url(\'' + img + '\'),url(\'' + thumb + '\');background-size:cover;background-position:center"></a>' +
      '<div class="cardOverlayContainer itemAction" data-action="link"><span class="doomsdayHomeTag">' + esc(tag) + ' · ' + esc(c.PackName) + '</span>' +
      // The same play button Jellyfin puts on its own cards, so the theme styles it alike.
      '<button is="paper-icon-button-light" class="cardOverlayButton cardOverlayButton-hover itemAction paper-icon-button-light cardOverlayFab-primary" data-action="resume" title="Play" aria-label="Play ' + esc(c.Title) + '"><span class="material-icons cardOverlayButtonIcon cardOverlayButtonIcon-hover play_arrow" aria-hidden="true"></span></button></div>' +
      bar +
      '</div>' +
      '<div class="cardText cardTextCentered cardText-first"><bdi><a class="itemAction textActionButton" href="' + href + '">' + esc(c.Title) + '</a></bdi></div>' +
      '<div class="cardText cardTextCentered cardText-secondary"><bdi>' + esc(c.PackName) + ' · ' + esc(c.RouteName) + '</bdi></div>' +
      '</div></div>'
    );
  }

  // Finds the Continue Watching / Next Up rows by their headings (the web app builds them as plain DOM).
  // Looks at every section heading on the page, not just Jellyfin's own container, so themes and
  // add-ons that rearrange the home screen still match.
  function homeContainers(kind) {
    var found = [];
    var want = kind === 'continue'
      ? [t('HeaderContinueWatching', 'Continue Watching'), 'Continue Watching']
      : [t('NextUp', 'Next Up'), 'Next Up'];
    var titles = document.querySelectorAll('h2, h3, .sectionTitle');
    for (var i = 0; i < titles.length; i++) {
      var text = (titles[i].textContent || '').replace(/\s+/g, ' ').trim().toLowerCase();
      if (!want.some(function (w) { return String(w).toLowerCase() === text; })) continue;
      var node = titles[i];
      for (var up = 0; node && up < 6; up++, node = node.parentElement) {
        var box = node.querySelector && node.querySelector('.itemsContainer');
        if (box) {
          if (found.indexOf(box) === -1) found.push(box);
          break;
        }
      }
    }
    return found;
  }
  function visible(el) {
    return !!(el && (el.offsetWidth || el.offsetHeight || el.getClientRects().length));
  }

  // When no Continue Watching / Next Up row can be found at all, cards get a row of their own.
  function ownHomeRow() {
    var row = document.querySelector('.doomsdayHomeRow');
    if (row) return row.querySelector('.itemsContainer');
    var host = document.querySelector('.homeSectionsContainer');
    if (!host) return null;
    row = document.createElement('div');
    row.className = 'verticalSection doomsdayHomeRow';
    row.innerHTML = '<div class="sectionTitleContainer sectionTitleContainer-cards padded-left"><h2 class="sectionTitle sectionTitle-cards">Up next in your franchises</h2></div>' +
      '<div class="itemsContainer padded-left padded-right vertical-wrap"></div>';
    var firstRow = host.querySelector('.verticalSection');
    host.insertBefore(row, firstRow && firstRow.nextSibling);
    return row.querySelector('.itemsContainer');
  }

  // Folding: Jellyfin's own cards for titles a tile covers are hidden (and shown again if the setting is turned off).
  function applyFold(rows) {
    var ids = {};
    homeCards.forEach(function (c) { (c.FoldIds || []).forEach(function (id) { ids[String(id).replace(/-/g, '').toLowerCase()] = true; }); });
    rows.forEach(function (row) {
      Array.prototype.forEach.call(row.querySelectorAll('.card[data-id]:not(.doomsdayHomeCard)'), function (el) {
        var hide = !!ids[String(el.getAttribute('data-id')).replace(/-/g, '').toLowerCase()];
        if (el.classList.contains('doomsdayFolded') !== hide) {
          el.classList.toggle('doomsdayFolded', hide);
          refreshScroller(row);
        }
      });
    });
  }

  // Jellyfin's scroller measures its row once; after cards are added or hidden it has to measure again,
  // or the row can't be scrolled and gets no arrows.
  var watchedRows = typeof WeakSet === 'function' ? new WeakSet() : null;
  function refreshScroller(row) {
    var sc = null;
    try { sc = row.closest('.emby-scroller') || row.closest('[is="emby-scroller"]'); } catch (e) { sc = null; }
    var measure = function () {
      try { if (sc && sc.scroller && typeof sc.scroller.reload === 'function') sc.scroller.reload(); } catch (e) { /* the row stays as it was */ }
      window.dispatchEvent(new Event('resize'));
    };
    measure();
    setTimeout(measure, 150);
    // Re-measure whenever the row's cards change later (cards load in, get folded, a theme rebuilds the row),
    // not just once; otherwise stale arrows stay or never appear.
    if (watchedRows && typeof MutationObserver === 'function' && !watchedRows.has(row)) {
      watchedRows.add(row);
      var timer = null;
      new MutationObserver(function () {
        clearTimeout(timer);
        timer = setTimeout(measure, 120);
      }).observe(row, { childList: true, subtree: true, attributes: true, attributeFilter: ['class'] });
    }
  }

  function ensureHome() {
    if (!window.ApiClient || !HOME_HASH.test(location.hash)) return;
    if (homeCards === null) {
      loadHome();
      return;
    }
    // "Next up" cards go in the Next Up row; when this home screen has no such row (many people turn it
    // off), they go in Continue Watching instead so they still show.
    // Themes and add-ons (KefinTweaks and the like) can keep a second copy of a row, or rebuild it, so
    // the cards go into every matching row, not just the first.
    var contRows = homeContainers('continue');
    var nextRows = homeContainers('next');
    var settled = Date.now() - homeEnteredAt > 4000; // give the web app time to build its own rows first
    var mineRow = document.querySelector('.doomsdayHomeRow');
    if ((contRows.length || nextRows.length) && mineRow) mineRow.remove();
    if (!contRows.length && !nextRows.length && homeCards.length && settled) {
      var own = ownHomeRow();
      if (own) contRows = [own];
    }
    if (!settled && !homeRetry) {
      homeRetry = true;
      setTimeout(function () { homeRetry = false; ensureHome(); }, 4200);
    }
    if (settled && !homeLogged) {
      homeLogged = true;
      console.info('[Watch Order] home: ' + homeCards.length + ' card(s); Continue Watching rows ' + contRows.length + ' (' + contRows.filter(visible).length + ' visible), Next Up rows ' + nextRows.length + ' (' + nextRows.filter(visible).length + ' visible)');
    }
    if (settled && !homeChecked) {
      homeChecked = true;
      setTimeout(function () {
        var cards = document.querySelectorAll('.doomsdayHomeCard');
        console.info('[Watch Order] home cards on the page after 3 s: ' + cards.length + ' (' + Array.prototype.filter.call(cards, visible).length + ' visible)');
      }, 3000);
    }
    var plan = [];
    contRows.forEach(function (row) {
      plan.push([row, homeCards.filter(function (c) { return c.Kind === 'continue' || (!nextRows.length && c.Kind === 'next'); })]);
    });
    nextRows.forEach(function (row) {
      plan.push([row, homeCards.filter(function (c) { return c.Kind === 'next'; })]);
    });
    plan.forEach(function (entry) {
      var container = entry[0];
      var mine = entry[1];
      var have = container.querySelectorAll('.doomsdayHomeCard');
      if (have.length === mine.length && Array.prototype.every.call(have, function (el, i) {
        return el.getAttribute('data-doomsday-id') === mine[i].ItemId;
      })) return;
      Array.prototype.forEach.call(have, function (el) { el.remove(); });
      if (!mine.length) return;
      var wrap = document.createElement('div');
      wrap.innerHTML = mine.map(homeCardHtml).join('');
      var first = container.firstChild;
      Array.prototype.slice.call(wrap.children).forEach(function (el, i) {
        el.setAttribute('data-doomsday-id', mine[i].ItemId);
        container.insertBefore(el, first);
      });
      // A section Jellyfin hid because it was empty has cards now.
      var section = container.closest('.verticalSection');
      if (section) section.classList.remove('hide');
      refreshScroller(container);
    });
    applyFold(plan.map(function (entry) { return entry[0]; }));
  }

  // A tile plays what it names (resuming where you were), like the header play button; if playback can't
  // start, it opens the title's page instead. The name under the tile just opens the page. Middle-click and "open in new tab" still go to the page.
  document.addEventListener('click', function (e) {
    var a = e.target && e.target.closest ? e.target.closest('.doomsdayHomeCard a.cardImageContainer, .doomsdayHomeCard button, .doomsdayHomeCard .cardOverlayContainer') : null;
    if (!a || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || !window.ApiClient) return;
    var card = a.closest('.doomsdayHomeCard');
    var id = card && card.getAttribute('data-doomsday-id');
    if (!id) return;
    e.preventDefault();
    e.stopPropagation();
    playItem(id).then(function (ok) { if (!ok) location.hash = '#/details?id=' + encodeURIComponent(id); });
  }, true);

  window.addEventListener('hashchange', function () {
    if (HOME_HASH.test(location.hash)) {
      homeEnteredAt = Date.now();
      homeLogged = false;
      homeChecked = false;
      homeCards = null;
      loadHome();
    }
  });

  var style = document.createElement('style');
  style.textContent = css;
  document.head.appendChild(style);

  // The web app renders the header after login and may rebuild it; keep the buttons there.
  var queued = false;
  new MutationObserver(function () {
    if (queued) return;
    queued = true;
    // setTimeout, not requestAnimationFrame: rAF doesn't run in background tabs.
    setTimeout(function () {
      queued = false;
      ensure();
      ensureHome();
    }, 50);
  }).observe(document.body, { childList: true, subtree: true });
  window.addEventListener('hashchange', ensure);
  ensure();
  ensureHome();
})();
