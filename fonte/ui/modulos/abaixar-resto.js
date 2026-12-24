// Module: "Abaixar o resto" (Mic): while you speak, the other programs' volume goes down; back after you stop. Engine: FAH\MotorDucking.cs.
// State "ducking" {db: -6|-12|-20, fora: [program names never lowered]}; switch ligado.ducking (off by default).
App.modulo({ id: 'ducking', lado: 'mic', ordem: 5, nome: 'Abaixar o resto', icone: 'abaixa', desc: 'Baixa música e jogo enquanto você fala.',
  previa: () => `<svg viewBox="0 0 300 100" preserveAspectRatio="none"><path d="M0 30 H110 L130 70 H200 L230 30 H300" fill="none" stroke="var(--fg3)" stroke-width="3"/>
    <rect x="125" y="78" width="80" height="10" rx="5" fill="var(--ac)"><animate attributeName="opacity" values=".3;1;1;.3" dur="2.4s" repeatCount="indefinite"/></rect></svg>` });

(() => {
  const L = (App.estado.ligado = App.estado.ligado || {});
  if (L.ducking === undefined) L.ducking = false;
  const PADRAO = ['Discord', 'Teams', 'Zoom', 'Telegram', 'WhatsApp'];
  const S = (App.estado.ducking = Object.assign({ db: -12, fora: PADRAO.slice() }, App.estado.ducking));
  const css = `
  .dk{display:grid;grid-template-columns:1fr 1fr;gap:16px;min-height:0}
  .dk .esq{display:flex;flex-direction:column;gap:16px}.dk .esq>.painel:last-child{flex:1}
  .dk .fora{display:flex;flex-wrap:wrap;gap:8px;align-content:flex-start}
  .dk .fora span{display:inline-flex;align-items:center;gap:6px;background:var(--controle);border-radius:20px;padding:6px 8px 6px 12px;font-size:13px;animation:entra .35s var(--curva) backwards}
  .dk .fora button{border:0;background:none;color:var(--fg2);cursor:pointer;width:20px;height:20px;border-radius:50%;display:grid;place-items:center;padding:0;font-size:14px;transition:.15s}
  .dk .fora button:hover{background:var(--perigo);color:#fff}
  .dk .add{display:flex;gap:8px;margin-top:12px}
  .dk .add input{flex:1;min-width:0;border:1.5px solid var(--controle-forte);background:var(--controle);color:var(--fg);font:500 13px var(--fonte);padding:8px 12px;border-radius:8px;outline:0}
  .dk .add input:focus{border-color:var(--ac)}
  .dk .add button,.dk .rest{border:0;background:var(--controle);color:var(--fg);font:500 13px var(--fonte);padding:8px 14px;border-radius:8px;cursor:pointer;transition:background .15s}
  .dk .add button:hover,.dk .rest:hover{background:var(--controle-forte)}
  .dk .graf{position:relative;height:96px;border-radius:var(--r-med);background:rgba(0,0,0,.25);overflow:hidden}
  .dk .graf svg{position:absolute;inset:0;width:100%;height:100%}
  .dk .graf path{transition:d .3s var(--curva)}
  .dk .rot{display:flex;justify-content:space-between;font-size:12px;color:var(--fg2);margin-top:8px}`;
  document.head.insertAdjacentHTML('beforeend', `<style>${css}</style>`);
  const q = (t) => String(t ?? '').replace(/[&<>"]/g, (c) => `&#${c.charCodeAt(0)};`);
  const curva = (db) => { const y = 20 + (-db / 20) * 56; return `M0 20 H80 L100 ${y} H240 L290 20 H400`; };

  App.detalhe({ id: 'ducking', montar(el) {
    el.innerHTML = `<div class="dk"><div class="esq">
      <div class="painel entra"><h4>Quanto abaixar</h4>
        ${UI.linha('<span data-dica="Quanto abaixar|Quanto os outros programas baixam enquanto você fala. -12 dB = mais ou menos um quarto do volume.">Volume dos outros</span>', UI.segmento([[-6, '-6 dB'], [-12, '-12 dB'], [-20, '-20 dB']], S.db, { dk: 'db' }))}
        <div class="graf" data-dica="Como fica|Você começa a falar: o resto baixa rápido. Parou por quase 1 segundo: volta devagar."><svg viewBox="0 0 400 96" preserveAspectRatio="none">
          <rect x="100" y="84" width="140" height="6" rx="3" fill="var(--ac)" opacity=".8"/><path data-dk="curva" d="${curva(S.db)}" fill="none" stroke="var(--fg)" stroke-width="2.5"/></svg></div>
        <div class="rot"><span>Música e jogo</span><span>Você falando</span></div></div>
      <div class="painel entra" style="animation-delay:.06s"><h4>Segurança</h4>
        <div class="rot" style="margin:0;font-size:13px;color:var(--fg2);line-height:1.5">Se você mexer no volume de um programa enquanto ele está baixo, o seu valor fica. Ao desligar ou fechar o FAH, tudo volta ao volume de antes.</div></div></div>
      <div class="painel entra" style="animation-delay:.12s"><h4>Programas que não abaixam</h4>
        <div class="fora" data-dk="fora"></div>
        <div class="add"><input data-dk="nome" placeholder="Nome do programa (ex.: Spotify)" spellcheck="false" data-dica="Adicionar programa|Escreva o nome do programa como aparece no Gerenciador de Tarefas e aperte Enter"><button data-dk="mais" data-dica="Adicionar|Este programa nunca abaixa">Adicionar</button></div>
        <div class="rot"><span>Chamadas ficam fora por padrão</span><button class="rest" data-dk="padrao" data-dica="Voltar ao padrão|Volta a lista para Discord, Teams, Zoom, Telegram e WhatsApp">Voltar ao padrão</button></div></div></div>`;
    const lista = el.querySelector('[data-dk=fora]'), nome = el.querySelector('[data-dk=nome]');
    const pinta = () => { lista.innerHTML = S.fora.map((n) => `<span data-dica="${q(n)}|Nunca abaixa">${q(n)}<button data-tira="${q(n)}" data-dica="Tirar|${q(n)} passa a abaixar também" aria-label="Tirar ${q(n)}">✕</button></span>`).join(''); };
    const poe = () => { const n = nome.value.trim().replace(/\.exe$/i, ''); if (!n) return; if (!S.fora.some((x) => x.toLowerCase() === n.toLowerCase())) S.fora = [...S.fora, n]; nome.value = ''; pinta(); };
    pinta();
    nome.addEventListener('keydown', (e) => { e.stopPropagation(); if (e.key === 'Enter') poe(); });
    el.addEventListener('click', (e) => { const t = e.target.closest('[data-tira]');
      if (t) { S.fora = S.fora.filter((x) => x !== t.dataset.tira); pinta(); }
      if (e.target.closest('[data-dk=mais]')) poe();
      if (e.target.closest('[data-dk=padrao]')) { S.fora = PADRAO.slice(); pinta(); } });
    el.addEventListener('c:mudou', (e) => { const { dados, valor } = e.detail; if (dados.dk === 'db') { S.db = +valor; el.querySelector('[data-dk=curva]').setAttribute('d', curva(S.db)); } });
  } });
})();
