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
  // The ranked, co-op and replay bridge (Game.Orders.cs). Each calls the page's function when there is one; a
  // page that throws does not take the game down with it.
  HordePage: function () { return typeof window.hordeMenu === 'function' ? 1 : 0; },
  HordeMenu: function (w) { try { if (window.hordeMenu) window.hordeMenu(UTF8ToString(w)); } catch (e) { console.error(e); } },
  HordeWave: function (j) { try { if (window.hordeWave) window.hordeWave(UTF8ToString(j)); } catch (e) { console.error(e); } },
  HordeRunEnd: function (j) { try { if (window.hordeRunEnd) window.hordeRunEnd(UTF8ToString(j)); } catch (e) { console.error(e); } },
  HordeCoopSend: function (c) { try { if (window.hordeCoopSend) window.hordeCoopSend(UTF8ToString(c)); } catch (e) { console.error(e); } },
  HordeCoopHash: function (t, h) { try { if (window.hordeCoopHash) window.hordeCoopHash(t, UTF8ToString(h)); } catch (e) { console.error(e); } },
  HordeCoopAsk: function (w) { try { if (window.hordeCoopAsk) window.hordeCoopAsk(UTF8ToString(w)); } catch (e) { console.error(e); } },
  HordeReplayResult: function (j) { try { if (window.hordeReplayResult) window.hordeReplayResult(UTF8ToString(j)); } catch (e) { console.error(e); } }
});
