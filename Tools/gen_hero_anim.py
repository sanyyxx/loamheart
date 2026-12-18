"""
Анимации героя (Огонёк) — генератор-риг.

Герой собирается из частей: ножки, тело-плащ, два листа капюшона, лицо, ядро, глаза, искры, клинок.
Каждый кадр = набор параметров позы (растяжение/сжатие, наклон, углы листьев, положение ног...).
Клипы описаны функциями ниже: кривые плавности, упреждение, запаздывание листьев (follow-through).

Запуск:  python3 Tools/gen_hero_anim.py           — все клипы
         python3 Tools/gen_hero_anim.py run idle  — только указанные
Выход:   Assets/Art/Anim/Hero/<clip>/<clip>_NN.png   (кадры 480×480, PPU 200, pivot = ноги)
         Assets/Art/Anim/Slash/slash_NN.png          (взмах клинка)
         Preview/anim/<clip>.png + clips.json         (листы для превью, кадры 240×240)
Нужны Google Chrome и Pillow.
"""
import base64
import json
import math
import subprocess
import sys
import tempfile
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import style  # noqa: E402  палитра + карандаш

ROOT = Path(__file__).resolve().parent.parent
OUT_UNITY = ROOT / "Assets" / "Art" / "Anim"
OUT_PREVIEW = ROOT / "Preview" / "anim"
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"

FRAME = 240          # размер кадра в SVG-единицах (рендер ×2 для Unity)
SCALE = 2
SHIFT = (40, 50)     # исходный рисунок героя 160×160 сдвинут в кадр 240×240
ROOT_PT = (80, 150)  # точка между ступнями в координатах исходного рисунка → (120, 200) в кадре
BASE = (80, 136)     # опорная точка тела: низ плаща (вокруг неё сжатие и наклон)

CYAN = "#9EE6FF"
OUTLINE = "#0B0F14"


# ---------------------------------------------------------------- математика
def lerp(a, b, t):
    return a + (b - a) * t


def ease_out(t):
    return 1 - (1 - t) ** 3


def ease_in(t):
    return t ** 3


def ease_io(t):
    return 3 * t * t - 2 * t * t * t


def ease_back(t, s=1.7):
    """С перелётом: выходит за 1 и возвращается — «пружинистость»."""
    t -= 1
    return t * t * ((s + 1) * t + s) + 1


def keys(t, pts, ease=ease_io):
    """Интерполяция по ключам [(t0, v0), (t1, v1), ...] с плавностью между ключами."""
    if t <= pts[0][0]:
        return pts[0][1]
    for (t0, v0), (t1, v1) in zip(pts, pts[1:]):
        if t <= t1:
            k = (t - t0) / (t1 - t0) if t1 > t0 else 1
            return lerp(v0, v1, ease(k))
    return pts[-1][1]


def body_point(p, pose):
    """Где окажется точка тела p после сжатия/наклона/смещения позы."""
    bx, by = BASE
    x, y = (p[0] - bx) * pose["sx"], (p[1] - by) * pose["sy"]
    a = math.radians(pose["lean"])
    rx = x * math.cos(a) - y * math.sin(a)
    ry = x * math.sin(a) + y * math.cos(a)
    return bx + pose["ox"] + rx, by + pose["oy"] + ry


def pose(**kw):
    p = dict(sx=1, sy=1, lean=0, ox=0, oy=0, back=0, front=0, core=1, halo=1, eyes=1, look=0,
             eyemode="normal", feet=((0, 0), (0, 0)), sparks=(), blade=None, ghosts=(), streaks=(),
             converge=(), alpha=1)
    p.update(kw)
    return p


# ---------------------------------------------------------------- рисование
DEFS = f"""
<radialGradient id="core" cx="45%" cy="40%" r="60%">
  <stop offset="0" stop-color="#FFFFFF"/><stop offset="0.45" stop-color="#C8F3FF"/>
  <stop offset="0.8" stop-color="{CYAN}"/><stop offset="1" stop-color="#4FB4DA"/></radialGradient>
<radialGradient id="halo" cx="50%" cy="50%" r="50%">
  <stop offset="0" stop-color="{CYAN}" stop-opacity="0.55"/><stop offset="1" stop-color="{CYAN}" stop-opacity="0"/></radialGradient>
<linearGradient id="cloak" x1="0" y1="0" x2="1" y2="1">
  <stop offset="0" stop-color="#34433A"/><stop offset="1" stop-color="#1F2A24"/></linearGradient>
<linearGradient id="blade" x1="0" y1="0" x2="1" y2="0">
  <stop offset="0" stop-color="{CYAN}" stop-opacity="0.2"/><stop offset="0.5" stop-color="#E6FAFF"/>
  <stop offset="1" stop-color="#FFFFFF"/></linearGradient>
"""

BACK_LEAF = """<path d="M74 48 C 58 26, 30 18, 10 28 C 26 30, 40 38, 48 50 C 36 46, 26 48, 18 56 C 36 54, 52 58, 62 66 Z"
 fill="#3F5246" stroke="#0B0F14" stroke-width="3" stroke-linejoin="round"/>
<path d="M66 54 C 50 40, 32 32, 16 30" stroke="#6E8270" stroke-width="1.6" fill="none" stroke-linecap="round"/>"""

CLOAK = """<path d="M80 40 C 112 42, 124 76, 118 106 C 114 128, 98 136, 80 136 C 60 136, 46 128, 44 106 C 40 76, 50 42, 80 40 Z"
 fill="url(#cloak)" stroke="#0B0F14" stroke-width="3.2" stroke-linejoin="round"/>
<g stroke="#141C18" stroke-width="2" fill="none" stroke-linecap="round" opacity="0.9">
 <path d="M54 92 C 52 104, 54 116, 60 126"/><path d="M62 112 C 62 120, 64 126, 68 132"/><path d="M112 114 C 110 122, 106 128, 100 132"/></g>
<path d="M60 50 C 54 60, 50 72, 50 86" stroke="#4E6456" stroke-width="2.4" fill="none" stroke-linecap="round"/>"""

