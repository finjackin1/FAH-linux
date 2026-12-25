// Screen: start = "Palco central" (remake 02/12, chosen by the user from 3 structures). 13/12: no top bar: the Som | Microfone toggle lives on the
// dock buttons Início and Equalizador (App.vista, shared), and the master "Ligado" switch is gone (Ligar buttons only show while a path is off).
// 14/12 (layout H): ONE card = the effect of the side. Header: icon, name, line, compare/listen buttons, switch (Som = 3D, modulos/estereo.js; Microfone = Cancelar ruído:
// click on the name opens its screen). Then the device name + color legend, then the live spectrum bars (blue = before the EQ, orange = what it added, purple = noise taken).
// The Equalizador of each side is its own dock tab. Estéreo+, Som 7.1, Alterar voz and Abaixar o resto left the screen (code kept, not loaded). Navigation = bottom tab bar (App.dock).
// App.estado.ordem stays for the engine (Motor.Ordenar). Live data: motor, niveis, s71auto, cabo71, mic.
(() => {
  const css = `
  .t-inicio{overflow:hidden}
  .t-inicio .b{position:absolute;inset:0;display:flex;flex-direction:column}
  .t-inicio .b.mic{--ac:var(--mic);--ac-fundo:var(--mic-fundo)}
  .t-inicio :focus-visible{outline:2px solid var(--fg2);outline-offset:2px}
  .t-inicio button{font:inherit;color:inherit;border:0;background:none;cursor:pointer;padding:0}
  .t-inicio .sw{width:44px;height:24px;border-radius:12px;background:transparent;box-shadow:inset 0 0 0 1.5px var(--fg3);position:relative;flex:none;transition:background .25s,box-shadow .25s;display:block}
  .t-inicio .sw::after{content:"";position:absolute;left:4px;top:4px;width:16px;height:16px;border-radius:50%;background:var(--fg2);transition:left .25s var(--curva),background .25s}
  .t-inicio .sw.on,.t-inicio .tile.on>.sw{background:var(--ac);box-shadow:none}.t-inicio .sw.on::after,.t-inicio .tile.on>.sw::after{left:24px;background:#111}
  .t-inicio main{flex:1;min-height:0;padding:24px 48px 16px;display:flex;flex-direction:column;gap:16px;overflow-y:auto;overflow-x:hidden}
  /* stage: what is happening right now */
  .t-inicio .hero{flex:1 0 auto;min-height:300px;background:var(--bg1);border-radius:24px;box-shadow:inset 0 0 0 1px var(--linha);padding:24px 32px 0;display:flex;flex-direction:column;position:relative;overflow:hidden}
  .t-inicio .luz{position:absolute;left:0;right:0;bottom:0;height:60%;background:radial-gradient(60% 100% at 50% 100%,var(--ac-fundo),transparent);pointer-events:none;opacity:.2;transition:opacity .18s linear}
  .t-inicio .b.desl .luz{opacity:0!important}
  /* 14/12 (user, layout H): the card IS the effect. On = accent outline; off = darker card, header and device text dimmed to 38% (Material disabled), bars/legend/axis stay */
  .t-inicio .hero{transition:background .3s,box-shadow .3s;min-height:340px}
  .t-inicio .hero:has(.tile.on){box-shadow:inset 0 0 0 1.5px var(--ac)}
  .t-inicio .hero:has(.tile:not(.on)){background:color-mix(in srgb,var(--bg1) 55%,#000)}
  .t-inicio .hero:has(.tile:not(.on)) .luz{opacity:0!important}
  /* header: tile pieces (display:contents) + buttons + switch share one grid */
  .t-inicio .efeito{position:relative;z-index:2;display:grid;grid-template-columns:auto 1fr auto auto;grid-template-rows:auto auto;column-gap:16px;align-items:center;width:100%}
  .t-inicio .opcoes,.t-inicio .tiles,.t-inicio .tile{display:contents}
  .t-inicio .tile{text-align:left}
  .t-inicio .tile>svg{grid-column:1;grid-row:1/3;width:48px;height:48px;color:var(--fg2);transition:color .3s,opacity .3s}
  .t-inicio .tile.on>svg{color:var(--ac)}
  .t-inicio .tile>b{grid-column:2;grid-row:1;margin:0;font:600 40px/48px var(--fonte-d);letter-spacing:-.8px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;cursor:pointer;transition:opacity .3s}
  .t-inicio .tile>.d{grid-column:2;grid-row:2;font-size:16px;line-height:24px;color:var(--fg2);white-space:nowrap;overflow:hidden;text-overflow:ellipsis;cursor:pointer;transition:opacity .3s}
  .t-inicio .tile>.sw{grid-column:4;grid-row:1/3;margin-left:8px;width:52px;height:28px;border-radius:14px}
  .t-inicio .tile>.sw::after{width:20px;height:20px;left:4px;top:4px}
  .t-inicio .tile.on>.sw::after{left:28px}
  .t-inicio .tile:focus-visible>.sw{outline:2px solid var(--fg2);outline-offset:3px}   /* the tile itself has no box: its switch shows the focus */
  .t-inicio .hero:has(.tile:not(.on)) .tile>svg{color:var(--fg3);opacity:.38}
  .t-inicio .hero:has(.tile:not(.on)) :is(.tile>b,.tile>.d,.acoes,.big b,.big span){opacity:.38}
  .t-inicio .b.mic .hero:has(.tile:not(.on)) .leg .nc{display:none}
  /* device row: label + big name + line on the left, color legend on the right */
  .t-inicio .linha{position:relative;z-index:1;display:flex;align-items:flex-start;justify-content:space-between;gap:32px;margin-top:44px}
  .t-inicio .big{flex:1;min-width:0}
  .t-inicio .big small{display:block;color:var(--fg3);font-size:14px;line-height:20px;margin-bottom:6px}
  .t-inicio .big b{display:block;font:600 32px/40px var(--fonte-d);letter-spacing:-.4px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;transition:opacity .3s}
  .t-inicio .big span{color:var(--fg2);display:block;font-size:16px;line-height:24px;margin-top:2px;transition:opacity .3s}.t-inicio .big span.erro{color:#ffb4a8}
  .t-inicio .leg{display:flex;gap:20px;flex:none;font-size:14px;line-height:20px;color:var(--fg3);padding-top:2px}
  /* bars: below the device block, never behind the text */
  .t-inicio .graf{position:relative;flex:1 1 auto;min-height:110px;margin-top:16px}
  .t-inicio .spec{position:absolute;left:0;right:0;top:0;bottom:30px;display:flex;gap:5px;opacity:.9}
  .t-inicio .spec i{flex:1;position:relative}
  .t-inicio .spec b,.t-inicio .spec s,.t-inicio .spec u,.t-inicio .spec q{position:absolute;inset:0;transform-origin:bottom;text-decoration:none}
  .t-inicio .spec q{background:var(--nc);opacity:.75;transform:scaleY(0)}   /* Microfone: what Cancelar ruído took away, above the voice */
  .t-inicio .spec q::before,.t-inicio .spec q::after{content:none}
  .t-inicio .spec b{background:var(--mic);transform:scaleY(.02);transition:opacity .35s}   /* sound entering the equalizer */
  .t-inicio .spec s{background:var(--som);transform:scaleY(0)}     /* what the equalizer added, stacked on top */
  .t-inicio .spec u{opacity:0}                                     /* peak mark: a 2 px line moved with the whole box */
  .t-inicio .spec u::after{content:"";position:absolute;left:0;right:0;bottom:0;height:2px;background:var(--fg2)}
  .t-inicio .spec i::after{content:"";position:absolute;left:50%;bottom:0;width:4px;height:4px;margin-left:-2px;border-radius:50%;background:var(--fg3);opacity:0;transition:opacity .35s}
  .t-inicio .spec.mudo b{opacity:0}.t-inicio .spec.mudo i::after{opacity:.55}   /* silence: soft dotted line */
  .t-inicio .eixo{position:absolute;left:0;right:0;bottom:6px;height:16px;font-size:14px;line-height:16px;color:var(--fg3);pointer-events:none}
  .t-inicio .eixo span{position:absolute;transform:translateX(-50%)}
  .t-inicio .leg em{font-style:normal}
  .t-inicio .leg em::before{content:"";display:inline-block;width:10px;height:10px;border-radius:3px;margin-right:8px;background:var(--mic)}
  .t-inicio .leg em.eq::before{background:var(--som)}
  .t-inicio .leg em.nc::before{background:var(--nc)}
  .t-inicio{--nc:#bf5af2}   /* Cancelar ruído on the Microfone bars: its own color, apart from the voice (blue) and the boost (orange) */
  .t-inicio .acoes{grid-column:3;grid-row:1/3;display:flex;gap:12px;transition:opacity .3s}
  .t-inicio .btn{height:44px;border-radius:22px;padding:0 20px;font-size:15px;display:flex;align-items:center;gap:8px;background:var(--bg2);box-shadow:inset 0 0 0 1px var(--linha);font-weight:600;transition:background .2s,transform .15s,color .2s;white-space:nowrap}
  .t-inicio .btn:hover{background:var(--bg2-hover)}.t-inicio .btn:active{transform:scale(.97)}
  .t-inicio .btn svg{width:22px;height:22px;color:var(--fg2)}
  .t-inicio .btn.segura{background:var(--ac);color:#111;box-shadow:none}.t-inicio .btn.segura svg{color:#111}
  .t-inicio .btn.ouve{background:var(--mic);color:#111;box-shadow:none}.t-inicio .btn.ouve svg{color:#111}
  .t-inicio .btn.forte{background:var(--fg);color:#111;box-shadow:none}.t-inicio .btn.forte svg{color:#111}
  .t-inicio .btn[disabled]{opacity:.4;pointer-events:none}.t-inicio .btn.apagada{opacity:.4;cursor:default}.t-inicio .btn.apagada:hover{background:var(--bg2);transform:none}
  /* the effect tile (header pieces, rules above): needs a cable that is not there = dimmed, a click on it repeats the reason */
  .t-inicio .sem-cabo .tile>*,.t-inicio .tile.sem-cabo>*{opacity:.4;cursor:default}
  @keyframes i-sobe{from{opacity:0;transform:translateY(12px)}}
  .t-inicio .sobe{animation:i-sobe .45s var(--curva) backwards;animation-delay:calc(var(--i,0) * 55ms)}
  @keyframes i-vem-d{from{opacity:0;transform:translateX(48px)}}
  @keyframes i-vem-e{from{opacity:0;transform:translateX(-48px)}}
  .t-inicio .b.vem-d .hero{animation:i-vem-d .25s var(--curva) backwards}
  .t-inicio .b.vem-e .hero{animation:i-vem-e .25s var(--curva) backwards}
  .i-dica{position:fixed;z-index:99;max-width:300px;background:var(--bg3);border:var(--borda-vidro);border-radius:8px;padding:8px 12px;display:flex;flex-direction:column;gap:2px;font-size:12px;line-height:16px;color:var(--fg2);opacity:0;transform:translateY(-4px);transition:opacity .12s,transform .12s;pointer-events:none;box-shadow:0 8px 24px rgba(0,0,0,.45)}
  .i-dica.on{opacity:1;transform:none}.i-dica b{color:var(--fg);font-size:12px;font-weight:600}
  .i-toast{position:fixed;left:50%;top:56px;transform:translateX(-50%);z-index:70;background:var(--bg3);border-radius:20px;padding:8px 16px;font-size:14px;box-shadow:0 8px 24px rgba(0,0,0,.45);animation:i-toast .3s cubic-bezier(.34,1.56,.64,1);width:max-content;max-width:min(900px,90vw);text-align:center}
  @keyframes i-toast{from{opacity:0;transform:translate(-50%,-8px) scale(.96)}}`;
  document.head.insertAdjacentHTML('beforeend', `<style>${css}</style>`);

  const SV = {
    nota: '<path d="M9 18V5l11-2v13"/><circle cx="6" cy="18" r="3"/><circle cx="17" cy="16" r="3"/>',
    baixa: '<path d="M12 4v11M7 10l5 5 5-5M5 20h14"/>',
    ouvido: '<path d="M7 9a5 5 0 0 1 10 0c0 3-3 4-3 7a3 3 0 0 1-6 0"/><path d="M10 9a2 2 0 0 1 4 0"/>',
    minhavoz: '<g transform="translate(-.25 .5)"><rect x="5" y="3" width="6" height="11" rx="3"/><path d="M2.5 11a5.5 5.5 0 0 0 11 0M8 16.5V20M16.5 8a5 5 0 0 1 0 6M19.5 5.5a9 9 0 0 1 0 11"/></g>',   // my voice: mic + waves
    saida: '<g transform="translate(-.75 -2)"><path d="M3 15v-2a6 6 0 0 1 12 0v2"/><rect x="2.5" y="14" width="4" height="6.5" rx="1.5"/><rect x="11.5" y="14" width="4" height="6.5" rx="1.5"/><path d="M18.5 10h3.5M20.5 7.5l2.5 2.5-2.5 2.5"/></g>',   // what goes out: headphones + arrow out
    jogo: '<rect x="2.5" y="7" width="19" height="11" rx="5"/><path d="M7 11v3M5.5 12.5h3M16 12h.5M18 13.5h.5"/>',
    est: '<path d="M3 12h2.5M18.5 12H21M8 7v10M12 4v16M16 8v8"/>',
    d3: '<path d="M12 3 20 7.5v9L12 21l-8-4.5v-9z"/><path d="M12 12 4 7.5M12 12l8-4.5M12 12v9"/>',
  };
  const ico = (n) => (SV[n] ? `<svg class="ico" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${SV[n]}</svg>` : UI.ico(n));
  const q = (t) => String(t ?? '').replace(/[&<>"]/g, (c) => `&#${c.charCodeAt(0)};`);
  const S = App.estado;
  S.ligado = S.ligado || {};
  ['voz', 'ducking', 'efeitos'].forEach((k) => { S.ligado[k] = false; });   // 13/12: removed effects stay off even if an old save had them on
  S.ligado.eqmic = true;   // 13/12: the mic Equalizador has no switch any more (flat = off), so an old "off" must not silence it while it is edited

  // live state (engine): motor {ligado, erro, saidas}, niveis {entrada, saidas[{pico}], mic, micSai}, s71auto {perfil, fonte}, cabo71 {on}
  const V = { comparar: false, fixo: false, espera: '', somEm: 0 };   // comparar = hearing without FAH; fixo = set from Mixer > Ouvir (stays until turned off), otherwise it is a hold (key C)
  Object.defineProperty(V, 'vista', { get: () => App.vista.por.inicio });   // side Som | Mic of the effect tab; the Equalizador has its own (App.vista.por.eq)
  const motor = () => S.motor || {};
  const ligado = () => !!motor().ligado;
  const tocando = () => ligado() && performance.now() - V.somEm < 1500;
  const on = (id) => S.ligado[id] !== false;
  const liga = (v) => v !== false && v !== 0;

  // mic steps (modules of FAH.Microfone + mic EQ): [icon, name, line 1, line 2]
  const MODM = {
    ruido: () => {   // one switch, adapts by itself (11/12: also levels the voice)
      return ['ruido', 'Cancelar ruído', 'Automático', 'Tira barulho, eco e tosse e nivela a voz. Risada passa']; },
  };
  const mic = () => S.mic || {};
  const micLig = () => !!mic().ligado;
  const motivoMic = () => mic().erro || 'Falta um cabo virtual para o microfone';
  const motivoSom = () => App.cabo.motivo() + ': o som do PC só passa por aqui com um cabo virtual.';

  let el = null;
  const barraFx = document.getElementById('b-fx');   // title-bar slot (base/barra.js, loaded before): visible only while the Início is on screen

  function tileMic(id) {
    const [ic, nome, r1, r2] = MODM[id](), o = on(id), sem = !!mic().semCabo && !micLig();
    return `<div class="tile mod ${o ? 'on' : ''}${sem ? ' sem-cabo' : ''}" tabindex="0" role="button" data-card="${id}" data-lado="mic"
      data-dica="${sem ? `${nome}|${q(motivoMic())}` : `${nome}|${q(r2)}|Clique: abre · Chave: liga ou desliga. Desligado, a voz passa direto`}">
      ${ico(ic)}<button class="sw ${o ? 'on' : ''}" data-chave="${id}" role="switch" aria-checked="${o}" aria-label="${nome}"></button>
      <b>${nome}</b><span class="d">${o ? q(r1) : 'Desligado: a voz passa direto'}</span></div>`;
  }

  function desenhar() {
    const lig = ligado(), som = V.vista === 'som', m = motor(), semS = App.cabo.semSom(), erro = m.erro && !lig && !semS, toca = tocando();
    // Windows names look like "Fone de ouvido (VK S1 S)": the model goes big, the kind under it
    const sNome = m.saidas?.[0] || (S.dispositivos?.som || []).find((d) => d.p)?.n || 'Seu fone', sp = /^(.*?)\s*\((.+)\)$/.exec(sNome);
    const saida = sp ? sp[2] : sNome;
    const fonteNome = S.s71auto?.fonte, perfil = S.s71?.auto && on('som71') ? S.s71auto?.perfil || S.s71?.perfil : '';
    const ml = micLig(), mm = mic(), semCabo = !som && !!mm.semCabo && !ml;
    const real = (S.dispositivos?.mic || []).find((d) => d.p)?.n, entra = mm.entrada || real || 'Seu microfone', ep = /^(.*?)\s*\((.+)\)$/.exec(entra);
    const sub = !som ? (V.espera || (semCabo ? 'Falta um cabo virtual para o microfone' : mm.erro && !ml ? 'O microfone não ligou' : ml ? 'Limpando a sua voz para as chamadas e jogos' : 'Desligado: os programas ouvem o seu microfone direto, sem limpeza'))
      : V.espera ? V.espera : semS ? App.cabo.motivo() + ': o som vai direto para o fone' : erro ? 'O som não ligou: ' + q(m.erro) : !lig ? 'Desligado: o sistema toca direto no fone'
      : V.comparar ? (V.fixo ? 'Ouvindo sem o FAH. Para voltar: Mixer › Ouvir › Desligado.' : 'Ouvindo sem o FAH. Solte para voltar.') : toca ? `${q(fonteNome || 'Som tocando')} → ${q(saida)}${perfil ? ' · perfil ' + q(perfil) : ''}` : `Nada tocando · pronto em ${q(saida)}`;
    // 13/12: no master "Ligado" switch any more; the buttons here only appear when something is off or broken (power stays on its own: starts with the app)
    const acoes = !som && semCabo && mm.podeInstalar ? `<button class="btn forte" id="micinst" data-dica="Instalar cabo do microfone|O FAH baixa o Virtual Audio Cable Lite, que é grátis, e abre o instalador dele.|Aceite a licença e deixe a pasta como está">${ico('baixa')}Instalar cabo do microfone</button>`
      : !som && !ml && !semCabo ? `<button class="btn forte" id="ligamic" data-dica="Ligar o microfone|O FAH vira o microfone padrão do sistema e limpa a sua voz.">${ico('mic')}Ligar o microfone</button>`
      : som && semS ? `<button class="btn forte" id="cabo" data-dica="${q(App.cabo.motivo())}|Clique para ver o que fazer">${ico('baixa')}Ver o que fazer</button>`
      : som && !erro && !lig ? `<button class="btn forte" id="ligasom" data-dica="Ligar o som|O FAH volta a tratar o som do PC">${ico('fone')}Ligar o som</button>`
      : som && erro ? `<button class="btn forte" id="tenta">Tentar de novo</button>` : '';
    // 18/12 (user): no listen buttons in the title bar any more: Mixer has ONE "Ouvir" button per side (Som: Desligado / Sem o FAH; Mic: Desligado / Minha voz / O que sai). Key C still holds "sem o FAH".
    const fx = '';
    barraFx.classList.add('vazio'); barraFx.style.setProperty('--fx', `var(--${som ? 'som' : 'mic'})`); barraFx.innerHTML = fx;
    const etiqueta = som ? (V.comparar ? 'Sem o FAH' : !lig ? 'Desligado' : toca ? 'Tocando agora' : 'Pronto') : ml ? 'Sua voz' : 'Microfone';
    const nome = som ? saida : ep ? ep[2] : entra;
    const opcoes = som ? Est.html(ico) : `<section class="opcoes">${tileMic('ruido')}</section>`;
    // 14/12 (user, layout H): the stage card IS the effect. Header = effect tile (icon, name, line, switch) + buttons; then device + color legend; then the live bars.
    // Off (tile not .on): header and device text dim, bars and legend stay (CSS :has). Cancelar ruído off: the purple leaves the bars and the legend.
    const leg = som ? '<em>Original</em><em class="eq">Do equalizador</em>' : '<em data-dica="Sua voz|O que sai no microfone">Voz</em><em class="nc" data-dica="Cancelar ruído|O que ele tirou: barulho, eco, tosse">Ruído tirado</em>';
    el.innerHTML = `<div class="b ${som ? '' : 'mic'} ${som && V.comparar ? 'cmp' : ''} ${(som ? !lig : !ml) ? 'desl' : ''}">
      <main><section class="hero sobe" style="--i:1">
        <div class="luz" style="opacity:${V.luz ?? .2}"></div>
        <div class="efeito">${opcoes}<div class="acoes">${acoes}</div></div>
        <div class="linha"><div class="big"><small>${etiqueta}</small><b title="${q(sNomeOuEntrada(som, sNome, entra))}">${q(nome)}</b><span class="${som && erro && !V.espera ? 'erro' : ''}">${sub}</span></div><div class="leg">${leg}</div></div>
        <div class="graf"><div class="spec ${V.mudo === false ? '' : 'mudo'}" data-spec></div>
        <div class="eixo" aria-hidden="true"><span style="left:20%">Graves</span><span style="left:57%">Médios</span><span style="left:88%">Agudos</span></div></div>
      </section></main></div>`;
    el.querySelectorAll('.sem-cabo button').forEach((b) => (b.tabIndex = -1));   // Tab stops on the block, not on what is off inside it
    const sp2 = el.querySelector('[data-spec]'); sp2.innerHTML = '<i><b></b><s></s><u></u><q></q></i>'.repeat(NB); V.barras = [...sp2.children].map((c) => [...c.children]); V.spec = sp2; V.luzEl = el.querySelector('.luz'); V.parado = false;
    V.toca = toca;
  }
  const sNomeOuEntrada = (som, s, e) => (som ? s : e);
  // redraw without replaying entrances, keeping focus
  function redesenhar() { if (!el) return; const f = document.activeElement?.closest?.('.t-inicio [data-card],.t-inicio [data-chave]');
    const k = f && (f.dataset.card ? `[data-card="${f.dataset.card}"]` : `[data-chave="${f.dataset.chave}"]`);
    desenhar(); el.querySelectorAll('.sobe').forEach((x) => (x.style.animation = 'none')); if (k) el.querySelector(k)?.focus(); }
  // dock button clicked again (App.vista.troca): the other side slides in (250 ms)
  addEventListener('fah:vista', (e) => { if (e.detail.aba !== 'inicio' || S.tela !== 'inicio' || !el) return; soltarComparar(); fechaDica(); desenhar();
    el.querySelector('.b').classList.add(e.detail.lado === 'mic' ? 'vem-d' : 'vem-e'); });

  // tooltip + toast (own balloon after 600 ms still, 150 ms with data-dica-ja, always inside the window; Mixer uses it too)
  const dica = document.createElement('div'); dica.className = 'i-dica'; document.body.append(dica); let tD = 0, alvo = null;
  const fechaDica = () => { clearTimeout(tD); dica.classList.remove('on'); alvo = null; };
  addEventListener('mouseover', (e) => { const a = e.target.closest?.('.t-inicio [data-dica],.t-mesa [data-dica],.cb [data-dica],.t-cfg [data-dica]'); if (a === alvo) return; fechaDica(); alvo = a;
    if (!a) return; tD = setTimeout(() => { const [t, ...l] = a.dataset.dica.split('|'); dica.innerHTML = `<b>${t}</b>${l.map((x) => `<span>${x}</span>`).join('')}`;
      const r = a.getBoundingClientRect(); dica.style.left = '0px'; dica.style.top = '0px'; dica.classList.add('on');
      const w = dica.offsetWidth, h = dica.offsetHeight; const x = r.left + r.width / 2 - w / 2; let y = r.bottom + 8; if (y + h > innerHeight - 8) y = r.top - h - 8;
      dica.style.left = Math.max(8, Math.min(innerWidth - w - 8, x)) + 'px'; dica.style.top = y + 'px'; }, a.dataset.dicaJa !== undefined ? 150 : 600); });
  addEventListener('mousedown', fechaDica);
  let tT = 0;
  const toast = (msg, ms = 2200) => { document.querySelector('.i-toast')?.remove(); const t = document.createElement('div'); t.className = 'i-toast'; t.textContent = msg;
    document.body.append(t); clearTimeout(tT); tT = setTimeout(() => t.remove(), ms); };
  App.toast = toast;                                   // other screens (mic) use the same short notice

  // hold = hear without FAH (engine "comparar" = whole chain bypassed)
  const comparar = (v) => { if (V.comparar === v) return; V.comparar = v; App.motor.enviar({ tipo: 'comparar', on: v }); redesenhar(); dispatchEvent(new CustomEvent('fah:comparar')); };
  // Mixer > Ouvir (Som) uses this: fixo(true) = stays "sem o FAH" until fixo(false); motivo() = why it cannot be used now ('' = ok)
  App.comparar = { ativo: () => V.comparar, fixo: (on) => { V.fixo = !!on; comparar(!!on); }, motivo: () => (App.cabo.semSom() ? motivoSom() : !ligado() ? 'O som está desligado: ligue o som na tela Início para comparar' : '') };
  let segC = false;
  const soltarComparar = () => { segC = false; if (!V.fixo) comparar(false); };
  addEventListener('keydown', (e) => { if (S.tela !== 'inicio' || V.vista !== 'som' || e.key.toLowerCase() !== 'c' || e.repeat || e.ctrlKey || e.altKey || !ligado()) return; segC = true; comparar(true); });
  addEventListener('keyup', (e) => { if (e.key.toLowerCase() === 'c' && segC) soltarComparar(); });
  addEventListener('blur', soltarComparar);


  // live: "tocando" switch (redraw only when it flips)
  addEventListener('fah:niveis', (e) => { if (e.detail?.entrada > .003) V.somEm = performance.now(); });
  let ultAviso71 = '';
  addEventListener('fah:cabo71', (e) => { const c = e.detail || {}, t = c.erro || c.msg || ''; if (t === ultAviso71) return; ultAviso71 = t; if (t && App.toast) App.toast(t, 5000); });
  // 's71liga' is not here: the tiles and the Caixas chip follow it in place (estereo.js)
  ['motor', 's71auto', 'cabo71', 'mic', 'cabo'].forEach((t) => addEventListener('fah:' + t, () => { if (t === 'motor' || t === 'mic') V.espera = ''; if (!ligado()) { V.comparar = false; V.fixo = false; } if (S.tela === 'inicio') redesenhar(); }));
  // 64 bars = real spectrum, 22.2 Hz..18 kHz log bands. Engine 'espectro' {a, d} = dB per band entering / leaving the equalizer
  // (asked per tab or Equalizador screen, nothing is computed off screen). Height scale -66..-6 dB; rise at once, fall 48 dB/s. Still bars are not repainted (idle CPU)
  // Microfone tab (06/12, user: "mostrando onde o NC ... tá atuando com cores diferentes"): engine 'micetapas' {f, n} =
  // dB per band leaving the mic and dB Cancelar ruído took away. Bar = voice (blue) and, above it, what the cleaning removed (purple,
  // "it would be this much taller"). 11/12: the orange boost layer is gone with "Reforçar voz".
  const NB = 64, PISO = -66, FAIXA = 60, QUEDA = .8;
  const norm = (db) => Math.max(0, Math.min(1, (db - PISO) / FAIXA));
  // layers: Som = [entering EQ, leaving EQ, -]; Microfone = [voice leaving, voice leaving, + what the cleaning took]
  const metas = [0, 1, 2].map(() => new Float32Array(NB)), alt = [0, 1, 2].map(() => new Float32Array(NB));
  // peak mark per band: holds PICO_MS on the highest top (blue + orange), then falls slowly
  const PICO_MS = 700, PICO_CAI = .3, pico = new Float32Array(NB), picoEm = new Float64Array(NB);
  addEventListener('fah:espectro',(e) => { const d = e.detail || {}; V.espEm = performance.now();
    if (d.f) { const nc = on('ruido'); for (let k = 0; k < NB; k++) { const f = d.f[k] ?? -120, n = nc ? d.n?.[k] ?? 0 : 0;   // Cancelar ruído off: nothing is taken away, no purple
      metas[0][k] = norm(f); metas[1][k] = norm(f); metas[2][k] = norm(f + n); } return; }
    [d.a, d.d].forEach((db, l) => { for (let k = 0; k < NB; k++) metas[l][k] = norm(db?.[k] ?? -120); }); metas[2].fill(0); });
  // 25/12: a frame is asked for only when one is due (it draws at 30/s); off its screen it just looks now and then what is on view
  const vivo = () => { const vez = S.tela === 'inicio' && el; setTimeout(vez ? () => requestAnimationFrame(vivo) : vivo, vez ? 28 : 60);
    // the Equalizador screens draw the same spectrum: this is the only place that asks the engine for it
    const naqui = S.tela === 'inicio' && el, quer = naqui ? (V.vista === 'mic' ? 'micetapas' : 'som') : S.tela === 'modulo' ? ({ eq: 'som', eqmic: 'mic' })[S.moduloAtual] || '' : '';
    if (quer !== V.quer) { V.quer = quer; V.espEm = -1e9; alt.forEach((x) => x.fill(0)); pico.fill(0); V.parado = false; App.motor.enviar({ tipo: 'espectro', lado: quer }); }
    if (!naqui || !quer) return;
    if (V.vista === 'som' && tocando() !== V.toca) redesenhar();
    const t = performance.now(), dt = t - (V.ult || 0); if (dt < 32) return; V.ult = t;
    const mudo = t - V.espEm > 200, cai = QUEDA * Math.min(100, dt) / 1000; let vivas = false;
    alt.forEach((x, l) => { for (let k = 0; k < NB; k++) { const m = mudo ? 0 : metas[l][k]; x[k] = m > x[k] ? x[k] + (m - x[k]) * .7 : Math.max(m, x[k] - cai); if (x[k] > 0) vivas = true; } });
    let soma = 0;
    for (let k = 0; k < NB; k++) { const topo = Math.max(alt[0][k], alt[1][k]); soma += topo;
      if (topo >= pico[k]) { pico[k] = topo; picoEm[k] = t; } else if (t - picoEm[k] > PICO_MS) pico[k] = Math.max(topo, pico[k] - PICO_CAI * Math.min(100, dt) / 1000);
      if (pico[k] > .02) vivas = true; }
    const bs = V.barras; if (!bs || (!vivas && V.parado)) return; V.parado = !vivas;
    if (V.mudo !== !vivas) { V.mudo = !vivas; V.spec.classList.toggle('mudo', V.mudo); }
    // stage light follows the volume, in coarse steps so it is not repainted on every frame
    const luz = Math.round((.2 + .8 * Math.min(1, soma / NB * 2)) * 20) / 20;
    if (V.luz !== luz || V.luzEl.style.opacity === '') { V.luz = luz; V.luzEl.style.opacity = luz; }
    for (let k = 0; k < NB; k++) { const p = pico[k] > .02 ? pico[k] : 0; bs[k][2].style.opacity = p ? .8 : 0; bs[k][2].style.transform = `translateY(${(-p * 100).toFixed(1)}%)`; }
    for (let k = 0; k < bs.length; k++) { const a = Math.max(.02, alt[0][k]), mais = alt[1][k] - a, topo = Math.max(a, alt[1][k]), tirado = alt[2][k] - topo;
      bs[k][0].style.transform = `scaleY(${a.toFixed(3)})`;
      bs[k][1].style.transform = `translateY(${(-a * 100).toFixed(1)}%) scaleY(${mais > .02 ? mais.toFixed(3) : 0})`;
      bs[k][3].style.transform = `translateY(${(-topo * 100).toFixed(1)}%) scaleY(${tirado > .02 ? tirado.toFixed(3) : 0})`; } };
  requestAnimationFrame(vivo);

  // block -> module flight (modulo.js): block box + its marked pieces (data-voa = where each lands in the module screen), relative to #palco
  // 14/12: the tile is part of the stage card (no box of its own), so there is no card -> screen flight any more: plain screen change
  function abrir(c) { fechaDica(); App.ir('modulo', { id: c.dataset.card, lado: c.dataset.lado || 'som', de: 'inicio' }); }

  App.tela({ id: 'inicio', classe: 't-inicio',
    montar(e, p = {}) {
      const novo = el !== e; el = e;
      desenhar();
      if (p.volta) el.querySelectorAll('.sobe').forEach((x) => (x.style.animation = 'none'));   // back from a module: block is the landing spot, no entrance
      App.motor.enviar({ tipo: 'cabo71?' });
      barraFx.hidden = false;
      if (!novo) return;
      el.addEventListener('click', (ev) => {
        // Som without cable: opens the cable screen. Buttons below only exist while the path is off (no master switch since 13/12)
        if (ev.target.closest('#cabo')) { fechaDica(); App.cabo.abrir(); return; }
        if (ev.target.closest('#ligamic')) { V.espera = 'Ligando…'; App.motor.enviar({ tipo: 'micligar' }); if (!App.motor.conectado) V.espera = ''; redesenhar(); return; }
        if (ev.target.closest('#ligasom')) { V.espera = 'Ligando…'; App.motor.enviar({ tipo: 'ligar' }); if (!App.motor.conectado) V.espera = ''; redesenhar(); return; }
        if (ev.target.closest('#micinst')) { App.motor.enviar({ tipo: 'cabo-mic-instalar' }); return; }
        if (ev.target.closest('#tenta')) { V.espera = 'Ligando…'; App.motor.enviar({ tipo: 'ligar' }); if (!App.motor.conectado) V.espera = ''; redesenhar(); return; }
        const sc = ev.target.closest('.sem-cabo'); if (sc) { ev.stopPropagation(); toast(sc.dataset.lado === 'mic' ? motivoMic() : motivoSom(), 5000); return; }
        if (ev.target.closest('[data-grupo=caixas]')) { ev.stopPropagation(); Est.clique(ev); return; }   // 3D: no screen, handled by estereo.js
        const ch = ev.target.closest('[data-chave]'); if (ch) { ev.stopPropagation(); const id = ch.dataset.chave; S.ligado[id] = !on(id);
          ch.classList.toggle('on', on(id)); ch.setAttribute('aria-checked', on(id)); ch.closest('.tile')?.classList.toggle('on', on(id)); App.desenharDock(); setTimeout(redesenhar, 280); return; }
        const c = ev.target.closest('[data-card]'); if (c) abrir(c);
      });
      el.addEventListener('keydown', (ev) => {
        const c = ev.target.closest('[data-card]'); if (!c) return;
        if (c.classList.contains('sem-cabo') && (ev.key === 'Enter' || ev.key === ' ')) { ev.preventDefault(); toast(c.dataset.lado === 'mic' ? motivoMic() : motivoSom(), 5000); return; }
        if (ev.target.closest('[data-chave]')) return;   // the switch has focus: the button handles Enter and Space itself
        if (ev.key === 'Enter') { abrir(c); return; }
        if (ev.key === ' ') { ev.preventDefault(); c.querySelector('[data-chave]').click(); return; }
        if (ev.key !== 'ArrowRight' && ev.key !== 'ArrowLeft') return;
        ev.preventDefault(); const d = ev.key === 'ArrowRight' ? 1 : -1;
        const l = [...el.querySelectorAll('[data-card]')], i = l.indexOf(c); l[Math.max(0, Math.min(l.length - 1, i + d))].focus(); });
      el.tabIndex = -1;
    },
    aoSair() { soltarComparar(); fechaDica(); barraFx.hidden = true; } });
  // 13/12 (user): Início and Equalizador carry the Som | Mic toggle. From another tab, 1 click = this tab on the last side; clicking it again swaps the side.
  const outro = (a) => App.vista.nome(App.vista.outro(a)), nm = (a) => App.vista.nome(App.vista.por[a]);
  const eqAberto = () => S.tela === 'modulo' && (S.moduloAtual === 'eq' || S.moduloAtual === 'eqmic');
  // 14/12 (user): the tab is the effect itself: its icon and name (Som 3D / Cancelar ruído) replace the house
  const EF = (l) => (l === 'mic' ? 'Cancelar ruído' : 'Som 3D');
  // lit (side color) while that side's effect is on, from the first draw (the saved state is already in App.estado)
  const efAtivo = (l) => (l === 'mic' ? on('ruido') : typeof S71 !== 'undefined' && S71.aceso('s3d'));
  App.dock({ id: 'inicio', icone: 'casa', dica: 'Início', lado: true, ordem: 1, aceso: () => S.tela === 'inicio', ativo: efAtivo, rotulo: EF, html: (l) => ico(l === 'mic' ? 'ruido' : 'd3'),
    dicaViva: () => (S.tela === 'inicio' ? `${EF(App.vista.por.inicio)}: clique para ver o ${EF(App.vista.outro('inicio'))}` : `${EF(App.vista.por.inicio)}: clique abre, outro clique troca para ${EF(App.vista.outro('inicio'))}`),
    acao: () => (S.tela === 'inicio' ? App.vista.troca('inicio') : App.ir('inicio')) });
  // Equalizador: opens its screen from anywhere on the current side (lit while it is open); Esc goes back to Início
  // 14/12 (user): the Equalizador tab starts on the side that has an EQ in use (Som first); lit while the EQ of its side changes the sound
  const eqUso = (l) => !!App.eqAtivo?.[l]?.();
  if (!eqUso('som') && eqUso('mic')) App.vista.por.eq = 'mic';
  ['s71liga', 'motor', 'mic'].forEach((t) => addEventListener('fah:' + t, () => App.desenharDock()));
  App.dock({ id: 'eq', icone: 'eq', dica: 'Equalizador', curto: 'Equalizador', lado: true, semLado: true, ordem: 2, aceso: eqAberto, ativo: eqUso,
    dicaViva: () => (eqAberto() ? `Equalizador do ${nm('eq')}: clique para ver o ${outro('eq')}` : `Equalizador do ${nm('eq')}: clique abre, outro clique troca para ${outro('eq')}`),
    acao: () => (eqAberto() ? App.vista.troca('eq') : App.ir('modulo', { id: App.vista.por.eq === 'mic' ? 'eqmic' : 'eq', lado: App.vista.por.eq, de: 'inicio' })) });
})();
