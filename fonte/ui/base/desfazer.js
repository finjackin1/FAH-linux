// Ctrl+Z / Ctrl+Y (also Ctrl+Shift+Z) for every saved setting, back to the moment FAH was opened.
// How: the settings live in App.estado (same keys ponte.js sends to the engine). A timer takes a snapshot; when it changes and stays still
// (350 ms, or the pointer is released) it becomes one history step, so a whole drag = 1 step. Undo/redo put the snapshot back IN PLACE
// (modules hold references to these objects), the engine gets it through ponte.js as for any change, and the screen on view is drawn again.
// Not covered: what is not a setting (Windows mixer volumes, devices turned off, live levels) and text typed in a field (the field keeps its own Ctrl+Z).
// The start point follows the state until the first click/key, so what FAH adjusts by itself while opening is not an undo step.
(() => {
  const CHAVES = ['eq2', 'eqmic', 'ligado', 's71', 'ordem', 'ruido', 'voz', 'vm', 'ducking', 'micperfil', 'micmudo', 'cfg'];
  const SOLTAS = { eq2: ['sel', 'aqBuscas', 'aqRecentes'], eqmic: ['sel', 'aqBuscas', 'aqRecentes'] };   // not settings: selected band, search history
  const MAX = 300, ESPERA = 350;
  const hist = []; let i = 0, interagiu = false, baixo = false, pend = '', desde = 0, aplicando = false;

  const foto = () => { const o = {}; for (const k of CHAVES) { const v = App.estado[k]; if (v === undefined) continue; const c = JSON.parse(JSON.stringify(v)); if (c && typeof c === 'object') (SOLTAS[k] || []).forEach((s) => delete c[s]); o[k] = c; } return JSON.stringify(o); };
  const casa = (d, s) => (d && s && typeof d === 'object' && typeof s === 'object' && Array.isArray(d) === Array.isArray(s) ? junta(d, s) : s);
  const junta = (d, s) => { if (Array.isArray(s)) { s.forEach((x, n) => { d[n] = casa(d[n], x); }); d.length = s.length; return d; }
    Object.keys(d).forEach((k) => { if (!(k in s)) delete d[k]; }); Object.keys(s).forEach((k) => { d[k] = casa(d[k], s[k]); }); return d; };

  const poe = (txt) => { const o = JSON.parse(txt); aplicando = true;
    try { for (const k of CHAVES) { if (!(k in o)) continue; const at = App.estado[k];
        if (at && typeof at === 'object' && o[k] && typeof o[k] === 'object') { (SOLTAS[k] || []).forEach((s) => { if (s in at) o[k][s] = at[s]; }); junta(at, o[k]); if (SOLTAS[k] && Array.isArray(at.bandas)) at.sel = Math.max(0, Math.min(at.sel | 0, at.bandas.length - 1)); }
        else App.estado[k] = o[k]; } }
    finally { aplicando = false; }
    hist[i] = foto(); pend = ''; App.redesenhar(); dispatchEvent(new CustomEvent('fah:desfeito')); };

  const fecha = () => { if (!pend) return; hist.length = i + 1; hist.push(pend); if (hist.length > MAX) hist.shift(); i = hist.length - 1; pend = ''; };
  const tique = () => { if (aplicando) return; const s = foto();
    if (!interagiu) { hist[0] = s; i = 0; return; }
    if (s === hist[i]) { pend = ''; return; }
    if (s !== pend) { pend = s; desde = performance.now(); return; }
    if (!baixo && performance.now() - desde >= ESPERA) fecha(); };
  const aviso = (t) => App.toast?.(t, 1600);
  // a change still moving (animation of Zerar, a preset...) is waited for, so the step holds the final value, not a frame in the middle
  const quando = (f) => { tique(); const falta = pend ? ESPERA - (performance.now() - desde) : 0; if (falta > 0) setTimeout(() => { tique(); f(); }, falta + 130); else f(); };
  const desfaz = () => quando(() => { if (pend) fecha(); if (i <= 0) return aviso('Já está como quando o FAH abriu'); i--; poe(hist[i]); aviso(i ? 'Desfeito' : 'Desfeito · de volta ao início'); });
  const refaz = () => quando(() => { if (pend) fecha(); if (i >= hist.length - 1) return aviso('Nada para refazer'); i++; poe(hist[i]); aviso('Refeito'); });

  hist.push(foto()); setInterval(tique, 120);
  const primeira = () => { if (interagiu) return; tique(); interagiu = true; };
  addEventListener('pointerdown', () => { primeira(); baixo = true; }, true);
  const solta = () => { baixo = false; };
  addEventListener('pointerup', solta, true); addEventListener('pointercancel', solta, true);
  addEventListener('wheel', primeira, { capture: true, passive: true });
  addEventListener('keydown', (e) => { primeira();
    const c = e.ctrlKey || e.metaKey; if (!c || e.altKey) return;
    const k = e.key.toLowerCase(), z = k === 'z' && !e.shiftKey, y = k === 'y' || (k === 'z' && e.shiftKey); if (!z && !y) return;
    if (e.target.closest?.('input,textarea,select,[contenteditable]') || baixo) return;   // typing: the field keeps its own undo
    if (document.querySelector('.a-veu,.c-editar,.nome-preset,.t-cfg .rec.ouve')) return;                   // Presets / AutoEQ windows have their own Cancelar
    e.preventDefault(); e.stopImmediatePropagation(); z ? desfaz() : refaz(); }, true);
  App.desfazer = { desfaz, refaz, passos: () => ({ i, total: hist.length - 1 }) };
})();
