"""
Интерфейс «Корней»: логотип, сосуд души, семена здоровья, орнаменты, рамки, курсор меню и фон титульного экрана.

Стиль тот же, что у игры: карандаш и чернила (Tools/style.py). Материал интерфейса — бледные «призрачные» корни
с чернильным контуром и бирюзовым светом духа. Надписи — шрифт Cormorant SC (Google Fonts, кириллица),
поэтому SVG рендерятся не картинкой, а прямо в странице headless Chrome — так подгружается шрифт.

Запуск:  python3 Tools/gen_ui.py
Выход:   Assets/Art/UI/*.png (+ cursor/cursor_NN.png)  и  Preview/ui/*.webp
"""
import base64
import math
import random
import subprocess
import sys
import tempfile
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import gen_hero_anim as H  # noqa: E402  (путь к Chrome)
import gen_level as LV  # noqa: E402  (корни, грибы, фоны)
lerp = H.lerp
import style  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "Assets" / "Art" / "UI"
PREVIEW = ROOT / "Preview" / "ui"
FONT = "https://fonts.googleapis.com/css2?family=Cormorant+SC:wght@500;600;700&display=block"

INK = "#05060A"
PALE = "#DDF4F2"     # кость / бледный корень
PALE2 = "#8FB9BC"    # приглушённый
SHADE = "#4E7C84"    # тень на корне
CYAN = "#36F0FF"
CYAN_L = "#B8FCFF"
CORE = "#0E8FD0"
LEAF = "#3A9257"
LEAF_L = "#A6E38A"
DARK = "#03080D"
WARM = "#FFB238"
EMBER = "#FF4E12"
poly = LV.poly


# ------------------------------------------------------------------ рендер
def render(svg, w, h, scale=1, k=0.8, hatch=False, seed=3, grain=True):
    """SVG → PIL с карандашным фильтром. SVG вставляется в страницу целиком, чтобы работал веб-шрифт."""
    inked = style.ink(svg, seed=seed, k=k, hatch=hatch, grain=grain)
    inked = inked.replace("<svg ", f'<svg style="display:block;width:{w * scale}px;height:{h * scale}px" ', 1)
    with tempfile.TemporaryDirectory() as tmp:
        page, shot = Path(tmp) / "p.html", Path(tmp) / "p.png"
        page.write_text(f'<html><head><link href="{FONT}" rel="stylesheet"></head>'
                        f'<body style="margin:0;background:transparent">{inked}</body></html>', encoding="utf-8")
        subprocess.run([H.CHROME, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--virtual-time-budget=5000",
                        "--default-background-color=00000000", f"--window-size={w * scale},{h * scale}",
                        f"--screenshot={shot}", page.as_uri()],
                       check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=120)
        return Image.open(shot).convert("RGBA").crop((0, 0, w * scale, h * scale))


def render_plain(svg, w, h):
    """Без карандашного фильтра — для градиентов, где штрих не нужен."""
    with tempfile.TemporaryDirectory() as tmp:
        page, shot = Path(tmp) / "p.html", Path(tmp) / "p.png"
        page.write_text(f'<html><body style="margin:0;background:transparent">{svg}</body></html>', encoding="utf-8")
        subprocess.run([H.CHROME, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--default-background-color=00000000",
                        f"--window-size={w},{h}", f"--screenshot={shot}", page.as_uri()],
                       check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=60)
        return Image.open(shot).convert("RGBA").crop((0, 0, w, h))


def svg_doc(w, h, body, defs=""):
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w}" height="{h}"><defs>{defs}</defs>{body}</svg>'


def save(name, im, preview_scale=1.0, quality=92):
    OUT.mkdir(parents=True, exist_ok=True)
    PREVIEW.mkdir(parents=True, exist_ok=True)
    im.save(OUT / f"{name}.png", optimize=True)
    pv = im if preview_scale == 1 else im.resize((round(im.width * preview_scale), round(im.height * preview_scale)), Image.LANCZOS)
    pv.save(PREVIEW / f"{name}.webp", quality=quality, method=5)
    print(f"  {name}: {im.width}×{im.height}")


# ------------------------------------------------------------------ мотивы
def tendril(x, y, ang, length, w0, curl, steps=44, w1=0.7, wob=0.0, rng=None, pw=4.0):
    """Корешок-завиток: сужается к концу и закручивается в спираль.
    curl — сколько оборотов делает конец (знак — направление), pw — насколько кривизна собрана к концу."""
    pts, th, px, py, ds = [], math.radians(ang), x, y, length / steps
    norm = sum((i / steps) ** pw for i in range(steps + 1))
    for i in range(steps + 1):
        t = i / steps
        pts.append((px, py, th, w0 * (1 - t) ** 0.85 + w1))
        th += curl * 2 * math.pi * t ** pw / norm + (rng.uniform(-wob, wob) if rng else 0)
        px += math.cos(th) * ds
        py += math.sin(th) * ds
    left = [(a - math.sin(t) * w / 2, b + math.cos(t) * w / 2) for a, b, t, w in pts]
    right = [(a + math.sin(t) * w / 2, b - math.cos(t) * w / 2) for a, b, t, w in reversed(pts)]
    return poly(left + right), pts[-1]


def root(x, y, ang, length, w0, curl, fill=PALE, stroke=INK, sw=3.0, **kw):
    d, end = tendril(x, y, ang, length, w0, curl, **kw)
    return f'<path d="{d}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" stroke-linejoin="round"/>', end