FRONT_LEAF = """<path d="M58 50 C 74 30, 108 28, 128 44 C 138 52, 142 62, 140 70 C 134 62, 124 58, 116 58 C 122 62, 126 68, 126 74 C 116 64, 100 58, 84 58 C 74 58, 64 60, 56 64 Z"
 fill="#4A5E50" stroke="#0B0F14" stroke-width="3" stroke-linejoin="round"/>
<path d="M64 56 C 84 44, 110 42, 134 60" stroke="#7E9480" stroke-width="1.6" fill="none" stroke-linecap="round"/>
<g stroke="#7E9480" stroke-width="1.2" fill="none" stroke-linecap="round" opacity="0.8">
 <path d="M86 49 L 82 58"/><path d="M104 47 L 104 58"/><path d="M120 52 L 124 60"/></g>"""

GHOST = """<path d="M80 40 C 112 42, 124 76, 118 106 C 114 128, 98 136, 80 136 C 60 136, 46 128, 44 106 C 40 76, 50 42, 80 40 Z"/>
<path d="M58 50 C 74 30, 108 28, 128 44 C 138 52, 142 62, 140 70 C 120 60, 80 56, 56 64 Z"/>
<path d="M74 48 C 58 26, 30 18, 10 28 C 30 36, 48 50, 62 66 Z"/>"""


def body_transform(p):
    bx, by = BASE
    return (f'translate({bx + p["ox"]:.2f},{by + p["oy"]:.2f}) rotate({p["lean"]:.2f}) '
            f'scale({p["sx"]:.4f},{p["sy"]:.4f}) translate({-bx},{-by})')


def eyes_svg(p):
    o = max(p["eyes"], 0.05)
    lx = p["look"]
    if p["eyemode"] == "squeeze":  # зажмурился: > <
        return (f'<path d="M82 83 L 89 87 L 82 91" stroke="#0B1A22" stroke-width="2.4" fill="none" stroke-linecap="round" stroke-linejoin="round"/>'
                f'<path d="M102 83 L 95 87 L 102 91" stroke="#0B1A22" stroke-width="2.4" fill="none" stroke-linecap="round" stroke-linejoin="round"/>')
    if o < 0.2:  # закрыты: дуги
        return (f'<path d="M{83 + lx} 88 Q {86 + lx} 90 {89 + lx} 88" stroke="#0B1A22" stroke-width="2" fill="none" stroke-linecap="round"/>'
                f'<path d="M{95 + lx} 88 Q {98 + lx} 90 {101 + lx} 88" stroke="#0B1A22" stroke-width="2" fill="none" stroke-linecap="round"/>')
    return (f'<ellipse cx="{86 + lx}" cy="87" rx="2.2" ry="{4 * o:.2f}" fill="#0B1A22"/>'
            f'<ellipse cx="{98 + lx}" cy="87" rx="2.2" ry="{4 * o:.2f}" fill="#0B1A22"/>')


def leg_svg(hip, foot, bend):
    mx, my = (hip[0] + foot[0]) / 2, (hip[1] + foot[1]) / 2
    dx, dy = foot[0] - hip[0], foot[1] - hip[1]
    ln = math.hypot(dx, dy) or 1
    cx, cy = mx - dy / ln * bend, my + dx / ln * bend  # колено в сторону
    d = f"M{hip[0]:.1f} {hip[1]:.1f} Q {cx:.1f} {cy:.1f} {foot[0]:.1f} {foot[1]:.1f}"
    return (f'<path d="{d}" stroke="{OUTLINE}" stroke-width="9" stroke-linecap="round" fill="none"/>'
            f'<path d="{d}" stroke="#2A3A32" stroke-width="5" stroke-linecap="round" fill="none"/>')


def blade_svg(p):
    """Клинок-шип духа. Если задан prev (угол на прошлом кадре), рисуется «смаз» — светлый веер по пройденной дуге,
    как в рисованной анимации: глаз читает быстрый взмах, а не телепорт клинка."""
    b = p["blade"]
    if not b or b["alpha"] <= 0.01:
        return ""
    ox, oy = body_point(b["origin"], p)
    L = b["length"]
    w = b.get("width", 6)
    out = ""
    prev = b.get("prev")
    if prev is not None and abs(prev - b["angle"]) > 4:
        a0, a1 = math.radians(prev), math.radians(b["angle"])
        steps = 16
        outer, inner = [], []
        for k in range(steps + 1):
            u = k / steps
            a = a0 + (a1 - a0) * u
            r_in = L * (1.0 - 0.48 * u ** 0.7)      # хвост — тонкая нить у кончика, у клинка — широкая полоса
            outer.append((ox + math.cos(a) * L * 1.06, oy + math.sin(a) * L * 1.06))
            inner.append((ox + math.cos(a) * r_in, oy + math.sin(a) * r_in))
        d = "M" + " L".join(f"{x:.1f} {y:.1f}" for x, y in outer + inner[::-1]) + " Z"
        edge = "M" + " L".join(f"{x:.1f} {y:.1f}" for x, y in outer)
        sa = b.get("smear", 1) * b["alpha"]
        out += (f'<path d="{d}" fill="{CYAN}" opacity="{0.55 * sa:.2f}"/>'
                f'<path d="{edge}" stroke="#E6FAFF" stroke-width="7" fill="none" stroke-linecap="round" opacity="{0.55 * sa:.2f}"/>'
                f'<path d="{edge}" stroke="#FFFFFF" stroke-width="3" fill="none" stroke-linecap="round" opacity="{sa:.2f}"/>')
        mid = "M" + " L".join(f"{ox + math.cos(a0 + (a1 - a0) * k / steps) * L * (0.86 - 0.12 * k / steps):.1f} "
                              f"{oy + math.sin(a0 + (a1 - a0) * k / steps) * L * (0.86 - 0.12 * k / steps):.1f}"
                              for k in range(4, steps + 1))
        out += f'<path d="{mid}" stroke="#1E6E92" stroke-width="1.5" fill="none" stroke-linecap="round" opacity="{0.7 * sa:.2f}"/>'
    a = math.radians(b["angle"])
    ux, uy = math.cos(a), math.sin(a)
    nx, ny = -uy, ux
    tip = (ox + ux * L, oy + uy * L)
    # клинок слегка изогнут, как шип розы: бока — квадратичные кривые
    c1 = (ox + ux * L * 0.45 + nx * w * 1.5, oy + uy * L * 0.45 + ny * w * 1.5)
    c2 = (ox + ux * L * 0.45 - nx * w * 0.7, oy + uy * L * 0.45 - ny * w * 0.7)
    base1 = (ox + nx * w, oy + ny * w)
    base2 = (ox - nx * w, oy - ny * w)
    out += (f'<line x1="{ox:.1f}" y1="{oy:.1f}" x2="{tip[0]:.1f}" y2="{tip[1]:.1f}" stroke="{CYAN}" '
            f'stroke-width="{w * 4:.1f}" stroke-linecap="round" opacity="{0.25 * b["alpha"]:.2f}"/>')
    out += (f'<path d="M{base1[0]:.1f} {base1[1]:.1f} Q {c1[0]:.1f} {c1[1]:.1f} {tip[0]:.1f} {tip[1]:.1f} '
            f'Q {c2[0]:.1f} {c2[1]:.1f} {base2[0]:.1f} {base2[1]:.1f} Z" '
            f'fill="#E6FAFF" stroke="{OUTLINE}" stroke-width="1.8" stroke-linejoin="round" opacity="{b["alpha"]:.2f}"/>')
    out += (f'<line x1="{ox:.1f}" y1="{oy:.1f}" x2="{ox + ux * L * 0.8:.1f}" y2="{oy + uy * L * 0.8:.1f}" '
            f'stroke="#FFFFFF" stroke-width="1.6" stroke-linecap="round" opacity="{b["alpha"]:.2f}"/>')
    # узел-гарда у основания: маленький светящийся бутон
    out += (f'<circle cx="{ox:.1f}" cy="{oy:.1f}" r="{w * 0.9:.1f}" fill="{CYAN}" stroke="{OUTLINE}" stroke-width="1.6" '
            f'opacity="{b["alpha"]:.2f}"/>')
    return out


