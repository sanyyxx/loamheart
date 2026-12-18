"""
Генератор уровней: из текстовой карты (Tools/levels/<зона>.txt) — рисованный рельеф, фоны и описание геометрии.

Карта — сетка клеток 50 × 50 px (2 клетки = 1 юнит Unity). Легенда:
    #  порода                 =  корень-мост (тонкая платформа)      m  гриб-полка на стене
    ^  шипы                   D  корневая дверь, ломается только справа (короткий путь)
    G  ворота арены            R  запечатанная дверь, открывается после победы над боссом
    @  старт игрока           b  скамейка        E  выход в соседнюю зону     p  семя жизни (+1 здоровье)
    w  Корнеед (патруль считается сам по полу)     f  Спороплав     s / S  Плевун лицом влево / вправо
    B  босс                   *  фонарь (свет-ориентир)            .  воздух
Порода рисуется не прямоугольниками: контур пещеры обводится по сетке, скругляется и «дрожит»,
сверху растёт мох, снизу свисают сталактиты и корни. Коллизии остаются точными прямоугольниками.

Запуск:  python3 Tools/gen_level.py [roots|ash]
Выход:   Assets/Art/Level/<зона>/terrain_N.png  (рельеф кусками по 1300 px уровня, картинка ×2, PPU 200)
         Assets/Art/Level/<зона>/bg_far.png, bg_mid.png, fg_*.png, level.json
         Assets/Art/Sprites/door.png, debris.png
         Preview/level/...  и  Preview/sprites/...  (то же для браузерного превью)
"""
import json
import math
import random
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import gen_hero_anim as H  # noqa: E402  (render_sheet)
import style  # noqa: E402
from PIL import Image  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
MAPS = Path(__file__).resolve().parent / "levels"
OUT = ROOT / "Assets" / "Art" / "Level"
PREVIEW = ROOT / "Preview" / "level"
CHUNK = 1300
TERRAIN_SCALE = 2  # рельеф для Unity рисуется вдвое крупнее (PPU 200)
CELL = 50

# ------------------------------------------------------------------ палитры
PAL = {
    "roots": dict(
        sky=("#03060D", "#0A2438", "#04121C", "#020509"), haze="#18B4C8", shaft="#7FF6FF",
        far="#0C2A3C", far2="#0A1E2E", far_root="#08192A",
        rock_top="#1E4656", rock_bot="#07131B", rock_edge="#3A8A9A", stone="#0E2633", stone_edge="#1D4A5A",
        crack="#030A0E", moss="#1E7A48", moss_light="#6AD86E", grass="#14603C", root="#0B2126",
        accent="#36F0FF", accent_light="#C8FDFF", warm="#FFB238", thorn="#0A0F12", thorn_tip="#E25CFF",
        mid_rock="#0B1E2A", mid_edge="#1C4A5C", fg="#010306", ink="#020407", exit=("#FFE7A0", "#FF8A2A"),
        bark="#4A3322", bark_light="#7A5634", bark_dark="#1E140C", shelf="#E0A458", shelf_dark="#8A5A2A", glow="#36F0FF",
    ),
    "ash": dict(
        sky=("#060102", "#2E0710", "#140306", "#040001"), haze="#C2321C", shaft="#FF9A5A",
        far="#2E0A0E", far2="#22070A", far_root="#1C0507",
        rock_top="#4E1C14", rock_bot="#110304", rock_edge="#A33A22", stone="#2A0A08", stone_edge="#5A1A12",
        crack="#080101", moss="#5E2410", moss_light="#E0662A", grass="#3E1208", root="#1A0604",
        accent="#FF4E12", accent_light="#FFC87A", warm="#FFD23A", thorn="#140404", thorn_tip="#FF6A1A",
        mid_rock="#1C0607", mid_edge="#4E1612", fg="#030001", ink="#050102", exit=("#C8FDFF", "#36F0FF"),
        bark="#2E120A", bark_light="#5A2A16", bark_dark="#120503", shelf="#B05A2A", shelf_dark="#5A240E", glow="#FF4E12",
    ),
}

# ------------------------------------------------------------------ зоны
ZONES = {
    "roots": dict(palette="roots", title="Тихие Корни", next="ash", arena=False),
    "ash": dict(palette="ash", title="Пепельные залы", next="roots", arena=True),
}
SOLID = "#=m"
THIN = 30  # толщина корня-моста и гриба-полки в коллизии, px


# ------------------------------------------------------------------ карта
def load_map(zone):
    lines = [ln.rstrip("\n") for ln in (MAPS / f"{zone}.txt").read_text(encoding="utf-8").splitlines() if ln.strip()]
    w = max(len(ln) for ln in lines)
    return [ln.ljust(w, "#") for ln in lines]


def at(g, r, c):
    return g[r][c] if 0 <= r < len(g) and 0 <= c < len(g[0]) else "#"


def runs_in_row(row, chars):
    out, c = [], 0
    while c < len(row):
        if row[c] in chars:
            c0 = c
            while c < len(row) and row[c] in chars:
                c += 1
            out.append((c0, c - 1))
        else:
            c += 1
    return out


def merge_rects(g, ch):
    """Склеить клетки породы в минимум прямоугольников (сначала строки, потом одинаковые строки подряд)."""
    active, out = {}, []
    for r in range(len(g) + 1):
        runs = set(runs_in_row(g[r], ch)) if r < len(g) else set()
        nxt = {}
        for key, r0 in active.items():
            if key in runs:
                nxt[key] = r0
            else:
                out.append((key[0], r0, key[1], r - 1))
        for key in runs:
            nxt.setdefault(key, r)
        active = nxt
    return out


def floor_below(g, r, c):
    for rr in range(r + 1, len(g)):
        if g[rr][c] in SOLID:
            return rr
    return len(g)


def ceiling_above(g, r, c):
    for rr in range(r - 1, -1, -1):
        if g[rr][c] == "#":
            return rr
    return -1


def patrol(g, r, c, limit=10):
    """Где может ходить Корнеед: по полу без шипов и обрывов, до стены."""
    fr = floor_below(g, r, c)
    ok = lambda cc: at(g, fr - 1, cc) not in SOLID + "^" and at(g, fr - 2, cc) not in SOLID and at(g, fr, cc) in SOLID
    c0 = c1 = c
    while c0 - 1 >= 0 and c - c0 < limit and ok(c0 - 1):
        c0 -= 1
    while c1 + 1 < len(g[0]) and c1 - c < limit and ok(c1 + 1):
        c1 += 1
    return [c0 * CELL, (c1 + 1) * CELL]