def leaf(x, y, ang, size, fill=LEAF, light=LEAF_L):
    a = math.radians(ang)
    tip = (x + math.cos(a) * size, y + math.sin(a) * size)
    nx, ny = -math.sin(a) * size * 0.38, math.cos(a) * size * 0.38
    mx, my = x + math.cos(a) * size * 0.45, y + math.sin(a) * size * 0.45
    return (f'<path d="M{x:.1f} {y:.1f} Q {mx + nx:.1f} {my + ny:.1f} {tip[0]:.1f} {tip[1]:.1f} Q {mx - nx:.1f} {my - ny:.1f} {x:.1f} {y:.1f} Z" '
            f'fill="{fill}" stroke="{INK}" stroke-width="2.4" stroke-linejoin="round"/>'
            f'<path d="M{x:.1f} {y:.1f} L {mx + (tip[0] - mx) * 0.6:.1f} {my + (tip[1] - my) * 0.6:.1f}" stroke="{light}" stroke-width="1.6" stroke-linecap="round"/>')


def glow(cx, cy, r, color=CYAN, op=0.6, gid=None):
    gid = gid or f"g{abs(hash((cx, cy, r, color))) % 99999}"
    return (f'<radialGradient id="{gid}"><stop offset="0" stop-color="{color}" stop-opacity="{op}"/>'
            f'<stop offset="1" stop-color="{color}" stop-opacity="0"/></radialGradient>',
            f'<circle cx="{cx}" cy="{cy}" r="{r}" fill="url(#{gid})"/>')


def seed_gem(cx, cy, s, empty=False):
    """Семя-капля остриём вверх (знак здоровья и центральный камень орнаментов)."""
    d = (f"M{cx} {cy - s * 1.15} C {cx + s * 0.55} {cy - s * 0.55}, {cx + s * 0.8} {cy + s * 0.15}, {cx + s * 0.62} {cy + s * 0.5} "
         f"C {cx + s * 0.4} {cy + s * 0.95}, {cx - s * 0.4} {cy + s * 0.95}, {cx - s * 0.62} {cy + s * 0.5} "
         f"C {cx - s * 0.8} {cy + s * 0.15}, {cx - s * 0.55} {cy - s * 0.55}, {cx} {cy - s * 1.15} Z")
    if empty:
        return (f'<path d="{d}" fill="#06121A" stroke="{INK}" stroke-width="{s * 0.14:.1f}" stroke-linejoin="round"/>'
                f'<path d="{d}" fill="none" stroke="#2A5A66" stroke-width="{s * 0.05:.1f}" transform="translate({cx * 0.1:.1f} {cy * 0.1:.1f}) scale(0.9)"/>'
                f'<path d="M{cx - s * 0.1} {cy - s * 0.6} L {cx + s * 0.08} {cy - s * 0.15} L {cx - s * 0.12} {cy + s * 0.2} L {cx + s * 0.05} {cy + s * 0.55}" '
                f'stroke="#1C3C46" stroke-width="{s * 0.06:.1f}" fill="none" stroke-linecap="round"/>')
    return (f'<path d="{d}" fill="url(#seedg)" stroke="{INK}" stroke-width="{s * 0.14:.1f}" stroke-linejoin="round"/>'
            f'<ellipse cx="{cx - s * 0.2}" cy="{cy - s * 0.1}" rx="{s * 0.14}" ry="{s * 0.34}" fill="#FFFFFF" opacity="0.85" transform="rotate(18 {cx} {cy})"/>'
            f'<circle cx="{cx + s * 0.12}" cy="{cy + s * 0.35}" r="{s * 0.16}" fill="{CYAN_L}" opacity="0.7"/>')


SEED_GRAD = (f'<radialGradient id="seedg" cx="40%" cy="38%" r="70%"><stop offset="0" stop-color="#FFFFFF"/>'
             f'<stop offset="0.35" stop-color="{CYAN_L}"/><stop offset="0.75" stop-color="{CYAN}"/><stop offset="1" stop-color="{CORE}"/></radialGradient>')


# ------------------------------------------------------------------ логотип
# LOAMHEART: «сердце в перегное». Центры букв измерены в Chrome для Cormorant SC 700 (кегль 230) и
# пересчитаны на кегль LOGO_SIZE; семя-сердце светится в «O».
LOGO_TEXT = "LOAMHEART"
_CENTERS_230 = [62.5, 211.5, 381.5, 561.5, 749, 899.5, 1045.5, 1199, 1344]
LOGO_SIZE, LOGO_GAP, LOGO_W = 200, 8, 1600
_k = LOGO_SIZE / 230
_x0 = (LOGO_W - (1418 * _k + LOGO_GAP * 8)) / 2
LETTERS = [(ch, _x0 + c * _k + LOGO_GAP * i) for i, (ch, c) in enumerate(zip(LOGO_TEXT, _CENTERS_230))]
SUBTITLE = "what the roots remember"


