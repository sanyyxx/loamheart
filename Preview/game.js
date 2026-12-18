'use strict';
// Превью «Корней»: уровень, физика героя (как в PlayerController), враги и босс.
// Координаты — пиксели уровня (100 px = 1 юнит Unity), y растёт вниз, у персонажей точка (x, y) — ступни.

// ================================================================ данные
const CL = window.CLIPS || {}, LV = window.LEVELS || {};
const NAMES = {
  idle: 'Стойка', run: 'Бег', jump_start: 'Толчок', jump_rise: 'Взлёт', jump_apex: 'Верхняя точка', fall: 'Падение',
  land: 'Приземление', wall_slide: 'Скольжение по стене', wall_jump: 'Прыжок от стены', dash: 'Рывок',
  attack_side: 'Удар вперёд (восходящий)', attack_side2: 'Удар вперёд (рубящий, 2-й в связке)', attack_up: 'Удар вверх', attack_down: 'Удар вниз',
  slash: 'Взмах клинка', slash_alt: 'Взмах клинка (обратный)', hit: 'Вспышка попадания',
  hurt: 'Получил урон', heal: 'Лечение', death: 'Гибель',
};
const ENAMES = {idle: 'Покой', walk: 'Шаг', alert: 'Заметил', chase: 'Погоня', hurt: 'Урон', death: 'Гибель', windup: 'Замах',
  shoot: 'Выстрел', roar: 'Рёв', dash_windup: 'Замах рывка', dash: 'Таран', jump_windup: 'Присед', jump: 'Прыжок',
  land: 'Удар о землю', volley_windup: 'Замах залпа'};
const nameOf = n => { const m = n.match(/^(walker|flyer|shooter|boss)_(.+)$/); return m ? ENAMES[m[2]] || m[2] : NAMES[n] || n; };
const dur = n => CL[n].frames / CL[n].fps;
const frameAt = (n, t) => { const m = CL[n], i = Math.floor(t * m.fps); return m.loop ? i % m.frames : Math.min(i, m.frames - 1); };
const sheet = n => `anim/${n}.webp`;
for (const n in CL) new Image().src = sheet(n); // прогрев, чтобы не мигало

function paint(el, n, i, s = 1) {
  const m = CL[n];
  if (!m) return;
  if (el._n !== n || el._s !== s) {
    const w = m.w * s, h = m.h * s;
    Object.assign(el, {_n: n, _s: s, _w: w, _h: h, _i: -1, _px: m.pivotX * w, _py: (1 - m.pivotY) * h});
    el.style.width = w + 'px'; el.style.height = h + 'px';
    el.style.backgroundImage = `url(${sheet(n)})`;
    el.style.backgroundSize = `${m.cols * w}px auto`;
    el.style.transformOrigin = `${el._px}px ${el._py}px`;
  }
  if (el._i !== i) { el._i = i; el.style.backgroundPosition = `${-(i % m.cols) * el._w}px ${-Math.floor(i / m.cols) * el._h}px`; }
}
const place = (el, x, y, sx = 1, rot = 0) => {
  el.style.transform = `translate(${(x - el._px).toFixed(1)}px,${(y - el._py).toFixed(1)}px)${rot ? ` rotate(${rot}deg)` : ''} scaleX(${sx})`;
};

class Spr {
  constructor(parent) { this.el = document.createElement('div'); this.el.className = 'spr'; parent.append(this.el); this.clip = null; this.t = 0; this.speed = 1; }
  play(n, restart = false, speed = 1) { this.speed = speed; if (!CL[n] || (this.clip === n && !restart)) return; this.clip = n; this.t = 0; }
  get done() { return !CL[this.clip].loop && this.t >= dur(this.clip); }
  draw(x, y, face = 1, rot = 0) { if (!this.clip) return; paint(this.el, this.clip, frameAt(this.clip, this.t)); place(this.el, x, y, face, rot); }
}

// ================================================================ сцена
const $ = id => document.getElementById(id);
const screen = $('screen'), stage = $('stage'), world = $('world'), fgl = $('fgl');
const fit = () => { stage.style.transform = `scale(${screen.clientWidth / 1600})`; };
new ResizeObserver(fit).observe(screen); fit();
const mk = (tag, cls, parent) => { const e = document.createElement(tag); if (cls) e.className = cls; parent.append(e); return e; };
const propsEl = mk('div', 'layer', world), entsEl = mk('div', 'layer', world);
const heroSpr = new Spr(world), slashSpr = new Spr(world);
const shotsEl = mk('div', 'layer', world);
const terrainImg = $('terrain'), farImg = $('farImg'), midImg = $('midImg');

const ZONES = {
  roots: {t: 'Тихие Корни', s: 'Первая зона', dust: [54, 240, 255], n: 80, soil: [60, 120, 110], hit: [226, 92, 255]},
  ash: {t: 'Пепельные залы', s: 'Логово Хранителя', dust: [255, 110, 50], n: 120, soil: [140, 60, 40], hit: [255, 120, 40]},
};
const CYAN = [54, 240, 255], WHITE = [235, 252, 255], INK = [10, 14, 20], EMBER = [255, 78, 18], WARM = [255, 190, 90];

// ================================================================ сохранение и настройки
const store = { // в песочнице localStorage может быть закрыт — тогда просто без сохранений
  get(k) { try { return JSON.parse(localStorage.getItem(k)); } catch (e) { return null; } },
  set(k, v) { try { localStorage.setItem(k, JSON.stringify(v)); } catch (e) { /* нет хранилища */ } },
};
const OPT = Object.assign({shake: true, fx: true, sfx: 80, mus: 60}, store.get('korni-opt') || {});
AUD.setVolume('sfx', OPT.sfx / 100); AUD.setVolume('mus', OPT.mus / 100);
const sfx = (name, x, o = {}) => AUD.play(name, x === undefined ? o : Object.assign({pan: (x - cam.x - 800) / 900}, o));
let mode = 'title'; // title — главное меню, play — игра, pause — пауза

// ================================================================ ввод
const K = {}, pressed = {}, released = {};
const bind = {ArrowLeft: 'l', KeyA: 'l', ArrowRight: 'r', KeyD: 'r', ArrowUp: 'u', KeyW: 'u', ArrowDown: 'd', KeyS: 'd',
  Space: 'j', KeyZ: 'j', KeyK: 'j', ShiftLeft: 's', ShiftRight: 's', KeyC: 's', KeyL: 's', KeyX: 'a', KeyJ: 'a', KeyH: 'h', KeyF: 'h'};
let active = false;
const pad = $('pad');
const setActive = on => { active = on; screen.classList.toggle('active', on); if (!on) for (const k in K) K[k] = false; };
document.addEventListener('pointerdown', e => setActive(screen.contains(e.target) || pad.contains(e.target)));
const down = k => { if (!K[k]) pressed[k] = true; K[k] = true; };
const up = k => { K[k] = false; released[k] = true; };
addEventListener('keydown', e => { const k = bind[e.code]; if (!k || !active || mode !== 'play') return; e.preventDefault(); if (!e.repeat) down(k); });
addEventListener('keyup', e => { const k = bind[e.code]; if (k) up(k); });
addEventListener('blur', () => setActive(false));
pad.querySelectorAll('button').forEach(b => {
  b.addEventListener('pointerdown', e => { e.preventDefault(); b.setPointerCapture(e.pointerId); down(b.dataset.k); });
  b.addEventListener('pointerup', () => up(b.dataset.k));
  b.addEventListener('pointercancel', () => up(b.dataset.k));
});

// ================================================================ частицы
const cv = $('fx'), cx = cv.getContext('2d');
const dots = {};
function dotOf(r, g, b) {
  const key = r + ',' + g + ',' + b;
  if (dots[key]) return dots[key];
  const c = document.createElement('canvas'); c.width = c.height = 32;
  const d = c.getContext('2d'), gr = d.createRadialGradient(16, 16, 0, 16, 16, 16);
  const dark = r + g + b < 120;
  gr.addColorStop(0, dark ? `rgba(${key},1)` : 'rgba(255,255,255,1)'); gr.addColorStop(.3, `rgba(${key},.9)`); gr.addColorStop(1, `rgba(${key},0)`);
  d.fillStyle = gr; d.fillRect(0, 0, 32, 32);
  return dots[key] = c;
}
const fx = [];
function burst(x, y, n, col, o = {}) {
  if (!OPT.fx) n = Math.ceil(n * .4);
  for (let k = 0; k < n; k++) {
    const a = o.angle != null ? o.angle + (Math.random() - .5) * (o.spread || 1) : Math.random() * 6.283;
    const sp = (o.speed || 300) * (.35 + Math.random() * .8);
    fx.push({x, y, vx: Math.cos(a) * sp, vy: Math.sin(a) * sp, g: o.g ?? 0, drag: o.drag ?? 3,
      life: 0, max: (o.life || .45) * (.6 + Math.random() * .6), s: (o.size || 14) * (.6 + Math.random() * .7), c: dotOf(...col), soft: o.soft});
  }
}
const dustPuff = (x, y, n, dir = 0) => {
  const c = dotOf(...ZONES[zone].soil);
  if (!OPT.fx) n = Math.ceil(n * .4);
  for (let k = 0; k < n; k++) {
    const side = dir || (k % 2 ? 1 : -1);
    fx.push({x: x + side * Math.random() * 20, y: y - 4, vx: side * (80 + Math.random() * 240), vy: -20 - Math.random() * 100,
      g: 120, drag: 4, life: 0, max: .35 + Math.random() * .35, s: 18 + Math.random() * 24, c, soft: .45});
  }
};
let motes = [];
const makeDust = () => {
  motes = Array.from({length: Math.round(ZONES[zone].n * (OPT.fx ? 1 : .35))}, () => ({x: Math.random() * 1800 - 100, y: Math.random() * 900, s: 4 + Math.random() * 12,
    vx: (Math.random() - .5) * .25, vy: -.08 - Math.random() * .3, p: Math.random() * 6.28, z: .3 + Math.random() * 1.2}));
};