def hero_svg(p, pad=0):
    hip_back = body_point((70, 126), p)
    hip_front = body_point((90, 126), p)
    (f1x, f1y), (f2x, f2y) = p["feet"]
    foot_back = (62 + f1x, 151 + f1y)
    foot_front = (99 + f2x, 151 + f2y)

    parts = []
    # послеобразы (рывок)
    for gx, ga in p["ghosts"]:
        gp = dict(p, ox=p["ox"] + gx)
        parts.append(f'<g transform="{body_transform(gp)}" fill="{CYAN}" opacity="{ga:.2f}">{GHOST}</g>')
    # штрихи скорости
    for x1, y1, x2, a in p["streaks"]:
        parts.append(f'<line x1="{x1:.1f}" y1="{y1:.1f}" x2="{x2:.1f}" y2="{y1:.1f}" stroke="{CYAN}" stroke-width="2" '
                     f'stroke-linecap="round" opacity="{a:.2f}"/>')
    # искры
    for sx_, sy_, r, a in p["sparks"]:
        parts.append(f'<circle cx="{sx_:.1f}" cy="{sy_:.1f}" r="{r:.2f}" fill="{CYAN}" opacity="{a:.2f}"/>')
    # ноги
    parts.append(leg_svg(hip_back, foot_back, -4))
    parts.append(leg_svg(hip_front, foot_front, 4))
    # тело со всеми частями
    halo_r = 40 * p["halo"]
    core_r = 17 * p["core"]
    body = (f'<g transform="rotate({p["back"]:.2f} 68 54)">{BACK_LEAF}</g>'
            f'{CLOAK}'
            f'<g transform="rotate({p["front"]:.2f} 62 54)">{FRONT_LEAF}</g>'
            f'<circle cx="92" cy="88" r="{halo_r:.1f}" fill="url(#halo)"/>'
            f'<ellipse cx="91" cy="88" rx="24" ry="26" fill="#0A0F13" stroke="#0B0F14" stroke-width="2"/>'
            f'<circle cx="92" cy="89" r="{core_r:.2f}" fill="url(#core)"/>'
            f'{eyes_svg(p)}'
            f'<circle cx="{86 + p["look"] * 0.5:.1f}" cy="79" r="{2.4 * min(p["core"], 1.3):.2f}" fill="#FFFFFF" opacity="0.9"/>')
    parts.append(f'<g transform="{body_transform(p)}">{body}</g>')
    # частицы, стягивающиеся к ядру (лечение)
    for cx_, cy_, r, a in p["converge"]:
        parts.append(f'<circle cx="{cx_:.1f}" cy="{cy_:.1f}" r="{r:.2f}" fill="#E6FAFF" opacity="{a:.2f}"/>')
    parts.append(blade_svg(p))

    inner = "".join(parts)
    F = FRAME + 2 * pad
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {F} {F}" width="{F}" height="{F}">'
            f'<defs>{DEFS}</defs><g transform="translate({SHIFT[0] + pad},{SHIFT[1] + pad})" opacity="{p["alpha"]:.2f}">{inner}</g></svg>')


# ---------------------------------------------------------------- искры
def drift_sparks(t, n=4, origin=(40, 100), spread=30, rise=50, seed=1):
    """Искры медленно поднимаются от спины и гаснут; зациклено по t∈[0,1)."""
    out = []
    for k in range(n):
        ph = (t + k / n) % 1
        rnd = math.sin((k + 1) * 12.9898 * seed) * 43758.5453 % 1
        x = origin[0] - ph * spread * (0.6 + rnd) + math.sin(ph * 6.28 + k) * 4
        y = origin[1] - ph * rise * (0.6 + rnd * 0.8)
        a = math.sin(ph * math.pi) * 0.85
        out.append((x, y, 1.4 + 1.6 * (1 - ph), a))
    return out


