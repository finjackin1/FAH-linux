// Screen: one side (Som/Mic). Cards come from App.modulosDo(lado); segment switches side.
// Mic side: a general strip on top (voice meter, ready profiles, mute, hear yourself + volume, record & compare A/B), then the cards in flow order.
(() => {
  const css = `
  .t-disp header{display:flex;align-items:center;gap:14px;margin-bottom:22px}
  .t-disp .volta{border:0;background:none;color:var(--ac);font-size:26px;cursor:pointer;display:grid;place-items:center;padding:0 4px}
  .t-disp h2{margin:0;font-size:var(--t-tela);font-weight:700;letter-spacing:-.5px}
  .t-disp .dev{color:var(--fg2);font-size:13px}
  .t-disp header .c-segmento{margin-left:auto}
  .t-disp .grade{display:grid;grid-template-columns:repeat(auto-fill,minmax(300px,1fr));gap:16px}
  .cartao{background:var(--bg2);border-radius:var(--r-card);padding:18px;min-height:190px;transition:background .25s}
  .cartao:hover{background:var(--bg2-hover)}
  .cartao .t{display:flex;align-items:center;gap:10px;font-weight:600;font-size:15px}.cartao .t .c-switch{margin-left:auto}
  .cartao p{color:var(--fg2);font-size:13px;margin:8px 0 14px}
  .cartao .vis{height:80px;border-radius:var(--r-med);background:rgba(0,0,0,.25);overflow:hidden;transition:.3s}.cartao .vis svg{display:block;width:100%;height:100%}
  .cartao.off .vis{opacity:.3;filter:grayscale(1)}
  .cartao.abre{cursor:pointer}.cartao.abre:hover .t::after{opacity:1}.cartao .t::after{content:'›';order:4;font-size:20px;color:var(--fg3);opacity:.6;margin-left:6px}.cartao .t .c-switch{order:3}
  /* mic side: fixed size, no scroll (strip + 5 cards share the height) */
  .t-disp.mic{display:flex;flex-direction:column;overflow:hidden}
  .t-disp.mic header{margin-bottom:16px;flex:none}
  .t-disp.mic .grade{flex:1;min-height:0;grid-template-columns:repeat(5,minmax(0,1fr));grid-auto-rows:minmax(0,1fr);gap:14px}
  .t-disp.mic .cartao{min-height:0;display:flex;flex-direction:column;padding:16px}
  .t-disp.mic .cartao p{margin:8px 0 12px}.t-disp.mic .cartao .vis{flex:1;min-height:30px;height:auto}
  @media (max-width:1500px){.t-disp.mic .grade{grid-template-columns:repeat(3,minmax(0,1fr))}}
  @media (max-height:700px){.tela.t-disp.mic{padding-top:18px}.t-disp.mic header{margin-bottom:10px}.t-disp.mic header .icone{width:36px!important;height:36px!important}
    .t-disp.mic .cartao{padding:12px 14px}.t-disp.mic .cartao p{margin:4px 0 8px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}.fxm>div{padding:10px 14px;gap:8px}}
  .fxm{flex:none;display:grid;grid-template-columns:minmax(0,1.15fr) minmax(0,.85fr) minmax(0,1fr) minmax(0,1.5fr);gap:14px;margin-bottom:14px}
  .fxm>div{background:var(--bg2);border-radius:var(--r-card);padding:14px 16px;display:flex;flex-direction:column;gap:10px;min-width:0}
  .fxm .lb{display:flex;justify-content:space-between;align-items:center;gap:8px;font-size:12px;font-weight:600;color:var(--fg2);text-transform:uppercase;letter-spacing:.4px;white-space:nowrap}
  .fxm .lb em{font-style:normal;text-transform:none;letter-spacing:0;font-weight:500;color:var(--fg);overflow:hidden;text-overflow:ellipsis}
  .fxm .lb em.ruim{color:#ffd60a}.fxm .lb em.mudo{color:var(--perigo)}
  .fxm .c-medidor .tr{height:18px;border-radius:9px}.fxm .c-medidor .ab{width:12px;height:12px}
  .fxm .bt{border:0;background:var(--controle);color:var(--fg);font:600 13px var(--fonte);height:38px;padding:0 14px;border-radius:10px;cursor:pointer;display:flex;align-items:center;justify-content:center;gap:8px;transition:background .2s,color .2s,transform .15s;white-space:nowrap;min-width:0}
  .fxm .bt:hover{background:var(--controle-forte)}.fxm .bt:active{transform:scale(.97)}
  .fxm .bt svg{width:17px;height:17px;flex:none}.fxm .bt span{overflow:hidden;text-overflow:ellipsis}
  .fxm .bt.on{background:var(--ac);color:#fff}.fxm .bt[disabled]{opacity:.4;cursor:default;transform:none}
  .fxm .perfil{position:relative}
  .fxm .perfil .bt{justify-content:space-between;width:100%}.fxm .perfil .bt::after{content:'';width:7px;height:7px;border:solid var(--fg2);border-width:0 2px 2px 0;transform:rotate(45deg) translateY(-2px);flex:none;transition:transform .2s}
  .fxm .perfil.ab .bt::after{transform:rotate(-135deg) translateY(-2px)}
  .fxm .lista{position:absolute;left:0;right:0;top:calc(100% + 6px);z-index:30;background:var(--bg3);border-radius:12px;padding:6px;box-shadow:0 14px 40px rgba(0,0,0,.55);display:none;transform-origin:top}
  .fxm .perfil.ab .lista{display:block;animation:fxLista .18s var(--curva) both}
  @keyframes fxLista{from{opacity:0;transform:translateY(-6px) scale(.98)}}
  .fxm .lista button{display:flex;flex-direction:column;align-items:flex-start;gap:2px;width:100%;border:0;background:none;color:var(--fg);font:600 13px var(--fonte);padding:8px 10px;border-radius:8px;cursor:pointer;text-align:left}
  .fxm .lista button small{font-weight:400;color:var(--fg2);font-size:12px}
  .fxm .lista button:hover{background:var(--controle)}.fxm .lista button.on{background:var(--controle-forte)}
  .fxm .ouv{display:flex;align-items:center;gap:6px}.fxm .ouv .bt{flex:1}
  .fxm .ouv .vol{flex:none;width:42%;display:flex;align-items:center;height:38px}.fxm .ouv .c-slider{margin:0 11px}
  .fxm .ab2{display:grid;grid-template-columns:auto 1fr 1fr;gap:6px}
  .fxm .barra{height:4px;border-radius:2px;background:var(--controle);overflow:hidden}.fxm .barra i{display:block;height:100%;width:0;background:var(--ac);transition:width .25s linear}
  .fxm .voz{display:flex;align-items:center;gap:10px}.fxm .voz .c-medidor{flex:1}
  .fxm .voz .bt{width:38px;padding:0;flex:none}.fxm .voz .bt svg{width:19px;height:19px}.fxm .voz .bt.on{background:var(--perigo);color:#fff}
  .fxm .curto{display:none}
  @media (max-width:1180px){.fxm .longo{display:none}.fxm .curto{display:inline}.fxm{grid-template-columns:minmax(0,.95fr) minmax(0,1fr) minmax(0,.95fr) minmax(0,1.35fr)}
    .fxm .grava .bt{padding:0 10px}.fxm .ouv .bt{flex:none;width:38px;padding:0}.fxm .ouv .bt span{display:none}.fxm .ouv .vol{flex:1;width:auto}}
  /* big windows: cards stop growing (drawings keep their shape) */
  .t-disp.mic .grade{align-items:start}.t-disp.mic .cartao{height:100%;max-height:340px}`;
  document.head.insertAdjacentHTML('beforeend', `<style>${css}</style>`);
  const ligado = App.estado.ligado = App.estado.ligado || {};
  const SVM = { fone: UI.ico('fone'), mic: UI.ico('mic'),
    micx: '<svg class="ico" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><rect x="9" y="2.5" width="6" height="12" rx="3"/><path d="M5 11a7 7 0 0 0 11.2 5.6M19 11a7 7 0 0 1-.4 2.3M12 18v3.5M3 3l18 18"/></svg>',
    rec: '<svg class="ico" viewBox="0 0 24 24"><circle cx="12" cy="12" r="6" fill="#ff453a"/></svg>',
    para: '<svg class="ico" viewBox="0 0 24 24"><rect x="7" y="7" width="10" height="10" rx="2" fill="currentColor"/></svg>' };
  const V = { teste: { fase: '', tem: false, lado: '', pos: 0, dur: 0, resta: 0 } };

  // ---- general strip of the mic side
  const faixa = () => { const mm = App.estado.mic || {}, mudo = !!App.estado.micmudo, perfil = App.perfisMic.atual(), vol = Math.round((mm.ouvirVol ?? 1) * 100);
    return `<div class="fxm">
      <div class="entra"><div class="lb">Sua voz<em data-fx="txt"></em></div><div class="voz">${UI.medidor({ fx: 'med' })}
        <button class="bt ${mudo ? 'on' : ''}" data-fx="mudo" aria-label="Mudo" data-dica="${mudo ? 'No mudo' : 'Microfone aberto'}|Clique para ${mudo ? 'abrir de novo' : 'cortar a sua voz para as chamadas'}. Não mexe no sistema.|Atalho em Configurações">${mudo ? SVM.micx : SVM.mic}</button></div></div>
      <div class="entra perfil" style="animation-delay:.05s"><div class="lb">Perfil</div>
        <button class="bt" data-fx="perfil" data-dica="Perfil do microfone|Ajusta limpeza, eco, volume e equalizador de uma vez. Mexeu em algo: vira Personalizado."><span data-fx="pnome">${perfil}</span></button>
        <div class="lista">${App.perfisMic.lista.map((p) => `<button data-perfil="${p.n}" class="${p.n === perfil ? 'on' : ''}" data-dica="${p.n}|${p.d}">${p.n}<small>${p.d}</small></button>`).join('')}</div></div>
      <div class="entra" style="animation-delay:.1s"><div class="lb">Ouvir minha voz<em data-fx="vtxt">${vol}%</em></div><div class="ouv">
        <button class="bt ${mm.ouvir ? 'on' : ''}" data-fx="ouvir" data-dica="Ouvir minha voz|Você ouve no fone a voz como os outros vão ouvir.|Use fone para não dar microfonia">${SVM.fone}<span>${mm.ouvir ? 'Ouvindo' : 'Desligado'}</span></button>
        <span class="vol" data-dica="Volume da escuta|Só o que você ouve. Não muda o que os outros ouvem.">${UI.slider(vol, { fx: 'vol', padrao: 100 })}</span></div></div>
      <div class="entra grava" style="animation-delay:.15s"><div class="lb">Gravar e comparar<em data-fx="gtxt"></em></div>
        <div class="ab2"><button class="bt" data-fx="grava" data-dica="Gravar 8 segundos|Grava a sua voz antes e depois dos efeitos ao mesmo tempo.">${SVM.rec}<span><span class="longo">Gravar </span>8 s</span></button>
          <button class="bt" data-fx="cru" data-dica="Original|Toca a gravação sem nenhum efeito. Clique no outro durante a reprodução para trocar no mesmo ponto."><span>Original</span></button>
          <button class="bt" data-fx="fx" data-dica="Com efeitos|Toca a gravação como os outros ouvem. Clique no outro durante a reprodução para trocar no mesmo ponto."><span><span class="longo">Com efeitos</span><span class="curto">Efeitos</span></span></button></div>
        <div class="barra"><i data-fx="prog"></i></div></div></div>`; };
  const descCartao = (m) => `<p>${m.desc}</p>`;

  function ligaFaixa(el) {
    const q = (k) => el.querySelector(`[data-fx=${k}]`), real = App.motor.conectado;
    const pinta = (d) => { const med = q('med'); if (!med) return false; const mudo = !!App.estado.micmudo, lig = !real || App.estado.mic?.ligado;
      UI.medir(med, d); const t = q('txt');
      const txt = mudo ? 'no mudo' : !lig ? 'microfone desligado' : d.rms < -50 ? 'fale algo' : d.rms < -30 ? 'baixa' : d.rms > -10 ? 'alta demais' : 'boa';
      if (t.textContent !== txt) t.textContent = txt; t.className = mudo ? 'mudo' : txt === 'baixa' || txt === 'alta demais' ? 'ruim' : ''; return true; };
    const teste = () => { const T = V.teste, g = q('grava'); if (!g) return;
      const grav = T.fase === 'gravando', toca = T.fase === 'tocando';
      g.classList.toggle('on', grav); g.innerHTML = (grav ? SVM.para : SVM.rec) + `<span>${grav ? `<span class="longo">Gravando… </span>${T.resta} s` : `<span class="longo">${T.tem ? 'Gravar de novo' : 'Gravar'} </span>8 s`}</span>`;
      ['cru', 'fx'].forEach((k) => { const b = q(k); b.disabled = !T.tem || grav; b.classList.toggle('on', toca && T.lado === k); });
      q('gtxt').textContent = grav ? 'fale agora' : toca ? (T.lado === 'cru' ? 'tocando o original' : 'tocando com efeitos') : T.tem ? `${UI.num(T.dur || 8)} s gravados` : '';
      q('prog').style.width = (grav ? (8 - T.resta + 1) / 8 : toca && T.dur ? T.pos / T.dur : 0) * 100 + '%'; };
    const mic = () => { const mm = App.estado.mic || {}, o = q('ouvir'); if (!o) return; o.classList.toggle('on', !!mm.ouvir); o.querySelector('span').textContent = mm.ouvir ? 'Ouvindo' : 'Desligado';
    };
    const mudo = () => { const b = q('mudo'); if (!b) return; const m = !!App.estado.micmudo; b.classList.toggle('on', m); b.innerHTML = m ? SVM.micx : SVM.mic;
      b.dataset.dica = `${m ? 'No mudo' : 'Microfone aberto'}|Clique para ${m ? 'abrir de novo' : 'cortar a sua voz para as chamadas'}. Não mexe no sistema.|Atalho em Configurações`; };
    const perfil = () => { const n = App.perfisMic.atual(); q('pnome').textContent = n; el.querySelectorAll('[data-perfil]').forEach((b) => b.classList.toggle('on', b.dataset.perfil === n)); };
    const cartoes = () => App.modulosDo('mic').forEach((m) => { const c = el.querySelector(`.cartao[data-mod="${m.id}"]`); if (!c || m.semChave) return; const on = ligado[m.id] !== false;
      c.classList.toggle('off', !on); c.querySelector('.c-switch')?.classList.toggle('on', on); });
    teste(); mudo();
    // live: engine messages; each listener drops itself once this strip is gone
    const vivo = (tipo, f) => { const h = (e) => { if (!el.isConnected || !q('med')) return removeEventListener(tipo, h); f(e.detail || {}); }; addEventListener(tipo, h); };
    if (real) {
      vivo('fah:micvoz', (d) => { if (App.estado.tela === 'dispositivo') pinta(d); });
      vivo('fah:micteste', (d) => { Object.assign(V.teste, d); if (d.fase === 'pronto') V.teste.lado = ''; teste(); });
      vivo('fah:mic', mic); vivo('fah:micmudo', mudo); pinta({});
    } else { const t = setInterval(() => { if (!el.isConnected || !q('med')) return clearInterval(t); if (App.estado.tela !== 'dispositivo') return;
      const f = Math.sin(Date.now() / 700) > -0.3; pinta(App.estado.micmudo ? {} : { rms: f ? -19 + Math.random() * 5 : -64, pico: f ? 0.32 + Math.random() * .1 : 0.002, aberto: f }); }, 120); }
    const fecha = () => el.querySelector('.perfil')?.classList.remove('ab');
    // the section is reused between mounts: last mount's handlers go first
    (el._fxh || []).forEach(([t, h]) => el.removeEventListener(t, h)); el._fxh = [];
    const ouve = (t, h) => { el.addEventListener(t, h); el._fxh.push([t, h]); };
    ouve('pointerdown', (e) => { if (!e.target.closest('.perfil')) fecha(); });
    // labels inside also carry data-fx (pnome, vtxt): only buttons act
    ouve('click', (e) => { const b = e.target.closest('button[data-fx],[data-perfil]'); if (!b) return; const k = b.dataset.fx;
      const precisa = () => { if (real && !App.estado.mic?.ligado) { App.toast?.('Ligue o microfone no Início primeiro'); return false; } return true; };
      if (b.dataset.perfil) { App.perfisMic.aplicar(b.dataset.perfil); fecha(); perfil(); cartoes(); mic(); App.toast?.(`Perfil ${b.dataset.perfil} aplicado`); return; }
      if (k === 'perfil') { el.querySelector('.perfil').classList.toggle('ab'); return; }
      if (k === 'mudo') { App.estado.micmudo = !App.estado.micmudo; mudo(); pinta({}); return; }
      if (k === 'ouvir') { if (!precisa()) return; const on = !(App.estado.mic?.ouvir); if (real) App.motor.enviar({ tipo: 'micouvir', on }); else { App.estado.mic = { ...App.estado.mic, ouvir: on }; mic(); } return; }
      if (k === 'grava') { if (V.teste.fase === 'gravando' || !precisa()) return;
        if (real) { App.motor.enviar({ tipo: 'mictocar', lado: '' }); App.motor.enviar({ tipo: 'micteste' }); Object.assign(V.teste, { fase: 'gravando', resta: 8 }); teste(); return; }
        let s = 8; Object.assign(V.teste, { fase: 'gravando', resta: s }); teste();
        const t = setInterval(() => { if (--s > 0) { V.teste.resta = s; return teste(); } clearInterval(t); Object.assign(V.teste, { fase: 'pronto', tem: true, dur: 8 }); teste(); }, 1000); return; }
      if (k === 'cru' || k === 'fx') { const T = V.teste; if (!T.tem) return; const para = T.fase === 'tocando' && T.lado === k;
        if (real) { App.motor.enviar({ tipo: 'mictocar', lado: para ? '' : k }); if (para) { Object.assign(T, { fase: 'pronto', lado: '' }); teste(); } else if (T.fase === 'tocando') { T.lado = k; teste(); } return; }
        if (para) { clearInterval(V.sim); Object.assign(T, { fase: 'pronto', lado: '', pos: 0 }); return teste(); }
        if (T.fase === 'tocando') { T.lado = k; return teste(); }
        Object.assign(T, { fase: 'tocando', lado: k, pos: 0 }); teste();
        V.sim = setInterval(() => { T.pos += 0.25; if (T.pos >= T.dur) { clearInterval(V.sim); Object.assign(T, { fase: 'pronto', lado: '', pos: 0 }); } teste(); }, 250); return; } });
    ouve('c:mudou', (e) => { const { dados, valor } = e.detail; if (dados.fx !== 'vol') return;
      q('vtxt').textContent = Math.round(valor) + '%'; App.estado.mic = { ...App.estado.mic, ouvirVol: valor / 100 };
      if (real) App.motor.enviar({ tipo: 'micouvirvol', v: valor / 100 }); });
  }

  App.tela({ id: 'dispositivo', classe: 't-disp rolagem',
    montar(el, { lado }) {
      lado = lado || App.estado.ultimoLado || App.lados()[0].id; App.estado.ultimoLado = lado;
      const L = App.ladoPor(lado), padrao = (App.estado.dispositivos[lado] || []).find((d) => d.p), mic = lado === 'mic';
      el.style.setProperty('--ac', `var(--${lado})`); el.classList.toggle('mic', mic);
      el.innerHTML = `<header><button class="volta" title="Voltar (Esc)">${UI.ico('volta')}</button>${UI.icone(L.icone, 44, `var(--${lado}-ic)`)}
        <div><h2>${L.nome}</h2><div class="dev">${padrao ? padrao.n : ''} ${UI.select('', { campo: 'aparelho' })}</div></div>
        ${UI.segmento(App.lados().map((l) => [l.id, l.nome]), lado, { campo: 'lado' })}</header>${mic ? faixa() : ''}
        <div class="grade">${App.modulosDo(lado).map((m, i) => `<div class="cartao entra ${!m.semChave && ligado[m.id] === false ? 'off' : ''} ${App.detalhePor(m.id) ? 'abre' : ''}" data-mod="${m.id}" style="animation-delay:${(mic ? 0.2 : 0) + i * .07}s" data-dica="${m.nome}|${m.desc}|Clique: abre · Chave: liga ou desliga">
          <div class="t">${UI.icone(m.icone, 28)}${m.nome}${m.semChave ? '' : UI.switch(ligado[m.id] !== false, { modulo: m.id })}</div>${descCartao(m)}<div class="vis">${m.previa ? m.previa() : ''}</div></div>`).join('')}</div>`;
      el.querySelector('.volta').onclick = App.voltar;
      el.onclick = (e) => { const c = e.target.closest('.cartao.abre'); if (c && !e.target.closest('[data-c],[data-fx]')) App.ir('modulo', { id: c.dataset.mod, lado }); };
      el.addEventListener('c:mudou', el._h || (el._h = (e) => { const { tipo, valor, dados } = e.detail;
        if (tipo === 'segmento' && dados.campo === 'lado') App.ir('dispositivo', { lado: valor });
        if (tipo === 'switch' && dados.modulo) { ligado[dados.modulo] = valor; e.target.closest('.cartao').classList.toggle('off', !valor); } }));
      if (mic) ligaFaixa(el);
    } });
})();