// ================================================================ HUD
let maxHp = 5;
const WORLD = {opened: new Set(), taken: new Set(), bossDown: false}; // что игрок уже изменил в мире
let shownHp = -1, shownMax = -1, shownSoul = -1;
const drawHud = () => {
  if (shownHp !== P.hp || shownMax !== maxHp) {
    const box = $('masks');
    if (shownMax !== maxHp) box.innerHTML = '<img alt="">'.repeat(maxHp);
    [...box.children].forEach((im, k) => {
      const full = k < P.hp, was = k < shownHp;
      const src = full ? 'ui/heart_full.webp' : 'ui/heart_empty.webp';
      if (!im.src.endsWith(src)) im.src = src;
      if (shownHp >= 0 && full !== was) { im.classList.remove('hit', 'grow'); void im.offsetWidth; im.classList.add(full ? 'grow' : 'hit'); }
    });
    shownHp = P.hp; shownMax = maxHp;
  }
  if (Math.abs(shownSoul - P.soul) > .002) {
    shownSoul = P.soul;
    // заливка — круг r 78 с центром (150, 160) в кадре 300×300: верх 27.3 %, высота 52 %
    $('vfill').style.clipPath = `inset(${(27.3 + (1 - P.soul) * 52).toFixed(1)}% 0 0 0)`;
  }
  $('vessel').classList.toggle('ready', P.soul >= .33 && P.hp < maxHp && P.dead <= 0);
};
let toastT = 0;
const toast = (txt, t = 2.2) => { $('toast').textContent = txt; $('toast').classList.add('on'); toastT = t; };
const showZone = () => {
  $('zoneTitle').textContent = ZONES[zone].t; $('zoneSub').textContent = ZONES[zone].s;
  const z = $('zone'); z.classList.remove('show'); void z.offsetWidth; z.classList.add('show');
};

// ================================================================ уровень
let zone = 'roots', L = null, solids = [], hazards = [], ents = [], shots = [], waves = [], props = [], fgs = [];
let boss = null, gatesClosed = false, rocks = [], ARENA = null, doorHint = 0;
const cam = {x: 0, y: 0};
const overlapSolid = (x0, y0, x1, y1) => { for (const s of solids) if (x0 < s.x + s.w && x1 > s.x && y0 < s.y + s.h && y1 > s.y) return s; return null; };
const overlapRect = (a, b) => a[0] < b[2] && a[2] > b[0] && a[1] < b[3] && a[3] > b[1];
const hazardAt = b => hazards.some(h => overlapRect(b, [h.x, h.y + 10, h.x + h.w, h.y + h.h]));

function load(z, at) {
  zone = z; L = LV[z];
  if (!L) return;
  if (mode === 'play') { AUD.amb(z); AUD.music(z === 'ash' ? null : 'roots'); }
  for (const k in ZONES) $('b-' + k).setAttribute('aria-pressed', k === z);
  terrainImg.width = L.width; terrainImg.height = L.height; terrainImg.src = `level/${z}_terrain.webp`;
  farImg.width = 2400; farImg.height = 1200; farImg.src = `level/${z}_bg_far.webp`;
  midImg.width = 3200; midImg.height = 1300; midImg.src = `level/${z}_bg_mid.webp`;
  solids = L.solids.map(s => ({...s})); hazards = L.hazards;
  propsEl.innerHTML = ''; entsEl.innerHTML = ''; shotsEl.innerHTML = ''; fgl.innerHTML = '';
  for (const r of rocks) r.el.remove();
  ents = []; shots = []; waves = []; props = []; rocks = []; fx.length = 0; boss = null; gatesClosed = false;
  const ar = L.arenaRect;
  ARENA = ar ? {l: ar.x, r: ar.x + ar.w, ground: ar.y + ar.h, top: ar.y} : null;
  $('bossbar').classList.remove('on');

  for (const p of L.props) {
    const pr = {...p};
    const key = `${z}:${p.type}:${p.x}`;
    if (p.type === 'pickup' && WORLD.taken.has(key)) continue;
    if (['bench', 'gate', 'door', 'pickup'].includes(p.type)) {
      const img = mk('img', 'obj', propsEl); img.src = `sprites/${p.type === 'pickup' ? 'life_heart' : p.type}.webp`; img.alt = '';
      const [w, h] = p.type === 'bench' ? [220, 140] : p.type === 'gate' ? [70, p.h + 30] : p.type === 'door' ? [80, p.h + 30] : [80, 80];
      const top = p.type === 'pickup' ? p.y - 150 : p.y - h;
      Object.assign(img.style, {left: p.x - w / 2 + 'px', top: top + 'px', width: w + 'px', height: h + 'px'});
      pr.el = img; pr.w = w; pr.key = key;
      if (p.type === 'gate') { pr.h = h; setGate(pr, false, true); }
      if (p.type === 'door') {
        pr.hp = 3;
        if (WORLD.opened.has(key) || (p.side === 'boss' && WORLD.bossDown)) { pr.open = true; img.style.display = 'none'; }
        else solids.push(pr.solid = {x: p.x - 25, y: p.y - p.h, w: 50, h: p.h, kind: 'door'});
      }
      if (p.type === 'pickup') img.animate([{transform: 'translateY(0)'}, {transform: 'translateY(-14px)'}, {transform: 'translateY(0)'}],
        {duration: 2200, iterations: Infinity, easing: 'ease-in-out'});
    }
    props.push(pr);
  }
  for (const d of L.enemies) if (!(d.type === 'boss' && WORLD.bossDown)) ents.push(makeEnemy(d)); // побеждённый Хранитель не возвращается

  // передний план: тёмные силуэты, движутся быстрее камеры
  const kinds = ['grass', 'rock', 'roots'], size = {grass: [600, 340], rock: [500, 260], roots: [520, 420]};
  const span = L.width * 1.3 + 400;
  for (let x = 250, k = 0; x < span; x += 1050 + (k * 337) % 500, k++) {
    const kind = kinds[k % 3], [w, h] = size[kind];
    const img = mk('img', null, fgl); img.src = `level/${z}_fg_${kind}.webp`; img.alt = ''; img.width = w; img.height = h;
    img.style.filter = 'blur(1.5px)';
    fgs.push({el: img, x, y: kind === 'roots' ? -h * .3 : 900 + (L.height - 900) * 1.1 - h * .72});
  }
  fgs = fgs.filter(f => f.el.isConnected);

  const s = at || {x: L.spawn[0], y: L.spawn[1], face: 1};
  Object.assign(P, {x: s.x, y: s.y, vx: 0, vy: 0, face: s.face || 1, dashT: 0, kb: 0, slide: false, one: null, nearBench: null});
  P.safe = {x: s.x, y: s.y}; P.check = {x: L.spawn[0], y: L.spawn[1]};
  if (z === 'roots') { const b = L.props.find(p => p.type === 'bench'); if (b) P.check = {x: b.x + 60, y: b.y}; }
  heroSpr.play('idle', true);
  snapCam();
  makeDust();
  showZone();
}

function openDoor(d, burstIt) {
  d.open = true; WORLD.opened.add(d.key); writeSave();
  const i = solids.indexOf(d.solid); if (i >= 0) solids.splice(i, 1);
  if (burstIt) {
    stop = .12; shake(10, .3); sfx('door_break', d.x);
    for (let k = 0; k < 4; k++) burst(d.x, d.y - 40 - k * 45, 10, WARM, {speed: 520, life: .8, size: 15, g: 900});
    burst(d.x, d.y - 100, 20, INK, {speed: 420, life: 1, size: 22, g: 900});
    toast(d.side === 'boss' ? 'Печать спала' : 'Проход открыт: короткий путь к скамейке', 2.4);
  }
  d.el.animate([{opacity: 1, transform: 'none'}, {opacity: 0, transform: 'translateY(30px) scaleY(.7)'}], {duration: 380, fill: 'forwards'});
}
function setGate(g, closed, instant) {
  g.closed = closed;
  g.el.style.transition = instant ? 'none' : 'transform .45s cubic-bezier(.3,1.4,.6,1), clip-path .45s cubic-bezier(.3,1.4,.6,1)';
  const o = closed ? 0 : g.h + 4;
  g.el.style.transform = `translateY(${o}px)`;
  g.el.style.clipPath = `inset(0 0 ${o}px 0)`;
  const i = solids.indexOf(g.solid);
  if (closed && i < 0) solids.push(g.solid = {x: g.x - 35, y: g.y - g.h, w: 70, h: g.h, kind: 'gate'});
  if (!closed && i >= 0) solids.splice(i, 1);
}
const setGates = closed => { gatesClosed = closed; for (const g of props) if (g.type === 'gate') setGate(g, closed); if (closed) shake(6, .25); };

// ================================================================ герой
// Величины из PlayerController (1 юнит = 100 px): Gravity Scale 4, jumpForce 14, moveSpeed 5.2, рывок 15 × 0.15 с, стена 2.4 / (6.5, 13.5)
const G = 3900, FALLX = 1.15, JV = 1400, DJV = 1300, RUN = 520, DASH = 1500, DASH_T = .15, MAXF = 2000;
const WSLIDE = 240, WJX = 650, WJY = 1350, WJLOCK = .16, HW = 28, HH = 104;
const P = {x: 0, y: 0, vx: 0, vy: 0, face: 1, ground: true, coyote: 0, buf: 0, dbl: true, dashT: 0, dashCD: 0, canDash: true,
  inv: 0, hp: maxHp, soul: .35, dead: 0, heal: 0, healing: false, kb: 0, atkCD: 0, air: 0, apex: false, one: null, stepT: 0,
  wall: 0, slide: false, wallCoyote: 0, lastWall: 0, wjT: 0, lock: 0, respawnT: 0, safe: null, check: null};
let stop = 0, shakeT = 0, shakeA = 0, fadeT = 0, fadeCb = null;
const slash = {t: -1, dir: 'side', face: 1, clip: 'slash'};
const flashes = []; // вспышки попадания: {spr, t}
let combo = 0, comboT = 0; // удары вбок чередуются: восходящий → рубящий, если бить без паузы
const shake = (a, t) => { if (!OPT.shake) return; shakeA = Math.max(shakeA, a); shakeT = Math.max(shakeT, t); };
const begin = (kind, n) => { P.one = kind; heroSpr.play(n, true); };
const heroBox = (x = P.x, y = P.y) => [x - HW, y - HH, x + HW, y];
function fade(cb) { if (fadeT > 0) return; fadeT = .7; fadeCb = cb; $('fade').classList.add('on'); }

