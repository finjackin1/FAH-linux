// Title bar (house pattern): drag area + cells right->left [close 40][maximize 34][minimize 34], full bar height.
// Close: click = hide to tray, HOLD 1 s = quit (fill grows from center, white icon). Tip after 0.6 s rest.
// Maximize: click = full screen/back, HOLD 1 s = swap size Máx. 1440x810 / Mín. 1080x608 (FCC pattern; layout zooms to fit).
(() => {
  const wv = window.chrome && chrome.webview, manda = (tipo) => wv && wv.postMessage({ tipo });
  const IC = { min: '<path d="M3 8h10"/>', max: '<rect x="3.5" y="3.5" width="9" height="9" rx="1"/>',
    rest: '<rect x="3.5" y="5.5" width="7" height="7" rx="1"/><path d="M5.5 5.5v-2h7v7h-2"/>', fechar: '<path d="M4 4l8 8M12 4l-8 8"/>' };
  const svg = (k) => `<svg viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.3" stroke-linecap="round">${IC[k]}</svg>`;
  const b = document.createElement('header'); b.className = 'barra'; b.id = 'barra';
  b.innerHTML = `<div class="b-arrasta"><span class="b-nome">FAH</span></div>
    <div class="b-fx" id="b-fx" hidden></div>
    <button class="b-cel" id="b-min" data-dica="MINIMIZAR|Clique: esconde na barra de tarefas">${svg('min')}</button>
    <button class="b-cel b-max" id="b-max" data-dica="MAXIMIZAR|Clique: tela cheia ou volta ao tamanho|Segure 1 s: troca entre Máx. 1440 × 810 e Mín. 1080 × 608">${svg('max')}<i class="b-enche"></i></button>
    <button class="b-cel b-fechar" id="b-fechar" data-dica="FECHAR|Clique: esconde perto do relógio, o som continua|Segure 1 s: sai do FAH">${svg('fechar')}<i class="b-enche"></i></button>`;
  document.getElementById('app').prepend(b);
  const arr = b.querySelector('.b-arrasta');
  arr.addEventListener('mousedown', (e) => { if (e.button === 0 && e.detail === 1 && !e.target.dataset.ht) manda('arrastar'); });
  arr.addEventListener('dblclick', (e) => { if (!e.target.dataset.ht) manda('maximizar'); });
  b.querySelector('#b-min').onclick = () => manda('minimizar');
  const mx = b.querySelector('#b-max');
  // 25/11: left/right/bottom resize = Windows' own invisible borders OUTSIDE the page (JanelaSemMoldura.cs), nothing over the page.
  // Top edge (the page's top is the window's top) = 5 physical px strip inside the drag area only (never over the caption buttons
  // or over anything opened above the bar), top-left corner 10 px; off when maximized
  const ED = { n: 12, no: 13 };
  const bordas = Object.keys(ED).map((k) => { const i = document.createElement('i'); i.className = 'redim r-' + k; i.dataset.ht = ED[k]; arr.append(i); return i; });
  const espessura = () => document.documentElement.style.setProperty('--redim', 5 / devicePixelRatio + 'px'); espessura(); addEventListener('resize', espessura);
  bordas.forEach((i) => i.addEventListener('pointerdown', (e) => { if (e.button === 0 && wv) { e.preventDefault(); e.stopPropagation(); wv.postMessage({ tipo: 'redim', ht: +i.dataset.ht }); } }));
  addEventListener('fah:janela', (e) => { bordas.forEach((i) => { i.hidden = !!e.detail.max; }); mx.firstElementChild.outerHTML = svg(e.detail.max ? 'rest' : 'max'); if (e.detail.tam) App.estado.tam = e.detail.tam; });
  // hold 1 s = long action, release early = click action
  const segurar = (f, clique, longo) => { let t0 = 0, tm = 0;
    const limpa = () => f.classList.remove('segura');
    const solta = (cancela) => { clearTimeout(tm); limpa(); if (!cancela && t0) clique(); t0 = 0; };
    f.addEventListener('pointerdown', (e) => { if (e.button !== 0) return; f.setPointerCapture(e.pointerId); t0 = 1; f.classList.add('segura');
      // 25/11: the fill is a CSS transition (1 s); the action waits 0.25 s more so the full frame is really on screen before the window goes
      tm = setTimeout(() => { t0 = 0; tm = setTimeout(() => { longo(); tm = setTimeout(limpa, 400); }, 250); }, 1000); });
    f.addEventListener('pointerup', () => t0 && solta(false));
    f.addEventListener('pointercancel', () => solta(true));
    f.addEventListener('keydown', (e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); clique(); } }); };
  segurar(mx, () => manda('maximizar'), () => manda('tamanho'));
  segurar(b.querySelector('#b-fechar'), () => manda('esconder'), () => manda('sair'));
  // tip after resting 0.6 s
  const dica = document.createElement('div'); dica.className = 'b-dica'; document.body.append(dica); let td = 0;
  // delegated (14/12): the Início buttons in #b-fx are redrawn often, so the tip follows whatever [data-dica] is under the pointer
  let sobre = null;
  const fecha = () => { clearTimeout(td); dica.classList.remove('on'); };
  b.addEventListener('mouseover', (e) => { const el = e.target.closest('[data-dica]'); if (el === sobre) return; fecha(); sobre = el; if (!el) return;
    td = setTimeout(() => { if (!el.isConnected) return; const [t, ...l] = el.dataset.dica.split('|');
      dica.innerHTML = `<b>${t}</b>${l.map((x) => `<span>${x}</span>`).join('')}`; const r = el.getBoundingClientRect();
      dica.style.top = r.bottom + 6 + 'px'; dica.style.right = Math.max(6, innerWidth - r.right) + 'px'; dica.classList.add('on'); }, 600); });
  b.addEventListener('mouseleave', () => { sobre = null; fecha(); });
  b.addEventListener('pointerdown', fecha);
})();
