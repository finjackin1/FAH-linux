// Module: Equalizer (Som). previa() = small live preview on the card; detalhe = own screen. Later: own .dll.
// Detail screen:
// EQU/TONE/LIMIT toggles, preset button, big response curve, preamp + 10 faders, Bass/Treble knobs,
// parametric = band tabs + focused band panel (eq-bandas.js) + draggable handles on the curve. PC extras: wheel, double/wheel click = reset, right click = value box, A/B hold.
App.prev = App.prev || {};
App.prev.curva = () => { let p = 'M0 50'; for (let x = 0; x <= 300; x += 6) p += ` L${x} ${50 - Math.sin(x / 45) * 18 - Math.cos(x / 20) * 6}`;
  return `<svg viewBox="0 0 300 100" preserveAspectRatio="none"><path d="${p}" fill="none" stroke="var(--ac)" stroke-width="3"/><path d="${p} L300 100 L0 100Z" fill="var(--ac)" opacity=".15"/></svg>`; };
// semChave (04/12, user): no on/off switch; everything at 0 / flat / nothing chosen is "off" (the engine ignores ligado.eq)
App.modulo({ id: 'eq', lado: 'som', ordem: 1, semChave: true,nome: 'Equalizador', icone: 'eq', desc: 'Gráfico e paramétrico, presets e AutoEQ do seu fone.', previa: App.prev.curva });

