"""
Анимации врагов и босса — генератор-риг (как gen_hero_anim.py для героя).

Каждый персонаж разобран на части (ноги, туловище, голова, щупальца, шляпка, руки...) с точками вращения.
Кадр = поза: повороты частей, сжатие/растяжение, свечение, частицы.

Запуск:  python3 Tools/gen_enemy_anim.py                 — все
         python3 Tools/gen_enemy_anim.py walker boss     — только указанные персонажи
Выход:   Assets/Art/Anim/<Персонаж>/<клип>/<персонаж>_<клип>_NN.png
         Preview/anim/<персонаж>_<клип>.png + clips.json/clips.js (общие с героем)
"""
import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import gen_hero_anim as H  # noqa: E402  рендер и сохранение кадров
from gen_hero_anim import keys, lerp, ease_out, ease_in  # noqa: E402

SCALE = 2


# ---------------------------------------------------------------- помощники
def rnd(k, s=1.0):
    return (math.sin(k * 12.9898 + s * 78.233) * 43758.5453) % 1


def R(a, c):
    return f"rotate({a:.2f} {c[0]} {c[1]})" if abs(a) > 1e-3 else ""


def S(sx, sy, c):
    if abs(sx - 1) < 1e-4 and abs(sy - 1) < 1e-4:
        return ""
    return f"translate({c[0]} {c[1]}) scale({sx:.4f} {sy:.4f}) translate({-c[0]} {-c[1]})"


def T(x, y):
    return f"translate({x:.2f} {y:.2f})" if abs(x) > 1e-3 or abs(y) > 1e-3 else ""


def G(body, *tfs, extra=""):
    t = " ".join(x for x in tfs if x)
    return f'<g{f" transform=\"{t}\"" if t else ""}{extra}>{body}</g>'


def svg(w, h, shift, defs, body, alpha=1.0):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w}" height="{h}">'
            f'<defs>{defs}</defs><g transform="translate({shift[0]},{shift[1]})" opacity="{alpha:.3f}">{body}</g></svg>')