def logo_svg():
    W, Hh = LOGO_W, 560
    rng = random.Random(4)
    base = 300
    mid = W / 2
    left, right = LETTERS[0][1] - 70, LETTERS[-1][1] + 70
    defs = SEED_GRAD + (f'<linearGradient id="txt" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#FFFFFF"/>'
                        f'<stop offset="0.6" stop-color="{PALE}"/><stop offset="1" stop-color="#7FB4B8"/></linearGradient>')
    b = []
    # корешки свисают из-под букв (за основанием)
    for k in range(12):
        x = lerp(left + 40, right - 40, k / 11)
        b.append(LV.hanging_root(rng, x + rng.uniform(-18, 18), base + 18, rng.uniform(36, 96), rng.uniform(5, 9), PALE2, INK))
    # корень, на котором стоит слово: почти прямой, на концах закручивается вверх
    for sgn in (-1, 1):
        part, _ = root(mid, base + 20, 90 - sgn * 90, (right - left) / 2 + 70, 22, -1.15 * sgn, steps=70, w1=1.2, pw=7)
        b.append(part)
    b.append(f'<ellipse cx="{mid}" cy="{base + 20}" rx="30" ry="15" fill="{PALE}" stroke="{INK}" stroke-width="3"/>'
             f'<path d="M{mid - 20} {base + 16} q 20 -7 40 0" stroke="{SHADE}" stroke-width="2" fill="none"/>')
    b.append(leaf(left + 10, base + 12, 200, 36))
    b.append(leaf(right - 10, base + 12, -20, 36))
    b.append(leaf(mid - 36, base + 28, 150, 28))
    b.append(leaf(mid + 36, base + 28, 30, 28))
    # росток на вершине «A» в HEART: сердце даёт побег
    ax, ay = LETTERS[6][1] - 12, base - 134
    b.append(f'<path d="M{ax} {ay + 6} q -2 -14 4 -26" stroke="{INK}" stroke-width="7" fill="none" stroke-linecap="round"/>'
             f'<path d="M{ax} {ay + 6} q -2 -14 4 -26" stroke="{LEAF}" stroke-width="3.5" fill="none" stroke-linecap="round"/>')
    b.append(leaf(ax + 4, ay - 20, -55, 40, fill=LEAF_L, light="#E8FFD0"))
    b.append(leaf(ax + 2, ay - 14, -140, 28))
    for ch, x in LETTERS:
        b.append(f'<text x="{x:.1f}" y="{base}" text-anchor="middle" font-family="Cormorant SC" font-weight="700" font-size="{LOGO_SIZE}" '
                 f'fill="url(#txt)" stroke="{INK}" stroke-width="10" paint-order="stroke" stroke-linejoin="round">{ch}</text>')
    # семя-сердце в «O»
    ox = LETTERS[1][1]
    gd2, gc2 = glow(ox, base - 70, 110, CYAN, 0.75, "lg1")
    defs += gd2
    b.append(gc2)
    b.append(seed_gem(ox, base - 67, 25))
    b.append(f'<text x="{mid}" y="{base + 165}" text-anchor="middle" font-family="Cormorant SC" font-weight="600" font-size="48" '
             f'letter-spacing="12" fill="{PALE}" stroke="{INK}" stroke-width="7" paint-order="stroke">{SUBTITLE}</text>')
    return svg_doc(W, Hh, "".join(b), defs), W, Hh


# ------------------------------------------------------------------ сосуд души
def vessel_svgs():
    W = Hh = 300
    cx, cy, r = 150, 160, 76
    rng = random.Random(7)
    back = svg_doc(W, Hh,
                   f'<circle cx="{cx}" cy="{cy}" r="{r + 4}" fill="url(#vb)"/>'
                   f'<circle cx="{cx}" cy="{cy}" r="{r + 4}" fill="none" stroke="#123842" stroke-width="3"/>',
                   f'<radialGradient id="vb" cx="45%" cy="40%"><stop offset="0" stop-color="#0E2630"/><stop offset="1" stop-color="{DARK}"/></radialGradient>')
    fill = svg_doc(W, Hh,
                   f'<circle cx="{cx}" cy="{cy}" r="{r + 2}" fill="url(#vf)"/>'
                   + "".join(f'<path d="M{cx - r + 14} {cy + o} q {r * 0.5:.0f} {-16 - o * 0.1:.0f} {r:.0f} 0 t {r:.0f} 0" stroke="#FFFFFF" '
                             f'stroke-width="3" fill="none" opacity="0.35" stroke-linecap="round"/>' for o in (-30, 6, 40))
                   + f'<circle cx="{cx - 18}" cy="{cy + 22}" r="7" fill="#FFFFFF" opacity="0.5"/><circle cx="{cx + 26}" cy="{cy + 46}" r="4" fill="#FFFFFF" opacity="0.5"/>',
                   f'<radialGradient id="vf" cx="42%" cy="38%" r="70%"><stop offset="0" stop-color="#FFFFFF"/><stop offset="0.3" stop-color="{CYAN_L}"/>'
                   f'<stop offset="0.75" stop-color="{CYAN}"/><stop offset="1" stop-color="{CORE}"/></radialGradient>')
    parts = []
    # обод
    parts.append(f'<circle cx="{cx}" cy="{cy}" r="{r + 9}" fill="none" stroke="{INK}" stroke-width="17"/>'
                 f'<circle cx="{cx}" cy="{cy}" r="{r + 9}" fill="none" stroke="{PALE}" stroke-width="9"/>'
                 f'<circle cx="{cx}" cy="{cy}" r="{r + 9}" fill="none" stroke="{SHADE}" stroke-width="3" stroke-dasharray="2 9" />')
    # корни обвивают обод
    for a0, a1, wd in ((200, 330, 10), (-30, 95, 9), (100, 175, 8)):
        pts_o, pts_i = [], []
        for i in range(25):
            t = i / 24
            a = math.radians(a0 + (a1 - a0) * t)
            rr = r + 9 + 7 * math.sin(t * math.pi * 3)
            w = wd * (1 - abs(t - 0.5) * 1.4) + 2
            pts_o.append((cx + math.cos(a) * (rr + w / 2), cy + math.sin(a) * (rr + w / 2)))
            pts_i.append((cx + math.cos(a) * (rr - w / 2), cy + math.sin(a) * (rr - w / 2)))
        parts.append(f'<path d="{poly(pts_o + list(reversed(pts_i)))}" fill="{PALE}" stroke="{INK}" stroke-width="3" stroke-linejoin="round"/>')
    # корни, на которых сосуд висит снизу, и завитки
    for ang, ln, cu in ((105, 90, 0.9), (80, 70, -1.0), (128, 60, 1.1)):
        x0 = cx + math.cos(math.radians(ang)) * (r + 12)
        y0 = cy + math.sin(math.radians(ang)) * (r + 12)
        p, _ = root(x0, y0, ang, ln, 12, cu, steps=36)
        parts.append(p)
    for ang, cu in ((-150, -1.0), (-30, 1.0)):
        x0 = cx + math.cos(math.radians(ang)) * (r + 12)
        y0 = cy + math.sin(math.radians(ang)) * (r + 12)
        p, end = root(x0, y0, ang - 20 * (1 if cu < 0 else -1), 62, 11, cu, steps=36)
        parts.append(p)
    parts.append(leaf(cx - 22, cy - r - 12, -120, 46))
    parts.append(leaf(cx + 16, cy - r - 14, -62, 54))
    parts.append(leaf(cx + 4, cy - r - 16, -92, 30, fill=LEAF_L, light="#E8FFD0"))
    # блик стекла
    parts.append(f'<path d="M{cx - r * 0.72} {cy - r * 0.05} A {r * 0.78} {r * 0.78} 0 0 1 {cx - r * 0.05} {cy - r * 0.74}" '
                 f'stroke="#FFFFFF" stroke-width="7" fill="none" opacity="0.45" stroke-linecap="round"/>'
                 f'<circle cx="{cx - r * 0.42}" cy="{cy - r * 0.62}" r="4.5" fill="#FFFFFF" opacity="0.7"/>')
    frame = svg_doc(W, Hh, "".join(parts))
    return back, fill, frame, W, Hh