function attack(dir) {
  P.atkCD = .3;
  // связка: второй удар вбок в течение 0.7 с — рубящий сверху вниз, третий снова восходящий
  combo = dir === 'side' && comboT > 0 ? 1 - combo : 0;
  if (dir === 'side') comboT = .7;
  begin('attack', dir === 'side' && combo ? 'attack_side2' : 'attack_' + dir);
  sfx('swing', P.x, {p: combo ? .92 : 1});
  slash.t = 0; slash.dir = dir; slash.face = P.face;
  // серп бежит туда же, куда клинок: снизу вверх (slash) или сверху вниз (slash_alt); вверх/вниз — от лица к спине
  slash.clip = dir === 'side' ? (combo ? 'slash_alt' : 'slash') : (dir === 'up') === (P.face > 0) ? 'slash' : 'slash_alt';
  const f = P.face, x = P.x, y = P.y;
  const hb = dir === 'up' ? [x - 85, y - 330, x + 85, y - 70]
    : dir === 'down' ? [x - 85, y - 40, x + 85, y + 175]
    : f > 0 ? [x + 5, y - 165, x + 215, y - 5] : [x - 215, y - 165, x - 5, y - 5];
  const ang = dir === 'up' ? -Math.PI / 2 : dir === 'down' ? Math.PI / 2 : f > 0 ? 0 : Math.PI;
  let hit = false, pogo = false;
  for (const e of ents) {
    if (e.dead || e.gone) continue;
    const b = enemyBox(e);
    if (!overlapRect(hb, b)) continue;
    hit = pogo = true;
    const hx = (Math.max(hb[0], b[0]) + Math.min(hb[2], b[2])) / 2, hy = (Math.max(hb[1], b[1]) + Math.min(hb[3], b[3])) / 2;
    damage(e, dir, f, hx, hy, ang);
  }
  for (const s of shots) if (!s.dead && overlapRect(hb, [s.x - 26, s.y - 26, s.x + 26, s.y + 26])) {
    s.dead = true; hit = pogo = true; hitFlash(s.x, s.y, ang); sfx('parry', s.x); burst(s.x, s.y, 14, WHITE, {speed: 420, life: .3, size: 12}); burst(s.x, s.y, 8, s.col, {speed: 260, life: .5, size: 14});
  }
  for (const d of props) if (d.type === 'door' && !d.open && overlapRect(hb, [d.solid.x, d.solid.y, d.solid.x + d.solid.w, d.solid.y + d.solid.h])) {
    const hy = Math.max(hb[1], d.solid.y) + 60;
    if (d.side === 'right' && P.x > d.x) {
      d.hp--; hit = true; P.vx = f * -200; sfx('door_hit', d.x);
      burst(d.x + 25, hy, 16, WARM, {angle: 0, spread: 2, speed: 420, life: .5, size: 13, g: 500});
      burst(d.x + 25, hy, 8, INK, {angle: 0, spread: 1.6, speed: 300, life: .7, size: 18, g: 700});
      d.el.animate([{transform: 'translateX(6px)'}, {transform: 'translateX(-4px)'}, {transform: 'none'}], {duration: 160});
      if (d.hp <= 0) openDoor(d, true);
    } else {
      // с этой стороны корни слишком плотные: искры и отдача, без урона
      burst(d.x + (P.x > d.x ? 25 : -25), hy, 10, WHITE, {angle: P.x > d.x ? 0 : Math.PI, spread: 1.2, speed: 380, life: .25, size: 10});
      P.vx = -f * 320; P.kb = .08; shake(3, .08); sfx('blocked', d.x);
      if (doorHint <= 0) { toast(d.side === 'boss' ? 'Запечатано. Открыть может только Хранитель' : 'Корни сплетены с другой стороны', 2); doorHint = 4; }
    }
  }
  if (dir === 'down' && !pogo && hazardAt(hb)) { pogo = true; sfx('parry', x); burst(x, y + 60, 12, WHITE, {angle: -Math.PI / 2, spread: 2.4, speed: 420, life: .3, size: 11}); shake(4, .1); }
  if (hit) { stop = Math.max(stop, .075); shake(7, .16); P.soul = Math.min(1, P.soul + .11); }
  if (dir === 'down' && pogo) { P.vy = -1150; P.dbl = true; P.canDash = true; P.apex = false; P.one = null; }
  else if (hit && dir === 'side') { P.vx = -f * 380; P.kb = .09; }
}

function hurt(fromX, hazard) {
  if (P.inv > 0 || P.dead > 0 || P.respawnT > 0) return;
  P.hp--; P.inv = 1.3; stop = .12; shake(12, .32); sfx('hurt', P.x);
  P.healing = false; P.heal = 0; P.dashT = 0; P.slide = false;
  burst(P.x, P.y - 60, 16, WHITE, {speed: 520, life: .4, size: 15});
  burst(P.x, P.y - 60, 12, INK, {speed: 320, life: .7, size: 22, g: 260});
  if (P.hp <= 0) { P.dead = 1.6; P.one = null; heroSpr.play('death', true); shake(16, .5); return; }
  if (hazard) {
    // шипы: вспышка, затемнение и возврат на последнюю безопасную точку (как в метроидваниях)
    P.respawnT = .5; P.vx = 0; P.vy = -300; begin('hurt', 'hurt');
    fade(() => { Object.assign(P, {x: P.safe.x, y: P.safe.y, vx: 0, vy: 0, respawnT: 0}); snapCam(); });
    return;
  }
  const s = Math.sign(P.x - fromX) || -P.face;
  P.vx = s * 560; P.vy = -700; P.kb = .28; P.ground = false;
  begin('hurt', 'hurt');
}

// где появиться в зоне to, придя из зоны from: у выхода, который ведёт обратно, лицом внутрь
function arrival(to, from) {
  const lv = LV[to], ex = lv && lv.props.find(q => q.type === 'exit' && q.to === from);
  if (!ex) return null;
  const inward = ex.x < lv.width / 2 ? 1 : -1;
  return {x: ex.x + inward * 140, y: ex.y, face: inward};
}
function respawnHero() {
  P.hp = maxHp; P.dead = 0; P.inv = 1; P.one = null; P.soul = Math.max(P.soul, .35);
  if (zone === 'ash') { load('ash'); return; }
  Object.assign(P, {x: P.check.x, y: P.check.y, vx: 0, vy: 0, safe: {...P.check}});
  respawnEnemies(); snapCam(); heroSpr.play('idle', true);
}

function moveHero(dt) {
  const steps = Math.max(1, Math.ceil(Math.max(Math.abs(P.vx), Math.abs(P.vy)) * dt / 18));
  const sdt = dt / steps;
  for (let i = 0; i < steps; i++) {
    let nx = P.x + P.vx * sdt, s = overlapSolid(nx - HW, P.y - HH, nx + HW, P.y);
    if (s) { nx = P.vx > 0 ? s.x - HW - .01 : s.x + s.w + HW + .01; P.vx = 0; }
    P.x = nx;
    let ny = P.y + P.vy * sdt;
    s = overlapSolid(P.x - HW, ny - HH, P.x + HW, ny);
    if (s) { ny = P.vy > 0 ? s.y - .01 : s.y + s.h + HH + .01; P.vy = 0; }
    P.y = ny;
  }
  P.ground = !!overlapSolid(P.x - HW + 2, P.y, P.x + HW - 2, P.y + 2);
  const r = overlapSolid(P.x + HW, P.y - HH * .85, P.x + HW + 3, P.y - HH * .2), l = overlapSolid(P.x - HW - 3, P.y - HH * .85, P.x - HW, P.y - HH * .2);
  P.wall = r && r.kind !== 'gate' ? 1 : l && l.kind !== 'gate' ? -1 : 0;
}

