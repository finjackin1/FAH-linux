// Parametric EQ: strip of the chosen point (type, gain, frequency, width, on/off, delete), under the big chart drawn by equalizador.js.
// Hook App.eqParam {html(H, pre), pinta(el, H), novo, liga, remover, removido} called by equalizador.js (Som and Mic).
const EQP = (() => {
  // filter shape icons (24x16, one stroke, same weight)
  const ICO = { pico: 'M1 13C7 13 8 3 12 3S17 13 23 13', grave: 'M1 4H6C10 4 11 12 15 12H23', agudo: 'M1 12H9C13 12 14 4 18 4H23',
    pb: 'M1 5H12C16 5 18 8 22 14', pa: 'M2 14C6 8 8 5 12 5H23' };
  const icone = (t) => `<svg class="ico-f" viewBox="0 0 24 16"><path d="${ICO[t]}"/></svg>`;
  // selected/off classes on every [data-card], type buttons lit
  const marca = (el, H) => { el.querySelectorAll('[data-card]').forEach((c) => { const i = +c.dataset.card, b = H.E.bandas[i]; if (!b) return;
      c.classList.toggle('sel', i === H.E.sel); c.classList.toggle('off', !b.on); c.classList.toggle('sem', b.t === 'pb' || b.t === 'pa'); });
    el.querySelectorAll('[data-tset]').forEach((t) => { const [i, tt] = t.dataset.tset.split(':'); t.classList.toggle('on', H.E.bandas[i]?.t === tt); }); };
  return { ICO, icone, marca };
})();
document.head.insertAdjacentHTML('beforeend', `<style>
.ico-f{width:24px;height:16px;fill:none;stroke:currentColor;stroke-width:1.75;stroke-linecap:round;stroke-linejoin:round}
.pq .vb{flex:1;min-width:0;display:flex;flex-direction:column;justify-content:flex-end;position:relative}
/* the chart is behind this area: only the strip and the preamp take the mouse */
.pq .vb [data-slot]{pointer-events:auto}
/* strip of the chosen band: one line */
.pq .vb [data-slot],.pq .vb .vazio{flex:none;height:76px}
.pq .vb [data-slot]{container-type:inline-size;position:relative;z-index:5}
.pq .vb .insp{height:100%;border-radius:20px;background:var(--pn);padding:0 16px;display:flex;align-items:center;justify-content:space-between;gap:8px}
.pq .vb .insp.troca>*{animation:vbTroca .18s ease-out}
@keyframes vbTroca{from{opacity:0}}
.pq .vb .insp .tps{display:flex}
.pq .vb .tps button{width:44px;height:40px;border:0;border-radius:20px;background:none;color:var(--fg2);display:grid;place-items:center;cursor:pointer;transition:background .2s,color .2s}
.pq .vb .tps button:hover{background:#303034;color:var(--fg)}.pq .vb .tps button.on{background:#f5f5f7;color:#111}
.pq .vb .tipo{display:none;border:0;height:40px;padding:0 10px;border-radius:20px;background:#303034;color:var(--fg);align-items:center;gap:6px;cursor:pointer}
.pq .vb .tipo:hover{background:#3c3c41}.pq .vb .tipo .seta{width:10px;height:10px;transition:transform .2s}.pq .vb .tipo.aberto .seta{transform:rotate(180deg)}
.pq .vb .tpop{position:absolute;left:0;bottom:calc(100% + 8px);width:200px;padding:6px;border-radius:16px;background:#222225;border:1px solid #38383d;box-shadow:0 12px 40px #000a;display:none;opacity:0;visibility:hidden;pointer-events:none;transform:translateY(6px);transition:opacity .15s,transform .15s,visibility 0s .15s}
.pq .vb .tpop.on{opacity:1;visibility:visible;pointer-events:auto;transform:none;transition:opacity .15s,transform .15s}
.pq .vb .tpop button{width:100%;height:40px;border:0;border-radius:10px;background:none;color:var(--fg);font:400 14px var(--fonte);padding:0 12px;display:flex;align-items:center;gap:12px;cursor:pointer}
.pq .vb .tpop button:hover,.pq .vb .tpop button:focus-visible{background:#38383d}.pq .vb .tpop button.on{font-weight:600}.pq .vb .tpop button.on .ico-f{color:var(--ac)}
.pq .vb .insp .kn{display:grid;grid-template-columns:auto auto;column-gap:8px;align-items:center;text-align:left}
.pq .vb .insp .kn svg{width:60px;height:60px;grid-row:1/3}.pq .vb .insp .kn b{align-self:end;white-space:nowrap}.pq .vb .insp .kn .v{align-self:start;white-space:nowrap;min-width:52px}
.pq .vb .insp .liga .c-switch::before{content:"";position:absolute;inset:-8px 0}
.pq .vb .insp .liga{min-width:44px;height:40px;display:grid;place-items:center}
.pq .vb .insp .del{width:40px;height:40px;border:0;border-radius:20px;background:none;color:var(--fg2);display:grid;place-items:center;cursor:pointer;transition:.15s}
.pq .vb .insp .del svg{width:20px;height:20px}.pq .vb .insp .del:hover{background:rgba(255,69,58,.18);color:var(--perigo)}
.pq .vb .insp .tps,.pq .vb .insp .tipo,.pq .vb .insp .kn{transition:opacity .2s,background .2s}.pq .vb .insp.off .tps,.pq .vb .insp.off .tipo,.pq .vb .insp.off .kn{opacity:.35}
.pq .vb .insp.sai{animation:vbSai .2s ease-in both;pointer-events:none}@keyframes vbSai{to{opacity:0;transform:translateY(6px)}}
.pq .vb .vazio{border-radius:20px;background:var(--pn);display:grid;place-items:center;color:var(--fg2);font-size:14px;animation:vbTroca .25s ease-out both}
@container (max-width:750px){.pq .vb .insp .tps{display:none}.pq .vb .tipo{display:flex}.pq .vb .tpop{display:block}.pq .vb .insp{padding:0 10px 0 12px;gap:4px}.pq .vb .insp .kn{column-gap:4px}.pq .vb .insp .kn svg{width:52px;height:52px}}
</style>`);
(() => {
  let feito = -1;   // point shown in the strip
  const VAZIO = '<div class="vazio">Clique para criar um ponto</div>';
  const insp = (H, i) => { const b = H.E.bandas[i];
    return `<div class="insp troca ${b.on ? '' : 'off'}" data-card="${i}">
      <div class="tps">${H.TIPOS.map(([t, n]) => `<button data-tset="${i}:${t}" title="${n}">${EQP.icone(t)}</button>`).join('')}</div>
      <button class="tipo" data-tipos="1" title="Tipo do filtro"><svg class="ico-f" viewBox="0 0 24 16"><path data-ti/></svg><svg class="seta" viewBox="0 0 12 12"><path d="M2.5 7.5 6 4l3.5 3.5"/></svg></button>
      ${H.knob(`b.${i}.g`, 'Ganho')}${H.knob(`b.${i}.f`, 'Frequência')}${H.knob(`b.${i}.q`, 'Largura')}
      <span class="liga" title="Liga ou desliga esta banda">${UI.switch(b.on, { banda: i })}</span><button class="del" data-del="${i}" title="Excluir esta banda (Delete)">${UI.ico('lixo')}</button></div>
      <div class="tpop">${H.TIPOS.map(([t, n]) => `<button data-tset="${i}:${t}">${EQP.icone(t)}${n}</button>`).join('')}</div>`; };
  const menu = (el, on) => { el.querySelector('.tpop')?.classList.toggle('on', on); el.querySelector('.tipo')?.classList.toggle('aberto', on); };
  App.eqParam = {
    html(H, pre) { feito = -1; return `<div class="faders">${pre}<div class="vb">${H.E.bandas.length ? '<div data-slot></div>' : VAZIO}</div></div>`; },
    // new point: pinta() fades its strip in. false = not on screen (caller rebuilds)
    novo(el) { const vb = el.querySelector('.vb'); if (!vb) return false; feito = -1;
      if (!vb.querySelector('[data-slot]')) { vb.querySelector('.vazio')?.remove(); vb.insertAdjacentHTML('beforeend', '<div data-slot></div>'); } return true; },
    liga(el) {
      // type menu (narrow strip): opens on its button; picking, clicking away, Esc or the window losing focus closes it
      const aberto = () => el.isConnected && el.querySelector('.tpop.on');
      el.addEventListener('click', (e) => { if (e.target.closest('[data-tipos]')) menu(el, !aberto()); else if (e.target.closest('.tpop [data-tset]')) menu(el, false); });
      document.addEventListener('pointerdown', (e) => { if (aberto() && !e.target.closest('.tpop,[data-tipos]')) menu(el, false); }, true);
      addEventListener('blur', () => aberto() && menu(el, false));
      addEventListener('keydown', (e) => { if (e.key === 'Escape' && aberto()) { e.preventDefault(); e.stopImmediatePropagation(); menu(el, false); } }, true); },
    // delete point i, step 1 (before the data changes): strip fades. step 2 (already gone): next one's strip or the empty note
    remover(el, i) { if (!el.querySelector('.vb')) return false; menu(el, false); el.querySelector(`.insp[data-card="${i}"]`)?.classList.add('sai'); return true; },
    removido(el, H) { const vb = el.querySelector('.vb'); feito = -1; if (!vb || H.E.bandas.length) return; vb.querySelector('[data-slot]')?.remove(); vb.insertAdjacentHTML('beforeend', VAZIO); },
    pinta(el, H) { const E = H.E, slot = el.querySelector('[data-slot]');
      if (slot && E.bandas[E.sel] && feito !== E.sel) { feito = E.sel; slot.innerHTML = insp(H, E.sel); }
      EQP.marca(el, H);
      const b = E.bandas[E.sel]; if (b) slot?.querySelector('[data-ti]')?.setAttribute('d', EQP.ICO[b.t]); },
  };
})();
