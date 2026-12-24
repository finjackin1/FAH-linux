// Som 7.1 (29/10): no card of its own. User approved Música + head "2" (h11) + Reforçar voz + Graves no sub as the fixed setup;
// the only controls left are the "7.1" and "3D" switches of the Início Caixas card (modulos/estereo.js; ligado.som71). Engine key stays App.estado.s71 (fonteModulosEspacial).
// Angles, volumes and room = approved "Meu padrão" (backup/padrao-7.1-2026-10-28).
const S71 = (() => {
  const ANG = { FL: -30, C: 0, FR: 30, SR: 100, RR: 145, RL: -145, SL: -100, LFE: null };   // 01/11 night: too lateral (was ±35/±90/±145; cinema ±30/±100/±140, 29/10)
  const FIXO = { perfil: 'Música', sala: 17, auto: false, voz: true, sub: true, ouvido: 'h11' };
  const S = (App.estado.s71 = App.estado.s71 || { mudo: {}, ang: { ...ANG }, vol: Object.fromEntries(Object.keys(ANG).map((k) => [k, 100])) });
  if (S.angV !== 4) { S.ang = { ...ANG }; S.angV = 4; }   // saved older layout -> this one, once
  Object.assign(S, FIXO); delete S.teste;
  S.d3 = true;   // 13/12: 3D is the only space sound left in the UI (7.1 and Estéreo+ left the screen); a saved 7.1 choice becomes 3D
  // 08/11 user UI is fixed: speaker angles/volumes/mutes only change on the Dev screen (dev mode); outside it, always the approved layout
  if (!window.FAH_DEV) { S.ang = { ...ANG }; S.vol = Object.fromEntries(Object.keys(ANG).map((k) => [k, 100])); S.mudo = {}; }
  App.estado.ligado = App.estado.ligado || {};
  const on = () => App.estado.ligado.som71 !== false;

  // ---- 7.1 and 3D are two switches of the Início "Caixas" card (modulos/estereo.js calls alterna); lit = on ----
  const c71 = () => App.estado.cabo71 || {};   // engine: {suporte:false, motivo} = this cable can't take 7.1 (Lite etc.)
  const sem = () => App.cabo.semSom();   // no usable cable at all: dimmed and blocked (a stereo cable keeps 7.1: engine upmixes)
  // 3D beside 7.1: same engine (ligado.som71 on, so every pause rule still works), S.d3 = 8 channels over the ring of 10
  // (Modulo.cs -> Ajustes.Usar91). At most one of 7.1 / 3D / Estéreo+ lit: switching 3D on while 7.1 is lit swaps them, the lit one turns off.
  const BT = { s3d: { d3: true, nome: '3D' } };
  const aceso = (id) => on() && !!S.d3 === BT[id].d3;
  let ultMotivo = '';   // full reason as a toast, once per reason, only while 7.1 is on
  const avisa = () => { const m = !sem() && c71().suporte === false && on() ? String(c71().motivo || '') : ''; if (m && m !== ultMotivo && App.toast) App.toast(m, 6000); ultMotivo = m; };
  addEventListener('fah:cabo71', avisa);
  const muda = (fn) => { fn(); dispatchEvent(new CustomEvent('fah:s71liga', { detail: on() })); avisa(); };
  const desliga = () => { if (on()) muda(() => { App.estado.ligado.som71 = false; }); };
  // switch of one of the two (Início card): lit -> off; off -> on and the other one turns off
  const alterna = (id) => { const d = BT[id];
    if (sem()) { App.toast?.(App.cabo.motivo() + ': o ' + d.nome + ' precisa dele', 4000); return; }
    muda(() => { if (aceso(id)) App.estado.ligado.som71 = false; else { S.d3 = d.d3; App.estado.ligado.som71 = true; } }); };

  return { S, ANG, FIXO, on, aceso, alterna, c71, desliga };
})();