def burst(t, t0, n, origin, color, speed=60, grav=80, size=3.0, life=0.5, seed=1, up=True, shape="dot", spread=None):
    """Частицы, вылетающие из origin начиная с t0 (в долях клипа); life — в долях клипа."""
    if t < t0:
        return ""
    out = []
    for k in range(n):
        q = (t - t0) / (life * (0.6 + 0.6 * rnd(k, seed)))
        if q >= 1:
            continue
        if spread:
            a = spread[0] + (spread[1] - spread[0]) * rnd(k + 7, seed)
        else:
            a = -math.pi * rnd(k + 3, seed) if up else 2 * math.pi * rnd(k + 3, seed)
        sp = speed * (0.5 + rnd(k + 11, seed))
        x = origin[0] + math.cos(a) * sp * q
        y = origin[1] + math.sin(a) * sp * q + grav * q * q
        r = size * (0.6 + 0.8 * rnd(k + 5, seed)) * (1 - 0.5 * q)
        op = (1 - q) * 0.95
        if shape == "chip":
            rot = 360 * rnd(k, seed) + 400 * q
            out.append(f'<rect x="{x - r:.1f}" y="{y - r * 0.6:.1f}" width="{2 * r:.1f}" height="{1.2 * r:.1f}" '
                       f'fill="{color}" stroke="#0B0F14" stroke-width="1" opacity="{op:.2f}" '
                       f'transform="rotate({rot:.0f} {x:.1f} {y:.1f})"/>')
        else:
            out.append(f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{r:.2f}" fill="{color}" opacity="{op:.2f}"/>')
    return "".join(out)


def smooth_path(pts):
    d = f"M{pts[0][0]:.1f} {pts[0][1]:.1f}"
    for a, b in zip(pts[1:-1], pts[2:]):
        mx, my = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
        d += f" Q {a[0]:.1f} {a[1]:.1f} {mx:.1f} {my:.1f}"
    d += f" L {pts[-1][0]:.1f} {pts[-1][1]:.1f}"
    return d


# ================================================================ КОРНЕЕД (walker)
W_DEFS = """
<radialGradient id="eye" cx="50%" cy="50%" r="50%"><stop offset="0" stop-color="#FFFFFF"/><stop offset="0.5" stop-color="#E2C8FF"/><stop offset="1" stop-color="#B58AF0"/></radialGradient>
<radialGradient id="eyeGlow" cx="50%" cy="50%" r="50%"><stop offset="0" stop-color="#C9A0FF" stop-opacity="0.6"/><stop offset="1" stop-color="#C9A0FF" stop-opacity="0"/></radialGradient>
<linearGradient id="bark" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#4C403C"/><stop offset="1" stop-color="#2B2422"/></linearGradient>
"""
W_LEGS_BACK = [("M40 92 C 34 104, 28 114, 20 124 L 34 124 C 40 114, 48 106, 54 98 Z", (47, 95)),
               ("M62 96 C 60 106, 58 116, 54 124 L 66 124 C 70 114, 74 106, 76 98 Z", (69, 97))]
W_LEGS_FRONT = [("M120 98 C 122 108, 122 116, 118 124 L 132 124 C 134 116, 136 106, 134 98 Z", (127, 98)),
                ("M142 96 C 148 106, 150 116, 150 124 L 162 124 C 160 114, 158 104, 154 96 Z", (148, 97))]
W_BODY = """
<path d="M24 96 C 18 70, 40 34, 86 28 C 128 22, 160 44, 168 70 C 172 84, 166 96, 150 100 C 120 108, 60 108, 24 96 Z" fill="url(#bark)" stroke="#0B0F14" stroke-width="3.2" stroke-linejoin="round"/>
<g stroke="#1A1514" stroke-width="2.2" fill="none" stroke-linecap="round"><path d="M50 64 C 56 76, 58 88, 56 100"/><path d="M80 52 C 84 66, 86 82, 84 102"/><path d="M112 50 C 114 64, 114 80, 110 100"/></g>
<path d="M34 62 C 40 44, 64 32, 90 30 C 116 28, 140 38, 152 54 C 140 50, 130 52, 122 48 C 112 54, 100 46, 90 50 C 80 44, 70 52, 60 48 C 52 56, 44 54, 34 62 Z" fill="#45584A" stroke="#0B0F14" stroke-width="2.6" stroke-linejoin="round"/>
<g fill="#6E8270"><circle cx="70" cy="40" r="2"/><circle cx="96" cy="36" r="2.4"/><circle cx="124" cy="42" r="1.8"/></g>
"""
W_SPIKES = [("M78 32 L 74 12 L 88 30 Z", (81, 31)), ("M104 30 L 108 8 L 116 32 Z", (110, 31)), ("M128 38 L 140 20 L 140 44 Z", (134, 41))]
W_HEAD = '<path d="M146 64 C 162 56, 186 64, 192 82 C 196 96, 186 108, 168 108 C 154 108, 144 98, 142 86 Z" fill="#3A3230" stroke="#0B0F14" stroke-width="3" stroke-linejoin="round"/>'
W_JAW = ('<path d="M152 100 C 162 112, 180 114, 192 102" fill="#1A1112" stroke="#0B0F14" stroke-width="3" stroke-linecap="round"/>'
         '<g fill="#B9A89A" stroke="#0B0F14" stroke-width="1.4"><path d="M160 104 L 162 112 L 166 105 Z"/>'
         '<path d="M172 107 L 175 115 L 178 107 Z"/><path d="M184 104 L 188 111 L 189 102 Z"/></g>')
W_BASE, W_NECK = (96, 104), (150, 86)


def walker_pose(**kw):
    p = dict(x=0, y=0, rot=0, sx=1, sy=1, legs=(0, 0, 0, 0), head=0, jaw=0, glow=1, eye=1, spikes=0, fx="", alpha=1)
    p.update(kw)
    return p


def walker_svg(p):
    body_tf = (T(p["x"], p["y"]), R(p["rot"], W_BASE), S(p["sx"], p["sy"], W_BASE))
    legs = ""
    for (d, hip), a in zip(W_LEGS_BACK, p["legs"][:2]):
        legs += G(f'<path d="{d}"/>', T(p["x"], p["y"]), R(a, hip),
                  extra=' fill="#2B2422" stroke="#0B0F14" stroke-width="3" stroke-linejoin="round"')
    front = ""
    for (d, hip), a in zip(W_LEGS_FRONT, p["legs"][2:]):
        front += G(f'<path d="{d}"/>', T(p["x"], p["y"]), R(a, hip),
                   extra=' fill="#3A3230" stroke="#0B0F14" stroke-width="3" stroke-linejoin="round"')
    spikes = "".join(G(f'<path d="{d}"/>', R(p["spikes"] * (k + 1) * 0.7, c),
                       extra=' fill="#5A4A44" stroke="#0B0F14" stroke-width="2.4" stroke-linejoin="round"')
                     for k, (d, c) in enumerate(W_SPIKES))
    eye = (f'<circle cx="178" cy="80" r="{14 * p["glow"]:.1f}" fill="url(#eyeGlow)"/>'
           f'<ellipse cx="178" cy="80" rx="6" ry="{max(5 * p["eye"], 0.6):.2f}" fill="url(#eye)" stroke="#0B0F14" stroke-width="1.6"/>')
    jaw = G(W_JAW, T(0, p["jaw"] * 5), R(p["jaw"] * 10, (152, 100)))
    head = G(jaw + W_HEAD + eye, R(p["head"], W_NECK))
    body = G(spikes + W_BODY + head, *body_tf)
    return svg(260, 180, (30, 40), W_DEFS, legs + body + front + p["fx"], p["alpha"])


def walker_idle(i, n):
    ph = 2 * math.pi * i / n
    blink = {16: 0.4, 17: 0.1, 18: 0.5}.get(i, 1)
    return walker_pose(sy=1 + 0.03 * math.sin(ph), sx=1 - 0.015 * math.sin(ph), head=2.5 * math.sin(ph - 0.7) - 1,
                       jaw=0.12 * (1 + math.sin(ph)), glow=1 + 0.15 * math.sin(2 * ph), eye=blink,
                       spikes=1.5 * math.sin(ph - 1.2), legs=(0.6 * math.sin(ph),) * 4)


def walker_walk(i, n):
    ph = 2 * math.pi * i / n
    a = 20 * math.sin(ph)
    return walker_pose(legs=(a, -a, -a, a), y=-2.4 * abs(math.cos(ph)), rot=1.4 * math.sin(2 * ph),
                       sy=1 + 0.02 * math.cos(2 * ph), head=3.5 * math.sin(2 * ph - 0.9),
                       jaw=0.15 + 0.1 * math.sin(2 * ph), spikes=2.5 * math.sin(2 * ph - 1.5))


def walker_alert(i, n):
    t = i / (n - 1)
    return walker_pose(rot=keys(t, [(0, 0), (0.35, -8), (0.6, 4), (1, 0)]), head=keys(t, [(0, 0), (0.35, -18), (0.6, 8), (1, 2)]),
                       jaw=keys(t, [(0, 0), (0.35, 1), (0.75, 0.8), (1, 0.25)]), glow=keys(t, [(0, 1), (0.4, 1.7), (1, 1.2)]),
                       sy=keys(t, [(0, 1), (0.35, 1.06), (0.6, 0.93), (1, 1)]), sx=keys(t, [(0, 1), (0.35, 0.96), (0.6, 1.05), (1, 1)]),
                       spikes=keys(t, [(0, 0), (0.35, -6), (0.6, 5), (1, 0)]),
                       legs=(keys(t, [(0, 0), (0.35, 8), (1, 0)]), keys(t, [(0, 0), (0.35, 6), (1, 0)]),
                             keys(t, [(0, 0), (0.35, -6), (1, 0)]), keys(t, [(0, 0), (0.35, -8), (1, 0)])),
                       fx=burst(t, 0.35, 6, (200, 84), "#C9A0FF", speed=40, grav=-10, size=2.2, life=0.6, seed=3,
                                spread=(-0.8, 0.8)))


def walker_hurt(i, n):
    t = i / (n - 1)
    h = keys(t, [(0, 1), (0.3, 0.7), (1, 0)], ease_out)
    return walker_pose(rot=-6 * h, x=-5 * h, sx=1 + 0.08 * h, sy=1 - 0.1 * h, head=-12 * h, eye=1 - 0.75 * h, jaw=0.6 * h,
                       spikes=-6 * h, legs=(6 * h, 6 * h, -4 * h, -4 * h))


def walker_death(i, n):
    t = i / (n - 1)
    b = keys(t, [(0.05, 0), (0.45, 1)], ease_in)
    h = keys(t, [(0, 1), (0.2, 0)])
    fx = burst(t, 0.45, 14, (96, 60), "#5A4A44", speed=70, grav=60, size=4, life=0.5, seed=2, shape="chip")
    fx += burst(t, 0.45, 10, (110, 70), "#C9A0FF", speed=50, grav=-30, size=2.4, life=0.55, seed=5)
    return walker_pose(legs=(22 * b, 18 * b, -18 * b, -24 * b), y=16 * b, rot=-5 * h + 3 * b, sy=1 - 0.12 * b - 0.06 * h,
                       sx=1 + 0.06 * b + 0.06 * h, head=-10 * h + 20 * b, jaw=0.7 * h + 0.4 * b,
                       glow=max(0.0, 1 - t * 1.8), eye=max(0.15, 1 - 1.2 * b), spikes=8 * b,
                       alpha=keys(t, [(0.5, 1), (1, 0)]), fx=fx)


# ================================================================ СПОРОПЛАВ (flyer)
F_DEFS = """
<radialGradient id="bell" cx="40%" cy="35%" r="70%"><stop offset="0" stop-color="#5D6F8A"/><stop offset="1" stop-color="#2A3246"/></radialGradient>
<radialGradient id="glow" cx="50%" cy="50%" r="50%"><stop offset="0" stop-color="#C9A0FF" stop-opacity="0.5"/><stop offset="1" stop-color="#C9A0FF" stop-opacity="0"/></radialGradient>
<radialGradient id="spot" cx="50%" cy="50%" r="50%"><stop offset="0" stop-color="#FFFFFF"/><stop offset="0.6" stop-color="#D9BDFF"/><stop offset="1" stop-color="#A57AE8"/></radialGradient>
"""
F_BELL = ('<path d="M14 76 C 10 36, 36 12, 65 12 C 94 12, 120 36, 116 76 C 104 70, 96 86, 84 80 C 74 90, 60 90, 48 80 C 36 86, 26 72, 14 76 Z" '
          'fill="url(#bell)" stroke="#0B0F14" stroke-width="3.2" stroke-linejoin="round"/>'
          '<path d="M30 40 C 34 28, 44 22, 54 20" stroke="#8796B0" stroke-width="2.4" fill="none" stroke-linecap="round"/>')
F_SPOTS = [(46, 44, 7), (74, 34, 5), (90, 56, 6), (62, 62, 3.6)]
F_TENT = [((40, 80), 60), ((56, 84), 68), ((74, 84), 64), ((90, 80), 56)]
F_BELL_PIVOT = (65, 78)


def flyer_pose(**kw):
    p = dict(x=0, y=0, rot=0, sx=1, sy=1, glow=1, spots=1, tphase=0, tamp=5, tdir=90, tlen=1, fx="", alpha=1)
    p.update(kw)
    return p


def spots_svg(spots, b):
    out = ""
    for x, y, r in spots:
        rr = r * (0.7 + 0.3 * min(b, 1.6))
        out += f'<circle cx="{x}" cy="{y}" r="{rr:.2f}" fill="url(#spot)" opacity="{min(max(b, 0.05), 1):.2f}"/>'
        if b > 1:
            out += f'<circle cx="{x}" cy="{y}" r="{rr * 1.8:.2f}" fill="#F2E6FF" opacity="{min(b - 1, 1) * 0.5:.2f}"/>'
    return out


def flyer_svg(p):
    tents_dark, tents_col, tips = "", "", ""
    for k, ((bx, by), L) in enumerate(F_TENT):
        bx = F_BELL_PIVOT[0] + (bx - F_BELL_PIVOT[0]) * p["sx"]
        by = F_BELL_PIVOT[1] + (by - F_BELL_PIVOT[1]) * p["sy"]
        a = math.radians(p["tdir"] + (k - 1.5) * 4)
        ux, uy = math.cos(a), math.sin(a)
        pts = []
        for j in range(8):
            s = j / 7
            off = p["tamp"] * s * math.sin(2 * math.pi * p["tphase"] - s * 3.2 + k * 1.3)
            d = L * p["tlen"] * s
            pts.append((bx + ux * d - uy * off, by + uy * d + ux * off))
        d = smooth_path(pts)
        tents_dark += f'<path d="{d}"/>'
        tents_col += f'<path d="{d}"/>'
        tips += f'<circle cx="{pts[-1][0]:.1f}" cy="{pts[-1][1]:.1f}" r="{3 * min(p["spots"], 1.3):.2f}" opacity="{min(max(p["spots"], 0.1), 1):.2f}"/>'
    tents = (f'<g fill="none" stroke-linecap="round"><g stroke="#0B0F14" stroke-width="6">{tents_dark}</g>'
             f'<g stroke="#4A5670" stroke-width="3">{tents_col}</g></g><g fill="#C9A0FF">{tips}</g>')
    glow = f'<circle cx="65" cy="58" r="{58 * p["glow"]:.1f}" fill="url(#glow)"/>'
    bell = G(F_BELL + spots_svg(F_SPOTS, p["spots"]), S(p["sx"], p["sy"], F_BELL_PIVOT))
    body = G(glow + tents + bell, T(p["x"], p["y"]), R(p["rot"], (65, 60)))
    return svg(180, 210, (25, 25), F_DEFS, body + p["fx"], p["alpha"])


def _pulse(t, width=0.4):
    return math.sin(math.pi * t / width) ** 2 if t < width else 0.0


def flyer_idle(i, n):
    t = i / n
    c = _pulse(t)
    return flyer_pose(sx=1 - 0.09 * c, sy=1 + 0.07 * c, y=-5 * math.sin(2 * math.pi * t - 0.9), glow=1 + 0.18 * c,
                      spots=0.85 + 0.25 * c, tphase=t, tamp=5 + 4 * c, tlen=1 - 0.06 * c,
                      rot=2 * math.sin(2 * math.pi * t))


def flyer_chase(i, n):
    t = i / n
    c = _pulse(t, 0.35)
    return flyer_pose(rot=14 + 2 * c, sx=1 - 0.1 * c, sy=1 + 0.06 * c, glow=1.1 + 0.2 * c, spots=1 + 0.3 * c,
                      tphase=2 * t, tamp=4 + 2 * c, tdir=128, tlen=1.05 - 0.08 * c, y=-3 * c)


def flyer_hurt(i, n):
    t = i / (n - 1)
    h = keys(t, [(0, 1), (0.3, 0.7), (1, 0)], ease_out)
    return flyer_pose(sx=1 + 0.18 * h, sy=1 - 0.16 * h, rot=-14 * h, x=-4 * h, spots=1 + 1.2 * h, glow=1 + 0.4 * h,
                      tphase=t * 1.5, tamp=5 + 10 * h, tdir=90 - 20 * h)


def flyer_death(i, n):
    t = i / (n - 1)
    d = keys(t, [(0.05, 0), (0.6, 1)])
    h = keys(t, [(0, 1), (0.2, 0)])
    fx = burst(t, 0.15, 16, (90, 80), "#C9A0FF", speed=70, grav=-20, size=3, life=0.6, seed=4, up=False)
    fx += burst(t, 0.3, 8, (90, 90), "#5D6F8A", speed=40, grav=40, size=3.4, life=0.5, seed=9, up=False)
    return flyer_pose(sy=1 - 0.45 * d - 0.12 * h, sx=1 + 0.2 * d + 0.12 * h, spots=max(0.0, 1 + h - 1.4 * d),
                      glow=max(0.0, 1 - d), tamp=2 + 6 * h, tphase=t * 0.6, tlen=1 + 0.1 * d, rot=-10 * h - 18 * d,
                      y=60 * ease_in(t), alpha=keys(t, [(0.45, 1), (1, 0)]), fx=fx)


# ================================================================ ПЛЕВУН (shooter)
SH_DEFS = """
<linearGradient id="stalk" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#4E5866"/><stop offset="0.6" stop-color="#7A8696"/><stop offset="1" stop-color="#5A6474"/></linearGradient>
<radialGradient id="cap" cx="45%" cy="30%" r="70%"><stop offset="0" stop-color="#4A3F5E"/><stop offset="1" stop-color="#241E30"/></radialGradient>
<radialGradient id="spot" cx="50%" cy="50%" r="50%"><stop offset="0" stop-color="#FFFFFF"/><stop offset="0.6" stop-color="#D9BDFF"/><stop offset="1" stop-color="#A57AE8"/></radialGradient>
<radialGradient id="mouth" cx="50%" cy="50%" r="50%"><stop offset="0" stop-color="#F2E6FF"/><stop offset="0.5" stop-color="#C9A0FF"/><stop offset="1" stop-color="#3A2A55"/></radialGradient>
<radialGradient id="mglow" cx="50%" cy="50%" r="50%"><stop offset="0" stop-color="#C9A0FF" stop-opacity="0.7"/><stop offset="1" stop-color="#C9A0FF" stop-opacity="0"/></radialGradient>
"""
SH_ROOTS = ('<g stroke="#0B0F14" stroke-width="2.6" fill="#3A4250" stroke-linejoin="round">'
            '<path d="M40 140 C 30 142, 20 146, 12 148 L 48 148 Z"/><path d="M86 140 C 98 142, 108 146, 118 148 L 80 148 Z"/></g>')
SH_STALK = ('<path d="M44 72 C 40 100, 38 126, 36 148 L 94 148 C 92 126, 90 100, 86 72 Z" fill="url(#stalk)" stroke="#0B0F14" stroke-width="3.2" stroke-linejoin="round"/>'
            '<g stroke="#3E4652" stroke-width="1.6" fill="none"><path d="M52 84 C 50 104, 50 124, 48 144"/><path d="M78 84 C 80 104, 80 124, 82 144"/></g>')
SH_CAP = ('<path d="M6 76 C 6 40, 34 12, 65 12 C 96 12, 124 40, 124 76 C 108 82, 22 82, 6 76 Z" fill="url(#cap)" stroke="#0B0F14" stroke-width="3.2" stroke-linejoin="round"/>'
          '<path d="M12 78 C 40 86, 90 86, 118 78" stroke="#0B0F14" stroke-width="2" fill="none"/>'
          '<path d="M22 50 C 28 34, 40 24, 54 20" stroke="#6A5D84" stroke-width="2.4" fill="none" stroke-linecap="round"/>')
SH_SPOTS = [(40, 44, 7), (70, 30, 5.4), (96, 50, 6.4), (58, 60, 3.6), (108, 68, 3)]
SH_BASE, SH_CAP_PIVOT, SH_MOUTH = (65, 148), (65, 76), (80, 104)


def shooter_pose(**kw):
    p = dict(lean=0, sx=1, sy=1, cap=0, csx=1, csy=1, mouth=1, spots=1, fx="", alpha=1)
    p.update(kw)
    return p


def shooter_svg(p):
    m = p["mouth"]
    mx, my = SH_MOUTH
    mouth = ""
    if m > 1.05:
        mouth += f'<circle cx="{mx}" cy="{my}" r="{16 * m:.1f}" fill="url(#mglow)" opacity="{min(m - 1, 1):.2f}"/>'
    mouth += f'<ellipse cx="{mx}" cy="{my}" rx="{10 * m:.2f}" ry="{12 * m:.2f}" fill="url(#mouth)" stroke="#0B0F14" stroke-width="2.6"/>'
    cap = G(SH_CAP + spots_svg(SH_SPOTS, p["spots"]), R(p["cap"], SH_CAP_PIVOT), S(p["csx"], p["csy"], (65, 70)))
    stalk = G(SH_STALK + mouth + cap, R(p["lean"], SH_BASE), S(p["sx"], p["sy"], SH_BASE))
    return svg(170, 180, (20, 20), SH_DEFS, SH_ROOTS + stalk + p["fx"], p["alpha"])


def mouth_world(p):
    """Где рот после наклона/сжатия ножки — для частиц плевка."""
    bx, by = SH_BASE
    x, y = (SH_MOUTH[0] - bx) * p["sx"], (SH_MOUTH[1] - by) * p["sy"]
    a = math.radians(p["lean"])
    return bx + x * math.cos(a) - y * math.sin(a), by + x * math.sin(a) + y * math.cos(a)


def shooter_idle(i, n):
    ph = 2 * math.pi * i / n
    return shooter_pose(lean=2 * math.sin(ph), cap=2.4 * math.sin(ph - 1.0) - 1.6 * math.sin(ph),
                        sy=1 + 0.015 * math.sin(2 * ph), mouth=1 + 0.08 * math.sin(2 * ph),
                        spots=0.85 + 0.15 * math.sin(2 * ph + 1), csy=1 + 0.015 * math.sin(2 * ph + 0.5))


def shooter_windup(i, n):
    t = i / (n - 1)
    e = ease_out(t)
    tremble = 0.9 * math.sin(i * 2.7) * e
    return shooter_pose(lean=-7 * e + tremble, sx=1 + 0.07 * e, sy=1 - 0.09 * e, cap=-6 * e - tremble, csy=1 + 0.05 * e,
                        csx=1 + 0.03 * e, mouth=1 + 0.7 * e, spots=1 + 0.6 * e)


def shooter_shoot(i, n):
    t = i / (n - 1)
    sy = keys(t, [(0, 0.91), (0.18, 1.1), (0.5, 0.97), (1, 1)])
    p = shooter_pose(lean=keys(t, [(0, -7), (0.18, 9), (0.5, -3), (1, 0)]), sy=sy, sx=1 / math.sqrt(sy),
                     mouth=keys(t, [(0, 1.7), (0.15, 0.55), (0.5, 1.1), (1, 1)]),
                     cap=keys(t, [(0, -6), (0.25, -11), (0.55, 5), (1, 0)]), spots=keys(t, [(0, 1.6), (0.3, 1.3), (1, 1)]),
                     csy=keys(t, [(0, 1.05), (0.25, 0.94), (0.6, 1.02), (1, 1)]))
    mx, my = mouth_world(p)
    p["fx"] = burst(t, 0.1, 10, (mx + 8, my), "#E2C8FF", speed=60, grav=10, size=3, life=0.6, seed=6, spread=(-0.7, 0.7))
    return p


def shooter_hurt(i, n):
    t = i / (n - 1)
    h = keys(t, [(0, 1), (0.3, 0.7), (1, 0)], ease_out)
    return shooter_pose(lean=-10 * h, sx=1 + 0.1 * h, sy=1 - 0.1 * h, cap=9 * math.sin(t * math.pi * 3) * (1 - t),
                        mouth=1 - 0.4 * h, spots=1 + 0.8 * h)


def shooter_death(i, n):
    t = i / (n - 1)
    d = keys(t, [(0.05, 0), (0.7, 1)])
    h = keys(t, [(0, 1), (0.2, 0)])
    fx = burst(t, 0.2, 16, (65, 50), "#C9A0FF", speed=60, grav=-20, size=3, life=0.6, seed=8, up=False)
    return shooter_pose(lean=-6 * h + 26 * d, cap=24 * d, sy=1 - 0.35 * ease_in(t) - 0.06 * h, sx=1 + 0.08 * h + 0.06 * d,
                        spots=max(0.0, 1 + h - 1.3 * d), mouth=1 - 0.6 * d, csy=1 - 0.1 * d,
                        alpha=keys(t, [(0.5, 1), (1, 0)]), fx=fx)


# ================================================================ ХРАНИТЕЛЬ КОРНЕЙ (boss)
B_DEFS = """
<linearGradient id="trunk" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#6A463C"/><stop offset="0.6" stop-color="#3E2824"/><stop offset="1" stop-color="#241614"/></linearGradient>
<radialGradient id="heart" cx="50%" cy="50%" r="50%"><stop offset="0" stop-color="#FFF2D6"/><stop offset="0.35" stop-color="#FFB27A"/><stop offset="0.75" stop-color="#FF7A45"/><stop offset="1" stop-color="#8A2A12"/></radialGradient>
<radialGradient id="heartGlow" cx="50%" cy="50%" r="50%"><stop offset="0" stop-color="#FF7A45" stop-opacity="0.55"/><stop offset="1" stop-color="#FF7A45" stop-opacity="0"/></radialGradient>
<radialGradient id="ember" cx="50%" cy="50%" r="50%"><stop offset="0" stop-color="#FFF2D6"/><stop offset="0.6" stop-color="#FF9A5A"/><stop offset="1" stop-color="#C2441C"/></radialGradient>
"""
B_ARM_FAR = ('<path d="M110 150 C 70 170, 50 230, 46 300 C 44 330, 40 360, 30 390 L 70 390 C 74 360, 80 330, 86 300 C 96 240, 112 200, 140 180 Z" fill="#2A1A18" stroke="#0B0F14" stroke-width="4" stroke-linejoin="round"/>'
             '<g stroke="#0B0F14" stroke-width="4" stroke-linecap="round" fill="none"><path d="M32 390 C 22 392, 12 394, 4 396"/><path d="M50 390 C 50 394, 52 396, 56 398"/></g>')
B_LEGS = ["M130 320 C 126 350, 118 372, 106 396 L 172 396 C 170 372, 170 350, 172 322 Z",
          "M220 322 C 224 350, 226 372, 222 396 L 284 396 C 274 372, 266 350, 262 320 Z"]
B_TRUNK = """
<path d="M104 150 C 92 100, 120 60, 190 56 C 262 52, 300 96, 292 160 C 300 220, 292 290, 262 330 C 230 352, 160 352, 128 330 C 102 300, 96 220, 104 150 Z" fill="url(#trunk)" stroke="#0B0F14" stroke-width="4.5" stroke-linejoin="round"/>
<g stroke="#1A0F0D" stroke-width="3" fill="none" stroke-linecap="round"><path d="M132 120 C 126 170, 128 240, 142 310"/><path d="M268 126 C 274 180, 270 250, 252 314"/><path d="M160 300 C 176 318, 214 320, 236 302"/></g>
<g stroke="#7E5446" stroke-width="2" fill="none" stroke-linecap="round" opacity="0.7"><path d="M118 140 C 116 180, 118 220, 124 260"/><path d="M150 74 C 170 66, 196 64, 220 68"/></g>
"""
B_CAVITY = '<path d="M184 168 C 172 186, 170 214, 178 238 C 186 256, 214 258, 224 238 C 234 214, 230 186, 216 166 C 208 178, 196 178, 184 168 Z" fill="#140A08" stroke="#0B0F14" stroke-width="3"/>'
B_VEINS = '<path d="M180 236 C 168 256, 160 276, 158 300"/><path d="M222 236 C 234 254, 242 270, 246 292"/><path d="M190 168 C 182 150, 170 138, 156 130"/>'
B_MOSS = ('<path d="M106 140 C 110 110, 140 86, 176 84 C 160 96, 150 104, 146 116 C 132 112, 122 126, 106 140 Z" fill="#4A5446" stroke="#0B0F14" stroke-width="3" stroke-linejoin="round"/>'
          '<path d="M290 146 C 290 112, 262 90, 232 86 C 248 98, 256 108, 258 120 C 272 116, 282 128, 290 146 Z" fill="#4A5446" stroke="#0B0F14" stroke-width="3" stroke-linejoin="round"/>')
B_HEAD = ('<path d="M168 40 C 172 18, 236 14, 246 38 C 254 58, 252 86, 238 100 C 224 110, 186 110, 172 98 C 160 86, 160 60, 168 40 Z" fill="#5A3C33" stroke="#0B0F14" stroke-width="4" stroke-linejoin="round"/>'
          '<g fill="#3A2622" stroke="#0B0F14" stroke-width="3.4" stroke-linejoin="round"><path d="M176 34 L 160 4 L 170 6 L 178 22 L 184 0 L 192 2 L 190 30 Z"/>'
          '<path d="M222 28 L 230 2 L 238 4 L 236 18 L 252 6 L 256 12 L 240 36 Z"/><path d="M200 26 L 204 8 L 212 10 L 210 28 Z"/></g>')
B_BROWS = ('<path d="M176 56 C 188 52, 202 58, 212 66" stroke="#2A1A16" stroke-width="5" fill="none" stroke-linecap="round"/>'
           '<path d="M250 54 C 238 52, 226 58, 218 66" stroke="#2A1A16" stroke-width="5" fill="none" stroke-linecap="round"/>')
B_EYES = [('M182 62 C 194 64, 204 68, 210 74 C 198 76, 188 72, 182 62 Z', (197, 69)),
          ('M246 62 C 234 64, 224 68, 220 74 C 232 76, 242 72, 246 62 Z', (233, 69))]
B_MOUTH = 'M184 86 L 194 98 L 202 88 L 212 102 L 220 88 L 228 98 L 240 84 C 232 104, 192 106, 184 86 Z'
B_ARM_NEAR = ('<path d="M268 150 C 316 166, 340 220, 344 290 C 346 330, 352 362, 364 390 L 320 390 C 316 360, 310 330, 306 296 C 300 240, 286 204, 258 184 Z" fill="#4A302A" stroke="#0B0F14" stroke-width="4.5" stroke-linejoin="round"/>'
              '<path d="M300 190 C 316 220, 324 260, 326 300" stroke="#6E4A3E" stroke-width="2.4" fill="none" stroke-linecap="round"/>'
              '<g stroke="#0B0F14" stroke-width="5" stroke-linecap="round" fill="none"><path d="M326 390 C 318 394, 306 396, 296 398"/><path d="M348 390 C 356 394, 366 396, 376 396"/><path d="M338 390 L 340 398"/></g>')
B_BASE, B_NECK = (196, 340), (208, 104)
B_SHOULDER_FAR, B_SHOULDER_NEAR = (122, 164), (272, 166)


def boss_pose(**kw):
    p = dict(x=0, y=0, rot=0, sx=1, sy=1, head=0, mouth=0, eyes=1, heart=1, glow=1, veins=0.85, arm_far=0, arm_near=0,
             legs=((0, 0), (0, 0)), fx="", alpha=1)
    p.update(kw)
    return p


def boss_svg(p):
    tf = (T(p["x"], p["y"]), R(p["rot"], B_BASE), S(p["sx"], p["sy"], B_BASE))
    far = G(G(B_ARM_FAR, R(p["arm_far"], B_SHOULDER_FAR)), *tf)
    legs = "".join(G(f'<path d="{d}"/>', T(p["x"] + dx, dy), extra=' fill="#2E1E1B" stroke="#0B0F14" stroke-width="4" stroke-linejoin="round"')
                   for d, (dx, dy) in zip(B_LEGS, p["legs"]))
    h = p["heart"]
    heart = (f'<circle cx="200" cy="210" r="{90 * p["glow"]:.1f}" fill="url(#heartGlow)"/>' + B_CAVITY +
             f'<ellipse cx="201" cy="212" rx="{18 * h:.2f}" ry="{24 * h:.2f}" fill="url(#heart)"/>'
             f'<g stroke="#FF7A45" stroke-width="2.4" fill="none" stroke-linecap="round" opacity="{min(p["veins"], 1):.2f}">{B_VEINS}</g>')
    o = p["mouth"]
    mouth = ""
    if o > 0.02:
        mouth += f'<ellipse cx="212" cy="{94 + 4 * o:.1f}" rx="{24 + 4 * o:.1f}" ry="{6 + 10 * o:.1f}" fill="#FFB27A"/>'
        mouth += f'<ellipse cx="212" cy="{94 + 4 * o:.1f}" rx="{14 + 3 * o:.1f}" ry="{3 + 6 * o:.1f}" fill="#FFF2D6"/>'
    mouth += G(f'<path d="{B_MOUTH}" fill="#C2441C" stroke="#0B0F14" stroke-width="2.6" stroke-linejoin="round"/>',
               T(0, 7 * o), S(1 + 0.1 * o, 1 + 0.5 * o, (212, 96)))
    e = p["eyes"]
    eyes = "".join(G(f'<path d="{d}" fill="url(#ember)" stroke="#0B0F14" stroke-width="2"/>', S(e, e, c)) for d, c in B_EYES)
    if e > 1:
        eyes += "".join(f'<circle cx="{c[0]}" cy="{c[1]}" r="{18 * e:.1f}" fill="url(#heartGlow)" opacity="{min(e - 1, 1) * 1.6:.2f}"/>'
                        for _, c in B_EYES)
    head = G(B_HEAD + B_BROWS + eyes + mouth, R(p["head"], B_NECK))
    near = G(B_ARM_NEAR, R(p["arm_near"], B_SHOULDER_NEAR))
    torso = G(B_TRUNK + heart + B_MOSS + head + near, *tf)
    return svg(480, 470, (50, 60), B_DEFS, far + legs + torso + p["fx"], p["alpha"])


def embers(t, t0, n, origin, seed, speed=80, life=0.6):
    return burst(t, t0, n, origin, "#FFB27A", speed=speed, grav=-40, size=3.2, life=life, seed=seed)


def boss_idle(i, n):
    ph = 2 * math.pi * i / n
    beat = max(0.0, math.sin(2 * ph)) ** 4
    return boss_pose(sy=1 + 0.015 * math.sin(ph), sx=1 - 0.008 * math.sin(ph), head=1.5 * math.sin(ph - 0.8),
                     arm_far=1.5 * math.sin(ph - 0.4), arm_near=-1.8 * math.sin(ph - 0.6), heart=1 + 0.08 * beat,
                     glow=1 + 0.15 * beat, eyes=1 + 0.05 * math.sin(2 * ph), mouth=0.05 + 0.05 * math.sin(ph))


def boss_roar(i, n):
    t = i / (n - 1)
    a = keys(t, [(0, 0), (0.2, 1), (0.3, 0)], ease_out)          # упреждение
    r = keys(t, [(0.2, 0), (0.32, 1), (0.75, 1), (1, 0)], ease_out)  # рёв
    jit = 1.5 * math.sin(i * 3.1) * r
    return boss_pose(sy=1 - 0.05 * a + 0.04 * r, sx=1 + 0.03 * a - 0.02 * r, rot=3 * a - 4 * r + jit * 0.4,
                     head=6 * a - 14 * r + jit, mouth=r, eyes=1 + 0.5 * r, heart=1 + 0.35 * r, glow=1 + 0.7 * r, veins=0.85 + r,
                     arm_far=-6 * a + 22 * r, arm_near=8 * a - 26 * r, x=jit * 0.6,
                     fx=embers(t, 0.3, 18, (212, 100), 11, speed=120) + embers(t, 0.35, 10, (200, 210), 12))


def boss_dash_windup(i, n):
    """Бык перед броском: оседает, роет землю, опускает голову, сердце разгорается. Чем ниже присел — тем скорее бросок."""
    t = i / (n - 1)
    e = ease_out(t)
    jit = 0.8 * math.sin(i * 2.9) * e
    paw = 6 * math.sin(t * math.pi * 3) * (1 - t)  # скребёт землю ногой
    return boss_pose(rot=-6 * e + 10 * e * e + jit, sy=1 - 0.16 * e, sx=1 + 0.07 * e, x=-14 * e, head=16 * e, eyes=1 + 0.5 * e,
                     arm_near=24 * e, arm_far=14 * e, heart=1 + 0.2 * e, glow=1 + 0.5 * e, legs=((-8 * e + paw, -abs(paw)), (6 * e, 0)),
                     fx=burst(t, 0.3, 6, (120, 372), "#5C3A33", speed=70, grav=60, size=5, life=0.5, seed=21, spread=(math.pi * 0.9, math.pi * 1.1)))


def boss_dash(i, n):
    """Таран низко, головой вперёд: под 30° и присев — над ним можно перепрыгнуть двойным прыжком."""
    ph = 2 * math.pi * i / n
    s = 12 * math.sin(ph)
    return boss_pose(rot=32 + 1.5 * math.sin(2 * ph), sx=1.06, sy=0.8, x=-46, y=-4 * abs(math.sin(ph)), head=20, eyes=1.45,
                     arm_near=-12 + 5 * math.sin(2 * ph), arm_far=-8 + 5 * math.sin(2 * ph + 1), heart=1.15, glow=1.4,
                     legs=((s, -8 * max(0.0, math.sin(ph))), (-s, -8 * max(0.0, -math.sin(ph)))),
                     fx=burst((i / n), 0, 10, (110, 360), "#5C3A33", speed=70, grav=20, size=5, life=0.7, seed=13,
                              spread=(math.pi * 0.9, math.pi * 1.2)))


def boss_jump_windup(i, n):
    t = i / (n - 1)
    e = ease_out(t)
    jit = 0.7 * math.sin(i * 2.6) * e
    return boss_pose(sy=1 - 0.15 * e, sx=1 + 0.08 * e, y=4 * e, head=8 * e + jit, arm_near=14 * e, arm_far=-10 * e,
                     eyes=1 + 0.3 * e, heart=1 + 0.12 * e, glow=1 + 0.3 * e, legs=((-8 * e, 0), (8 * e, 0)))


def boss_jump(i, n):
    t = i / (n - 1)
    sy = keys(t, [(0, 0.85), (0.3, 1.14), (1, 1.04)], ease_out)
    return boss_pose(sy=sy, sx=1 / math.sqrt(sy), head=keys(t, [(0, 8), (0.3, -8), (1, -2)]), y=-6 * ease_out(t),
                     arm_near=keys(t, [(0, 14), (0.35, -48), (1, -40)]), arm_far=keys(t, [(0, -10), (0.35, 34), (1, 28)]),
                     legs=((keys(t, [(0, -8), (1, 4)]), keys(t, [(0, 0), (1, -26)])), (keys(t, [(0, 8), (1, -4)]), keys(t, [(0, 0), (1, -22)]))),
                     eyes=1.3, heart=1.1, glow=1.25,
                     fx=burst(t, 0, 10, (196, 396), "#5C3A33", speed=90, grav=60, size=5, life=0.7, seed=14))


def boss_land(i, n):
    t = i / (n - 1)
    sy = keys(t, [(0, 0.78), (0.15, 0.8), (0.45, 1.05), (0.7, 0.98), (1, 1)])
    fx = burst(t, 0, 16, (120, 396), "#7A5A50", speed=110, grav=50, size=6, life=0.8, seed=15, spread=(math.pi * 0.95, math.pi * 1.25))
    fx += burst(t, 0, 16, (290, 396), "#7A5A50", speed=110, grav=50, size=6, life=0.8, seed=16, spread=(-0.25, 0.05))
    fx += embers(t, 0.05, 10, (200, 220), 17, speed=90)
    return boss_pose(sy=sy, sx=1 / math.sqrt(sy), head=keys(t, [(0, 10), (0.45, -4), (1, 0)]),
                     arm_near=keys(t, [(0, 22), (0.5, -6), (1, 0)]), arm_far=keys(t, [(0, -16), (0.5, 5), (1, 0)]),
                     legs=((keys(t, [(0, -10), (1, 0)]), 0), (keys(t, [(0, 10), (1, 0)]), 0)),
                     eyes=keys(t, [(0, 1.4), (1, 1)]), heart=keys(t, [(0, 1.25), (1, 1)]), glow=keys(t, [(0, 1.5), (1, 1)]), fx=fx)


def boss_volley_windup(i, n):
    t = i / (n - 1)
    e = ease_out(t)
    jit = 0.6 * math.sin(i * 3.3) * e
    return boss_pose(rot=-6 * e, head=-6 * e + jit, sy=1 + 0.03 * e, arm_near=-18 * e, arm_far=14 * e, heart=1 + 0.5 * e + 0.05 * jit,
                     glow=1 + 0.9 * e, veins=0.85 + e, eyes=1 + 0.3 * e, mouth=0.25 * e,
                     fx=burst(t, 0.1, 10, (200, 210), "#FFB27A", speed=-70, grav=0, size=2.6, life=0.8, seed=18, up=False))


def boss_shoot(i, n):
    t = i / (n - 1)
    k = keys(t, [(0, 1), (0.15, 0), (1, 0)])
    th = keys(t, [(0, 0), (0.15, 1), (1, 0)], ease_out)
    return boss_pose(rot=-6 * k + 6 * th, x=4 * th, head=-6 * k + 3 * th, arm_near=-18 * k + 6 * th, arm_far=14 * k - 4 * th,
                     heart=keys(t, [(0, 1.5), (0.12, 1.75), (0.4, 0.9), (1, 1)]), glow=keys(t, [(0, 1.9), (0.12, 2.3), (1, 1)]),
                     veins=1.5 - t, eyes=1.3 - 0.3 * t, mouth=0.25 * k,
                     fx=burst(t, 0.1, 12, (220, 212), "#FFF2D6", speed=110, grav=0, size=3.4, life=0.6, seed=19, spread=(-0.5, 0.5)))


def boss_death(i, n):
    t = i / (n - 1)
    h = keys(t, [(0, 1), (0.15, 0.6), (0.25, 0)])
    k = keys(t, [(0.15, 0), (0.55, 1)], ease_in)     # оседает на колени
    c = keys(t, [(0.55, 0), (0.75, 1)], ease_in)     # заваливается вперёд
    flick = (0.6 + 0.4 * math.sin(i * 2.3)) if t > 0.2 else 1
    fade = keys(t, [(0.7, 1), (1, 0)])
    fx = embers(t, 0.05, 14, (200, 210), 21, speed=110, life=0.5)
    fx += burst(t, 0.7, 26, (200, 330), "#4A302A", speed=120, grav=60, size=7, life=0.35, seed=22, shape="chip")
    fx += burst(t, 0.72, 20, (200, 300), "#FF9A5A", speed=90, grav=-50, size=3, life=0.32, seed=23)
    return boss_pose(rot=-7 * h + 12 * c, sy=1 - 0.05 * h - 0.18 * k, sx=1 + 0.05 * h + 0.06 * k, y=10 * k + 12 * c, x=-6 * h + 14 * c,
                     head=-14 * h + 18 * k + 8 * c, mouth=0.9 * h + 0.3 * k, eyes=max(0.25, (1.3 * h + 1 - k) * flick) * fade,
                     heart=max(0.2, (1 + 0.4 * h - 0.6 * k) * flick), glow=max(0.0, (1 + 0.6 * h - k) * flick),
                     veins=max(0.0, 1 - k) * flick, arm_near=-22 * h + 26 * k, arm_far=18 * h - 14 * k,
                     legs=((-12 * k, 4 * k), (12 * k, 4 * k)), alpha=fade, fx=fx)


# ================================================================ описание
# персонаж: (папка, svg-функция, размер кадра, pivot Unity (x, y от низа), клипы)
CHARACTERS = {
    "walker": ("Walker", walker_svg, (260, 180), (130 / 260, 16 / 180), {
        "idle": (24, 18, True, walker_idle), "walk": (16, 20, True, walker_walk), "alert": (10, 20, False, walker_alert),
        "hurt": (8, 24, False, walker_hurt), "death": (20, 20, False, walker_death)}),
    "flyer": ("Flyer", flyer_svg, (180, 210), (0.5, 0.5), {
        "idle": (24, 18, True, flyer_idle), "chase": (16, 22, True, flyer_chase),
        "hurt": (8, 24, False, flyer_hurt), "death": (20, 20, False, flyer_death)}),
    "shooter": ("Shooter", shooter_svg, (170, 180), (85 / 170, 12 / 180), {
        "idle": (24, 16, True, shooter_idle), "windup": (12, 20, False, shooter_windup), "shoot": (8, 24, False, shooter_shoot),
        "hurt": (8, 24, False, shooter_hurt), "death": (20, 20, False, shooter_death)}),
    "boss": ("Boss", boss_svg, (480, 470), (246 / 480, 14 / 470), {
        "idle": (32, 16, True, boss_idle), "roar": (24, 20, False, boss_roar),
        "dash_windup": (12, 20, False, boss_dash_windup), "dash": (8, 20, True, boss_dash),
        "jump_windup": (10, 20, False, boss_jump_windup), "jump": (10, 24, False, boss_jump),
        "land": (12, 24, False, boss_land), "volley_windup": (10, 20, False, boss_volley_windup),
        "shoot": (8, 24, False, boss_shoot), "death": (36, 20, False, boss_death)}),
}


def main():
    only = set(sys.argv[1:])
    meta_path = H.OUT_PREVIEW / "clips.json"
    meta = json.loads(meta_path.read_text()) if meta_path.exists() else {}
    for who, (folder, draw, (w, h), (pvx, pvy), clips) in CHARACTERS.items():
        for clip, (n, fps, loop, fn) in clips.items():
            name = f"{who}_{clip}"
            if only and who not in only and name not in only:  # можно перерисовать один клип: boss_dash
                continue
            frames = H.render_sheet([H.style.stylize(draw(fn(i, n)), frame=i) for i in range(n)], w, h, SCALE, cols=8)
            cols = H.save_clip(name, frames, H.OUT_UNITY / folder / clip, (w, h))
            meta[name] = dict(frames=n, fps=fps, loop=loop, cols=cols, w=w, h=h, folder=f"{folder}/{clip}", pivotX=pvx, pivotY=pvy)
            print(f"{name}: {n} кадров @ {fps} fps{' loop' if loop else ''}")
    H.write_meta(meta)


if __name__ == "__main__":
    main()
