// AutoEQ on the Som Equalizer: sheet (list + detail), chosen 27/Oct/2026; 03/Dec/2026: vertical list + preview drawn like the equalizer. Styles in modulos/autoeq.css.
// Applied correction lives in App.estado.eq2.autoeq = {nome, tipo, fonte, eq, forca, pre, b, on} -> engine (Modulos\Equalizador\Modulo.cs);
// null = none. b is already scaled by forca (the engine knows nothing about strength). Last used names: App.estado.eq2.aqRecentes.
// eq = 'grafica' | 'param' (absent in old states = param). Both are AutoEq's published filters, as Poweramp lists them apart (user, 03/Dec);
// last kind chosen: saved state key "aqmodo". Either one is a separate layer under the user's own EQ.
// UX sources: previously used headphones within reach and a way to remove (pittvandewitt.github.io/Wavelet/Features; FineTune guide/autoeq.md);
// strength control (Wavelet's "AutoEq strength", cited in community.roonlabs.com/t/convolution-strength-adjustment/217847);
// all the information for the decision inside the dialog (nngroup.com/articles/modal-nonmodal-dialog).
(() => {
  document.head.insertAdjacentHTML('beforeend', '<link rel="stylesheet" href="modulos/autoeq.css">');
  const AQ = (App.aq = {});
  const E = () => App.estado.eq2 || {};
  Object.defineProperty(AQ, 'atual', { get: () => E().autoeq || null, set: (v) => { if (App.estado.eq2) App.estado.eq2.autoeq = v; } });
  const esc = (t) => String(t).replace(/[&<>"]/g, (c) => `&#${c.charCodeAt(0)};`);

  // ---- data: [name, "Source type", preamp, parametric bands, 10 graphic gains] -> grouped by headphone, best source first ----
  const GR = [31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000];   // FixedBandEQ filters (peaking, Q 1.41)
  const bandas = (f, eq) => (eq === 'grafica' ? f.g.map((g, i) => ['pico', GR[i], 1.41, g]) : f.b);
  const nomeEq = (eq) => (eq === 'grafica' ? 'gráfica' : 'paramétrica');
  AQ.norm = (t) => t.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();
  const PRIOR = ['oratory1990', 'crinacle', 'rtings', 'innerfidelity', 'super review', 'hypethesonics'];
  const peso = (o) => { const i = PRIOR.findIndex((p) => AQ.norm(o).startsWith(p)); return i < 0 ? 99 : i; };
  AQ.tipo = (m) => (/in-ear/i.test(m) ? 'in' : /earbud/i.test(m) ? 'bud' : 'over');
  AQ.TIPO = { over: 'Headphone', in: 'In-ear', bud: 'Earbud' };
  AQ.origem = (m) => m.replace(/\s+(over-ear|in-ear|earbud)$/i, '').replace(/^Oratory1990/, 'oratory1990');
  let IDX = null;
  const indice = () => IDX || (IDX = (() => { const g = new Map();
    for (const [n, m, , b, gr] of App.AUTOEQ || []) { if (!g.has(n)) g.set(n, { nome: n, k: AQ.norm(n), fontes: [] }); g.get(n).fontes.push({ origem: AQ.origem(m), tipo: AQ.tipo(m), b, g: gr }); }
    for (const h of g.values()) { h.fontes.sort((a, b) => peso(a.origem) - peso(b.origem)); h.tipo = h.fontes[0].tipo; }
    return [...g.values()]; })());
  AQ.achar = (nome) => indice().find((h) => h.nome === nome);
  AQ.buscar = (t, max = 80) => { const q = AQ.norm(t).trim(), p = q.split(/\s+/).filter(Boolean); if (!p.length) return [];
    return indice().filter((h) => p.every((x) => h.k.includes(x))).sort((a, b) => (b.k.startsWith(q) - a.k.startsWith(q)) || a.k.length - b.k.length || a.k.localeCompare(b.k)).slice(0, max); };
  AQ.realce = (nome, t) => { let h = esc(nome); const p = AQ.norm(t || '').split(/\s+/).filter(Boolean); if (!p.length) return h;
    const k = AQ.norm(nome), marca = new Array(nome.length).fill(0); p.forEach((x) => { const i = k.indexOf(x); if (i >= 0) marca.fill(1, i, i + x.length); });
    return [...nome].map((c, i) => (marca[i] && !marca[i - 1] ? '<b>' : '') + c + (marca[i] && !marca[i + 1] ? '</b>' : '')).join(''); };
  // headphone connected now: Windows default output name vs data (all model words, brand optional; longest match wins)
  AQ.detectado = () => { const d = (App.estado.dispositivos?.som || []).find((x) => x.p && x.f); if (!d) return null; const n = ' ' + AQ.norm(d.n).replace(/[()\-_,]/g, ' ') + ' ';
    let m = null; for (const h of indice()) { const w = h.k.replace(/[()\-_,]/g, ' ').split(/\s+/).filter(Boolean), mod = w.slice(1);
      if (mod.length && mod.every((x) => n.includes(' ' + x + ' ')) && (!m || h.k.length > m.k.length)) m = h; } return m; };

  // ---- response of the correction (same biquads as the engine) ----
  const TX = 48000;
  const coef = (t, f, q, db) => { const w = 2 * Math.PI * f / TX, c = Math.cos(w), sn = Math.sin(w), al = sn / (2 * q), A = Math.pow(10, db / 40), r = 2 * Math.sqrt(A) * al; let b, a;
    if (t === 'pico') { b = [1 + al * A, -2 * c, 1 - al * A]; a = [1 + al / A, -2 * c, 1 - al / A]; }
    else if (t === 'grave') { b = [A * ((A + 1) - (A - 1) * c + r), 2 * A * ((A - 1) - (A + 1) * c), A * ((A + 1) - (A - 1) * c - r)]; a = [(A + 1) + (A - 1) * c + r, -2 * ((A - 1) + (A + 1) * c), (A + 1) + (A - 1) * c - r]; }
    else { b = [A * ((A + 1) + (A - 1) * c + r), -2 * A * ((A - 1) + (A + 1) * c), A * ((A + 1) + (A - 1) * c - r)]; a = [(A + 1) - (A - 1) * c + r, 2 * ((A - 1) - (A + 1) * c), (A + 1) - (A - 1) * c - r]; }
    return [b[0] / a[0], b[1] / a[0], b[2] / a[0], a[1] / a[0], a[2] / a[0]]; };
  AQ.db = (bs, f) => { const w = 2 * Math.PI * f / TX; let m = 0;
    for (const [t, fr, q, g] of bs) { if (t === 'pa' || t === 'pb') continue; const k = coef(t, fr, q, g);
      const nr = k[0] + k[1] * Math.cos(w) + k[2] * Math.cos(2 * w), ni = -k[1] * Math.sin(w) - k[2] * Math.sin(2 * w), dr = 1 + k[3] * Math.cos(w) + k[4] * Math.cos(2 * w), di = -k[3] * Math.sin(w) - k[4] * Math.sin(2 * w);
      m += 10 * Math.log10((nr * nr + ni * ni) / (dr * dr + di * di)); } return m; };
  AQ.pre = (bs) => { let m = 0; for (let i = 0; i <= 60; i++) m = Math.max(m, AQ.db(bs, 20 * Math.pow(1000, i / 60))); return -Math.round(m * 10) / 10; };
  // strength: every filter gain scaled; 100 = the measured correction, 0 = none
  AQ.escala = (bs, p) => (p >= 100 ? bs : bs.map(([t, f, q, g]) => [t, f, q, Math.round(g * p) / 100]));
  AQ.num = (v, u = ' dB') => (v > 0 ? '+' : v < 0 ? '−' : '') + String(Math.abs(v)).replace('.', ',') + u;
  AQ.path = (bs, W, H, escala = 15, mg = 18, e) => { let p = ''; for (let x = 0; x <= W; x += 3) { const y = e ? e.fy(AQ.db(bs, Math.max(20, Math.min(20000, e.ffx(x))))) : H / 2 - AQ.db(bs, 20 * Math.pow(1000, x / W)) / escala * (H / 2 - mg); p += (p ? 'L' : 'M') + x + ' ' + y.toFixed(1); } return p; };
  // ---- icons (one stroke, like base/componentes.js) ----
  const IC = { busca: '<circle cx="11" cy="11" r="6.5"/><path d="m16 16 4.5 4.5"/>', x: '<path d="M7 7l10 10M17 7 7 17"/>',
    over: '<path d="M4 15v-3a8 8 0 0 1 16 0v3"/><rect x="3" y="14" width="4.5" height="6.5" rx="2"/><rect x="16.5" y="14" width="4.5" height="6.5" rx="2"/>',
    in: '<path d="M8 5C5 5 3.5 6.8 3.5 9.5S5 14 8 14z"/><path d="M8 9.5h3"/><rect x="11" y="4" width="8.5" height="11" rx="4.2"/><path d="M15.2 15v6"/>', bud: '<path d="M9.5 3.5a5 5 0 0 1 5 5V20a1.5 1.5 0 0 1-3 0v-7.5h-2a4.5 4.5 0 0 1 0-9z"/>',
    estrela: '<path d="M12 3.4l2.7 5.6 6.1.9-4.4 4.3 1 6.1L12 17.4l-5.4 2.9 1-6.1-4.4-4.3 6.1-.9z"/>',
    ok: '<path d="m5 12.5 4.5 4.5L19 7.5"/>', bt: '<path d="m7 7 10 10-5 5V2l5 5L7 17"/>', antes: '<circle cx="12" cy="12" r="8.5"/><path d="M12 7.5V12l3 2"/>',
    todos: '<rect x="4" y="4" width="6.5" height="6.5" rx="1.8"/><rect x="13.5" y="4" width="6.5" height="6.5" rx="1.8"/><rect x="4" y="13.5" width="6.5" height="6.5" rx="1.8"/><rect x="13.5" y="13.5" width="6.5" height="6.5" rx="1.8"/>' };
  AQ.ico = (n) => `<svg class="ico" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">${IC[n]}</svg>`;
  AQ.campo = (ph, valor = '') => `<label class="aq-busca">${AQ.ico('busca')}<input placeholder="${ph}" value="${esc(valor)}" spellcheck="false" autocomplete="off"><button class="aq-limpa" tabindex="-1" title="Limpar">${AQ.ico('x')}</button></label>`;

  // ---- Equalizer (Som) screen hooks: only the screen whose EQ was built with autoeq (.pq.com-aq) ----
  AQ.tela = () => [...document.querySelectorAll('.tela.t-mod:not(.fora)')].find((t) => t.querySelector('.pq.com-aq'));
  // same headphone icon lit or grey, whatever the type of the chosen one: it only changes colour (user 04/Dec)
  const pilula = () => { const a = AQ.atual; return a ? `<button class="aq-pil ind ${a.on ? 'on' : ''}" data-aq="abrir" title="AutoEQ: ${esc(a.nome)} (${esc(a.fonte)}), EQ ${nomeEq(a.eq)}, intensidade ${a.forca ?? 100} %. Clique para trocar ou remover">${AQ.ico('over')}<span>${esc(a.nome)}</span>${a.forca < 100 ? `<em>${a.forca} %</em>` : ''}</button>`
    : `<button class="aq-bt ind" data-aq="abrir" title="Sem AutoEQ agora.Correção medida em laboratório para o seu fone">${AQ.ico('over')}<span>AutoEQ</span></button>`; };
  const pintaPil = (s) => { const h = pilula(); if (s && s._h !== h) s.innerHTML = s._h = h; };
  const repor = () => { const t = AQ.tela(); pintaPil(t?.querySelector('.aq-topo')); t?.querySelector('.pq')?.dispatchEvent(new Event('aq:mudou', { bubbles: true })); };
  // the EQ screen refreshed in place (another output's sound): pill and correction line follow
  AQ.atualizar = (el) => { pintaPil(el.querySelector('.aq-topo')); desenhar(); };
  // 14/12 (user): no AutoEQ pill on the top bar any more; it lives in the "Predefinições" window (eq-presets.js, AutoEQ section).
  // A rebuilt EQ body still gets its correction line and legend once.
  const pôr = () => { const t = AQ.tela(), pq = t && t.querySelector('.pq.com-aq'); if (!pq || pq._aqPos) return; pq._aqPos = 1; desenhar(); };
  // overlay on the big curve: applied correction (dashed) + its name written beside it (14/12: the always-on top-bar legend is gone; NN/g "Clutter-Free": labels next to the data, drop what is redundant; your own curve needs no label). Survives curve redraws.
  const desenhar = () => { const t = AQ.tela(), cv = t && t.querySelector('.pq .curva'); if (!cv) return;
    cv._aq = desenhar; if (!cv._obs) { cv._obs = new ResizeObserver(() => requestAnimationFrame(desenhar)); cv._obs.observe(cv); }
    let ov = cv.parentNode.querySelector('.aq-ov'); if (!ov) { ov = document.createElement('div'); ov.className = 'aq-ov'; cv.parentNode.append(ov); }
    const a = AQ.atual && AQ.atual.on ? AQ.atual : null;
    Object.assign(ov.style, { left: cv.offsetLeft + 'px', top: cv.offsetTop + 'px', width: cv.offsetWidth + 'px', height: cv.offsetHeight + 'px' });
    const W = cv.offsetWidth, H = cv.offsetHeight;
    const h = a && !App.abOff?.som?.includes('autoeq') ? `<svg viewBox="0 0 ${W} ${H}"><path class="aq-fixo" d="${AQ.path(a.b, W, H, 15, 18, cv._esc)}"/></svg><div class="aq-nome"><i></i>Correção do fone</div>` : '';
    if (ov._h !== h) ov.innerHTML = ov._h = h; };   // rewriting the same line would fade it in again (blink)
  addEventListener('resize', desenhar);
  AQ.aplicar = (h, f, forca = 100, eq = 'param') => { const b = AQ.escala(bandas(f, eq), forca);
    AQ.atual = forca > 0 ? { nome: h.nome, tipo: h.tipo, fonte: f.origem, eq, forca, pre: AQ.pre(b), b, on: true } : null; repor(); desenhar(); };
  AQ.aviso = (txt) => { let a = document.querySelector('.aq-aviso'); if (!a) { a = document.createElement('div'); a.className = 'aq-aviso'; document.getElementById('app').append(a); }
    a.innerHTML = `${AQ.ico('ok')}<span>${esc(txt)}</span>`; a.classList.remove('on'); void a.offsetWidth; a.classList.add('on'); clearTimeout(a._t); a._t = setTimeout(() => a.classList.remove('on'), 3200); };

  // ---- sheet (list on the left, chosen headphone on the right) ----
  // search text stays until the user erases it or clicks the × (user, 03/Dec): saved state key "aqbusca"
  // antes = what was applied when the sheet opened; nomeSel = headphone whose source/strength are on the right
  let aberta = null, dentro = null, filtro = 'todos', itens = [], sel = -1, fonte = 0, forca = 100, det = null, antes = null, abertura = null, nomeSel = null, vt = 0, modo = 'param', removido = false;
  const lista = () => aberta.querySelector('.a-lista'), campo = () => aberta.querySelector('input');
  // little curve of the recommended measurement, drawn once per headphone
  const mini = (h) => h._mini || (h._mini = (() => { let p = ''; for (let i = 0; i <= 36; i++) p += (i ? 'L' : 'M') + (i * 74 / 36).toFixed(1) + ' ' + Math.max(1, Math.min(29, 15 - AQ.db(h.fontes[0].b, 20 * Math.pow(1000, i / 36)) * 1.5)).toFixed(1);
    return `<svg class="a-mini" viewBox="0 0 74 30"><path d="M0 15H74"/><path d="${p}"/></svg>`; })());
  // what tells variants of one model apart, "(ANC off)", goes to the second line: at the end of the name it would be cut off
  // favourites (star in each row + star button in the search box) and the last 5 searches: saved inside eq2 with aqRecentes
  const favs = () => E().aqFavoritos || [], ehFav = (n) => favs().includes(n);
  const estrela = (n) => `<button class="a-fav${ehFav(n) ? ' on' : ''}" data-fav="${esc(n)}" tabindex="-1" aria-pressed="${ehFav(n)}" aria-label="Favorito" title="${ehFav(n) ? 'Tirar dos favoritos' : 'Marcar como favorito'}">${AQ.ico('estrela')}</button>`;
  const linha = (h, t) => { const [, nome, qual] = h.nome.match(/^(.+?)\s*\(([^()]*)\)$/) || [0, h.nome];
    return `<div title="${esc(h.nome)}"><span class="n">${AQ.realce(nome, t)}</span>
    <small>${h === det ? `${AQ.ico('bt')}Conectado agora · ` : ''}${qual ? `<span class="q">${AQ.realce(qual, t)}</span>` : AQ.TIPO[h.tipo]} ·${h.fontes.length} ${h.fontes.length > 1 ? 'medições' : 'medição'}</small></div>${estrela(h.nome)}${mini(h)}`; };

  // vertical list (user, 03/Dec: idea A) of the whole base; only the rows in view exist and they are kept while on screen
  // (never rewritten on a click, so a double click always lands on the same row)
  let ALT = 56, VIS = 8, PT = 70; const linhas = new Map();   // PT = the strip at the top of the list that the floating search bar covers
  const medir = () => { ALT = matchMedia('(max-height:520px)').matches ? 44 : 56; PT = parseFloat(getComputedStyle(lista()).paddingTop) || 0; VIS = Math.max(1, Math.floor((lista().clientHeight - PT) / ALT)); };
  const pintarLista = () => { const L = lista(), d = L.querySelector('.a-linhas'); if (!d) return; const t = campo().value.trim();
    const a = Math.max(0, Math.floor(L.scrollTop / ALT) - 4), z = Math.min(itens.length, Math.ceil((L.scrollTop + L.clientHeight) / ALT) + 4);
    for (const [i, e] of linhas) if (i < a || i >= z) { e.remove(); linhas.delete(i); }
    for (let i = a; i < z; i++) { if (linhas.has(i)) continue; const e = document.createElement('div'); e.className = 'a-it'; e.setAttribute('role', 'option'); e.dataset.i = i;
      e.style.cssText = `top:${i * ALT}px;height:${ALT - 4}px`; e.innerHTML = linha(itens[i], t); d.append(e); linhas.set(i, e); }
    linhas.forEach((e, i) => { e.classList.toggle('sel', i === sel); e.setAttribute('aria-selected', i === sel); e.classList.toggle('ap', !!antes && itens[i]?.nome === antes.nome); }); };   // .ap = the one applied when the sheet opened (glows)
  const ver = (i) => { const L = lista(), y = i * ALT; if (y < L.scrollTop) L.scrollTop = y; else if (PT + y + ALT > L.scrollTop + L.clientHeight) L.scrollTop = PT + y + ALT - L.clientHeight; };
  let ordem = null; const todos = () => ordem || (ordem = [...indice()].sort((a, b) => a.k.localeCompare(b.k)));
  // topo (filter click, user 29/Oct): always back to the first row, with or without a search
  // fixo: shortcut headphone outside the search, shown first so the typed text does not have to be erased
  const montarLista = (topo, fixo) => { App.estado.aqbusca = campo().value; const t = campo().value.trim(); aberta.querySelector('.aq-busca').classList.toggle('tem', !!campo().value);
    const ok = (h) => filtro === 'todos' || h.tipo === filtro;
    itens = (t ? AQ.buscar(t, Infinity) : todos()).filter(ok); sel = -1; linhas.clear();
    const n = itens.length; if (fixo && !itens.includes(fixo)) itens = [fixo, ...itens];
    conta = n; pintaTipo();
    if (!itens.length) { lista().innerHTML = `<div class="aq-nada">${AQ.ico('busca')}<b>${t ? `Nenhum fone com “${esc(t)}”` : 'Nenhum fone deste tipo'}</b><small>${t ? 'Tente só o modelo, sem a marca (ex.: “HD 600”, “Buds2”). ' : ''}${filtro !== 'todos' ? 'Ou volte o filtro para Todos.' : ''}</small></div>`; return escolher(-1); }
    medir();
    lista().innerHTML = `<div class="a-linhas${topo === true ? ' novo' : ''}" style="height:${itens.length * ALT}px"></div>`;
    const atual = AQ.atual ? itens.findIndex((h) => h.nome === AQ.atual.nome) : -1, d = Math.max(0, topo === true ? 0 : atual >= 0 ? atual : t ? 0 : itens.indexOf(det));
    lista().scrollTop = Math.max(0, (d - 2) * ALT); escolher(d); };

  const escolher = (i) => { sel = i; const h = itens[i];
    if (h && h.nome !== nomeSel) { nomeSel = h.nome; const a = antes && antes.nome === h.nome ? antes : null;
      fonte = a ? Math.max(0, h.fontes.findIndex((f) => f.origem === a.fonte)) : 0; forca = a ? a.forca ?? 100 : 100;
      modo = a ? a.eq || 'param' : App.estado.aqmodo || 'param'; menu(false); }
    pintarLista(); detalhe(); };
  const andar = (n) => { if (!itens.length) return; const i = Math.max(0, Math.min(itens.length - 1, sel + n)); ver(i); escolher(i); };
  // measurement drop-down
  const menu = (v) => { const m = aberta?.querySelector('.a-med'); if (!m) return; m.classList.toggle('ab', v); m.querySelector('.a-sel').setAttribute('aria-expanded', v);
    if (v) m.querySelector('.a-fontes .on')?.scrollIntoView({ block: 'nearest' }); };
  const menuAberto = () => !!aberta?.querySelector('.a-med.ab');

  // headphone type = ONE icon button inside the search box (click = next type, right click = unfold all types from the chosen one);
  // history = another icon button: the last 3 applied (and the one connected now). Both pop-ups are absolute inside .a-top, over the list
  const TIPOS = [['todos', 'Todos os tipos'], ['over', 'Headphone'], ['in', 'In-ear'], ['bud', 'Earbud']];
  let conta = 0;
  const pintaTipo = () => { const b = aberta?.querySelector('.a-tipo'); if (!b) return; const nome = TIPOS.find(([v]) => v === filtro)[1];
    b.innerHTML = AQ.ico(filtro); b.classList.toggle('fraco', filtro === 'todos');
    b.title = `Tipo de fone: ${nome} (${conta} ${conta === 1 ? 'fone' : 'fones'}). Clique para trocar · botão direito para escolher`; b.setAttribute('aria-label', b.title); };
  const fechaPop = () => { if (!aberta) return; aberta.querySelector('.a-pop')?.remove(); aberta.querySelectorAll('.a-top [aria-expanded]').forEach((x) => x.setAttribute('aria-expanded', 'false')); };
  const popAberto = () => !!aberta?.querySelector('.a-pop');
  const abrePop = (bt, html) => { const top = aberta.querySelector('.a-top'), r = top.getBoundingClientRect(), b = bt.getBoundingClientRect();
    fechaPop(); top.insertAdjacentHTML('beforeend', `<div class="a-pop" role="listbox">${html}</div>`);
    const p = top.lastElementChild; p.style.right = r.right - b.right + 'px'; p.style.top = b.bottom - r.top + 8 + 'px';   bt.setAttribute('aria-expanded', 'true'); };
  // type menu: icons only, in a row, unfolding sideways from the chosen one (it stays on the button; the others open to the left/right by their order)
  const menuTipo = () => { const i = TIPOS.findIndex(([v]) => v === filtro), bt = aberta.querySelector('.a-tipo'), top = aberta.querySelector('.a-top'), r = top.getBoundingClientRect(), b = bt.getBoundingClientRect();
    fechaPop(); top.insertAdjacentHTML('beforeend', `<div class="a-pop linha" role="listbox" aria-label="Tipo de fone">${TIPOS.map(([v, n]) => `<button role="option" data-pt="${v}" title="${n}" aria-label="${n}" class="${v === filtro ? 'on' : ''}" aria-selected="${v === filtro}">${AQ.ico(v)}</button>`).join('')}</div>`);
    const p = top.lastElementChild, n = TIPOS.length, passo = 32;   // 30px button + 2px gap; 4px = padding + border
    p.style.left = b.left - r.left + (b.width - 30) / 2 - 4 - i * passo + 'px'; p.style.top = b.top - r.top + (b.height - 30) / 2 - 4 + 'px';
    p.style.setProperty('--e', 4 + i * passo + 'px'); p.style.setProperty('--d', 4 + (n - 1 - i) * passo + 'px');   // clip start = the chosen button, grows to both sides
    bt.setAttribute('aria-expanded', 'true'); };
  const menuHist = () => { const rec = (E().aqRecentes || []).map(AQ.achar).filter(Boolean).slice(0, 3), bt = (h, ic, tt) => `<button role="option" data-ph="${esc(h.nome)}" title="${tt}: ${esc(h.nome)}">${AQ.ico(ic)}<span>${esc(h.nome)}</span></button>`;
    abrePop(aberta.querySelector('.a-hist'), (det ? `<h6>Conectado agora</h6>${bt(det, det.tipo, 'Conectado agora')}` : '') + (rec.length ? `<h6>Aplicados por último</h6>${rec.map((h) => bt(h, h.tipo, 'Usado antes')).join('')}` : '<div class="a-vz">Nenhum fone aplicado ainda</div>')); };
  const pintaFav = () => { const b = aberta?.querySelector('.a-favs'); if (!b) return; b.hidden = !favs().length; if (b.hidden && b.getAttribute('aria-expanded') === 'true') fechaPop(); };
  // wide pop-up = as wide as the search box, just under it (favourites and recent searches)
  const abreLargo = (html, bt) => { const top = aberta.querySelector('.a-top'), r = top.getBoundingClientRect(), b = aberta.querySelector('.aq-busca').getBoundingClientRect(); fechaPop();
    top.insertAdjacentHTML('beforeend', `<div class="a-pop a-pbusca" role="listbox">${html}</div>`);
    const p = top.lastElementChild; p.style.left = b.left - r.left + 'px'; p.style.width = b.width + 'px'; p.style.top = b.bottom - r.top + 6 + 'px'; bt?.setAttribute('aria-expanded', 'true'); };
  const menuFav = () => { const l = favs().map(AQ.achar).filter(Boolean);
    abreLargo(`<h6>Favoritos</h6><div class="a-rolar">${l.map((h) => `<button role="option" data-ph="${esc(h.nome)}" title="${esc(h.nome)}">${AQ.ico(h.tipo)}<span>${esc(h.nome)}</span></button>`).join('')}</div>`, aberta.querySelector('.a-favs')); };
  const alternaFav = (n, bt) => { const e = App.estado.eq2; if (!e) return; const l = favs().filter((x) => x !== n); e.aqFavoritos = ehFav(n) ? l : [n, ...l];
    const on = ehFav(n); bt.classList.toggle('on', on); bt.setAttribute('aria-pressed', on); bt.title = on ? 'Tirar dos favoritos' : 'Marcar como favorito'; pintaFav(); if (popAberto() && aberta.querySelector('.a-favs[aria-expanded=true]')) menuFav(); };
  const buscas = () => E().aqBuscas || [];
  const gravaBusca = () => { const e = App.estado.eq2, t = campo().value.trim(); if (!e || t.length < 2) return; e.aqBuscas = [t, ...buscas().filter((x) => x.toLowerCase() !== t.toLowerCase())].slice(0, 5); };
  const menuBusca = () => { const l = buscas(); if (!l.length) return fechaPop();
    abreLargo(`<h6>Pesquisas recentes</h6>${l.map((x) => `<button role="option" data-pb="${esc(x)}" title="${esc(x)}">${AQ.ico('antes')}<span>${esc(x)}</span></button>`).join('')}`); };
  const proximoTipo = () => { filtro = TIPOS[(TIPOS.findIndex(([v]) => v === filtro) + 1) % TIPOS.length][0]; pintaTipo(); montarLista(true); };
  const irPara = (nome) => { const h = AQ.achar(nome); if (!h) return; filtro = 'todos'; montarLista(false, h);
    const i = itens.indexOf(h); lista().scrollTop = Math.max(0, (i - 2) * ALT); escolher(i); };

  // preview = the FAH equalizer itself, read-only (user, 03/Dec): graphic = sliders + curve; parametric = numbered points + strip of the
  // chosen one. Same classes (.pq …) and drawing helpers (App.eqDesenho, EQP) as the Equalizer screen. ±15 dB, ±20 when a filter goes further
  const HZ = ['31', '62', '125', '250', '500', '1k', '2k', '4k', '8k', '16k'];
  const TIPO_F = { pico: 'Pico', grave: 'Prat. grave', agudo: 'Prat. aguda', pb: 'Passa-baixa', pa: 'Passa-alta' };
  let ponto = 0, pontoDe = '';   // parametric point shown in the strip (back to the first on another correction)
  const entre = (v, a, b) => Math.max(a, Math.min(b, v));
  const db = (v) => { const r = Math.round(v * 10) / 10 || 0; return (r > 0 ? '+' : '') + UI.num(r); };
  const fd = (rot, cls = '') => `<div class="fd ${cls}"><span class="v"></span><div class="tr"><div class="pe"></div><div class="po"></div></div><small>${rot}</small></div>`;
  const pintaFd = (f, v, lim) => { const pos = (lim - entre(v, -lim, lim)) / (2 * lim) * 100, pe = f.querySelector('.pe');
    f.querySelector('.po').style.top = pos + '%'; pe.style.top = Math.min(pos, 50) + '%'; pe.style.height = Math.abs(pos - 50) + '%'; f.querySelector('.v').textContent = db(v); };
  const tira = (i) => `<div class="insp troca" data-card="${i}">
    <div class="tps">${Object.keys(EQP.ICO).map((t) => `<button tabindex="-1" data-t="${t}" title="${TIPO_F[t]}">${EQP.icone(t)}</button>`).join('')}</div>
    <span class="tipo"><svg class="ico-f" viewBox="0 0 24 16"><path data-ti/></svg></span>
    ${[['g', 'Ganho'], ['f', 'Frequência'], ['q', 'Largura']].map(([k, n]) => `<div class="kn" data-p="${k}"><svg viewBox="0 0 70 70"></svg><b>${n}</b><span class="v"></span></div>`).join('')}</div>`;
  const pintaTira = (slot, [t, f, q, g]) => { if (slot._i !== ponto) { slot._i = ponto; slot.innerHTML = tira(ponto); }
    slot.querySelectorAll('[data-t]').forEach((b) => b.classList.toggle('on', b.dataset.t === t));
    const tipo = slot.querySelector('.tipo'); tipo.title = TIPO_F[t]; tipo.querySelector('path').setAttribute('d', EQP.ICO[t]);
    for (const [k, n, z, txt] of [['g', (g + 15) / 30, .5, db(g) + ' dB'], ['f', Math.log(f / 20) / Math.log(1000), 0, UI.hz(f)], ['q', (q - .1) / 9.9, 0, q.toFixed(2).replace('.', ',')]]) {
      const kn = slot.querySelector(`[data-p="${k}"]`); kn.querySelector('svg').innerHTML = App.eqDesenho.knobSvg(entre(n, 0, 1), z); kn.querySelector('.v').textContent = txt; } };
  const previa = () => { const el = aberta?.querySelector('.a-eq'), h = itens[sel]; if (!el || !h) return;
    const g = modo === 'grafica', base = bandas(h.fontes[fonte], modo), bs = AQ.escala(base, forca), n = bs.length;
    const lim = base.some((b) => Math.abs(b[3]) > 15) ? 20 : 15, chave = modo + n, novo = el._k !== chave;
    if (novo) { const trocou = el._k && el._g !== g; el._k = chave; el._g = g;
      el.classList.toggle('grafica', g);
      el.innerHTML = `<div class="a-pre">${fd('Pré-amp', 'pre')}</div><div class="a-eqc${trocou ? ' entra-modo' : ''}"><div class="a-area"><div class="a-fundo"></div>
        <div class="curva"><svg><line class="zero"/><g class="resp"><path fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/></g>${g ? '' : bs.map((b, i) => `<g class="pt" data-b="${i}"><circle class="toque" r="20"/><circle class="alca" r="10"/><text class="nu" y="4.2">${i + 1}</text></g>`).join('')}</svg></div>
        <div class="esc" aria-hidden="true"></div>${g ? `<div class="faders">${HZ.map((f) => fd(f)).join('')}</div>` : ''}</div>${g ? '' : '<div class="vb"><div data-slot></div></div>'}</div>`; }
    const cv = el.querySelector('.curva'), svg = cv.firstElementChild, W = cv.clientWidth, H = cv.clientHeight; if (!W || !H) { el._k = null; return; }
    const faders = [...el.querySelectorAll('.faders>.fd')];
    el.classList.toggle('estreito', g && faders[0].offsetWidth < 44);
    // geometry: graphic follows the real slider rails; parametric = 20 Hz..20 kHz with room for the points (as in equalizador.js)
    const MX = 22, MY = 24, fx = (f) => MX + Math.log(f / 20) / Math.log(1000) * (W - 2 * MX);
    const tr = g && faders[0].querySelector('.tr'), fy = (v) => (g ? tr.offsetTop + (lim - v) / (2 * lim) * tr.offsetHeight : H / 2 - v / lim * (H / 2 - MY));
    const linha = (zero) => { let y;
      if (g) y = App.eqDesenho.monotona(faders.map((f) => f.offsetLeft + f.offsetWidth / 2), bs.map((b) => fy(zero ? 0 : b[3])));
      else y = (x) => (zero ? fy(0) : entre(fy(AQ.db(bs, entre(20 * Math.pow(1000, (x - MX) / (W - 2 * MX)), 20, 20000))), 2, H - 2));
      const q = Math.max(2, Math.round(W / (g ? 2 : 3))); let p = ''; for (let i = 0; i <= q; i++) { const x = W * i / q; p += `${i ? 'L' : 'M'}${x.toFixed(1)} ${y(x).toFixed(2)}`; }
      svg.querySelector('.resp path').style.d = `path("${p}")`; };
    svg.setAttribute('viewBox', `0 0 ${W} ${H}`);
    const z = svg.querySelector('.zero'); for (const [a, v] of [['x1', 0], ['x2', W], ['y1', fy(0)], ['y2', fy(0)]]) z.setAttribute(a, v);
    const e = el.querySelector('.esc'), eixo = [lim, 0, -lim].map((v) => `<span class="y" style="top:${fy(v)}px">${v > 0 ? '+' + v : v < 0 ? '−' + -v : '0'}</span>`).join('')
      + (g ? '' : [100, 1000, 10000].map((f) => `<span class="x" style="left:${cv.offsetLeft + fx(f)}px;top:${H + 4}px">${f >= 1000 ? f / 1000 + 'k' : f}</span>`).join(''));
    if (e._h !== eixo) e.innerHTML = e._h = eixo;
    const pontos = [...svg.querySelectorAll('.pt')], pos = (i, v) => (pontos[i].style.transform = `translate(${fx(bs[i][1])}px,${fy(v)}px)`);
    if (novo) { linha(true); pontos.forEach((p, i) => pos(+p.dataset.b, 0)); faders.forEach((f) => pintaFd(f, 0, lim)); pintaFd(el.querySelector('.a-pre .fd'), 0, lim); el.getBoundingClientRect(); }   // born at 0 dB, then glides
    linha(false); pintaFd(el.querySelector('.a-pre .fd'), AQ.pre(bs), lim);
    if (g) return faders.forEach((f, i) => pintaFd(f, bs[i][3], lim));
    ponto = Math.min(ponto, n - 1);
    for (const p of pontos) { const i = +p.dataset.b, c = p.querySelector('.alca'); p.style.transform = `translate(${fx(bs[i][1])}px,${fy(bs[i][3])}px)`;
      c.classList.toggle('sel', i === ponto); c.setAttribute('r', i === ponto ? 13 : 10); if (i === ponto && p.nextElementSibling) svg.append(p); }   // chosen one on top
    pintaTira(el.querySelector('[data-slot]'), bs[ponto]); };
  let ro = null;

  // strength knob: same drawing as the Graves/Agudos knobs of the Equalizer
  const botao = (el) => { const A = 2.36, a = -A + forca / 100 * 2 * A, pt = (x) => `${35 + 31 * Math.sin(x)} ${35 - 31 * Math.cos(x)}`, arco = (z) => `M${pt(-A)}A31 31 0 ${z + A > Math.PI ? 1 : 0} 1 ${pt(z)}`;
    el.querySelector('svg').innerHTML = `<path class="tr" d="${arco(A)}"/>${forca ? `<path class="va" d="${arco(a)}"/>` : ''}<circle cx="35" cy="35" r="24.5"/><rect x="33.2" y="14.5" width="3.6" height="8.5" rx="1.8" transform="rotate(${a * 57.3} 35 35)"/>`;
    el.querySelector('output').textContent = forca + ' %'; el.setAttribute('aria-valuenow', forca); };
  const forcar = (v) => { v = Math.max(0, Math.min(100, Math.round(v))); if (v !== forca) { forca = v; detalhe(); } };
  const detalhe = () => { const dir = aberta.querySelector('.a-dir'), h = itens[sel]; removido = false; pintaRod();
    if (!h) { ro.disconnect(); dir.innerHTML = `<div class="aq-nada">${AQ.ico('over')}<b>Escolha um fone na lista</b><small>A correção dele aparece aqui antes de você usar.</small></div>`; return; }
    const f = h.fontes[fonte], varias = h.fontes.length > 1, nomeF = (i) => (varias && !i ? '★ ' : '') + h.fontes[i].origem;
    if (!dir.querySelector('.a-cab')) { dir.innerHTML = `<div class="a-cab"><div class="a-quem"><div class="a-nome"><h3></h3><span class="a-uso">Em uso</span></div><p></p>
        <div class="a-opc">${UI.segmento([['grafica', 'Gráfica'], ['param', 'Paramétrica']], modo, { campo: 'aqmodo' })}<div class="a-med"><button class="a-sel" aria-haspopup="listbox" aria-expanded="false" title="Quem mediu o fone"><span>Medição</span><b></b><svg viewBox="0 0 12 12"><path d="M2.5 4.5 6 8l3.5-3.5"/></svg></button><div class="a-fontes" role="listbox"></div></div></div></div>
      <div class="a-forca" role="slider" aria-label="Intensidade" aria-valuemin="0" aria-valuemax="100" title="Quanto da correção entra no som. Arraste ou use a roda · duplo clique volta a 100 %"><svg viewBox="0 0 70 70"></svg><output></output><span>Intensidade</span></div></div>
      <div class="pq a-eq"></div>
      <p class="a-nota"></p>`;
      ro.disconnect(); ro.observe(dir.querySelector('.a-eq')); }
    dir.querySelector('h3').textContent = h.nome; dir.querySelector('h3').title = h.nome;
    dir.querySelector('.a-cab p').textContent = AQ.TIPO[h.tipo] + (varias ? ` · ${h.fontes.length} medições · ★ é a recomendada` : ' · medição única');
    dir.querySelector('.a-uso').hidden = !(antes && antes.nome === h.nome && (antes.eq || 'param') === modo);
    dir.querySelectorAll('.a-opc .c-segmento button').forEach((b) => b.classList.toggle('on', b.dataset.v === modo));
    dir.querySelector('.a-sel b').textContent = nomeF(fonte); dir.querySelector('.a-sel').disabled = !varias;
    const fs = dir.querySelector('.a-fontes'), html = h.fontes.map((x, i) => `<button role="option" class="${i === fonte ? 'on' : ''}" data-f="${i}">${esc(nomeF(i))}</button>`).join('');
    if (fs._h !== html) fs.innerHTML = fs._h = html;
    const pre = AQ.pre(AQ.escala(bandas(f, modo), forca));
    botao(dir.querySelector('.a-forca'));
    dir.querySelector('.a-nota').textContent = !forca ? 'Sem correção: o fone toca como ele é.' : (modo === 'grafica' ? 'As 10 bandas da EQ gráfica. ' : 'Os filtros da EQ paramétrica: clique num ponto para ver os valores. ') + (pre < 0 ? 'O pré-amp baixa o volume para não distorcer. ' : '') + 'O seu equalizador continua valendo por cima.';
    const de = h.nome + '|' + f.origem + '|' + modo; if (de !== pontoDe) { pontoDe = de; ponto = 0; }
    previa(); provar(); };   // preview last: the texts above decide how tall it is

  // "Aplicar ao selecionar" (user, 27/Oct): while on, the chosen row is heard right away (short debounce);
  // closing without "Aplicar esta EQ" puts back what was applied before the sheet opened
  const vivo = () => !!App.estado.aqVivo;
  const provar = () => { clearTimeout(vt); if (!vivo() || !aberta) return; const h = itens[sel]; if (!h) return; const f = h.fontes[fonte], p = forca, m = modo;
    vt = setTimeout(() => { if (aberta && vivo()) { AQ.aplicar(h, f, p, m); pintaRod(); } }, 120); };
  const devolver = () => { clearTimeout(vt); AQ.atual = antes ? { ...antes } : null; repor(); desenhar(); };

  // embedded (inside the Predefinições window): closing hands back to that window: 'usou' = applied or removed (it shows the
  // section again, fresh), 'fechar' = Cancel / Esc (it closes the whole window). AQ.soltar = the window leaves the section itself.
  const fechar = (ficar) => { if (!aberta) return; if (ficar !== true) devolver(); document.querySelector('.c-editar')?._fim(false); ro.disconnect();
    if (dentro) { const fim = dentro.fim; dentro = null; aberta = null; return fim?.(ficar === true ? 'usou' : 'fechar'); }
    const v = aberta; aberta = null; v.classList.add('sai'); setTimeout(() => v.remove(), 200); AQ.tela()?.querySelector('.aq-bt')?.classList.remove('ab'); };
  // "Remover EQ" is only a step like the others: it takes the correction off right now (you hear it), the sheet stays open;
  // "Aplicar sem EQ" keeps it, Cancelar / Esc put back what was applied when the sheet opened. Picking a headphone again undoes the step.
  // the chosen headphone + measurement + mode + strength are exactly what was applied when the sheet opened: nothing to apply
  const igualAoAplicado = () => { const h = itens[sel], f = h?.fontes[fonte]; return !removido && !!antes && !!h && antes.nome === h.nome && antes.fonte === f?.origem && (antes.eq || 'param') === modo && (antes.forca ?? 100) === forca; };
  const pintaRod = () => { if (!aberta) return; const s = aberta.querySelector('.a-sem'), u = aberta.querySelector('[data-a=usar]'); if (!s || !u) return;
    s.classList.toggle('on', removido); s.setAttribute('aria-pressed', removido); s.disabled = !removido && !AQ.atual; s.title = removido ? 'A correção está fora agora. Clique para voltar' : 'Tira a correção de fone agora. Só fica assim se clicar em Aplicar sem EQ';
    u.textContent = removido ? 'Aplicar sem EQ' : 'Aplicar EQ'; u.disabled = !removido && (!itens[sel] || igualAoAplicado()); };
  let antesTirar = null;   // what was applied just before taking it off (so the button can go back)
  // "Cancelar" = everything back to how the sheet was when it opened (applied EQ, strength, mode, measurement, "listen" switch, type filter,
  // search text); the sheet stays open. The X / click outside / Esc of the window close it
  const restaurar = () => { if (!aberta) return; clearTimeout(vt); fechaPop(); menu(false);
    App.estado.aqVivo = abertura.vivo; aberta.querySelector('.a-vivo .c-switch')?.classList.toggle('on', abertura.vivo);
    if (abertura.modo !== undefined) App.estado.aqmodo = abertura.modo;
    filtro = abertura.filtro; campo().value = abertura.texto; removido = false; AQ.atual = antes ? { ...antes } : null; repor(); desenhar();
    nomeSel = null; pintaTipo(); montarLista(); pintaRod(); campo().focus(); };
  const tirar = () => { if (!aberta) return; clearTimeout(vt); if (removido) { AQ.atual = antesTirar; removido = false; } else { antesTirar = AQ.atual; AQ.atual = null; removido = true; } repor(); desenhar(); pintaRod(); };
  const remover = () => { if (!aberta) return; clearTimeout(vt); AQ.atual = null; repor(); desenhar(); fechar(true); AQ.aviso('AutoEQ removido'); };
  const usar = () => { if (removido) return remover(); const h = itens[sel]; if (!h) return; gravaBusca(); if (igualAoAplicado()) return fechar(true); clearTimeout(vt); if (!forca) return antes ? remover() : fechar();
    AQ.aplicar(h, h.fontes[fonte], forca, modo);
    if (App.estado.eq2) App.estado.eq2.aqRecentes = [h.nome, ...(E().aqRecentes || []).filter((n) => n !== h.nome)].slice(0, 6);
    fechar(true); AQ.aviso(`AutoEQ ligado: ${h.nome} (${nomeEq(modo)})`); };

  AQ.soltar = () => { if (!dentro) return; dentro.fim = null; fechar(); };
  // host = element of the Predefinições window to fill (embedded mode), fim = what that window does when this closes
  AQ.abrir = (texto = App.estado.aqbusca || '', host = null, fim = null) => { if (aberta) return; if (!host) AQ.tela()?.querySelector('.aq-bt')?.classList.add('ab'); document.querySelector('.aq-aviso')?.classList.remove('on');   // (a toast must not sit on the sheet)
    det = AQ.detectado(); antes = AQ.atual ? { ...AQ.atual } : null; nomeSel = null; sel = -1; abertura = { filtro, vivo: vivo(), modo: App.estado.aqmodo, texto };
    aberta = document.createElement('div'); aberta.className = host ? 'aq-dentro' : 'a-veu'; dentro = host ? { fim } : null;
    aberta.innerHTML = `${host ? '' : '<div class="a-folha" role="dialog" aria-label="AutoEQ do seu fone">'}<div class="a-corpo"><aside class="a-esq"><div class="a-lista" role="listbox" aria-label="Fones" tabindex="-1"></div>
      <div class="a-top">${AQ.campo('Procurar fone', texto).replace('</label>', `<button class="a-bi a-favs" hidden aria-haspopup="listbox" aria-expanded="false" aria-label="Favoritos" title="Favoritos">${AQ.ico('estrela')}</button><button class="a-bi a-tipo" aria-haspopup="listbox" aria-expanded="false"></button><button class="a-bi a-hist" aria-haspopup="listbox" aria-expanded="false" aria-label="Fones usados por último" title="Últimos fones aplicados">${AQ.ico('antes')}</button></label>`)}</div></aside><main class="a-dir"></main></div>
      <footer class="a-rod"><label class="a-vivo" title="Toca no seu som cada fone que você seleciona, para comparar. Só fica salvo ao clicar em Aplicar EQ">Ouvir ao selecionar${UI.switch(vivo(), { aqvivo: 1 })}</label>
      <button class="aq-b a-sem" data-a="sem" aria-pressed="false" title="Tira a correção de fone agora. Só fica assim se clicar em Aplicar sem EQ">Remover EQ</button><button class="aq-b a-canc" data-a="cancelar" title="Desfaz o que você mexeu e volta ao que estava ao abrir esta janela">Cancelar</button><button class="aq-b pri" data-a="usar" title="Enter">Aplicar EQ</button></footer>${host ? '' : '</div>'}`;
    if (host) host.replaceChildren(aberta); else document.getElementById('app').append(aberta);
    ro = new ResizeObserver(() => requestAnimationFrame(previa));
    lista().addEventListener('scroll', pintarLista);
    pintaTipo(); pintaFav(); montarLista(); requestAnimationFrame(() => { if (!aberta) return; const c = campo(); c.focus(); c.setSelectionRange(c.value.length, c.value.length); detalhe(); });
    campo().addEventListener('input', () => { if (aberta.querySelector('.a-pbusca')) fechaPop(); montarLista(); });
    campo().addEventListener('change', gravaBusca);
    aberta.addEventListener('c:mudou', (e) => { const { tipo, valor, dados } = e.detail;
      if (dados.campo === 'aqmodo') { modo = App.estado.aqmodo = valor; menu(false); detalhe(); campo().focus(); }
      if (dados.aqvivo) { App.estado.aqVivo = valor; valor ? provar() : devolver(); campo().focus(); } });
    // knob: drag up/down (or sideways), wheel, wheel click = 100, right click = type the value
    let gira = null;
    aberta.addEventListener('pointerdown', (e) => { const k = e.target.closest('.a-forca'); if (!k) return; if (e.button === 1) { e.preventDefault(); return forcar(100); } if (e.button) return;
      gira = { x: e.clientX, y: e.clientY, v: forca }; k.setPointerCapture(e.pointerId); });
    aberta.addEventListener('pointermove', (e) => { if (gira) forcar(gira.v + (e.clientX - gira.x - (e.clientY - gira.y)) / 1.6); });
    for (const n of ['pointerup', 'pointercancel']) aberta.addEventListener(n, () => (gira = null));
    aberta.addEventListener('contextmenu', (e) => { if (e.target.closest('.a-tipo')) { e.preventDefault(); return popAberto() ? fechaPop() : menuTipo(); }
      const k = e.target.closest('.a-forca'); if (!k) return; e.preventDefault(); UI.editar(k, { texto: String(forca), ler: UI.ler, aplicar: forcar }); });
    aberta.addEventListener('click', (e) => { const t = e.target;
      if (t === aberta && !dentro) return fechar();
      if (t.closest('.a-pop')) { const o = t.closest('[data-pt],[data-ph],[data-pb]'); if (!o) return; fechaPop(); if (o.dataset.pb) { campo().value = o.dataset.pb; montarLista(true); return campo().focus(); } if (o.dataset.pt) { filtro = o.dataset.pt; pintaTipo(); montarLista(true); } else irPara(o.dataset.ph); return campo().focus(); }
      const bti = t.closest('.a-tipo'); if (bti) { if (popAberto()) fechaPop(); else proximoTipo(); return campo().focus(); }
      if (t.closest('.a-favs')) { if (aberta.querySelector('.a-favs[aria-expanded=true]')) fechaPop(); else menuFav(); return campo().focus(); }
      if (t.closest('.aq-busca input')) { if (!aberta.querySelector('.a-pbusca')) menuBusca(); return; }
      if (t.closest('.a-hist')) { if (aberta.querySelector('.a-hist[aria-expanded=true]')) fechaPop(); else menuHist(); return campo().focus(); }
      fechaPop();
      if (t.closest('.a-sel')) return menu(!menuAberto());
      // points close together: the one whose centre is nearest the click (not just the one drawn on top)
      if (t.closest('.a-eq .pt')) { menu(false); const d = (p) => { const r = p.querySelector('.alca').getBoundingClientRect(); return Math.hypot(r.left + r.width / 2 - e.clientX, r.top + r.height / 2 - e.clientY); };
        ponto = +[...aberta.querySelectorAll('.a-eq .pt')].reduce((a, z) => (d(z) < d(a) ? z : a)).dataset.b; previa(); return campo().focus(); }
      const f = t.closest('button[data-f]'); if (f) { fonte = +f.dataset.f; menu(false); return detalhe(); }
      if (!t.closest('.a-med')) menu(false);
      const fv = t.closest('.a-fav'); if (fv) { alternaFav(fv.dataset.fav, fv); return campo().focus(); }
      const it = t.closest('.a-it'); if (it) { gravaBusca(); escolher(+it.dataset.i); return campo().focus(); }
      if (t.closest('.aq-limpa')) { campo().value = ''; montarLista(); return campo().focus(); }
      const a = t.closest('[data-a]'); if (a) ({ usar, sem: tirar, cancelar: restaurar, fechar: () => fechar() })[a.dataset.a](); });
    // clicks keep the typing focus in the search (pointerdown handlers run before the browser would move focus to the button)
    // (the scrolling boxes keep the default: preventing it would stop their scroll bar from being dragged)
    aberta.addEventListener('mousedown', (e) => { if (!e.target.closest('input') && !e.target.matches('.a-lista,.a-fontes')) e.preventDefault(); });
    aberta.addEventListener('dblclick', (e) => { if (e.target.closest('.a-it.sel')) return usar(); if (e.target.closest('.a-forca')) { forca = 100; detalhe(); } });
    // mouse wheel on the knob = strength (the list scrolls by itself)
    aberta.addEventListener('wheel', (e) => { if (!e.target.closest('.a-forca')) return; e.preventDefault(); forcar(forca + (e.deltaY < 0 ? 5 : -5)); }, { passive: false }); };
  // window resized with the sheet open: rows follow (the bars have their own observer), same headphone stays chosen
  addEventListener('resize', () => { if (!aberta || !itens.length) return; medir(); linhas.forEach((e) => e.remove()); linhas.clear();
    aberta.querySelector('.a-linhas').style.height = itens.length * ALT + 'px'; ver(sel); pintarLista(); });

  // keys while open (capture: Esc must not leave the Equalizer; the typed-value box keeps its own keys)
  addEventListener('keydown', (e) => { if (!aberta || e.target.closest?.('.c-editar')) return;
    if (e.key === 'Escape') { e.stopImmediatePropagation(); return popAberto() ? fechaPop() : menuAberto() ? menu(false) : fechar(); }
    if (menuAberto()) {   // drop-down open: arrows walk the measurements, Enter closes it
      const d = { ArrowDown: 1, ArrowUp: -1 }[e.key]; if (d) { e.preventDefault(); fonte = Math.max(0, Math.min(itens[sel].fontes.length - 1, fonte + d)); detalhe(); menu(true); }
      if (e.key === 'Enter') { e.preventDefault(); menu(false); } if (e.key === 'Tab') menu(false); return; }
    if (e.key === 'Enter' && !e.target.closest('button')) { e.preventDefault(); return usar(); }
    const n = { ArrowDown: 1, ArrowUp: -1, PageDown: VIS, PageUp: -VIS }[e.key]; if (n && itens.length) { e.preventDefault(); andar(n); } }, true);

  // wiring: AutoEQ button/pill next to the preset menu (only entry, user 27/Oct), re-added when the EQ rebuilds its body
  const ligar = () => { new MutationObserver(pôr).observe(document.getElementById('palco'), { childList: true, subtree: true }); pôr(); };
  document.readyState === 'loading' ? addEventListener('DOMContentLoaded', ligar) : ligar();
  document.addEventListener('click', (e) => { const b = e.target.closest('[data-aq]'); if (!b) return; e.stopPropagation();
    if (b.dataset.aq === 'abrir') AQ.abrir(); }, true);
})();
