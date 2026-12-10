// overlay.js - HORDE.EXE: the page's own screens, drawn over the game's canvas.
//
//   hordeMenu('ranked')   the RANKED screen: address, rules, PLAY RANKED
//   hordeMenu('board')    the LEADERBOARD
//   hordeMenu('coop')     CO-OP: host or join, then the lobby   (also a page address with ?room=CODE)
//   hordeRunEnd(json)     the result card after a ranked or a co-op run
//
// While any screen is open the game is told Overlay "1" (it stops taking keys and pointers), and "0"
// when the last one closes. Everything that came from a person or the server is put on the page as
// text, never as markup. The talking is in net.js.
(function () {
  'use strict';
  var N = window.HordeNet;
  if (!N) return;
  var doc = document;
  var coarse = window.matchMedia ? window.matchMedia('(pointer: coarse)') : { matches: false };

  // ---- building blocks ----
  function el(tag, cls, text) {
    var e = doc.createElement(tag);
    if (cls) e.className = cls;
    if (text !== undefined && text !== null) e.textContent = String(text);
    return e;
  }
  function add(parent) { for (var i = 1; i < arguments.length; i++) if (arguments[i]) parent.appendChild(arguments[i]); return parent; }
  function clear(e) { while (e.firstChild) e.removeChild(e.firstChild); }
  function button(label, cls, onClick) {
    var b = el('button', 'hx-btn hx-cut' + (cls ? ' ' + cls : ''), label);
    b.type = 'button';
    b.addEventListener('click', function () { if (!b.disabled) onClick(b); });
    return b;
  }
  function field(opts) {
    var wrap = el('div', 'hx-field hx-cut' + (opts.cls ? ' ' + opts.cls : '')), input = el('input');
    input.type = 'text'; input.autocomplete = 'off'; input.spellcheck = false;
    input.setAttribute('autocapitalize', opts.caps || 'off'); input.setAttribute('autocorrect', 'off');
    input.setAttribute('aria-label', opts.label);
    if (opts.placeholder) input.placeholder = opts.placeholder;
    if (opts.max) input.maxLength = opts.max;
    if (opts.mode) input.inputMode = opts.mode;
    if (opts.hint) input.enterKeyHint = opts.hint;
    wrap.appendChild(input);
    return { wrap: wrap, input: input };
  }
  var isField = function (e) { return !!e && (e.tagName === 'INPUT' || e.tagName === 'TEXTAREA'); };
  var num = function (n) { return Number(n || 0).toLocaleString('en-US'); };
  // "3 d 4 h", "2 h 15 min", "12 min", "40 s", with spaces that do not break a line.
  function span(sec) {
    sec = Math.max(0, Math.round(sec));
    var d = Math.floor(sec / 86400), h = Math.floor(sec % 86400 / 3600), m = Math.floor(sec % 3600 / 60), t;
    if (d >= 1) t = d + ' d ' + h + ' h';
    else if (h >= 1) t = h + ' h ' + m + ' min';
    else if (m >= 1) t = m + ' min';
    else t = sec + ' s';
    return t.replace(/ /g, '\u00a0');
  }
  function ago(at) {
    var s = Math.max(0, (Date.now() - at) / 1000);
    if (s < 60) return 'just now';
    if (s < 3600) return Math.floor(s / 60) + ' min ago';
    if (s < 86400) return Math.floor(s / 3600) + ' h ago';
    if (s < 30 * 86400) return Math.floor(s / 86400) + ' d ago';
    try { return new Date(at).toLocaleDateString(); } catch (e) { return ''; }
  }
  function seasonLine(s) {
    if (!s) return '';
    if (s.ended || Date.now() >= s.endsAt) return 'season over';
    if (s.frozen) return 'board closed';
    return 'ends in ' + span((s.endsAt - Date.now()) / 1000);
  }

  // ---- the layer and its screens ----
  var root = el('div', 'hx'); root.id = 'hx'; root.hidden = true;
  var strip = el('div', 'hx-strip'); strip.hidden = true; strip.setAttribute('role', 'status'); strip.setAttribute('aria-live', 'polite');
  var stack = [];          // the open screens; the last one is shown
  var top = function () { return stack[stack.length - 1] || null; };

  function Screen(name) {
    this.name = name; this.el = null; this.dead = false; this.busy = false; this.timers = []; this.stops = [];
  }
  Screen.prototype.every = function (ms, fn) { this.timers.push(setInterval(fn, ms)); };
  Screen.prototype.esc = function () { if (!this.busy) pop(); };

  function focusFirst(scr) {
    var want = scr.first ? scr.first() : null;
    if (!want || want.disabled) { var f = focusables(scr); want = f[0] || scr.el; }
    // On a touch screen a field is not focused by itself: that would raise the keyboard over the screen just opened.
    if (coarse.matches && isField(want)) want = scr.el;
    // A card the game opened by itself takes no button under the keys: Space or Enter, still held for the game,
    // would press it. The plate has the focus until the player clicks, taps or presses Tab.
    if (scr.auto) want = scr.el;
    try { want.focus({ preventScroll: true }); } catch (e) { /* not focusable */ }
    scr.placed = want;
  }
  // The main button lit up: move the focus to it, unless the player has put the focus somewhere themselves.
  function refocus(scr) {
    if (scr.dead || top() !== scr || scr.auto) return;
    var a = doc.activeElement;
    if (a === scr.placed || a === scr.el || a === doc.body || !a) focusFirst(scr);
  }
  function focusables(scr) {
    var all = scr.el.querySelectorAll('button, input, [tabindex="0"]'), out = [];
    for (var i = 0; i < all.length; i++) if (!all[i].disabled && all[i].offsetParent !== null) out.push(all[i]);
    return out;
  }
  // 'auto': the game opened it, not the player (a result card).
  function push(scr, over, auto) {
    if (!over) while (stack.length) drop(stack.pop());
    else if (top()) top().el.hidden = true;
    scr.auto = !!auto;
    stack.push(scr);
    root.appendChild(scr.el);
    if (root.hidden) { root.hidden = false; N.game('Overlay', '1'); historyIn(); }
    layout();
    focusFirst(scr);
    return scr;
  }
  function drop(scr) {
    scr.dead = true;
    for (var i = 0; i < scr.timers.length; i++) clearInterval(scr.timers[i]);
    for (var k = 0; k < scr.stops.length; k++) { try { scr.stops[k](); } catch (e) { /* its own business */ } }
    if (scr.el.parentNode) scr.el.parentNode.removeChild(scr.el);
  }
  function pop() {
    var scr = stack.pop();
    if (!scr) return;
    drop(scr);
    if (top()) { top().el.hidden = false; if (top().shown) top().shown(); focusFirst(top()); }
    else hide();
  }
  function closeAll() {
    if (!stack.length) return;
    while (stack.length) drop(stack.pop());
    hide();
  }
  function hide() {
    if (root.hidden) return;
    root.hidden = true; root.classList.remove('kb');
    root.style.top = root.style.height = root.style.left = root.style.width = '';
    N.game('Overlay', '0');
    historyOut();
    var canvas = doc.getElementById('unity-canvas');
    if (canvas) { try { canvas.focus({ preventScroll: true }); } catch (e) { /* no canvas to give the keys back to */ } }
  }

  // A plate with a title, a line at the right of it, a close button, a body and a foot.
  function frame(name, title, closeLabel) {
    var scr = new Screen(name);
    var p = scr.el = el('section', 'hx-plate hx-cut');
    p.setAttribute('role', 'dialog'); p.setAttribute('aria-modal', 'true'); p.setAttribute('aria-label', title); p.tabIndex = -1;
    scr.head = el('header', 'hx-head');
    scr.side = el('div', 'hx-side');
    scr.x = button(closeLabel || 'CLOSE', 'small', function () { scr.esc(); });
    add(scr.head, el('h2', 'hx-title', title), scr.side, scr.x);
    scr.body = el('div', 'hx-body');
    scr.foot = el('footer', 'hx-foot');
    scr.msg = el('div', 'hx-msg'); scr.msg.setAttribute('role', 'status'); scr.msg.setAttribute('aria-live', 'polite');
    scr.foot.appendChild(scr.msg);
    add(p, scr.head, scr.body, scr.foot);
    scr.say = function (text, tone) { scr.msg.textContent = text || ''; scr.msg.className = 'hx-msg' + (tone ? ' ' + tone : ''); };
    scr.sideText = function (main, small) { clear(scr.side); if (main) scr.side.appendChild(doc.createTextNode(main)); if (small) scr.side.appendChild(el('small', '', small)); };
    return scr;
  }
  // A centred card: a small heading, two large numbers, a verdict, buttons.
  function card(name, kicker) {
    var scr = new Screen(name);
    var p = scr.el = el('section', 'hx-plate hx-cut card');
    p.setAttribute('role', 'dialog'); p.setAttribute('aria-modal', 'true'); p.setAttribute('aria-label', kicker); p.tabIndex = -1;
    scr.x = button('CLOSE', 'small hx-card-x', function () { scr.esc(); });
    scr.body = el('div', 'hx-body');
    scr.verdict = el('div', 'hx-verdict'); scr.verdict.setAttribute('role', 'status'); scr.verdict.setAttribute('aria-live', 'polite');
    scr.detail = el('p', 'hx-detail');
    scr.stats = el('div', 'hx-stats');
    add(scr.body, el('div', 'hx-kicker', kicker), scr.stats, scr.verdict, scr.detail);
    scr.foot = el('footer', 'hx-foot');
    add(p, scr.x, scr.body, scr.foot);
    scr.stat = function (value, label) { var s = el('div', 'hx-stat'); add(s, el('b', '', value), el('span', '', label)); scr.stats.appendChild(s); return s; };
    scr.say = function (verdict, tone, detail, detailTone) {
      scr.verdict.textContent = verdict || ''; scr.verdict.className = 'hx-verdict' + (tone ? ' ' + tone : '');
      scr.detail.textContent = detail || ''; scr.detail.className = 'hx-detail' + (detailTone ? ' ' + detailTone : '');
    };
    return scr;
  }

  // ---- the back gesture or button closes the screen on top, as Esc does ----
  // A screen that opens over the game adds one entry to the history; closing the last one takes it away.
  var pushedState = false, backing = false;
  function historyIn() {
    if (pushedState || !window.history || !history.pushState) return;
    try { history.pushState({ hx: 1 }, ''); pushedState = true; } catch (e) { /* not allowed here */ }
  }
  function historyOut() {
    if (!pushedState) return;
    pushedState = false;
    if (history.state && history.state.hx) { backing = true; history.back(); }
  }
  window.addEventListener('popstate', function () {
    if (backing) { backing = false; if (top()) historyIn(); return; }   // our own step back; a screen opened meanwhile
    pushedState = false;
    var scr = top();
    if (!scr) return;
    if (isField(doc.activeElement)) doc.activeElement.blur();
    scr.esc();
    if (top()) historyIn();                          // still a screen open (or it would not close): stay on the page
  });

  // ---- keys, focus and pointers stay in the open screen ----
  window.addEventListener('keydown', function (e) {
    var scr = top();
    if (!scr) return;
    e.stopImmediatePropagation();                 // neither the game nor the page's own key handler sees it
    if (e.key === 'Escape' || e.key === 'Esc') { e.preventDefault(); if (isField(doc.activeElement) && root.classList.contains('kb')) doc.activeElement.blur(); else scr.esc(); return; }
    if (e.key === 'Tab') {
      scr.auto = false;
      var f = focusables(scr), at = f.indexOf(doc.activeElement);
      if (!f.length) { e.preventDefault(); return; }
      if (at < 0 || (e.shiftKey && at === 0) || (!e.shiftKey && at === f.length - 1)) {
        e.preventDefault();
        f[e.shiftKey ? f.length - 1 : 0].focus();
      }
      return;
    }
    if (e.key === 'Enter' && isField(e.target)) { e.preventDefault(); if (scr.enter) scr.enter(e.target); }
  }, true);
  window.addEventListener('keypress', function (e) { if (top()) e.stopImmediatePropagation(); }, true);
  doc.addEventListener('focusin', function (e) {
    var scr = top();
    if (scr && e.target !== scr.el && !scr.el.contains(e.target)) focusFirst(scr);
    if (scr) setTimeout(layout, 0);
  });
  doc.addEventListener('focusout', function () { if (top()) setTimeout(layout, 60); });
  ['pointerdown', 'pointerup', 'pointermove', 'pointercancel', 'mousedown', 'mouseup', 'mousemove', 'click', 'dblclick', 'wheel',
    'touchstart', 'touchmove', 'touchend', 'touchcancel', 'contextmenu', 'selectstart', 'dragstart', 'gesturestart', 'paste', 'copy', 'cut'].forEach(function (n) {
    root.addEventListener(n, function (e) {
      e.stopPropagation();
      if ((n === 'pointerdown' || n === 'touchstart' || n === 'mousedown') && top()) top().auto = false;
      // The page forbids the context menu and selecting; a text field needs both to be pasted into.
      if ((n === 'contextmenu' || n === 'selectstart' || n === 'dragstart' || n === 'gesturestart') && !isField(e.target)) e.preventDefault();
    }, n === 'wheel' || n.indexOf('touch') === 0 ? { passive: true } : false);
  });

  // ---- the software keyboard ----
  // It covers half of a phone on its side. The layer follows the part of the page still in view, and
  // while a field is being typed in only that field and what belongs to it are shown.
  var vv = window.visualViewport || null, fullH = 0, fullW = 0;
  function layout() {
    if (root.hidden) return;
    var h = vv ? vv.height : window.innerHeight, w = vv ? vv.width : window.innerWidth;
    if (Math.abs(w - fullW) > 1) { fullW = w; fullH = h; }
    if (h > fullH) fullH = h;
    var a = doc.activeElement, typing = isField(a) && root.contains(a);
    var kb = typing && h < fullH - 80;
    if (vv && (kb || vv.offsetTop > 0 || vv.height < window.innerHeight - 1)) {
      root.style.top = vv.offsetTop + 'px'; root.style.left = vv.offsetLeft + 'px';
      root.style.height = h + 'px'; root.style.width = w + 'px';
    } else root.style.top = root.style.height = root.style.left = root.style.width = '';
    if (kb !== root.classList.contains('kb')) root.classList.toggle('kb', kb);
    if (kb) {
      var scr = top(), g = a;
      while (g && g !== root && !(g.classList && g.classList.contains('hx-group'))) g = g.parentNode;
      if (scr && scr.body && g && g !== root) scr.body.scrollTop += g.getBoundingClientRect().top - scr.body.getBoundingClientRect().top - 2;
    }
  }
  if (vv) { vv.addEventListener('resize', layout); vv.addEventListener('scroll', layout); }
  window.addEventListener('resize', layout);

  // =====================================================================================
  // Not switched on
  // =====================================================================================
  function openOff(title) {
    var scr = frame('off', title);
    scr.el.classList.add('narrow');
    add(scr.body, el('p', 'hx-lead', 'Online play is not switched on yet for this copy of the game.'),
      el('p', 'hx-dim', 'Solo play works as always. Ranked, the leaderboard and co-op open here when the server is up.'));
    scr.foot.hidden = true;
    return push(scr);
  }

  // =====================================================================================
  // RANKED
  // =====================================================================================
  // One plain sentence for every way the server can refuse a ticket.
  function ticketSentence(t) {
    var wait = t.retryAfter > 0 ? span(t.retryAfter) : '';
    switch (t.reason) {
      case 'session_limit': case 'device_limit':
        return 'Today\'s ten ranked runs are used up on this device. More ' + (wait ? 'in ' + wait + ', at midnight UTC' : 'at midnight UTC') + '.';
      case 'network_limit': return 'Too many ranked runs were started from your network this hour. Try again ' + (wait ? 'in ' + wait : 'within the hour') + '.';
      case 'pending_limit': return 'Your earlier runs are still waiting for the replay check. Play again when one has been judged: try in a minute.';
      case 'rate_limited': return 'Too many tries in a row. Wait ' + (wait || 'a moment') + ', then press PLAY RANKED again.';
      case 'build_not_active': return 'A newer version of the game is out. Reload the page to get it, then play ranked.';
      case 'season_frozen': return 'This season is over and its board is closed. Ranked opens again with the next season.';
      case 'no_season': return 'No season is running right now. Ranked opens again with the next one.';
      case 'banned': return (t.message || 'This device is banned from ranked play.') + ' Solo play and co-op still work.';
      case 'bad_address': return 'The server did not take that address. Paste it again and check both ends.';
      case 'bad_device': case 'bad_build': return 'This browser could not be set up for ranked play. Try another browser.';
      case 'origin': return 'This copy of the game is not allowed to reach the ranked server.';
      case 'offline': return 'No connection to the ranked server. Check your connection and try again.';
      case 'unsent': return 'Your last run is still on its way to the server. Wait for it to arrive, then play again.';
      case 'off': return 'Online play is not switched on yet for this copy of the game.';
      default: return 'The ranked server is having trouble. Try again in a moment. (' + t.reason + ')';
    }
  }
  // What is wrong with an address, as it is typed.
  function addressHint(v) {
    var c = N.checkAddress(v);
    if (c.ok) return { tone: 'good', text: 'Looks right: ' + N.shortAddress(v) + ', ' + v.length + ' characters.' };
    switch (c.why) {
      case 'empty': return { tone: '', text: 'Only the public address. Never type a seed phrase or a private key here, or anywhere in this game.' };
      case 'char': return { tone: 'bad', text: '"' + c.ch + '" is never part of an address. Paste it again instead of typing it.' };
      case 'short': return { tone: 'bad', text: 'Too short: ' + c.len + ' characters, an address has 32 to 44.' };
      case 'long': return { tone: 'bad', text: 'Too long: ' + c.len + ' characters, an address has 32 to 44.' };
      default: return { tone: 'bad', text: 'That is not a whole address: a character is wrong or missing. Paste it again.' };
    }
  }
  function pasteInto(input, done, refused) {
    var no = function () { refused(coarse.matches ? 'The browser kept the clipboard to itself. Hold a finger on the field and choose Paste.' : 'The browser kept the clipboard to itself. Click the field and press Ctrl+V (Cmd+V on a Mac).'); };
    if (navigator.clipboard && navigator.clipboard.readText) {
      navigator.clipboard.readText().then(function (t) { input.value = String(t || '').replace(/\s+/g, ''); done(); }, no);
    } else no();
  }
  // Take a ticket and start the run. 'say' shows the wait and the refusal. While it is on its way the
  // screen cannot be closed: the buttons in scr.locks are greyed out, and Esc waits too.
  function startRanked(scr, address, say, idle) {
    var lock = function (on) { scr.busy = on; (scr.locks || [scr.x]).forEach(function (b) { if (b) b.disabled = on; }); };
    lock(true);
    say('Getting a ticket, a few seconds.', '');
    N.ranked.ticket(address).then(function (t) {
      lock(false);
      if (t.ok) {
        closeAll();
        N.ranked.lostSeen();
        N.game('RankedStart', JSON.stringify({ seed: t.seed, ticket: t.ticket, expiresAt: t.expiresAt }));
        return;
      }
      if (scr.dead) return;
      say(ticketSentence(t), 'bad');
      idle(t);
    });
  }

  function openRanked() {
    if (!N.on) return openOff('RANKED');
    var scr = frame('ranked', 'RANKED');
    var cols = el('div', 'hx-cols addr'), left = el('div', 'hx-col'), right = el('div', 'hx-col');

    var lost = N.ranked.lost();
    if (lost) {
      var note = el('div', 'hx-notice hx-cut hx-nokb', lost.ended
        ? 'Your last ranked run had ended, but the page was reloaded before it reached the server. It was not counted.'
        : 'Your last ranked run ended when the page was reloaded. A ranked run cannot be picked up again, so it was not counted.');
      scr.body.appendChild(note);
      scr.stops.push(N.ranked.lostSeen);
    }

    left.appendChild(el('p', 'hx-lead hx-nokb', 'Top of the board at season end wins the prize, paid by hand in SOL to the address you enter.'));
    var group = el('div', 'hx-group');
    group.appendChild(el('div', 'hx-label', 'Your Solana address'));
    var row = el('div', 'hx-row'), hint = el('div', 'hx-note');
    var f = field({ label: 'Your Solana address', placeholder: 'Paste your address', max: 64, hint: 'done', cls: 'addr' });
    var saved = el('div', 'hx-saved hx-cut');
    // CHANGE puts the saved address in the field, selected: a paste replaces it, and nothing is lost by a slip.
    var change = button('CHANGE', 'small', function () { f.input.value = N.address(); edit(true); f.input.focus(); try { f.input.select(); } catch (e) { /* nothing to select */ } });
    var paste = button('PASTE', 'small', function () {
      pasteInto(f.input, function () { check(); if (N.checkAddress(f.input.value).ok) play.focus(); }, function (why) { f.input.focus(); hint.textContent = why; hint.className = 'hx-note'; });
    });
    add(row, f.wrap, saved, paste, change);
    add(group, row, hint);
    left.appendChild(group);

    right.appendChild(el('div', 'hx-label', 'Ranked rules'));
    var rules = el('ul', 'hx-rules');
    ['A fresh map every run.', 'Fixed rules: no perks, no opening film.', 'Speed up to 3x.', '10 minutes of pause in total.', 'One try at a time, ten a day.']
      .forEach(function (t) { rules.appendChild(el('li', '', t)); });
    right.appendChild(rules);
    add(cols, left, right);
    scr.body.appendChild(cols);

    var reload = button('RELOAD', '', function () { location.reload(); });
    reload.hidden = true;
    var play = button('PLAY RANKED', 'go', function () {
      var a = editing ? f.input.value : N.address();
      if (!N.checkAddress(a).ok) { edit(true); check(); f.input.focus(); scr.say(a ? 'That address is not right yet: see under the field.' : 'Paste your address first.', 'bad'); return; }
      N.setAddress(a);
      play.disabled = true; play.textContent = 'GETTING A TICKET';
      startRanked(scr, a, scr.say, function (t) {
        play.disabled = false; play.textContent = 'PLAY RANKED';
        reload.hidden = t.reason !== 'build_not_active';
      });
    });
    add(scr.foot, reload, play);
    scr.locks = [scr.x, change, paste];

    var editing = false;
    function edit(on) {
      editing = on;
      f.wrap.hidden = paste.hidden = !on;
      saved.hidden = change.hidden = on;
      if (on) check();
      else { saved.textContent = N.shortAddress(N.address()); hint.textContent = 'Kept on this device. The prize would go to this address.'; hint.className = 'hx-note'; }
    }
    function check() {
      var v = f.input.value.replace(/\s+/g, '');
      if (v !== f.input.value) f.input.value = v;
      var h = addressHint(v);
      hint.textContent = h.text; hint.className = 'hx-note' + (h.tone ? ' ' + h.tone : '');
      f.wrap.className = 'hx-field hx-cut addr' + (h.tone ? ' ' + h.tone : '');
    }
    f.input.addEventListener('input', function () { check(); scr.say(''); });
    edit(!N.address());
    scr.enter = function () { f.input.blur(); if (N.checkAddress(f.input.value).ok) play.focus(); };
    scr.first = function () { return editing ? f.input : play; };

    // The season: its name and the time left, counted down while the screen is open.
    var season = null;
    function tick() { if (season) scr.sideText(season.name, seasonLine(season)); }
    N.ranked.season().then(function (r) {
      if (scr.dead) return;
      if (r.ok) {
        season = r.data.season; tick();
        if (season.frozen) scr.say(ticketSentence({ reason: 'season_frozen' }), 'warn');
        else if (r.data.builds && r.data.builds.indexOf(N.build) < 0) { scr.say(ticketSentence({ reason: 'build_not_active' }), 'warn'); reload.hidden = false; }
      } else if (!scr.msg.textContent) scr.say(ticketSentence(r), 'warn');
    });
    scr.every(1000, tick);
    return push(scr);
  }

  // =====================================================================================
  // After a ranked run
  // =====================================================================================
  // Why a run was not counted, in plain words.
  function notCounted(reason) {
    switch (reason) {
      case 'not_started_here': case 'no_ticket': case 'bad_signature': case 'wrong_session':
        return 'The server has no ticket for this run. Start a ranked run with PLAY RANKED.';
      case 'ticket_abandoned': return 'A newer ranked run was started in this browser, so this one stopped counting.';
      case 'already_submitted': return 'This run has been sent before. A run counts once.';
      case 'expired': return 'The run outlasted its ticket: three hours, or the end of the season.';
      case 'build_retired': return 'This version of the game is no longer taken. Reload the page to get the new one.';
      case 'banned': return 'This device is banned from ranked play.';
      case 'season_frozen': return 'The season closed before the run came in.';
      case 'bad_log': case 'log_too_long': case 'too_large': return 'The record of your orders did not arrive whole, so the run cannot be checked.';
      case 'tick_before_log': case 'wave_mismatch': case 'wave_tick': case 'wave_score': case 'wave_order':
        return 'The wave reports and the final result do not fit together. That can happen when the connection drops for long.';
      case 'score_too_high': return 'The score is more than the time played allows.';
      case 'too_fast': return 'The run went faster than the game can run.';
      case 'too_slow': return 'The run stood still for more than the 10 minutes of pause ranked allows.';
      case 'pending_limit': return 'Your earlier runs are still waiting for the replay check, so this one was not taken.';
      case 'origin': return 'This copy of the game is not allowed to reach the ranked server.';
      default: return 'The server did not take the run. (' + reason + ')';
    }
  }

  function openRankedResult(job, auto) {
    // The game told the same end twice: its card is already up.
    for (var k = 0; k < stack.length; k++) if (stack[k].job === job) return stack[k];
    var scr = card('result', 'Ranked run');
    scr.job = job;
    scr.stat(num(job.score), 'Score');
    scr.stat(String(job.wave), 'Wave');
    var boardBtn = button('LEADERBOARD', '', function () { openBoard(true); });
    var again = button('PLAY AGAIN', 'go', function () {
      var a = N.address();
      if (!a) { openRanked(); return; }
      again.disabled = true; note.hidden = false;
      startRanked(scr, a, function (text, tone) { note.textContent = text; note.className = 'hx-detail' + (tone ? ' ' + tone : ''); }, function () { again.disabled = false; });
    });
    var note = el('p', 'hx-detail'); note.hidden = true; note.setAttribute('role', 'status');
    scr.body.appendChild(note);
    var closeBtn = button('CLOSE', '', function () { scr.esc(); });
    add(scr.foot, boardBtn, again, closeBtn);
    scr.x.hidden = true;                             // CLOSE sits with the other buttons here
    scr.locks = [closeBtn, boardBtn];
    scr.first = function () { return again.disabled ? boardBtn : again; };

    var watching = false;
    function show() {
      if (scr.dead) return;
      var r = job.result, was = again.disabled;
      again.disabled = job.state !== 'done' || scr.busy;
      if (was && !again.disabled) refocus(scr);
      if (job.state !== 'done') {
        if (job.state === 'retry' || job.tries > 0) scr.say('No connection', 'warn', 'Your run is kept on this page and is sent again every few seconds. Do not close the page.');
        else if (job.state === 'sending' && Date.now() - (job.since || Date.now()) > 9000) scr.say('Sending your run', '', 'Still sending: the connection is slow. Keep this page open.');
        else scr.say('Sending your run', '', 'One moment.');
        return;
      }
      if (r.status === 'below') {
        if (r.reason === 'own_best') scr.say('Not above your own best', '', 'This address has ' + num(r.cutoff) + ' this season. Only your best run counts.');
        else if (r.reason === 'answer_lost') scr.say('Not high enough for the board', '', 'The run reached the server and was below the last place or your own best.');
        else scr.say('Not high enough for the board', '', 'The last place has ' + num(r.cutoff) + '.');
      } else if (r.status === 'rejected') {
        scr.say('Not counted', 'bad', notCounted(r.reason));
      } else {
        // 'pending', or 'sent' (it arrived, the answer was lost): the board says the rest.
        if (!watching) {
          watching = true;
          if (r.run) scr.say('Waiting for the replay check', 'warn', 'The server plays your orders again before the score counts.');
          else scr.say('Sent', 'warn', 'The answer was lost on the way. Looking for your run on the board.');
          scr.stops.push(N.ranked.watch({ run: r.run, address: job.address, score: job.score, wave: job.wave }, judged));
        }
      }
    }
    function judged(w) {
      if (scr.dead) return;
      if (w.state === 'pending') scr.say('Waiting for the replay check', 'warn', 'If it passes: place ' + num(w.place) + ' among the checked runs.');
      else if (w.state === 'verified') scr.say('Verified, rank ' + num(w.rank), 'good', 'The replay matched. Your score stands.');
      else if (w.state === 'verified_off') scr.say('Verified', 'good', 'The replay matched, but better runs keep this one off the board.');
      else if (w.state === 'rejected') scr.say('Rejected by the replay check', 'bad', 'The server played your orders again and got a different result. The run does not count.');
      else if (w.state === 'looking') { /* the sentence already up says it */ }
      else if (w.state === 'unknown') scr.say('Not on the board', 'warn', 'Its answer was lost on the way, and it is neither waiting nor on the board: turned down, or kept off by better runs.');
      else scr.say('Still waiting for the replay check', 'warn', 'It is taking longer than five minutes. Look at the leaderboard later.');
    }
    scr.onEnd = show;
    scr.every(1000, function () { if (job.state === 'sending') show(); });
    show();
    return push(scr, false, auto);
  }
  N.ranked.on(function (type, data) {
    if (type === 'end') { for (var i = 0; i < stack.length; i++) if (stack[i].onEnd) stack[i].onEnd(); }
    else if (type === 'waves') notice('ranked-net', data.failing ? 'No connection' : '', true, 0);
    else if (type === 'refused') notice('ranked-refused', 'Run not counted\n' + refusedShort(data.reason), true, 15000);
  });
  function refusedShort(reason) {
    switch (reason) {
      case 'too_slow': return 'paused too long';
      case 'too_fast': return 'clock mismatch';
      case 'expired': return 'ticket ran out';
      case 'ticket_abandoned': return 'newer run began';
      case 'build_retired': return 'version retired';
      case 'score_too_high': return 'score mismatch';
      default: return 'report refused';
    }
  }

  // =====================================================================================
  // LEADERBOARD
  // =====================================================================================
  function openBoard(over) {
    if (!N.on) return openOff('LEADERBOARD');
    var scr = frame('board', 'LEADERBOARD');
    scr.foot.hidden = true;
    scr.el.classList.add('tall');
    scr.body.classList.add('hx-board');
    var cols = el('div', 'hx-cols');
    var left = el('div', 'hx-col'), right = el('div', 'hx-col');
    var box = el('div', 'hx-scroll hx-cut'), inner = el('div'); inner.tabIndex = 0; inner.setAttribute('aria-label', 'The board');
    var table = el('table', 'hx-table'), thead = el('thead'), tbody = el('tbody'), hr = el('tr');
    [['#', 'n'], ['Address', ''], ['Score', 'n'], ['Wave', 'n'], ['When', 'n']].forEach(function (h) { var th = el('th', h[1], h[0]); th.scope = 'col'; hr.appendChild(th); });
    thead.appendChild(hr); add(table, thead, tbody);
    var empty = el('div', 'hx-empty');
    add(inner, table, empty); box.appendChild(inner); left.appendChild(box);

    var mine = el('div', 'hx-mine hx-cut');
    var waitLabel = el('div', 'hx-label', 'Waiting for the replay check');
    var wait = el('ul', 'hx-wait');
    var upd = el('div', 'hx-updated'), updText = el('span', '', '');
    var refresh = button('REFRESH', 'small', function () { load(true); });
    add(upd, updText, refresh);
    add(right, mine, waitLabel, wait, upd);
    add(cols, left, right);
    scr.body.appendChild(cols);

    var at = 0, season = null, failed = '';
    function tick() {
      if (season) scr.sideText(season.name, seasonLine(season));
      updText.textContent = failed ? failed : at ? 'Updated ' + (Date.now() - at < 1500 ? 'just now' : span((Date.now() - at) / 1000) + ' ago') : 'Loading the board.';
      updText.style.color = failed ? 'var(--red)' : '';
    }
    function render(d) {
      season = d.season || null;
      var me = N.address(), meShort = me ? N.shortAddress(me) : '', entries = d.entries || [], pending = d.pending || [], own = null, i;
      clear(tbody);
      for (i = 0; i < entries.length && i < 100; i++) {
        var e = entries[i], tr = el('tr', i < 3 ? 'top' : '');
        var who = el('td', '', e.address);
        if (meShort && e.address === meShort) { tr.className += ' me'; who.appendChild(el('span', 'hx-tag', 'YOU')); if (!own) own = e; }
        add(tr, el('td', 'rank n', e.rank), who, el('td', 'score n', num(e.score)), el('td', 'n', e.wave), el('td', 'when n', ago(e.at)));
        tbody.appendChild(tr);
      }
      table.hidden = !entries.length;
      empty.hidden = !!entries.length;
      empty.textContent = 'No verified runs yet. Be the first.';
      clear(mine);
      if (!me) add(mine, el('span', 'hx-dim', 'No address on this device yet. Enter one under RANKED to play for the board.'));
      else if (own) add(mine, el('span', 'hx-dim', 'Your address ' + meShort), el('b', '', 'Rank ' + num(own.rank) + '  -  ' + num(own.score)));
      else add(mine, el('span', 'hx-dim', 'Your address ' + meShort), el('b', '', 'Not on the board yet'));
      clear(wait);
      for (i = 0; i < pending.length; i++) {
        var p = pending[i], li = el('li');
        add(li, el('span', '', p.address + (meShort && p.address === meShort ? '  (you)' : '')), el('span', '', num(p.score)), el('span', '', 'wave ' + p.wave));
        wait.appendChild(li);
      }
      if (!pending.length) wait.appendChild(el('li', 'hx-dim', 'Nothing is waiting.'));
    }
    function load(force) {
      refresh.disabled = true;
      N.ranked.board(force).then(function (r) {
        if (scr.dead) return;
        refresh.disabled = false;
        if (r.ok) { failed = ''; at = r.at; render(r.data); }
        else {
          failed = r.reason === 'no_season' ? 'No season is running right now.' : r.reason === 'offline' ? 'No connection to the ranked server.' : r.reason === 'rate_limited' ? 'Asked too often. Wait a moment.' : 'The board could not be read. (' + r.reason + ')';
          if (!at) { table.hidden = true; empty.hidden = false; empty.textContent = failed; }
        }
        tick();
      });
    }
    scr.every(1000, tick);
    scr.every(30000, function () { load(true); });
    scr.first = function () { return refresh; };
    load(false); tick();
    return push(scr, over);
  }

  // =====================================================================================
  // CO-OP
  // =====================================================================================
  function coopSentence(code) {
    switch (code) {
      case 'no-room': return 'No match has that code. Check the four letters with whoever sent them.';
      case 'started': return 'That match has already started. Ask the host for a rematch, or host your own.';
      case 'full': return 'That match is full: four players is the most.';
      case 'build': return 'That match runs another version of the game. Reload the page so you both have the same one.';
      case 'not-ready': return 'Not everyone is ready yet.';
      case 'limit': return 'Too many tries, or the relay is full. Wait a minute and try again.';
      case 'state': return 'That cannot be done right now.';
      case 'offline': return 'No connection to the co-op relay. Check your connection; it is tried again every few seconds.';
      default: return 'The relay did not take that. Check your name and the code.';
    }
  }
  var cleanCode = function (s) { return String(s || '').toUpperCase().replace(/[^A-HJ-NP-Z]/g, '').slice(0, 4); };

  // Host or join. 'code' fills the JOIN field (a page opened from an invite link).
  function openCoop(code, say) {
    if (!N.on) return openOff('CO-OP');
    if (N.coop.state().room && N.coop.state().phase === 'lobby') return openLobby();
    var scr = frame('coop', 'CO-OP');
    scr.sideText('', 'Up to 4 players. One base, one army, one supply. Never counts for ranked.');

    var nameGroup = el('div', 'hx-group hx-namerow');
    var name = field({ label: 'Your name', placeholder: 'What the others see', max: 16, caps: 'words', hint: 'done' });
    name.input.value = N.name();
    add(nameGroup, el('div', 'hx-label', 'Your name'), name.wrap);
    scr.body.appendChild(nameGroup);

    var cols = el('div', 'hx-cols even'); cols.style.alignItems = 'stretch';
    var host = el('div', 'hx-panel hx-cut hx-nokb'), join = el('div', 'hx-panel hx-cut');
    add(host, el('h3', '', 'Host a match'), el('p', 'hx-dim', 'You get a four-letter code and a link to send.'));
    var open = el('button', 'hx-switch'); open.type = 'button'; open.setAttribute('role', 'switch'); open.setAttribute('aria-checked', 'false');
    var track = el('i', 'hx-cut'); track.appendChild(el('b'));
    add(open, track, el('span', '', 'Open to anyone'));
    var openNote = el('p', 'hx-note');
    function setOpen(on) { open.setAttribute('aria-checked', on ? 'true' : 'false'); openNote.textContent = on ? 'On: listed under JOIN A MATCH for everybody.' : 'Off: only people with the code or the link get in.'; }
    open.addEventListener('click', function () { setOpen(open.getAttribute('aria-checked') !== 'true'); });
    setOpen(false);
    // A tap on a button leaves the keyboard up on iOS, and the keyboard hides the line that answers: put it away.
    var unfocus = function () { if (isField(doc.activeElement)) doc.activeElement.blur(); };
    var hostBtn = button('HOST', 'go wide', function () { unfocus(); if (who()) { wait('Opening a match.'); N.coop.host(who(), open.getAttribute('aria-checked') === 'true'); } });
    add(host, open, openNote, hostBtn);

    var codeGroup = el('div', 'hx-group');
    var codeRow = el('div', 'hx-row');
    var cf = field({ label: 'Match code', placeholder: 'CODE', max: 4, cls: 'code', caps: 'characters', hint: 'go' });
    var joinBtn = button('JOIN', 'go', function () { unfocus(); joinCode(cf.input.value); });
    add(codeRow, cf.wrap, joinBtn);
    add(codeGroup, el('h3', '', 'Join a match'), codeRow);
    var roomsLabel = el('div', 'hx-label hx-nokb', 'Open matches'); roomsLabel.style.marginTop = '0.9em';
    var rooms = el('ul', 'hx-rooms hx-nokb');
    rooms.appendChild(el('li', 'hx-dim', 'Looking for open matches.'));
    add(join, codeGroup, roomsLabel, rooms);
    add(cols, host, join);
    scr.body.appendChild(cols);
    scr.foot.classList.add('hx-nokb');

    var pending = 0;
    function who() {
      var n = N.coop.cleanName(name.input.value);
      // On a touch screen the field is marked, not focused: the keyboard would cover the sentence.
      if (!n) { scr.say('Enter a name first: it is what the other players see.', 'bad'); name.wrap.classList.add('bad'); if (!coarse.matches) name.input.focus(); return ''; }
      if (n.length > 16) n = n.slice(0, 16);
      N.setName(n);
      return n;
    }
    var opened = !!say;       // opened with a sentence of its own
    function wait(text) {
      opened = false;
      scr.say(text, '');
      hostBtn.disabled = joinBtn.disabled = true;
      clearTimeout(pending);
      pending = setTimeout(function () { if (!scr.dead) { idle(); scr.say('No answer from the relay. Try again.', 'bad'); } }, 9000);
    }
    function idle() { clearTimeout(pending); hostBtn.disabled = false; joinBtn.disabled = cleanCode(cf.input.value).length !== 4; }
    function joinCode(c) {
      c = cleanCode(c);
      if (c.length !== 4) { scr.say('A code is four letters.', 'bad'); cf.wrap.classList.add('bad'); if (!coarse.matches) cf.input.focus(); return; }
      if (!who()) return;
      wait('Joining ' + c + '.');
      N.coop.join(c, who());
    }
    name.input.addEventListener('input', function () { name.wrap.classList.remove('bad'); if (scr.msg.className.indexOf('bad') >= 0) scr.say(''); });
    cf.input.addEventListener('input', function () { cf.wrap.classList.remove('bad'); var v = cleanCode(cf.input.value); if (v !== cf.input.value) cf.input.value = v; joinBtn.disabled = v.length !== 4; });
    if (code) cf.input.value = cleanCode(code);
    joinBtn.disabled = cleanCode(cf.input.value).length !== 4;
    scr.enter = function (t) { if (t === cf.input && cleanCode(cf.input.value).length === 4) { t.blur(); joinCode(cf.input.value); } else t.blur(); };
    scr.first = function () { return !name.input.value ? name.input : code ? joinBtn : hostBtn; };
    scr.stops.push(function () { clearTimeout(pending); N.coop.link(false); });

    scr.coop = function (type, data) {
      if (type === 'rooms') {
        clear(rooms);
        data.rooms.forEach(function (r) {
          var li = el('li');
          add(li, el('span', '', r.name), el('span', 'count', r.players + ' / ' + r.max), button('JOIN', 'small', function () { joinCode(r.code); }));
          if (r.players >= r.max) li.lastChild.disabled = true;
          rooms.appendChild(li);
        });
        if (!data.rooms.length) rooms.appendChild(el('li', 'hx-dim', 'No open matches right now. Host one, or ask a friend for a code.'));
      } else if (type === 'error') {
        idle();
        if (data.code !== 'offline' || !opened) scr.say(coopSentence(data.code), 'bad');
        if (/^(no-room|full|build|started)$/.test(data.code)) cf.wrap.classList.add('bad');
      }
      else if (type === 'link') { if (data.up) { N.coop.list(); if (scr.msg.textContent === coopSentence('offline')) scr.say(''); } }
    };
    scr.every(3000, function () { N.coop.list(); });
    if (say) scr.say(say.text, say.tone);
    N.coop.link(true);
    N.coop.list();
    return push(scr);
  }

  function openLobby() {
    var scr = frame('lobby', 'CO-OP LOBBY', 'LEAVE');
    var cols = el('div', 'hx-cols even'), left = el('div', 'hx-col'), right = el('div', 'hx-col');
    var code = el('div', 'hx-code');
    var kind = el('p', 'hx-dim');
    var link = field({ label: 'The invite link' }); link.input.readOnly = true; link.wrap.hidden = true; link.wrap.classList.add('hx-link');
    var copied = el('p', 'hx-note');
    var copy = button('COPY LINK', 'small', function () {
      var url = location.origin + location.pathname + '?room=' + encodeURIComponent(N.coop.state().room.code);
      var ok = function () { copied.textContent = 'Link copied. Send it to the others.'; copied.className = 'hx-note good'; };
      var byHand = function () {
        // No clipboard here: show the link so it can be copied by hand.
        link.wrap.hidden = false; link.input.value = url; link.input.focus(); link.input.select();
        var done = false;
        try { done = doc.execCommand('copy'); } catch (e) { done = false; }
        if (done) ok(); else { copied.textContent = 'Copy the link above and send it to the others.'; copied.className = 'hx-note'; }
      };
      if (navigator.clipboard && navigator.clipboard.writeText) navigator.clipboard.writeText(url).then(ok, byHand); else byHand();
    });
    var copyRow = el('div', 'hx-row'); copyRow.appendChild(copy);
    add(left, el('div', 'hx-label', 'Match code'), code, copyRow, link.wrap, copied, kind);
    var playersLabel = el('div', 'hx-label');
    var players = el('ul', 'hx-players');
    add(right, playersLabel, players);
    add(cols, left, right);
    scr.body.appendChild(cols);
    var ready = button('READY', 'go', function () { N.coop.ready(!iAmReady()); });
    var start = button('START', 'go', function () { start.disabled = true; N.coop.start(); });
    add(scr.foot, ready, start);

    function me() { var r = N.coop.state().room; return r ? r.players.filter(function (p) { return p.id === r.you; })[0] : null; }
    function iAmReady() { var m = me(); return !!m && m.ready; }
    // Who left since the last look, said for ten seconds: "Rex left. You are the host now."
    var seen = null, news = '', newsUntil = 0, newsTimer = 0;
    scr.stops.push(function () { clearTimeout(newsTimer); });
    function departures(r) {
      if (seen) {
        var still = {}, left = [];
        r.players.forEach(function (p) { still[p.id] = true; });
        seen.players.forEach(function (p) { if (!still[p.id]) left.push(p.name || 'A player'); });
        if (left.length) {
          news = left.join(', ') + ' left.' + (seen.host !== r.you && r.host === r.you ? ' You are the host now.' : '');
          newsUntil = Date.now() + 10000;
          clearTimeout(newsTimer);
          newsTimer = setTimeout(function () { if (!scr.dead) render(); }, 10050);
        }
      }
      seen = { host: r.host, players: r.players.slice() };
      return Date.now() < newsUntil ? news + ' ' : '';
    }
    function render() {
      var r = N.coop.state().room;
      if (!r) return;
      var host = r.host === r.you, all = r.players.every(function (p) { return p.ready; }), lead = departures(r), wasOff = start.disabled;
      code.textContent = r.code;
      kind.textContent = r.open ? 'Open to anyone: listed under JOIN A MATCH.' : 'Invite only: people need the code or the link.';
      playersLabel.textContent = 'Players  ' + r.players.length + ' / ' + r.max;
      clear(players);
      r.players.forEach(function (p) {
        var li = el('li', 'hx-cut'), w = el('span', 'who', p.name);
        add(li, w);
        if (p.id === r.host) li.appendChild(el('span', 'hx-tag', 'HOST'));
        if (p.id === r.you) li.appendChild(el('span', 'hx-tag dim', 'YOU'));
        li.appendChild(el('span', 'mark' + (p.ready ? ' ready' : ''), p.ready ? 'READY' : 'NOT READY'));
        players.appendChild(li);
      });
      for (var i = r.players.length; i < r.max; i++) players.appendChild(el('li', 'hx-cut open', 'Open seat'));
      ready.hidden = host; start.hidden = !host;
      ready.textContent = iAmReady() ? 'NOT READY' : 'READY';
      ready.className = 'hx-btn hx-cut' + (iAmReady() ? '' : ' go');
      start.disabled = !all;
      if (host) scr.say(lead + (r.players.length === 1 ? 'You are alone here. Send the link, or start by yourself.' : all ? 'Everyone is ready.' : 'START lights up when everyone is ready.'), all && r.players.length > 1 ? 'good' : '');
      else scr.say(lead + (iAmReady() ? 'Waiting for the host to start.' : 'Press READY when you are set.'), '');
      if (host && wasOff && !start.disabled) refocus(scr);
    }
    scr.esc = function () { N.coop.leave(); closeAll(); };
    scr.first = function () { var r = N.coop.state().room; return r && r.host === r.you ? (start.disabled ? copy : start) : ready; };
    scr.coop = function (type, data) {
      if (type === 'players') render();
      else if (type === 'error') { render(); scr.say(coopSentence(data.code), 'bad'); }
    };
    render();
    return push(scr);
  }

  // After a co-op run: the team's result, and what next.
  function openCoopResult(m) {
    var scr = card('coop-result', 'Co-op run');
    scr.stat(num(m.score), 'Team score');
    scr.stat(String(m.wave | 0), 'Wave');
    var extra = '';          // a sentence about REMATCH that stays until the next press
    var rematch = button('REMATCH', 'go', function () {
      var sent = N.coop.rematch();
      rematch.disabled = !!sent;
      extra = sent === true ? '' : sent === 'later' ? 'The connection is down. REMATCH goes out as soon as it is back.' : 'No connection to the co-op relay. Wait for it to come back, then press REMATCH again.';
      render();
    });
    var leave = button('LEAVE', '', function () { N.coop.leave(); N.game('CoopEnd', ''); closeAll(); });
    add(scr.foot, rematch, leave);
    function render() {
      var s = N.coop.state(), r = s.room;
      if (!r) { rematch.hidden = true; leave.hidden = true; scr.say('', '', 'You are no longer in the match.'); return; }
      var host = r.host === r.you, names = r.players.map(function (p) { return p.name + (p.here ? '' : ' (away)'); }).join(', ');
      // A match the relay stopped did not end at the post: say so, or it reads as an ordinary loss.
      var stop = s.stop, why = !stop ? '' : stop.why === 'desync' ? 'The games went out of step' + (stop.tick ? ' at tick ' + stop.tick : '') + ', so the match was stopped. '
        : stop.why === 'time' ? 'The match reached its three-hour limit. ' : stop.why === 'log' ? 'The match ran out of room for orders. ' : '';
      rematch.hidden = !host;
      scr.say(host ? 'Go again?' : 'Waiting for the host', host ? '' : 'warn', extra || why + (host ? 'REMATCH takes everyone still here back to the lobby. Team: ' + names + '.' : 'The host can call a rematch. Team: ' + names + '.'));
    }
    scr.first = function () { return rematch.hidden ? leave : rematch; };
    scr.coop = function (type, data) {
      if (type === 'players' || type === 'link' || type === 'desync' || type === 'end') render();
      else if (type === 'error') { rematch.disabled = false; extra = coopSentence(data.code); render(); }
    };
    render();
    return push(scr, false, true);
  }

  // A short message with one button.
  function openNote(title, text) {
    var scr = frame('note', title);
    scr.el.classList.add('narrow');
    scr.body.appendChild(el('p', 'hx-lead', text));
    scr.foot.hidden = true;
    return push(scr);
  }

  N.coop.on(function (type, data) {
    var scr = top();
    if (type === 'link') renderStrip();
    if (type === 'room') { openLobby(); return; }
    if (type === 'start') { closeAll(); return; }
    if (type === 'dropped') { if (scr && scr.name === 'lobby') { openCoop(data.code || '', { text: 'The connection dropped and your seat in the lobby was given up. Press JOIN to go back in.', tone: 'bad' }); } return; }
    if (type === 'lost') { openNote('MATCH LOST', 'The connection to the match could not be brought back within a minute. The match goes on without you.'); return; }
    if (type === 'taken') { openNote('MATCH MOVED', 'This match was opened in another tab or window, which took your seat. Carry on there.'); return; }
    if (type === 'error' && N.coop.state().phase === 'match' && !(scr && scr.coop)) {
      notice('coop-error', data.code === 'limit' ? 'Paused too often\nwait a moment' : data.code === 'state' ? 'Not possible now' : '', true, 5000);
      return;
    }
    for (var i = 0; i < stack.length; i++) if (stack[i].coop) stack[i].coop(type, data);
  });

  // =====================================================================================
  // The strip over a running game
  // =====================================================================================
  var notices = {};         // key -> { text, warn, until }
  function notice(key, text, warn, ms, wide) {
    if (text) notices[key] = { text: text, warn: warn, until: ms ? Date.now() + ms : 0, wide: wide };
    else delete notices[key];
    if (ms) setTimeout(renderStrip, ms + 50);
    renderStrip();
  }
  function renderStrip() {
    var s = N.coop.state(), text = '', warn = false, wide = false, t = Date.now();
    for (var k in notices) {
      if (notices[k].until && notices[k].until < t) { delete notices[k]; continue; }
      text = notices[k].text; warn = notices[k].warn; wide = !!notices[k].wide;
    }
    if (s.reconnecting) { text = 'Reconnecting'; warn = true; wide = false; }
    else if (!text && s.phase === 'match' && !s.over && s.up && s.rtt > 250) text = s.rtt + ' ms';
    clear(strip);
    text.split('\n').forEach(function (line) { if (line) strip.appendChild(el('div', '', line)); });
    strip.className = 'hx-strip' + (warn ? ' warn' : '') + (wide ? ' wide' : '');
    strip.hidden = !text;
  }

  // =====================================================================================
  // What the game calls
  // =====================================================================================
  window.hordeMenu = function (what) {
    if (what === 'ranked') openRanked();
    else if (what === 'board') openBoard(false);
    else if (what === 'coop') openCoop('');
  };
  window.hordeRunEnd = function (json) {
    var m;
    try { m = typeof json === 'string' ? JSON.parse(json) : json; } catch (e) { m = null; }
    if (!m || !N.on) return;
    if (m.mode === 'ranked') openRankedResult(N.ranked.end(m), true);
    else if (m.mode === 'coop') {
      // Back in the lobby already (a rematch was called while the match ran): that is where the player belongs.
      if (N.coop.state().phase === 'lobby') return;
      N.coop.over(); openCoopResult(m);
    }
  };
  // A wave ended, so a run is going: no menu of ours may sit over it.
  var wave = window.hordeWave;
  window.hordeWave = function (json) { if (top() && N.ranked.active()) closeAll(); if (wave) wave(json); };

  // ---- start ----
  function boot() {
    doc.body.appendChild(root);
    doc.body.appendChild(strip);
    // The game is loaded when it has given the page its instance and the loading card is gone.
    var poll = setInterval(function () {
      var load = doc.getElementById('load');
      if (!window.game || (load && load.style.display !== 'none')) return;
      clearInterval(poll);
      ready();
    }, 250);
  }
  function ready() {
    if (!N.on) return;
    var job = N.ranked.job(), lost = N.ranked.lost();
    if (job && job.resumed) openRankedResult(job, true);
    else if (lost) notice('ranked-lost', lost.ended ? 'Your last ranked run did not reach the server: not counted' : 'Your ranked run ended with the reload: not counted', true, 12000, true);
    // An invite link is used once: the code leaves the address, so a later reload does not open CO-OP again.
    var m = /[?&]room=([A-Za-z]{4})(?:&|$)/.exec(location.search);
    if (m && window.history && history.replaceState) {
      try { history.replaceState(history.state, '', location.pathname + location.search.replace(/([?&])room=[^&]*(&|$)/, function (x, a, b) { return b ? a : ''; }) + location.hash); } catch (e) { /* kept in the address */ }
    }
    if (N.coop.restore()) return;
    if (m && !stack.length) openCoop(m[1]);
  }
  if (doc.body) boot(); else doc.addEventListener('DOMContentLoaded', boot);

  window.HordeOverlay = { close: closeAll, open: function () { return stack.map(function (s) { return s.name; }); } };
})();
