"""
Экспорт статичных SVG из Assets/Art/Source в PNG для Unity (Assets/Art/Sprites) — в стиле игры
(палитра + карандаш, см. Tools/style.py). Рендер через headless Chrome.
Запуск: python3 Tools/export_png.py [имя ...]
Нужны: Google Chrome и Pillow (pip install pillow).

Персонажи и объекты — 2x (Pixels Per Unit = 200 в Unity).
Фоны и уровень делает Tools/gen_level.py.
"""
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import gen_hero_anim as H  # noqa: E402  (render_sheet)
import style  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets" / "Art" / "Source"
DST = ROOT / "Assets" / "Art" / "Sprites"


def main():
    DST.mkdir(parents=True, exist_ok=True)
    only = set(sys.argv[1:])
    for svg in sorted(SRC.glob("*.svg")):
        if only and svg.stem not in only:
            continue
        text = svg.read_text(encoding="utf-8")
        m = re.search(r'viewBox="0 0 ([\d.]+) ([\d.]+)"', text)
        w, h = round(float(m.group(1))), round(float(m.group(2)))
        glow_only = svg.stem in ("projectile", "shockwave")
        styled = style.stylize(text, hatch=not glow_only, grain=not glow_only)
        frame = H.render_sheet([styled], w, h, 2, cols=1)[0]
        out = DST / (svg.stem + ".png")
        frame.save(out, optimize=True)
        print(f"{out.relative_to(ROOT)}  {w * 2}x{h * 2}")


if __name__ == "__main__":
    main()
