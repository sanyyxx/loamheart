"""
Общий стиль игры «Корни»: палитра + эффект «карандаш и чернила».

Все генераторы и экспорт прогоняют свои SVG через stylize():
  1) recolor()  — заменяет базовые цвета на насыщенную игровую палитру (таблица PALETTE ниже);
  2) ink()      — SVG-фильтр: дрожащий от руки контур, вторая «набросочная» линия,
                  штриховка карандашом на теневой стороне, светлая кромка со стороны света и зерно бумаги.
Свет падает слева сверху. Seed фильтра меняется раз в 2–3 кадра — линии «живут», как в рисованной анимации.
Поменять палитру всей игры = поправить PALETTE и перезапустить генераторы.
"""
import math
import re

# старый цвет → новый (регистр не важен)
PALETTE = {
    # --- герой: глубокий мох и бирюзовое пламя
    "#34433A": "#1F5A43", "#1F2A24": "#0C2A20", "#3F5246": "#246B45", "#4A5E50": "#3A9257",
    "#6E8270": "#7CCB7A", "#7E9480": "#A6E38A", "#2A3A32": "#123A28", "#4E6456": "#4FA36A",
    "#141C18": "#06140E", "#9EE6FF": "#36F0FF", "#C8F3FF": "#B8FCFF", "#4FB4DA": "#0E8FD0",
    "#E6FAFF": "#E8FFFF", "#0A0F13": "#04070A", "#0B1A22": "#021018",
    # --- враги: фиолет становится ядовитой маджентой
    "#C9A0FF": "#E25CFF", "#E2C8FF": "#F6C4FF", "#B58AF0": "#A82EEB", "#D9BDFF": "#F4A6FF",
    "#A57AE8": "#B232F0", "#F2E6FF": "#FFE6FF", "#3A2A55": "#4A0F62",
    # Корнеед — красноватая кора, сочный мох
    "#4C403C": "#7A3E2A", "#2B2422": "#2E140E", "#3A3230": "#4A2418", "#1A1514": "#160806",
    "#45584A": "#3E7E34", "#5A4A44": "#8A4A2E", "#B9A89A": "#F0DDB0", "#1A1112": "#1A0606",
    # Спороплав — глубокий индиго
    "#5D6F8A": "#4458C8", "#2A3246": "#131850", "#4A5670": "#3A40A8", "#8796B0": "#9AAEFF",
    # Плевун — маджентовая шляпка, лиловая ножка
    "#4E5866": "#4A2E66", "#7A8696": "#9A6CC0", "#5A6474": "#5E3C82", "#4A3F5E": "#8E1F66",
    "#241E30": "#2E0626", "#6A5D84": "#D45AA6", "#3A4250": "#3A2448", "#3E4652": "#34204A",
    # Хранитель — обожжённое дерево и жар
    "#6A463C": "#8A3A20", "#3E2824": "#401409", "#241614": "#1A0604", "#2E1E1B": "#2C0F08",
    "#2A1A18": "#220A05", "#4A302A": "#5E2614", "#6E4A3E": "#A0522E", "#4A5446": "#4E6A28",
    "#5A3C33": "#6E2E18", "#3A2622": "#3A140A", "#2A1A16": "#1E0804", "#1A0F0D": "#140402",
    "#7E5446": "#B8663A", "#FF7A45": "#FF4E12", "#FFB27A": "#FFB02E", "#8A2A12": "#7A0C04",
    "#C2441C": "#E0260A", "#FF9A5A": "#FF8420", "#FFF2D6": "#FFF4C8", "#140A08": "#0E0302",
    "#5C3A33": "#7A2A1E", "#7A5A50": "#8A4A36",
    # объекты (скамейка, ворота, листья)
    "#8FA9BF": "#56C8D8", "#3B5266": "#1E5A70", "#1A2430": "#0A1C28", "#2C3E50": "#14344A",
    "#0B0F14": "#05060A",
}

_HEX = re.compile(r"#[0-9A-Fa-f]{6}\b")
_MAP = {k.upper(): v for k, v in PALETTE.items()}