function updateHero(dt) {
  const alive = P.dead <= 0, ctrl = alive && P.respawnT <= 0 && fadeT <= 0;
  heroSpr.t += dt * heroSpr.speed;
  if (slash.t >= 0) { slash.t += dt; if (slash.t > dur(slash.clip)) slash.t = -1; }
  comboT -= dt;
  for (let i = flashes.length - 1; i >= 0; i--) {
    const fl = flashes[i]; fl.t += dt;
    if (fl.t > dur('hit')) { fl.spr.el.remove(); flashes.splice(i, 1); }
  }
  const ix = ctrl && P.kb <= 0 ? (K.r ? 1 : 0) - (K.l ? 1 : 0) : 0;
  P.dashCD -= dt; P.atkCD -= dt; P.inv -= dt; P.wjT -= dt;
  P.buf = pressed.j && ctrl ? .12 : P.buf - dt;
  P.coyote = P.ground ? .1 : P.coyote - dt;

  if (!alive) { if ((P.dead -= dt) <= 0) { P.dead = .01; fade(respawnHero); } }
  else if (P.respawnT > 0) P.respawnT -= dt;
  else if (ctrl) {
    // прыжки: от стены → с земли (с запасом времени) → двойной
    if (P.buf > 0 && !P.healing) {
      if (!P.ground && P.wallCoyote > 0) {
        P.vx = -P.lastWall * WJX; P.vy = -WJY; P.face = -P.lastWall; P.wjT = WJLOCK; P.wallCoyote = 0; P.buf = 0; P.apex = false;
        P.dbl = true; P.slide = false; begin('jump', 'wall_jump');
        burst(P.x + P.lastWall * HW, P.y - 50, 12, WHITE, {angle: P.lastWall > 0 ? Math.PI : 0, spread: 1.6, speed: 380, life: .35, size: 12});
        dustPuff(P.x + P.lastWall * HW, P.y - 30, 5, -P.lastWall);
      } else if (P.coyote > 0) { P.vy = -JV; P.buf = 0; P.coyote = 0; P.apex = false; begin('jump', 'jump_start'); sfx('jump', P.x); dustPuff(P.x, P.y, 6); }
      else if (P.dbl) {
        P.vy = -DJV; P.dbl = false; P.buf = 0; P.apex = false; begin('jump', 'jump_rise'); sfx('jump2', P.x);
        burst(P.x, P.y - 10, 16, CYAN, {angle: Math.PI / 2, spread: 2.4, speed: 400, life: .45, size: 13});
      }
    }
    if (released.j && P.vy < 0 && P.dashT <= 0) P.vy *= .5;
    if (pressed.s && P.canDash && P.dashCD <= 0 && !P.healing) {
      if (P.slide) P.face = -P.wall; else if (ix) P.face = ix;
      P.dashT = DASH_T; P.dashCD = .45; P.canDash = false; P.slide = false; begin('dash', 'dash'); sfx('dash', P.x);
      burst(P.x - P.face * 20, P.y - 50, 14, CYAN, {angle: P.face > 0 ? Math.PI : 0, spread: 1, speed: 500, life: .35, size: 14});
      shake(3, .08);
    }
    if (pressed.a && P.atkCD <= 0 && P.dashT <= 0) {
      if (P.slide) P.face = -P.wall; // со стены бьём от неё
      attack(K.u ? 'up' : K.d && !P.ground ? 'down' : 'side');
    }
    P.healing = K.h && P.ground && P.kb <= 0 && P.hp < maxHp && P.soul >= .33 && !ix && P.dashT <= 0;
    if (P.healing) {
      P.heal += dt;
      if (Math.random() < .5) burst(P.x + (Math.random() - .5) * 90, P.y - Math.random() * 30, 1, CYAN, {angle: -Math.PI / 2, spread: .5, speed: 160, life: .7, size: 10, drag: 1});
      if (P.heal > 1.1) { P.heal = 0; P.hp++; sfx('heal', P.x); P.soul -= .33; burst(P.x + 10, P.y - 60, 28, CYAN, {speed: 440, life: .6, size: 16}); shake(4, .12); }
    } else P.heal = 0;
    // скамейка
    const bench = props.find(p => p.type === 'bench' && Math.abs(P.x - p.x) < 130 && Math.abs(P.y - p.y) < 20);
    P.nearBench = bench;
    if (bench && pressed.u && P.ground) {
      P.hp = maxHp; P.soul = Math.max(P.soul, .66); P.check = {x: bench.x + 60, y: bench.y}; respawnEnemies();
      burst(bench.x, bench.y - 70, 36, WARM, {speed: 360, life: .9, size: 15, drag: 2}); toast('Отдых у скамейки · игра сохранена', 1.8); sfx('bench', P.x); begin('land', 'heal');
      writeSave();
    }
  }

  // физика
  if (P.dashT > 0) {
    P.dashT -= dt; P.vx = P.face * DASH; P.vy = 0;
    if (Math.random() < .85) burst(P.x - P.face * 30, P.y - 40 - Math.random() * 40, 1, CYAN, {angle: P.face > 0 ? Math.PI : 0, spread: .3, speed: 200, life: .3, size: 12});
    if (P.dashT <= 0) P.vx *= .35;
  } else if (P.kb > 0) P.kb -= dt;
  else {
    const tv = P.healing ? 0 : ix * RUN;
    if (P.wjT > 0) P.vx += (tv - P.vx) * (1 - P.wjT / WJLOCK) * Math.min(1, dt * 12);
    else P.vx += (tv - P.vx) * Math.min(1, dt * (P.ground ? 22 : 12));
    if (ix && !P.slide) P.face = ix;
  }
  if (P.dashT <= 0) P.vy = Math.min(P.vy + G * dt * (P.vy > 0 ? FALLX : 1), P.slide ? WSLIDE : MAXF);
  const was = P.ground, vyBefore = P.vy;
  moveHero(dt);

  // стена: прижат в воздухе → скольжение, восстанавливает рывок и двойной прыжок
  P.slide = alive && !P.ground && P.dashT <= 0 && P.kb <= 0 && P.wall !== 0 && ix === P.wall && P.vy > -150;
  if (P.wall && !P.ground && alive) { P.wallCoyote = .12; P.lastWall = P.wall; } else P.wallCoyote -= dt;
  if (P.slide) {
    P.face = -P.wall; P.dbl = true; P.canDash = true; P.apex = false;
    if (P.vy > WSLIDE) P.vy = WSLIDE;
    if (Math.random() < .35) burst(P.x + P.wall * HW, P.y - 20 - Math.random() * 40, 1, ZONES[zone].soil, {angle: -Math.PI / 2, spread: .8, speed: 90, life: .5, size: 14, soft: .5});
  }

  if (P.ground) { P.dbl = true; if (P.dashT <= 0) P.canDash = true; }
  if (P.ground && !was && P.air > .15) {
    dustPuff(P.x, P.y, vyBefore > 1300 ? 14 : 7); sfx('land', P.x, {v: vyBefore > 1300 ? 1 : .6});
    if (vyBefore > 1500) shake(4, .1);
    if (alive && P.one !== 'attack' && P.one !== 'dash') begin('land', 'land');
  }
  P.air = P.ground ? 0 : P.air + dt;
  if (P.ground) {
    P.apex = false;
    if (!hazardAt([P.x - 160, P.y - HH, P.x + 160, P.y + 6]) && P.respawnT <= 0) P.safe = {x: P.x, y: P.y};
  }
  if (P.ground && Math.abs(P.vx) > 220 && P.dashT <= 0 && (P.stepT -= dt) <= 0) { P.stepT = .16; dustPuff(P.x - P.face * 14, P.y, 2, -P.face); if ((P.stepN = (P.stepN || 0) + 1) % 2) sfx('step', P.x, {v: .7}); }
  if (P.y > L.height + 200) { P.inv = 0; hurt(P.x, true); }

  // опасности
  if (alive && P.respawnT <= 0) {
    const hb = heroBox();
    if (hazardAt(hb)) { P.inv = 0; hurt(P.x, true); }
    else if (P.inv <= 0 && P.dashT <= 0) {
      for (const e of ents) if (!e.dead && !e.gone && e.st !== 'sleep' && overlapRect(hb, shrink(enemyBox(e), 14))) { hurt(e.x); break; }
      for (const s of shots) if (!s.dead && overlapRect(hb, [s.x - 18, s.y - 18, s.x + 18, s.y + 18])) { s.dead = true; burst(s.x, s.y, 10, s.col, {speed: 300, life: .4}); hurt(s.x); break; }
      for (const w of waves) if (overlapRect(hb, [w.x - 45, w.y - 52, w.x + 45, w.y])) { hurt(w.x); break; }
    }
  }
  // переходы
  doorHint -= dt;
  for (const p of props) if (p.type === 'exit' && alive && fadeT <= 0 && !gatesClosed && overlapRect(heroBox(), [p.x - 60, p.y - 260, p.x + 60, p.y])) {
    const from = zone, to = p.to;
    fade(() => load(to, arrival(to, from)));
  }
  for (const p of props) if (p.type === 'pickup' && !p.taken && alive && overlapRect(heroBox(), [p.x - 45, p.y - 190, p.x + 45, p.y])) {
    p.taken = true; WORLD.taken.add(p.key); maxHp++; P.hp = maxHp; sfx('seed', P.x);
    p.el.getAnimations().forEach(a => a.cancel());
    p.el.animate([{opacity: 1, transform: 'scale(1)'}, {opacity: 0, transform: 'translateY(-60px) scale(1.8)'}], {duration: 500, fill: 'forwards'});
    burst(p.x, p.y - 110, 34, CYAN, {speed: 520, life: .9, size: 16}); burst(p.x, p.y - 110, 16, WHITE, {speed: 300, life: .6, size: 12});
    stop = .15; shake(6, .2); toast('Семя жизни: +1 к здоровью', 2.6); writeSave();
  }
  animateHero(ix, alive);
}
const shrink = (b, d) => [b[0] + d, b[1] + d, b[2] - d, b[3] - d];

function animateHero(ix, alive) {
  if (!alive || P.hp <= 0) { heroSpr.play('death'); return; }
  if (P.one) {
    let done = heroSpr.done;
    if (P.one === 'dash' && P.dashT <= 0 && heroSpr.t > dur('dash') * .6) done = true;
    if (P.one === 'land' && ((ix && heroSpr.t > .1) || !P.ground)) done = true;
    if (P.one === 'jump' && (P.ground || P.slide) && heroSpr.t > .1) done = true;
    if (P.one === 'attack' && P.slide && heroSpr.t > .2) done = true;
    if (!done) return;
    P.one = null;
  }
  if (P.healing) { heroSpr.play('heal'); return; }
  if (P.slide) { heroSpr.play('wall_slide'); return; }
  if (!P.ground) {
    if (P.vy < -200) heroSpr.play('jump_rise');
    else if (P.vy <= 200 && !P.apex) { P.apex = true; begin('jump', 'jump_apex'); }
    else heroSpr.play('fall');
    return;
  }
  heroSpr.play(ix && Math.abs(P.vx) > 30 ? 'run' : 'idle');
}

function drawHero() {
  heroSpr.draw(P.x, P.y, P.face);
  heroSpr.el.style.opacity = P.inv > 0 && P.dead <= 0 && Math.floor(P.inv * 14) % 2 ? .35 : 1;
  if (slash.t >= 0) {
    slashSpr.el.style.display = 'block';
    slashSpr.clip = slash.clip; slashSpr.t = slash.t;
    const f = slash.face, d = slash.dir;
    const [ax, ay, rot, sx] = d === 'up' ? [P.x + 4 * f, P.y - 126, -90, 1] : d === 'down' ? [P.x + 4 * f, P.y + 4, 90, 1] : [P.x + 36 * f, P.y - 62, 0, f];
    slashSpr.draw(ax, ay, sx, rot);
  } else slashSpr.el.style.display = 'none';
  for (const fl of flashes) { fl.spr.t = fl.t; fl.spr.draw(fl.x, fl.y, 1, fl.rot); }
}

// ================================================================ враги
// Рамки попадания относительно ступней (лицом вправо); измерены по кадрам
// у босса в таране — низкий бокс (несётся пригнувшись, головой вперёд): его перепрыгивают двойным прыжком
const BOX = {walker: [-80, -112, 90, 0], flyer: [-48, -60, 48, 42], shooter: [-52, -136, 52, 0], boss: [-150, -370, 150, 0], boss_dash: [-110, -265, 165, 0]};
const HP = {walker: 3, flyer: 2, shooter: 3, boss: 32};
const enemyBox = e => { const b = e.type === 'boss' && e.st === 'dash' ? BOX.boss_dash : BOX[e.type]; return e.face > 0 ? [e.x + b[0], e.y + b[1], e.x + b[2], e.y + b[3]] : [e.x - b[2], e.y + b[1], e.x - b[0], e.y + b[3]]; };

function makeEnemy(d) {
  const e = {type: d.type, home: {x: d.x, y: d.y}, face0: d.face || 1, patrol: d.patrol, spr: new Spr(entsEl)};
  resetEnemy(e);
  if (e.type === 'boss') boss = e;
  return e;
}
function resetEnemy(e) {
  Object.assign(e, {x: e.home.x, y: e.home.y, vx: 0, vy: 0, face: e.face0, hp: HP[e.type], st: e.type === 'boss' ? 'sleep' : 'idle', t: 0,
    flash: 0, kb: 0, hurtT: 0, dead: false, gone: false, cd: 1, lost: 0, phase: 1, last: ''});
  if (e.type === 'walker') e.st = 'patrol';
  e.spr.el.style.opacity = 1; e.spr.el.style.display = '';
  e.spr.play(e.type + '_idle', true);
  e.spr.t = Math.random() * 2;
}
function respawnEnemies() { for (const e of ents) if (e.type !== 'boss') resetEnemy(e); }

function hitFlash(x, y, ang) {
  if (flashes.length > 6) { flashes[0].spr.el.remove(); flashes.shift(); }
  const spr = new Spr(world); spr.play('hit', true);
  flashes.push({spr, t: 0, x, y, rot: ang * 180 / Math.PI + (Math.random() - .5) * 24});
}