# ------------------------------------------------------------------ семена здоровья
def seed_svgs():
    W, Hh = 90, 110
    full = svg_doc(W, Hh, glow(45, 64, 44, CYAN, 0.45, "sg")[1] + seed_gem(45, 66, 30) + leaf(45, 32, -60, 24) + leaf(45, 32, -130, 16),
                   SEED_GRAD + glow(45, 64, 44, CYAN, 0.45, "sg")[0])
    empty = svg_doc(W, Hh, seed_gem(45, 66, 30, empty=True) + leaf(45, 32, -60, 22, fill="#17302A", light="#2E5A48"))
    return full, empty, W, Hh


# ------------------------------------------------------------------ сердца здоровья
# Здоровье — красные сердца с ростком (Loamheart — «сердце в перегное»): игрок сразу читает их как жизни,
# и они не путаются с бирюзовым сосудом души (энергия на лечение).
HEART_RED = "#E0213A"
HEART_GRAD = ('<radialGradient id="hg" cx="36%" cy="34%" r="78%"><stop offset="0" stop-color="#FFE1D8"/>'
              '<stop offset="0.22" stop-color="#FF7A66"/><stop offset="0.6" stop-color="#E0213A"/>'
              '<stop offset="1" stop-color="#6E0A1C"/></radialGradient>')


def heart_path(cx, cy, s):
    """Сердце с центром (cx, cy): ширина ≈ 2s, верх лопастей ≈ cy − 0.92s, остриё ≈ cy + 0.95s."""
    return (f"M{cx} {cy + s * 0.95} "
            f"C {cx - s * 0.38} {cy + s * 0.62}, {cx - s * 1.06} {cy + s * 0.18}, {cx - s * 1.0} {cy - s * 0.36} "
            f"C {cx - s * 0.95} {cy - s * 0.86}, {cx - s * 0.32} {cy - s * 1.02}, {cx} {cy - s * 0.5} "
            f"C {cx + s * 0.32} {cy - s * 1.02}, {cx + s * 0.95} {cy - s * 0.86}, {cx + s * 1.0} {cy - s * 0.36} "
            f"C {cx + s * 1.06} {cy + s * 0.18}, {cx + s * 0.38} {cy + s * 0.62}, {cx} {cy + s * 0.95} Z")


def heart(cx, cy, s, empty=False):
    d = heart_path(cx, cy, s)
    sprout_y = cy - s * 0.5
    if empty:
        return (f'<path d="{d}" fill="#220D14" stroke="{INK}" stroke-width="{s * 0.15:.1f}" stroke-linejoin="round"/>'
                f'<path d="{heart_path(cx, cy + s * 0.04, s * 0.8)}" fill="none" stroke="#8A3040" stroke-width="{s * 0.07:.1f}"/>'
                f'<path d="M{cx + s * 0.02} {cy - s * 0.42} L {cx - s * 0.14} {cy - s * 0.08} L {cx + s * 0.1} {cy + s * 0.2} '
                f'L {cx - s * 0.06} {cy + s * 0.55}" stroke="#5A1A26" stroke-width="{s * 0.08:.1f}" fill="none" '
                f'stroke-linecap="round" stroke-linejoin="round"/>'
                + leaf(cx, sprout_y, -62, s * 0.62, fill="#3A2C1C", light="#5C4A30"))
    return (f'<path d="{d}" fill="url(#hg)" stroke="{INK}" stroke-width="{s * 0.15:.1f}" stroke-linejoin="round"/>'
            # тень снизу справа и блики
            f'<path d="M{cx + s * 0.78} {cy - s * 0.1} C {cx + s * 0.7} {cy + s * 0.35}, {cx + s * 0.35} {cy + s * 0.6}, {cx + s * 0.05} {cy + s * 0.8}" '
            f'stroke="#7A0C20" stroke-width="{s * 0.12:.1f}" fill="none" stroke-linecap="round" opacity="0.7"/>'
            f'<ellipse cx="{cx - s * 0.52}" cy="{cy - s * 0.42}" rx="{s * 0.2}" ry="{s * 0.3}" fill="#FFFFFF" opacity="0.85" '
            f'transform="rotate(-38 {cx - s * 0.52} {cy - s * 0.42})"/>'
            f'<circle cx="{cx - s * 0.22}" cy="{cy - s * 0.66}" r="{s * 0.08}" fill="#FFFFFF" opacity="0.8"/>'
            + leaf(cx, sprout_y, -62, s * 0.56) + leaf(cx, sprout_y, -124, s * 0.38))