def trail_sparks(t, n=6, y0=96, speed=90):
    """Шлейф искр за бегущим героем."""
    out = []
    for k in range(n):
        ph = (t + k / n) % 1
        x = 44 - ph * speed
        y = y0 + math.sin(ph * 9 + k * 2) * 10 - ph * 12
        out.append((x, y, 2.6 * (1 - ph) + 0.6, 0.9 * (1 - ph)))
    return out


# ---------------------------------------------------------------- клипы
# Каждый клип: (кадров, fps, зацикленный, функция кадра i → поза)
def idle(i, n):
    t = i / n
    ph = 2 * math.pi * t
    blink = {34: 0.55, 35: 0.1, 36: 0.1, 37: 0.6}.get(i, 1)
    return pose(sy=1 + 0.03 * math.sin(ph), sx=1 - 0.018 * math.sin(ph),
                back=5 * math.sin(ph - 0.7), front=-3.5 * math.sin(ph - 1.0),
                core=1 + 0.06 * math.sin(2 * ph), halo=1 + 0.14 * math.sin(2 * ph),
                eyes=blink, look=0.8 * math.sin(ph * 0.5),
                sparks=drift_sparks(t, 4, origin=(44, 108)))


def run(i, n):
    t = i / n
    ph = 2 * math.pi * t
    c2 = math.cos(2 * ph)
    feet = []
    for off in (0, math.pi):
        a = ph + off
        feet.append((22 * math.sin(a) + 6, -13 * max(0.0, math.cos(a))))
    return pose(lean=10 + 2.5 * math.sin(2 * ph), oy=-6 * abs(math.sin(ph)) + 1,
                sy=1 - 0.055 * c2, sx=1 + 0.045 * c2,
                back=-14 + 7 * math.sin(2 * ph - 1.2), front=-6 + 5 * math.sin(2 * ph - 1.6),
                core=1.06, halo=1.12, look=1.5, feet=tuple(feet),
                sparks=trail_sparks(t, 6))


def jump_start(i, n):
    t = i / (n - 1)
    sy = keys(t, [(0, 1), (0.45, 0.78), (1, 1.16)])
    return pose(sy=sy, sx=1 / math.sqrt(sy), back=keys(t, [(0, 0), (0.45, -10), (1, 18)]),
                front=keys(t, [(0, 0), (0.45, 8), (1, -10)]),
                feet=((-4 * t, 0), (4 * t, 0)), eyes=keys(t, [(0, 1), (0.45, 0.7), (1, 1.1)]),
                core=keys(t, [(0, 1), (0.45, 0.94), (1, 1.12)]))


def jump_rise(i, n):
    t = i / n
    w = math.sin(2 * math.pi * t)
    return pose(sy=1.12 + 0.02 * w, sx=0.92, lean=-2, oy=-2,
                back=22 + 4 * w, front=-12 + 3 * w, feet=((8, -14), (-6, -18)),
                eyes=1.1, core=1.1, halo=1.15,
                sparks=[(62 + 8 * math.sin(k * 2 + t * 6), 150 + 14 * ((t + k / 3) % 1), 2, 0.7 * (1 - (t + k / 3) % 1)) for k in range(3)])


def jump_apex(i, n):
    t = i / (n - 1)
    sy = keys(t, [(0, 1.1), (1, 0.99)], ease_out)
    return pose(sy=sy, sx=1 / math.sqrt(sy), oy=-2,
                back=keys(t, [(0, 20), (1, -6)]), front=keys(t, [(0, -10), (1, -16)]),
                feet=((keys(t, [(0, 8), (1, 2)]), keys(t, [(0, -14), (1, -8)])),
                      (keys(t, [(0, -6), (1, 2)]), keys(t, [(0, -18), (1, -6)]))),
                eyes=1.05, core=1.05, halo=1.1)


def fall(i, n):
    t = i / n
    w = math.sin(2 * math.pi * t)
    w2 = math.sin(4 * math.pi * t + 1)
    return pose(sy=1.05, sx=0.97, oy=-2, back=-22 + 5 * w2, front=-22 + 6 * w,
                feet=((2 + 2 * w, 6), (-2 - 2 * w, 8)), eyes=1.2, look=0.5,
                core=1.02, halo=1.05)


def land(i, n):
    t = i / (n - 1)
    sy = keys(t, [(0, 0.7), (0.18, 0.76), (0.45, 1.07), (0.7, 0.98), (1, 1)])
    return pose(sy=sy, sx=1 / math.sqrt(sy), oy=keys(t, [(0, 2), (0.45, -1), (1, 0)]),
                back=keys(t, [(0, -16), (0.45, 10), (0.75, -3), (1, 0)]),
                front=keys(t, [(0, 14), (0.45, -8), (0.75, 3), (1, 0)]),
                feet=((keys(t, [(0, -9), (1, 0)]), 0), (keys(t, [(0, 9), (1, 0)]), 0)),
                eyes=keys(t, [(0, 0.5), (0.4, 1), (1, 1)]),
                core=keys(t, [(0, 0.92), (0.45, 1.08), (1, 1)]))


def dash(i, n):
    t = i / (n - 1)
    if i < 2:  # сжатие перед рывком
        k = i / 1
        return pose(sx=lerp(1, 0.86, k), sy=lerp(1, 1.08, k), lean=lerp(0, -8, k), back=6, front=6, eyes=0.8)
    if i < 7:  # рывок: растянут, листья прижаты, послеобразы
        k = (i - 2) / 4
        streaks = [(-30 - 20 * s, 70 + s * 24, 30 - 10 * s, 0.7 - 0.12 * s) for s in range(4)]
        return pose(sx=1.32 - 0.06 * k, sy=0.82 + 0.03 * k, lean=14, oy=-4,
                    back=-30, front=-20, eyes=0.55, look=2, core=1.2, halo=1.4,
                    feet=((-14, -10), (-4, -12)),
                    ghosts=((-30, 0.35), (-60, 0.18)), streaks=streaks)
    k = (i - 7) / (n - 8)  # выход из рывка с перелётом
    sx = keys(k, [(0, 1.18), (0.5, 0.96), (1, 1)])
    return pose(sx=sx, sy=1 / sx, lean=keys(k, [(0, 10), (1, 0)]), back=keys(k, [(0, -18), (0.6, 6), (1, 0)]),
                front=keys(k, [(0, -12), (0.6, 4), (1, 0)]), eyes=keys(k, [(0, 0.7), (1, 1)]),
                ghosts=((-18, 0.2 * (1 - k)),))