function damage(e, dir, f, hx, hy, ang) {
  e.hp--; e.flash = .12; hitFlash(hx, hy, ang); sfx('hit', hx, {p: e.type === 'boss' ? .8 : 1});
  const col = e.type === 'boss' ? EMBER : ZONES[zone].hit;
  burst(hx, hy, 18, WHITE, {angle: ang, spread: 2.2, speed: 640, life: .35, size: 16, drag: 5});
  burst(hx, hy, 12, col, {speed: 280, life: .65, size: 13, g: 320});
  burst(hx, hy, 6, INK, {angle: ang, spread: 1.4, speed: 380, life: .5, size: 18, g: 500});
  if (e.type === 'boss') {
    updateBossBar();
    if (e.hp <= 0) killBoss(e);
    else if (e.phase === 1 && e.hp <= HP.boss / 2) { e.phase = 2; e.pendingRoar = true; }
    return;
  }
  const kx = dir === 'side' ? f : Math.sign(e.x - P.x) || f, ky = dir === 'up' ? -1 : dir === 'down' ? 1 : 0;
  if (e.type === 'flyer') { e.vx = kx * 520; e.vy = ky * 420; }
  else e.kb = kx * (e.type === 'shooter' ? 160 : 460);
  if (e.hp <= 0) {
    e.dead = true; e.spr.play(e.type + '_death', true); sfx('enemy_death', e.x);
    stop = .11; shake(9, .22);
    burst(e.x, e.y - 60, 26, col, {speed: 520, life: .8, size: 16, g: 400});
    burst(e.x, e.y - 60, 14, INK, {speed: 420, life: .9, size: 22, g: 600});
    P.soul = Math.min(1, P.soul + .08);
  } else if (e.st !== 'windup') { e.hurtT = dur(e.type + '_hurt'); e.spr.play(e.type + '_hurt', true); }
}

function solidAround(x, y, b) { return overlapSolid(x + b[0], y + b[1], x + b[2], y + b[3]); }

function updateEnemy(e, dt) {
  e.spr.t += dt * e.spr.speed;
  e.flash -= dt;
  if (e.gone) return;
  if (e.dead) {
    if (e.type === 'boss') return; // тело Хранителя остаётся на арене
    if (e.type === 'flyer') { e.vy += 1800 * dt; e.y += e.vy * dt; const s = solidAround(e.x, e.y, [-20, 0, 20, 40]); if (s) { e.y = s.y - 40; e.vy = 0; } e.vx *= .9; e.x += e.vx * dt; }
    if (e.spr.done) { e.spr.el.style.opacity = 0; if (e.spr.t > dur(e.spr.clip) + .5) { e.gone = true; e.spr.el.style.display = 'none'; } }
    return;
  }
  if (e.type === 'boss') { updateBoss(e, dt); return; }
  const dx = P.x - e.x, dy = P.y - e.y, dist = Math.hypot(dx, dy), heroOk = P.dead <= 0 && P.respawnT <= 0;
  if (e.kb) { e.x += e.kb * dt; e.kb *= Math.pow(.0005, dt); if (Math.abs(e.kb) < 10) e.kb = 0; }
  if (e.hurtT > 0) { e.hurtT -= dt; if (e.type === 'flyer') moveFlyer(e, dt, 0, 0); clampPatrol(e); return; }

  if (e.type === 'walker') {
    const sees = heroOk && Math.abs(dx) < 480 && Math.abs(dy) < 170 && P.x > e.patrol[0] - 100 && P.x < e.patrol[1] + 100;
    if (e.st === 'patrol') {
      e.spr.play('walker_walk');
      e.x += e.face * 110 * dt;
      if (e.x < e.patrol[0] + 60) e.face = 1; else if (e.x > e.patrol[1] - 60) e.face = -1;
      if (sees) { e.st = 'alert'; e.face = Math.sign(dx) || e.face; e.spr.play('walker_alert', true); shake(2, .08); }
    } else if (e.st === 'alert') { if (e.spr.done) e.st = 'chase'; }
    else if (e.st === 'chase') {
      e.spr.play('walker_walk', false, 1.8);
      if (Math.abs(dx) > 30) e.face = Math.sign(dx);
      e.x += e.face * 300 * dt;
      e.lost = sees ? 0 : e.lost + dt;
      if (e.lost > 1.4) { e.st = 'patrol'; }
      if (Math.random() < dt * 8) dustPuff(e.x - e.face * 40, e.y, 1, -e.face);
    }
    clampPatrol(e);
  } else if (e.type === 'flyer') {
    e.t += dt;
    if (e.st === 'idle') {
      e.spr.play('flyer_idle');
      moveFlyer(e, dt, e.home.x + Math.sin(e.t * .9) * 50, e.home.y + Math.sin(e.t * 1.7) * 22, 110);
      if (heroOk && dist < 560) { e.st = 'chase'; burst(e.x, e.y, 10, ZONES[zone].hit, {speed: 240, life: .5}); }
    } else {
      e.spr.play('flyer_chase');
      const far = Math.hypot(e.x - e.home.x, e.y - e.home.y) > 1100;
      if (!heroOk || dist > 900 || far) e.st = 'idle';
      else moveFlyer(e, dt, P.x, P.y - 70, 250);
    }
  } else if (e.type === 'shooter') {
    e.cd -= dt;
    const sees = heroOk && Math.abs(dx) < 1000 && Math.abs(dy) < 480 && clearLine(e.x + Math.sign(dx) * 26, e.y - 46, P.x, P.y - 60);
    if (e.st === 'idle') {
      e.spr.play('shooter_idle');
      if (sees && e.cd <= 0) { e.st = 'windup'; e.t = 0; e.face = Math.sign(dx) || e.face; e.spr.play('shooter_windup', true); }
    } else if (e.st === 'windup') {
      e.t += dt;
      if (Math.random() < .6) burst(e.x + e.face * 12, e.y - 44, 1, ZONES[zone].hit, {speed: 120, life: .4, size: 10});
      if (e.t > .75) {
        e.st = 'shoot'; e.spr.play('shooter_shoot', true);
        const ox = e.x + e.face * 26, oy = e.y - 46, a = Math.atan2(P.y - 60 - oy, P.x - ox);
        fire(ox, oy, Math.cos(a) * 560, Math.sin(a) * 560, 0, ZONES[zone].hit);
        burst(ox, oy, 12, ZONES[zone].hit, {angle: a, spread: 1.2, speed: 380, life: .35});
      }
    } else if (e.st === 'shoot' && e.spr.done) { e.st = 'idle'; e.cd = 1.5; }
  }
}
// линия огня свободна (стреляет только когда спора долетит)
function clearLine(x0, y0, x1, y1) {
  const d = Math.hypot(x1 - x0, y1 - y0), n = Math.ceil(d / 24);
  for (let i = 1; i < n; i++) { const x = x0 + (x1 - x0) * i / n, y = y0 + (y1 - y0) * i / n; if (overlapSolid(x - 12, y - 12, x + 12, y + 12)) return false; }
  return true;
}
function clampPatrol(e) { if (e.patrol) e.x = Math.max(e.patrol[0] + 40, Math.min(e.patrol[1] - 40, e.x)); }
function moveFlyer(e, dt, tx, ty, speed = 0) {
  if (speed) {
    const dx = tx - e.x, dy = ty - e.y, d = Math.hypot(dx, dy) || 1, sp = Math.min(speed, d * 3);
    e.vx += (dx / d * sp - e.vx) * Math.min(1, dt * 2.6); e.vy += (dy / d * sp - e.vy) * Math.min(1, dt * 2.6);
    if (Math.abs(e.vx) > 20) e.face = Math.sign(e.vx);
  } else { e.vx *= Math.pow(.02, dt); e.vy *= Math.pow(.02, dt); }
  const b = BOX.flyer;
  const nx = e.x + e.vx * dt; if (!solidAround(nx, e.y, b)) e.x = nx; else e.vx *= -.4;
  const ny = e.y + e.vy * dt; if (!solidAround(e.x, ny, b)) e.y = ny; else e.vy *= -.4;
}

function fire(x, y, vx, vy, g, col) {
  const el = mk('img', 'obj', shotsEl); el.src = 'sprites/projectile.webp'; el.alt = ''; el.width = el.height = 48;
  if (col === EMBER) el.style.filter = 'hue-rotate(95deg) saturate(1.5) brightness(1.15)'; // споры Хранителя — огненные
  shots.push({x, y, vx, vy, g, col, el, t: 0, dead: false}); sfx('shoot', x, {v: .6});
}
function updateShots(dt) {
  for (let i = shots.length - 1; i >= 0; i--) {
    const s = shots[i];
    if (!s.dead) {
      s.t += dt; s.vy += s.g * dt; s.x += s.vx * dt; s.y += s.vy * dt;
      if (Math.random() < .5) burst(s.x, s.y, 1, s.col, {speed: 40, life: .35, size: 12});
      if (overlapSolid(s.x - 10, s.y - 10, s.x + 10, s.y + 10) || s.t > 5) { s.dead = true; burst(s.x, s.y, 10, s.col, {speed: 260, life: .4}); }
    }
    if (s.dead) { s.el.remove(); shots.splice(i, 1); continue; }
    s.el.style.transform = `translate(${(s.x - 24).toFixed(1)}px,${(s.y - 24).toFixed(1)}px) rotate(${(s.t * 540) % 360}deg)`;
  }
  for (let i = waves.length - 1; i >= 0; i--) {
    const w = waves[i];
    w.t += dt; w.x += w.dir * 780 * dt;
    if (w.t > 1.3 || overlapSolid(w.x + w.dir * 50, w.y - 40, w.x + w.dir * 52, w.y - 10)) { w.el.remove(); waves.splice(i, 1); continue; }
    if (Math.random() < .7) burst(w.x, w.y - 10, 1, EMBER, {angle: -Math.PI / 2, spread: 1, speed: 180, life: .4, size: 14});
    w.el.style.opacity = Math.min(1, (1.3 - w.t) * 3);
    w.el.style.transform = `translate(${(w.x - 60).toFixed(1)}px,${(w.y - 60).toFixed(1)}px) scaleX(${w.dir})`;
  }
}

