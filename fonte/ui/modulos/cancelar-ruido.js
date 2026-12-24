// Module: noise cancel (Mic). detalhe = own screen. Engine: FAH.Microfone.dll (DPDFNet + voice gate + FAH's cough/laugh CNN + AGC2 leveler).
// One switch only (user 05/12 and 10/12: only on/off): ligado.ruido. Cleaning, gate, cough cut, laughs and the voice volume adapt by
// themselves in the engine (Modulo.Ajustar, Agc2.cs); this screen only shows what it is doing (engine "micauto", ~1/s).
App.modulo({ id: 'ruido', lado: 'mic', ordem: 1, nome: 'Cancelar ruído', icone: 'ruido', desc: 'Tira barulho, eco e tosse e acerta o volume da voz. Risada passa.',
  previa: () => `<svg viewBox="0 0 300 100" preserveAspectRatio="none"><path d="${Array.from({ length: 61 }, (_, i) => `${i ? 'L' : 'M'}${i * 5} ${50 + (Math.random() - .5) * (i > 30 ? 10 : 60)}`).join(' ')}" fill="none" stroke="var(--ac)" stroke-width="2"/></svg>` });

(() => {
  const css = `
  .rd{display:flex;flex-direction:column;gap:14px}
  .rd>.painel:first-child{flex:1;min-height:126px;display:flex;flex-direction:column}.rd>.painel:first-child>.dois{flex:1;min-height:0}
  .rd>.painel:first-child>.dois>div{display:flex;flex-direction:column}
  .rd h4{display:flex;align-items:center;gap:8px}
  .rd h4 .ganho{margin-left:auto;text-transform:none;letter-spacing:0;font-weight:600;color:var(--ac);font-variant-numeric:tabular-nums}
  .rd .onda2{flex:1;min-height:40px;border-radius:var(--r-med);background:rgba(0,0,0,.25);overflow:hidden;display:flex;align-items:center;gap:3px;padding:0 10px}
  .rd .onda2 i{flex:1;background:var(--ac);border-radius:2px;transition:height .12s}.rd .onda2.antes i{background:var(--fg3)}
  .rd .rot{display:flex;justify-content:space-between;font-size:12px;color:var(--fg2);margin:0 0 8px}
  .rd .dois{display:grid;grid-template-columns:1fr 1fr;gap:16px}
  .rd .dois>.painel{display:flex;flex-direction:column;min-width:0}
  .rd .val{font-size:13px;color:var(--fg);font-variant-numeric:tabular-nums;white-space:nowrap}
  .rd .faz{list-style:none;margin:0;padding:0;display:flex;flex-direction:column;gap:9px}
  .rd .faz li{display:flex;gap:10px;align-items:baseline;font-size:13px;color:var(--fg2);line-height:1.4}
  .rd .faz li::before{content:'';flex:none;width:6px;height:6px;border-radius:50%;background:var(--ac);transform:translateY(-1px)}
  .rd .lk{border:0;background:none;color:var(--ac);font:500 13px var(--fonte);cursor:pointer;padding:0}
  .rd .nota{font-size:12px;color:var(--fg2);margin:10px 0 0;line-height:1.4}
  @media (max-height:700px){.rd{gap:10px}.rd>.painel:first-child{min-height:96px}.rd .c-linha{padding:6px 0}.rd .onda2{min-height:30px}.rd .faz{gap:6px}}`;
  document.head.insertAdjacentHTML('beforeend', `<style>${css}</style>`);
  // old saved choices (levels, echo, cough, my voice, calls) no longer exist: the engine ignores them; the two extras stay off
  const S = (App.estado.ruido = App.estado.ruido || {});
  S.sovoz = false; S.chamadas = false;
  // AI model failed to load on this PC (engine "micvoz".ia): one notice per run; the simple filter keeps working
  addEventListener('fah:micvoz', (e) => { if (!e.detail || !e.detail.ia || App.iaFalhou) return; App.iaFalhou = true;
    App.toast?.('A limpeza com IA não carregou neste PC. O microfone segue com o filtro simples.'); });
  addEventListener('fah:micextra', (e) => { const d = e.detail || {}; if (d.nome === 'tosse') App.toast?.('O corte de tosse não abriu neste PC. A limpeza segue normal.'); });
  addEventListener('fah:micauto', (e) => { App.micAuto = e.detail || null; });
  const barras = Array.from({ length: 40 }, () => '<i></i>').join('');
  const AMB = (s) => s == null ? 'Ouvindo…' : s >= 30 ? 'Silencioso' : s >= 15 ? 'Um pouco de barulho' : 'Barulhento';

  App.detalhe({ id: 'ruido', montar(el) {
    const real = App.motor.conectado;
    el.style.setProperty('--corpo-min', '360px');      // this screen fits in less than the shell's 400 px (940x600 without scroll)
    el.innerHTML = `<div class="rd">
      <div class="painel entra"><h4>Antes e depois (ao vivo)<span class="ganho" data-ganho data-dica="Ruído a menos|Quanto o fundo ficou mais baixo nos últimos segundos"></span></h4><div class="dois">
        <div><div class="rot"><span>Entrada do microfone</span><span>com ruído</span></div><div class="onda2 antes" data-w="antes">${barras}</div></div>
        <div><div class="rot"><span>O que os outros ouvem</span><span>limpo</span></div><div class="onda2" data-w="depois">${barras}</div></div></div></div>
      <div class="dois">
        <div class="painel entra" style="animation-delay:.06s"><h4>Ajuste automático</h4>
          ${UI.linha('<span data-dica="Ambiente|O FAH mede sem parar o barulho do lugar e a sua voz, e se acerta sozinho.">Ambiente</span>', '<span class="val" data-a="amb"></span>')}
          ${UI.linha('<span data-dica="Volume da voz|Quanto o FAH mudou o volume da sua voz para ela chegar no volume certo: sobe voz baixa e desce voz alta.">Volume da voz</span>', '<span class="val" data-a="ganho"></span>')}
          ${UI.linha('<span data-dica="Tosses e risadas|Desde que o FAH abriu: tosses, espirros, pigarros e fungadas cortados, e risadas que passaram.">Tosses cortadas · risadas</span>', '<span class="val" data-a="cont"></span>')}</div>
        <div class="painel entra" style="animation-delay:.12s"><h4>Sempre ligado</h4>
          <ul class="faz"><li>Tira ventilador, teclado, cliques e barulho de fundo.</li><li>Abafa o microfone quando você para de falar.</li>
            <li>Corta tosse, espirro, pigarro e fungada, inclusive no meio da fala.</li><li>Deixa a sua risada passar inteira.</li><li>Tira o eco da sala.</li><li>Deixa a voz no volume certo, sem estourar.</li></ul>
          <div class="nota">Para ficar mudo na hora, segure uma tecla. <button class="lk" data-cfg>Escolher a tecla</button></div></div></div></div>`;

    // ---- automatic part: what it measured and set
    const A = (k) => el.querySelector(`[data-a=${k}]`);
    const mostra = (d) => { if (!el.isConnected) return;
      if (!d) { A('amb').textContent = 'Ouvindo…'; A('ganho').textContent = A('cont').textContent = '—'; return; }
      const snr = d.voz == null ? null : d.voz - d.piso;
      A('amb').textContent = AMB(snr); A('ganho').textContent = d.ganho == null ? '—' : `${d.ganho >= 0.05 ? '+' : ''}${UI.num(d.ganho)} dB`;
      A('cont').textContent = `${d.tosses | 0} · ${d.risos | 0}`; };
    const ouveAuto = (e) => { if (!el.isConnected) return removeEventListener('fah:micauto', ouveAuto); mostra(e.detail); };
    mostra(App.micAuto);

    // ---- live before/after + "−X dB de ruído"
    const a = el.querySelectorAll('[data-w=antes] i'), d = el.querySelectorAll('[data-w=depois] i'), gEl = el.querySelector('[data-ganho]');
    const ha = Array(40).fill(0), hd = Array(40).fill(0);
    const alt = (p) => Math.max(4, Math.min(100, (20 * Math.log10(p + 1e-6) + 60) / 60 * 100));
    const pinta = () => a.forEach((b, i) => { b.style.height = alt(ha[i]) + '%'; d[i].style.height = alt(hd[i]) + '%'; });
    // background drop: the quiet part of the last ~4 s (lower quarter of the input), input vs output, in dB
    const ganho = () => { const ix = ha.map((v, i) => i).filter((i) => ha[i] > 1e-4).sort((x, y) => ha[x] - ha[y]).slice(0, 10);
      if (ix.length < 5) { gEl.textContent = ''; return; }
      const e = (h) => ix.reduce((s, i) => s + h[i] * h[i], 0) / ix.length, db = 10 * Math.log10((e(ha) + 1e-12) / (e(hd) + 1e-12));
      gEl.textContent = db >= 1 ? `−${Math.round(db)} dB de ruído` : ''; };
    const nv = (e) => { if (!el.isConnected) return removeEventListener('fah:niveis', nv); if (App.estado.tela !== 'modulo') return;
      ha.shift(); ha.push(e.detail.mic || 0); hd.shift(); hd.push(e.detail.micSai || 0); pinta(); ganho(); };
    if (real) { addEventListener('fah:niveis', nv); addEventListener('fah:micauto', ouveAuto); pinta(); }
    else { mostra({ piso: -52, voz: -24, ganho: 6.5, tosses: 3, risos: 5 });
      const t = setInterval(() => { if (!el.isConnected) return clearInterval(t); if (App.estado.tela !== 'modulo') return;
        const agora = Date.now();
        a.forEach((b, i) => { const voz = Math.sin(i / 3 + agora / 300) * .5 + .5, r = Math.random();
          b.style.height = 8 + voz * 40 + r * 45 + '%'; d[i].style.height = 8 + voz * 45 + r * 45 * .15 + '%'; });
        gEl.textContent = '−27 dB de ruído'; }, 120); }

    el.addEventListener('click', (e) => { if (e.target.closest('[data-cfg]')) App.ir('config'); });
  } });
})();
