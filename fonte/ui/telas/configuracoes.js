// Screen: settings = ONE page of tiles (remake 18/12, user: "terrible, new look"): update card, Geral = toggle TILES (icon + name, lit in the group color when on),
// Atalhos = form "key box + key box = action list" and the added ones below; Geral = tiles. Backup (export/import/Peace/daily copy) is OFF the screen:
// engine code kept, abrirPeq kept unused, cfg.backupDiario forced false. Tips on hover.
// App.estado.cfg goes to the host through ponte.js (VIGIA 'cfg') and Janela.AplicarCfg applies it (Run key, "inicioRapido", hotkeys, tray, updates).
// Host -> here: 'cfginfo' {versao, inicio, atalhosFalha, podeAtualizar, ultimoBackup}, 'atualizacao' {estado, versao, pct, erro}.
// App.estado.attUlt = time of the last finished update check (saved by the host like any state key).
(() => {
  const css = `
  .t-cfg .pag{display:flex;flex-direction:column;gap:18px;max-width:1040px;margin:0 auto;padding-bottom:24px}
  .t-cfg h1{margin:0;font-size:var(--t-tela);font-weight:600;letter-spacing:-.3px;font-family:var(--fonte-d)}
  .t-cfg .grade{display:grid;grid-template-columns:5fr 7fr;gap:16px 20px;align-items:start;--h:clamp(76px,11vh,100px)}
  .t-cfg .col{display:flex;flex-direction:column;gap:18px;min-width:0}
  .t-cfg .grupo{display:flex;flex-direction:column;gap:8px}
  .t-cfg .grupo>h4{display:flex;align-items:center;gap:8px;margin:0;padding:0 2px;font-size:13px;font-weight:600;color:var(--fg2)}
  .t-cfg .grupo>h4 .ico{width:15px;height:15px}
  .t-cfg .pecas{display:grid;gap:8px}
  .t-cfg .p4{grid-template-columns:repeat(4,1fr)}.t-cfg .p2{grid-template-columns:repeat(2,1fr)}
  /* tile: off = quiet, on = tinted with the group color (--c) */
  .t-cfg .tg{position:relative;display:flex;flex-direction:column;justify-content:space-between;align-items:flex-start;gap:6px;min-height:var(--h);padding:12px;border:1px solid transparent;border-radius:14px;background:var(--bg2);color:var(--fg);font:500 13px/16px var(--fonte);text-align:left;cursor:pointer;min-width:0;
    transition:background .25s,border-color .25s,opacity .25s,transform .1s}
  .t-cfg .tg:hover{border-color:var(--linha-forte,rgba(255,255,255,.16))}.t-cfg .tg:active{transform:scale(.97)}
  .t-cfg .tg>i{display:flex;color:var(--fg3);transition:color .25s}.t-cfg .tg>i .ico{width:24px;height:24px}
  .t-cfg .tg>span{display:block;max-width:100%}
  .t-cfg .tg .pt{position:absolute;right:11px;top:11px;width:8px;height:8px;border-radius:50%;background:var(--controle);transition:background .25s,box-shadow .25s}
  .t-cfg .tg.on{background:color-mix(in srgb,var(--c) 17%,var(--bg2));border-color:color-mix(in srgb,var(--c) 42%,transparent)}
  .t-cfg .tg.on>i{color:var(--c)}.t-cfg .tg.on .pt{background:var(--c);box-shadow:0 0 8px var(--c)}
  .t-cfg .tg.acao:hover>i{color:var(--c)}
  .t-cfg .tg.perigo{background:#3a1d1d;color:#ffb4a8}.t-cfg .tg.perigo>i{color:#ff8a7a}
  .t-cfg .tg.fecha{opacity:.38;pointer-events:none}.t-cfg .tg.some{display:none}.t-cfg .tg.lin{gap:12px}.t-cfg .tg.lin>span{flex:1}.t-cfg .tg.lin>i .ico{width:20px;height:20px}.t-cfg .tg.lin .pt{top:50%;margin-top:-4px}.t-cfg .tg.lin:not(.some){animation:entra .3s var(--curva)}
  .t-cfg .tg.cx{cursor:default}.t-cfg .tg.cx:hover{border-color:transparent}.t-cfg .tg.cx:active{transform:none}.t-cfg .tg.s2{grid-column:span 2}.t-cfg .tg.s4{grid-column:1/-1}.t-cfg .tg.lin{flex-direction:row;align-items:center;justify-content:space-between;min-height:50px;padding:8px 12px}.t-cfg .tg.lin>span{font-size:13px;color:var(--fg)}
  .t-cfg .tg.cx>span{color:var(--fg2);font-size:12px}
  .t-cfg .tg small{font-size:11px;color:var(--fg3);font-weight:400}
  .t-cfg .c-segmento{flex:none;max-width:100%}.t-cfg .c-segmento button{padding:0 11px;height:28px}
  /* shortcuts (Discord style): a form on top (pick the action, record the keys, Adicionar), the added ones listed BELOW it; nothing is preset on screen */
  .t-cfg .nv{display:flex;flex-direction:column;gap:10px;padding:12px;border-radius:14px;background:var(--bg2)}
  .t-cfg .gr{display:flex;align-items:center;gap:8px}
  .t-cfg .igual{flex:none;font-size:15px;font-weight:600;color:var(--fg3)}
  .t-cfg .sl{position:relative;flex:2.2 1 0;min-width:0}
  .t-cfg .sel{width:100%;display:flex;align-items:center;justify-content:flex-start;gap:8px;height:36px;padding:0 34px 0 12px;text-overflow:ellipsis;border:1px dashed var(--linha);border-radius:9px;background:none;color:var(--fg3);font:500 12px var(--fonte);cursor:pointer;white-space:nowrap;overflow:hidden;transition:background .2s,border-color .2s,color .2s}
  .t-cfg .sel:hover{border-color:var(--fg3);color:var(--fg2)}
  .t-cfg .sel.tem{border-style:solid;border-color:transparent;background:var(--controle);color:var(--fg)}
  .t-cfg .menu{position:absolute;z-index:5;left:0;right:0;top:calc(100% + 4px);display:flex;flex-direction:column;padding:4px;border-radius:11px;background:var(--bg3,#2c2c2e);box-shadow:0 10px 30px rgba(0,0,0,.5);animation:entra .18s var(--curva) backwards}
  .t-cfg .op{height:34px;padding:0 10px;border:0;border-radius:8px;background:none;color:var(--fg2);font:500 12.5px var(--fonte);text-align:left;cursor:pointer;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
  .t-cfg .op:hover{background:var(--controle);color:var(--fg)}.t-cfg .op.on{color:var(--fg);background:var(--controle-forte)}
  .t-cfg .aviso-nv{font-size:11.5px;color:#ffb4a8;padding:0 2px}
  .t-cfg .rec{flex:1 1 0;min-width:0;display:flex;align-items:center;justify-content:center;gap:5px;height:36px;padding:0 10px;border:1px dashed var(--linha);border-radius:9px;background:none;color:var(--fg3);font:500 12px var(--fonte);cursor:pointer;white-space:nowrap;overflow:hidden;transition:background .2s,border-color .2s,color .2s}
  .t-cfg .rec:hover{border-color:var(--fg3);color:var(--fg2)}
  .t-cfg .rec.tem{border-style:solid;border-color:transparent;background:var(--controle);color:var(--fg)}
  .t-cfg .rec.ouve{border-style:solid;border-color:transparent;background:#ff453a;color:#fff;animation:cfg-pulsa 1s infinite}
  @keyframes cfg-pulsa{50%{background:#c9302a}}
  .t-cfg kbd{font:600 12px var(--fonte);color:var(--fg);background:var(--controle-forte);border-radius:6px;display:inline-block;height:22px;line-height:22px;padding:0 8px;min-width:22px;text-align:center;box-shadow:inset 0 -2px 0 rgba(0,0,0,.35)}
  .t-cfg .rec.ouve kbd{background:rgba(0,0,0,.25);color:#fff}.t-cfg .mais{font-size:12px;color:var(--fg3);font-weight:600}.t-cfg .rec.ouve .mais{color:#fff}
  .t-cfg .sel.pronto{border-style:solid;border-color:transparent;background:#ff9f0a;color:#1c1c1e}
  .t-cfg .sel.pronto:hover{background:#ffb02e;color:#1c1c1e}.t-cfg .sel.pronto:active{transform:scale(.98)}.t-cfg .sel.pronto b{font-weight:700}
  .t-cfg .seta{position:absolute;right:0;top:0;bottom:0;width:32px;display:flex;align-items:center;justify-content:center;border:0;border-radius:0 9px 9px 0;background:none;color:inherit;cursor:pointer;color:var(--fg3)}
  .t-cfg .sel.pronto+.seta{color:#1c1c1e}.t-cfg .seta:hover{color:var(--fg)}.t-cfg .sel.pronto+.seta:hover{color:#000}
  .t-cfg .seta svg{transition:transform .2s}.t-cfg .seta[aria-expanded=true] svg{transform:rotate(180deg)}
  .t-cfg .lista{display:flex;flex-direction:column;gap:6px}
  .t-cfg .li{display:flex;align-items:center;gap:10px;min-height:38px;padding:5px 6px 5px 12px;border-radius:11px;background:var(--bg2);animation:entra .35s var(--curva) backwards}
  .t-cfg .li>b{flex:1;min-width:0;font-size:13px;font-weight:500;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
  .t-cfg .li .teclas{display:flex;align-items:center;gap:4px;flex:none}
  .t-cfg .li em{font-style:normal;font-size:11px;font-weight:600;color:#ffb4a8}
  .t-cfg .li .rm{flex:none;width:26px;height:26px;border:0;border-radius:50%;background:none;color:var(--fg3);font-size:16px;line-height:1;cursor:pointer;transition:background .2s,color .2s}
  .t-cfg .li .rm:hover{background:rgba(255,69,58,.2);color:#ff6a5f}
  /* update card */
  .t-cfg .att{position:relative;display:flex;flex-direction:column;gap:14px;background:var(--bg2);border-radius:16px;padding:16px;border:1px solid transparent;transition:border-color .3s,background .3s;overflow:hidden}
  .t-cfg .att.nova{border-color:rgba(10,132,255,.6);background:linear-gradient(135deg,#0d2440,var(--bg2) 70%)}
  .t-cfg .att .topo{display:flex;align-items:center;gap:14px}
  .t-cfg .att .icone{box-shadow:var(--sombra-icone);border-radius:12px;flex:none}
  .t-cfg .att .txt{flex:1;min-width:0}
  .t-cfg .att .txt b{display:flex;align-items:center;flex-wrap:wrap;gap:4px 8px;font-size:17px;font-weight:600;line-height:21px}
  .t-cfg .att .txt b .v{font-size:13px;font-weight:500;color:var(--fg2)}.t-cfg .att .txt b .ico{width:17px;height:17px;color:var(--ok)}
  .t-cfg .att .txt span{display:block;font-size:12px;color:var(--fg2);margin-top:2px;line-height:16px;transition:color .2s}
  .t-cfg .att.erro .txt span{color:#ffb4a8}
  .t-cfg .att .base{display:flex;align-items:center;gap:8px}
  .t-cfg .att .bt{flex:1;height:34px;display:flex;align-items:center;justify-content:center;gap:8px;border:0;border-radius:10px;background:var(--controle);color:var(--fg);font:500 13px var(--fonte);cursor:pointer;white-space:nowrap;transition:background .2s,transform .1s}
  .t-cfg .att .bt:hover{background:var(--controle-forte)}.t-cfg .att .bt:active{transform:scale(.97)}.t-cfg .att .bt:disabled{opacity:.5;cursor:default;transform:none}
  .t-cfg .att .bt.ac{background:var(--mic);color:#fff}.t-cfg .att .bt.ac:hover{background:#2a94ff}
  .t-cfg .att .bt .ico{width:15px;height:15px}
  .t-cfg .att .auto{flex:none;display:flex;align-items:center;gap:7px;height:34px;padding:0 12px;border:1px solid transparent;border-radius:10px;background:var(--controle);color:var(--fg2);font:500 13px var(--fonte);cursor:pointer;transition:background .25s,color .25s,border-color .25s}
  .t-cfg .att .auto i{width:8px;height:8px;border-radius:50%;background:var(--fg3);transition:background .25s,box-shadow .25s}
  .t-cfg .att .auto.on{color:var(--fg);background:color-mix(in srgb,var(--mic) 20%,var(--bg2));border-color:color-mix(in srgb,var(--mic) 45%,transparent)}.t-cfg .att .auto.on i{background:var(--mic);box-shadow:0 0 8px var(--mic)}
  .t-cfg .att .notas{border:0;background:none;color:var(--mic);font:500 12px var(--fonte);cursor:pointer;padding:0}
  .t-cfg .barra-att{position:absolute;left:0;right:0;bottom:0;height:3px;background:var(--controle);opacity:0;transition:opacity .2s}
  .t-cfg .att.ocupado .barra-att{opacity:1}
  .t-cfg .barra-att i{display:block;height:100%;background:var(--mic);transition:width .14s linear}
  .t-cfg .gira{animation:cfg-gira 1s linear infinite}@keyframes cfg-gira{to{transform:rotate(360deg)}}
  .t-cfg .sobe{animation:entra .5s var(--curva) backwards}
  @media (max-height:700px){.t-cfg .grade{--h:62px}.t-cfg .pag,.t-cfg .col{gap:14px}.t-cfg .pag{padding-bottom:6px}}
  body.sem-anim *,body.sem-anim *::before,body.sem-anim *::after{animation-duration:.001s!important;animation-delay:0s!important;transition-duration:.001s!important;transition-delay:0s!important}`;
  document.head.insertAdjacentHTML('beforeend', `<style>${css}</style>`);
  const E = App.estado;
  const PADRAO = { minimizado: true, xBandeja: true, iconeEstado: true, anim: true, backupDiario: false, backupQtd: 7, autoAtualizar: true, inicioRapido: false,
    atalhos: { ligar: '', mic: '', preset: '', abrir: '', segurar: '' } };   // 04/12: no preset keys, the user picks them
  E.cfg = { ...PADRAO, ...(E.cfg || {}), atalhos: { ...PADRAO.atalhos, ...(E.cfg?.atalhos || {}) } };
  if (!E.cfg.atalhosV2) {                            // once: old defaults saved before 04/12 are cleared (same rule in Configuracoes.cs)
    const ANTIGOS = { ligar: 'Ctrl + Alt + F', mic: 'Ctrl + Alt + M', preset: 'Ctrl + Alt + →', abrir: 'Ctrl + Alt + A' };
    for (const id in ANTIGOS) if (E.cfg.atalhos[id] === ANTIGOS[id]) E.cfg.atalhos[id] = '';
    E.cfg.atalhosV2 = true; }
  E.cfg.backupDiario = false;                        // Backup left the screen (engine code kept for when it returns): no hidden daily copy
  delete E.atalhos; delete E.cfgSec;                // old keys (prototype / side-menu version)
  const C = E.cfg, info = () => E.cfginfo || {};
  const NOMES = { ligar: 'Ligar / desligar o som e o mic', mic: 'Microfone no mudo', segurar: 'Segurar para o mic ficar mudo', preset: 'Próximo preset do EQ', abrir: 'Abrir o FAH' };
  const CURTO = { ligar: 'Ligar / desligar', mic: 'Mic no mudo', segurar: 'Segurar p/ mudo', preset: 'Próximo preset', abrir: 'Abrir o FAH' };   // card names
  const NOTAS = 'https://github.com/finjackin1/FAH-linux/releases/latest';   // allowed in Janela.Sites

  // animations off: CSS ones via body class, script ones (Element.animate) run instantly
  const animar = Element.prototype.animate;
  Element.prototype.animate = function (k, o) { if (!C.anim) o = typeof o === 'number' ? 1 : { ...(o || {}), duration: 1, delay: 0 }; return animar.call(this, k, o); };
  const poeAnim = () => document.body.classList.toggle('sem-anim', !C.anim);
  if (document.body) poeAnim(); else addEventListener('DOMContentLoaded', poeAnim);

  // last finished check, kept even while this screen was never opened
  addEventListener('fah:atualizacao', (e) => { if (['em-dia', 'pronta', 'erro'].includes(e.detail?.estado)) E.attUlt = Date.now(); });

  const SV = {
    power: '<path d="M12 3v8"/><path d="M6.3 6.8a8 8 0 1 0 11.4 0"/>', janela: '<rect x="3" y="4.5" width="18" height="15" rx="2.5"/><path d="M3 9h18"/>',
    tecla: '<rect x="2.5" y="6" width="19" height="12" rx="2.5"/><path d="M6.5 10h1M10.5 10h1M14.5 10h1M8 14h8"/>',
    caixa: '<path d="M3.5 8 12 3.5 20.5 8v8L12 20.5 3.5 16z"/><path d="M3.5 8 12 12.5 20.5 8M12 12.5v8"/>',
    cabo: '<path d="M4 12h4M16 12h4"/><rect x="8" y="8" width="8" height="8" rx="2"/>', nuvem: '<path d="M12 4v11"/><path d="m7 10 5 5 5-5"/><path d="M4 19.5h16"/>',
    raio: '<path d="M13 3 5 13.5h6L10 21l8-10.5h-6z"/>', ok: '<path d="m5 12.5 4.5 4.5L19 7.5"/>', gira: '<path d="M20 12a8 8 0 1 1-2.4-5.7"/><path d="M20 4v4.5h-4.5"/>', roda: '<path d="M20 12a8 8 0 1 1-8-8"/>',
    escondido: '<rect x="3" y="4.5" width="18" height="15" rx="2.5"/><path d="M8 15h8"/>', fechax: '<rect x="3" y="4.5" width="18" height="15" rx="2.5"/><path d="m9.5 9.5 5 5m0-5-5 5"/>',
    meio: '<circle cx="12" cy="12" r="8.5"/><path d="M12 3.5a8.5 8.5 0 0 1 0 17z" fill="currentColor"/>', brilho: '<path d="M12 3v4M12 17v4M3 12h4M17 12h4M5.6 5.6l2.8 2.8M15.6 15.6l2.8 2.8M18.4 5.6l-2.8 2.8M8.4 15.6l-2.8 2.8"/>',
    sobe: '<path d="M12 15V4"/><path d="m7.5 8.5 4.5-4.5 4.5 4.5"/><path d="M4 19.5h16"/>', ajustes: '<path d="M5 4v6M5 14v6M12 4v10M12 18v2M19 4v3M19 11v9"/><path d="M3 12h4M10 16h4M17 9h4"/>',
    agenda: '<rect x="3.5" y="5" width="17" height="15" rx="2.5"/><path d="M3.5 10h17M8 3v4M16 3v4"/>', pilha: '<path d="M12 3 3 7.5 12 12l9-4.5z"/><path d="m3 12 9 4.5 9-4.5M3 16.5 12 21l9-4.5"/>' };
  const ico = (n, w = 2, cl = '') => `<svg class="ico ${cl}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="${w}" stroke-linecap="round" stroke-linejoin="round">${SV[n]}</svg>`;
  const GRUPOS = { geral: ['Geral', 'janela', '#30d158'], atalhos: ['Atalhos', 'tecla', '#ff9f0a'] };
  const inicio = () => C.inicio ?? !!info().inicio;
  const ligada = (k) => (k === 'inicio' ? inicio() : !!C[k]);
  const fecha = (se) => (se && !ligada(se) ? 'fecha' : '');        // se = the tile only works while that setting is on (it dims)
  // tiles: T = on/off, A = action button, B = box that holds its own control (segment)
  const T = (k, nome, ic, cor, dica, se, cl = '', at = '') => `<button class="tg ${cl} ${ligada(k) ? 'on' : ''} ${fecha(se)}" ${at} data-tg="${k}" ${se ? `data-se="${se}"` : ''} aria-pressed="${ligada(k)}" style="--c:${cor}" data-dica="${dica}"><i>${ico(ic)}</i><span>${nome}</span><b class="pt"></b></button>`;
  const A = (attr, nome, ic, cor, dica) => `<button class="tg acao" ${attr} style="--c:${cor}" data-dica="${dica}"><i>${ico(ic)}</i><span>${nome}</span></button>`;
  // shortcuts: keys drawn as  Ctrl + Alt + H  (one cap per key, a "+" between)
  const capas = (t) => t.split(' + ').map((x) => `<kbd>${x}</kbd>`).join('<span class="mais">+</span>');
  const G = (g, corpo, cl = '') => { const [n, ic, cor] = GRUPOS[g];
    return `<section class="grupo sobe"><h4><span style="color:${cor};display:flex">${ico(ic)}</span>${n}</h4><div class="pecas ${cl}">${corpo}</div></section>`; };
  const pagina = () => `<div class="pag">
    <h1 class="sobe">Configurações</h1>
    <div class="grade">
      <div class="col">
        <section class="att sobe" data-att></section>
        ${G('geral', T('inicio', 'Iniciar com o sistema', 'power', '#30d158', 'Iniciar com o sistema|O FAH abre sozinho quando o PC liga')
          + A('data-cabo-tela="1"', 'Cabo virtual', 'cabo', '#bf5af2', 'Cabo virtual|Procura o cabo de novo e mostra o que funciona'), 'p2')}
      </div>
      <div class="col">
        <section class="grupo sobe"><h4><span style="color:#ff9f0a;display:flex">${ico('tecla')}</span>Atalhos</h4>
          <div class="nv" data-nv></div><div class="lista" data-lista></div></section>
      </div>
    </div></div>`;

  // update card: text per host state (Atualizador: procurando, em-dia, baixando, pronta, erro; none = not checked this session)
  const quando = (t) => { if (!t) return ''; const d = new Date(t), h = d.toTimeString().slice(0, 5), hoje = new Date().toDateString();
    return d.toDateString() === hoje ? `hoje, ${h}` : new Date(Date.now() - 864e5).toDateString() === d.toDateString() ? `ontem, ${h}` : d.toLocaleDateString('pt-BR'); };
  const estadoAtt = () => { const a = E.atualizacao || {}, v = info().versao || '—', nv = a.versao || '';
    if (info().podeAtualizar === false) return { tit: `FAH <span class="v">${v}</span>`, sub: 'Versão para Linux', bt: '', tom: '' };
    return ({
      procurando: { tit: `FAH <span class="v">${v}</span>`, sub: 'Procurando…', bt: 'Procurando…', tom: 'ocupado', bar: 30 },
      'em-dia': { tit: `${ico('ok', 2.4)}FAH ${v} em dia`, sub: `Procurado ${quando(E.attUlt) || 'agora'}`, bt: 'Procurar de novo', tom: 'ok', ic: 'nuvem' },
      baixando: { tit: `Baixando a ${nv}`, sub: `${a.pct ?? 0}%`, bt: 'Baixando…', tom: 'ocupado', bar: a.pct ?? 0 },
      pronta: { tit: `Versão ${nv} pronta<button class="notas" data-notas="1">O que mudou</button>`, bt: 'Instalar e reiniciar', tom: 'nova', ic: 'gira', instalar: 1,
        sub: info().podeAtualizar ? 'O FAH fecha, troca e abre de novo. Seus ajustes ficam.' : 'Esta cópia não se troca sozinha: baixe a nova no GitHub.' },
      erro: { tit: 'Não deu para procurar', sub: a.erro || 'erro desconhecido', bt: 'Tentar de novo', tom: 'erro', ic: 'nuvem' },
    })[a.estado] || { tit: `FAH <span class="v">${v}</span>`, sub: E.attUlt ? `Procurado ${quando(E.attUlt)}` : 'Ainda não procurou', bt: 'Procurar atualizações', tom: '', ic: 'nuvem' }; };

  // .peq / EqualizerAPO text -> Equalizer (som), parametric bands
  const abrirPeq = () => { const i = document.createElement('input'); i.type = 'file'; i.accept = '.peq,.txt';
    i.onchange = async () => { const f = i.files[0]; if (!f) return; const r = App.eqImportar ? App.eqImportar(await f.text(), f.name.replace(/\.[^.]+$/, '')) : 'O Equalizador não está carregado.';
      App.toast?.(r, 5000); }; i.click(); };
  const mudou = () => (E.cfg = C);                  // ponte.js watches App.estado.cfg (JSON diff) and sends it
  // key name for the host's RegisterHotKey parser (Janela.cs): modifiers + one key from e.code (layout-proof)
  const tecla = (c) => /^Key[A-Z]$/.test(c) ? c[3] : /^Digit\d$/.test(c) ? c[5] : /^F\d{1,2}$/.test(c) ? c : /^Numpad\d$/.test(c) ? 'Num ' + c[6]
    : { ArrowRight: '→', ArrowLeft: '←', ArrowUp: '↑', ArrowDown: '↓', Space: 'Espaço', Enter: 'Enter', Tab: 'Tab', Insert: 'Insert', Home: 'Home', End: 'End', PageUp: 'PageUp', PageDown: 'PageDown' }[c] || null;
  const mods = (e) => [e.ctrlKey && 'Ctrl', e.altKey && 'Alt', e.shiftKey && 'Shift', e.metaKey && 'Win'].filter(Boolean);
  App.teclas = { tecla, mods, NOMES };               // the preset manager's own hotkeys (eq-presets.js) use the same names

  App.tela({ id: 'config', classe: 't-cfg rolagem',
    montar(el) {
      el.innerHTML = pagina();
      el.querySelectorAll('.sobe').forEach((s, i) => (s.style.animationDelay = i * 40 + 'ms'));
      let pintado = '';
      // full card paint only when the state changes; download ticks patch the bar and the % (no redraw)
      const att = () => { const c = el.querySelector('[data-att]'); if (!c) return; const s = estadoAtt(), est = (E.atualizacao || {}).estado || '';
        if (est === 'baixando' && pintado === 'baixando') { c.querySelector('.barra-att i').style.width = s.bar + '%'; c.querySelector('.txt span').textContent = s.sub; return; }
        pintado = est; c.className = `att ${s.tom}`;
        const topo = `<div class="topo">${UI.icone('efeitos', 48, 'linear-gradient(135deg,#ff9f0a,#0a84ff)')}<div class="txt"><b>${s.tit}</b><span>${s.sub}</span></div></div>`;
        if (!s.bt) { c.innerHTML = topo; return; }        // nothing to look for: version only
        c.innerHTML = topo + `<div class="base"><button class="auto ${C.autoAtualizar ? 'on' : ''}" data-tg="autoAtualizar" aria-pressed="${!!C.autoAtualizar}" data-dica="Atualizar sozinho|Procura e baixa a versão nova quando o FAH abre"><i></i>Automático</button>
          <button class="bt ${s.tom === 'nova' ? 'ac' : ''}" data-att-bt data-acao="${s.instalar ? 'instalar' : 'procurar'}" ${s.tom === 'ocupado' || (s.instalar && !info().podeAtualizar) ? 'disabled' : ''}>${s.tom === 'ocupado' ? ico('roda', 2.2, 'gira') : ico(s.ic)}${s.bt}</button></div>
          <div class="barra-att"><i style="width:${s.bar || 0}%"></i></div>`; };
      att();
      if (el._ok) return; el._ok = 1;
      // nova = what is being built: a = 1st box (Ctrl/Alt/Shift/Win held), k = 2nd box (one key), id = the chosen action. grav = box being recorded ('a' | 'k' | '')
      let grav = '', menu = false, nova = { id: '', a: '', k: '', parc: '', msg: '' };
      const juntas = () => [nova.a, nova.k].filter(Boolean).join(' + ');
      const pronto = () => !!(nova.id && nova.k && (nova.a || nova.id === 'segurar'));   // "segurar" may be a lone key
      const dobra = () => { el.querySelectorAll('[data-se]').forEach((r) => r.classList.toggle('fecha', !ligada(r.dataset.se)));
        el.querySelectorAll('[data-so]').forEach((r) => r.classList.toggle('some', !ligada(r.dataset.so))); };   // so = shown only while that setting is on
      // shortcuts, Discord style: form (action + keys + Adicionar) and, below it, the list of the ones already added. Adding clears the form.
      const pintaForm = () => { const f = el.querySelector('[data-nv]'); if (!f) return;
        const cx = (q, v, vazio, ouvindo, dica) => `<button class="rec ${grav === q ? 'ouve' : v ? 'tem' : ''}" data-rec="${q}" data-dica="${dica}">${grav === q ? (nova.msg || (q === 'a' && nova.parc ? capas(nova.parc) : ouvindo)) : v ? capas(v) : vazio}</button>`;
        const ok = pronto(), sem1 = nova.id && nova.k && !nova.a && nova.id !== 'segurar';
        f.innerHTML = `<div class="gr">${cx('a', nova.a, 'Tecla 1', 'Segure e solte…', 'Primeira caixa|Clique, segure Ctrl, Alt, Shift ou Win (juntos, se quiser) e solte.|Esc cancela, Delete limpa.')}
          <span class="igual">+</span>${cx('k', nova.k, 'Tecla 2', 'Aperte a tecla…', 'Segunda caixa|Clique e aperte uma tecla (letra, número, F1…).|Esc cancela, Delete limpa.')}
          <span class="igual">=</span>
          <div class="sl"><button class="sel ${ok ? 'pronto' : nova.id ? 'tem' : ''} ${menu ? 'on' : ''}" ${ok ? 'data-add data-dica="Definir o atalho|Clique para guardar"' : 'data-sel'}>${ok ? `<b>${NOMES[nova.id]}</b>` : nova.id ? NOMES[nova.id] : 'O que faz'}</button>
          <button class="seta" data-sel aria-expanded="${menu}" aria-label="Lista de ações"><svg viewBox="0 0 24 24" width="14" height="14" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><path d="m6 9 6 6 6-6"/></svg></button>
          ${menu ? `<div class="menu">${Object.keys(NOMES).map((id) => `<button class="op ${nova.id === id ? 'on' : ''}" data-op="${id}">${NOMES[id]}</button>`).join('')}</div>` : ''}</div></div>
          ${sem1 ? '<div class="aviso-nv">Falta a primeira caixa (Ctrl, Alt, Shift ou Win). Só “Segurar para o mic ficar mudo” aceita tecla sozinha.</div>' : ''}`; };
      const pintaLista = () => { const l = el.querySelector('[data-lista]'); if (!l) return; const falha = info().atalhosFalha || [];
        l.innerHTML = Object.keys(NOMES).filter((id) => C.atalhos[id]).map((id) => `<div class="li"><b>${CURTO[id]}</b>${falha.includes(id) ? `<em data-dica="${info().atalhosMotivo ? `Não funciona|${info().atalhosMotivo.replace(/[&"<|]/g, "’")}` : 'Em uso|Outro programa já usa essas teclas. Escolha outras.'}">${info().atalhosMotivo ? 'não funciona' : 'em uso'}</em>` : ''}<span class="teclas">${capas(C.atalhos[id])}</span><button class="rm" data-rm="${id}" data-dica="Tirar o atalho">×</button></div>`).join(''); };
      const paraGravar = () => { if (!grav) return; grav = ''; nova.parc = ''; nova.msg = ''; pintaForm(); };
      pintaForm(); pintaLista();
      // host info: patch only what changed
      addEventListener('fah:cfginfo', () => { pintaLista();
        const ini = el.querySelector('[data-tg=inicio]'); if (ini && C.inicio === undefined) ini.classList.toggle('on', inicio());
        dobra(); pintado = ''; att(); });
      addEventListener('fah:atualizacao', att);
      el.addEventListener('click', (e) => {
        const tg = e.target.closest('[data-tg]'); if (tg) { const k = tg.dataset.tg, v = !ligada(k); C[k] = v; mudou(); if (k === 'anim') poeAnim();
          tg.classList.toggle('on', v); tg.setAttribute('aria-pressed', v); return dobra(); }
        if (e.target.closest('[data-sel]')) { menu = !menu; grav = ''; nova.parc = ''; nova.msg = ''; return pintaForm(); }
        const op = e.target.closest('[data-op]'); if (op) { nova.id = op.dataset.op; nova.msg = ''; menu = false; return pintaForm(); }
        const rc = e.target.closest('[data-rec]'); if (rc) { grav = rc.dataset.rec; menu = false; nova[grav] = ''; nova.parc = ''; nova.msg = ''; return pintaForm(); }
        if (e.target.closest('[data-add]')) { const id = nova.id, t = juntas(); if (!pronto()) return;
          Object.keys(C.atalhos).forEach((o) => { if (o !== id && C.atalhos[o] === t) C.atalhos[o] = ''; });   // one combo, one action
          const tp = App.estado.eq2?.teclas; if (tp) for (const p in tp) if (tp[p] === t) delete tp[p];        // also a preset's own hotkey
          C.atalhos[id] = t; mudou(); nova = { id: '', a: '', k: '', parc: '', msg: '' }; grav = ''; pintaForm(); return pintaLista(); }
        const rm = e.target.closest('[data-rm]'); if (rm) { C.atalhos[rm.dataset.rm] = ''; mudou(); return pintaLista(); }
        if (e.target.closest('[data-cabo-tela]')) return App.cabo.abrir();
        if (e.target.closest('[data-notas]')) return App.motor.enviar({ tipo: 'abrir', url: NOTAS });
        const at = e.target.closest('[data-att-bt]'); if (at) App.motor.enviar({ tipo: 'atualizar', acao: at.dataset.acao }); });
      addEventListener('keydown', (e) => { if (!grav || !el.isConnected) return; e.preventDefault(); e.stopImmediatePropagation(); if (e.repeat) return;
        if (e.key === 'Escape') return paraGravar();
        const m = mods(e), k = tecla(e.code); nova.msg = '';
        if ((e.key === 'Delete' || e.key === 'Backspace') && !m.length) { nova[grav] = ''; nova.parc = ''; return pintaForm(); }
        if (grav === 'a') {                                   // 1st box: only Ctrl/Alt/Shift/Win; it is stored when they are all released (keyup below)
          if (k) { nova.msg = 'Aqui só Ctrl, Alt, Shift ou Win'; return pintaForm(); }
          nova.parc = m.join(' + '); return pintaForm(); }
        if (!k) return;                                       // 2nd box: a modifier alone is ignored, wait for the key
        nova.k = k; grav = ''; pintaForm(); }, true);
      addEventListener('keyup', (e) => { if (grav !== 'a' || !el.isConnected || !nova.parc) return;
        if (e.ctrlKey || e.altKey || e.shiftKey || e.metaKey) return;
        e.preventDefault(); nova.a = nova.parc; nova.parc = ''; grav = nova.k ? '' : 'k'; pintaForm(); }, true);   // goes on to the 2nd box
      addEventListener('pointerdown', (e) => { if (!el.isConnected) return; if (grav && !e.target.closest('[data-rec]')) paraGravar();
        if (menu && !e.target.closest('.sl')) { menu = false; pintaForm(); } }, true);
    } });
  App.dock({ id: 'config', icone: 'engr', dica: 'Configurações', curto: 'Ajustes', tela: 'config', ordem: 9 });
})();