# Удар делится на фазы (t от 0 до 1): замах 0–0.17 → взмах 0.17–0.33 (2 кадра со смазом) → инерция 0.33–0.55 → возврат.
# Углы клинка: 0 — вперёд, 90 — вниз, −90 — вверх (как в SVG).
ATTACKS = {
    # вбок А: снизу вверх, восходящий росчерк
    "side":  dict(origin=(116, 100), angle=[(0, 80), (0.17, 118), (0.25, 40), (0.33, -48), (0.5, -64), (1, -58)], length=86),
    # вбок Б: сверху вниз, рубящий
    "side2": dict(origin=(112, 82), angle=[(0, -70), (0.17, -112), (0.25, -28), (0.33, 52), (0.5, 70), (1, 64)], length=88),
    # вверх: из-под руки через голову назад
    "up":    dict(origin=(96, 50), angle=[(0, 10), (0.17, 36), (0.25, -40), (0.33, -118), (0.5, -138), (1, -132)], length=82),
    # вниз (в воздухе): веером под собой, от груди назад
    "down":  dict(origin=(86, 132), angle=[(0, -8), (0.17, -26), (0.25, 52), (0.33, 128), (0.5, 146), (1, 140)], length=80),
}


def _attack(i, n, kind):
    t = i / (n - 1)
    dt = 1 / (n - 1)
    spec = ATTACKS[kind]
    anticip = keys(t, [(0, 0), (0.17, 1), (0.25, 0)], ease_out)                  # замах
    strike = keys(t, [(0.17, 0), (0.3, 1), (0.55, 0.8), (1, 0)], ease_out)        # удар и затухание
    alpha = keys(t, [(0, 0.35), (0.17, 0.7), (0.22, 1), (0.6, 1), (0.85, 0)])
    ang = keys(t, spec["angle"])
    prev = keys(max(0.0, t - dt), spec["angle"]) if 0.2 < t < 0.42 else None
    grow = ease_out(min(1.0, 0.45 + t * 2.2))
    blade = dict(origin=spec["origin"], angle=ang, prev=prev, length=spec["length"] * grow, alpha=alpha,
                 width=6 + 1.5 * strike, smear=1 if t < 0.3 else 0.6)
    squeeze = "squeeze" if 0.08 < t < 0.24 else "normal"   # зажмурился на замахе
    core = 1 + 0.25 * strike
    halo = 1 + 0.6 * strike
    if kind == "side":   # присел и откинулся → выпрямился вверх-вперёд с шагом
        return pose(sy=1 - 0.09 * anticip + 0.1 * strike, sx=1 + 0.06 * anticip - 0.05 * strike, lean=-14 * anticip + 16 * strike,
                    oy=4 * anticip - 5 * strike, ox=-3 * anticip + 7 * strike, back=14 * anticip - 28 * strike, front=10 * anticip - 18 * strike,
                    feet=((-8 * anticip - 4 * strike, 0), (4 * anticip + 12 * strike, 0)), look=2 * strike, eyemode=squeeze,
                    core=core, halo=halo, blade=blade)
    if kind == "side2":  # вытянулся вверх → рубанул, присев
        return pose(sy=1 + 0.1 * anticip - 0.13 * strike, sx=1 - 0.05 * anticip + 0.09 * strike, lean=-8 * anticip + 22 * strike,
                    oy=-5 * anticip + 4 * strike, ox=-2 * anticip + 8 * strike, back=-14 * anticip + 22 * strike, front=-10 * anticip + 14 * strike,
                    feet=((-6 * strike, 0), (14 * strike, 0)), look=2 * strike, eyemode=squeeze, core=core, halo=halo, blade=blade)
    if kind == "up":     # присел → вытянулся вверх, листья взметнулись
        return pose(sy=1 - 0.1 * anticip + 0.16 * strike, sx=1 + 0.07 * anticip - 0.08 * strike, lean=8 * anticip - 12 * strike,
                    oy=5 * anticip - 8 * strike, back=-10 * anticip + 30 * strike, front=12 * anticip - 28 * strike,
                    feet=((-5 * strike, 0), (5 * strike, 0)), look=1, eyemode=squeeze, core=core, halo=halo, blade=blade)
    # down: в воздухе, поджался → раскрылся вниз
    return pose(sy=1 - 0.08 * anticip + 0.08 * strike, lean=-10 * anticip + 28 * strike, oy=-6,
                back=14 * anticip + 26 * strike, front=-10 * anticip - 20 * strike,
                feet=((6, -16 - 4 * anticip), (-6, -18 - 4 * anticip)), look=1.5, eyemode=squeeze, core=core, halo=halo, blade=blade)


def attack_side(i, n):
    return _attack(i, n, "side")


def attack_side2(i, n):
    return _attack(i, n, "side2")


def attack_up(i, n):
    return _attack(i, n, "up")


def attack_down(i, n):
    return _attack(i, n, "down")


def hurt(i, n):
    t = i / (n - 1)
    hit = keys(t, [(0, 1), (0.35, 0.8), (1, 0)], ease_out)
    flick = [0.55, 1.35, 0.7, 1.25, 0.9, 1.1, 1, 1][i] if i < 8 else 1
    return pose(sx=1 + 0.22 * hit, sy=1 - 0.16 * hit, lean=-20 * hit, ox=-4 * hit,
                back=22 * hit, front=-24 * hit, eyemode="squeeze" if t < 0.6 else "normal",
                core=flick, halo=flick, feet=((-6 * hit, 0), (-2 * hit, -6 * hit)))