def recolor(svg):
    return _HEX.sub(lambda m: _MAP.get(m.group(0).upper(), m.group(0)), svg)


def ink_filter(fid="ink", seed=1, k=1.0, hatch=True, light_deg=225, rot=32, grain=True):
    """
    k — масштаб эффекта в единицах SVG (1.0 для персонажей ~100–400 ед., 3–4 для фонов 2400 ед.).
    Фильтр считается в системе координат, повёрнутой на rot градусов, — так штрихи идут наискосок.
    Свечения (полупрозрачные яркие пятна) эффект не трогает: все накладки ограничены маской «тёмного и плотного».
    """
    shade = math.radians(light_deg + 180 - rot)   # направление «в тень» в повёрнутой системе
    dx, dy = math.cos(shade), math.sin(shade)
    D = 14 * k
    Rr = 4 * k
    f = f"""
<filter id="{fid}" x="-12%" y="-12%" width="124%" height="124%" color-interpolation-filters="sRGB">
 <feTurbulence type="fractalNoise" baseFrequency="{0.028 / k:.4f}" numOctaves="2" seed="{seed}" result="w1"/>
 <feDisplacementMap in="SourceGraphic" in2="w1" scale="{4.6 * k:.2f}" xChannelSelector="R" yChannelSelector="G" result="base"/>
 <feTurbulence type="fractalNoise" baseFrequency="{0.04 / k:.4f}" numOctaves="2" seed="{seed + 17}" result="w2"/>
 <feDisplacementMap in="SourceGraphic" in2="w2" scale="{9 * k:.2f}" xChannelSelector="G" yChannelSelector="R" result="g0"/>
 <feColorMatrix in="g0" type="matrix" values="0 0 0 0 0.01  0 0 0 0 0.01  0 0 0 0 0.03  -2 -4 -0.8 1.6 0" result="ghost"/>
 <feComponentTransfer in="ghost" result="ghostInk"><feFuncA type="linear" slope="0.6"/></feComponentTransfer>
 <feColorMatrix in="base" type="matrix" values="0 0 0 0 0  0 0 0 0 0  0 0 0 0 0  -0.7 -1.3 -0.3 1.1 0" result="dark"/>
 <feOffset in="SourceAlpha" dx="{-dx * D:.2f}" dy="{-dy * D:.2f}" result="sh"/>
 <feComposite in="SourceAlpha" in2="sh" operator="out" result="band0"/>
 <feGaussianBlur in="band0" stdDeviation="{3 * k:.2f}" result="band1"/>
 <feComposite in="band1" in2="dark" operator="in" result="band"/>
 <feFlood flood-color="#010208" flood-opacity="0.38"/>
 <feComposite in2="band" operator="in" result="shade"/>
 <feTurbulence type="fractalNoise" baseFrequency="{0.018 / k:.4f}" numOctaves="3" seed="{seed + 5}" result="bl"/>
 <feColorMatrix in="bl" type="matrix" values="0 0 0 0 0  0 0 0 0 0  0 0 0 0 0  2.2 0 0 0 -1.0" result="bla"/>
 <feComposite in="bla" in2="dark" operator="in" result="blm"/>
 <feFlood flood-color="#000000" flood-opacity="0.22"/>
 <feComposite in2="blm" operator="in" result="blot"/>
"""
    merge = '<feMergeNode in="blot"/><feMergeNode in="shade"/>'
    if hatch:
        f += f"""
 <feTurbulence type="fractalNoise" baseFrequency="{0.5 / k:.4f} {0.016 / k:.4f}" numOctaves="2" seed="{seed + 3}" result="hn"/>
 <feColorMatrix in="hn" type="matrix" values="0 0 0 0 0  0 0 0 0 0  0 0 0 0 0  10 0 0 0 -4.6" result="hl"/>
 <feOffset in="SourceAlpha" dx="{-dx * D * 1.6:.2f}" dy="{-dy * D * 1.6:.2f}" result="sh2"/>
 <feComposite in="SourceAlpha" in2="sh2" operator="out" result="hb0"/>
 <feGaussianBlur in="hb0" stdDeviation="{2.5 * k:.2f}" result="hb"/>
 <feComposite in="hl" in2="hb" operator="in" result="h1"/>
 <feComposite in="h1" in2="dark" operator="in" result="h2"/>
 <feFlood flood-color="#000105" flood-opacity="0.85"/>
 <feComposite in2="h2" operator="in" result="hatch"/>
 <feTurbulence type="fractalNoise" baseFrequency="{0.016 / k:.4f} {0.5 / k:.4f}" numOctaves="2" seed="{seed + 4}" result="cn"/>
 <feColorMatrix in="cn" type="matrix" values="0 0 0 0 0  0 0 0 0 0  0 0 0 0 0  10 0 0 0 -4.9" result="cl"/>
 <feComposite in="cl" in2="band0" operator="in" result="c1"/>
 <feComposite in="c1" in2="dark" operator="in" result="c2"/>
 <feFlood flood-color="#000105" flood-opacity="0.7"/>
 <feComposite in2="c2" operator="in" result="cross"/>
"""
        merge += '<feMergeNode in="hatch"/><feMergeNode in="cross"/>'
    f += f"""
 <feOffset in="SourceAlpha" dx="{dx * Rr:.2f}" dy="{dy * Rr:.2f}" result="rs"/>
 <feComposite in="SourceAlpha" in2="rs" operator="out" result="rb0"/>
 <feComposite in="rb0" in2="dark" operator="in" result="rb"/>
 <feFlood flood-color="#FFFFFF" flood-opacity="0.16"/>
 <feComposite in2="rb" operator="in" result="rim"/>
"""
    merge += '<feMergeNode in="rim"/>'
    if grain:
        f += f"""
 <feTurbulence type="fractalNoise" baseFrequency="{0.8 / k:.3f}" numOctaves="2" seed="{seed + 9}" result="gn"/>
 <feColorMatrix in="gn" type="matrix" values="0 0 0 0 0  0 0 0 0 0  0 0 0 0 0  3.4 0 0 0 -1.6" result="gs"/>
 <feComposite in="gs" in2="dark" operator="in" result="gd"/>
 <feFlood flood-color="#000000" flood-opacity="0.4"/>
 <feComposite in2="gd" operator="in" result="grain"/>
"""
        merge += '<feMergeNode in="grain"/>'
    f += f"""
 <feMerge result="ov">{merge}</feMerge>
 <feComposite in="ov" in2="base" operator="in" result="ovc"/>
 <feMerge><feMergeNode in="ghostInk"/><feMergeNode in="base"/><feMergeNode in="ovc"/></feMerge>
</filter>"""
    return f


