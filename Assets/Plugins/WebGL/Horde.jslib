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
  HordeFull: function () { if (window.hordeFull) window.hordeFull(); }
});
