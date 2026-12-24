// Ready mic profiles (not the voice-effect presets of "Alterar voz"). One click writes vm and the mic EQ preset and turns
// "Cancelar ruído" on (it cleans and levels by itself, no level to pick). State "micperfil" = name; any control moved afterwards = "Personalizado".
// 11/12: "Reforçar voz" and the voice volume / leveling knobs are gone (inside "Cancelar ruído" now).
(() => {
  const P = [
    { n: 'Natural', d: 'Voz como ela é', vm: { corte: 1, sss: 30 }, eq: 'Plano' },
    { n: 'Podcast', d: 'Voz cheia e constante', vm: { corte: 1, sss: 50 }, eq: 'Voz clara' },
    { n: 'Rádio', d: 'Voz bem nivelada e na frente', vm: { corte: 1, sss: 50 }, eq: 'Voz de rádio' },
    { n: 'Ambiente barulhento', d: 'Voz clara e firme no meio do barulho', vm: { corte: 1, sss: 40 }, eq: 'Voz clara' },
    { n: 'Fone sem fio', d: 'Voz menos abafada de fone Bluetooth', vm: { corte: 1, sss: 30 }, eq: 'Tirar abafado' },
  ];
  const S = App.estado;
  const VM = ['corte', 'sss'];
  const b = (v) => (v === true || v === 1 ? 1 : v === false || v === 0 ? 0 : v);
  // a profile still holds while every value it sets is unchanged
  const bate = (p) => {
    const m = S.vm || {}, e = S.eqmic || {}, lig = S.ligado || {};
    if (lig.ruido === false) return false;
    if (VM.some((k) => b(m[k]) !== b(p.vm[k]))) return false;
    return e.preset === p.eq;
  };
  App.perfisMic = {
    lista: P,
    atual: () => { const p = P.find((x) => x.n === S.micperfil); return p && bate(p) ? p.n : 'Personalizado'; },
    aplicar(n) {
      const p = P.find((x) => x.n === n); if (!p) return;
      S.vm = Object.assign(S.vm || {}, p.vm);
      S.ligado = S.ligado || {}; S.ligado.ruido = true; S.ligado.eqmic = true;
      const g = App.presetsMic?.[p.eq];
      if (g && S.eqmic) Object.assign(S.eqmic, { modo: 'grafico', g: g.slice(), preset: p.eq, pre: 0, bass: 0, treble: 0 });
      S.micperfil = n;
    },
  };
})();
