// Preset manager of the Som Equalizer (user 03/Dec/2026): presets and the outputs they are locked to, in one window, opened by
// the preset button left of AutoEQ (equalizador.js botaoPreset). Data and every change: App.eqPresets (equalizador.js). Styles: eq-presets.css.
// What it follows (web research, 03/Dec/2026):
// - list and details side by side, selecting a row fills the details (learn.microsoft.com/windows/apps/design/controls/list-details)
// - a preset assigned to outputs plays by itself when that output is used (Poweramp: androidpolice.com/2013/06/26/poweramp-tip-automate-your-eq-presets-based-on-audio-output-and-even-specific-songs-or-albums)
// - the device is saved together with the preset (Peace wiki "How to use Peace", sourceforge.net/p/peace-equalizer-apo-extension)
// - "Add new" from the sound now, duplicate then rename, active preset name always visible (SteelSeries Sonar blog, posts 1173 and 1209)
// - delete with an undo instead of "are you sure", red with a trash icon (primer.style/product/scenario-patterns/delete)
// - rename through an explicit control, Enter or a click outside saves, Esc cancels (saasui.design/blog/saas-inline-editing-ux-patterns)
// 04/12 (his "faça as sugestões"):
// - star = favorites bar beside the screen title, one click applies it; star from the list (SteelSeries Sonar blog post 1173)
// - own hotkey per preset that works inside other programs (Peace wiki); recorded by pressing the keys, Esc cancels, Delete removes,
//   a rejected combo keeps recording and says why (tanstack.com/hotkeys guides/hotkey-recording)
// - a program's preset while it runs, back to the sound before when it closes (Peace "when a program starts"; G HUB game profiles)
// - export / import preset files to keep or move to another PC, duplicates skipped (fxsound.com learning-center, help.elgato.com Wave Link)
// 04/12 later: switching presets only moves the highlight (no list rebuild); rename/duplicate/export/delete in a right-click menu
//   and a "…" button; "Em uso" on the name's line (sources at abrirMenu).
// 14/12 (user): no "Salvar o som atual" any more; "O que muda ao usar" = one toggle button per stacked effect (tone, limit, AutoEQ) that is
//   off its default, under the graph; list rows, star/lock and favorites pop-up = the AutoEQ list; "Aplicar ao selecionar" at the left.
// Sheet frame, search field, footer and buttons are the AutoEQ ones (autoeq.css), so both windows look like one family.
// 14/12 later: only 2 sections now (Presets, AutoEQ). Hotkey / devices / programs are edited in the preset's own details ("Quando ele
//   entra"), import is a button under the list, export is in the "…" menu (this preset or all of yours). The text below tells the
//   first version (5 sections); the sources still hold.
// 14/12 remake (user: "Predefinições" button at the left opens ONE window that organizes everything, AutoEQ included, colors guide the eye,
// as many screens as needed). Web research, 14/12/2026:
// - top navigation for 5 or fewer equally important categories (learn.microsoft.com/windows/apps/design/controls/navigationview)
// - tabs above the panel, 1-2 word labels, at least two selection indicators, one row, content in distinct groups (nngroup.com/articles/tabs-used-right)
// - color never alone: each section color goes with its icon and its name (w3.org/WAI/WCAG21/Understanding/use-of-color)
// - colors: Apple HIG system colors, "Default (dark)" column (developer.apple.com/design/human-interface-guidelines/color): Teal 0,210,224;
//   Green 48,209,88; Yellow 255,214,0; Indigo 109,124,255. Presets keep the FAH orange (--som).
// - favorites marked with a star, applied from a bar (SteelSeries Sonar, steelseries.com/blog/sonar-favorite-sound-presets-steelseries-1173);
//   hotkey per preset and presets that switch by device or program (Peace wiki "How to use Peace", sourceforge.net/p/peace-equalizer-apo-extension);
//   presets tied to the output in use (Poweramp "Save/Assign", forum.powerampapp.com/topic/7147-eq-preset-by-bluetooth-device)
// So: Presets (load, save, new, rename, duplicate, delete, what it saves) | AutoEQ (the headphone sheet, inside) | Troca automática
// (devices and programs) | Acesso rápido (favorites + hotkeys of every preset) | Importar e exportar. Each task lives in one place;
// the preset's details only point to the section where its favorite/hotkey/automatic switch is changed.
(() => {
  document.head.insertAdjacentHTML('beforeend', '<link rel="stylesheet" href="modulos/eq-presets.css">');
  const P = () => App.eqPresets, E = () => P().E;
  const esc = (t) => String(t).replace(/[&<>"]/g, (c) => `&#${c.charCodeAt(0)};`);
  const NOME = { eq: 'Equalizador', tom: 'Graves e agudos', lim: 'Limite', aq: 'AutoEQ' };
  // what each stacked effect is, said for the hover tip of its icon button
  const DESC = { eq: 'ajusta o volume de cada faixa de frequência do som.', tom: 'realça ou reduz os graves e os agudos, por cima do equalizador.',
    lim: 'não deixa o som passar de um volume máximo, para não estourar.', aq: 'correção medida do seu fone, aplicada por cima do seu equalizador.' };
  const ICEF = { eq: 'sliders', tom: 'onda', lim: 'teto', aq: 'fone' };
  const SV = (d) => `<svg class="ico" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">${d}</svg>`;
  const IC = { cad: SV('<rect x="5" y="11" width="14" height="9" rx="2"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/>'), lapis: SV('<path d="M4 20h4L19 9l-4-4L4 16z"/><path d="m13.5 6.5 4 4"/>'),
    mais: SV('<path d="M12 5v14M5 12h14"/>'), clone: SV('<rect x="8" y="8" width="12" height="12" rx="2"/><path d="M16 8V5.5A1.5 1.5 0 0 0 14.5 4h-9A1.5 1.5 0 0 0 4 5.5v9A1.5 1.5 0 0 0 5.5 16H8"/>'),
    salva: SV('<path d="M5 4h11l3 3v13H5z"/><path d="M8 4v5h7V4M8 20v-6h8v6"/>'), lixo: SV('<path d="M4 7h16M10 11v6M14 11v6M6 7l1 13h10l1-13M9 7V4h6v3"/>'),
    fone: SV('<path d="M4 15v-3a8 8 0 0 1 16 0v3"/><rect x="3" y="14" width="4.5" height="6.5" rx="2"/><rect x="16.5" y="14" width="4.5" height="6.5" rx="2"/>'),
    estrela: SV('<path d="m12 3.5 2.6 5.3 5.9.9-4.3 4.1 1 5.8-5.2-2.7-5.2 2.7 1-5.8-4.3-4.1 5.9-.9z"/>'),
    tecla: SV('<rect x="2.5" y="6" width="19" height="12" rx="2.5"/><path d="M6.5 10h1M10.5 10h1M14.5 10h1M8 14h8"/>'),
    app: SV('<rect x="3" y="4.5" width="18" height="15" rx="2.5"/><path d="M3 9h18M6.5 6.8h.01M9.5 6.8h.01"/>'),
    pontos: SV('<g fill="currentColor" stroke="none"><circle cx="5" cy="12" r="1.7"/><circle cx="12" cy="12" r="1.7"/><circle cx="19" cy="12" r="1.7"/></g>'),
    seta: SV('<path d="m7 10 5 5 5-5"/>'), ok: SV('<path d="m5 12.5 4.5 4.5L19 7.5"/>'),
    xis: SV('<path d="M6 6l12 12M18 6 6 18"/>'), sobe: SV('<path d="M12 15V4M7.5 8.5 12 4l4.5 4.5M5 20h14"/>'), desce: SV('<path d="M12 4v11M7.5 10.5 12 15l4.5-4.5M5 20h14"/>'),
    sliders: SV('<path d="M4 7h10M18 7h2M4 17h2M10 17h10"/><circle cx="16" cy="7" r="2"/><circle cx="8" cy="17" r="2"/>'),
    onda: SV('<path d="M3 14c2.2 0 2.2-6 4.5-6s2.300 8 4.500 8 2.300-8 4.500-8 2.200 6 4.500 6"/>'), teto: SV('<path d="M3 5h18"/><path d="M4 19c2 0 3-9 5-12h6c2 3 3 12 5 12"/>'),
    troca: SV('<path d="M4 8h13l-3.5-3.5M20 16H7l3.5 3.5"/>'), arqs: SV('<path d="M8 3.5v13M4.5 13 8 16.5l3.5-3.5M16 20.5v-13M12.5 11 16 7.5l3.5 3.5"/>'), dir: SV('<path d="m10 7 5 5-5 5"/>') };
  const num = (v, u = ' dB') => (v > 0 ? '+' : v < 0 ? '−' : '') + UI.num(Math.abs(v)) + u;
  // the window's sections, left to right (sources in the header)
  // 14/12 (his "só em um lugar ou integrados"): Troca automática, Acesso rápido and Importar/exportar are no longer sections. They are
  // properties of a preset, so they live in ITS details ("Quando ele entra": hotkey, devices, programs, edited right there) and in the
  // list (import button at the bottom, export in the "…" menu). Two sections remain: the presets and the AutoEQ sheet.
  const SEC = [['presets', 'Presets', 'var(--som)', 'sliders', 'Carregar, salvar, criar, renomear, duplicar, excluir, importar e exportar presets; atalho, aparelhos e programas de cada um'],
    ['aq', 'AutoEQ', '#00d2e0', 'fone', 'Correção medida do seu fone, por cima do seu equalizador']];
  const VERDE = '#30d158', AMARELO = '#ffd600';
  const COR = Object.fromEntries(SEC.map((s) => [s[0], s[2]])), ORD = SEC.map((s) => s[0]);

  let veu = null, sel = '', selAntes = '', vivoAntes = false, antes = null, alvoAntes = '', vivoMudou = false, saidaMudou = false, renome = null, tAviso = 0, desfazer = null, aba = 'presets';
  let gravando = false, gravN = '', gravTxt = '', gravMsg = '', escolhendo = false, progs = null;
  const pag = (v) => veu.querySelector(`[data-pag="${v}"]`);
  const icones = {};                                 // exe path -> icon (data URI) from the host
  const vivo = () => !!App.estado.eqpVivo;
  const existe = (n) => !!(P().PRESETS[n] || E().meus[n]);
  const tocando = (n) => n === E().preset;
  // what a part holds, said in words (also for the sound playing now)
  const valor = (k, s) => { if (k === 'eq') return s.modo === 'param' ? `Paramétrico, ${(s.bandas || []).length} ${(s.bandas || []).length === 1 ? 'ponto' : 'pontos'}` : 'Gráfico, 10 barras';
    if (k === 'tom') return `Graves ${num(s.bass || 0)}, agudos ${num(s.treble || 0)}`;
    if (k === 'lim') return (s.teto ?? 0) >= 0 ? 'Desligado' : 'Teto ' + num(s.teto);
    return s.autoeq ? `${s.autoeq.nome}${s.autoeq.forca < 100 ? `, ${s.autoeq.forca} %` : ''}` : 'Sem AutoEQ'; };
  const travas = (n) => Object.keys(E().travas).filter((d) => E().travas[d] === n);
  const resumo = (n) => P().partesDe(n).map((k) => NOME[k]).join(' + ');

  // ---- list: your presets first (in the order made), then the FAH ones ----
  const filtra = (l) => { const q = App.aq.norm(veu.querySelector('.aq-busca input').value).trim(); return q ? l.filter((n) => q.split(/\s+/).every((x) => App.aq.norm(n).includes(x))) : l; };
  // a row holds only what the preset is; chosen / playing are classes set by marca(), so switching presets never rebuilds the list
  // 14/12 (his "mal executadas"): the second line only says something that is not obvious (locked outputs, or extra parts of YOUR preset);
  // a plain equalizer preset has the name alone. Small badges at the right: favorite, hotkey, playing now.
  // 14/12 (user): same row as the AutoEQ list: name (+ small line) | star | lock (only when locked to an output; its slot stays so the
  // stars and curves line up) | curve. The preset playing now glows (.ap), like the applied EQ there. Favorites: star button in the search box
  const linha = (n) => { const tv = travas(n), ex = E().meus[n] ? P().efeitos(n).filter((e) => e.on).map((e) => NOME[e.k]) : [], fv = P().favorito(n);
    const sub = tv.length ? `<b>${esc(tv.map(P().curto).join(', '))}</b>` : ex.length ? `<b>+ ${esc(ex.join(', '))}</b>` : '';
    return `<div class="p-it" data-n="${esc(n)}" role="option" aria-selected="false">
      <div><span class="n">${esc(n)}</span>${sub ? `<small>${sub}</small>` : ''}</div>
      <button class="a-fav${fv ? ' on' : ''}" data-n="${esc(n)}" tabindex="-1" aria-pressed="${fv}" aria-label="Favorito" title="${fv ? 'Tirar dos favoritos' : 'Marcar como favorito'}">${IC.estrela}</button>
      <span class="p-cad"${tv.length ? ` title="Trava: ${esc(tv.map(P().curto).join(', '))}"` : ''}>${tv.length ? IC.cad : ''}</span>
      <svg class="a-mini" viewBox="0 0 74 30" preserveAspectRatio="none"><path d="M0 15H74"/><path d="${P().curvaDe(n, 74, 30)}"/></svg></div>`; };
  const lista = () => { const m = filtra(P().meus()), f = filtra(P().fabrica()), b = veu.querySelector('.aq-busca input').value.trim();
    veu.querySelector('.aq-busca').classList.toggle('tem', !!b);
    const l = veu.querySelector('.p-lista'), pt = [];
    if (m.length || !b) pt.push('<h5>Seus presets</h5>', ...(m.length ? m.map(linha) : ['<p class="p-vazio">Nenhum ainda. Ajuste o som e clique em Novo preset.</p>']));
    if (f.length) pt.push('<h5>Do FAH</h5>', ...f.map(linha));
    if (!m.length && !f.length) pt.push(`<div class="aq-nada"><b>Nenhum preset com “${esc(b)}”</b></div>`);
    // same rows in the same order: swap only the rows that changed (a star, a lock), without the entry animation
    const ant = l._pt || [], tag = (s) => s.slice(0, s.indexOf('>'));
    if (ant.length === pt.length && pt.every((s, i) => tag(s) === tag(ant[i]))) pt.forEach((s, i) => { if (s === ant[i]) return;
      const c = l.children[i]; c.insertAdjacentHTML('afterend', s); c.nextElementSibling.style.animation = 'none'; c.remove(); });
    else { const y = l.scrollTop; l.innerHTML = pt.join(''); l.scrollTop = y; }
    l._pt = pt; pintaFav(); marca(); };
  const marca = () => veu.querySelectorAll('.p-it').forEach((r) => { const n = r.dataset.n, s = n === sel;
    r.classList.toggle('sel', s); r.classList.toggle('ap', tocando(n)); r.setAttribute('aria-selected', s); });
  // favorites = the AutoEQ way: a star button in the search box (hidden while there are none) opens a pop-up with them; one click chooses it
  const favsOk = () => E().favs.filter(existe);
  const fechaPop = () => { if (!veu) return; veu.querySelector('.a-top .a-pop')?.remove(); veu.querySelectorAll('.a-top [aria-expanded]').forEach((x) => x.setAttribute('aria-expanded', 'false')); };
  const popAberto = () => !!veu?.querySelector('.a-top .a-pop');
  const menuFav = () => { const top = veu.querySelector('.a-top'), r = top.getBoundingClientRect(), b = veu.querySelector('.aq-busca').getBoundingClientRect(); fechaPop();
    top.insertAdjacentHTML('beforeend', `<div class="a-pop a-pbusca" role="listbox"><h6>Favoritos</h6><div class="a-rolar">${favsOk().map((n) => `<button role="option" data-ph="${esc(n)}" title="${esc(n)}">${IC.estrela}<span>${esc(n)}</span></button>`).join('')}</div></div>`);
    const p = top.lastElementChild; p.style.left = b.left - r.left + 'px'; p.style.width = b.width + 'px'; p.style.top = b.bottom - r.top + 6 + 'px';
    veu.querySelector('.a-favs').setAttribute('aria-expanded', 'true'); };
  const pintaFav = () => { const b = veu.querySelector('.a-favs'); if (!b) return; b.hidden = !favsOk().length; if (b.hidden) fechaPop(); };
  const ver = () => { const r = veu.querySelector('.p-it.sel'); r?.scrollIntoView({ block: 'nearest' }); };

  // ---- details of the chosen preset ----
  const grafico = (n) => { const s = P().somDe(n), W = 600, H = 170, aq = P().partesDe(n).includes('aq') && s.autoeq?.b;
    let pa = ''; if (aq) for (let i = 0; i <= 80; i++) { const x = W * i / 80; pa += `${i ? 'L' : 'M'}${x} ${(H / 2 - App.aq.db(s.autoeq.b, 20 * Math.pow(1000, x / W)) / 15 * (H / 2 - 2)).toFixed(1)}`; }
    const gx = (f) => (Math.log(f / 20) / Math.log(1000) * 100).toFixed(2) + '%';
    // preamp (user 15/12): shown only when this preset's EQ has one off 0 dB (same test as the EQ screen: |pre| >= .005)
    const pre = P().partesDe(n).includes('eq') && Math.abs(+s.pre || 0) >= .005 ? +s.pre : 0;
    const chip = pre ? `<span class="pr" title="Pré-amp do equalizador deste preset">Pré-amp <b>${(pre > 0 ? '+' : '−') + Math.abs(pre).toLocaleString('pt-BR', { maximumFractionDigits: 1 })} dB</b></span>` : '';
    return `<div class="p-graf">${chip}<svg viewBox="0 0 ${W} ${H}" preserveAspectRatio="none"><path class="z" d="M0 ${H / 2}H${W}"/>${aq ? `<path class="q" d="${pa}"/>` : ''}<path class="c" d="${P().curvaDe(n, W, H)}"/></svg>
      <span class="y" style="top:6px">+15</span><span class="y" style="top:calc(50% - 11px)">0</span><span class="y" style="bottom:16px">−15</span>
      ${[100, 1000, 10000].map((f) => `<span class="x" style="left:${gx(f)}">${f >= 1000 ? f / 1000 + 'k' : f}</span>`).join('')}</div>`; };
  const detalhe = () => { if (aba !== 'presets') return; const d = veu.querySelector('.p-dir'), n = sel, meu = !!E().meus[n];
    if (!existe(n)) { d.innerHTML = '<div class="aq-nada"><b>Escolha um preset na lista</b></div>'; return rodape(); }
    // 14/12 (his "O que muda ao usar" -> buttons): one toggle per stacked effect that is off its default in this preset (tone, limit, AutoEQ),
    // right under the graph; off = the preset plays without it (its values stay saved, the button brings them back). Presets of the FAH have none
    const efs = () => { const l = P().efeitos(n); if (!l.length) return '';
      return `<div class="p-efs" role="group" aria-label="Efeitos empilhados neste preset">${l.map(({ k, on }) => {
        const v = k === 'eq' ? 'Sem equalizador' : valor(k, on ? P().somDe(n) : P().E.meus[n]?.parado?.[k] || {});
        // 14/12 (his "deixe apenas o ícone"): icon only; resting the pointer shows what the effect is, its value here and what a click does
        return `<button class="p-ef${on ? ' on' : ''}" data-a="efeito" data-k="${k}" role="switch" aria-checked="${on}" aria-label="${NOME[k]}" title="${esc(`${NOME[k]}: ${DESC[k]}\n${v}. ${on ? 'Ligado neste preset: clique para tirar.' : 'Desligado neste preset: clique para voltar.'}`)}">${IC[ICEF[k]]}</button>`; }).join('')}</div>`; };
    // "Quando ele entra": every way this preset starts by itself, edited here (a change is immediate, no "Usar este preset").
    // One row each: hotkey (yellow), devices (green), programs (green); a chip has its own ×, a dashed chip adds one
    const ab = P().abertos(), ouve = gravando && gravN === n, falhou = !ouve && (App.estado.eqatalhos?.falha || []).includes(n);
    const q = (cor, ic, tit, sub, corpo, inl, erro) => `<div class="p-q${inl ? ' inl' : ''}" style="--sec:${cor}"><span class="p-qi">${IC[ic]}</span><div class="p-qt"><b>${tit}</b><small${erro ? ' class="erro"' : ''}>${esc(sub)}</small></div><div class="p-qc">${corpo}</div></div>`;
    const chipAp = (a) => `<span class="p-ch rem">${IC.fone}<span title="${esc(a)}">${esc(P().curto(a))}</span><button class="p-chx" data-a="tirarap" data-d="${esc(a)}" title="Tirar este aparelho" aria-label="Tirar ${esc(P().curto(a))}">${IC.xis}</button></span>`;
    const chipPr = ([x, r]) => `<span class="p-ch rem${ab.includes(x) ? ' aberto' : ''}">${icoApp(r.arq)}<span title="${ab.includes(x) ? 'Aberto agora' : 'Fechado'}">${esc(r.nome || x)}</span><button class="p-chx" data-a="tirarprog" data-x="${esc(x)}" title="Tirar este programa" aria-label="Tirar ${esc(r.nome || x)}">${IC.xis}</button></span>`;
    const aps = travas(n), prs = Object.entries(E().programas).filter(([, r]) => r.p === n);
    const entra = q(AMARELO, 'tecla', 'Atalho de teclado', ouve ? gravMsg || 'Ctrl, Alt, Shift ou Win + uma tecla. Esc cancela, Delete tira.' : falhou ? 'Outro programa já usa essas teclas. Escolha outras.' : 'Troca para este preset de qualquer lugar, até dentro de jogos.', teclaBt(n), 1, falhou || (ouve && gravMsg))
      + q(VERDE, 'fone', 'Aparelhos', 'Quando o som sair por um destes, o FAH usa este preset. Nos outros volta o som de antes.', `${aps.map(chipAp).join('')}<button class="p-ch vazio" data-a="addap" aria-haspopup="menu" aria-expanded="false" title="Escolher um aparelho de som">${IC.mais}<span>Aparelho</span></button>`)
      + q(VERDE, 'app', 'Programas', 'Enquanto um destes estiver aberto, o FAH usa este preset, mesmo com aparelho escolhido. Ao fechar, volta o som de antes.',
        escolhendo ? progsEscolha() : `${prs.map(chipPr).join('')}<button class="p-ch vazio" data-a="addprog" title="Escolher um programa aberto agora ou procurar o arquivo dele">${IC.mais}<span>Programa</span></button>`);
    const y = d._n === n ? d.scrollTop : 0; d._n = n;
    d.innerHTML = `<div class="p-cab"><div class="a-quem"><div class="a-nome"><h3 title="${esc(n)}">${esc(n)}</h3>${meu ? `<button class="p-ic" data-a="renomear" title="Renomear (F2)">${IC.lapis}</button>` : ''}</div>
        <p class="p-sub">${meu ? 'Seu preset' : 'Preset do FAH: só muda o Equalizador. Para guardar mais coisas, duplique.'}</p></div>
      <div class="p-acoes"><span class="a-uso"${tocando(n) ? '' : ' hidden'}>Em uso</span><button class="p-ic p-fav${P().favorito(n) ? ' on' : ''}" data-n="${esc(n)}" aria-pressed="${P().favorito(n)}" title="${P().favorito(n) ? 'Tirar dos favoritos' : 'Pôr nos favoritos (botão ao lado do título do Equalizador)'}">${IC.estrela}</button>
        <button class="p-ic p-mais" data-a="menu" title="Mais ações. Também com o botão direito no preset" aria-haspopup="menu" aria-expanded="false">${IC.pontos}</button></div></div>
      ${grafico(n)}
      ${meu ? efs() : ''}
      <section class="p-bl"><h4>Quando ele entra</h4><p class="p-nota">Vale na hora, sem “Usar este preset”.</p>${entra}</section>`;
    d.scrollTop = y; rodape(); };
  // program icon from the host ('icones?' -> 'icones') or a generic one
  const icoApp = (arq, ico) => (ico || icones[arq] ? `<img class="p-app" src="${ico || icones[arq]}" alt="">` : IC.app);
  // hotkey button: records the keys (same names as Settings, App.teclas); the host says when Windows refused it
  const teclaBt = (n) => { const t = E().teclas[n], ouve = gravando && gravN === n, falhou = !ouve && (App.estado.eqatalhos?.falha || []).includes(n);
    return `<button class="p-tecla${ouve ? ' ouve' : ''}${falhou ? ' falhou' : ''}" data-a="tecla" data-n="${esc(n)}" title="${t ? 'Clique para trocar o atalho' : 'Clique e aperte as teclas'}">${ouve ? esc(gravTxt || 'Aperte as teclas…') : t ? t.split(' + ').map((k) => `<kbd>${esc(k)}</kbd>`).join('') : 'Definir atalho'}</button>
      ${t && !ouve ? `<button class="p-ic" data-a="semtecla" data-n="${esc(n)}" title="Tirar o atalho" aria-label="Tirar o atalho">${IC.xis}</button>` : ''}`; };
  // picker of programs open now (host: 'programas?' -> 'listaprogramas'); one already used by another preset says which and moves here
  const progsEscolha = () => { const l = progs == null ? '<p class="p-nota p-esp">Procurando programas abertos…</p>'
    : progs.filter((p) => E().programas[p.x]?.p !== sel).map((p) => { const o = E().programas[p.x];
      return `<button class="p-pi" data-a="poeprog" data-x="${esc(p.x)}">${icoApp(p.arq, p.ico)}<span><b>${esc(p.nome)}</b>${o ? `<small>Hoje usa “${esc(o.p)}”</small>` : ''}</span></button>`; }).join('')
      || '<p class="p-nota p-esp">Nenhum outro programa aberto com janela.</p>';
    return `<div class="p-esc"><div class="p-esc-l">${l}</div><div class="p-esc-r"><button class="aq-b" data-a="procurar">Procurar o arquivo…</button><button class="aq-b" data-a="fimprog">Fechar</button></div></div>`; };
  const rodape = () => { const u = veu.querySelector('.p-folha > .a-rod [data-a="usar"]'); u.disabled = !existe(sel) || (tocando(sel) && !vivoMudou); };
  const pinta = () => { if (!veu) return; if (menu && !existe(sel)) fecharMenu();
    if (aba === 'presets') { lista(); detalhe(); } };

  // ---- right-click menu of a preset (also the "…" button and Shift+F10 / the Menu key). Every action on the chosen preset is here,
  // the frequent one (save the sound) stays visible too: learn.microsoft.com/windows/apps/design/controls/collection-commanding,
  // nngroup.com/articles/contextual-menus-guidelines (hidden menus need a visible "…" button, short list, destructive last)
  let menu = null, engole = false;
  const abrirMenu = (x, y, bt) => { fecharMenu(); if (!existe(sel) || renome) return; const meu = !!E().meus[sel];
    const nm = P().meus().length;   // export lives here (a file with this preset, or with all of yours); import is the button under the list
    const it = [meu && ['renomear', IC.lapis, 'Renomear', 'F2'], meu && ['sobrescrever', IC.salva, 'Sobrescrever com o som atual'], ['duplicar', IC.clone, 'Duplicar'],
      meu && ['exportar1', IC.sobe, 'Exportar este preset…'], nm > (meu ? 1 : 0) && ['exportarTodos', IC.sobe, `Exportar ${meu ? 'todos os meus' : 'os meus'} (${nm})…`], meu && '-', meu && ['apagar', IC.lixo, 'Excluir', 'Delete']].filter(Boolean);
    menu = document.createElement('div'); menu.className = 'p-menu'; menu.setAttribute('role', 'menu'); menu.setAttribute('aria-label', sel);
    menu.innerHTML = it.map((i) => i === '-' ? '<hr>' : `<button role="menuitem" data-m="${i[0]}"${i[0] === 'apagar' ? ' class="p-perigo"' : ''}>${i[1]}<span>${i[2]}</span>${i[3] ? `<kbd>${i[3]}</kbd>` : ''}</button>`).join('');
    veu.append(menu); menu._bt = bt; const r = menu.getBoundingClientRect(), W = innerWidth, H = innerHeight;
    if (bt) { const b = bt.getBoundingClientRect(); x = b.right - r.width; y = b.bottom + 6; if (y + r.height > H - 8) y = b.top - r.height - 6; bt.classList.add('ab'); bt.setAttribute('aria-expanded', 'true'); }
    else { if (x + r.width > W - 8) x -= r.width; if (y + r.height > H - 8) y -= r.height; }   // flips at the window edge, like Windows menus
    menu.style.left = Math.max(8, Math.min(x, W - r.width - 8)) + 'px'; menu.style.top = Math.max(8, Math.min(y, H - r.height - 8)) + 'px';
    menu.querySelector('button').focus({ preventScroll: true }); };
  const fecharMenu = (volta) => { if (!menu) return; const m = menu; menu = null; m._bt?.classList.remove('ab'); m._bt?.setAttribute('aria-expanded', 'false'); m.remove();
    if (volta && m._bt?.isConnected) m._bt.focus(); };
  // device chooser of "+ Aparelho": every output seen (connected or not) that this preset does not already own; one that another preset
  // uses says so and moves here (a device has one preset). Same menu look, long list scrolls
  const abrirAparelhos = (bt) => { fecharMenu(); const n = sel, aps = P().aparelhos().filter((a) => E().travas[a] !== n), saida = P().saida();
    const on = new Set((App.estado.dispositivos?.som || []).filter((x) => x.f).map((x) => x.n));
    menu = document.createElement('div'); menu.className = 'p-menu p-escolha'; menu.setAttribute('role', 'menu'); menu._bt = bt;
    menu._pick = (i) => { const a = aps[+i]; if (!a) return; const ant = E().travas[a] || ''; if (a === saida) saidaMudou = true; P().travar(a, n); pinta();
      aviso(`Em “${P().curto(a)}”, o FAH usa “${n}”`, () => { if (a === saida) saidaMudou = true; P().travar(a, ant); pinta(); }); };
    menu.innerHTML = aps.length ? '<h6>Escolha o aparelho</h6>' + aps.map((a, i) => { const t = E().travas[a], est = a === saida ? 'Tocando agora' : on.has(a) ? 'Conectado' : 'Desconectado';
      return `<button role="menuitem" data-m="pa" data-n="${i}">${IC.fone}<span>${esc(P().curto(a))}<small>${est}${t && existe(t) ? ` · hoje usa “${esc(t)}”` : ''}</small></span></button>`; }).join('')
      : '<p class="p-nota p-esp">Nenhum outro aparelho de som encontrado.</p>';
    veu.append(menu); const r = menu.getBoundingClientRect(), b = bt.getBoundingClientRect();
    let x = b.left, y = b.bottom + 6; if (x + r.width > innerWidth - 8) x = b.right - r.width; if (y + r.height > innerHeight - 8) y = Math.max(8, b.top - r.height - 6);
    menu.style.left = Math.max(8, x) + 'px'; menu.style.top = y + 'px'; bt.classList.add('ab'); bt.setAttribute('aria-expanded', 'true');
    menu.querySelector('button')?.focus({ preventScroll: true }); };
  const menuSel = () => { const r = veu.querySelector('.p-it.sel')?.getBoundingClientRect(); if (r) abrirMenu(r.left + 24, r.bottom - 6); else abrirMenu(0, 0, veu.querySelector('.p-mais')); };
  addEventListener('pointerdown', (e) => { if (!menu || e.target.closest?.('.p-menu')) return; fecharMenu(); engole = e.button === 0; }, true);   // a click outside only closes it
  addEventListener('click', (e) => { if (!engole) return; engole = false; e.preventDefault(); e.stopImmediatePropagation(); }, true);
  addEventListener('resize', () => fecharMenu()); addEventListener('blur', () => fecharMenu());
  addEventListener('scroll', (e) => { if (menu && !e.target.closest?.('.p-menu')) fecharMenu(); }, true);

  // ---- actions ----
  const escolher = (n) => { if (!existe(n) || renome) return; if (n !== sel) { gravando = false; escolhendo = false; } sel = n; lista(); detalhe(); ver();
    if (vivo()) { P().usar(n); vivoMudou = true; lista(); detalhe(); } };
  const aviso = (txt, fn) => { const a = veu.querySelector('.p-aviso'); clearTimeout(tAviso); desfazer = fn;
    a.innerHTML = `<span title="${esc(txt)}">${esc(txt)}</span>${fn ? '<button data-a="desfazer">Desfazer</button>' : ''}`; a.classList.add('on');
    tAviso = setTimeout(() => { a.classList.remove('on'); desfazer = null; }, 8000); };
  const novo = () => { const s = E(), p = ['eq', 'tom', ...(s.teto < 0 ? ['lim'] : []), ...(s.autoeq ? ['aq'] : [])];
    sel = P().novo('Meu preset', p); busca(''); pinta(); ver(); renomear(true); };
  const busca = (t) => { const c = veu.querySelector('.aq-busca input'); if (c.value !== t) c.value = t; };
  const acoes = {
    usar: () => { if (!existe(sel)) return; if (!tocando(sel)) P().usar(sel); fechar(true); App.aq?.aviso?.(`Preset: ${sel}`); },
    fechar: () => fechar(), novo, cancelar: () => restaurar(),
    efeito: (b) => { const n = sel, k = b.dataset.k, on = b.getAttribute('aria-checked') !== 'true', e = P().parte(n, k, on); if (e) return aviso(e); pinta();
      aviso(`${NOME[k]} ${on ? 'ligado' : 'desligado'} em “${n}”`, () => { P().parte(n, k, !on); pinta(); }); },
    sobrescrever: () => { const n = sel, volta = P().gravar(n); if (!volta) return; pinta(); aviso(`“${n}” agora tem o som atual`, () => { volta(); pinta(); }); },
    duplicar: () => { sel = P().duplicar(sel); busca(''); pinta(); ver(); renomear(true); },
    apagar: () => { const n = sel, l = P().meus(), i = l.indexOf(n), volta = P().apagar(n); if (!volta) return;
      const r = P().meus(); sel = r[Math.min(i, r.length - 1)] || E().preset || P().fabrica()[0]; pinta(); ver();
      aviso(`“${n}” excluído`, () => { volta(); sel = n; pinta(); ver(); }); },
    desfazer: () => { const f = desfazer; clearTimeout(tAviso); veu.querySelector('.p-aviso').classList.remove('on'); desfazer = null; f?.(); },
    renomear: () => renomear(), menu: (b) => abrirMenu(0, 0, b),
    exportar1: () => exportar([sel], sel), exportarTodos: () => exportar(P().meus(), 'Presets do FAH'), importar: () => importar(),
    tecla: (b) => { const n = b.dataset.n; if (gravando && gravN === n) return pararTecla(); gravando = true; gravN = n; gravTxt = ''; gravMsg = ''; pinta(); },
    semtecla: (b) => { P().tecla(b.dataset.n, ''); pinta(); },
    addap: (b) => abrirAparelhos(b),
    tirarap: (b) => { const a = b.dataset.d, n = E().travas[a]; if (!n) return; if (a === P().saida()) saidaMudou = true; P().travar(a, ''); pinta();
      aviso(`“${P().curto(a)}” não usa mais “${n}”`, () => { if (a === P().saida()) saidaMudou = true; P().travar(a, n); pinta(); }); },
    addprog: () => { escolhendo = true; progs = null; pinta(); verEsc(); if (App.motor.conectado) App.motor.enviar({ tipo: 'programas?' }); },
    fimprog: () => { escolhendo = false; pinta(); },
    procurar: () => App.motor.enviar({ tipo: 'programa-procurar' }),
    poeprog: (b) => { const p = (progs || []).find((x) => x.x === b.dataset.x); if (p) porPrograma(p); },
    tirarprog: (b) => { const x = b.dataset.x, r = E().programas[x]; if (!r) return; P().programa(x, null); pinta();
      aviso(`“${r.nome || x}” não troca mais o preset`, () => { P().programa(x, r); pinta(); }); },
  };
  // sections: the page slides in from the side of its tab (250 ms, GOSTOS motion)
  const setAba = (a) => { if (!veu || a === aba || renome || !ORD.includes(a)) return; fecharMenu(); gravando = false; gravN = ''; escolhendo = false;
    // the "apply on select" preview is dropped when leaving the list (same as Cancel): the sound before comes back
    if (aba === 'presets' && vivoMudou) { if (!saidaMudou && E().alvo === alvoAntes && antes) P().voltar(antes); vivoMudou = false; }
    if (aba === 'aq') App.aq?.soltar();   // AutoEQ heard but not applied goes back, same as its Cancel
    const dir = ORD.indexOf(a) > ORD.indexOf(aba); aba = a; veu.dataset.aba = a; veu.style.setProperty('--ac', COR[a]);
    veu.querySelectorAll('.p-nav button').forEach((b) => { const on = b.dataset.sec === a; b.classList.toggle('on', on); b.setAttribute('aria-selected', on); });
    veu.querySelectorAll('[data-pag]').forEach((p) => { p.hidden = p.dataset.pag !== a; });
    const d = pag(a); d.classList.remove('p-sl-e', 'p-sl-d'); void d.offsetWidth; d.classList.add(dir ? 'p-sl-d' : 'p-sl-e');
    if (a === 'aq') montarAq(); else pinta();
    if (a === 'presets') ver(); };
  // AutoEQ section = the AutoEQ sheet built inside the page (autoeq.js AQ.abrir host mode): Cancel/Esc there closes this window,
  // applying or removing shows the section again with the new state
  const montarAq = () => App.aq?.abrir(undefined, pag('aq'), (r) => { if (!veu) return; if (r === 'fechar') return fechar(); if (aba === 'aq') montarAq(); });
  const verEsc = () => requestAnimationFrame(() => veu?.querySelector('.p-esc')?.scrollIntoView({ block: 'nearest', behavior: 'smooth' }));   // the picker opens below the fold
  const porPrograma = (p) => { if (p.ico && p.arq) icones[p.arq] = p.ico;
    const n = existe(sel) ? sel : P().fabrica()[0];
    P().programa(p.x, { p: n, nome: p.nome, arq: p.arq || '' }); escolhendo = false; pinta();
    aviso(`Com “${p.nome}” aberto, o FAH usa “${n}”`); };
  const pararTecla = () => { if (!gravando) return; gravando = false; gravTxt = ''; gravMsg = ''; if (veu) pinta(); gravN = ''; };
  // a key while recording: modifiers alone show what is held; a combo the Settings hotkeys use is refused (recording goes on)
  const gravarTecla = (e) => { const T = App.teclas; if (!T || e.key === 'Escape') return pararTecla();
    const m = T.mods(e), k = T.tecla(e.code);
    if ((e.key === 'Delete' || e.key === 'Backspace') && !m.length) { P().tecla(gravN, ''); return pararTecla(); }
    if (!k) { gravTxt = m.length ? m.join(' + ') + ' + …' : ''; return pinta(); }
    if (!m.length) { gravMsg = 'Use Ctrl, Alt, Shift ou Win junto com a tecla.'; gravTxt = ''; return pinta(); }
    const t = [...m, k].join(' + '), g = App.estado.cfg?.atalhos || {}, dono = Object.keys(g).find((x) => g[x] === t);
    if (dono) { gravMsg = `${t} já é o atalho “${T.NOMES[dono] || dono}” dos Ajustes. Escolha outras.`; gravTxt = ''; return pinta(); }
    const n = gravN, de = P().tecla(n, t); pararTecla(); if (de) aviso(`${t} saiu do “${de}” e agora troca para “${n}”`); };
  // file: the host's save window ('salvararquivo' -> 'arquivosalvo'); plain browser = a download
  const exportar = (ns, nome) => { if (!ns.length) return aviso('Você ainda não tem presets seus para exportar.'); const t = P().exportar(ns);
    if (App.motor.conectado) return App.motor.enviar({ tipo: 'salvararquivo', nome, texto: t });
    const a = document.createElement('a'); a.href = URL.createObjectURL(new Blob([t], { type: 'application/json' })); a.download = nome + '.fahpreset'; a.click(); setTimeout(() => URL.revokeObjectURL(a.href), 1000); };
  // FAH preset files (.fahpreset) or a Peace / Equalizer APO text (App.eqImportar, same as Settings)
  const importar = () => { const i = document.createElement('input'); i.type = 'file'; i.accept = '.fahpreset,.json,.txt';
    i.onchange = async () => { const f = i.files[0]; if (!f || !veu) return; const txt = await f.text(); if (!veu) return;
      if (/^\s*\{/.test(txt)) { const r = P().importar(txt); if (r.erro) return aviso(r.erro);
        if (r.nomes.length) { sel = r.nomes[0]; busca(''); pinta(); ver(); }
        return aviso(r.nomes.length ? `${r.nomes.length === 1 ? `Importei “${r.nomes[0]}”` : `Importei ${r.nomes.length} presets`}${r.iguais ? `. ${r.iguais} já ${r.iguais > 1 ? 'estavam' : 'estava'} aqui` : ''}`
          : r.iguais ? 'Esses presets já estavam aqui.' : 'Não achei presets que o FAH consiga usar nesse arquivo.'); }
      const ja = new Set(P().meus()), msg = App.eqImportar ? App.eqImportar(txt, f.name.replace(/\.[^.]+$/, '')) : '', novo = P().meus().find((n) => !ja.has(n));
      if (!novo) return aviso(msg || 'Não consegui ler esse arquivo.');
      sel = novo; busca(''); pinta(); ver(); aviso(`Importei “${novo}” do Peace / Equalizer APO. Ele já está tocando`); };
    i.click(); };
  // name turns into a field: Enter or click outside saves, Esc cancels; a taken name keeps the field open with the reason
  const renomear = (novoAgora) => { if (!E().meus[sel] || renome) return; const h = veu.querySelector('.p-dir h3'); if (!h) return; const n = sel;
    h.insertAdjacentHTML('afterend', `<input class="p-nome" maxlength="32" value="${esc(n)}" spellcheck="false" autocomplete="off" aria-label="Nome do preset">`);
    const c = h.nextElementSibling; h.hidden = true; renome = c; c.focus(); c.select();
    const sub = veu.querySelector('.p-sub'), sub0 = sub.textContent;
    if (novoAgora) { sub.textContent = 'Dê um nome. Enter salva.'; }
    const fim = (ok) => { if (renome !== c) return;
      if (ok) { const e = P().renomear(n, c.value); if (e) { c.classList.add('erro'); sub.textContent = e; sub.classList.add('erro'); c.focus(); return; } sel = c.value.trim() || n; }
      renome = null; document.removeEventListener('pointerdown', fora, true); pinta(); ver(); };
    const fora = (e) => { if (!c.isConnected) return document.removeEventListener('pointerdown', fora, true); if (e.target !== c) fim(true); };
    document.addEventListener('pointerdown', fora, true);
    c.addEventListener('keydown', (e) => { e.stopPropagation(); if (e.key === 'Enter') { e.preventDefault(); fim(true); } if (e.key === 'Escape') { e.preventDefault(); fim(false); } });
    c.addEventListener('input', () => { c.classList.remove('erro'); sub.classList.remove('erro'); sub.textContent = novoAgora ? 'Dê um nome. Enter salva.' : sub0; }); };

  // ---- open / close (closing without "Usar este preset" puts back the sound "apply on select" changed) ----
  // "Cancelar" = back to how the window was when it opened (sound, "apply on select" switch, chosen preset); the window stays open.
  // The X / click outside / Esc close it (same revert for what was only heard)
  const restaurar = () => { if (!veu) return; fecharMenu(); fechaPop(); renome = null; gravando = false; gravN = ''; escolhendo = false;
    if (vivoMudou && !saidaMudou && E().alvo === alvoAntes && antes) P().voltar(antes); vivoMudou = false;
    App.estado.eqpVivo = vivoAntes; veu.querySelector('.p-folha > .a-rod .c-switch')?.classList.toggle('on', vivoAntes);
    if (existe(selAntes)) sel = selAntes; busca(''); pinta(); ver(); };
  const fechar = (ficar) => { if (!veu) return; fecharMenu(); if (renome) { renome = null; } gravando = false; gravN = ''; escolhendo = false; if (aba === 'aq') App.aq?.soltar();
    if (ficar !== true && vivoMudou && !saidaMudou && E().alvo === alvoAntes && antes) P().voltar(antes);   // a lock/program took over meanwhile: that sound stays
    clearTimeout(tAviso); const v = veu; veu = null; v.classList.add('sai'); setTimeout(() => v.remove(), 200);
    App.aq?.tela()?.querySelector('.eqp-bt')?.classList.remove('ab'); };
  App.eqpAbrir = (secIni) => { if (veu || !P()) return; const e = E(); aba = 'presets'; sel = e.preset || (existe(e.ultimo) ? e.ultimo : '') || P().meus()[0] || P().fabrica()[0];
    selAntes = sel; vivoAntes = vivo(); antes = P().foto(); alvoAntes = e.alvo; vivoMudou = false; saidaMudou = false; desfazer = null; gravando = false; escolhendo = false;
    const arqs = Object.values(e.programas || {}).map((r) => r.arq).filter((a) => a && !icones[a]); if (arqs.length && App.motor.conectado) App.motor.enviar({ tipo: 'icones?', arqs });
    App.aq?.tela()?.querySelector('.eqp-bt')?.classList.add('ab'); document.querySelector('.aq-aviso')?.classList.remove('on');
    veu = document.createElement('div'); veu.className = 'a-veu p-veu'; veu.dataset.aba = aba; veu.style.setProperty('--ac', COR.presets);
    const nav = SEC.map(([v, t, c, ic, dica]) => `<button role="tab" data-sec="${v}" style="--sec:${c}" class="${v === aba ? 'on' : ''}" aria-selected="${v === aba}" title="${dica}">${IC[ic]}<span>${t}</span></button>`).join('');
    veu.innerHTML = `<div class="a-folha p-folha" role="dialog" aria-label="Predefinições do equalizador"><nav class="p-nav" role="tablist" aria-label="Seções">${nav}</nav>
      <div class="p-secs"><div class="a-corpo p-corpo" data-pag="presets"><aside class="a-esq p-esq"><div class="a-lista p-lista" role="listbox" aria-label="Presets"></div>
      <div class="a-top">${App.aq.campo('Procurar preset').replace('</label>', `<button class="a-bi a-favs" hidden aria-haspopup="listbox" aria-expanded="false" aria-label="Favoritos" title="Favoritos">${IC.estrela}</button><button class="a-bi" data-a="novo" aria-label="Novo preset" title="Novo preset com o som tocando agora">${IC.mais}</button><button class="a-bi" data-a="importar" aria-label="Importar de um arquivo" title="Importar de um arquivo do FAH (.fahpreset) ou do Peace / Equalizer APO (.txt). Um preset que já está aqui não é duplicado">${IC.desce}</button></label>`)}</div></aside>
      <main class="a-dir p-dir"></main></div>
      <div class="p-aqhost" data-pag="aq" hidden></div></div>
      <footer class="a-rod"><label class="a-vivo" title="Ouça cada preset ao clicar nele. Só fica valendo se clicar em Usar este preset">Aplicar ao selecionar${UI.switch(vivo(), { eqpvivo: 1 })}</label><div class="p-aviso" role="status"></div>
      <button class="aq-b a-canc" data-a="cancelar" title="Desfaz o que você mexeu e volta ao que estava ao abrir esta janela">Cancelar</button><button class="aq-b pri" data-a="usar" title="Enter">Usar este preset</button></footer>
      <button class="p-x" data-a="fechar" aria-label="Fechar" title="Fechar (Esc)"><svg viewBox="0 0 24 24"><path d="M6 6l12 12M18 6 6 18"/></svg></button></div>`;
    document.getElementById('app').append(veu); pinta(); requestAnimationFrame(() => { ver(); veu?.querySelector('.aq-busca input').focus(); });
    veu.querySelector('.aq-busca input').addEventListener('input', () => { fechaPop(); lista(); });
    veu.addEventListener('click', (ev) => { const t = ev.target; if (t === veu) return fechar();
      if (t.closest('.aq-dentro')) return;   // the AutoEQ section handles its own clicks (autoeq.js)
      if (t.closest('.a-favs')) { if (popAberto()) fechaPop(); else menuFav(); return veu.querySelector('.aq-busca input').focus(); }
      const ph = t.closest('.a-pop [data-ph]'); if (ph) { const n = ph.dataset.ph; fechaPop(); busca(''); lista(); return escolher(n); }
      if (popAberto() && !t.closest('.a-pop')) fechaPop();   // a click anywhere else only closes it and goes on
      const sb = t.closest('.p-nav [data-sec]'); if (sb) return setAba(sb.dataset.sec);
      if (t.closest('.p-menu')) { const m = t.closest('[data-m]'); if (!m) return; const pk = menu?._pick; fecharMenu(); return pk ? pk(m.dataset.n) : acoes[m.dataset.m](); }
      if (t.closest('.aq-limpa')) { busca(''); lista(); return veu.querySelector('.aq-busca input').focus(); }
      const fv = t.closest('.p-fav,.a-fav'); if (fv) { const n = fv.dataset.n, er = P().fav(n, !P().favorito(n)); if (er) aviso(er); pinta(); if (popAberto() && favsOk().length) menuFav(); return; }   // star: no selection change
      const it = t.closest('.p-it'); if (it) return escolher(it.dataset.n);
      const a = t.closest('[data-a]'); if (a && acoes[a.dataset.a]) acoes[a.dataset.a](a); });
    // right click on a row chooses it (as in Windows lists) and opens its menu; on the title, the menu of the chosen one
    veu.addEventListener('contextmenu', (ev) => { const t = ev.target; if (t.closest('input,textarea,.p-menu,.aq-dentro')) return; ev.preventDefault(); engole = false;
      const it = t.closest('.p-it'); if (it) { escolher(it.dataset.n); if (sel === it.dataset.n) abrirMenu(ev.clientX, ev.clientY); return; }
      if (t.closest('.p-cab')) abrirMenu(ev.clientX, ev.clientY); });
    veu.addEventListener('dblclick', (ev) => { if (ev.target.closest('.p-it')) acoes.usar(); else if (ev.target.closest('.p-dir h3')) renomear(); });
    veu.addEventListener('c:mudou', (ev) => { const { valor: v, dados } = ev.detail; if (ev.target.closest?.('.aq-dentro')) return;
      if (dados.eqpvivo) { App.estado.eqpVivo = v; if (v && !tocando(sel)) { P().usar(sel); vivoMudou = true; } else if (!v && vivoMudou && !saidaMudou) { P().voltar(antes); vivoMudou = false; } return pinta(); }
      }); if (secIni && secIni !== 'presets') setAba(secIni); };
  // output switched / a program opened or closed while open: lists and locks follow
  const repinta = () => veu && !renome && requestAnimationFrame(() => veu && pinta());
  ['fah:motor', 'fah:programas', 'fah:eqatalhos'].forEach((t) => addEventListener(t, repinta));
  addEventListener('fah:icones', (e) => { Object.assign(icones, e.detail || {}); repinta(); });
  addEventListener('fah:listaprogramas', (e) => { progs = (e.detail?.itens || []).slice().sort((a, b) => a.nome.localeCompare(b.nome, 'pt-BR')); if (escolhendo && veu) { detalhe(); verEsc(); } });
  addEventListener('fah:programaescolhido', (e) => { if (veu && existe(sel) && e.detail?.x) porPrograma(e.detail); });
  addEventListener('fah:arquivosalvo', (e) => { if (veu) aviso(e.detail?.ok ? `Salvo em “${e.detail.nome}”` : 'Não consegui salvar o arquivo.'); });
  addEventListener('pointerdown', (e) => { if (gravando && !e.target.closest?.('.p-tecla')) pararTecla(); }, true);

  // keys while open: arrows walk the list, Enter uses, Delete deletes (with undo), F2 renames, Esc closes
  addEventListener('keydown', (e) => { if (veu && gravando) { e.preventDefault(); e.stopImmediatePropagation(); return gravarTecla(e); }
    if (!veu || renome || e.target.closest?.('.c-editar')) return;
    if (menu) { e.preventDefault(); e.stopImmediatePropagation(); const k = e.key;   // menu open: its keys only, nothing reaches the list behind
      if (k === 'Escape' || k === 'Tab') return fecharMenu(true);
      if (k === 'Enter' || k === ' ') return document.activeElement?.closest?.('.p-menu [data-m]')?.click();
      if (k === 'F2' || k === 'Delete') { fecharMenu(); if (aba !== 'presets') return; return k === 'F2' ? renomear() : E().meus[sel] && acoes.apagar(); }
      const b = [...menu.querySelectorAll('button')], i = b.indexOf(document.activeElement), d = { ArrowDown: 1, ArrowUp: -1 }[k];
      const j = k === 'Home' ? 0 : k === 'End' ? b.length - 1 : d ? (i + d + b.length) % b.length : -1; if (j >= 0) b[j].focus(); return; }
    if (aba !== 'presets') { if (aba === 'aq') return; if (e.key === 'Escape') { e.preventDefault(); e.stopImmediatePropagation(); fechar(); } return; }   // other sections: only Esc (AutoEQ has its own keys); Enter/arrows act on the focused button
    if (e.key === 'Escape' && popAberto()) { e.preventDefault(); e.stopImmediatePropagation(); return fechaPop(); }   // the favorites pop-up first
    if (e.key === 'ContextMenu' || (e.key === 'F10' && e.shiftKey)) { if (e.target.closest?.('input')) return; e.preventDefault(); e.stopImmediatePropagation(); return menuSel(); }
    if (e.key === 'Escape') { e.preventDefault(); e.stopImmediatePropagation(); return fechar(); }
    const naBusca = e.target.closest?.('.aq-busca');
    if (e.key === 'Enter' && !e.target.closest('button')) { e.preventDefault(); e.stopImmediatePropagation(); return acoes.usar(); }
    if (e.key === 'F2') { e.preventDefault(); e.stopImmediatePropagation(); return renomear(); }
    if (e.key === 'Delete' && !naBusca) { e.preventDefault(); e.stopImmediatePropagation(); if (E().meus[sel]) acoes.apagar(); return; }   // never reaches the band delete behind
    const d = { ArrowDown: 1, ArrowUp: -1 }[e.key]; if (!d) return; e.preventDefault(); e.stopImmediatePropagation();
    const l = [...veu.querySelectorAll('.p-it')].map((x) => x.dataset.n); if (!l.length) return;
    const i = l.indexOf(sel); escolher(l[i < 0 ? 0 : Math.max(0, Math.min(l.length - 1, i + d))]); }, true);
})();