def ink(svg, seed=1, k=1.0, hatch=True, rot=32, grain=True):
    """Обернуть содержимое SVG в карандашный фильтр."""
    m = re.search(r'viewBox="0 0 ([\d.]+) ([\d.]+)"', svg)
    w, h = float(m.group(1)), float(m.group(2))
    cx, cy = w / 2, h / 2
    filt = ink_filter("ink", seed, k, hatch, rot=rot, grain=grain)
    if "<defs>" in svg:
        svg = svg.replace("<defs>", "<defs>" + filt, 1)
        start = svg.index("</defs>") + len("</defs>")
    else:
        start = svg.index(">", svg.index("<svg")) + 1
        svg = svg[:start] + f"<defs>{filt}</defs>" + svg[start:]
        start = svg.index("</defs>") + len("</defs>")
    end = svg.rindex("</svg>")
    body = svg[start:end]
    wrapped = (f'<g transform="rotate({rot} {cx} {cy})" filter="url(#ink)">'
               f'<g transform="rotate({-rot} {cx} {cy})">{body}</g></g>')
    return svg[:start] + wrapped + svg[end:]


def stylize(svg, frame=0, k=1.0, hatch=True, boil=2, grain=True):
    """Палитра + карандаш. boil — раз во сколько кадров меняется дрожание линий."""
    return ink(recolor(svg), seed=1 + (frame // boil) % 7 * 13, k=k, hatch=hatch, grain=grain)