def heart_svgs():
    W, Hh = 104, 112
    gd, gc = glow(52, 62, 44, "#FF3B30", 0.38, "hgl")
    full = svg_doc(W, Hh, gc + heart(52, 62, 34), HEART_GRAD + gd)
    empty = svg_doc(W, Hh, heart(52, 62, 34, empty=True))
    return full, empty, W, Hh


def life_heart_svg():
    """Подбираемое «семя жизни» (+1 сердце) — то же сердце крупнее, с ореолом и двумя ростками."""
    W = Hh = 80
    gd, gc = glow(40, 42, 36, "#FF4A3A", 0.55, "lgl")
    body = gc + heart(40, 45, 22) + leaf(40, 45 - 11, -95, 10, fill=LEAF_L, light="#E8FFD0")
    return svg_doc(W, Hh, body, HEART_GRAD + gd), W, Hh


def build_hearts():
    full, empty, w, h = heart_svgs()
    save("heart_full", render(full, w, h, 2, k=0.7), 0.5)
    save("heart_empty", render(empty, w, h, 2, k=0.7), 0.5)
    svg, w, h = life_heart_svg()
    im = render(svg, w, h, 2, k=0.7)
    sprites = ROOT / "Assets" / "Art" / "Sprites"
    im.save(sprites / "life_heart.png", optimize=True)
    prev = ROOT / "Preview" / "sprites"
    prev.mkdir(parents=True, exist_ok=True)
    im.save(prev / "life_heart.webp", quality=92, method=5)
    print(f"  life_heart: {im.width}×{im.height} (Sprites, PPU 200)")


# ------------------------------------------------------------------ орнаменты
def divider_svg(W=760, Hh=120):
    cx, cy = W / 2, Hh / 2
    b = []
    for sgn in (-1, 1):
        p, _ = root(cx + sgn * 30, cy, 90 - sgn * 90, W / 2 - 70, 9, -1.1 * sgn, steps=60, w1=0.8, pw=7)
        b.append(p)
        p, _ = root(cx + sgn * 120, cy + 2, 90 - sgn * 90 + sgn * 18, 80, 5, 1.0 * sgn, steps=30, fill=PALE2, sw=2)
        b.append(p)
        b.append(leaf(cx + sgn * 70, cy - 2, -90 - sgn * 60, 22))
    gd, gc = glow(cx, cy, 46, CYAN, 0.7, "dg")
    b.append(gc)
    b.append(seed_gem(cx, cy + 4, 17))
    return svg_doc(W, Hh, "".join(b), gd + SEED_GRAD), W, Hh


def cursor_svgs(n=8):
    """Курсор меню: завиток растёт от текста наружу и раскрывает листок (кадры роста)."""
    W, Hh = 170, 90
    out = []
    for k in range(n):
        p = (k + 1) / n
        e = 1 - (1 - p) ** 2.2
        b = []
        x0, y0 = W - 14, Hh / 2
        part, end = root(x0, y0, 180, 40 + 105 * e, 11, -1.15 * e, steps=40, w1=0.8, pw=5)
        b.append(part)
        if e > 0.5:
            s = (e - 0.5) / 0.5
            b.append(leaf(x0 - 40, y0 - 3, -125, 26 * s))
            b.append(leaf(x0 - 62, y0 + 2, 120, 18 * s, fill=LEAF_L, light="#E8FFD0"))
        gd, gc = glow(x0 + 2, y0, 26 * (0.5 + 0.5 * e), CYAN, 0.8, f"cg{k}")
        b.append(gc)
        b.append(f'<circle cx="{x0}" cy="{y0}" r="{4 + 3 * e:.1f}" fill="{CYAN_L}" stroke="{INK}" stroke-width="2.5"/>')
        out.append(svg_doc(W, Hh, "".join(b), gd))
    return out, W, Hh