// ================================================================ босс
function updateBossBar() {
  const p = Math.max(0, boss.hp) / HP.boss * 100;
  $('bossFill').style.width = p + '%'; $('bossLag').style.width = p + '%';
}
function bossTo(e, st, clip, restart = true) { e.st = st; e.t = 0; if (clip) e.spr.play(clip, restart); }
function updateBoss(e, dt) {
  e.t += dt;
  const dx = P.x - e.x, heroOk = P.dead <= 0;
  const fast = e.phase === 2 ? .7 : 1;
  switch (e.st) {
    case 'sleep':
      e.spr.play('boss_idle');
      if (heroOk && P.x > ARENA.l + 220 && P.ground) {
        setGates(true); bossTo(e, 'roar', 'boss_roar'); e.face = Math.sign(dx) || -1; sfx('gate', e.x); sfx('roar', e.x); AUD.music('boss', 1);
        $('bossbar').classList.add('on'); updateBossBar();
      }
      break;
    case 'roar':
      if (e.t > .35 && e.t < 1.1) { shake(7, .1); if (Math.random() < .5) burst(e.x + e.face * 60, e.y - 300, 2, EMBER, {speed: 500, life: .5, size: 16}); }
      if (e.spr.done) bossTo(e, 'idle', 'boss_idle');
      break;
    case 'idle': {
      e.spr.play('boss_idle');
      if (Math.abs(dx) > 40) e.face = Math.sign(dx);
      if (e.pendingRoar) { e.pendingRoar = false; bossTo(e, 'roar', 'boss_roar'); sfx('roar', e.x, {p: .9}); toast('Хранитель в ярости', 1.6); break; }
      if (e.t > .95 * fast && heroOk) {
        // герой наверху (уступ, узел, прыжок): рывок его не достанет — Хранитель прыгает к нему или бьёт навесом
        const high = P.y < ARENA.ground - 220;
        const opts = (high ? ['jump', 'volley'] : ['dash', 'jump', 'volley']).filter(o => o !== e.last);
        const pick = !high && Math.abs(dx) > 700 ? (e.last === 'dash' ? 'jump' : 'dash') : opts[Math.floor(Math.random() * opts.length)];
        e.last = pick;
        bossTo(e, pick + '_wind', pick === 'volley' ? 'boss_volley_windup' : `boss_${pick}_windup`);
      }
      break;
    }
    case 'dash_wind':
      if (e.t > .62 * fast) { bossTo(e, 'dash', 'boss_dash'); shake(4, .1); sfx('boss_dash', e.x); }
      break;
    case 'dash': {
      const sp = e.phase === 2 ? 1400 : 1150;
      e.x += e.face * sp * dt;
      if (Math.random() < .9) dustPuff(e.x - e.face * 120, e.y, 1, -e.face);
      const lim = e.face > 0 ? ARENA.r - 160 : ARENA.l + 160;
      if ((e.face > 0 && e.x >= lim) || (e.face < 0 && e.x <= lim)) {
        e.x = lim; shake(12, .3); dustPuff(e.x + e.face * 150, e.y - 100, 12, -e.face); sfx('slam', e.x);
        burst(e.x + e.face * 150, e.y - 200, 16, EMBER, {angle: e.face > 0 ? Math.PI : 0, spread: 2, speed: 500, life: .6, g: 600});
        bossTo(e, 'idle', 'boss_idle');
        if (e.phase === 2) dropRocks(2);
      }
      break;
    }
    case 'jump_wind':
      if (e.t > .5 * fast) {
        e.jx0 = e.x; e.jx1 = Math.max(ARENA.l + 180, Math.min(ARENA.r - 180, P.x)); e.face = Math.sign(e.jx1 - e.x) || e.face;
        bossTo(e, 'jump', 'boss_jump'); dustPuff(e.x, e.y, 14); sfx('boss_jump', e.x);
      }
      break;
    case 'jump': {
      const T = .9 * (e.phase === 2 ? .85 : 1), k = Math.min(1, e.t / T);
      e.x = e.jx0 + (e.jx1 - e.jx0) * k;
      e.y = ARENA.ground - 4 * 460 * k * (1 - k);
      if (k >= 1) {
        e.y = ARENA.ground; bossTo(e, 'land', 'boss_land'); shake(16, .45); stop = Math.max(stop, .05); sfx('slam', e.x, {p: .85});
        dustPuff(e.x, e.y, 22);
        for (const d of [-1, 1]) {
          const el = mk('img', 'obj', shotsEl); el.src = 'sprites/shockwave.webp'; el.alt = ''; el.width = 120; el.height = 60;
          waves.push({x: e.x + d * 150, y: e.y, dir: d, t: 0, el});
        }
        if (e.phase === 2) dropRocks(3);
      }
      break;
    }
    case 'land':
      if (e.spr.done) bossTo(e, 'idle', 'boss_idle');
      break;
    case 'volley_wind':
      if (Math.random() < .7) burst(e.x + e.face * 70, e.y - 300, 1, EMBER, {speed: 200, life: .5, size: 14});
      if (e.t > .55 * fast) {
        bossTo(e, 'shoot', 'boss_shoot'); shake(6, .15);
        const n = e.phase === 2 ? 7 : 4, ox = e.x + e.face * 70, oy = e.y - 300;
        for (let i = 0; i < n; i++) {
          const q = n > 1 ? i / (n - 1) : .5;
          fire(ox, oy, e.face * (180 + q * 820), -980 + q * 380 + Math.random() * 80, 1700, EMBER);
        }
        // один уголь — навесом точно в героя: на уступе от него надо уйти, а не стоять
        const [avx, avy] = aimArc(ox, oy, P.x, P.y - 70, 1700);
        fire(ox, oy, avx, avy, 1700, EMBER);
        burst(ox, oy, 20, EMBER, {angle: e.face > 0 ? -.6 : Math.PI + .6, spread: 1.4, speed: 520, life: .5});
      }
      break;
    case 'shoot':
      if (e.spr.done) bossTo(e, 'idle', 'boss_idle');
      break;
  }
  e.x = Math.max(ARENA.l + 150, Math.min(ARENA.r - 150, e.x));
}
// вторая фаза: от ударов о стену и приземлений с потолка падают горящие обломки.
// Сначала 0.8 с сыплется пыль (предупреждение), потом камень. Уступы и корни — укрытие: камень разбивается о них.
function dropRocks(n) {
  const xs = [Math.max(ARENA.l + 60, Math.min(ARENA.r - 60, P.x))];
  while (xs.length < n) {
    const x = ARENA.l + 80 + Math.random() * (ARENA.r - ARENA.l - 160);
    if (xs.every(o => Math.abs(o - x) > 220)) xs.push(x);
  }
  for (const x of xs) {
    const el = mk('img', 'obj', shotsEl); el.src = 'sprites/debris.webp'; el.alt = ''; el.width = el.height = 80; el.style.opacity = 0;
    rocks.push({x, y: ARENA.top + 210, vy: 0, warn: .8, el});
  }
}
function updateRocks(dt) {
  for (let i = rocks.length - 1; i >= 0; i--) {
    const r = rocks[i];
    if (r.warn > 0) {
      r.warn -= dt;
      if (Math.random() < .6) burst(r.x + (Math.random() - .5) * 50, r.y - 20, 1, EMBER, {angle: Math.PI / 2, spread: .4, speed: 160, life: .7, size: 9, g: 600});
      if (r.warn <= 0) r.el.style.opacity = 1;
      continue;
    }
    r.vy = Math.min(r.vy + 2600 * dt, 1500); r.y += r.vy * dt;
    let end = !!overlapSolid(r.x - 26, r.y - 26, r.x + 26, r.y + 26);
    if (!end && P.dead <= 0 && P.inv <= 0 && P.dashT <= 0 && overlapRect(heroBox(), [r.x - 30, r.y - 30, r.x + 30, r.y + 30])) { hurt(r.x); end = true; }
    if (end) {
      burst(r.x, r.y, 16, EMBER, {speed: 420, life: .5, size: 14, g: 900}); burst(r.x, r.y, 8, INK, {speed: 300, life: .7, size: 18, g: 900});
      shake(3, .08); r.el.remove(); rocks.splice(i, 1); continue;
    }
    r.el.style.transform = `translate(${(r.x - 40).toFixed(1)}px,${(r.y - 40).toFixed(1)}px) rotate(${(r.y * .8) % 360}deg)`;
  }
}
// навес в цель: перебираем время полёта, берём первую дугу, которую не перекрывают уступы и корни
function aimArc(ox, oy, tx, ty, g) {
  let best = null;
  for (const T of [.8, 1, 1.2, 1.4, 1.65]) {
    const vx = (tx - ox) / T, vy = (ty - oy - .5 * g * T * T) / T;
    let ok = true;
    for (let k = 1; k < 24 && ok; k++) {
      const t = T * k / 24, x = ox + vx * t, y = oy + vy * t + .5 * g * t * t;
      if (overlapSolid(x - 12, y - 12, x + 12, y + 12)) ok = false;
    }
    best = best || [vx, vy];
    if (ok) return [vx, vy];
  }
  return best;
}
function killBoss(e) {
  e.dead = true; e.st = 'dead'; e.spr.play('boss_death', true); sfx('roar', e.x, {p: .7}); sfx('slam', e.x); AUD.music(null, 3);
  stop = .35; shake(20, .9);
  burst(e.x, e.y - 200, 50, EMBER, {speed: 700, life: 1.1, size: 18, g: 300});
  burst(e.x, e.y - 200, 30, INK, {speed: 500, life: 1.2, size: 24, g: 500});
  for (const s of shots) s.dead = true;
  for (const w of waves) w.el.remove(); waves = [];
  for (const r of rocks) r.el.remove(); rocks = [];
  WORLD.bossDown = true; writeSave();
  setTimeout(() => {
    $('bossbar').classList.remove('on'); toast('Хранитель повержен', 3); setGates(false);
    for (const d of props) if (d.type === 'door' && d.side === 'boss' && !d.open) openDoor(d, false);
  }, 1800);
}

// ================================================================ камера и слои
function camTarget() {
  return {x: P.x - 800 + P.face * 140, y: P.y - 540 + (P.vy > 1100 ? 140 : 0) + (K.d && P.ground && !P.healing ? 160 : 0) - (K.u && P.ground && !P.nearBench ? 160 : 0)};
}
const clampCam = () => { cam.x = Math.max(0, Math.min(L.width - 1600, cam.x)); cam.y = Math.max(0, Math.min(L.height - 900, cam.y)); };
// во время боя камера держит арену: смещается к ней плавно, затем держит границы
function arenaCam(t) {
  if (!gatesClosed || !L.arenaRect) return t;
  const a = L.arenaRect, w = 1600, h = 900;
  const x = a.w <= w ? a.x + (a.w - w) / 2 : Math.max(a.x, Math.min(a.x + a.w - w, t.x));
  const y = a.h <= h ? a.y + a.h - h + 60 : Math.max(a.y, Math.min(a.y + a.h - h + 60, t.y));
  return {x, y};
}
function snapCam() { const t = camTarget(); cam.x = t.x; cam.y = t.y; clampCam(); }
function parallax(el, iw, ih, cap, sx, sy) {
  const rx = Math.max(0, L.width - 1600), ry = Math.max(0, L.height - 900);
  const kx = rx ? Math.min(cap, (iw - 1600) / rx) : 0, ky = ry ? Math.min(cap, (ih - 900) / ry) : 0;
  const ox = (iw - 1600 - rx * kx) / 2, oy = (ih - 900 - ry * ky) / 2;
  el.style.transform = `translate3d(${(-(cam.x * kx + ox) + sx * .3).toFixed(1)}px,${(-(cam.y * ky + oy) + sy * .3).toFixed(1)}px,0)`;
}

