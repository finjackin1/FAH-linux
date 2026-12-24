// Module: mic equalizer (Mic). Same EQ screen as Som (App.criaEq) + voice presets + voice tools panel.
App.modulo({ id: 'eqmic', lado: 'mic', ordem: 3, semChave: true,nome: 'Equalizador', icone: 'eq', desc: 'Deixa a voz mais clara ou mais grave.', previa: () => App.prev.curva() });

(() => {
  const css = `
  .vm{display:flex;flex-direction:column;gap:14px;min-height:0}.vm>.painel{flex:1}
  .vm .rot{display:flex;justify-content:space-between;font-size:12px;color:var(--fg2)}.vm .c-medidor{margin:4px 0 10px}
  .vm .c-linha.lg .c-slider{flex:none;align-self:stretch;margin:4px 11px 8px}`;
  document.head.insertAdjacentHTML('beforeend', `<style>${css}</style>`);
  const PRESETS = { Plano: [0, 0, 0, 0, 0, 0, 0, 0, 0, 0], 'Voz clara': [-6, -4, -2, 0, 1, 2, 4, 4, 2, 0], 'Voz de rádio': [-8, -2, 3, 2, 0, 1, 3, 2, -2, -6],
    'Mais grave': [2, 4, 4, 2, 0, -1, 0, 0, 0, -1], 'Tirar abafado': [-4, -2, -3, -4, -2, 1, 3, 3, 2, 1], 'Microfone barato': [-10, -6, -1, 1, 2, 3, 2, 1, -1, -4] };
  App.presetsMic = PRESETS;   // mic profiles (dados/perfis-mic.js) pick one of these
  // 11/12: voice volume and leveling moved into "Cancelar ruído" (automatic); old comp / ganho / alvo keys are dropped
  const S = (App.estado.vm = App.estado.vm || { corte: 1, sss: 40 });
  delete S.comp; delete S.ganho; delete S.alvo;
  let aba = 'tom';   // right panel tab, this session only

  App.criaEq({ id: 'eqmic', chave: 'eqmic', presets: PRESETS, padrao: 'Voz clara',
    extra: (anima) => `<div class="abas">${UI.segmento([['tom', 'Tom'], ['voz', 'Voz']], aba, { campo: 'vmaba' })}</div><div class="vm">
      <div class="painel ${anima ? 'entra' : ''}" style="animation-delay:.12s"><h4>Ferramentas de voz</h4>
        ${UI.linha('<span title="Tira zumbido e batida na mesa">Cortar graves</span>', UI.switch(S.corte, { vm: 'corte' }))}
        ${UI.linha('<span title="Suaviza o S chiado">Suavizar o "S"</span>', UI.slider(S.sss, { vm: 'sss', padrao: 40 }))}</div></div>`,
    liga(el) {
      el.addEventListener('c:mudou', (e) => { const { dados, valor } = e.detail; if (dados.vm) S[dados.vm] = valor; if (dados.campo === 'vmaba') aba = valor; });
    } });
})();