def heal(i, n):
    t = i / n
    ph = 2 * math.pi * t
    conv = []
    for k in range(8):
        q = (t * 2 + k / 8) % 1
        ang = k * 0.785 + 0.6
        r = 70 * (1 - ease_in(q))
        conv.append((92 + math.cos(ang) * r, 89 + math.sin(ang) * r, 2.6 * (1 - q) + 0.8, math.sin(q * math.pi)))
    return pose(sy=0.97 + 0.015 * math.sin(ph), sx=1.02, oy=1,
                back=14 + 4 * math.sin(ph), front=-14 - 4 * math.sin(ph + 0.5),
                eyes=0.1, core=1.25 + 0.12 * math.sin(2 * ph), halo=1.7 + 0.25 * math.sin(2 * ph),
                converge=conv, feet=((-4, 0), (4, 0)))


def wall_slide(i, n):
    """Скольжение по стене: стена слева (за спиной), герой смотрит от стены. Листья сдувает вверх."""
    t = i / n
    ph = 2 * math.pi * t
    dust = []
    for k in range(5):
        q = (t + k / 5) % 1
        dust.append((28 + 6 * math.sin(k * 3 + q * 4), 150 - q * 70, 2.4 * (1 - q) + 0.6, 0.85 * (1 - q)))
    return pose(sx=0.9, sy=1.06, lean=-9 + 1.2 * math.sin(2 * ph), ox=-6,
                back=30 + 6 * math.sin(2 * ph), front=-22 + 5 * math.sin(2 * ph + 1),
                feet=((-12, -22), (4, -4 + 2 * math.sin(2 * ph))), eyes=0.75, look=1.5,
                core=1.02, halo=1.05, sparks=dust)


def wall_jump(i, n):
    """Толчок от стены: сжатие у стены → вытягивается по диагонали прочь от неё."""
    t = i / (n - 1)
    sq = keys(t, [(0, 1), (0.25, 0), (1, 0)])
    st = keys(t, [(0, 0), (0.3, 1), (1, 0.25)], ease_out)
    return pose(sx=1 - 0.12 * sq + 0.08 * st, sy=1 - 0.1 * sq + 0.14 * st, lean=-10 * sq + 16 * st, ox=-8 * sq,
                back=20 * sq - 18 * st, front=10 * sq - 14 * st, feet=((-16 * st - 8, -10 * st), (-10 * st, -16 * st)),
                eyes=1.1, look=2, core=1 + 0.12 * st, halo=1 + 0.25 * st,
                sparks=[(30 - 30 * t - k * 6, 120 + k * 12 - 10 * t, 3 * (1 - t) + 0.5, 0.9 * (1 - t)) for k in range(4)])


def death(i, n):
    t = i / (n - 1)
    hit = keys(t, [(0, 1), (0.2, 0.6), (0.3, 0)])
    slump = keys(t, [(0.15, 0), (0.6, 1)], ease_in)
    fade = keys(t, [(0.45, 1), (1, 0)])
    flick = 1 if t < 0.45 else (0.6 + 0.4 * math.sin(i * 2.7)) * fade
    return pose(sx=1 + 0.2 * hit + 0.18 * slump, sy=1 - 0.15 * hit - 0.32 * slump,
                lean=-18 * hit - 14 * slump, oy=8 * slump,
                back=20 * hit - 26 * slump, front=-20 * hit + 30 * slump,
                eyemode="squeeze" if t < 0.3 else "normal", eyes=0.1 if t >= 0.3 else 1,
                core=max(flick, 0.05) * lerp(1, 0.4, slump), halo=max(flick, 0) * lerp(1, 0.3, slump),
                feet=((-10 * slump, 0), (10 * slump, 0)))


PAD = {"attack_side": 40, "attack_side2": 40, "attack_up": 40, "attack_down": 40}  # поля кадра под клинок

CLIPS = {
    # имя: (кадров, fps, loop, функция)
    "idle":        (48, 24, True, idle),
    "run":         (16, 24, True, run),
    "jump_start":  (5, 30, False, jump_start),
    "jump_rise":   (8, 18, True, jump_rise),
    "jump_apex":   (7, 24, False, jump_apex),
    "fall":        (8, 18, True, fall),
    "land":        (9, 30, False, land),
    "dash":        (12, 30, False, dash),
    "attack_side": (13, 30, False, attack_side),
    "attack_side2": (13, 30, False, attack_side2),
    "attack_up":   (13, 30, False, attack_up),
    "attack_down": (13, 30, False, attack_down),
    "hurt":        (8, 24, False, hurt),
    "heal":        (32, 24, True, heal),
    "death":       (24, 20, False, death),
    "wall_slide":  (12, 18, True, wall_slide),
    "wall_jump":   (8, 30, False, wall_jump),
}


# ---------------------------------------------------------------- взмах клинка (эффект)
SLASH_W, SLASH_H = 260, 300


