// Small browser helpers for the Chaos web app (Blazor calls these through JS interop).
window.chaos = {
  languages: () => (navigator.languages && navigator.languages.length ? navigator.languages : [navigator.language || 'en']),
  pixelRatio: () => window.devicePixelRatio || 1,
  // Keyboard shortcuts for the whole page, except while typing in a form field.
  keys: (app) => document.addEventListener('keydown', (e) => {
    if (e.ctrlKey || e.metaKey || e.altKey || e.target.closest('input, select, textarea')) return;
    if (![' ', 'r', 'R', 'ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Escape'].includes(e.key)) return;
    if (e.key === ' ' && e.target.closest('button, a')) return; // space presses the focused button
    e.preventDefault();
    app.invokeMethodAsync('Key', e.key);
  }),
  // WebGL lets Skia draw on the graphics card; without it, Skia draws on the processor.
  webgl: () => { try { const c = document.createElement('canvas'); return !!(c.getContext('webgl2') || c.getContext('webgl')); } catch { return false; } },
  load: key => localStorage.getItem(key),
  save: (key, value) => localStorage.setItem(key, value),
  setLang: code => { document.documentElement.lang = code; },
  // Browsers only play sound after the user has interacted with the page; Blazor calls this from a click or tap.
  music: on => {
    const a = document.getElementById('music');
    if (!a) return;
    a.volume = 0.6;
    if (on && !document.hidden) a.play().catch(() => {}); else a.pause();
  },
};
// Pause the music while the tab is hidden; resume it when the tab comes back, if it was playing.
document.addEventListener('visibilitychange', () => {
  const a = document.getElementById('music');
  if (!a) return;
  if (document.hidden) { a.dataset.wasPlaying = a.paused ? '' : '1'; a.pause(); }
  else if (a.dataset.wasPlaying) a.play().catch(() => {});
});