// ================================================================ галерея и палитра
const GROUPS = [
  ['Герой', 'дух Корней', ['idle', 'run', 'jump_start', 'jump_rise', 'jump_apex', 'fall', 'land', 'wall_slide', 'wall_jump', 'dash', 'attack_side', 'attack_side2', 'attack_up', 'attack_down', 'slash', 'slash_alt', 'hit', 'hurt', 'heal', 'death']],
  ['Корнеед', 'патрулирует, замечает и бросается', ['walker_idle', 'walker_walk', 'walker_alert', 'walker_hurt', 'walker_death']],
  ['Спороплав', 'парит и преследует', ['flyer_idle', 'flyer_chase', 'flyer_hurt', 'flyer_death']],
  ['Плевун', 'стреляет спорами', ['shooter_idle', 'shooter_windup', 'shooter_shoot', 'shooter_hurt', 'shooter_death']],
  ['Хранитель Корней', 'босс', ['boss_idle', 'boss_roar', 'boss_dash_windup', 'boss_dash', 'boss_jump_windup', 'boss_jump', 'boss_land', 'boss_volley_windup', 'boss_shoot', 'boss_death']],
];
$('groups').innerHTML = GROUPS.map(([t, s, list]) => {
  const ok = list.filter(n => CL[n]);
  return `<div class="group"><h3>${t}<span>${s} · ${ok.reduce((a, n) => a + CL[n].frames, 0)} кадров</span></h3><div class="anims">${ok.map(n =>
    `<div class="anim"><div class="box"><div class="spr" data-n="${n}"></div></div><b>${nameOf(n)}</b><span>${CL[n].frames} кадров · ${CL[n].fps} fps</span></div>`).join('')}</div></div>`;
}).join('');
$('total').textContent = Object.values(CL).reduce((a, m) => a + m.frames, 0);
const cells = [...document.querySelectorAll('#groups .spr')].map(el => {
  const m = CL[el.dataset.n];
  return {el, n: el.dataset.n, s: Math.min(136 / m.h, 160 / m.w) * (el.dataset.n.startsWith('boss') ? 1.05 : 1)};
});
let galleryOn = false;
new IntersectionObserver(es => { galleryOn = es[0].isIntersecting; }).observe($('groups'));

const PALS = [
  ['Герой', [['#05060A', 'контур'], ['#1F5A43', 'плащ'], ['#3A9257', 'листья'], ['#0E8FD0', 'ядро'], ['#36F0FF', 'свет'], ['#C8FDFF', 'блик', 1]]],
  ['Тихие Корни', [['#03060D', 'тьма'], ['#0A2438', 'глубина'], ['#1E4656', 'камень'], ['#1E7A48', 'мох'], ['#6AD86E', 'трава', 1], ['#36F0FF', 'кристаллы', 1], ['#FFB238', 'фонари', 1], ['#E25CFF', 'шипы']]],
  ['Пепельные залы', [['#060102', 'тьма'], ['#2E0710', 'глубина'], ['#4E1C14', 'камень'], ['#A33A22', 'кромка'], ['#FF4E12', 'угли'], ['#FFC87A', 'жар', 1]]],
  ['Враги', [['#7A3E2A', 'кора'], ['#4458C8', 'спороплав'], ['#8E1F66', 'шляпка'], ['#E25CFF', 'споры'], ['#8A3A20', 'Хранитель'], ['#FF4E12', 'сердце']]],
];
$('pals').innerHTML = PALS.map(([t, cs]) => `<div class="pal"><h3>${t}</h3><div class="sw">${cs.map(([c, n, lt]) =>
  `<div style="background:${c}"${lt ? ' class="lt"' : ''}>${n}</div>`).join('')}</div></div>`).join('');

// ================================================================ главное меню, пауза, настройки
const menuEl = $('menu'), pauseEl = $('pause');
const writeSave = () => store.set('korni-save', {v: 1, maxHp, opened: [...WORLD.opened], taken: [...WORLD.taken], bossDown: WORLD.bossDown});
const clearKeys = () => { for (const k in K) K[k] = false; for (const k in pressed) pressed[k] = false; for (const k in released) released[k] = false; };

// список пунктов: стрелки/мышь выбирают, у выбранного вырастает завиток-курсор с обеих сторон
let curT = 1;
class Menu {
  constructor(box, items) { this.box = box; this.items = items; this.sel = 0; }
  render() {
    this.box.innerHTML = '';
    this.btns = this.items.map((it, i) => {
      const b = mk('button', null, this.box); b.type = 'button';
      b.addEventListener('pointerenter', () => { if (!b.disabled && this.sel !== i) this.select(i); });
      b.addEventListener('click', () => { if (fadeT > 0) return; this.select(i); this.activate(); });
      return b;
    });
    this.curL = mk('div', 'cur', this.box); this.curR = mk('div', 'cur r', this.box);
    this.refresh();
    if (this.btns[this.sel].disabled) this.move(1); else this.select(this.sel);
  }
  refresh() {
    this.items.forEach((it, i) => {
      const b = this.btns[i];
      b.disabled = !!(it.off && it.off());
      b.innerHTML = it.label + (it.val ? `<span class="val">${it.val()}</span>` : '');
    });
    this.place();
  }
  place() {
    const b = this.btns[this.sel];
    const y = b.offsetTop + (b.offsetHeight - 54) / 2 + 2;
    this.curL.style.left = b.offsetLeft - 74 + 'px'; this.curR.style.left = b.offsetLeft + b.offsetWidth - 28 + 'px';
    this.curL.style.top = this.curR.style.top = y + 'px';
  }
  select(i) {
    if (this.sel !== i) { curT = 0; if (this.btns.length) sfx('ui_move'); }
    this.sel = i;
    this.btns.forEach((b, k) => b.classList.toggle('sel', k === i));
    this.place();
  }
  move(d) {
    let i = this.sel;
    for (let n = 0; n < this.items.length; n++) { i = (i + d + this.items.length) % this.items.length; if (!this.btns[i].disabled) break; }
    this.select(i);
  }
  activate() { const it = this.items[this.sel]; if (it && !this.btns[this.sel].disabled) { sfx(it.act === pop ? 'ui_back' : 'ui_ok'); it.act(); if (this.btns) this.refresh(); } }
  side(d) { const it = this.items[this.sel]; if (it && it.val) this.activate(); }
}

const stack = [];
const topScr = () => stack[stack.length - 1];
function showTop() {
  const s = topScr();
  if (!s) { pauseEl.classList.add('off'); return; }
  if (s.panel) {
    $('ptitle').textContent = s.title;
    const pt = $('ptext'); pt.hidden = !s.text; pt.innerHTML = s.text || '';
    pauseEl.classList.remove('off');
  } else pauseEl.classList.add('off');
  s.menu.render(); curT = 0;
}
const push = s => { stack.push(s); showTop(); };
const pop = () => { stack.pop(); if (!stack.length && mode === 'pause') resume(); else showTop(); };
const saveOpt = () => store.set('korni-opt', OPT);

const step20 = v => (v + 20) % 120; // 0 → 20 → … → 100 → 0
const SETTINGS = {panel: true, title: 'Настройки', menu: new Menu($('pitems'), [
  {label: 'Звуки', val: () => OPT.sfx ? OPT.sfx + '%' : 'выкл', act: () => { OPT.sfx = step20(OPT.sfx); saveOpt(); AUD.setVolume('sfx', OPT.sfx / 100); }},
  {label: 'Музыка', val: () => OPT.mus ? OPT.mus + '%' : 'выкл', act: () => { OPT.mus = step20(OPT.mus); saveOpt(); AUD.setVolume('mus', OPT.mus / 100); }},
  {label: 'Тряска экрана', val: () => OPT.shake ? 'вкл' : 'выкл', act: () => { OPT.shake = !OPT.shake; saveOpt(); if (OPT.shake && mode !== 'title') shake(8, .2); }},
  {label: 'Частицы', val: () => OPT.fx ? 'много' : 'мало', act: () => { OPT.fx = !OPT.fx; saveOpt(); makeDust(); }},
  {label: 'Назад', act: pop},
])};
const ABOUT = {panel: true, title: 'Об игре', menu: new Menu($('pitems'), [{label: 'Назад', act: pop}]),
  text: '<i>Loamheart</i> — сердце в перегное. Под лесом спит Сердце Корней. Маленький росток-хранитель спускается к нему через пещеры, где корни срослись со скалой.' +
        '<div class="ctl"><b>← → / A D</b><span>идти</span><b>Пробел / Z</b><span>прыжок, в воздухе — ещё раз</span>' +
        '<b>X / J</b><span>удар; два подряд — связка, с ↑ или ↓ — вверх и вниз</span><b>Shift / C</b><span>рывок</span><b>H / F</b><span>держать — лечение</span>' +
        '<b>↑ у скамейки</b><span>отдых и сохранение</span><b>Esc / P</b><span>пауза</span></div>'};
const PAUSE = {panel: true, title: 'Пауза', menu: new Menu($('pitems'), [
  {label: 'Продолжить', act: () => resume()},
  {label: 'Настройки', act: () => push(SETTINGS)},
  {label: 'В главное меню', act: () => toTitle()},
])};
const TITLE = {menu: new Menu($('mitems'), [
  {label: 'Начать', act: () => startGame(false)},
  {label: 'Продолжить', off: () => !store.get('korni-save'), act: () => startGame(true)},
  {label: 'Настройки', act: () => push(SETTINGS)},
  {label: 'Об игре', act: () => push(ABOUT)},
])};

