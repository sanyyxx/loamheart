// Звук превью: Web Audio для эффектов, <audio> для музыки и фона.
// Список файлов — sfx/manifest.js (window.SFX), его пишет Tools/gen_audio.py из скачанных паков.
// Нет манифеста — игра просто молчит, ничего не ломается.
'use strict';
const AUD = (() => {
  const M = window.SFX || {events: {}, music: {}, amb: {}};
  let ctx = null, master = null, bus = null;
  const buf = {}, last = {}, lastT = {};
  const vol = {sfx: .8, mus: .6};
  const tracks = {music: null, amb: null}; // {name, el}
  let want = {music: null, amb: null};

  function unlock() {
    if (ctx) { if (ctx.state === 'suspended') ctx.resume(); return; }
    const AC = window.AudioContext || window.webkitAudioContext;
    if (!AC) return;
    ctx = new AC();
    master = ctx.createGain(); master.connect(ctx.destination);
    bus = ctx.createGain(); bus.gain.value = vol.sfx; bus.connect(master);
    for (const k of ['music', 'amb']) if (want[k]) set(k, want[k], .8);
  }
  for (const ev of ['pointerdown', 'keydown']) addEventListener(ev, unlock, {capture: true, passive: true});

  function load(f) {
    if (!buf[f]) buf[f] = fetch(f).then(r => r.arrayBuffer()).then(a => ctx.decodeAudioData(a)).catch(() => null);
    return buf[f];
  }

  // name — событие из манифеста; o.x — точка в мире (панорама), o.v — громкость, o.p — высота тона
  function play(name, o = {}) {
    const e = M.events[name];
    if (!e || !ctx || vol.sfx <= 0) return;
    const now = ctx.currentTime;
    if (lastT[name] !== undefined && now - lastT[name] < (e.gap || .03)) return;
    lastT[name] = now;
    let i = Math.floor(Math.random() * e.files.length);
    if (e.files.length > 1 && i === last[name]) i = (i + 1) % e.files.length;
    last[name] = i;
    load(e.files[i]).then(b => {
      if (!b) return;
      const s = ctx.createBufferSource(); s.buffer = b;
      const [p0, p1] = e.pitch || [.95, 1.05];
      s.playbackRate.value = (o.p || 1) * (p0 + Math.random() * (p1 - p0));
      const g = ctx.createGain(); g.gain.value = (e.vol || .8) * (o.v ?? 1);
      let out = g;
      if (o.pan !== undefined && ctx.createStereoPanner) { const pn = ctx.createStereoPanner(); pn.pan.value = Math.max(-1, Math.min(1, o.pan)); g.connect(pn); out = pn; }
      s.connect(g); out.connect(bus); s.start();
    });
  }

  // музыка и фон: плавная смена дорожки
  function fadeTo(el, to, sec, done) {
    const from = el.volume, t0 = performance.now();
    clearInterval(el._fade);
    el._fade = setInterval(() => {
      const k = Math.min(1, (performance.now() - t0) / (sec * 1000));
      el.volume = Math.max(0, Math.min(1, from + (to - from) * k));
      if (k >= 1) { clearInterval(el._fade); if (done) done(); }
    }, 40);
  }
  function level(kind) { return kind === 'music' ? vol.mus : vol.mus * .8 * (M.ambVol || 1); }
  function set(kind, name, sec = 2) {
    want[kind] = name;
    if (!ctx) return; // до первого нажатия браузер всё равно не даст играть
    const cur = tracks[kind];
    if (cur && cur.name === name) return;
    if (cur) { const el = cur.el; fadeTo(el, 0, sec, () => { el.pause(); el.src = ''; }); }
    tracks[kind] = null;
    const src = (kind === 'music' ? M.music : M.amb)[name];
    if (!name || !src) return;
    const el = new Audio(src); el.loop = true; el.volume = 0;
    el.play().then(() => fadeTo(el, level(kind), sec)).catch(() => {});
    tracks[kind] = {name, el};
  }

  return {
    play, unlock,
    music: (n, sec) => set('music', n, sec),
    amb: (n, sec) => set('amb', n, sec),
    setVolume(kind, v) {
      vol[kind] = v;
      if (kind === 'sfx' && bus) bus.gain.value = v;
      if (kind === 'mus') for (const k of ['music', 'amb']) if (tracks[k]) { clearInterval(tracks[k].el._fade); tracks[k].el.volume = level(k); }
    },
    get ready() { return Object.keys(M.events).length > 0; },
  };
})();
