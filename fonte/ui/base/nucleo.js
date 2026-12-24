// Core: registries + navigation. Screens, modules, sides and dock items register here;
// nothing else knows about each other. (Later in C#: same idea, each module = 1 .dll.)
const App = (() => {
  const lados = [], modulos = [], telas = {}, dock = [], detalhes = {}, estado = {};
  let atual = null, ultima = null;
  const $ = (s, r = document) => r.querySelector(s);

  const App = {
    estado, $,
    // device side (Som, Microfone, ... more later)
    lado(def) { lados.push(def); },
    lados: () => lados,
    ladoPor: (id) => lados.find((l) => l.id === id),
    // feature module: { id, lado, nome, icone, desc, previa(), ordem }
    modulo(def) { modulos.push(def); modulos.sort((a, b) => (a.ordem ?? 50) - (b.ordem ?? 50)); },
    modulosDo: (lado) => modulos.filter((m) => m.lado === lado),
    // module detail screen (opens when the card is clicked): { id, montar(el, voltarAoLado), aoSair? }
    detalhe(def) { detalhes[def.id] = def; },
    detalhePor: (id) => detalhes[id],
    // screen: { id, classe, montar(el, params), aoMostrar?(el, params), aoSair?(destino) }
    tela(def) { telas[def.id] = def; },
    // dock item: { id, icone | html(), dica, tela | acao, ordem, classe()?, dicaViva()?, aceso()? } (aceso: lit icon for overlays opened by acao; cobre()?: overlay really on top, when aceso also means running in the background) (html/classe/dicaViva: toggles like "7.1")
    dock(def) { dock.push(def); dock.sort((a, b) => (a.ordem ?? 50) - (b.ordem ?? 50)); },

    // draws the screen on view again from the current state (Ctrl+Z / Ctrl+Y put the values back; no flight from a card)
    redesenhar() { if (ultima) { const p = { ...ultima.params }; delete p.origem; App.ir(ultima.id, p); } },
    ir(id, params = {}) {
      const t = telas[id]; if (!t) return;
      ultima = { id, params };
      if (atual && atual !== t) { atual.el.classList.add('fora'); atual.aoSair?.(id); }
      if (!t.el) { t.el = document.createElement('section'); t.el.className = 'tela fora ' + (t.classe || ''); $('#palco').append(t.el); }
      t.montar(t.el, params);
      requestAnimationFrame(() => { if (atual === t) t.el.classList.remove('fora'); });
      atual = t; estado.tela = id; App.desenharDock();
    },
    voltar() { App.ir('inicio'); },

    // Shared side (13/12, user): Início and Equalizador follow the same Som | Mic toggle. A click on another tab enters it on the last side,
    // a second click on the same button swaps the side (event 'fah:vista' = screens redraw / slide). Each side keeps its own color (--som orange, --mic blue).
    // 14/12 (user): the sides are INDIVIDUAL: the effect tab ('inicio') and the Equalizador tab ('eq') each keep their own side; changing one never moves the other.
    vista: {
      por: { inicio: 'som', eq: 'som' },
      get atual() { return App.vista.por[App.estado.tela === 'modulo' ? 'eq' : 'inicio']; },   // side of the tab on screen
      nome: (l = App.vista.atual) => (l === 'mic' ? 'Mic' : 'Som'),
      outro: (aba = App.estado.tela === 'modulo' ? 'eq' : 'inicio') => (App.vista.por[aba] === 'som' ? 'mic' : 'som'),
      troca(aba = App.estado.tela === 'modulo' ? 'eq' : 'inicio') { const de = App.vista.por[aba]; App.vista.por[aba] = App.vista.outro(aba); App.desenharDock();
        dispatchEvent(new CustomEvent('fah:vista', { detail: { lado: App.vista.por[aba], de, aba } })); },
    },

    // drawn once; then only the lit item changes (CSS animates the bar above it and the color)
    desenharDock() {
      const el = $('#dock'), sobre = dock.some((d) => (d.cobre ? d.cobre() : d.aceso && d.aceso())), liga = (d) => (d.aceso ? d.aceso() : !sobre && estado.tela === d.tela);   // an open overlay (Bancada) is the only lit nav item
      const lit = (d) => !!(d.ativo && d.ativo(App.vista.por[d.id]));   // 14/12 (user): the tab stays lit (side color) while its effect/EQ is active, from the first draw
      const lado = (d) => App.vista.por[d.id], rot = (d) => (d.rotulo ? d.rotulo(lado(d)) : `${d.curto || d.dica}${d.lado && !d.semLado ? `<span class="ld"> · ${App.vista.nome(lado(d))}</span>` : ''}`), cor = (d) => (d.lado ? `--dc:var(--${lado(d)})` : '');
      if (el.children.length !== dock.length) {
        el.innerHTML = dock.map((d) => `<button data-dock="${d.id}" ${d.dicaViva || (d.curto && d.curto !== d.dica) ? `data-dica="${d.dicaViva ? d.dicaViva() : d.dica}"` : ''} aria-label="${d.dica}" style="${cor(d)}" data-lado="${d.lado ? lado(d) : ''}" class="${liga(d) ? 'on' : ''} ${lit(d) ? 'lit' : ''} ${d.classe ? d.classe() : ''}"><i class="ic">${d.html ? d.html(lado(d)) : UI.ico(d.icone)}</i><small class="dn">${rot(d)}</small></button>`).join('');
        return;
      }
      for (const d of dock) { const b = el.querySelector(`[data-dock="${d.id}"]`); if (!b) continue; b.classList.toggle('on', !!liga(d)); b.classList.toggle('lit', lit(d));
        if (d.dicaViva) b.dataset.dica = d.dicaViva();
        if (d.lado && b.dataset.lado !== lado(d)) { b.dataset.lado = lado(d); b.style.setProperty('--dc', `var(--${lado(d)})`);
          b.querySelector('.dn').innerHTML = rot(d); if (d.html) b.querySelector('.ic').innerHTML = d.html(lado(d)); b.querySelector('.ld')?.animate([{ opacity: 0, transform: 'translateY(4px)' }, { opacity: 1, transform: 'none' }], { duration: 150, easing: 'ease-out' }); } }
    },
    iniciar(id) {
      $('#dock').addEventListener('click', (e) => { const b = e.target.closest('[data-dock]'); if (!b) return;
        const d = dock.find((x) => x.id === b.dataset.dock), sobre = dock.some((x) => x.cobre && x.cobre());   // overlay on top (3D space): a screen item just goes to that screen
        d.acao ? d.acao(e) : App.ir(!sobre && estado.tela === d.tela && d.tela !== 'inicio' ? 'inicio' : d.tela); });
      addEventListener('keydown', (e) => { if (e.key === 'Escape' && estado.tela !== 'inicio') App.voltar(); });
      App.ir(id);
    },
  };
  return App;
})();