function startGame(cont) {
  fade(() => {
    const sv = cont ? store.get('korni-save') : null;
    WORLD.opened = new Set(sv ? sv.opened : []); WORLD.taken = new Set(sv ? sv.taken : []); WORLD.bossDown = !!(sv && sv.bossDown);
    maxHp = sv ? sv.maxHp || 5 : 5;
    Object.assign(P, {hp: maxHp, soul: .35, dead: 0, inv: 0, respawnT: 0, healing: false});
    stack.length = 0; pauseEl.classList.add('off'); menuEl.classList.add('off'); mode = 'play'; clearKeys();
    AUD.music('roots');
    const b = LV.roots.props.find(q => q.type === 'bench');
    load('roots', sv && b ? {x: b.x + 60, y: b.y, face: 1} : null); // продолжение — у скамейки, как после отдыха
    writeSave();
  });
}
function pauseGame() { if (mode !== 'play') return; mode = 'pause'; clearKeys(); stack.length = 0; push(PAUSE); PAUSE.menu.select(0); }
function resume() { stack.length = 0; pauseEl.classList.add('off'); mode = 'play'; clearKeys(); }
function toTitle() {
  fade(() => { mode = 'title'; AUD.music('menu'); AUD.amb('roots'); stack.length = 0; menuEl.classList.remove('off'); $('bossbar').classList.remove('on'); push(TITLE); TITLE.menu.select(0); });
}
$('pbtn').addEventListener('click', () => { if (mode === 'play') pauseGame(); else if (mode === 'pause') resume(); });

addEventListener('keydown', e => {
  if (!active) return;
  const c = e.code;
  if (mode === 'play') {
    if ((c === 'Escape' || c === 'KeyP') && !e.repeat && fadeT <= 0) { e.preventDefault(); pauseGame(); }
    return;
  }
  const s = topScr();
  if (!s || fadeT > 0) return;
  const m = s.menu;
  if (c === 'ArrowUp' || c === 'KeyW') m.move(-1);
  else if (c === 'ArrowDown' || c === 'KeyS') m.move(1);
  else if (c === 'ArrowLeft' || c === 'KeyA' || c === 'ArrowRight' || c === 'KeyD') { if (!e.repeat) m.side(); }
  else if (c === 'Enter' || c === 'Space' || c === 'KeyZ' || c === 'KeyK') { if (!e.repeat) m.activate(); }
  else if (c === 'Escape' || c === 'Backspace' || c === 'KeyP') { if (e.repeat) return; if (stack.length > 1 || mode === 'pause') pop(); }
  else return;
  e.preventDefault();
});

// живой фон титульного экрана: параллакс от мыши, дыхание камеры, споры, герой у края
const mLayers = [[$('mFar'), 12], [$('mMid'), 26], [$('mFg'), 58], [$('mHero'), 58]];
const menuHero = new Spr($('mHero'));
menuHero.play('idle'); menuHero.el.style.filter = 'brightness(.62) drop-shadow(0 0 10px rgba(54,240,255,.35))';
const mcv = $('mfx'), mcx = mcv.getContext('2d');
const spore = init => ({x: Math.random() * 1700 - 50, y: init ? Math.random() * 900 : 930, s: 3 + Math.random() * 11, v: 12 + Math.random() * 34,
  p: Math.random() * 6.28, z: .3 + Math.random() * 1.1, warm: Math.random() < .14});
const spores = Array.from({length: 110}, () => spore(true));
let mx = 0, my = 0, pmx = 0, pmy = 0;
screen.addEventListener('pointermove', e => {
  const r = screen.getBoundingClientRect();
  mx = Math.max(-1, Math.min(1, (e.clientX - r.left) / r.width * 2 - 1)); my = Math.max(-1, Math.min(1, (e.clientY - r.top) / r.height * 2 - 1));
});
function menuTick(dt) {
  const still = reduce ? 0 : 1;
  pmx += (mx * still - pmx) * Math.min(1, dt * 2.5); pmy += (my * still - pmy) * Math.min(1, dt * 2.5);
  const bx = Math.sin(gt * .17) * still, by = Math.cos(gt * .13) * still;
  for (const [el, k] of mLayers) el.style.transform = `translate3d(${(-pmx * k + bx * k * .2).toFixed(1)}px,${(-pmy * k * .5 + by * k * .12).toFixed(1)}px,0)`;
  menuHero.t += dt; menuHero.draw(1530, 750, -1);
  mcx.clearRect(0, 0, 1600, 900);
  const n = OPT.fx ? spores.length : 40;
  for (let i = 0; i < n; i++) {
    const q = spores[i];
    if (!reduce) { q.y -= q.v * dt; q.x += Math.sin(gt * .6 + q.p) * .35; }
    if (q.y < -30) Object.assign(q, spore(false));
    mcx.globalAlpha = (.2 + .55 * Math.sin(gt * 1.1 + q.p) ** 2) * Math.min(1, q.z);
    mcx.drawImage(dotOf(...(q.warm ? WARM : CYAN)), q.x - pmx * 40 * q.z - q.s / 2, q.y - pmy * 20 * q.z - q.s / 2, q.s, q.s);
  }
  mcx.globalAlpha = 1;
}
function uiTick(dt) {
  if (mode === 'title') menuTick(dt);
  const s = topScr();
  if (s && s.menu.curL) {
    curT += dt;
    const f = Math.min(7, Math.floor(curT / .035)), pos = `${-f * 102}px 0`;
    if (s.menu.curL.style.backgroundPosition !== pos) s.menu.curL.style.backgroundPosition = s.menu.curR.style.backgroundPosition = pos;
  }
}

const enterZone = z => { if (fadeT > 0) return; fade(() => { stack.length = 0; pauseEl.classList.add('off'); menuEl.classList.add('off'); mode = 'play'; clearKeys(); load(z); }); };
$('b-roots').onclick = () => enterZone('roots');
$('b-ash').onclick = () => enterZone('ash');

// ================================================================ главный цикл
const reduce = matchMedia('(prefers-reduced-motion: reduce)').matches;
const tip = $('tip');
let last = performance.now(), gt = 0;
function frame(now) {
  const dt = Math.min((now - last) / 1000, 1 / 30); last = now; gt += dt;
  if (fadeT > 0) {
    const before = fadeT; fadeT -= dt;
    if (before > .35 && fadeT <= .35 && fadeCb) { const cb = fadeCb; fadeCb = null; cb(); $('fade').classList.remove('on'); }
  }
  uiTick(dt);
  if (mode !== 'play') { requestAnimationFrame(frame); return; } // меню и пауза: мир стоит
  if (stop > 0) stop -= dt;
  else {
    updateHero(dt);
    for (const e of ents) updateEnemy(e, dt);
    updateShots(dt);
    updateRocks(dt);
    // нажатия гасим только после того, как герой их обработал: во время стоп-кадра удара они ждут
    for (const k in pressed) pressed[k] = false;
    for (const k in released) released[k] = false;
  }
  if (toastT > 0 && (toastT -= dt) <= 0) $('toast').classList.remove('on');

  // камера
  const t = arenaCam(camTarget());
  cam.x += (t.x - cam.x) * Math.min(1, dt * 5);
  cam.y += (t.y - cam.y) * Math.min(1, dt * (P.vy > 900 ? 9 : 4));
  clampCam();
  let sx = 0, sy = 0;
  if (shakeT > 0 && !reduce) { shakeT -= dt; sx = (Math.random() - .5) * 2 * shakeA; sy = (Math.random() - .5) * 2 * shakeA; shakeA *= .9; } else { shakeT = 0; shakeA = 0; }
  world.style.transform = `translate3d(${(-cam.x + sx).toFixed(1)}px,${(-cam.y + sy).toFixed(1)}px,0)`;
  parallax($('far'), 2400, 1200, .2, sx, sy);
  parallax($('mid'), 3200, 1300, .5, sx, sy);
  for (const f of fgs) {
    const x = f.x - cam.x * 1.3 + sx * 1.3, y = f.y - cam.y * 1.1 + sy;
    f.el.style.transform = `translate3d(${x.toFixed(1)}px,${y.toFixed(1)}px,0)`;
    f.el.style.visibility = x > -700 && x < 1700 ? 'visible' : 'hidden';
  }

  // спрайты
  drawHero();
  for (const e of ents) {
    if (e.gone) continue;
    let face = e.face, rot = 0;
    e.spr.draw(e.x, e.y + (e.type === 'flyer' && !e.dead ? Math.sin(gt * 2 + e.home.x) * 6 : 0), face, rot);
    e.spr.el.style.filter = e.flash > 0 ? 'brightness(2.8) saturate(.3)' : '';
  }
  if (P.nearBench && P.dead <= 0) {
    tip.classList.add('on');
    tip.style.transform = `translate(${(P.nearBench.x - cam.x - tip.offsetWidth / 2).toFixed(0)}px,${(P.nearBench.y - cam.y - 250).toFixed(0)}px)`;
  } else tip.classList.remove('on');
  drawHud();

  // пыль в воздухе и эффекты
  const [r, g, b] = ZONES[zone].dust, mdot = dotOf(r, g, b);
  cx.clearRect(0, 0, 1600, 900);
  for (const m of motes) {
    if (!reduce) { m.x += m.vx + Math.sin(gt * .6 + m.p) * .15; m.y += m.vy; }
    if (m.y < -20) { m.y = 920; m.x = Math.random() * 1800 - 100; }
    const px = ((m.x - cam.x * m.z * .5) % 1800 + 1800) % 1800 - 100, py = ((m.y - cam.y * m.z * .3) % 940 + 940) % 940 - 20;
    cx.globalAlpha = .3 + .45 * Math.sin(gt * 1.3 + m.p) ** 2;
    cx.drawImage(mdot, px - m.s / 2, py - m.s / 2, m.s, m.s);
  }
  for (let k = fx.length - 1; k >= 0; k--) {
    const q = fx[k];
    if (stop <= 0) {
      q.life += dt; q.vx *= 1 - Math.min(1, q.drag * dt); q.vy = q.vy * (1 - Math.min(1, q.drag * dt)) + q.g * dt;
      q.x += q.vx * dt; q.y += q.vy * dt;
    }
    if (q.life >= q.max) { fx.splice(k, 1); continue; }
    const a = 1 - q.life / q.max, s = q.s * (q.soft ? 1 + (1 - a) : a * .7 + .3);
    cx.globalAlpha = a * (q.soft || 1);
    cx.drawImage(q.c, q.x - cam.x + sx - s / 2, q.y - cam.y + sy - s / 2, s, s);
  }
  cx.globalAlpha = 1;

  // галерея: одноразовые клипы повторяются с паузой
  if (galleryOn) for (const c of cells) {
    const m = CL[c.n], tt = m.loop ? gt : gt % (dur(c.n) + .6);
    paint(c.el, c.n, frameAt(c.n, reduce ? 0 : tt), c.s);
  }
  requestAnimationFrame(frame);
}

load('roots');
push(TITLE); AUD.music('menu'); AUD.amb('roots');
requestAnimationFrame(frame);