def slash_svg(i, n, flip=False):
    """Серп света, который «протягивается» по дуге: голова бежит от нижнего кончика к верхнему, хвост догоняет и гаснет.
    flip — зеркально (сверху вниз) для второго удара комбо. Слои: свечение, тело с градиентом, белая кромка,
    тёмные штрихи скорости, осколки листьев и искры, слетающие с головы."""
    t = i / (n - 1)
    cx, cy = 44, SLASH_H / 2
    R = 150 * keys(t, [(0, 0.9), (1, 1.1)], ease_out)
    A = math.radians(80)
    head = lerp(A, -A, ease_out(min(1.0, 0.22 + t / 0.36)))
    tail = lerp(A, -A, ease_in(max(0.0, min(1.0, (t - 0.06) / 0.9))))
    alpha = keys(t, [(0, 0.9), (0.12, 1), (0.6, 0.9), (1, 0)])
    W = 46 * keys(t, [(0, 0.7), (0.25, 1), (1, 0.35)])
    sy = 0.8
    fy = -1 if flip else 1

    def pt(ang, r):
        return cx + r * math.cos(ang), cy + fy * r * math.sin(ang) * sy

    steps = 28
    outer, inner = [], []
    for k in range(steps + 1):
        u = k / steps
        a = lerp(tail, head, u)
        w = W * math.sin(math.pi * min(1.0, u * 1.02)) ** 0.8 * (0.45 + 0.55 * u)   # толще к голове, острые концы
        outer.append(pt(a, R))
        inner.append(pt(a, R - w - 2))
    body = "M" + " L".join(f"{x:.1f} {y:.1f}" for x, y in outer + inner[::-1]) + " Z"
    edge = "M" + " L".join(f"{x:.1f} {y:.1f}" for x, y in outer)
    lines = ""
    for r, a_from, op in ((0.86, 0.25, 0.55), (0.76, 0.45, 0.4), (0.92, 0.6, 0.35)):
        seg = [pt(lerp(tail, head, a_from + (1 - a_from) * k / 12), R - W * (1 - r) * 2.2) for k in range(13)]
        lines += (f'<path d="M' + " L".join(f"{x:.1f} {y:.1f}" for x, y in seg) +
                  f'" stroke="#1E6E92" stroke-width="1.6" fill="none" stroke-linecap="round" opacity="{op:.2f}"/>')
    flecks = ""
    for k in range(7):
        rnd = (math.sin((k + 1) * 78.233) * 43758.5453) % 1
        born = 0.08 + 0.05 * k
        if t < born:
            continue
        q = t - born
        a = lerp(A, -A, ease_out(min(1.0, 0.22 + born / 0.36))) + (rnd - 0.5) * 0.3
        dist = R + 6 + q * (150 + 120 * rnd)
        x, y = pt(a, dist)
        y += 160 * q * q
        fade = max(0.0, 1 - q * 2.2)
        if k % 3 == 0:  # осколок листа
            rot = math.degrees(a) * fy + q * 720 * (1 if rnd > 0.5 else -1)
            flecks += (f'<path d="M-6 0 Q 0 -4 7 0 Q 0 4 -6 0 Z" fill="#6AD86E" stroke="#0B0F14" stroke-width="1.2" '
                       f'transform="translate({x:.1f},{y:.1f}) rotate({rot:.0f})" opacity="{fade:.2f}"/>')
        else:
            flecks += f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{(2.8 - 1.6 * q * 2) if q < 0.5 else 1:.2f}" fill="#E6FAFF" opacity="{fade:.2f}"/>'
    gy1, gy2 = (1, 0) if not flip else (0, 1)
    defs = (f'<linearGradient id="s" x1="0" y1="{gy1}" x2="0" y2="{gy2}"><stop offset="0" stop-color="{CYAN}" stop-opacity="0.15"/>'
            f'<stop offset="0.55" stop-color="{CYAN}" stop-opacity="0.85"/><stop offset="1" stop-color="#FFFFFF"/></linearGradient>'
            f'<filter id="b" x="-20%" y="-20%" width="140%" height="140%"><feGaussianBlur stdDeviation="7"/></filter>')
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {SLASH_W} {SLASH_H}" width="{SLASH_W}" height="{SLASH_H}">'
            f'<defs>{defs}</defs><g opacity="{alpha:.2f}">'
            f'<path d="{body}" fill="{CYAN}" opacity="0.45" filter="url(#b)"/>'
            f'<path d="{body}" fill="url(#s)"/>'
            f'{lines}'
            f'<path d="{edge}" stroke="#0B0F14" stroke-width="{2.6:.1f}" fill="none" stroke-linecap="round" opacity="0.5"/>'
            f'<path d="{edge}" stroke="#FFFFFF" stroke-width="{3.4 * (W / 46) + 0.6:.2f}" fill="none" stroke-linecap="round"/>'
            f'{flecks}</g></svg>')


HIT_W = HIT_H = 200


def hit_svg(i, n):
    """Вспышка попадания: вытянутая четырёхлучевая звезда по направлению удара, кольцо и осколки. Смотрит вправо."""
    t = i / (n - 1)
    c = HIT_W / 2
    k = keys(t, [(0, 1), (0.3, 0.75), (1, 0)], ease_out)
    ring = 18 + 70 * ease_out(t)
    star_l, star_w = 90 * k + 10, 16 * k + 2
    star = (f'M{c - star_l} {c} Q {c} {c - star_w * 0.35} {c} {c - star_w * 2.2} Q {c + star_w * 0.35} {c} {c + star_l * 0.75} {c} '
            f'Q {c} {c + star_w * 0.35} {c} {c + star_w * 2.2} Q {c - star_w * 0.35} {c} {c - star_l} {c} Z')
    shards = ""
    for j in range(6):
        a = (j / 6) * 2 * math.pi + 0.4
        d1, d2 = 20 + 60 * ease_out(t), 34 + 80 * ease_out(t)
        shards += (f'<line x1="{c + math.cos(a) * d1:.1f}" y1="{c + math.sin(a) * d1:.1f}" x2="{c + math.cos(a) * d2:.1f}" '
                   f'y2="{c + math.sin(a) * d2:.1f}" stroke="#FFFFFF" stroke-width="{3 * (1 - t) + 0.5:.2f}" stroke-linecap="round" opacity="{1 - t:.2f}"/>')
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {HIT_W} {HIT_H}" width="{HIT_W}" height="{HIT_H}">'
            f'<defs><radialGradient id="h"><stop offset="0" stop-color="#FFFFFF"/><stop offset="0.4" stop-color="{CYAN}" stop-opacity="0.6"/>'
            f'<stop offset="1" stop-color="{CYAN}" stop-opacity="0"/></radialGradient></defs>'
            f'<circle cx="{c}" cy="{c}" r="{60 * k + 6:.1f}" fill="url(#h)" opacity="{k:.2f}"/>'
            f'<circle cx="{c}" cy="{c}" r="{ring:.1f}" fill="none" stroke="#E6FAFF" stroke-width="{5 * (1 - t) + 0.5:.2f}" opacity="{(1 - t) * 0.9:.2f}"/>'
            f'{shards}'
            f'<path d="{star}" fill="#FFFFFF" stroke="#0B0F14" stroke-width="2" stroke-linejoin="round" opacity="{min(1, k * 1.4):.2f}"/>'
            f'</svg>')