def parse(zone):
    cfg = ZONES[zone]
    g = load_map(zone)
    Hc, Wc = len(g), len(g[0])
    solids = [dict(x=c0 * CELL, y=r0 * CELL, w=(c1 - c0 + 1) * CELL, h=(r1 - r0 + 1) * CELL, kind="rock")
              for c0, r0, c1, r1 in merge_rects(g, "#")]
    for ch, kind in (("=", "root"), ("m", "shelf")):
        for r, row in enumerate(g):
            for c0, c1 in runs_in_row(row, ch):
                solids.append(dict(x=c0 * CELL, y=r * CELL, w=(c1 - c0 + 1) * CELL, h=THIN, kind=kind))
    hazards = [dict(x=c0 * CELL, y=r * CELL + 18, w=(c1 - c0 + 1) * CELL, h=CELL - 18)
               for r, row in enumerate(g) for c0, c1 in runs_in_row(row, "^")]
    enemies, props, spawn, lanterns = [], [], None, []
    seen = set()
    for r, row in enumerate(g):
        for c, ch in enumerate(row):
            x = c * CELL + CELL // 2
            fy = floor_below(g, r, c) * CELL
            if ch in "DRG" and (r, c) not in seen:  # вертикальные двери и ворота
                r1 = r
                while at(g, r1 + 1, c) == ch:
                    r1 += 1
                for rr in range(r, r1 + 1):
                    seen.add((rr, c))
                h = (r1 - r + 1) * CELL
                if ch == "G":
                    props.append(dict(type="gate", x=x, y=(r1 + 1) * CELL, h=h))
                else:
                    props.append(dict(type="door", x=x, y=(r1 + 1) * CELL, h=h, side="right" if ch == "D" else "boss"))
            elif ch == "@":
                spawn = [x, fy]
            elif ch == "b":
                props.append(dict(type="bench", x=x, y=fy))
            elif ch == "E":
                props.append(dict(type="exit", x=x, y=fy, to=cfg["next"]))
            elif ch == "p":
                props.append(dict(type="pickup", x=x, y=fy, kind="seed"))
            elif ch == "*":
                lanterns.append((x, r * CELL + CELL // 2, (ceiling_above(g, r, c) + 1) * CELL))
                props.append(dict(type="lantern", x=x, y=r * CELL + CELL // 2))
            elif ch == "w":
                enemies.append(dict(type="walker", x=x, y=fy, face=1, patrol=patrol(g, r, c)))
            elif ch == "f":
                enemies.append(dict(type="flyer", x=x, y=r * CELL + CELL // 2, face=-1))
            elif ch in "sS":
                enemies.append(dict(type="shooter", x=x, y=fy, face=-1 if ch == "s" else 1))
            elif ch == "B":
                enemies.append(dict(type="boss", x=x, y=fy, face=-1))
    data = dict(zone=zone, title=cfg["title"], width=Wc * CELL, height=Hc * CELL, pixelsPerUnit=100, cell=CELL,
                spawn=spawn, next=cfg["next"], arena=cfg["arena"], solids=solids, hazards=hazards,
                enemies=enemies, props=props, map=g)
    if cfg["arena"]:
        gate = next(p for p in props if p["type"] == "gate")
        door = next((p for p in props if p["type"] == "door"), None)
        boss = next(e for e in enemies if e["type"] == "boss")
        x0 = gate["x"] + CELL // 2
        x1 = door["x"] - CELL // 2 if door else Wc * CELL
        data["arenaRect"] = dict(x=x0, y=0, w=x1 - x0, h=boss["y"])
    return g, data, lanterns


# ------------------------------------------------------------------ контур пещер
LEFT = lambda d: (d[1], -d[0])
RIGHT = lambda d: (-d[1], d[0])


def trace_air(g):
    """Обходит границу воздуха по рёбрам клеток. Воздух слева по ходу; в диагональных стыках поворачиваем влево."""
    isair = lambda r, c: 0 <= r < len(g) and 0 <= c < len(g[0]) and g[r][c] != "#"
    edges = set()
    for r in range(len(g)):
        for c in range(len(g[0])):
            if not isair(r, c):
                continue
            if not isair(r - 1, c):
                edges.add(((c + 1, r), (c, r)))
            if not isair(r + 1, c):
                edges.add(((c, r + 1), (c + 1, r + 1)))
            if not isair(r, c - 1):
                edges.add(((c, r), (c, r + 1)))
            if not isair(r, c + 1):
                edges.add(((c + 1, r + 1), (c + 1, r)))
    used, loops = set(), []

    def nxt(v, d):
        for nd in (LEFT(d), d, RIGHT(d)):
            e = (v, (v[0] + nd[0], v[1] + nd[1]))
            if e in edges:
                return e
        raise RuntimeError("разрыв контура")

    for e0 in sorted(edges):
        if e0 in used:
            continue
        loop, e = [], e0
        while True:
            used.add(e)
            loop.append(e[0])
            d = (e[1][0] - e[0][0], e[1][1] - e[0][1])
            e = nxt(e[1], d)
            if e == e0:
                break
        loops.append(loop)
    return loops


def runs_of(loop):
    """Сжать контур до прямых участков: [(p0, p1, dir)] в клетках."""
    n = len(loop)
    dirs = [(loop[(i + 1) % n][0] - loop[i][0], loop[(i + 1) % n][1] - loop[i][1]) for i in range(n)]
    start = next(i for i in range(n) if dirs[i] != dirs[i - 1])
    runs, i = [], start
    while True:
        j = i
        while dirs[(j + 1) % n] == dirs[i] and (j + 1) % n != start:
            j = (j + 1) % n
        runs.append((loop[i], loop[(j + 1) % n], dirs[i]))
        i = (j + 1) % n
        if i == start:
            break
    return runs


def kind_of(d):
    nx, ny = LEFT(d)  # нормаль смотрит в воздух
    return "floor" if ny < 0 else "ceil" if ny > 0 else "wall"


AMP = {"floor": 1.5, "wall": 14.0, "ceil": 26.0}


def organic_loop(rng, loop):
    """Ровный контур по клеткам → живая линия.
    Выпуклые углы срезаются, во внутренние углы «насыпается» порода, стены и своды выпирают неровно
    (только в сторону воздуха, чтобы украшения не повисали), полы почти ровные — на них стоит герой."""
    runs = runs_of(loop)
    ph = [rng.uniform(0, 6.28) for _ in range(4)]
    noise = lambda s: 0.5 + 0.5 * (0.5 * math.sin(s / 53 + ph[0]) + 0.3 * math.sin(s / 19 + ph[1]) +
                                   0.2 * math.sin(s / 131 + ph[2]))
    pts, s = [], 0.0
    for k, (p0, p1, d) in enumerate(runs):
        prev_d, next_d = runs[k - 1][2], runs[(k + 1) % len(runs)][2]
        L = (abs(p1[0] - p0[0]) + abs(p1[1] - p0[1])) * CELL
        cut = lambda convex: min(rng.uniform(22, 34) if convex else rng.uniform(34, 52), L * 0.45)
        cs = cut(d == RIGHT(prev_d))
        ce = cut(next_d == RIGHT(d))
        nx, ny = LEFT(d)
        kind = kind_of(d)
        amp = AMP[kind]
        bumps = []  # крупные наплывы на сводах и стенах
        if kind != "floor" and L > 160:
            for _ in range(int(L / 240) + 1):
                if rng.random() < 0.6:
                    bumps.append((rng.uniform(60, L - 60), rng.uniform(50, 130), rng.uniform(18, 46) if kind == "ceil" else rng.uniform(-20, 22)))
        steps = max(2, round((L - cs - ce) / 18))
        for i in range(steps + 1):
            t = cs + (L - cs - ce) * i / steps
            x, y = p0[0] * CELL + d[0] * t, p0[1] * CELL + d[1] * t
            if kind != "ceil":
                o = amp * (noise(s + t) * 2 - 1)
            else:
                o = amp * noise(s + t) + sum(h * math.exp(-((t - c) / w) ** 2) for c, w, h in bumps)
            fade = min(1.0, (t - cs) / 30 + 0.3, (L - ce - t) / 30 + 0.3)
            pts.append((x + nx * o * fade, y + ny * o * fade))
        s += L
    for _ in range(3):  # сглаживание Чайкина
        sm = []
        for i in range(len(pts)):
            (x0, y0), (x1, y1) = pts[i], pts[(i + 1) % len(pts)]
            sm += [(0.75 * x0 + 0.25 * x1, 0.75 * y0 + 0.25 * y1), (0.25 * x0 + 0.75 * x1, 0.25 * y0 + 0.75 * y1)]
        pts = sm[::2] if len(sm) > 6000 else sm
    return pts, runs


# ------------------------------------------------------------------ помощники рисования
def poly(pts):
    return "M" + " L".join(f"{x:.1f} {y:.1f}" for x, y in pts) + " Z"


def jag(rng, x0, x1, y, step=26, amp=3.0):
    pts, x = [], x0
    while x < x1:
        pts.append((x, y + rng.uniform(-amp, amp)))
        x += step * rng.uniform(0.7, 1.3)
    pts.append((x1, y + rng.uniform(-amp, amp)))
    return pts


def hanging_root(rng, x, top, length, width, color, outline):
    pts, sway, steps = [], rng.uniform(-1, 1), 8
    for i in range(steps + 1):
        t = i / steps
        dx = math.sin(t * math.pi * rng.uniform(0.8, 1.6) + sway) * width * 1.4 * t
        pts.append((x + dx, top + t * length, width * (1 - t) ** 0.8 + 0.8))
    left = [(px - w / 2, py) for px, py, w in pts]
    right = [(px + w / 2, py) for px, py, w in reversed(pts)]
    return f'<path d="{poly(left + right)}" fill="{color}" stroke="{outline}" stroke-width="2.5" stroke-linejoin="round"/>'


def grass(rng, x, base, height, count, color, light=None):
    out = []
    for _ in range(count):
        bx = x + rng.uniform(-height * 0.5, height * 0.5)
        h = height * rng.uniform(0.5, 1.0)
        lean = rng.uniform(-0.5, 0.5) * h
        w = rng.uniform(3, 6)
        c = light if light and rng.random() < 0.3 else color
        out.append(f'<path d="M{bx - w:.1f} {base} Q {bx + lean * 0.3:.1f} {base - h * 0.6:.1f} {bx + lean:.1f} {base - h:.1f} '
                   f'Q {bx + lean * 0.3 + w * 0.3:.1f} {base - h * 0.5:.1f} {bx + w:.1f} {base} Z" fill="{c}"/>')
    return "".join(out)


def mushroom(rng, p, x, base, size, warm=False):
    acc = p["warm"] if warm else p["accent"]
    stem_h = size * rng.uniform(1.1, 1.8)
    cap = size * 0.95
    gid = "mgw" if warm else "mg"
    return (f'<circle cx="{x:.1f}" cy="{base - stem_h:.1f}" r="{cap * 3:.1f}" fill="url(#{gid})"/>'
            f'<path d="M{x - size * 0.14:.1f} {base} Q {x - size * 0.05:.1f} {base - stem_h * 0.5:.1f} {x - size * 0.08:.1f} {base - stem_h:.1f} '
            f'L {x + size * 0.08:.1f} {base - stem_h:.1f} Q {x + size * 0.1:.1f} {base - stem_h * 0.5:.1f} {x + size * 0.14:.1f} {base} Z" '
            f'fill="{p["accent_light"]}" opacity="0.85" stroke="{p["ink"]}" stroke-width="1.5"/>'
            f'<path d="M{x - cap:.1f} {base - stem_h + 2:.1f} Q {x:.1f} {base - stem_h - cap * 1.3:.1f} {x + cap:.1f} {base - stem_h + 2:.1f} Z" '
            f'fill="{acc}" stroke="{p["ink"]}" stroke-width="2"/>'
            f'<path d="M{x - cap * 0.5:.1f} {base - stem_h - cap * 0.25:.1f} Q {x - cap * 0.1:.1f} {base - stem_h - cap * 0.7:.1f} {x + cap * 0.35:.1f} {base - stem_h - cap * 0.45:.1f}" '
            f'stroke="#FFFFFF" stroke-width="1.6" fill="none" stroke-linecap="round" opacity="0.8"/>')


def glow_defs(p):
    return (f'<radialGradient id="mgt"><stop offset="0" stop-color="{p["thorn_tip"]}" stop-opacity="0.7"/><stop offset="1" stop-color="{p["thorn_tip"]}" stop-opacity="0"/></radialGradient>'
            f'<radialGradient id="mg"><stop offset="0" stop-color="{p["accent"]}" stop-opacity="0.5"/><stop offset="1" stop-color="{p["accent"]}" stop-opacity="0"/></radialGradient>'
            f'<radialGradient id="mgw"><stop offset="0" stop-color="{p["warm"]}" stop-opacity="0.45"/><stop offset="1" stop-color="{p["warm"]}" stop-opacity="0"/></radialGradient>')


# ------------------------------------------------------------------ рельеф
def crystal(rng, p, x, y, size):
    out = f'<circle cx="{x:.0f}" cy="{y:.0f}" r="{size * 2.6:.0f}" fill="url(#mg)"/>'
    for _ in range(rng.randint(3, 5)):
        a = math.radians(rng.uniform(-150, -30))
        L = size * rng.uniform(1.2, 2.6)
        wd = size * rng.uniform(0.35, 0.55)
        tx, ty = x + math.cos(a) * L, y + math.sin(a) * L
        nx, ny = -math.sin(a) * wd, math.cos(a) * wd
        out += (f'<path d="M{x + nx:.1f} {y + ny:.1f} L {tx:.1f} {ty:.1f} L {x - nx:.1f} {y - ny:.1f} Z" fill="{p["accent"]}" '
                f'stroke="{p["ink"]}" stroke-width="2" stroke-linejoin="round"/>'
                f'<path d="M{x:.1f} {y:.1f} L {tx:.1f} {ty:.1f}" stroke="{p["accent_light"]}" stroke-width="1.4"/>')
    return out


def vine(rng, p, x, y, length):
    pts = [(x + math.sin(i * 0.9 + x) * 5, y + i * length / 6) for i in range(7)]
    out = (f'<path d="M{pts[0][0]:.0f} {pts[0][1]:.0f} ' + " ".join(f"T {a:.0f} {b:.0f}" for a, b in pts[1:]) +
           f'" stroke="{p["ink"]}" stroke-width="5" fill="none"/>'
           f'<path d="M{pts[0][0]:.0f} {pts[0][1]:.0f} ' + " ".join(f"T {a:.0f} {b:.0f}" for a, b in pts[1:]) +
           f'" stroke="{p["moss"]}" stroke-width="2.4" fill="none"/>')
    for a, b in pts[2::2]:
        out += f'<path d="M{a:.0f} {b:.0f} q 8 -2 10 6 q -8 2 -10 -6 Z" fill="{p["moss_light"]}" stroke="{p["ink"]}" stroke-width="1.2"/>'
    ex, ey = pts[-1]
    out += f'<circle cx="{ex:.0f}" cy="{ey + 6:.0f}" r="14" fill="url(#mgw)"/><circle cx="{ex:.0f}" cy="{ey + 6:.0f}" r="4.5" fill="{p["warm"]}" stroke="{p["ink"]}" stroke-width="1.5"/>'
    return out


def thorns(rng, p, x, y, w, h):
    out = []
    xx = x
    base = y + h + 10
    while xx < x + w:
        th = rng.uniform(h * 0.6, h * 1.25)
        lean = rng.uniform(-14, 14)
        bw = rng.uniform(9, 16)
        out.append(f'<path d="M{xx - bw:.1f} {base} Q {xx + lean * 0.2:.1f} {base - th * 0.6:.1f} {xx + lean:.1f} {base - th:.1f} '
                   f'Q {xx + lean * 0.4 + 3:.1f} {base - th * 0.5:.1f} {xx + bw:.1f} {base} Z" fill="{p["thorn"]}" stroke="{p["ink"]}" stroke-width="2"/>'
                   f'<circle cx="{xx + lean:.1f}" cy="{base - th:.1f}" r="7" fill="url(#mgt)"/><circle cx="{xx + lean:.1f}" cy="{base - th:.1f}" r="2.6" fill="{p["thorn_tip"]}"/>')
        xx += rng.uniform(10, 20)
    for _ in range(3):  # плети
        pts = [(x + i * w / 8, y + h * 0.6 + rng.uniform(-14, 14)) for i in range(9)]
        out.append(f'<path d="M{pts[0][0]:.0f} {pts[0][1]:.0f} ' + " ".join(f"T {a:.0f} {b:.0f}" for a, b in pts[1:]) +
                   f'" stroke="{p["thorn"]}" stroke-width="6" fill="none"/>')
    return "".join(out)


def exit_arch(p, x, y):
    c1, c2 = p["exit"]
    return (f'<radialGradient id="ex" cx="50%" cy="60%" r="55%"><stop offset="0" stop-color="{c1}"/><stop offset="0.5" stop-color="{c2}" stop-opacity="0.8"/>'
            f'<stop offset="1" stop-color="{c2}" stop-opacity="0"/></radialGradient>'
            f'<ellipse cx="{x + 30}" cy="{y - 110}" rx="140" ry="180" fill="url(#ex)" opacity="0.55"/>'
            f'<path d="M{x - 40} {y} C {x - 50} {y - 160}, {x + 110} {y - 180}, {x + 100} {y} Z" fill="url(#ex)" stroke="{p["ink"]}" stroke-width="5"/>')


def pillar(rng, x, width, color, top, bottom, outline=None):
    left, right = [], []
    for i in range(13):
        t = i / 12
        yy = top + t * (bottom - top)
        pinch = 1 - 0.3 * math.sin(t * math.pi)
        flare = 1 + 1.2 * max(0, t - 0.8) ** 2 * 25
        j = rng.uniform(-0.06, 0.06)
        left.append((x - width / 2 * (pinch + j) * flare, yy))
        right.append((x + width / 2 * (pinch - j) * flare, yy))
    st = f' stroke="{outline}" stroke-width="3"' if outline else ""
    return f'<path d="{poly(left + list(reversed(right)))}" fill="{color}"{st}/>'


def fg_svgs(p, seed=9):
    """Тёмные силуэты переднего плана: трава снизу, корни сверху, валун."""
    rng = random.Random(seed)
    c, e = p["fg"], p["mid_edge"]
    grass_svg = (f'<ellipse cx="300" cy="330" rx="300" ry="110" fill="{c}"/>' + grass(rng, 300, 300, 230, 40, c) +
                 "".join(f'<circle cx="{rng.uniform(80, 520):.0f}" cy="{rng.uniform(120, 260):.0f}" r="{rng.uniform(2, 3.5):.1f}" fill="{p["accent"]}" opacity="0.8"/>' for _ in range(6)))
    roots_svg = (f'<ellipse cx="260" cy="-30" rx="270" ry="90" fill="{c}"/>' +
                 "".join(hanging_root(rng, 260 + rng.uniform(-200, 200), 0, rng.uniform(160, 380), rng.uniform(16, 34), c, c) for _ in range(8)))
    rock_svg = (f'<path d="M0 260 C 20 120, 160 40, 300 60 C 420 80, 500 170, 500 260 Z" fill="{c}" stroke="{e}" stroke-width="3"/>' +
                grass(rng, 250, 70, 60, 14, c))
    wrap = lambda w, h, body: f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w}" height="{h}"><defs></defs>{body}</svg>'
    return {"fg_grass": (wrap(600, 340, grass_svg), 600, 340), "fg_roots": (wrap(520, 420, roots_svg), 520, 420),
            "fg_rock": (wrap(500, 260, rock_svg), 500, 260)}



# ------------------------------------------------------------------ детали рельефа
def free_below(g, x, y):
    """Сколько px воздуха под точкой потолка (чтобы сталактиты и корни не перегораживали проходы)."""
    c, r = int(x // CELL), int(y // CELL)
    n = 0
    while at(g, r + n, c) not in SOLID and n < 40:
        n += 1
    return n * CELL


def stalactite(rng, p, x, y, length):
    """Сосулька породы: растёт из свода (основание уходит в камень и перекрывает его контур), с изгибом и уступами."""
    w = rng.uniform(12, 20) * (0.7 + length / 140)
    bend = rng.uniform(-0.25, 0.25) * length
    n = 6
    left, right = [], []
    for i in range(n + 1):
        t = i / n
        wd = w * (1 - t) ** 1.3 * (1 + 0.18 * math.sin(t * 9 + x))
        cx = x + bend * t ** 2
        yy = y - 16 + (length + 16) * t
        left.append((cx - wd, yy))
        right.append((cx + wd, yy))
    fill = poly(left + list(reversed(right)))
    side = lambda pts: "M" + " L".join(f"{a:.1f} {b:.1f}" for a, b in pts[2:])
    return (f'<path d="{fill}" fill="url(#stal)"/>'
            f'<path d="{side(left)} L {right[-1][0]:.1f} {right[-1][1]:.1f} ' + " ".join(f"L {a:.1f} {b:.1f}" for a, b in list(reversed(right))[:-2]) +
            f'" stroke="{p["ink"]}" stroke-width="3.4" fill="none" stroke-linejoin="round" stroke-linecap="round"/>'
            f'<path d="{side(left)}" stroke="{p["rock_edge"]}" stroke-width="2" fill="none" opacity="0.55" transform="translate(4 0)"/>')


def ember_crack(rng, p, x, y, nx, ny):
    """Светящаяся трещина в породе (Пепельные залы)."""
    tx, ty = -ny, nx
    pts = [(x, y)]
    for _ in range(4):
        x += tx * rng.uniform(10, 22) - nx * rng.uniform(4, 14)
        y += ty * rng.uniform(10, 22) - ny * rng.uniform(4, 14)
        pts.append((x, y))
    d = "M" + " L".join(f"{a:.1f} {b:.1f}" for a, b in pts)
    return (f'<path d="{d}" stroke="{p["accent"]}" stroke-width="7" fill="none" opacity="0.25" stroke-linecap="round"/>'
            f'<path d="{d}" stroke="{p["accent_light"]}" stroke-width="2.2" fill="none" stroke-linecap="round"/>')


def root_bridge(rng, p, g, r, c0, c1):
    """Корень-мост: тянется из породы в породу; оборванный конец — расщеп; висячий узел — подвешен на корнях к своду."""
    x0, x1, y = c0 * CELL, (c1 + 1) * CELL, r * CELL
    left_anchor, right_anchor = at(g, r, c0 - 1) == "#", at(g, r, c1 + 1) == "#"
    a0 = x0 - (34 if left_anchor else 6)
    a1 = x1 + (34 if right_anchor else 6)
    T = 36
    top, bot = [], []
    n = max(4, int((a1 - a0) / 26))
    for i in range(n + 1):
        t = i / n
        x = a0 + (a1 - a0) * t
        sag = 10 * math.sin(math.pi * t) if left_anchor and right_anchor else 0
        top.append((x, y + rng.uniform(-1.5, 1.5)))
        if left_anchor != right_anchor:  # растёт из одной стены: толстый у камня, тоньше к краю
            u = t if left_anchor else 1 - t
            thick = T * (1.45 - 0.75 * u) + rng.uniform(-3, 3)
        else:
            thick = T * (1 - 0.25 * math.sin(math.pi * t)) + sag + rng.uniform(-3, 3)
        if not left_anchor and t < 0.12:
            thick *= 0.55 + t * 3
        if not right_anchor and t > 0.88:
            thick *= 0.55 + (1 - t) * 3
        bot.append((x, y + thick))
    out = []
    # подвес для узла, который не держится за стены
    if not left_anchor and not right_anchor:
        for hx in (x0 + 14, (x0 + x1) / 2 + rng.uniform(-20, 20), x1 - 14):
            cy = (ceiling_above(g, r, int(hx // CELL)) + 1) * CELL
            out.append(hanging_cord(rng, p, hx, cy - 20, y + 10))
    body = poly(top + list(reversed(bot)))
    out.append(f'<path d="{body}" fill="{p["bark"]}" stroke="{p["ink"]}" stroke-width="4" stroke-linejoin="round"/>')
    for _ in range(int((a1 - a0) / 40) + 1):  # волокна коры
        bx = rng.uniform(a0 + 10, a1 - 30)
        by = y + rng.uniform(10, 26)
        out.append(f'<path d="M{bx:.0f} {by:.0f} q {rng.uniform(14, 26):.0f} {rng.uniform(-3, 3):.0f} {rng.uniform(30, 52):.0f} {rng.uniform(-2, 4):.0f}" '
                   f'stroke="{p["bark_dark"]}" stroke-width="2.4" fill="none" stroke-linecap="round"/>')
    out.append(f'<path d="M{a0 + 6:.0f} {y + 6:.0f} L {a1 - 6:.0f} {y + 6:.0f}" stroke="{p["bark_light"]}" stroke-width="3" opacity="0.8"/>')
    for _ in range(int((a1 - a0) / 60) + 1):  # корешки снизу
        hx = rng.uniform(a0 + 20, a1 - 20)
        out.append(hanging_root(rng, hx, y + T - 8, rng.uniform(20, 60), rng.uniform(3, 6), p["bark_dark"], p["ink"]))
    out.append(turf(rng, p, a0 + 10, y, a1 - a0 - 20, thin=True))
    if not left_anchor and right_anchor or (left_anchor and not right_anchor):  # расщеплённый конец
        ex = a0 if not left_anchor else a1
        sgn = -1 if not left_anchor else 1
        for k in range(3):
            out.append(f'<path d="M{ex - sgn * 8:.0f} {y + 8 + k * 8:.0f} l {sgn * rng.uniform(12, 22):.0f} {rng.uniform(-6, 8):.0f}" '
                       f'stroke="{p["bark_light"]}" stroke-width="3" stroke-linecap="round"/>')
    return "".join(out)


def hanging_cord(rng, p, x, y0, y1):
    mid = (y0 + y1) / 2
    sw = rng.uniform(-14, 14)
    return (f'<path d="M{x:.0f} {y0:.0f} Q {x + sw:.0f} {mid:.0f} {x:.0f} {y1:.0f}" stroke="{p["ink"]}" stroke-width="17" fill="none" stroke-linecap="round"/>'
            f'<path d="M{x:.0f} {y0:.0f} Q {x + sw:.0f} {mid:.0f} {x:.0f} {y1:.0f}" stroke="{p["bark"]}" stroke-width="10" fill="none" stroke-linecap="round"/>'
            f'<path d="M{x - 2:.0f} {y0:.0f} Q {x + sw - 2:.0f} {mid:.0f} {x - 2:.0f} {y1:.0f}" stroke="{p["bark_light"]}" stroke-width="2.5" fill="none" opacity="0.8"/>')


def shelf(rng, p, g, r, c0, c1):
    """Гриб-трутовик, растущий из стены: плоский верх (на нём стоят), пластинки снизу, светящиеся точки."""
    x0, x1, y = c0 * CELL, (c1 + 1) * CELL, r * CELL
    wall_left = at(g, r, c0 - 1) == "#"
    base, tip = (x0 - 16, x1 + 4) if wall_left else (x1 + 16, x0 - 4)
    span = tip - base
    pts = [(base, y - 2)]
    for i in range(1, 7):
        t = i / 6
        pts.append((base + span * t, y - 2 - 3 * math.sin(math.pi * t)))
    under = []
    for i in range(7):
        t = 1 - i / 6
        under.append((base + span * t, y + 4 + 34 * math.sqrt(max(0, 1 - t ** 2)) * (1 - 0.15 * t)))
    d = poly(pts + under)
    out = [f'<path d="{d}" fill="{p["shelf"]}" stroke="{p["ink"]}" stroke-width="3.5" stroke-linejoin="round"/>']
    for i in range(1, 6):  # пластинки
        t = i / 6
        out.append(f'<path d="M{base + span * t:.0f} {y + 6:.0f} L {base + span * t * 0.9:.0f} {y + 4 + 30 * math.sqrt(max(0, 1 - t ** 2)):.0f}" '
                   f'stroke="{p["shelf_dark"]}" stroke-width="2" opacity="0.8"/>')
    out.append(f'<path d="M{base:.0f} {y + 1:.0f} L {tip - (4 if wall_left else -4):.0f} {y + 1:.0f}" stroke="#FFFFFF" stroke-width="2" opacity="0.35"/>')
    for _ in range(3):
        sx = base + span * rng.uniform(0.25, 0.85)
        out.append(f'<circle cx="{sx:.0f}" cy="{y + rng.uniform(8, 16):.0f}" r="9" fill="url(#mg)"/>'
                   f'<circle cx="{sx:.0f}" cy="{y + rng.uniform(8, 16):.0f}" r="2.4" fill="{p["accent_light"]}"/>')
    return "".join(out)


def lantern(rng, p, x, y, ceil_y):
    return (hanging_cord(rng, p, x, ceil_y - 10, y - 12) +
            f'<circle cx="{x}" cy="{y}" r="110" fill="url(#lg)"/>'
            f'<path d="M{x - 13} {y - 12} Q {x - 18} {y + 8} {x} {y + 20} Q {x + 18} {y + 8} {x + 13} {y - 12} Z" '
            f'fill="{p["warm"]}" stroke="{p["ink"]}" stroke-width="3"/>'
            f'<ellipse cx="{x - 4}" cy="{y}" rx="4" ry="7" fill="#FFF6D8"/>'
            f'<path d="M{x - 15} {y - 13} L {x + 15} {y - 13}" stroke="{p["ink"]}" stroke-width="5" stroke-linecap="round"/>')


def turf(rng, p, x, y, w, thin=False):
    """Мох и трава по верхней кромке, с каплями-свесами."""
    if w < 12:
        return ""
    top = jag(rng, x, x + w, y - 3, step=22, amp=1.6)
    bot, xx = [], x + w
    while xx > x:
        drip = rng.uniform(14, 26) if rng.random() < 0.16 and not thin else rng.uniform(6, 10)
        bot.append((xx, y + drip))
        xx -= rng.uniform(14, 30)
    bot.append((x, y + 7))
    out = f'<path d="{poly(top + bot)}" fill="{p["moss"]}" stroke="{p["ink"]}" stroke-width="3" stroke-linejoin="round"/>'
    out += (f'<path d="M{top[0][0]:.1f} {top[0][1] + 2:.1f} ' + " ".join(f"L {a:.1f} {b + 2:.1f}" for a, b in top[1:]) +
            f'" stroke="{p["moss_light"]}" stroke-width="2.4" fill="none" stroke-linejoin="round" opacity="0.9"/>')
    for _ in range(int(w / (60 if thin else 38))):
        out += grass(rng, rng.uniform(x + 6, x + w - 6), y - 1, rng.uniform(10, 24 if thin else 30), rng.randint(3, 6), p["grass"], p["moss_light"])
    return out


def terrain_svg(zone, g, data, lanterns, seed=7):
    p = PAL[ZONES[zone]["palette"]]
    rng = random.Random(seed)
    W, Hh = data["width"], data["height"]
    loops = trace_air(g)
    shapes = [organic_loop(rng, lp) for lp in loops]
    air_d = " ".join(poly(pts) for pts, _ in shapes)
    rock_d = f"M-60 -60 H{W + 60} V{Hh + 60} H-60 Z " + air_d
    defs = (glow_defs(p) +
            f'<radialGradient id="lg"><stop offset="0" stop-color="{p["warm"]}" stop-opacity="0.55"/><stop offset="1" stop-color="{p["warm"]}" stop-opacity="0"/></radialGradient>'
            f'<clipPath id="rock"><path clip-rule="evenodd" d="{rock_d}"/></clipPath>'
            f'<linearGradient id="stal" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{p["rock_top"]}"/><stop offset="1" stop-color="{p["rock_bot"]}"/></linearGradient>'
            f'<filter id="soft" x="-5%" y="-5%" width="110%" height="110%"><feGaussianBlur stdDeviation="18"/></filter>'
            f'<filter id="soft2" x="-5%" y="-5%" width="110%" height="110%"><feGaussianBlur stdDeviation="5"/></filter>')
    back, mid, body, front = [], [], [], []

    for pr in data["props"]:
        if pr["type"] == "exit":
            back.append(exit_arch(p, pr["x"] - 30, pr["y"]))
    for h in data["hazards"]:
        back.append(thorns(rng, p, h["x"], h["y"] - 18, h["w"], CELL))

    # корни-мосты и полки — до породы, чтобы их концы уходили в камень
    for r, row in enumerate(g):
        for c0, c1 in runs_in_row(row, "="):
            mid.append(root_bridge(rng, p, g, r, c0, c1))
        for c0, c1 in runs_in_row(row, "m"):
            mid.append(shelf(rng, p, g, r, c0, c1))

    # порода: тёмная толща, светлее у кромки (объём), камни и трещины в краевой полосе, контур
    body.append(f'<path fill-rule="evenodd" d="{rock_d}" fill="{p["rock_bot"]}"/>')
    body.append(f'<g clip-path="url(#rock)"><path d="{air_d}" fill="none" stroke="{p["rock_top"]}" stroke-width="150" opacity="0.75" filter="url(#soft)"/>'
                f'<path d="{air_d}" fill="none" stroke="{p["rock_edge"]}" stroke-width="26" opacity="0.35" filter="url(#soft2)"/>')
    tex = []
    for pts, runs in shapes:
        for p0, p1, d in runs:
            nx, ny = LEFT(d)
            L = (abs(p1[0] - p0[0]) + abs(p1[1] - p0[1])) * CELL
            for t in range(20, int(L) - 10, 58):
                bx = p0[0] * CELL + d[0] * t - nx * rng.uniform(18, 150)
                by = p0[1] * CELL + d[1] * t - ny * rng.uniform(18, 150)
                if rng.random() < 0.45:
                    rx = rng.uniform(14, 34)
                    tex.append(f'<path d="M{bx - rx:.0f} {by:.0f} Q {bx - rx * 0.6:.0f} {by - rx * 0.55:.0f} {bx:.0f} {by - rx * 0.45:.0f} '
                               f'Q {bx + rx:.0f} {by - rx * 0.4:.0f} {bx + rx:.0f} {by + rx * 0.1:.0f} Q {bx:.0f} {by + rx * 0.4:.0f} {bx - rx:.0f} {by:.0f} Z" '
                               f'transform="rotate({rng.uniform(-30, 30):.0f} {bx:.0f} {by:.0f})" fill="{p["stone"]}" opacity="0.7"/>'
                               f'<path d="M{bx - rx * 0.7:.0f} {by - rx * 0.25:.0f} Q {bx:.0f} {by - rx * 0.5:.0f} {bx + rx * 0.7:.0f} {by - rx * 0.3:.0f}" '
                               f'transform="rotate({rng.uniform(-30, 30):.0f} {bx:.0f} {by:.0f})" stroke="{p["stone_edge"]}" stroke-width="2" fill="none" opacity="0.6"/>')
                if rng.random() < 0.35:
                    tex.append(f'<path d="M{bx:.0f} {by:.0f} q {rng.uniform(-30, 30):.0f} {rng.uniform(-30, 30):.0f} {rng.uniform(-60, 60):.0f} {rng.uniform(-50, 50):.0f}" '
                               f'stroke="{p["crack"]}" stroke-width="2.6" fill="none" stroke-linecap="round"/>')
    body.append("".join(tex) + "</g>")
    body.append(f'<path d="{air_d}" fill="none" stroke="{p["ink"]}" stroke-width="6" stroke-linejoin="round"/>')

    # кромки: мох сверху, свет слева-сверху, сталактиты и корни снизу, кристаллы/угли в стенах
    for pts, runs in shapes:
        for p0, p1, d in runs:
            kind = kind_of(d)
            nx, ny = LEFT(d)
            x0, y0 = p0[0] * CELL, p0[1] * CELL
            L = (abs(p1[0] - p0[0]) + abs(p1[1] - p0[1])) * CELL
            if kind == "floor":
                # мох — только где над полом не шипы
                cells = [int((x0 + d[0] * t) // CELL) for t in range(25, int(L), CELL)]
                r_air = int(y0 // CELL) - 1
                segs, cur = [], None
                for cc in cells:
                    ok = at(g, r_air, cc) != "^"
                    if ok and cur is None:
                        cur = [cc, cc]
                    elif ok:
                        cur[1] = cc
                    elif cur:
                        segs.append(cur)
                        cur = None
                if cur:
                    segs.append(cur)
                for a, b in segs:
                    xa, xb = max(min(x0, x0 + d[0] * L) + 18, a * CELL + 4), min(max(x0, x0 + d[0] * L) - 18, (b + 1) * CELL - 4)
                    if xb - xa < 34:  # ступенька в одну клетку — без травы
                        continue
                    front.append(turf(rng, p, xa, y0, xb - xa))
                    for _ in range(int((xb - xa) / 260)):
                        if rng.random() < 0.55:
                            mx = rng.uniform(xa + 20, xb - 20)
                            for _ in range(rng.randint(2, 3)):
                                front.append(mushroom(rng, p, mx + rng.uniform(-22, 22), y0 + 2, rng.uniform(6, 11), warm=rng.random() < 0.3))
            elif kind == "ceil":
                t = rng.uniform(20, 60)
                while t < L - 20:
                    x, y = x0 + d[0] * t, y0
                    room = free_below(g, x, y + 2)
                    roll = rng.random()
                    if roll < 0.3:  # кучка сосулек: одна большая и пара мелких рядом
                        big = min(rng.uniform(50, 130), room * 0.32)
                        front.append(stalactite(rng, p, x, y, big))
                        for _ in range(rng.randint(0, 2)):
                            front.append(stalactite(rng, p, x + rng.choice((-1, 1)) * rng.uniform(26, 44), y, big * rng.uniform(0.3, 0.6)))
                        t += rng.uniform(70, 140)
                    elif roll < 0.42:
                        front.append(hanging_root(rng, x, y - 6, min(rng.uniform(50, 160), room * 0.4), rng.uniform(9, 16), p["root"], p["ink"]))
                        t += rng.uniform(40, 90)
                    elif roll < 0.5 and zone == "roots" and room > 220:
                        front.append(vine(rng, p, x, y - 2, min(rng.uniform(50, 120), room * 0.4)))
                        t += rng.uniform(40, 80)
                    else:
                        t += rng.uniform(40, 90)
            else:
                if nx < 0:  # грань к свету (свет сверху слева)
                    front.append(f'<path d="M{x0 + 5:.0f} {y0:.0f} L {x0 + 5:.0f} {y0 + d[1] * L:.0f}" stroke="{p["rock_edge"]}" stroke-width="3" opacity="0.55"/>')
                for t in range(60, int(L) - 40, 130):
                    if rng.random() < 0.3:
                        x, y = x0, y0 + d[1] * t
                        if zone == "roots":
                            ang = -90 if nx < 0 else 90
                            front.append(f'<g transform="translate({x:.0f} {y:.0f}) rotate({ang + rng.uniform(-20, 20):.0f})">{crystal(rng, p, 0, 6, rng.uniform(9, 15))}</g>')
                        else:
                            front.append(ember_crack(rng, p, x - nx * 4, y, nx, ny))
    for x, y, cy in lanterns:
        front.append(lantern(rng, p, x, y, cy))
    svg_body = "".join(back + mid + body + front)
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {Hh}" width="{W}" height="{Hh}"><defs>{defs}</defs>{svg_body}</svg>'

# ------------------------------------------------------------------ фоны: глубина пещеры, а не «холмы»
def giant_root(rng, x, top, bottom, width, color, outline=None):
    """Огромный корень от свода до пола: изгибается, у основания расползается."""
    left, right = [], []
    bend = rng.uniform(-1, 1) * width * 1.2
    for i in range(17):
        t = i / 16
        yy = top + t * (bottom - top)
        cx = x + bend * math.sin(t * math.pi) + rng.uniform(-4, 4)
        wd = width * (0.75 + 0.25 * math.cos(t * math.pi * 2)) * (1 + 2.2 * max(0, t - 0.82) ** 1.5 * 6) * (1 + 1.6 * max(0, 0.12 - t) * 6)
        left.append((cx - wd / 2, yy))
        right.append((cx + wd / 2, yy))
    st = f' stroke="{outline}" stroke-width="3"' if outline else ""
    return f'<path d="{poly(left + list(reversed(right)))}" fill="{color}"{st}/>'


def band(rng, W, base, amp, top, color, edge, spikes, flip=False, Hh=0):
    """Силуэт свода (flip) или пола дальней пещеры со сталактитами/сталагмитами."""
    pts, x = [], -60
    while x < W + 60:
        y = base + rng.uniform(-amp, amp)
        pts.append((x, y))
        if rng.random() < spikes:
            L = rng.uniform(40, 150)
            pts.append((x + rng.uniform(14, 26), y + (L if flip else -L)))
        x += rng.uniform(50, 120)
    if flip:
        shape = [(-60, -60), (W + 60, -60)] + list(reversed(pts))
    else:
        shape = [(-60, Hh + 60)] + pts + [(W + 60, Hh + 60)]
    return f'<path d="{poly(shape)}" fill="{color}" stroke="{edge}" stroke-width="4" stroke-linejoin="round"/>'


def far_svg(p, W=2400, Hh=1200, seed=3):
    rng = random.Random(seed)
    s1, s2, s3, s4 = p["sky"]
    defs = (f'<linearGradient id="sky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{s1}"/><stop offset="0.45" stop-color="{s2}"/>'
            f'<stop offset="0.8" stop-color="{s3}"/><stop offset="1" stop-color="{s4}"/></linearGradient>'
            f'<linearGradient id="shaft" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{p["shaft"]}" stop-opacity="0.22"/>'
            f'<stop offset="1" stop-color="{p["shaft"]}" stop-opacity="0"/></linearGradient>'
            f'<radialGradient id="haze"><stop offset="0" stop-color="{p["haze"]}" stop-opacity="0.35"/><stop offset="1" stop-color="{p["haze"]}" stop-opacity="0"/></radialGradient>')
    b = [f'<rect width="{W}" height="{Hh}" fill="url(#sky)"/>']
    for _ in range(7):
        b.append(f'<ellipse cx="{rng.uniform(0, W):.0f}" cy="{rng.uniform(350, 850):.0f}" rx="{rng.uniform(300, 600):.0f}" ry="{rng.uniform(140, 260):.0f}" fill="url(#haze)"/>')
    for _ in range(7):  # лучи из трещин в своде
        x0, w0, sl = rng.uniform(0, W), rng.uniform(40, 120), rng.uniform(120, 300)
        b.append(f'<path d="M{x0:.0f} 0 L {x0 + w0:.0f} 0 L {x0 + w0 + sl:.0f} {Hh} L {x0 + sl - w0:.0f} {Hh} Z" fill="url(#shaft)"/>')
    x = rng.uniform(60, 220)
    while x < W:  # дальние корни-колонны, редкие и разные
        b.append(giant_root(rng, x, -40, Hh + 40, rng.uniform(50, 110), p["far2"]))
        x += rng.uniform(300, 560)
    b.append(band(rng, W, 150, 40, 0, p["far2"], p["far2"], 0.35, flip=True))
    b.append(band(rng, W, Hh - 170, 40, 0, p["far2"], p["far2"], 0.25, Hh=Hh))
    x = rng.uniform(0, 300)
    while x < W:
        b.append(giant_root(rng, x, -40, Hh + 40, rng.uniform(120, 200), p["far"]))
        x += rng.uniform(650, 950)
    for _ in range(40):
        b.append(hanging_root(rng, rng.uniform(0, W), 120, rng.uniform(80, 300), rng.uniform(6, 14), p["far_root"], p["far_root"]))
    for _ in range(90):
        b.append(f'<circle cx="{rng.uniform(0, W):.0f}" cy="{rng.uniform(100, Hh - 60):.0f}" r="{rng.uniform(1.2, 3):.1f}" '
                 f'fill="{p["accent"]}" opacity="{rng.uniform(0.25, 0.8):.2f}"/>')
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {Hh}" width="{W}" height="{Hh}"><defs>{defs}</defs>{"".join(b)}</svg>'


def mid_svg(p, W=3200, Hh=1300, seed=5):
    """Задняя стена пещеры: свод со сталактитами, пол со сталагмитами и грибами, между ними — корни-колонны."""
    rng = random.Random(seed)
    b = []
    x = rng.uniform(100, 400)
    while x < W:
        b.append(f'<g opacity="0.7">{giant_root(rng, x, -40, Hh + 40, rng.uniform(90, 160), p["mid_rock"], p["mid_edge"])}</g>')
        x += rng.uniform(1000, 1500)
    b.append(band(rng, W, 120, 50, 0, p["mid_rock"], p["mid_edge"], 0.4, flip=True))
    b.append(band(rng, W, Hh - 140, 50, 0, p["mid_rock"], p["mid_edge"], 0.3, Hh=Hh))
    for _ in range(int(W / 260)):
        b.append(mushroom(rng, p, rng.uniform(0, W), Hh - 140 + rng.uniform(10, 50), rng.uniform(7, 12), warm=rng.random() < 0.35))
    for _ in range(26):
        b.append(hanging_root(rng, rng.uniform(0, W), 110, rng.uniform(160, 460), rng.uniform(10, 24), p["mid_rock"], p["mid_edge"]))
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {Hh}" width="{W}" height="{Hh}"><defs>{glow_defs(p)}</defs>{"".join(b)}</svg>'


# ------------------------------------------------------------------ спрайты объектов уровня
def door_svg(p):
    """Корневая дверь: сплетённые корни с узлом-печатью."""
    rng = random.Random(11)
    W, Hh = 80, 230
    b = [f'<rect x="10" y="0" width="60" height="{Hh}" rx="14" fill="{p["bark_dark"]}" stroke="{p["ink"]}" stroke-width="4"/>']
    for i in range(5):
        x = 16 + i * 12
        b.append(f'<path d="M{x} 0 C {x + rng.uniform(-14, 14):.0f} 70, {x + rng.uniform(-14, 14):.0f} 150, {x} {Hh}" stroke="{p["ink"]}" stroke-width="12" fill="none"/>'
                 f'<path d="M{x} 0 C {x + rng.uniform(-14, 14):.0f} 70, {x + rng.uniform(-14, 14):.0f} 150, {x} {Hh}" stroke="{p["bark"]}" stroke-width="7" fill="none"/>')
    for y in (60, 130, 190):
        b.append(f'<path d="M8 {y} C 30 {y - 16}, 50 {y + 16}, 72 {y}" stroke="{p["ink"]}" stroke-width="11" fill="none"/>'
                 f'<path d="M8 {y} C 30 {y - 16}, 50 {y + 16}, 72 {y}" stroke="{p["bark_light"]}" stroke-width="6" fill="none"/>')
    b.append(f'<circle cx="40" cy="105" r="26" fill="url(#mgw)"/><circle cx="40" cy="105" r="10" fill="{p["warm"]}" stroke="{p["ink"]}" stroke-width="3"/>')
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {Hh}" width="{W}" height="{Hh}"><defs>{glow_defs(p)}</defs>{"".join(b)}</svg>', W, Hh


def debris_svg(p):
    """Горящий обломок свода (падает на арене во второй фазе)."""
    W, Hh = 80, 80
    b = (f'<circle cx="40" cy="42" r="36" fill="url(#mg)"/>'
         f'<path d="M14 40 L 26 16 L 50 12 L 66 30 L 62 56 L 38 66 L 18 58 Z" fill="{p["rock_top"]}" stroke="{p["ink"]}" stroke-width="4" stroke-linejoin="round"/>'
         f'<path d="M26 22 L 36 38 L 30 52 M 50 18 L 44 36 L 58 46" stroke="{p["accent"]}" stroke-width="4" fill="none" stroke-linecap="round"/>'
         f'<path d="M26 22 L 36 38 L 30 52 M 50 18 L 44 36 L 58 46" stroke="{p["accent_light"]}" stroke-width="1.6" fill="none" stroke-linecap="round"/>')
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {Hh}" width="{W}" height="{Hh}"><defs>{glow_defs(p)}</defs>{b}</svg>', W, Hh


# ------------------------------------------------------------------ сборка
def render(svg, w, h, k, hatch=True, scale=1):
    return H.render_sheet([style.ink(svg, seed=3, k=k, hatch=hatch)], w, h, scale, cols=1)[0]


def build_sprites():
    sprites = ROOT / "Assets" / "Art" / "Sprites"
    prev = ROOT / "Preview" / "sprites"
    prev.mkdir(parents=True, exist_ok=True)
    for name, (svg, w, h) in (("door", door_svg(PAL["roots"])), ("debris", debris_svg(PAL["ash"]))):
        im = render(svg, w, h, 1.0, hatch=name == "door", scale=2)
        im.save(sprites / f"{name}.png", optimize=True)
        im.resize((w, h)).save(prev / f"{name}.webp", quality=90, method=5)
    print("спрайты: door, debris")


def build(zone):
    g, data, lanterns = parse(zone)
    p = PAL[ZONES[zone]["palette"]]
    out = OUT / zone
    out.mkdir(parents=True, exist_ok=True)
    PREVIEW.mkdir(parents=True, exist_ok=True)
    W, Hh = data["width"], data["height"]

    # Рельеф для Unity — в двойном разрешении (PPU 200): на экране 2560–3024 px он не мылится.
    # Координаты в level.json остаются в пикселях уровня (×1), превью получает уменьшенную копию.
    terrain = render(terrain_svg(zone, g, data, lanterns), W, Hh, k=1.3, scale=TERRAIN_SCALE)
    for old in out.glob("terrain_*.png"):
        old.unlink()
    chunks = []
    for i, x0 in enumerate(range(0, W, CHUNK)):
        x1 = min(x0 + CHUNK, W)
        part = terrain.crop((x0 * TERRAIN_SCALE, 0, x1 * TERRAIN_SCALE, Hh * TERRAIN_SCALE))
        name = f"terrain_{i}.png"
        part.save(out / name, optimize=True)
        chunks.append(dict(file=name, x=x0, w=x1 - x0))
    terrain.resize((W, Hh), Image.LANCZOS).save(PREVIEW / f"{zone}_terrain.webp", quality=90, method=5)

    layers = {"bg_far": (far_svg(p), 2400, 1200, 3, False), "bg_mid": (mid_svg(p), 3200, 1300, 2, True)}
    for name, (svg, w, h, k, hatch) in layers.items():
        im = render(svg, w, h, k, hatch)
        im.save(out / f"{name}.png", optimize=True)
        im.save(PREVIEW / f"{zone}_{name}.webp", quality=86, method=5)
    for name, (svg, w, h) in fg_svgs(p).items():
        im = render(svg, w, h, 1.5)
        im.save(out / f"{name}.png", optimize=True)
        im.save(PREVIEW / f"{zone}_{name}.webp", quality=90, method=5)

    data["chunks"] = chunks
    (out / "level.json").write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"{zone}: {W}x{Hh}, {len(data['solids'])} коллайдеров, {len(data['enemies'])} врагов, {len(chunks)} кусков рельефа")
    return data


def main():
    args = sys.argv[1:]
    zones = [z for z in args if z in ZONES] or list(ZONES)
    js = PREVIEW / "levels.js"
    allData = {}
    if js.exists():
        try:
            allData = json.loads(js.read_text(encoding="utf-8").split("=", 1)[1].rstrip().rstrip(";"))
        except (ValueError, IndexError):
            allData = {}
    if "sprites" in args or not [a for a in args if a in ZONES]:
        build_sprites()
    for z in zones:
        allData[z] = build(z)
    js.write_text("window.LEVELS = " + json.dumps(allData, ensure_ascii=False) + ";\n", encoding="utf-8")


if __name__ == "__main__":
    main()
