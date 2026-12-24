// "Som 3D" option of the Início (13/12: Estéreo+ and Som 7.1 left the screen, 3D is the only space sound). One tile, the switch = ligado.som71 + s71.d3
// (handled by S71.alterna in efeitos71.js). No module screen. The 3D puts every speaker (the 15 + sub of the 3D layout) at its own place through the
// ear's response (engine: fonte\Modulos\Espacial). Loads before telas/inicio.js (which draws the tile CSS). Name Est and its API (html, clique) kept for inicio.js. 14/12: the tile is the header of the Início card (title "Som 3D").
const Est = (() => {
  const S = App.estado;
  const sem = () => App.cabo.semSom();
  const ligado = () => typeof S71 !== 'undefined' && S71.aceso('s3d');
  const ruim = () => typeof S71 !== 'undefined' && S71.c71().suporte === false;
  const linha = () => ['s3d', 'Som 3D', ruim() ? 'Seu cabo só passa estéreo' : 'Com caixas no alto e atrás de você', ligado()];
  const dica = (l) => sem() ? `${l[1]}|${App.cabo.motivo()}: o som do PC só passa por aqui com um cabo virtual.`
    : `${l[1]}|Som de cinema com caixas no alto: cada uma no seu lugar, ao seu redor. · Clique: liga ou desliga`;
  const tile = (l, ic) => `<button class="tile ${l[3] ? 'on' : ''}" data-chave="${l[0]}" aria-pressed="${!!l[3]}" data-dica="${dica(l)}">${ic('d3')}<span class="sw"></span><b>${l[1]}</b><span class="d">${l[2]}</span></button>`;
  const html = (ic) => `<section class="opcoes ${sem() ? 'sem-cabo' : ''}" data-grupo="caixas"><div class="tiles um">${tile(linha(), ic)}</div></section>`;
  const raiz = () => document.querySelector('.t-inicio [data-grupo=caixas]');
  // repaint in place (keeps focus, the switch glides)
  const pinta = () => { const c = raiz(); if (!c) return; const l = linha(), t = c.querySelector('.tile'); if (!t) return;
    t.classList.toggle('on', !!l[3]); t.setAttribute('aria-pressed', !!l[3]); t.querySelector('.d').textContent = l[2]; };   // the card dims/lights by itself (CSS :has on .tile.on)
  addEventListener('fah:s71liga', pinta);

  const clique = (ev) => { if (!ev.target.closest('[data-chave]')) return true; S71.alterna('s3d'); pinta(); return true; };
  return { html, clique };
})();