def frame_svg(W=400, Hh=400, inset=44):
    """Рамка панели для 9-slice (срез 150 px): тёмная подложка, двойная бледная линия,
    по углам — сплетение корней с листьями и светящимся семенем. Середины сторон — только прямые линии, их можно тянуть."""
    b = [f'<rect x="{inset}" y="{inset}" width="{W - 2 * inset}" height="{Hh - 2 * inset}" rx="10" fill="{DARK}" fill-opacity="0.92"/>',
         f'<rect x="{inset}" y="{inset}" width="{W - 2 * inset}" height="{Hh - 2 * inset}" rx="10" fill="none" stroke="{INK}" stroke-width="9"/>',
         f'<rect x="{inset}" y="{inset}" width="{W - 2 * inset}" height="{Hh - 2 * inset}" rx="10" fill="none" stroke="{PALE2}" stroke-width="3.2"/>',
         f'<rect x="{inset + 12}" y="{inset + 12}" width="{W - 2 * inset - 24}" height="{Hh - 2 * inset - 24}" rx="6" fill="none" stroke="{SHADE}" stroke-width="1.6"/>']
    c = inset + 2
    corner = []
    for ang, cu in ((0, -1.0), (90, 1.0)):
        p, _ = root(c, c, ang, 128, 15, cu, steps=40, pw=5)
        corner.append(p)
    for ang, cu in ((-20, 0.8), (110, -0.8)):
        p, _ = root(c, c, ang, 70, 8, cu, steps=30, pw=3, fill=PALE2, sw=2.4)
        corner.append(p)
    corner.append(leaf(c - 4, c - 4, -150, 34))
    corner.append(leaf(c - 4, c - 4, -120, 30, fill=LEAF_L, light="#E8FFD0"))
    gd, gc = glow(c, c, 30, CYAN, 0.8, "fg")
    corner.append(gc)
    corner.append(f'<circle cx="{c}" cy="{c}" r="13" fill="url(#seedg)" stroke="{INK}" stroke-width="3.5"/>'
                  f'<circle cx="{c - 4}" cy="{c - 4}" r="3.5" fill="#FFFFFF" opacity="0.9"/>')
    cs = "".join(corner)
    for sx, sy in ((1, 1), (-1, 1), (1, -1), (-1, -1)):
        b.append(f'<g transform="translate({0 if sx > 0 else W} {0 if sy > 0 else Hh}) scale({sx} {sy})">{cs}</g>')
    return svg_doc(W, Hh, "".join(b), gd + SEED_GRAD), W, Hh


def prompt_svg(W=260, Hh=96):
    """Плашка подсказки (3-slice по горизонтали): тёмная пилюля, завитки на концах."""
    b = [f'<rect x="40" y="22" width="{W - 80}" height="{Hh - 44}" rx="{(Hh - 44) / 2}" fill="{DARK}" fill-opacity="0.88" stroke="{INK}" stroke-width="6"/>',
         f'<rect x="40" y="22" width="{W - 80}" height="{Hh - 44}" rx="{(Hh - 44) / 2}" fill="none" stroke="{PALE2}" stroke-width="2"/>']
    for sgn, x in ((-1, 44), (1, W - 44)):
        p, _ = root(x, Hh / 2, 90 - sgn * 90, 40, 6, -1.0 * sgn, steps=26, pw=3)
        b.append(p)
        b.append(f'<circle cx="{x}" cy="{Hh / 2}" r="4.5" fill="{CYAN_L}" stroke="{INK}" stroke-width="2"/>')
    return svg_doc(W, Hh, "".join(b)), W, Hh


def bossbar_svg(W=1120, Hh=120):
    """Рамка полосы босса: дорожка (x 90..1030, y 56..74), обугленные корни-узлы по краям."""
    x0, x1, y0, y1 = 90, W - 90, 56, 74
    b = [f'<rect x="{x0 - 6}" y="{y0 - 6}" width="{x1 - x0 + 12}" height="{y1 - y0 + 12}" rx="4" fill="#120404" stroke="{INK}" stroke-width="6"/>',
         f'<rect x="{x0 - 6}" y="{y0 - 6}" width="{x1 - x0 + 12}" height="{y1 - y0 + 12}" rx="4" fill="none" stroke="#C9A08A" stroke-width="2"/>',
         f'<rect x="{x0}" y="{y0}" width="{x1 - x0}" height="{y1 - y0}" fill="#05060A"/>']
    for sgn, x in ((-1, x0 - 6), (1, x1 + 6)):
        p, _ = root(x, (y0 + y1) / 2, 90 - sgn * 90, 74, 16, -1.1 * sgn, steps=36, fill="#E8D2C2", pw=4)
        b.append(p)
        p, _ = root(x + sgn * 4, (y0 + y1) / 2, 90 - sgn * 90 - sgn * 40, 56, 9, 1.1 * sgn, steps=30, fill="#B8907A", sw=2.4, pw=4)
        b.append(p)
        gd, gc = glow(x, (y0 + y1) / 2, 28, EMBER, 0.8, f"bg{sgn}")
        b.insert(0, f'<defs>{gd}</defs>{gc}')
        b.append(f'<path d="M{x - 9} {(y0 + y1) / 2} L {x} {y0 - 6} L {x + 9} {(y0 + y1) / 2} L {x} {y1 + 6} Z" fill="{EMBER}" stroke="{INK}" stroke-width="3"/>')
    return svg_doc(W, Hh, "".join(b)), W, Hh


# ------------------------------------------------------------------ фон титульного экрана
MW, MH = 1760, 990   # с запасом на параллакс от мыши


def menu_far():
    p = LV.PAL["roots"]
    return LV.far_svg(p, MW, MH, seed=21)


