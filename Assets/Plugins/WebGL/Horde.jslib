mergeInto(LibraryManager.library, {
  HordeReady: function () { if (window.hordeReady) window.hordeReady(); },
  HordeProgress: function (p) { if (window.hordeProgress) window.hordeProgress(p); },
  // Canvas pixels to one CSS pixel.
  HordeDpr: function () {
    var c = Module.canvas;
    return c && c.clientWidth > 0 ? c.width / c.clientWidth : 1;
  },
  // Space to keep clear of a notch, in CSS pixels: left, right, top, bottom.
  HordeInset: function (side) { return window.hordeInset ? window.hordeInset(side) : 0; },
  HordeCoarse: function () { return window.matchMedia && window.matchMedia('(pointer: coarse)').matches ? 1 : 0; },
  HordeCanFull: function () { var d = document.documentElement; return d.requestFullscreen || d.webkitRequestFullscreen ? 1 : 0; },
  HordeFull: function () { if (window.hordeFull) window.hordeFull(); },
  // The system's reduce-motion setting: the first-run default of Reduce motion and flashing (Ui.Calm).
  HordeCalm: function () { return window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 1 : 0; },
  // The tab hidden (Game.Away): no frames are drawn, so a volume the game sets would not reach the sounds already
  // playing. The audio context is held instead (Unity's own handler pauses its sounds and picks them up again), and
  // let go on return, but only when it was held here: one the browser has not allowed yet is left alone.
  HordeHush__deps: ['$WEBAudio'],
  HordeHush: function (on) {
    try {
      var c = WEBAudio.audioContext;
      if (!c) return;
      if (on) { if (c.state === 'running') { Module.hordeHushed = true; c.suspend().catch(function () { }); } }
      else if (Module.hordeHushed) { Module.hordeHushed = false; c.resume().catch(function () { }); }
    } catch (e) { }
  },
  // The ranked, co-op and replay bridge (Game.Orders.cs). Each calls the page's function when there is one; a
  // page that throws does not take the game down with it.
  HordePage: function () { return typeof window.hordeMenu === 'function' ? 1 : 0; },
  HordeMenu: function (w) { try { if (window.hordeMenu) window.hordeMenu(UTF8ToString(w)); } catch (e) { console.error(e); } },
  HordeWave: function (j) { try { if (window.hordeWave) window.hordeWave(UTF8ToString(j)); } catch (e) { console.error(e); } },
  HordeRunEnd: function (j) { try { if (window.hordeRunEnd) window.hordeRunEnd(UTF8ToString(j)); } catch (e) { console.error(e); } },
  HordeCoopSend: function (c) { try { if (window.hordeCoopSend) window.hordeCoopSend(UTF8ToString(c)); } catch (e) { console.error(e); } },
  HordeCoopHash: function (t, h) { try { if (window.hordeCoopHash) window.hordeCoopHash(t, UTF8ToString(h)); } catch (e) { console.error(e); } },
  HordeCoopAsk: function (w) { try { if (window.hordeCoopAsk) window.hordeCoopAsk(UTF8ToString(w)); } catch (e) { console.error(e); } },
  // The language: the page and the game agree on localStorage 'horde.lang' (a choice made in SETTINGS), else the
  // browser's languages. HordeLang gives the game the candidates in order; HordeSetLang tells the page the one in use.
  HordeLang: function () {
    var s = '';
    try { s = window.hordeLangTags ? window.hordeLangTags() : (',' + (localStorage.getItem('horde.lang') || '') + ',' + (navigator.languages || [navigator.language || '']).join(',')); } catch (e) { }
    var n = lengthBytesUTF8(s) + 1, b = _malloc(n);
    stringToUTF8(s, b, n);
    return b;
  },
  HordeSetLang: function (c, keep) {
    var code = UTF8ToString(c);
    try { if (keep) localStorage.setItem('horde.lang', code); } catch (e) { }
    try { if (window.hordeLang) window.hordeLang(code); } catch (e) { console.error(e); }
  },
  HordeReplayResult: function (j) { try { if (window.hordeReplayResult) window.hordeReplayResult(UTF8ToString(j)); } catch (e) { console.error(e); } }
});
