// Dev screen (08/11): every engine knob, only in dev mode (flag file usuario\config\dev -> window.FAH_DEV). The user UI stays fixed.
// App.estado.dev = flat {key: value}; missing key = shipped value. ponte.js sends 'dev' (dev mode only); Efeitos Modulo.Dev() reads it.
(() => {
  if (!window.FAH_DEV) return;
  document.head.insertAdjacentHTML('beforeend', `<style>
  .t-dev{--ac:var(--som)}
  .t-dev .pag{display:flex;flex-direction:column;gap:24px;padding-bottom:64px}
  .t-dev .topo{display:flex;align-items:center;gap:16px}
  .t-dev h1{margin:0;font-size:26px;font-weight:700;letter-spacing:-.5px;flex:1}
  .t-dev .cols{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:16px;align-items:start}
  .t-dev .col{display:flex;flex-direction:column;gap:16px;min-width:0}
  .t-dev .grupo{background:var(--bg2);border-radius:12px;overflow:hidden}
  .t-dev .grupo>h4{margin:0;padding:12px 16px 4px;font-size:12px;font-weight:600;letter-spacing:.4px;text-transform:uppercase;color:var(--fg2)}
  .t-dev .linha{min-height:44px;display:flex;align-items:center;gap:8px;padding:6px 16px;position:relative}
  .t-dev .linha+.linha::before{content:"";position:absolute;left:16px;right:0;top:0;height:.5px;background:var(--linha)}
  .t-dev .nome{width:128px;flex:none;font-size:13px;color:var(--fg)}
  .t-dev .linha.sw .nome{flex:1;width:auto}
  .t-dev .vl{width:72px;flex:none;text-align:right;font-size:12px;color:var(--fg2);font-variant-numeric:tabular-nums}
  .t-dev .c-segmento{flex:none}.t-dev .c-segmento button{padding:0 14px;height:28px}
  .t-dev .bt{border:0;height:32px;padding:0 14px;border-radius:8px;background:var(--controle);color:var(--fg);font:500 13px var(--fonte);cursor:pointer;white-space:nowrap;flex:none;transition:background .2s,transform .1s}
  .t-dev .bt:hover{background:var(--controle-forte)}.t-dev .bt:active{transform:scale(.97)}
  .t-dev .cx{display:grid;grid-template-columns:110px 1fr 64px 1fr 56px auto auto;align-items:center;gap:8px}
  .t-dev .cx .nome{width:auto}
  .t-dev .cx .rot{font-size:11px;color:var(--fg3);text-transform:uppercase;letter-spacing:.4px}
  .t-dev .dica{margin:0;padding:2px 16px 12px;font-size:12px;line-height:16px;color:var(--fg2)}
  .t-dev .sobe{animation:entra .5s var(--curva) backwards}</style>`);

  const E = App.estado;
  if (!E.dev || typeof E.dev !== 'object') E.dev = {};
  const D = () => E.dev;
  // key: [min, max, shipped, unit]
  const N = {};

  const B = {};
  Object.entries(N).forEach(([k, [a, b]]) => (UI.escalas['dev_' + k] = { de: (p) => a + (b - a) * p / 100, para: (v) => (v - a) / (b - a) * 100 }));
  const val = (k) => (D()[k] ?? N[k]?.[2] ?? B[k]);
  const txt = (k, v) => { const u = N[k][3]; return u === 'hz' ? (v < 1 ? 'desligado' : UI.hz(v)) : UI.num(v, 2) + u; };
  const pos = (k, v) => UI.escalas['dev_' + k].para(v);

  const sl = (k, nome) => `<div class="linha"><span class="nome">${nome}</span>${UI.slider(pos(k, val(k)), { k, escala: 'dev_' + k, padrao: pos(k, N[k][2]) })}<span class="vl" data-vl="${k}">${txt(k, val(k))}</span></div>`;
  const sw = (k, nome) => `<div class="linha sw"><span class="nome">${nome}</span>${UI.switch(!!val(k), { k })}</div>`;
  const G = (nome, linhas) => `<section class="grupo sobe"><h4>${nome}</h4>${linhas}</section>`;

  const pagina = () => `<div class="pag">
    <div class="topo sobe"><h1>Dev</h1><button class="bt" data-padrao-tudo="1">Voltar ao padrão</button></div>
    <div class="cols">
      <div class="col">${G('Sessão', `<div class="linha sw"><span class="nome">Iniciar do zero</span>${UI.switch(!!window.FAH_ZERO, { zero: 1 })}</div>`
          + '<p class="dica">Ligado: toda vez que o FAH abrir, começa tudo no padrão (EQ plano, módulos e efeitos desligados) e nada desta sessão fica salvo. Só esta opção é lembrada. Vale a partir da próxima abertura.</p>')}
      </div>
    </div></div>`;

  App.tela({ id: 'dev', classe: 't-dev rolagem',
    montar(el) {
      el.innerHTML = pagina();
      el.querySelectorAll('.sobe').forEach((s, i) => (s.style.animationDelay = i * 40 + 'ms'));
      if (el._ok) return; el._ok = 1;
      el.addEventListener('c:mudou', (e) => { const { valor, dados } = e.detail, k = dados.k;
        if (dados.zero) { window.FAH_ZERO = !!valor; App.motor.enviar({ tipo: 'zero', on: !!valor }); App.toast?.(valor ? 'Na próxima abertura o FAH começa do zero' : 'Na próxima abertura o FAH volta a lembrar os ajustes', 4000); return; }
        if (!k) return;
        if (k in B) D()[k] = !!valor;
        else if (k in N) { const v = +UI.escalas['dev_' + k].de(valor).toFixed(4); D()[k] = v; el.querySelector(`[data-vl="${k}"]`).textContent = txt(k, v); } });
      el.addEventListener('click', (e) => {
        if (e.target.closest('[data-padrao-tudo]')) { E.dev = {}; el.innerHTML = pagina(); App.toast?.('Tudo de volta ao padrão', 3000); } });
    } });
  UI.icones.dev = '<path d="M8 6 2 12l6 6"/><path d="M16 6l6 6-6 6"/><path d="M14 4l-4 16"/>';
  App.dock({ id: 'dev', icone: 'dev', dica: 'Dev', tela: 'dev', ordem: 10 });
})();