def strand(ctrl, w0, w1, steps=60):
    """Толстый корень по контрольным точкам (Катмулл-Ром), ширина плавно от w0 к w1. Возвращает контур и осевую линию."""
    P = [ctrl[0]] + list(ctrl) + [ctrl[-1]]
    axis = []
    for k in range(steps + 1):
        u = k / steps * (len(ctrl) - 1)
        i = min(int(u), len(ctrl) - 2)
        t = u - i
        p0, p1, p2, p3 = P[i], P[i + 1], P[i + 2], P[i + 3]
        axis.append(tuple(0.5 * ((2 * p1[j]) + (-p0[j] + p2[j]) * t + (2 * p0[j] - 5 * p1[j] + 4 * p2[j] - p3[j]) * t * t +
                                 (-p0[j] + 3 * p1[j] - 3 * p2[j] + p3[j]) * t ** 3) for j in (0, 1)))
    left, right = [], []
    for k, (x, y) in enumerate(axis):
        a, b2 = axis[max(0, k - 1)], axis[min(len(axis) - 1, k + 1)]
        dx, dy = b2[0] - a[0], b2[1] - a[1]
        n = math.hypot(dx, dy) or 1
        w = (w0 + (w1 - w0) * k / steps) / 2
        left.append((x - dy / n * w, y + dx / n * w))
        right.append((x + dy / n * w, y - dx / n * w))
    return poly(left + list(reversed(right))), axis


def menu_mid():
    """Сердце Корней: исполинский ствол из сплетённых корней спускается со свода и расступается вокруг светящегося семени,
    ниже снова сходится и расползается корнями по дну пещеры. По корням от семени течёт свет."""
    p = LV.PAL["roots"]
    rng = random.Random(12)
    cx, hy = 1100, 455
    bark, bark2, edge = "#0C2633", "#081C27", "#2A6A7A"
    gd, gc = glow(cx, hy, 520, CYAN, 0.34, "hg")
    gd2, gc2 = glow(cx, hy, 150, CYAN_L, 0.95, "hg2")
    b = [gc]
    for x in (180, 470, 1560, 1720):
        b.append(f'<g opacity="0.7">{LV.giant_root(rng, x, -40, MH + 40, rng.uniform(70, 120), "#081A24", "#163E4C")}</g>')
    floor = MH - 115
    strands = []
    for s_ in (-1, -0.62, -0.25, 0.25, 0.62, 1):
        sg = 1 if s_ > 0 else -1
        spread = sg * rng.uniform(380, 700) * abs(s_) ** 0.6
        ctrl = [(cx + s_ * 190 + rng.uniform(-20, 20), -90),
                (cx + s_ * 120, 170),
                (cx + sg * (105 + abs(s_) * 80), hy - 40),
                (cx + sg * (95 + abs(s_) * 70), hy + 90),
                (cx + s_ * 75, 690),
                (cx + s_ * 120 + spread * 0.35, floor - 30),
                (cx + spread, floor + 10)]
        strands.append((abs(s_), ctrl))
    # дальние (внутренние) пряди темнее и за семенем, ближние — светлее и перед ним
    for depth, ctrl in sorted(strands, key=lambda t: t[0]):
        d, axis = strand(ctrl, 64 - depth * 14, 18)
        col = bark2 if depth < 0.5 else bark
        b.append(f'<path d="{d}" fill="{col}" stroke="{edge}" stroke-width="4" stroke-linejoin="round"/>')
        # свет течёт по корню от семени
        seg = [pt for pt in axis if hy - 200 < pt[1] < floor]
        if len(seg) > 3:
            off = 6 if ctrl[2][0] < cx else -6
            line = "M" + " L".join(f"{x + off:.0f} {y:.0f}" for x, y in seg)
            b.append(f'<path d="{line}" stroke="{CYAN}" stroke-width="3" fill="none" opacity="{0.25 + depth * 0.35:.2f}" stroke-linecap="round"/>')
        if depth < 0.5:
            b.append(gc2 if depth < 0.3 else "")
    # отсветы на прядях вокруг семени
    b.append(f'<ellipse cx="{cx}" cy="{hy + 20}" rx="150" ry="190" fill="none" stroke="{CYAN}" stroke-width="10" opacity="0.18"/>')
    b.append(seed_gem(cx, hy + 18, 58))
    for _ in range(24):
        b.append(LV.hanging_root(rng, rng.uniform(cx - 320, cx + 320), rng.uniform(40, 200), rng.uniform(60, 240), rng.uniform(5, 12), "#0E2A38", edge))
    b.append(LV.band(rng, MW, floor, 26, 0, "#061520", "#163E4C", 0, Hh=MH))
    for _ in range(16):
        b.append(LV.mushroom(rng, p, rng.uniform(0, MW), floor + 2 + rng.uniform(0, 30), rng.uniform(8, 14), warm=rng.random() < 0.3))
    return svg_doc(MW, MH, "".join(b), gd + gd2 + SEED_GRAD + LV.glow_defs(p))


def menu_fg():
    """Тёмная рамка переднего плана: уступ слева (на нём стоит герой), камни справа, корни сверху."""
    p = LV.PAL["roots"]
    rng = random.Random(31)
    fgc, edge = "#020509", "#0F2A36"
    b = []
    ledge = [(-40, MH + 40), (-40, 700), (120, 690), (260, 700), (420, 716), (520, 740), (560, 800), (600, MH + 40)]
    b.append(f'<path d="{poly(ledge)}" fill="{fgc}" stroke="{edge}" stroke-width="4" stroke-linejoin="round"/>')
    b.append(LV.turf(rng, p, 30, 702, 460))
    for x in (90, 150, 380):
        b.append(LV.mushroom(rng, p, x, 704, rng.uniform(9, 13), warm=x == 150))
    # справа — уступ, на котором стоит герой и смотрит на Сердце
    rock = [(MW + 40, MH + 40), (MW + 40, 730), (MW - 90, 744), (MW - 250, 748), (MW - 380, 756), (MW - 430, 790), (MW - 470, 860),
            (MW - 540, 930), (MW - 580, MH + 40)]
    b.append(f'<path d="{poly(rock)}" fill="{fgc}" stroke="{edge}" stroke-width="4" stroke-linejoin="round"/>')
    b.append(LV.turf(rng, p, MW - 400, 750, 430))
    b.append(LV.mushroom(rng, p, MW - 120, 746, 12))
    b.append(LV.mushroom(rng, p, MW - 330, 752, 9, warm=True))
    for _ in range(12):
        x = rng.choice((rng.uniform(-20, 380), rng.uniform(MW - 420, MW + 20)))
        b.append(LV.hanging_root(rng, x, -20, rng.uniform(120, 360), rng.uniform(12, 26), fgc, edge))
    for x in (60, 300, MW - 140):
        b.append(LV.vine(rng, p, x, -10, rng.uniform(140, 260)))
    b.append(f'<rect x="0" y="{MH - 160}" width="{MW}" height="160" fill="url(#fog)"/>')
    defs = (LV.glow_defs(p) + f'<linearGradient id="fog" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#36F0FF" stop-opacity="0"/>'
            f'<stop offset="1" stop-color="#36F0FF" stop-opacity="0.12"/></linearGradient>')
    return svg_doc(MW, MH, "".join(b), defs)