# ---------------------------------------------------------------- рендер
def render_sheet(svgs, w, h, scale, cols):
    """Рендерит список SVG одним листом через headless Chrome, возвращает список кадров (PIL)."""
    pw, ph = w * scale, h * scale
    rows = math.ceil(len(svgs) / cols)
    imgs = "".join(
        f'<img style="position:absolute;left:{(k % cols) * pw}px;top:{(k // cols) * ph}px;width:{pw}px;height:{ph}px" '
        f'src="data:image/svg+xml;base64,{base64.b64encode(s.encode()).decode()}">' for k, s in enumerate(svgs))
    with tempfile.TemporaryDirectory() as tmp:
        page = Path(tmp) / "s.html"
        shot = Path(tmp) / "s.png"
        page.write_text(f'<html><body style="margin:0;background:transparent">{imgs}</body></html>', encoding="utf-8")
        subprocess.run([CHROME, "--headless=new", "--disable-gpu", "--hide-scrollbars",
                        "--default-background-color=00000000",
                        f"--window-size={max(cols * pw, 600)},{max(rows * ph, 600)}", f"--screenshot={shot}", page.as_uri()],
                       check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                       timeout=max(120, cols * pw * rows * ph // 60000))  # большие листы рельефа рисуются минутами
        sheet = Image.open(shot).convert("RGBA")
        return [sheet.crop(((k % cols) * pw, (k // cols) * ph, (k % cols + 1) * pw, (k // cols + 1) * ph)) for k in range(len(svgs))]


def save_clip(name, frames, folder, preview_size):
    folder.mkdir(parents=True, exist_ok=True)
    for old in folder.glob("*.png"):
        old.unlink()
    for k, im in enumerate(frames):
        im.save(folder / f"{name}_{k:02d}.png", optimize=True)
    # лист для превью: кадры в ряд по 8, уменьшенные
    cols = min(8, len(frames))
    rows = math.ceil(len(frames) / cols)
    pw, ph = preview_size
    sheet = Image.new("RGBA", (cols * pw, rows * ph))
    for k, im in enumerate(frames):
        sheet.paste(im.resize((pw, ph), Image.LANCZOS), ((k % cols) * pw, (k // cols) * ph))
    OUT_PREVIEW.mkdir(parents=True, exist_ok=True)
    sheet.save(OUT_PREVIEW / f"{name}.webp", quality=88, method=5)  # превью: WebP в разы легче PNG
    return cols


def write_meta(meta):
    """Общее описание клипов: для превью (clips.json/clips.js) и для Unity (Assets/Art/Anim/clips.json)."""
    OUT_PREVIEW.mkdir(parents=True, exist_ok=True)
    (OUT_PREVIEW / "clips.json").write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")
    (OUT_PREVIEW / "clips.js").write_text("window.CLIPS = " + json.dumps(meta, ensure_ascii=False) + ";\n", encoding="utf-8")
    unity = [dict(name=k, folder=m["folder"], fps=m["fps"], loop=m["loop"], pivotX=m["pivotX"], pivotY=m["pivotY"])
             for k, m in meta.items()]
    (OUT_UNITY / "clips.json").write_text(json.dumps({"clips": unity}, ensure_ascii=False, indent=1), encoding="utf-8")


def main():
    only = set(sys.argv[1:])
    meta_path = OUT_PREVIEW / "clips.json"
    meta = json.loads(meta_path.read_text()) if meta_path.exists() else {}

    for name, (n, fps, loop, fn) in CLIPS.items():
        if only and name not in only:
            continue
        pad = PAD.get(name, 0)
        F = FRAME + 2 * pad
        svgs = [style.stylize(hero_svg(fn(i, n), pad), frame=i) for i in range(n)]
        frames = render_sheet(svgs, F, F, SCALE, cols=8)
        cols = save_clip(name, frames, OUT_UNITY / "Hero" / name, (F, F))
        meta[name] = dict(frames=n, fps=fps, loop=loop, cols=cols, w=F, h=F,
                          folder=f"Hero/{name}", pivotX=0.5, pivotY=1 - (200 + pad) / F)
        print(f"hero/{name}: {n} кадров @ {fps} fps{' loop' if loop else ''}")

    for name, flip in (("slash", False), ("slash_alt", True)):
        if only and name not in only:
            continue
        n = 11
        frames = render_sheet([style.stylize(slash_svg(i, n, flip), frame=i, hatch=False, grain=False) for i in range(n)],
                               SLASH_W, SLASH_H, SCALE, cols=8)
        folder = "Slash" if name == "slash" else "SlashAlt"
        cols = save_clip(name, frames, OUT_UNITY / folder, (SLASH_W, SLASH_H))
        meta[name] = dict(frames=n, fps=30, loop=False, cols=cols, w=SLASH_W, h=SLASH_H,
                          folder=folder, pivotX=44 / SLASH_W, pivotY=0.5)
        print(f"{name}: {n} кадров @ 30 fps")
    if not only or "hit" in only:
        n = 8
        frames = render_sheet([style.stylize(hit_svg(i, n), frame=i, hatch=False, grain=False) for i in range(n)],
                               HIT_W, HIT_H, SCALE, cols=8)
        cols = save_clip("hit", frames, OUT_UNITY / "Hit", (HIT_W, HIT_H))
        meta["hit"] = dict(frames=n, fps=30, loop=False, cols=cols, w=HIT_W, h=HIT_H, folder="Hit", pivotX=0.5, pivotY=0.5)
        print(f"hit: {n} кадров @ 30 fps")

    # у старых записей героя могли не быть folder/pivot — дописать
    for k, m in meta.items():
        if "folder" not in m and k in CLIPS:
            m.update(folder=f"Hero/{k}", pivotX=0.5, pivotY=1 - (200 + PAD.get(k, 0)) / (FRAME + 2 * PAD.get(k, 0)))
        if "folder" not in m and k == "slash":
            m.update(folder="Slash", pivotX=40 / SLASH_W, pivotY=0.5)
    write_meta(meta)


if __name__ == "__main__":
    main()
