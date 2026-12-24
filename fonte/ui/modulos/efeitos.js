// Estéreo+ (Som): module entry (no screen of its own; the switch is the Início tile, estereo.js) + the "7.1 is on" test it uses.
const Efx = (() => {
  App.estado.ligado = App.estado.ligado || {};
  const s71 = () => App.estado.ligado.som71 !== false;
  App.modulo({ id: 'efeitos', lado: 'som', ordem: 3, nome: 'Estéreo+', icone: 'efeitos', desc: 'Abre o som no fone.',
    previa: () => `<svg viewBox="0 0 300 100"><path d="M20 50 Q75 10 150 50 T280 50" fill="none" stroke="var(--ac)" stroke-width="3"><animate attributeName="d" dur="2.4s" repeatCount="indefinite"
      values="M20 50 Q75 10 150 50 T280 50;M20 50 Q75 90 150 50 T280 50;M20 50 Q75 10 150 50 T280 50"/></path></svg>` });

  return { s71 };
})();