(() => {
  const css = `
  .pq{--kbg:#222;--krim:#484848;--kind:#ccc;--arc1:#ffb340;--arc2:#ff6a3d;user-select:none;display:grid;grid-template-columns:minmax(0,1fr);grid-template-rows:minmax(min-content,1fr) minmax(170px,1.5fr);gap:14px}
  .pq>.painel{display:flex;flex-direction:column;min-height:0}
  .pq .topo{display:flex;align-items:center;gap:8px;flex-wrap:wrap}
  .pq .tg{border:1.5px solid var(--krim);background:none;color:var(--fg2);font:700 12px var(--fonte);letter-spacing:1px;padding:7px 14px;border-radius:8px;cursor:pointer;transition:.2s}
  .pq .tg.on{background:var(--ac);border-color:var(--ac);color:#000}
  .pq .preset{margin-left:10px;border:0;background:var(--controle);color:var(--fg);font:600 13px var(--fonte);padding:8px 14px;border-radius:8px;cursor:pointer;display:flex;gap:8px;align-items:center;position:relative}
  .pq .preset small{color:var(--fg2);font-weight:400}
  .pq .pop{position:absolute;top:calc(100% + 6px);left:0;z-index:20;background:var(--bg3);border-radius:12px;padding:6px;min-width:220px;box-shadow:0 12px 40px rgba(0,0,0,.6);text-align:left;opacity:0;visibility:hidden;pointer-events:none;transform:translateY(-6px);transition:opacity .15s,transform .15s,visibility 0s .15s}
  .pq .pop.on{opacity:1;visibility:visible;pointer-events:auto;transform:none;transition:opacity .15s,transform .15s}
  .pq .pop div{padding:7px 12px;border-radius:7px;font-weight:400}.pq .pop div.atual{font-weight:600}.pq .pop div:hover,.pq .pop div.foco{background:var(--ac);color:#000}
  .pq .pop hr{border:0;border-top:.5px solid var(--linha);margin:5px 4px}
  .pq .pop div[data-meu]{display:flex;align-items:center;gap:8px}.pq .pop .x{margin-left:auto;width:22px;height:22px;border-radius:6px;display:grid;place-items:center;font-size:15px;opacity:.6}.pq .pop .x:hover{opacity:1;background:rgba(0,0,0,.2)}
  .pq .nome-preset{margin-left:10px;width:210px;border:1.5px solid var(--ac);background:var(--controle);color:var(--fg);font:600 13px var(--fonte);padding:6px 12px;border-radius:8px;outline:0}
  .pq .nome-preset::placeholder{color:var(--fg3);font-weight:400}.pq .nome-preset.erro{border-color:var(--perigo)}
  .pq .dir{margin-left:auto;display:flex;gap:8px;align-items:center}
  .pq .bt{border:0;background:var(--controle);color:var(--fg);font:500 12px var(--fonte);padding:7px 12px;border-radius:8px;cursor:pointer}
  .pq .bt:active,.pq .bt.seg{background:var(--ac);color:#000}
  .pq .vinc{margin-left:8px;display:flex;align-items:center;gap:6px;white-space:nowrap}.pq .vinc svg{width:15px;height:15px;flex:none}
  .pq .curva{position:relative;flex:1;min-height:80px;margin-top:12px;border-radius:var(--r-med);background:#111;overflow:hidden}
  .pq .curva svg{position:absolute;inset:0;width:100%;height:100%}
  .pq .curva text{fill:#666;font:10px var(--fonte)}
  .pq .alca{cursor:grab;stroke:#000;stroke-width:2}.pq .alca.sel{stroke:#fff;stroke-width:3}
  .pq .alca.nasce{transform-box:fill-box;transform-origin:center;animation:alNasce .35s var(--curva) both}@keyframes alNasce{from{opacity:0;transform:scale(0)}60%{transform:scale(1.25)}}
  .pq .baixo{display:flex;gap:14px;align-items:stretch;min-height:0}
  .pq .faders.entra-modo,.pq .curva.entra-modo{animation:eqModo .3s var(--curva) both}@keyframes eqModo{from{opacity:0;transform:translateY(10px)}}
  .pq .faders{flex:1;min-width:0;display:flex;gap:4px;background:var(--bg2);border-radius:var(--r-card);padding:14px 10px;transition:opacity .3s}
  .pq .faders .sep{width:1px;background:var(--linha);margin:20px 6px}
  .pq .fd{flex:1;display:flex;flex-direction:column;align-items:center;gap:8px;font-variant-numeric:tabular-nums;cursor:ns-resize;min-width:32px}
  .pq .fd.pre{background:#111;border-radius:10px;padding:0 4px;flex:none;width:60px}
  .pq .fd .v{font-size:11px;color:var(--fg);min-height:14px}.pq .fd small{font-size:11px;color:var(--fg2)}
  .pq .fd .tr{position:relative;width:4px;flex:1;min-height:40px;border-radius:2px;background:#333;margin:14px 0}
  .pq .fd .tr::before{content:"";position:absolute;left:-8px;right:-8px;top:50%;height:1px;background:#555}
  .pq .fd .pe{position:absolute;left:0;right:0;min-height:0;background:linear-gradient(var(--arc1),var(--arc2));border-radius:2px}
  .pq .fd .po{position:absolute;left:50%;width:24px;height:44px;margin:-22px 0 0 -12px;border-radius:12px;background:var(--kbg);box-shadow:inset 0 0 0 2px var(--krim),0 3px 8px rgba(0,0,0,.5);transition:box-shadow .15s}
  .pq .fd .po::after{content:"";position:absolute;left:7px;right:7px;top:21px;height:2px;border-radius:1px;background:var(--kind)}
  .pq .fd:hover .po,.pq .fd.ar .po{box-shadow:inset 0 0 0 3px #6a6a6a,0 3px 8px rgba(0,0,0,.5)}
  .pq .tone{width:236px;flex:none;background:var(--bg2);border-radius:var(--r-card);padding:14px;display:grid;grid-template-columns:repeat(3,1fr);column-gap:8px;row-gap:10px;align-content:center}
  .pq .tone h5{grid-column:1/3;grid-row:1;margin:0;font-size:11px;color:var(--fg2);letter-spacing:1px;text-align:center}
  .pq .kn{display:flex;flex-direction:column;align-items:center;gap:2px;cursor:ns-resize;transition:opacity .3s}
  .pq .tone h5.lim{grid-column:3}.pq .tone .kn{grid-row:2}
  .pq .kn svg{width:64px;height:64px}.pq .kn b{font-size:11px;font-weight:500;color:var(--fg2)}.pq .kn .v{font-size:11px;font-variant-numeric:tabular-nums}
  .pq .kn.peq svg{width:64px;height:64px}`;
  document.head.insertAdjacentHTML('beforeend', `<style>${css}</style>`);

  const HZ = [31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000];
  const PRESETS_SOM = { Plano: [0, 0, 0, 0, 0, 0, 0, 0, 0, 0], 'Graves+': [6, 5, 3, 1, 0, 0, 0, 0, 0, 0], Voz: [-3, -2, -1, 1, 3, 4, 3, 1, 0, -1],
    Jogo: [2, 1, 0, -1, 0, 2, 4, 5, 3, 1], Cinema: [5, 3, 1, 0, -1, 0, 2, 3, 4, 3], Rock: [4, 3, 1, -1, -2, 0, 2, 3, 4, 4], 'Agudos+': [0, 0, 0, 0, 0, 1, 3, 5, 6, 6] };
  const MAXB = 15;                                   // parametric band limit
  const CORES = ['#ff9f0a', '#30d158', '#0a84ff', '#bf5af2', '#ff375f', '#64d2ff', '#ffd60a', '#5e5ce6', '#66d4cf', '#ac8e68', '#ff8fab', '#a2e04f', '#d0a0ff', '#ff6a3d', '#c7c7cc'];   // one per band (MAXB)
  const TIPOS = [['pico', 'Pico'], ['grave', 'Prat. grave'], ['agudo', 'Prat. aguda'], ['pb', 'Passa-baixa'], ['pa', 'Passa-alta']];
  // drawing shared with the AutoEQ preview (autoeq.js), so both always look the same
  const arco = (a0, a1, r = 31) => { const pt = (a) => [35 + r * Math.sin(a), 35 - r * Math.cos(a)], [x0, y0] = pt(a0), [x1, y1] = pt(a1);
    return `M${x0} ${y0} A${r} ${r} 0 ${Math.abs(a1 - a0) > Math.PI ? 1 : 0} ${a1 > a0 ? 1 : 0} ${x1} ${y1}`; };
  // knob: n = value 0..1, z = where the arc grows from (0..1)
  const knobSvg = (n, z, cor) => { const A = 2.36, a = -A + n * 2 * A, ini = -A + z * 2 * A;
    return `<path d="${arco(-A, A)}" stroke="#2c2c30" stroke-width="4" stroke-linecap="round" fill="none"/>${Math.abs(a - ini) > .01 ? `<path d="${arco(ini, a)}" stroke="${cor || 'currentColor'}" stroke-width="4" fill="none" stroke-linecap="round"/>` : ''}
      <defs><linearGradient id="pqk"><stop offset="0" stop-color="#ffb340"/><stop offset="1" stop-color="#ff6a3d"/></linearGradient></defs>
      <circle cx="35" cy="35" r="24.5" fill="var(--kbg)" stroke="var(--krim)" stroke-width="1.6"/><rect x="33.2" y="14.5" width="3.6" height="8.5" rx="1.8" fill="var(--kind)" transform="rotate(${a * 57.3} 35 35)"/>`; };
  // graphic curve: monotone cubic through the bar tops (never overshoots), straight to the edges
  const monotona = (x, y) => { const n = x.length, d = [], m = [];
    for (let i = 0; i < n - 1; i++) d.push((y[i + 1] - y[i]) / (x[i + 1] - x[i]));
    for (let i = 0; i < n; i++) m.push(!i || i === n - 1 || d[i - 1] * d[i] <= 0 ? 0 : 2 * d[i - 1] * d[i] / (d[i - 1] + d[i]));
    return (v) => { if (v <= x[0]) return y[0]; if (v >= x[n - 1]) return y[n - 1]; let i = 0; while (v > x[i + 1]) i++;
      const l = x[i + 1] - x[i], s = (v - x[i]) / l, a = s * s, b = a * s;
      return (2 * b - 3 * a + 1) * y[i] + (b - 2 * a + s) * l * m[i] + (3 * a - 2 * b) * y[i + 1] + (b - a) * l * m[i + 1]; }; };
  App.eqDesenho = { knobSvg, monotona };
  // factory: same EQ screen for Som and Mic (cfg: id, chave, presets, padrao, autoeq, extra(anima) html, liga(el) events)
  App.criaEq = (cfg) => { const PRESETS = cfg.presets;
  const E = (App.estado[cfg.chave] = App.estado[cfg.chave] || { modo: 'grafico', pre: 0, g: PRESETS[cfg.padrao].slice(), bass: 0, treble: 0, teto: 0, preset: cfg.padrao, sel: 0,
    bandas: [{ t: 'grave', f: 90, g: 4, q: .7, on: 1 }, { t: 'pico', f: 900, g: -2, q: 1.4, on: 1 }, { t: 'pico', f: 3500, g: 3, q: 1, on: 1 }, { t: 'agudo', f: 10000, g: 2, q: .7, on: 1 }] });
  // user presets: name -> snapshot of the whole EQ (mode, graphic, bands, pre, tone); saved with the rest of the state
  E.meus = E.meus || {};
  // no on/off switches any more (0 dB = off): old states that had one off become 0 here, so the sound stays the same
  const semChaves = (o) => { if (!o || typeof o !== 'object') return;
    if (o.equ === false) { o.pre = 0; if (Array.isArray(o.g)) o.g = o.g.map(() => 0); (o.bandas || []).forEach((b) => { b.g = 0; }); if (o.modo !== 'param') o.preset = 'Plano'; }
    if (o.tone === false) { o.bass = 0; o.treble = 0; }
    if (o.limit === false) o.teto = 0;
    if (o.autoeq && o.autoeq.on === false) o.autoeq = null;
    delete o.equ; delete o.tone; delete o.limit; };
  semChaves(E); semChaves(E.geral); Object.values(E.perfis || {}).forEach(semChaves);
  // a factory preset = its curve with Grave/Agudo at 0 (04/12, user: Plano locked to an output kept the +5 bass). Old states
  // with a factory name over other tone: the locked one that is playing goes to 0, any other becomes Personalizado
  [E, E.geral].forEach((o) => { if (o && PRESETS[o.preset] && (o.bass || o.treble)) { if (o.alvo) o.bass = o.treble = 0; else o.preset = ''; } });
  // A/B (14/12 remake): two buttons, A = your sound, B = the original (everything below that is off 0 dB switched off); the lit one is what you hear
  const LADO = cfg.chave === 'eqmic' ? 'mic' : 'som';
  const AB = LADO === 'som' ? [['equ', 'Equalizador'], ['tone', 'Graves e agudos'], ['autoeq', 'AutoEQ']] : [['equ', 'Equalizador'], ['tone', 'Graves e agudos']];
  const abLig = (k) => (k === 'autoeq' ? !!E.autoeq?.on                         // is this item not at 0 dB right now
    : k === 'tone' ? Math.abs(E.bass) >= .01 || Math.abs(E.treble) >= .01
    : Math.abs(E.pre) >= .005 || (E.modo === 'grafico' ? E.g.some((g) => g) : E.bandas.some((b) => b.on && Math.abs(b.g) >= .005)));
  // shared on/off indicator of the top bar (04/12, user): the preset button (EQ + tone + Limite) and the AutoEQ pill light their own
  // first icon in the accent colour when that part changes the sound, grey with grey text when all at 0 (CSS .ind in autoeq.css)
  const eqLig = () => abLig('equ') || abLig('tone') || (E.teto ?? 0) < 0;
  // 13/12 (user): the Equalizador has no on/off switch anywhere; "on" = anything off the default (0 dB / flat). Início chips read it from here
  App.eqAtivo = App.eqAtivo || {}; App.eqAtivo[LADO] = () => eqLig() || abLig('autoeq');
  const abBandas = () => E.modo === 'grafico' ? E.g.some((g) => g) : E.bandas.some((b) => b.on && Math.abs(b.g) >= .005);   // B drops the EQ bands, never the preamp
  const abVis = () => AB.filter((a) => (a[0] === 'equ' ? abBandas() : abLig(a[0])));                            // only what is not at 0 dB: it is what B switches off
  App.abOff = App.abOff || {}; App.abOff[LADO] = null;     // on B now: the ids switched off (null = on A)
  App.motor.enviar({ tipo: 'ab', lado: LADO, off: [] });  // UI (re)loaded: nothing can be held
  const ef = (k) => !App.abOff[LADO]?.includes(k);   // what is really playing (drawing only; E is never touched)
  const esc = (s) => String(s).replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]);
  // band color follows the band (b.c = color slot), so a dragged/deleted band keeps its color; old bands: slot = position
  const cor = (i) => CORES[(E.bandas[i]?.c ?? i) % CORES.length];
  const fixaCores = (exceto) => E.bandas.forEach((b, i) => { if (b !== exceto && b.c == null) b.c = i % CORES.length; });
  const mexeu = () => { if (E.meus[E.preset]) E.preset = ''; };   // edits break the link to a user preset
  // presets locked to an output device (03/Dec/2026, replaces the old per-device sound E.perfis): E.travas[device] = preset name.
  // That output playing -> its preset goes over the general sound; another output -> the general sound comes back.
  // E.alvo = device whose preset is live ('' = general), E.geral = general sound parked meanwhile. Same idea as Poweramp's
  // "assign preset to output" (androidpolice.com/2013/06/26/poweramp-tip-automate-your-eq-presets-based-on-audio-output…).
  const CAMPOS = ['modo', 'pre', 'g', 'bandas', 'bass', 'treble', 'teto', 'preset', 'autoeq'];
  const copia = (o) => JSON.parse(JSON.stringify(o ?? null));
  const foto = () => copia(Object.fromEntries(CAMPOS.map((k) => [k, E[k]])));
  const carregar = (s) => { Object.assign(E, { autoeq: null }, copia(s)); semChaves(E); E.sel = 0; };   // a sound saved without AutoEQ has none (must not keep the previous one)
  // what a user preset can hold, each part on its own ("combined or not"): old presets held EQ + tone
  const PARTES = { eq: ['modo', 'g', 'bandas', 'pre'], tom: ['bass', 'treble'], lim: ['teto'], aq: ['autoeq'] };
  const partesDe = (n) => (PRESETS[n] ? ['eq', 'tom'] : E.meus[n]?.partes || ['eq', 'tom']);
  const somDe = (n) => (PRESETS[n] ? { modo: 'grafico', g: PRESETS[n].slice(), bass: 0, treble: 0 } : copia(E.meus[n] || {}));
  // 14/12 (user): a stacked effect (tone, limit, AutoEQ) counts only when off its default; same test as abLig, for a saved sound s
  const ligaEm = (s, k) => (k === 'aq' ? !!s.autoeq?.on : k === 'tom' ? Math.abs(s.bass || 0) >= .01 || Math.abs(s.treble || 0) >= .01 : k === 'lim' ? (s.teto ?? 0) < 0 : false);
  // an effect the user switched OFF inside a preset is kept in s.parado[k] (so its button can bring it back) and plays as "no effect"
  // (0 dB tone, no limit, no AutoEQ), not as "whatever was on before". tocar(n) = [sound to play, parts it sets]
  const NEUTRO = { tom: { bass: 0, treble: 0 }, lim: { teto: 0 }, aq: { autoeq: null } };
  const tocar = (n) => { const s = somDe(n), p = partesDe(n).slice(); Object.keys(s.parado || {}).forEach((k) => { if (NEUTRO[k] && !p.includes(k)) { p.push(k); Object.assign(s, NEUTRO[k]); } }); delete s.parado; return [s, p]; };
  // 14/12 (his "o FAH só pega o nome"): Windows names look like "Alto-falantes (JBL Flip 7)": the kind first, the real device in the parens
  // (what Início already shows big). So the short name is the part in the parens; if another known output would get the same short name
  // (two endpoints of one sound card) the full name stays, so two rows never look alike
  const curto = (n) => { const m = /^(.*?)\s*\((.+)\)\s*$/.exec(n || ''); if (!m || !m[2].trim()) return n;
    const c = m[2].trim(), outros = [...(App.estado.dispositivos?.som || []).map((d) => d.n), ...Object.keys(E.travas || {})];
    return outros.some((x) => x !== n && x && (/^(.*?)\s*\((.+)\)\s*$/.exec(x)?.[2] || '').trim() === c) ? n : c; };
  let redesenha = null, naTela = null, pare = null;   // naTela(n): the mounted screen applies preset n with its glide/morph; pare(): stops a glide where it is
  // 04/12 also: E.favs = favorites bar (names, up to MAXF), E.teclas[preset] = own global hotkey ("Ctrl + Alt + 1", registered by
  // Janela.cs EqExtras), E.programas[process name] = { p: preset, nome, arq } = preset used while that program is open
  const MAXF = 6;
  if (cfg.porSaida) { E.alvo = E.alvo || ''; E.travas = E.travas || {}; E.favs = Array.isArray(E.favs) ? E.favs : []; E.teclas = E.teclas || {}; E.programas = E.programas || {};
    const saida = () => (App.estado.motor?.saidas || [])[0] || '';
    // old per-device sounds become presets "Som do <device>" locked to it (the live one with what is playing now)
    if (E.perfis) { for (const [d, s] of Object.entries(E.perfis)) { let n = 'Som do ' + curto(d), k = 2; while (PRESETS[n] || E.meus[n]) n = `Som do ${curto(d)} ${k++}`;
        const v = d === E.alvo ? foto() : copia(s); delete v.preset; E.meus[n] = { ...v, partes: ['eq', 'tom', 'lim', 'aq'] }; E.travas[d] = n; if (d === E.alvo) E.preset = n; }
      delete E.perfis; }
    const travaDe = (d) => { const n = d && E.travas[d]; return n && (PRESETS[n] || E.meus[n]) ? n : ''; };
    // Linux: the same device has another name than on Windows ("VK S1 S (VK S1)" -> "Estéreo analógico (VK S1)", "JBL Flip 7 (JBL Flip 7)" -> "JBL Flip 7"):
    // a lock whose device is not here moves to the output of the same model
    const pedacos = (x) => { const m = /^(.*?)\s*\((.+)\)\s*$/.exec(x); return m ? [m[1].trim(), m[2].trim()] : [x.trim()]; };
    const religar = (d) => { if (E.travas[d]) return; const mod = pedacos(d).pop(), aqui = (App.estado.dispositivos?.som || []).map((x) => x.n);
      const k = Object.keys(E.travas).find((x) => !aqui.includes(x) && pedacos(x).includes(mod)); if (!k) return;
      E.travas[d] = E.travas[k]; delete E.travas[k]; if (E.alvo === k) E.alvo = d; };
    const sobre = (n) => { Object.assign(E, tocar(n)[0]); delete E.partes; semChaves(E); E.preset = n; E.ultimo = n; E.sel = 0; };   // preset parts over the sound
    // what plays over the general sound: the newest open program with a preset (Peace / G HUB: a program's profile while it runs,
    // back to the sound before when it closes), else the preset locked to the output. E.alvo = 'app:<process>' | device | ''
    const progDe = (x) => { const n = E.programas[x]?.p; return n && (PRESETS[n] || E.meus[n]) ? n : ''; };
    const fonte = () => { const a = App.estado.programas?.abertos || [];
      for (let i = a.length - 1; i >= 0; i--) { const p = progDe(a[i]); if (p) return ['app:' + a[i], p]; }
      const d = saida(); if (!d) return E.alvo.startsWith('app:') ? ['', ''] : [E.alvo, travaDe(E.alvo)];   // engine off (no output): the output's preset stays
      religar(d); const p = travaDe(d); return p ? [d, p] : ['', '']; };
    const trocar = (forca) => { const [d, p] = fonte(); if (d === E.alvo && !forca) return;
      if (!E.alvo && d) E.geral = foto();              // leaving the general sound: park it
      if ((E.alvo || d) && E.geral) carregar(E.geral);  // start again from the general sound
      if (d) sobre(p); else delete E.geral;
      E.alvo = d; };
    App.eqSaida = { saida, trocar };
    addEventListener('fah:motor', () => { trocar(); redesenha?.(); });
    addEventListener('fah:programas', () => { trocar(); redesenha?.(); });
    trocar();
    // ---- preset manager (modulos/eq-presets.js): all changes go through here ----
    const livre = (n) => { n = String(n).trim().slice(0, 32) || 'Meu preset'; let x = n, k = 2; while (PRESETS[x] || E.meus[x]) x = `${n.slice(0, 28)} ${k++}`; return x; };
    const doSom = (p) => { const s = { partes: p }; p.forEach((k) => PARTES[k].forEach((c) => { s[c] = copia(E[c]); })); return s; };
    const ordem = (f) => { const l = Object.entries(E.meus); E.meus = {}; f(l).forEach(([k, v]) => { E.meus[k] = v; }); };
    const reavaliar = () => { trocar(true); redesenha?.(); };
    const ehAlvo = (n) => !!n && fonte()[1] === n;   // preset n is the one playing over the general sound now
    // a preset's name in the other lists (favorites, hotkeys, programs, locks), for rename (b) and delete (b = '')
    const outros = (a, b) => { E.favs = E.favs.map((x) => (x === a ? b : x)).filter(Boolean);
      if (a in E.teclas) { if (b) E.teclas[b] = E.teclas[a]; delete E.teclas[a]; }
      for (const x in E.programas) if (E.programas[x].p === a) { if (b) E.programas[x].p = b; else delete E.programas[x]; } };
    const num = (v, a, b, d) => (Number.isFinite(+v) ? Math.max(a, Math.min(b, +v)) : d);
    // imported preset: only known parts and fields, numbers kept inside the screen's ranges
    const limpo = (s) => { const p = (Array.isArray(s.partes) ? s.partes : []).filter((k, i, l) => PARTES[k] && l.indexOf(k) === i); if (!p.length) return null; const v = { partes: Object.keys(PARTES).filter((k) => p.includes(k)) };
      if (p.includes('eq')) { if (!Array.isArray(s.g) || s.g.length !== 10) return null; v.modo = s.modo === 'param' ? 'param' : 'grafico'; v.g = s.g.map((x) => num(x, -15, 15, 0)); v.pre = num(s.pre, -15, 15, 0);
        v.bandas = (Array.isArray(s.bandas) ? s.bandas : []).filter((b) => b && TIPOS.some((t) => t[0] === b.t)).slice(0, MAXB)
          .map((b) => ({ t: b.t, f: num(b.f, 20, 20000, 1000), g: num(b.g, -15, 15, 0), q: num(b.q, .1, 10, 1), on: b.on ? 1 : 0 })); }
      if (p.includes('tom')) { v.bass = num(s.bass, -10, 10, 0); v.treble = num(s.treble, -10, 10, 0); }
      if (p.includes('lim')) v.teto = num(s.teto, -12, 0, 0);
      if (p.includes('aq')) v.autoeq = s.autoeq && typeof s.autoeq === 'object' && Array.isArray(s.autoeq.b) ? copia(s.autoeq) : null;
      if (s.parado && typeof s.parado === 'object') { const pa = {};   // effects the exporter had switched off in this preset
        ['tom', 'lim', 'aq'].filter((k) => !p.includes(k) && s.parado[k] && typeof s.parado[k] === 'object').forEach((k) => { const o = s.parado[k];
          if (k === 'tom') pa.tom = { bass: num(o.bass, -10, 10, 0), treble: num(o.treble, -10, 10, 0) }; else if (k === 'lim') pa.lim = { teto: num(o.teto, -12, 0, 0) };
          else if (o.autoeq && typeof o.autoeq === 'object' && Array.isArray(o.autoeq.b)) pa.aq = { autoeq: copia(o.autoeq) }; });
        if (Object.keys(pa).length) v.parado = pa; }
      return v; };
    // response of a preset for the list and the detail (graphic = smooth line through the bars, like the screen)
    const curvaDe = (n, W, H, esc = 15) => { const s = somDe(n), y = (g) => H / 2 - g / esc * (H / 2 - 2), lx = (f) => Math.log(f / 20) / Math.log(1000) * W;
      let mono = null; if (s.modo === 'grafico' && s.g) { const xs = HZ.map(lx), ys = s.g.map(y); mono = monotona(xs, ys); }
      let p = ''; for (let i = 0; i <= 80; i++) { const x = W * i / 80, f = 20 * Math.pow(1000, x / W); let v = mono ? (x < lx(HZ[0]) ? y(s.g[0]) : x > lx(HZ[9]) ? y(s.g[9]) : mono(x)) : y(resp(f, false, s));
        if (s.bass != null) v -= (resp(f, true, { bass: s.bass, treble: s.treble }) / esc) * (H / 2 - 2);
        p += `${i ? 'L' : 'M'}${x.toFixed(1)} ${Math.max(-H, Math.min(2 * H, v)).toFixed(1)}`; } return p; };
    App.eqPresets = { E, PRESETS, PARTES, partesDe, somDe, curto, saida, travaDe, curvaDe,
      fabrica: () => Object.keys(PRESETS), meus: () => Object.keys(E.meus),
      // known outputs: this PC's devices, the one playing now and any with a preset locked to it (even unplugged)
      aparelhos: () => [...new Set([saida(), ...(App.estado.dispositivos?.som || []).filter((d) => d.f).map((d) => d.n), ...Object.keys(E.travas)].filter(Boolean))],
      // on screen = glide; hidden in the tray (hotkey, program) there are no frames to glide with: straight to the sound
      usar(n) { if (!PRESETS[n] && !E.meus[n]) return; if (naTela && !document.hidden) return naTela(n); pare?.(); sobre(n); redesenha?.(); },
      // the manager's Cancel after "apply on select": the sound from before it opened comes back
      foto: () => ({ s: foto(), u: E.ultimo }), voltar(f) { pare?.(); carregar(f.s); E.ultimo = f.u; redesenha?.(); },
      guardar(n, d) { if (!E.meus[n] || !d) return; E.meus[n] = copia(d); if (ehAlvo(n)) reavaliar(); else redesenha?.(); },   // undo of "save the sound here"
      novo(nome, p) { const n = livre(nome); E.meus[n] = doSom(p); E.preset = n; E.ultimo = n; redesenha?.(); return n; },
      // 14/12 (his "sobrescrever a eq atual", "…" menu): the sound playing now goes over your preset n, with the parts it has now
      // (equalizer, tone, and limit / AutoEQ when they are on). Returns "put it back" (undo), null if n is not yours
      gravar(n) { if (!E.meus[n]) return null; const ant = copia(E.meus[n]), pa = E.preset, pu = E.ultimo;
        E.meus[n] = doSom(['eq', 'tom', ...(E.teto < 0 ? ['lim'] : []), ...(E.autoeq ? ['aq'] : [])]); E.preset = n; E.ultimo = n; if (ehAlvo(n)) reavaliar(); else redesenha?.();
        return () => { if (!E.meus[n]) return; E.meus[n] = ant; E.preset = pa; E.ultimo = pu; if (ehAlvo(n)) reavaliar(); else redesenha?.(); }; },
      duplicar(n) { const s = PRESETS[n] ? { ...somDe(n), partes: partesDe(n) } : copia(E.meus[n]), d = livre(n + ' (cópia)');
        ordem((l) => { const i = l.findIndex(([k]) => k === n); l.splice(i < 0 ? l.length : i + 1, 0, [d, s]); return l; }); return d; },
      renomear(a, b) { b = String(b).trim(); if (!E.meus[a]) return 'Esse preset não existe mais.'; if (!b) return 'Digite um nome.'; if (b === a) return '';
        if (PRESETS[b] || E.meus[b]) return 'Já existe um preset com esse nome.';
        ordem((l) => l.map(([k, v]) => [k === a ? b : k, v]));
        for (const d in E.travas) if (E.travas[d] === a) E.travas[d] = b; outros(a, b);
        if (E.preset === a) E.preset = b; if (E.ultimo === a) E.ultimo = b; redesenha?.(); return ''; },
      // returns "put it back" (undo instead of asking first: primer.style/product/scenario-patterns/delete)
      apagar(n) { if (!E.meus[n]) return null; const l = Object.keys(E.meus), pos = l.indexOf(n), dados = E.meus[n], tr = Object.keys(E.travas).filter((d) => E.travas[d] === n), era = E.preset === n;
        const vivo = ehAlvo(n), fv = E.favs.indexOf(n), tc = E.teclas[n], pg = Object.keys(E.programas).filter((x) => E.programas[x].p === n).map((x) => [x, E.programas[x]]);
        delete E.meus[n]; tr.forEach((d) => delete E.travas[d]); outros(n, ''); if (E.preset === n) E.preset = ''; if (vivo) reavaliar(); else redesenha?.();
        return () => { if (E.meus[n]) return; ordem((x) => { x.splice(Math.min(pos, x.length), 0, [n, dados]); return x; }); tr.forEach((d) => { E.travas[d] = n; }); if (era && !E.preset) E.preset = n;
          if (fv >= 0 && !E.favs.includes(n)) E.favs.splice(Math.min(fv, E.favs.length), 0, n); if (tc && !Object.values(E.teclas).includes(tc)) E.teclas[n] = tc;
          pg.forEach(([x, r]) => { if (!E.programas[x]) E.programas[x] = r; });
          if (ehAlvo(n)) reavaliar(); else redesenha?.(); }; },
      // part k in/out of preset n; in = taken from the sound playing now. At least one part stays
      // 14/12: out = the values stay in s.parado[k] (the preset plays without that effect); in = the kept values come back (none kept = taken from the sound now)
      parte(n, k, on) { const s = E.meus[n]; if (!s) return ''; const p = partesDe(n).filter((x) => x !== k); if (on) p.push(k); else if (!p.length) return 'O preset precisa guardar pelo menos uma parte.';
        s.partes = Object.keys(PARTES).filter((x) => p.includes(x)); const g = s.parado?.[k];
        if (on) { PARTES[k].forEach((c) => { s[c] = copia(g && c in g ? g[c] : E[c]); }); if (g) { delete s.parado[k]; if (!Object.keys(s.parado).length) delete s.parado; } }
        else { s.parado = s.parado || {}; s.parado[k] = Object.fromEntries(PARTES[k].filter((c) => c in s).map((c) => [c, s[c]])); PARTES[k].forEach((c) => { delete s[c]; }); }
        if (ehAlvo(n)) reavaliar(); else if (E.preset === n) { pare?.(); sobre(n); redesenha?.(); } return ''; },   // the one playing changes the sound right now
      // stacked effects shown as buttons under the preset's graph: only those off their default (on), plus the ones switched off by the user (off)
      efeitos(n) { const s = E.meus[n]; if (!s) return []; const p = partesDe(n), pa = s.parado || {}, o = [];
        if (!p.includes('eq')) o.push({ k: 'eq', on: false });
        ['tom', 'lim', 'aq'].forEach((k) => { if (p.includes(k)) { if (ligaEm(s, k)) o.push({ k, on: true }); } else if (pa[k] && ligaEm(pa[k], k)) o.push({ k, on: false }); });
        return o; },
      // lock preset n to output d (one preset per output: the old one lets go), or free it (n = '')
      travar(d, n) { if (n) E.travas[d] = n; else delete E.travas[d]; if (d === saida()) reavaliar(); else redesenha?.(); },
      // favorites bar beside the screen title (SteelSeries Sonar "Favorites bar": star a preset, then one click applies it)
      MAXF, favorito: (n) => E.favs.includes(n),
      fav(n, on) { const l = E.favs.filter((x) => x !== n); if (on) { if (l.length >= MAXF) return `Cabem ${MAXF} favoritos. Tire a estrela de um para pôr outra.`; l.push(n); } E.favs = l; redesenha?.(); return ''; },
      // own global hotkey (Peace: "attach a hotkey to your configuration"): one key combo, one preset
      tecla(n, t) { let de = ''; for (const k in E.teclas) if (E.teclas[k] === t && k !== n) { de = k; delete E.teclas[k]; } if (t) E.teclas[n] = t; else delete E.teclas[n]; redesenha?.(); return de; },
      // program x (process name) plays preset r.p while open (one preset per program), or no longer (r = null)
      programa(x, r) { const antes = E.alvo; if (r) E.programas[x] = r; else delete E.programas[x];
        if (antes === 'app:' + x || (App.estado.programas?.abertos || []).includes(x)) reavaliar(); else redesenha?.(); },
      abertos: () => App.estado.programas?.abertos || [],
      // preset file (FxSound / Wave Link export presets to keep or take to another PC): what the presets hold, without this PC's
      // devices, programs or keys. Import: same name and same sound = skipped (FxSound skips duplicates); taken name = new name
      exportar: (ns) => JSON.stringify({ fah: 'presets', v: 1, presets: ns.filter((n) => E.meus[n]).map((n) => ({ nome: n, ...copia(E.meus[n]) })) }, null, 1),
      importar(txt) { let j = null; try { j = JSON.parse(txt); } catch (e) { /* not JSON */ }
        if (j?.fah !== 'presets' || !Array.isArray(j.presets)) return { erro: 'Esse arquivo não é de presets do FAH.' };
        const r = { nomes: [], iguais: 0, ruins: 0 };
        for (const s of j.presets) { const v = s && typeof s === 'object' ? limpo(s) : null; if (!v) { r.ruins++; continue; }
          const n0 = String(s.nome || 'Importado').trim().slice(0, 32) || 'Importado', ja = E.meus[n0];
          if (ja && JSON.stringify(partesDe(n0)) === JSON.stringify(v.partes) && v.partes.every((k) => PARTES[k].every((c) => JSON.stringify(ja[c] ?? null) === JSON.stringify(v[c] ?? null))) && JSON.stringify(ja.parado ?? null) === JSON.stringify(v.parado ?? null)) { r.iguais++; continue; }
          const n = livre(n0); E.meus[n] = v; r.nomes.push(n); }
        redesenha?.(); return r; } };
  }
  const popHtml = () => Object.keys(PRESETS).map((k) => `<div data-preset="${k}">${k}</div>`).join('')
    + (Object.keys(E.meus).length ? '<hr>' + Object.keys(E.meus).map((k) => `<div data-preset="${esc(k)}" data-meu="1">${esc(k)}<span class="x" data-apaga="1" title="Apagar este preset">×</span></div>`).join('') : '')
    + '<hr><div data-salvar="1">Salvar como preset…</div>';
  let elEq = null;                                   // mounted EQ screen (set in montar)
  if (cfg.porSaida) {
    // Peace / Equalizer APO text ("Preamp: X dB", "Filter N: ON PK Fc F Hz Gain G dB Q Q") -> user preset in parametric mode.
    // Peace LP/HP (cut above/below Fc) have no exact twin here: our pb/pa boost/cut their band, so HP -> pb -15 dB, LP -> pa -15 dB.
    const TP = { PK: 'pico', PEQ: 'pico', MODAL: 'pico', LS: 'grave', LSC: 'grave', LSQ: 'grave', HS: 'agudo', HSC: 'agudo', HSQ: 'agudo', LP: 'pa', LPQ: 'pa', HP: 'pb', HPQ: 'pb' };
    const n = (s) => { const x = parseFloat(String(s).replace(',', '.')); return Number.isFinite(x) ? x : null; };   // "." or "-" alone -> null
    const lim = (v, a, b) => Math.max(a, Math.min(b, v));
    App.eqImportar = (texto, nome) => { let pre = 0, achouPre = false, fora = 0; const bandas = [];
      String(texto || '').split(/\r?\n/).forEach((l) => {
        const p = l.match(/^\s*Preamp\s*:\s*([-+\d.,]+)\s*dB/i); if (p) { if (n(p[1]) != null) { pre += n(p[1]); achouPre = true; } return; }
        const m = l.match(/^\s*Filter\s*\d*\s*:\s*(ON|OFF)\s+([A-Z]+)\b(.*)$/i); if (!m || /^NONE$/i.test(m[2])) return;   // "OFF None" = empty Peace slot
        const v = (r) => { const x = m[3].match(r); return x ? n(x[1]) : null; };
        const t = TP[m[2].toUpperCase()], fc = v(/Fc\s+([-+\d.,]+)/i), g = v(/Gain\s+([-+\d.,]+)/i), q = v(/\bQ\s+([-+\d.,]+)/i);
        if (!t || fc == null || bandas.length >= MAXB) { fora++; return; }
        const pp = t === 'pb' || t === 'pa';
        bandas.push({ t, f: lim(Math.round(fc), 20, 20000), g: pp ? -15 : lim(g ?? 0, -15, 15), q: lim(q ?? (pp || t !== 'pico' ? .7 : 1), .1, 10), on: m[1].toUpperCase() === 'ON' ? 1 : 0 }); });
      if (!bandas.length) return achouPre ? 'Esse arquivo só tem o pré-amp, sem nenhum filtro para importar.' : 'Não achei filtros do Peace ou do Equalizer APO nesse arquivo.';
      let nm = String(nome || 'Importado').trim().slice(0, 24) || 'Importado'; if (PRESETS[nm]) nm = nm.slice(0, 13) + ' (importado)';
      const s = { modo: 'param', g: E.g.slice(), bandas, pre: lim(pre, -15, 15) };   // only the EQ part: the file has no tone
      E.meus[nm] = { ...copia(s), partes: ['eq'] }; Object.assign(E, s, { sel: 0, preset: nm, ultimo: nm }); redesenha?.();
      return `Importei "${nm}" com ${bandas.length} ${bandas.length > 1 ? 'bandas' : 'banda'}. Ele já está tocando e ficou salvo nos presets do Equalizador.`
        + (fora ? ` ${fora} ${fora > 1 ? 'linhas ficaram' : 'linha ficou'} de fora (tipo de filtro que o FAH não tem ou mais de ${MAXB} bandas).` : ''); };
    // global hotkey "next preset" (Janela.cs -> 'atalho' {acao:'preset'}): factory presets, then the user's, in a loop
    // a preset's own hotkey (E.teclas, Janela.cs -> 'atalho' {acao:'usar', nome})
    addEventListener('fah:atalho', (e) => { const n = e.detail?.nome; if (e.detail?.acao !== 'usar' || !(PRESETS[n] || E.meus[n])) return;
      App.eqPresets.usar(n); App.toast?.('Preset: ' + n); });
    addEventListener('fah:atalho', (e) => { if (e.detail?.acao !== 'preset') return;
      const l = [...Object.keys(PRESETS), ...Object.keys(E.meus)]; if (!l.length) return;
      const nx = l[(l.indexOf(E.preset) + 1) % l.length];
      App.eqPresets.usar(nx); App.toast?.('Preset: ' + nx); });
  }

  // ---- values: key path ("bass", "g.3", "b.1.f") + range ----
  const RG = { pre: [-15, 15, .5], g: [-15, 15, .5], bass: [-10, 10, .5], treble: [-10, 10, .5], teto: [-12, 0, .5], f: [20, 20000, 0, 1], q: [.1, 10, .05], bg: [-15, 15, .5] };
  const PADRAO = { pre: 0, g: 0, bass: 0, treble: 0, teto: 0, f: 1000, q: 1, bg: 0 };
  const tipoDe = (k) => (k.startsWith('b.') ? (k.endsWith('.g') ? 'bg' : k.split('.')[2]) : k.split('.')[0]);
  const ler = (k) => { const p = k.split('.'); if (p[0] === 'b') return E.bandas[p[1]][p[2]]; if (p[0] === 'g') return E.g[p[1]]; return E[k]; };
  // exato = typed in the value box: keep the decimals, only clamp
  const gravar = (k, v, exato) => { const [a, b, c] = RG[tipoDe(k)]; v = Math.max(a, Math.min(b, c && !exato ? Math.round(v / c) * c : v)); const p = k.split('.');
    if (p[0] === 'b') E.bandas[p[1]][p[2]] = v; else if (p[0] === 'g') E.g[p[1]] = v; else E[k] = v;
    if (p[0] === 'g' || ((k === 'bass' || k === 'treble') && PRESETS[E.preset])) E.preset = ''; mexeu(); };
  const norm = (k, v = ler(k)) => { const [a, b, , lg] = RG[tipoDe(k)]; return lg ? Math.log(v / a) / Math.log(b / a) : (v - a) / (b - a); };
  const desnorm = (k, n) => { const [a, b, , lg] = RG[tipoDe(k)]; n = Math.max(0, Math.min(1, n)); return lg ? a * Math.pow(b / a, n) : a + n * (b - a); };
  const fmt = (k, v = ler(k)) => { const t = tipoDe(k); if (t === 'f') return UI.hz(v);
    if (t === 'q') return v.toFixed(2).replace('.', ','); if (t === 'teto' && v >= 0) return 'Desligado'; return (v > 0 ? '+' : '') + UI.num(v) + ' dB'; };
  // right-click value box: real value; frequency in k from 1 kHz ("11.745k"); a bare number under 20 is read as kHz ("11.745" = 11745 Hz)
  const texto = (k, v = ler(k)) => (tipoDe(k) === 'f' && v >= 1000 ? +(v / 1000).toFixed(6) + 'k' : String(+v.toFixed(6)).replace('.', ','));
  const lerTexto = (k, t) => { let v = UI.ler(t); if (tipoDe(k) === 'f' && !/k/i.test(t) && v < 20) v *= 1000; return Math.round(v * 1e6) / 1e6; };
  const hz = (f) => (f >= 1000 ? f / 1000 + 'k' : f);

  // ---- response: same math as the engine (Modulos\Equalizador\Filtros.cs) ----
  // LP/HP/BP = parallel y = x + (G-1)H(x); peak/shelves in series; graphic = BP Q 1.5; tone = LP 90 Q .8 / HP 10k Q .6
  const TX = 48000, QG = 1.5;
  const coef = (t, f, q, db) => { f = Math.min(f, TX / 2 - 1); const w = 2 * Math.PI * f / TX, c = Math.cos(w), s = Math.sin(w), al = s / (2 * Math.max(q, 1e-3)); let b, a;
    if (t === 'pb') { b = [(1 - c) / 2, 1 - c, (1 - c) / 2]; a = [1 + al, -2 * c, 1 - al]; }
    else if (t === 'pa') { b = [(1 + c) / 2, -(1 + c), (1 + c) / 2]; a = [1 + al, -2 * c, 1 - al]; }
    else if (t === 'bp') { b = [al, 0, -al]; a = [1 + al, -2 * c, 1 - al]; }
    else { const A = Math.pow(10, db / 40), r = 2 * Math.sqrt(A) * al;
      if (t === 'pico') { b = [1 + al * A, -2 * c, 1 - al * A]; a = [1 + al / A, -2 * c, 1 - al / A]; }
      else if (t === 'grave') { b = [A * ((A + 1) - (A - 1) * c + r), 2 * A * ((A - 1) - (A + 1) * c), A * ((A + 1) - (A - 1) * c - r)]; a = [(A + 1) + (A - 1) * c + r, -2 * ((A - 1) + (A + 1) * c), (A + 1) + (A - 1) * c - r]; }
      else { b = [A * ((A + 1) + (A - 1) * c + r), -2 * A * ((A - 1) + (A + 1) * c), A * ((A + 1) + (A - 1) * c - r)]; a = [(A + 1) - (A - 1) * c + r, 2 * ((A - 1) - (A + 1) * c), (A + 1) - (A - 1) * c - r]; } }
    return [b[0] / a[0], b[1] / a[0], b[2] / a[0], a[1] / a[0], a[2] / a[0]]; };
  // complex H at f: returns [re, im]
  const Hc = (k, f) => { const w = 2 * Math.PI * f / TX, c1 = Math.cos(w), s1 = -Math.sin(w), c2 = Math.cos(2 * w), s2 = -Math.sin(2 * w);
    const nr = k[0] + k[1] * c1 + k[2] * c2, ni = k[1] * s1 + k[2] * s2, dr = 1 + k[3] * c1 + k[4] * c2, di = k[3] * s1 + k[4] * s2, d = dr * dr + di * di;
    return [(nr * dr + ni * di) / d, (ni * dr - nr * di) / d]; };
  // s = another sound (a preset in the manager): drawn as saved, without the A/B hold
  const resp = (f, tom, s = E) => { const par = [], ser = [], vivo = s === E;
    if (tom && (!vivo || ef('tone'))) { if (Math.abs(s.bass || 0) > .01) par.push([coef('pb', 90, .8, 0), Math.pow(10, s.bass / 20) - 1]); if (Math.abs(s.treble || 0) > .01) par.push([coef('pa', 10000, .6, 0), Math.pow(10, s.treble / 20) - 1]); }
    if (!vivo || ef('equ')) { if (s.modo === 'grafico') HZ.forEach((c, i) => s.g[i] && par.push([coef('bp', c, QG, 0), Math.pow(10, s.g[i] / 20) - 1]));
      else (s.bandas || []).forEach((b) => { if (!b.on || Math.abs(b.g) < .005) return;
        if (b.t === 'pb' || b.t === 'pa') par.push([coef(b.t, b.f, b.q, 0), Math.pow(10, b.g / 20) - 1]); else ser.push(coef(b.t, b.f, b.q, b.g)); }); }
    let tr = 1, ti = 0; par.forEach(([k, g]) => { const [r, i] = Hc(k, f); tr += g * r; ti += g * i; });
    let m = Math.hypot(tr, ti); ser.forEach((k) => { const [r, i] = Hc(k, f); m *= Math.hypot(r, i); });
    return 20 * Math.log10(Math.max(m, 1e-9)); };
  // drawn at the box's real pixel size (no stretch: round handles, sharp text); atualiza() reads the size
  let W = 1000, H = 230, G = null;   // G = graphic: real bar centers {x: [10], t: top, h: height} inside the curve box
  const graf = () => E.modo === 'grafico' && G, F0 = HZ[0], F9 = HZ[9], MX = 22, MY = 24;   // MX/MY: room for the points
  const fx = (f) => (graf() ? G.x[0] + Math.log(f / F0) / Math.log(F9 / F0) * (G.x[9] - G.x[0]) : MX + Math.log(f / 20) / Math.log(1000) * (W - 2 * MX));  const fy = (g) => (graf() ? G.t + (15 - g) / 30 * G.h : H / 2 - g / 15 * (H / 2 - MY));
  const ffx = (x) => (graf() ? F0 * Math.pow(F9 / F0, (x - G.x[0]) / (G.x[9] - G.x[0])) : 20 * Math.pow(1000, (x - MX) / (W - 2 * MX)));
  const ffy = (y) => (graf() ? 15 - (y - G.t) / G.h * 30 : (H / 2 - y) / (H / 2 - MY) * 15);
  let nasce = -1, nasceT = 0;   // band just created: its point pops in (also while it is being dragged)
  let morre = null;             // band being deleted {i, p}: its point shrinks away (p = 0..1)
  let pega = -1;                // band held by the mouse: shows its frequency and gain
  // curve morph: mode switch, EQU, A/B, user preset glide from the last drawn curve (morfo.q 0..1); resampled, the sample count may change
  let morfo = null, ultimoY = [];
  // graphic: smooth curve through the 10 bars
  const suave = () => monotona(G.x, E.g.map((g) => fy(ef('equ') ? g : 0)));
  const svgCurva = () => { let p = ''; const ys = [], g = graf(), n = Math.max(2, Math.round(W / (g ? 2 : 3))), s = g && suave(), de = morfo?.de;
    for (let i = 0; i <= n; i++) { const x = W * i / n; let y = g ? s(x) : fy(resp(Math.max(20, Math.min(20000, ffx(x)))));
      if (de?.length > 1) { const k = i / n * (de.length - 1), j = Math.min(de.length - 2, Math.floor(k)), v = de[j] + (de[j + 1] - de[j]) * (k - j); y = v + (y - v) * morfo.q; }
      ys.push(y); p += `${i ? 'L' : 'M'}${x.toFixed(1)} ${y.toFixed(2)}`; }
    ultimoY = ys; let alcas = ''; const grade = `<line class="zero" x1="0" x2="${W}" y1="${fy(0)}" y2="${fy(0)}"/>`;
    if (E.modo === 'param') {
      const idade = Math.round(performance.now() - nasceT); if (idade > 350) nasce = -1;
      // numbered points, 40 px target; the chosen one on top
      alcas = [...E.bandas.keys()].sort((a, z) => (a === E.sel) - (z === E.sel)).map((i) => { const b = E.bandas[i], x = fx(b.f), y = fy(b.g), k = morre?.i === i ? 1 - morre.p : 1, sel = i === E.sel;
        return `<g class="pt ${b.on ? '' : 'off'} ${b.t === 'pb' || b.t === 'pa' ? 'sem' : ''}" data-b="${i}" opacity="${(b.on ? 1 : .4) * k}"><circle class="toque" cx="${x}" cy="${y}" r="20"/><circle class="alca ${sel ? 'sel' : ''} ${i === nasce ? 'nasce' : ''}" style="animation-delay:-${i === nasce ? idade : 0}ms" cx="${x}" cy="${y}" r="${(sel ? 13 : 10) * k}"/><text class="nu" x="${x}" y="${y + 4.2}">${i + 1}</text></g>`; }).join('');
      const b = E.bandas[pega]; if (b) { const x = Math.max(80, Math.min(W - 80, fx(b.f))), y = fy(b.g) < 68 ? fy(b.g) + 24 : fy(b.g) - 52;
        alcas += `<g class="dica"><rect x="${x - 76}" y="${y}" width="152" height="28" rx="14"/><text x="${x}" y="${y + 18.5}">${fmt(`b.${pega}.f`)}  ·  ${fmt(`b.${pega}.g`)}</text></g>`; } }
    return `<svg viewBox="0 0 ${W} ${H}">${grade}<g class="resp"><path d="${p}" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/></g>${alcas}</svg>`; };

  // ---- controls ----
  // A/B (14/12 remake, user: faster and easier to understand). Sources: FabFilter Pro-Q 4 help "Undo, redo, A/B switch" (one A/B switch, the button
  // highlights the state you are on) + Sound&Vision/Sweetwater (an A/B is only fair if what you hear changes alone). Two always-visible buttons, no menu:
  // A = your sound, B = the original (all that is off 0 dB: Equalizador, Graves e agudos, AutoEQ). Nothing to compare = both greyed.
  const abNome = (k) => AB.find((a) => a[0] === k)[1];
  const abHtml = () => { const v = abVis(), b = !!App.abOff[LADO], lista = v.map((a) => a[1]).join(', ');
    const dA = v.length ? 'A · Seu som: ' + lista : (LADO === 'som' ? 'Ajuste o Equalizador, Graves e agudos ou AutoEQ para comparar' : 'Ajuste o Equalizador ou Graves e agudos para comparar');
    const dB = v.length ? 'B · Som original, sem: ' + lista : dA;
    // ONE button (user 14/12): shows the state you are on (A by default), a click goes to the other one, another click comes back
    return `<button class="abg ${v.length ? '' : 'apagado'} ${b ? 'b' : ''}" data-ab="${b ? 'a' : 'b'}" aria-label="Comparar com o som original" title="${(b ? dB : dA) + (v.length ? (b ? ' (clique para voltar ao A)' : ' (clique para ouvir o B)') : '')}">${b ? 'B' : 'A'}</button>`; };
  const fader = (k, rot, cls = '') => `<div class="fd ${cls}" data-k="${k}" title="Roda do mouse ajusta · duplo clique zera"><span class="v"></span><div class="tr"><div class="pe"></div><div class="po"></div></div><small>${rot}</small></div>`;
  const knob = (k, rot, cls = '') => `<div class="kn ${cls}" data-k="${k}" title="Arraste ou use a roda · duplo clique zera"><svg viewBox="0 0 70 70"></svg><b>${rot}</b><span class="v"></span></div>`;
  const pintaKnob = (el, cor) => { const k = el.dataset.k, [a, b] = RG[tipoDe(k)], bip = a < 0 && b >= 0;   // arc grows from 0 dB (ceiling: 0 = off = empty ring)
    el.querySelector('svg').innerHTML = knobSvg(norm(k), bip ? (0 - a) / (b - a) : 0, cor);
    el.querySelector('.v').textContent = fmt(k); };
  const pintaFader = (el) => { const k = el.dataset.k, v = ler(k), n = norm(k), pos = (1 - n) * 100, z = (1 - norm(k, 0)) * 100;
    el.querySelector('.po').style.top = pos + '%'; const pe = el.querySelector('.pe'); pe.style.top = Math.min(pos, z) + '%'; pe.style.height = Math.abs(pos - z) + '%';   // fill grows from zero
    el.querySelector('.v').textContent = (v > 0 ? '+' : '') + UI.num(v); };

  // preset button: Mic = drop-down menu; Som = opens the preset manager (eq-presets.js), same look as the AutoEQ button
  // beside it (user 03/Dec/2026); a window icon when a program switched it (no padlock for the output lock: tooltip says it, user 04/Dec)
  const ICO_P = '<svg class="ico" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round"><path d="M4 7h10M18 7h2M4 17h2M10 17h10"/><circle cx="16" cy="7" r="2"/><circle cx="8" cy="17" r="2"/></svg>';
  const ICO_A = '<svg class="ico cad" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="4.5" width="18" height="15" rx="2.5"/><path d="M3 9h18M6.5 6.8h.01M9.5 6.8h.01"/></svg>';
  // mode icons (the segment shows only these; the tooltip names them): sliders on rails = graphic, a bell with its point = parametric
  const ICO_G = '<svg class="ico" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round"><path d="M6 4v16M12 4v16M18 4v16"/><rect x="3.8" y="12" width="4.4" height="3.6" rx="1.4" fill="currentColor"/><rect x="9.8" y="6.4" width="4.4" height="3.6" rx="1.4" fill="currentColor"/><rect x="15.8" y="14.4" width="4.4" height="3.6" rx="1.4" fill="currentColor"/></svg>';
  const ICO_PA = '<svg class="ico" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M2.5 17.5h4.2C10 17.5 9.8 7 12 7s2 10.5 5.3 10.5h4.2"/><circle cx="12" cy="7" r="2.3" fill="currentColor"/></svg>';
  const porApp = () => (E.alvo || '').startsWith('app:');
  const icoFonte = () => (porApp() ? ICO_A : '');
  const aceso = () => eqLig() || !!E.alvo;   // lit = changes the sound, or a lock/program holds it (even a flat Plano; user 04/12)
  const botaoPreset = () => { const nm = esc(E.preset || 'Personalizado');
    if (!cfg.porSaida) return `<button class="preset" data-pop="1"><span class="np">${nm} </span><svg class="seta" viewBox="0 0 12 12"><path d="M2.5 4.5 6 8l3.5-3.5"/></svg><div class="pop">${popHtml()}</div></button>`;
    // Som (user 14/12): ONE "Predefinições" button at the left opens the window with every preset and AutoEQ task (eq-presets.js); the name playing follows it
    // 14/12 (user): the button no longer shows the active preset's name (it is in the tooltip and in the window)
    return `<button class="preset eqp-bt ind${aceso() ? ' on' : ''}${E.alvo ? ' trava' : ''}" data-eqp="abrir" title="${esc(dicaPreset())}">${ICO_P}<span class="eqp-r">Predefinições</span>${icoFonte()}</button>`; };
  const dicaPreset = () => `Preset: ${E.preset || 'Personalizado'}${eqLig() ? '' : ' · tudo em 0, não muda o som'}${!E.alvo ? '' : porApp() ? ` · trocado sozinho pelo ${E.programas?.[E.alvo.slice(4)]?.nome || E.alvo.slice(4)}` : ` · travado no ${curto(E.alvo)}`}${App.aq?.atual ? ` · AutoEQ: ${App.aq.atual.nome}` : ''}. Clique para presets, AutoEQ, troca automática, favoritos, atalhos e arquivos`;
  // favorites bar in the screen header (SteelSeries Sonar "Favorites bar": one click applies a starred preset); none = nothing (04/12, user)
  const favsHtml = () => { const f = (E.favs || []).filter((n) => PRESETS[n] || E.meus[n]);
    return f.length ? `<div class="eq-favs" role="toolbar" aria-label="Presets favoritos">${f.map((n) => `<button class="fav${n === E.preset ? ' on' : ''}" data-fav="${esc(n)}" title="${esc(n)}${E.teclas[n] ? ' · ' + esc(E.teclas[n]) : ''}">${esc(n)}</button>`).join('')}</div>`
      : ''; };
  App.detalhe({ id: cfg.id, montar(el) { elEq = el;
    // parametric band area lives in eq-bandas.js (App.eqParam): html + live paint get these helpers
    const HH = () => ({ E, CORES, cor, TIPOS, MAXB, fader, knob, fmt, coef, Hc, tp: (t) => TIPOS.find((x) => x[0] === t)[1] });
    // full rebuild only for structure changes (mode, new band); entry animation only on first mount
    // A/B menu follows the values: abVer repaints it when the set of items not at 0 dB changes (set after abPinta, below)
    let abSig = '', abVer = () => {}, abIr = () => {}, abSoma = '';   // abIr(true|false) = go to B (original sound) / back to A; set below, after the screen exists
    let pintaCopia = () => {};                // button "Copiar do ...": label / tooltip / disabled follow the mode (set below, after the screen exists)
    let grupo = false;                       // "Mover tudo": every graphic slider / every ON band moves together, dB only (not saved)
    let desenhado = '';                       // sound the screen shows now (set by atualiza)
    const soma = () => JSON.stringify([E.modo, E.pre, E.g, E.bandas, E.bass, E.treble, E.teto]);
    const abAssina = () => soma() + JSON.stringify(App.aq?.atual?.b ?? 0);   // what B was made from: any change of it sends the sound back to A
    const blocoBaixo = () => (E.modo === 'grafico'
      ? `<div class="faders">${fader('pre', 'Pré-amp', 'pre')}${HZ.map((f, i) => fader('g.' + i, hz(f))).join('')}</div>`
      : App.eqParam.html(HH(), fader('pre', 'Pré-amp', 'pre')));
    const corpo = (anima) => {
      const baixo = blocoBaixo();
      el.innerHTML = `<div class="pq ${cfg.autoeq ? 'com-aq' : ''}">
        <div class="painel ${anima ? 'entra' : ''}"><div class="topo">
          ${botaoPreset()}
          <div class="dir">${UI.segmento([['grafico', ICO_G, 'Gráfico: um slider por faixa'], ['param', ICO_PA, 'Paramétrico: pontos na curva, com frequência e largura']], E.modo, { campo: 'eqmodo' })}${abHtml()}<i class="tsep"></i><button class="bt acao mover ${grupo ? 'seg' : ''}" data-todos="1" title="Seleciona todos os pontos ou sliders: arrastar um move todos juntos, mantendo a curva (só muda os dB). Ctrl+A liga · Esc desliga"><svg class="ico" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M12 4v16M8 8l4-4 4 4M8 16l4 4 4-4"/></svg><span>Mover tudo</span></button><button class="bt acao copia" data-copia="1"><svg class="ico" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><rect x="9" y="9" width="11" height="11" rx="2.5"/><path d="M5 15V6.5A2.5 2.5 0 0 1 7.5 4H15"/></svg><span></span></button><i class="tsep"></i><button class="bt acao zerar" data-reset="1" title="Volta tudo a 0 dB: equalizador, graves e agudos, limite e AutoEQ"><svg class="ico" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M4 12a8 8 0 1 0 2.6-5.9L4 8.5M4 4v4.5h4.5"/></svg><span>Zerar</span></button></div></div>
          <div class="fpre"></div><canvas class="som"></canvas><div class="curva"></div><div class="esc" aria-hidden="true"></div></div>
        <div class="baixo ${anima ? 'entra' : ''}" style="animation-delay:.06s">${baixo}
          <div class="tone"><div class="par">${knob('bass', 'Graves')}${knob('treble', 'Agudos')}</div><div class="lim">${knob('teto', 'Limite')}</div></div></div>${cfg.extra ? cfg.extra(anima) : ''}</div>`;
      abSig = abVis().map((a) => a[0]).join(); atualiza(); observa();
    };
    const medida = new ResizeObserver(() => requestAnimationFrame(() => el.isConnected && atualiza()));
    // real bar centers, free of entry animations; the AutoEQ overlay follows the same scale (cv._esc) and is told when it changes
    const medir = (cv) => { W = cv.clientWidth || W; H = cv.clientHeight || H;
      const fs = el.querySelector('.faders'), tr = [...el.querySelectorAll('.fd[data-k^="g."] .tr')];
      if (fs?.offsetWidth && tr.length === 10 && tr[0].offsetHeight) { const m = fs.getBoundingClientRect(), s = fs.offsetWidth / m.width, dx = fs.offsetLeft - cv.offsetLeft, dy = fs.offsetTop - cv.offsetTop, r = tr.map((t) => t.getBoundingClientRect());
        G = { x: r.map((q) => (q.left + q.width / 2 - m.left) * s + dx), t: (r[0].top - m.top) * s + dy, h: r[0].height * s }; }
      cv._esc = { ffx, fy }; const k = [E.modo, W, H, G?.x[0], G?.x[9], G?.t, G?.h].join(); if (k !== cv._k) { cv._k = k; cv._aq && requestAnimationFrame(cv._aq); } };
    const observa = () => { medida.disconnect(); [el.querySelector('.curva'), el.querySelector('.fd[data-k="g.0"] .tr')].forEach((n) => n && medida.observe(n)); };
    // scale and frequency names live outside the chart (.esc): left gutter, and under the parametric chart
    const eixos = (cv) => { const e = el.querySelector('.esc'); if (!e) return; const x0 = cv.offsetLeft - e.offsetLeft;
      const h = [15, 0, -15].map((g) => `<span class="y" style="top:${fy(g)}px">${g > 0 ? '+15' : g < 0 ? '−15' : '0'}</span>`).join('')
        + (E.modo === 'param' ? [100, 1000, 10000].map((f) => `<span class="x" style="left:${x0 + fx(f)}px;top:${H + 4}px">${hz(f)}</span>`).join('') : '');
      if (e._h !== h) e.innerHTML = e._h = h; };
    const atualiza = () => { const cv = el.querySelector('.curva'), pb = el.querySelector('.preset .np'), pr = el.querySelector('.preset'); if (pb) pb.textContent = (E.preset || 'Personalizado') + ' '; if (pr && cfg.porSaida) { pr.title = dicaPreset(); pr.classList.toggle('on', aceso()); }
      if (App.abOff[LADO] && abAssina() !== abSoma) abIr(false);   // A/B on B and something changed (a move, a preset, AutoEQ): back to A, so the change is heard
      medir(cv); cv.innerHTML = svgCurva(); eixos(cv);
      if (E.modo === 'param') App.eqParam.pinta(el, HH());   // first: may swap parts that the loops below paint
      el.querySelectorAll('.fd').forEach(pintaFader);
      el.querySelector('.pq')?.classList.toggle('todos', grupo); el.querySelector('[data-todos]')?.classList.toggle('seg', grupo); pintaCopia();
      el.querySelectorAll('.kn').forEach((k) => pintaKnob(k, k.closest('[style*="--cor"]')?.style.getPropertyValue('--cor'))); abVer(); desenhado = soma(); pintaFavs(); };
    // favorites bar: the generic module header's slot (telas/modulo.js .cab-x), repainted only when it changes
    const cabX = cfg.porSaida ? el.closest('.t-mod')?.querySelector('.cab-x') : null; let favSig = '';
    const pintaFavs = () => { if (!cabX?.isConnected) return; const s = JSON.stringify([E.favs, E.preset, E.teclas, Object.keys(E.meus)]); if (s === favSig) return; favSig = s; cabX.innerHTML = favsHtml(); };
    if (cabX) cabX.onclick = (e) => { const b = e.target.closest('[data-fav]'); if (b) return App.eqPresets.usar(b.dataset.fav); if (e.target.closest('[data-eqp]')) App.eqpAbrir?.(); };
    // live spectrum behind the chart, the same bars as Início: blue = entering the EQ, orange on top = only what it added
    // engine 'espectro' {a, d} = dB per band, 22.2 Hz..18 kHz log. Scale -66..-6 dB; rise at once, fall 48 dB/s. Still bars are not repainted (idle CPU)
    // bars span the whole panel with one empty bar at each side: that is the 20 Hz..20 kHz axis of the parametric chart (close to it on the graphic one)
    const NB = 64, PISO = -66, FAIXA = 60, QUEDA = .8;
    const metas = [new Float32Array(NB), new Float32Array(NB)], alt = [new Float32Array(NB), new Float32Array(NB)];
    let espEm = -1e9, ult = 0, parado = false, tam = '', tinta = null, tela = null;
    const ouve = (e) => { if (!el.isConnected) return removeEventListener('fah:espectro', ouve); const d = e.detail || {}; espEm = performance.now();
      [d.a, d.d].forEach((db, l) => { for (let k = 0; k < NB; k++) metas[l][k] = Math.max(0, Math.min(1, ((db?.[k] ?? -120) - PISO) / FAIXA)); }); };
    addEventListener('fah:espectro', ouve);
    const vivoSom = (t) => { if (!el.isConnected) return removeEventListener('fah:espectro', ouve);
      setTimeout(() => requestAnimationFrame(vivoSom), el.closest('.tela.fora') ? 150 : 28);   // 25/12: a frame only when one is due (30/s)
      const c = el.querySelector('.som'), dt = t - ult; if (dt < 32 || document.hidden || !c?.clientWidth || el.closest('.tela.fora')) return; ult = t;
      if (c !== tela) { tela = c; tam = ''; }   // rebuilt screen = new blank canvas: size and paint it again, also while still
      const passo = Math.min(100, dt), mudo = t - espEm > 200, cai = QUEDA * passo / 1000; let vivas = false;
      alt.forEach((x, l) => { for (let k = 0; k < NB; k++) { const m = mudo ? 0 : metas[l][k]; x[k] = m > x[k] ? x[k] + (m - x[k]) * .7 : Math.max(m, x[k] - cai); if (x[k] > 0) vivas = true; } });
      // bar height stays inside the rails' range (+15 .. -15 of the chart)
      const w = c.clientWidth, h = c.clientHeight, d = devicePixelRatio, base = fy(-15), A = base - fy(15), novo = [w, h, d, base, A].join(), q = w / (NB + 2);
      if (!vivas && parado && novo === tam) return; parado = !vivas;
      if (novo !== tam) { tam = novo; c.width = Math.round(w * d); c.height = Math.round(h * d);
        const s = getComputedStyle(c), v = (n) => s.getPropertyValue(n).trim(); tinta = { a: v('--mic'), d: v('--som'), ponto: v('--fg3'), na: +v('--sp'), nd: +v('--sp-mais') }; }
      const x = c.getContext('2d'); x.setTransform(d, 0, 0, d, 0, 0); x.clearRect(0, 0, w, h);
      const caixa = (cor, a, l, y, lw, lh) => { x.fillStyle = cor; x.globalAlpha = a; x.fillRect(l, y, lw, lh); };
      const vao = Math.min(5, q * .32), lw = q - vao;
      for (let k = 0; k < NB; k++) { const l = (k + 1) * q + vao / 2;
        if (!vivas) { x.fillStyle = tinta.ponto; x.globalAlpha = .55; x.beginPath(); x.arc(l + lw / 2, base - 2, 2, 0, 7); x.fill(); continue; }
        const a = Math.max(.02, alt[0][k]), mais = alt[1][k] - a;
        caixa(tinta.a, tinta.na, l, base - a * A, lw, a * A);
        if (mais > .02) caixa(tinta.d, tinta.nd, l, base - (a + mais) * A, lw, mais * A); }
      x.globalAlpha = 1; };
    requestAnimationFrame(vivoSom); corpo(true); cfg.liga && cfg.liga(el);
    // ---- transitions (29/10, "animate everything in the place"): values glide, the curve morphs, the lower part slides in
    const ease = (p) => 1 - Math.pow(1 - p, 3);
    let anim = 0, fimAnim = null;
    pare = () => { cancelAnimationFrame(anim); anim = 0; fimAnim = null; };
    const acabar = () => { if (fimAnim) fimAnim(); };   // user grabs a control mid-glide: jump to the end first
    // alvo: {pre, bass, treble, g: [10], bg: [gain per band]}
    const deslizar = (alvo, T = 280) => { acabar(); const de = { pre: E.pre, bass: E.bass, treble: E.treble, g: E.g.slice(), bg: E.bandas.map((b) => b.g) }, t0 = performance.now();
      const pos = (q) => { const L = (a, b) => (q >= 1 ? b : a + (b - a) * q);
        ['pre', 'bass', 'treble'].forEach((k) => { if (k in alvo) E[k] = L(de[k], alvo[k]); });
        if (alvo.g) E.g = alvo.g.map((v, i) => L(de.g[i] ?? 0, v));
        if (alvo.bg) E.bandas.forEach((b, i) => { if (i in alvo.bg) b.g = L(de.bg[i], alvo.bg[i]); }); };
      fimAnim = () => { cancelAnimationFrame(anim); anim = 0; fimAnim = null; pos(1); if (el.isConnected) atualiza(); };
      const passo = (t) => { if (!el.isConnected) return fimAnim?.(); const p = Math.min(1, (t - t0) / T); if (p >= 1) return fimAnim();
        pos(ease(p)); atualiza(); anim = requestAnimationFrame(passo); };
      anim = requestAnimationFrame(passo); };
    let animM = 0;
    const morfar = (T = 240) => { cancelAnimationFrame(animM); morfo = { de: ultimoY.slice(), q: 0 }; const t0 = performance.now();
      const passo = (t) => { if (!el.isConnected || !morfo) { morfo = null; return; } const p = Math.min(1, (t - t0) / T); morfo.q = ease(p);
        if (p >= 1) { morfo = null; return atualiza(); } atualiza(); animM = requestAnimationFrame(passo); };
      animM = requestAnimationFrame(passo); };
    // mode / user preset: swap only the faders-or-bands block (top, curve and Tone stay), new block slides in, curve morphs
    const trocarBaixo = () => { acabar(); const velho = el.querySelector('.baixo > .faders'); if (!velho) return corpo();
      morfar();
      velho.insertAdjacentHTML('afterend', blocoBaixo());
      const novo = velho.nextElementSibling; velho.remove(); novo.classList.add('entra-modo');
      novo.addEventListener('animationend', () => novo.classList.remove('entra-modo'), { once: true });
      el.querySelectorAll('.topo .c-segmento button').forEach((b) => b.classList.toggle('on', b.dataset.v === E.modo));
      rotulo(); atualiza(); observa(); };
    App.eqParam.liga(el);
    // outside change (output swap, link / unlink, import, engine message): refresh in place. A full rebuild would make the
    // legend, the correction line, the spectrum and the buttons blink
    redesenha = () => { if (!el.isConnected || ar) return;
      const bloco = el.querySelector('.baixo > .faders'); if (!bloco) return corpo();
      const pb = el.querySelector('.topo .eqp-bt');   // program icon and tooltip, in place (the name follows in atualiza)
      if (pb) { pb.classList.toggle('trava', !!E.alvo); pb.title = dicaPreset(); const cd = pb.querySelector('.cad');
        if (!!cd !== porApp()) { cd?.remove(); pb.insertAdjacentHTML('beforeend', icoFonte()); } }
      const p = el.querySelector('.pop'), ph = popHtml(); if (p && p._h !== ph) p.innerHTML = p._h = ph;
      if (soma() !== desenhado) {             // another sound: same screen, the curve glides to it
        if (!!bloco.querySelector('.vb') !== (E.modo === 'param')) trocarBaixo();
        else { morfar(); if (E.modo === 'param') { bloco.outerHTML = blocoBaixo(); observa(); } } }
      atualiza(); if (cfg.autoeq) App.aq?.atualizar(el); };
    const rotulo = () => { const np = el.querySelector('.preset .np'); if (np) np.textContent = (E.preset || 'Personalizado') + ' '; menu(false); };   // Som: the button has no name any more
    // preset n on the mounted screen, only the parts it holds: both graphic = faders/knobs glide; else the block swaps and the curve morphs
    const aplicar = (n) => { const [s, p] = tocar(n), alvo = {}; E.preset = n; E.ultimo = n;
      if (p.includes('lim')) E.teto = s.teto;
      if (p.includes('aq')) { E.autoeq = copia(s.autoeq); App.aq?.atualizar(el); el.querySelector('.pq')?.dispatchEvent(new Event('aq:mudou', { bubbles: true })); }
      if (p.includes('tom')) Object.assign(alvo, { bass: s.bass, treble: s.treble });
      if (p.includes('eq') && s.modo) { if ('pre' in s) alvo.pre = s.pre;
        if (s.modo === 'grafico' && E.modo === 'grafico') { if (s.bandas) E.bandas = copia(s.bandas); alvo.g = s.g.slice(); }
        else { acabar(); Object.assign(E, { modo: s.modo, g: s.g.slice(), sel: 0 }, s.bandas ? { bandas: copia(s.bandas) } : {}, alvo); return trocarBaixo(); } }
      rotulo(); deslizar(alvo); };
    if (cfg.porSaida) naTela = (n) => { if (!el.isConnected) { naTela = null; return App.eqPresets.usar(n); } aplicar(n); };
    // preset menu: closes on any click outside it, Esc, the window losing focus; arrows + Enter pick; current preset in bold
    const menu = (on) => { const p = el.querySelector('.pop'); if (!p) return; p.classList.toggle('on', on);
      p.querySelectorAll('[data-preset],[data-salvar]').forEach((d) => { d.classList.toggle('atual', !!d.dataset.preset && d.dataset.preset === E.preset); d.classList.remove('foco'); }); };
    // "Salvar como preset…": name field takes the button's place; Enter saves (same name = overwrite), Esc/click away cancels
    const salvar = () => { menu(false); const b = el.querySelector('.preset'); b.style.display = 'none';
      b.insertAdjacentHTML('afterend', '<input class="nome-preset" maxlength="24" placeholder="Nome do preset" spellcheck="false" autocomplete="off">');
      const c = b.nextElementSibling; let feito = false; c.focus();
      const fim = (ok) => { if (feito) return; const n = c.value.trim();
        if (ok && (!n || PRESETS[n])) { c.classList.add('erro'); c.title = n ? 'Esse nome já é de um preset de fábrica' : 'Digite um nome'; return; }
        feito = true; document.removeEventListener('pointerdown', fora, true); if (ok) { E.meus[n] = { modo: E.modo, g: E.g.slice(), bandas: E.bandas.map((x) => ({ ...x })), pre: E.pre, bass: E.bass, treble: E.treble }; E.preset = n; el.querySelector('.pop').innerHTML = popHtml(); }
        c.remove(); b.style.display = ''; rotulo(); if (ok !== null) b.focus(); };
      c.addEventListener('keydown', (e) => { e.stopPropagation(); if (e.key === 'Enter' || e.key === 'Escape') { e.preventDefault(); fim(e.key === 'Enter'); } });
      c.addEventListener('input', () => c.classList.remove('erro'));
      const fora = (e) => e.target !== c && fim(null); document.addEventListener('pointerdown', fora, true);
      c.addEventListener('blur', () => fim(null)); };
    const aberto = () => el.isConnected && el.querySelector('.pop.on');
    document.addEventListener('pointerdown', (e) => { if (aberto() && !e.target.closest('.preset')) menu(false); }, true);
    addEventListener('blur', () => aberto() && menu(false));
    addEventListener('keydown', (e) => { const p = aberto(); if (!p || App.bancadaAberta?.()) return;
      if (e.key === 'Escape') { e.preventDefault(); e.stopImmediatePropagation(); return menu(false); }
      const l = [...p.querySelectorAll('[data-preset],[data-salvar]')], i = l.findIndex((d) => d.classList.contains('foco'));
      if (e.key === 'ArrowDown' || e.key === 'ArrowUp') { e.preventDefault(); const n = e.key === 'ArrowDown' ? (i + 1) % l.length : (i < 1 ? l.length : i) - 1; l.forEach((d, k) => d.classList.toggle('foco', k === n)); }
      if (e.key === 'Enter' && i >= 0) { e.preventDefault(); e.stopImmediatePropagation(); l[i].click(); } }, true);

    // drag: faders (vertical position), knobs (vertical delta), curve handles (x = freq, y = gain)
    let ar = null, ocupado = false;   // ocupado: this click only closes an open menu or field (window capture = before they close)
    // "Mover tudo": one dB offset for the whole selection (graphic: the 10 sliders; parametric: bands that are ON), so the curve keeps its shape.
    // The offset is limited ONCE for the group (so the extreme one stops at ±15 dB and the others stay in place relative to it), then added to
    // every start value: clamping each one alone would squash the shape (GoJS forum "squish"; Telerik: limit the group's bounds)
    // Low-pass / high-pass bands stay out of the group: their "gain" is the depth of the cut (-15 = full cut), not a level, and one sitting at -15
    // (every imported Peace/APO pass filter is) would block the whole group from going down.
    const naGrupo = (b) => !!b?.on && b.t !== 'pb' && b.t !== 'pa';
    const alvos = () => (E.modo === 'grafico' ? E.g.map((_, i) => ['g', i]) : E.bandas.map((b, i) => (naGrupo(b) ? ['b', i] : null)).filter(Boolean));
    const vg = ([t, i]) => (t === 'g' ? E.g[i] : E.bandas[i].g);
    const doGrupo = (k) => { const m = /^(?:g\.(\d+)|b\.(\d+)\.g)$/.exec(k || ''); return !!m && (m[1] !== undefined ? E.modo === 'grafico' : naGrupo(E.bandas[+m[2]]) && E.modo === 'param'); };
    const moverGrupo = (base, d, exato) => { const [a, b, passo] = RG.g, al = alvos(); if (!al.length || al.length !== base.length) return false;
      if (!exato) d = Math.round(d / passo) * passo;
      d = Math.max(a - Math.min(...base), Math.min(b - Math.max(...base), d));
      al.forEach((x, k) => { const v = Math.round((base[k] + d) * 1e6) / 1e6; if (x[0] === 'g') E.g[x[1]] = v; else E.bandas[x[1]].g = v; });
      if (E.modo === 'grafico') E.preset = ''; mexeu(); return true; };
    // "Copiar do ...": rebuilds this mode's EQ from the other mode's, same sound as close as the mode allows (the pre-amp, tone and limit are shared).
    // Graphic = 10 fixed frequencies, ±15 dB, 0.5 dB steps; parametric = free bands (max MAXB). Both ways: the 10 gains are fitted (a few passes of
    // "correct the error at each frequency", clamped to ±15) so that the response of the new EQ matches the old one at the 10 frequencies; the
    // parametric side keeps only the bands that are not 0 dB. Ctrl+Z (desfazer.js) brings the old one back.
    const origem = () => (E.modo === 'grafico' ? E.bandas.some((b) => b.on && Math.abs(b.g) >= .005) : E.g.some((v) => v));
    const copiaEq = () => { if (!origem()) return;
      const grade = Array.from({ length: 48 }, (_, i) => 25 * Math.pow(18000 / 25, i / 47));   // log-spaced points where the two curves are compared
      const alvo = grade.map((f) => resp(f, false, E.modo === 'grafico' ? { modo: 'param', bandas: E.bandas } : { modo: 'grafico', g: E.g }));
      const monta = (g) => (E.modo === 'grafico' ? { modo: 'grafico', g } : { modo: 'param', bandas: g.map((v, i) => ({ t: 'pico', f: HZ[i], g: v, q: QG, on: 1 })) });
      const erro = (g) => { const s = monta(g); return grade.reduce((a, f, j) => a + (alvo[j] - resp(f, false, s)) ** 2, 0); };
      // coordinate descent: each gain tries ±step (4, 2, 1, .5 dB) and keeps the move when the squared difference of the curves gets smaller
      const r = HZ.map(() => 0); let e = erro(r);
      for (const passo of [4, 2, 1, .5]) for (let n = 0; n < 40; n++) { let mexeu1 = false;
        HZ.forEach((_, i) => { for (const d of [passo, -passo]) { const v = r[i] + d; if (Math.abs(v) > 15) continue; r[i] = v; const x = erro(r); if (x < e - 1e-9) { e = x; mexeu1 = true; break; } r[i] = v - d; } });
        if (!mexeu1) break; }
      if (E.modo === 'grafico') { E.g = r; E.preset = ''; }
      else { E.bandas = HZ.map((f, i) => ({ t: 'pico', f, g: r[i], q: QG, on: 1 })).filter((b) => b.g); E.sel = 0; mexeu(); }
      App.toast?.(E.modo === 'grafico' ? 'EQ copiada do Paramétrico' : 'EQ copiada do Gráfico'); corpo(); };
    pintaCopia = () => { const b = el.querySelector('[data-copia]'); if (!b) return; const de = E.modo === 'grafico' ? 'Paramétrico' : 'Gráfico', vazio = !origem();
      b.querySelector('span').textContent = 'Copiar do ' + de; b.disabled = vazio;
      b.title = vazio ? `O ${de} está sem ajustes para copiar` : `Refaz esta EQ igual à do ${de}, no que este modo permite (${E.modo === 'grafico' ? '10 faixas fixas, até ±15 dB' : 'pontos nas mesmas 10 frequências, sem os que ficam em 0 dB'}). Ctrl+Z desfaz`; };
    const valPonteiro = (e) => { if (ar.fonte === 'kn') return (ar.y0 - e.clientY) / 180 * (RG.g[1] - RG.g[0]);
      if (ar.fonte === 'fd') { const r = ar.el.querySelector('.tr').getBoundingClientRect(); return desnorm(ar.el.dataset.k, 1 - (e.clientY - r.top) / r.height); }
      const r = el.querySelector('.curva').getBoundingClientRect(); return ffy((e.clientY - r.top) / r.height * H); };
    addEventListener('pointerdown', () => { ocupado = !!document.querySelector('.c-editar,.nome-preset,.tela:not(.fora) .pop.on,.tela:not(.fora) .tpop.on'); }, true);
    el.addEventListener('pointerdown', (e) => { if (e.target.closest('[data-c]')) return;
      const z = e.target.closest('.fd,.kn'); if (e.button === 1 && z) { e.preventDefault(); if (grupo && doGrupo(z.dataset.k)) return; acabar(); gravar(z.dataset.k, PADRAO[tipoDe(z.dataset.k)]); return atualiza(); }   // wheel click = reset
      const p = e.button === 1 && e.target.closest('.pt');   // wheel click on a point: only its gain back to 0
      if (p) { e.preventDefault(); const i = +p.dataset.b; if (E.modo !== 'param' || morre || ocupado || ar || !E.bandas[i] || (grupo && naGrupo(E.bandas[i]))) return; acabar(); gravar(`b.${i}.g`, 0); return atualiza(); }
      if (e.button !== 0) return;
      const a = e.target.closest('.pt'), cv = e.target.closest('.curva'), f = e.target.closest('.fd'), k = e.target.closest('.kn');
      // parametric: empty place = new point already held; a point = chosen, and it moves only after 3 px
      if (cv && (morre || ocupado || E.modo !== 'param')) return;
      const px = cv?.getBoundingClientRect(), X = px && (e.clientX - px.left) / px.width * W, Y = px && (e.clientY - px.top) / px.height * H;
      if (a && grupo && naGrupo(E.bandas[+a.dataset.b])) { acabar(); E.sel = +a.dataset.b; ar = { tipo: 'grupo', fonte: 'pt', i: E.sel, x0: e.clientX, y0: e.clientY, base: alvos().map(vg) }; ar.v0 = valPonteiro(e); }
      else if (f && grupo && doGrupo(f.dataset.k)) { acabar(); ar = { tipo: 'grupo', fonte: 'fd', el: f, base: alvos().map(vg) }; ar.v0 = valPonteiro(e); f.classList.add('ar'); }
      else if (a) { acabar(); E.sel = +a.dataset.b; const b = E.bandas[E.sel]; ar = { tipo: 'alca', i: E.sel, x0: e.clientX, y0: e.clientY, dx: fx(b.f) - X, dy: fy(b.g) - Y }; }
      else if (cv) { if (E.bandas.length >= MAXB) return; acabar();
        E.bandas.push({ t: 'pico', f: 1000, g: 0, q: 1, on: 1 }); const i = E.sel = E.bandas.length - 1; gravar(`b.${i}.f`, ffx(X)); gravar(`b.${i}.g`, ffy(Y));
        ar = { tipo: 'alca', i, x0: e.clientX, y0: e.clientY, dx: 0, dy: 0 }; novaBanda(); }
      else if (f) { ar = { tipo: 'fd', el: f }; f.classList.add('ar'); }
      else if (k && grupo && doGrupo(k.dataset.k)) ar = { tipo: 'grupo', fonte: 'kn', el: k, y0: e.clientY, v0: 0, base: alvos().map(vg) };   // band gain knob: same 180 px = full range as a single knob
      else if (k) ar = { tipo: 'kn', el: k, y: e.clientY, n: norm(k.dataset.k) };
      if (ar) { e.preventDefault(); if (ar.tipo !== 'kn') el.querySelector('.pq').classList.add('mexendo'); mover(e); } });   // curve at full strength while dragged
    const mover = (e) => { if (!ar || !el.isConnected) return; acabar();
      if (ar.tipo === 'grupo') { if (ar.fonte === 'pt' && !ar.foi) { if (Math.hypot(e.clientX - ar.x0, e.clientY - ar.y0) < 3) return; ar.foi = true; pega = ar.i; }
        const d = valPonteiro(e) - ar.v0; if (!ar.mexeu && !Math.round(d / RG.g[2])) return; ar.mexeu = true; if (!moverGrupo(ar.base, d)) { ar = null; pega = -1; return; } }
      if (ar.tipo === 'fd') { const r = ar.el.querySelector('.tr').getBoundingClientRect(); gravar(ar.el.dataset.k, desnorm(ar.el.dataset.k, 1 - (e.clientY - r.top) / r.height)); }
      if (ar.tipo === 'kn') gravar(ar.el.dataset.k, desnorm(ar.el.dataset.k, ar.n + (ar.y - e.clientY) / 180));
      if (ar.tipo === 'alca') { if (E.modo !== 'param' || !E.bandas[ar.i]) { ar = null; pega = -1; return; }
        if (!ar.foi && Math.hypot(e.clientX - ar.x0, e.clientY - ar.y0) >= 3) { ar.foi = true; pega = ar.i; }
        if (ar.foi) { const r = el.querySelector('.curva').getBoundingClientRect(); gravar(`b.${ar.i}.f`, ffx((e.clientX - r.left) / r.width * W + ar.dx)); gravar(`b.${ar.i}.g`, ffy((e.clientY - r.top) / r.height * H + ar.dy)); } }
      atualiza(); if (ar.tipo === 'fd' && ar.el.dataset.k.startsWith('g.')) { const np = el.querySelector('.preset .np'); if (np) np.textContent = 'Personalizado '; } };
    addEventListener('pointermove', mover);
    addEventListener('pointerup', () => { if (!ar) return; ar.el?.classList.remove('ar'); el.querySelector('.pq')?.classList.remove('mexendo'); const p = pega >= 0; ar = null; pega = -1; if (p && el.isConnected) atualiza(); });
    el.addEventListener('contextmenu', (e) => { const c = e.target.closest('.fd,.kn'); if (!c) return; e.preventDefault(); const k = c.dataset.k;
      UI.editar(c, { texto: texto(k), ler: (t) => lerTexto(k, t), aplicar: (v) => {
        if (grupo && doGrupo(k)) moverGrupo(alvos().map(vg), v - ler(k), true);   // typed value: the whole group shifts by the difference
        else gravar(k, v, true); atualiza(); } }); });
    el.addEventListener('wheel', (e) => { const c = e.target.closest('.fd,.kn'); if (!c) return; e.preventDefault(); const k = c.dataset.k;
      if (grupo && doGrupo(k)) { moverGrupo(alvos().map(vg), (e.deltaY < 0 ? 1 : -1) * RG.g[2]); return atualiza(); }
      gravar(k, tipoDe(k) === 'f' ? ler(k) * (e.deltaY < 0 ? 1.06 : 1 / 1.06) : ler(k) + (e.deltaY < 0 ? 1 : -1) * (RG[tipoDe(k)][2] || .1)); atualiza(); }, { passive: false });
    el.addEventListener('dblclick', (e) => { const c = e.target.closest('.fd,.kn');
      if (!c || (grupo && doGrupo(c.dataset.k))) return;
      gravar(c.dataset.k, PADRAO[tipoDe(c.dataset.k)]); atualiza(); });

    el.addEventListener('click', (e) => { const t = e.target;
      if (t.closest('[data-salvar]')) { e.stopPropagation(); return salvar(); }
      if (t.closest('[data-eqp]')) return App.eqpAbrir?.();
      if (t.closest('[data-todos]')) { grupo = !grupo; return atualiza(); }
      if (t.closest('[data-copia]')) return copiaEq();
      const pr = t.closest('[data-preset]'); if (pr) { e.stopPropagation(); const n = pr.dataset.preset;
        if (t.closest('[data-apaga]')) { delete E.meus[n]; if (E.preset === n) E.preset = ''; el.querySelector('.pop').innerHTML = popHtml(); menu(true); return atualiza(); }
        return aplicar(n); }
      if (t.closest('[data-pop]')) return menu(!el.querySelector('.pop.on'));
      // Zerar = everything at 0 (04/12, user: AutoEQ and Limite too), so the whole screen counts as off
      if (t.closest('[data-reset]')) { mexeu(); E.preset = E.modo === 'grafico' ? 'Plano' : E.preset; E.teto = 0; rotulo();
        if (E.autoeq) { E.autoeq = null; App.aq?.atualizar(el); el.querySelector('.pq')?.dispatchEvent(new Event('aq:mudou', { bubbles: true })); }
        return deslizar(E.modo === 'grafico' ? { g: PRESETS.Plano.slice(), pre: 0, bass: 0, treble: 0 } : { bg: E.bandas.map(() => 0), pre: 0, bass: 0, treble: 0 }); }
      const ts = t.closest('[data-tset]'); if (ts) { const [i, tt] = ts.dataset.tset.split(':'); E.bandas[i].t = tt; E.sel = +i; mexeu(); return atualiza(); }
      const dl = t.closest('[data-del]'); if (dl) return excluir(+dl.dataset.del);
      const cd = t.closest('[data-card]'); if (cd && E.sel !== +cd.dataset.card) { E.sel = +cd.dataset.card; atualiza(); } });
    // new band (last one, selected): grows in place, no full rebuild (scroll stays, row follows the new tab)
    const novaBanda = () => { const b = E.bandas[E.sel]; fixaCores(b); const usadas = new Set(E.bandas.filter((x) => x !== b).map((x) => x.c));
      b.c = [...CORES.keys()].find((k) => !usadas.has(k)) ?? E.sel % CORES.length; nasce = E.sel; nasceT = performance.now(); if (!App.eqParam.novo(el, HH())) return corpo(); atualiza(); };
    // delete band (29/10, no rebuild): its gain glides to 0 (curve and sound flatten together, handle shrinks), its tab
    // folds up while the others slide in, the panel fades out; then the next band's panel fades in (or "Nenhuma banda")
    const excluir = (i) => { if (morre || ar || !E.bandas[i]) return; fixaCores(); const b = E.bandas[i], g0 = b.g, T = 260, t0 = performance.now();
      if (!App.eqParam.remover(el, i, T)) { E.bandas.splice(i, 1); mexeu(); E.sel = Math.max(0, Math.min(E.sel > i ? E.sel - 1 : E.sel, E.bandas.length - 1)); return corpo(); }
      morre = { i, p: 0 };
      const passo = (agora) => { if (!el.isConnected) { morre = null; return; }
        const p = Math.min(1, (agora - t0) / T), q = 1 - Math.pow(1 - p, 3); morre.p = q; b.g = g0 * (1 - q); atualiza();
        if (p < 1) return requestAnimationFrame(passo);
        morre = null; E.bandas.splice(i, 1); mexeu(); E.sel = Math.max(0, Math.min(E.sel > i ? E.sel - 1 : E.sel, E.bandas.length - 1));
        App.eqParam.removido(el, HH(), i); atualiza(); };
      requestAnimationFrame(passo); };
    // Ctrl+A = Mover tudo on, Esc = off (only on the visible screen, not while typing or with a menu/field open)
    addEventListener('keydown', (e) => { const ctrlA = (e.ctrlKey || e.metaKey) && !e.shiftKey && !e.altKey && e.key.toLowerCase() === 'a';
      if ((!ctrlA && !(e.key === 'Escape' && grupo)) || !el.isConnected || !el.closest('.tela:not(.fora)') || e.target.closest?.('input,textarea')) return;
      if (document.querySelector('.c-editar,.nome-preset,.tela:not(.fora) .pop.on,.tela:not(.fora) .tpop.on')) return;
      e.preventDefault(); if (ctrlA ? grupo : !grupo) return; if (!ctrlA) e.stopImmediatePropagation(); grupo = ctrlA; atualiza(); }, true);
    addEventListener('keydown', (e) => { if (e.key !== 'Delete' || !el.isConnected || E.modo !== 'param' || !E.bandas.length || e.target.closest?.('input,textarea')) return;
      if (!el.closest('.tela:not(.fora)')) return; e.preventDefault(); excluir(E.sel); });
    // A/B (remake 14/12): a press on A or B. B sends the engine the ids that are off 0 dB; it bypasses them without saving anything and the curve follows (E untouched).
    // Back to A by itself when anything that B was made from changes (atualiza / aq:mudou: otherwise a move would not be heard) and when the screen goes away
    let abVigia = 0;
    const abCurva = () => { morfar(150); el.querySelector('.curva')?._aq?.(); };
    const abPinta = () => { const g = el.querySelector('.abg'); if (!g) return; abSig = abVis().map((a) => a[0]).join(); g.outerHTML = abHtml(); };
    abIr = (b) => { if (b === !!App.abOff[LADO]) return;
      if (b) { const off = abVis().map((a) => a[0]); if (!off.length) return; App.abOff[LADO] = off; abSoma = abAssina();
        abVigia = setInterval(() => { if (!el.isConnected || el.closest('.tela.fora')) abIr(false); }, 100); }
      else { App.abOff[LADO] = null; clearInterval(abVigia); }
      App.motor.enviar({ tipo: 'ab', lado: LADO, off: b ? App.abOff[LADO] : [] });
      if (el.isConnected) { abPinta(); abCurva(); } };
    abVer = () => { const s = abVis().map((a) => a[0]).join(); if (s !== abSig) abPinta(); };
    el.addEventListener('aq:mudou', () => { if (App.abOff[LADO] && abAssina() !== abSoma) abIr(false); abPinta(); });
    el.addEventListener('pointerdown', (e) => { const b = e.target.closest('[data-ab]'); if (b && !e.button) abIr(b.dataset.ab === 'b'); });
    el.addEventListener('click', (e) => { const b = e.target.closest('[data-ab]'); if (b && !e.detail) abIr(b.dataset.ab === 'b'); });   // keyboard (Enter/Space)
    el.addEventListener('c:mudou', (e) => { const { tipo, valor, dados } = e.detail;
      if (tipo === 'segmento' && dados.campo === 'eqmodo' && valor !== E.modo) { E.modo = valor; trocarBaixo(); }
      if (tipo === 'switch' && dados.banda !== undefined) { E.bandas[dados.banda].on = valor; mexeu(); el.querySelectorAll(`[data-card="${dados.banda}"]`).forEach((c) => c.classList.toggle('off', !valor)); atualiza(); } });
  } });
  };
  App.criaEq({ id: 'eq', chave: 'eq2', presets: PRESETS_SOM, padrao: 'Jogo', autoeq: 'AutoEQ do seu fone…', porSaida: true });
})();