# ------------------------------------------------------------------ служебные спрайты для Unity
def plain_svgs():
    """Свечение (для пульса Сердца и спор), виньетка титульного экрана и белая полоса для заливок (тонируется цветом Image)."""
    glow_ = svg_doc(256, 256, '<circle cx="128" cy="128" r="128" fill="url(#g)"/>',
                    '<radialGradient id="g"><stop offset="0" stop-color="#FFFFFF"/><stop offset="0.25" stop-color="#FFFFFF" stop-opacity="0.75"/>'
                    '<stop offset="0.6" stop-color="#FFFFFF" stop-opacity="0.22"/><stop offset="1" stop-color="#FFFFFF" stop-opacity="0"/></radialGradient>')
    vig = svg_doc(960, 540, '<rect width="960" height="540" fill="url(#l)"/><rect width="960" height="540" fill="url(#r)"/>',
                  '<linearGradient id="l" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#01040A" stop-opacity="0.72"/>'
                  '<stop offset="0.42" stop-color="#01040A" stop-opacity="0.25"/><stop offset="0.6" stop-color="#01040A" stop-opacity="0"/></linearGradient>'
                  '<radialGradient id="r" cx="0.62" cy="0.45" r="0.75"><stop offset="0.55" stop-color="#000" stop-opacity="0"/>'
                  '<stop offset="1" stop-color="#000" stop-opacity="0.6"/></radialGradient>')
    bar = svg_doc(256, 24, '<rect width="256" height="24" fill="url(#b)"/>',
                  '<linearGradient id="b" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#FFFFFF"/><stop offset="0.45" stop-color="#E6E6E6"/>'
                  '<stop offset="1" stop-color="#9A9A9A"/></linearGradient>')
    return glow_, vig, bar


# ------------------------------------------------------------------ сборка
def main():
    print("UI:")
    svg, w, h = logo_svg()
    save("logo", render(svg, w, h, k=1.0, hatch=True), 0.6)
    back, fill, frame, w, h = vessel_svgs()
    save("vessel_back", render(back, w, h, k=0.6), 0.5)
    save("vessel_fill", render(fill, w, h, k=0.5, grain=False), 0.5)
    save("vessel_frame", render(frame, w, h, k=0.9, hatch=True), 0.5)
    full, empty, w, h = seed_svgs()
    save("seed_full", render(full, w, h, 2, k=0.7), 0.5)
    save("seed_empty", render(empty, w, h, 2, k=0.7), 0.5)
    build_hearts()
    svg, w, h = divider_svg()
    save("divider", render(svg, w, h, k=0.8), 0.6)
    svg, w, h = frame_svg()
    save("frame", render(svg, w, h, k=0.8))
    svg, w, h = prompt_svg()
    save("prompt", render(svg, w, h, k=0.7))
    svg, w, h = bossbar_svg()
    save("bossbar", render(svg, w, h, k=0.8))
    svgs, w, h = cursor_svgs()
    frames = [render(s, w, h, k=0.8) for s in svgs]
    cdir = OUT / "cursor"
    cdir.mkdir(parents=True, exist_ok=True)
    for i, im in enumerate(frames):
        im.save(cdir / f"cursor_{i:02d}.png", optimize=True)
    sheet = Image.new("RGBA", (w * len(frames), h))
    for i, im in enumerate(frames):
        sheet.paste(im, (i * w, 0))
    sheet.save(PREVIEW / "cursor.webp", quality=92, method=5)
    print(f"  cursor: {len(frames)} кадров {w}×{h}")
    g_, v_, b_ = plain_svgs()
    for name, svg, w, h in (("glow", g_, 256, 256), ("vignette", v_, 960, 540), ("bar", b_, 256, 24)):
        OUT.mkdir(parents=True, exist_ok=True)
        render_plain(svg, w, h).save(OUT / f"{name}.png", optimize=True)
        print(f"  {name}: {w}×{h} (только Unity)")
    for name, svg, k, hatch in (("menu_far", menu_far(), 2.2, False), ("menu_mid", menu_mid(), 1.6, True), ("menu_fg", menu_fg(), 1.4, True)):
        im = render(svg, MW, MH, k=k, hatch=hatch)
        save(name, im, 1.0, quality=86)


if __name__ == "__main__":
    if sys.argv[1:] == ["hearts"]:  # только сердца здоровья и подбираемое семя жизни
        build_hearts()
    else:
        main()
