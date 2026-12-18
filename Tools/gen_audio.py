#!/usr/bin/env python3
"""
Звук для Loamheart: берёт скачанные записи из Tools/audio_src и раскладывает их для Unity.

  Assets/Audio/SFX/<событие>/<событие>_NN.wav   короткие эффекты: моно, 44.1 кГц, тишина в начале срезана,
                                               пик выровнен к -1 дБ, хвост плавно гаснет; иногда два слоя
  Assets/Audio/Music/{menu,roots,boss}.mp3      музыка: громкость по LUFS (двухпроходный loudnorm)
  Assets/Audio/Ambience/{roots,ash}.wav         фон зон: громкость по LUFS, бесшовный луп (стык через кроссфейд)
  Assets/Audio/sfx.json                         громкость / высота тона / интервал каждого события (читает AudioImport.cs)

Источники и лицензии — в SOUNDS.md и CREDITS.md. Всё — живые записи (CC0 / общественное достояние / CC-BY).
Нужен только ffmpeg (brew install ffmpeg). Запуск из корня проекта:  python3 Tools/gen_audio.py
"""
import json
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Tools" / "audio_src"
OUT = ROOT / "Assets" / "Audio"
RATE = 44100

# Паки: короткое имя → (файл в audio_src, папка внутри архива)
PACKS = {
    "rpg": ("RPGsounds_Kenney.zip", "OGG/"),            # Kenney, CC0
    "ui": ("kenney_interfaceSounds.zip", "Audio/"),     # Kenney, CC0
    "swish": ("swishes.zip", "swishes/"),               # artisticdude, CC0
    "sfx": ("100-CC0-SFX_0.zip", ""),                   # rubberduck, CC0
    "cr": ("80-CC0-creature-SFX_0.zip", ""),            # rubberduck, CC0
}
ROAR = "monster_roar.wav"        # trazzz123, CC0
TROLL = "troll-roars_0.ogg"      # Darsycho, CC0 — 6 рыков подряд
TROLL_PARTS = [(0.0, 1.18), (1.82, 2.96), (3.61, 4.81), (5.34, 6.46), (7.05, 8.74), (9.35, 10.38)]


def C(src, pitch=1.0, start=None, dur=None, fade=0.04, layer=None, layer_vol=0.7):
    """Один вариант звука. src: "пак:файл" или файл из audio_src. pitch < 1 — ниже и медленнее (как замедление в Audacity).
    layer — второй звук, подмешанный сверху (тот же формат: dict от C)."""
    return dict(src=src, pitch=pitch, start=start, dur=dur, fade=fade, layer=layer, layer_vol=layer_vol)


def troll(i, pitch=1.0, fade=0.15):
    a, b = TROLL_PARTS[i]
    return C(TROLL, pitch, a, b - a + 0.05, fade)


# Событие → (варианты, громкость, высота тона от–до, мин. интервал)
EVENTS = {
    # герой
    "step": ([C(f"rpg:footstep0{i}") for i in (0, 1, 2, 4, 6, 8)], 0.32, 0.92, 1.08, 0.08),
    "jump": ([C(f"rpg:cloth{i}", dur=0.35, fade=0.12) for i in (1, 2, 3, 4)], 0.45, 1.0, 1.15, 0.05),
    "jump2": ([C(f"swish:swish-{i}", 1.25) for i in (3, 4, 5)], 0.5, 0.95, 1.08, 0.05),
    "land": ([C("rpg:dropLeather", 0.8)] + [C(f"rpg:bookPlace{i}", 0.8) for i in (1, 2, 3)], 0.5, 0.9, 1.05, 0.1),
    "dash": ([C(f"swish:swish-{i}", 0.75, layer=C("rpg:cloth3", dur=0.35, fade=0.15), layer_vol=0.5) for i in (7, 9)],
             0.7, 0.95, 1.05, 0.1),
    "swing": ([C(f"swish:swish-{i}") for i in (1, 2, 6, 8, 10, 11)], 0.7, 0.92, 1.1, 0.05),
    "hit": ([C(f"sfx:hit_0{i}", layer=C("rpg:chop"), layer_vol=0.6) for i in (1, 2, 3, 4)], 0.85, 0.92, 1.08, 0.04),
    "hurt": ([C(f"sfx:glass_0{i}") for i in (1, 2, 3)], 0.8, 0.95, 1.05, 0.2),  # герой — дух света: звук хрупкий
    "death": ([C("sfx:glass_04", 0.9, fade=0.3), C("sfx:glass_05", 0.9, fade=0.3)], 0.9, 0.97, 1.0, 0.5),  # дух разбился
    "heal": ([C("sfx:bell_01", fade=0.4), C("sfx:bell_03", fade=0.6)], 0.6, 0.98, 1.02, 0.3),
    "bench": ([C("sfx:gong_01", fade=0.4), C("sfx:gong_02", fade=0.4)], 0.65, 0.97, 1.0, 0.5),
    "seed": ([C("sfx:bell_02", 1.3, fade=0.2), C("sfx:bell_03", 1.5, fade=0.5)], 0.7, 1.0, 1.0, 0.3),
    # враги
    "enemy_hurt": ([C(f"cr:hurt_0{i}") for i in (1, 2, 3, 4, 5)], 0.6, 0.95, 1.15, 0.06),
    "enemy_death": ([C(n, 0.85, layer=C("rpg:chop"), layer_vol=0.6) for n in ("cr:burble_01", "cr:burble_02", "cr:ooh")],
                    0.7, 0.92, 1.05, 0.08),
    "enemy_alert": ([C(f"cr:bug_0{i}") for i in (1, 2, 3, 4)], 0.5, 0.95, 1.1, 0.3),
    "shooter_wind": ([C("cr:breath"), C("cr:nose")], 0.6, 0.95, 1.1, 0.3),  # вдох перед плевком
    "shoot": ([C(f"cr:spit_0{i}") for i in (1, 2, 3)], 0.6, 0.92, 1.08, 0.08),
    "parry": ([C("sfx:plop_01"), C("sfx:plop_02")], 0.55, 0.9, 1.1, 0.05),
    # Хранитель
    "roar": ([C(ROAR, 0.9, 0.0, 3.4, 0.8), troll(4, 0.8, 0.3)], 1.0, 0.97, 1.03, 0.5),
    "boss_hurt": ([C(f"cr:grunt_0{i}", 0.6, layer=C("sfx:wooden_01"), layer_vol=0.8) for i in (2, 3, 4)],
                  0.75, 0.95, 1.05, 0.08),
    "boss_wind": ([troll(0, 0.85), troll(2, 0.85), troll(3, 0.85)], 0.75, 0.95, 1.05, 0.3),
    "boss_dash": ([C("swish:swish-9", 0.5), C("swish:swish-4", 0.55)], 0.9, 0.95, 1.05, 0.2),
    "boss_jump": ([C("cr:grunt_01", 0.65), C("cr:grunt_05", 0.65)], 0.8, 0.95, 1.05, 0.2),
    "slam": ([C(f"sfx:slam_0{i}", 0.7, layer=C("sfx:explosion", 0.6), layer_vol=0.6) for i in (1, 2, 3, 7)],
             1.0, 0.95, 1.05, 0.1),
    # мир
    "gate": ([C("rpg:doorClose_2", 0.6, layer=C("sfx:slam_06", 0.6), layer_vol=0.7)], 0.9, 1.0, 1.0, 0.5),
    "door_hit": ([C(f"sfx:wooden_0{i}", 0.85) for i in (1, 2, 3)], 0.85, 0.95, 1.05, 0.05),
    "blocked": ([C("sfx:metal_02", 0.8), C("sfx:metal_03", 0.8)], 0.6, 0.95, 1.05, 0.1),  # клинок отскакивает
    "door_break": ([C("rpg:creak2", layer=C("sfx:wooden_03", 0.6), layer_vol=1.0),
                    C("rpg:creak1", layer=C("sfx:door_close_02", 0.7), layer_vol=1.0)], 1.0, 0.95, 1.05, 0.3),
    # интерфейс: тихие щелчки и бумага (мир нарисован карандашом)
    "ui_move": ([C("ui:select_001", fade=0.01), C("ui:select_002", fade=0.01)], 0.35, 0.95, 1.05, 0.05),
    "ui_ok": ([C("rpg:bookClose")], 0.55, 0.97, 1.03, 0.05),
    "ui_back": ([C("rpg:bookFlip3")], 0.5, 0.97, 1.03, 0.05),
}

# Музыка и фон: (файл в audio_src, LUFS, луп через кроссфейд, формат)
TRACKS = {
    "Music/menu": ("Erik_Satie_-_gymnopedies_-_la_1_ere._lent_et_douloureux.ogg", -20, False, "mp3"),
    "Music/roots": ("Satie_-_Gnossienne_1.ogg", -21, False, "mp3"),
    "Music/boss": ("Anabasis_II.mp3", -17, False, "mp3"),
    "Ambience/roots": ("dungeon_ambient_1_0.ogg", -27, True, "wav"),
    "Ambience/ash": ("dark_cavern_ambient_002.ogg", -27, True, "wav"),
}


def ff(*args, capture=False):
    r = subprocess.run(["ffmpeg", "-hide_banner", "-nostdin", "-y", *args], capture_output=True, text=True)
    if r.returncode != 0:
        sys.exit(f"ffmpeg: {r.stderr[-800:]}")
    return r.stderr if capture else None


def duration(path):
    r = subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", str(path)],
                       capture_output=True, text=True)
    return float(r.stdout.strip())


class Sources:
    """Достаёт нужные файлы из архивов во временную папку (только по точному имени, ничего не запускает)."""

    def __init__(self, tmp):
        self.tmp = Path(tmp)
        self.zips = {k: zipfile.ZipFile(SRC / f) for k, (f, _) in PACKS.items()}

    def get(self, src):
        if ":" not in src:
            return SRC / src
        pack, name = src.split(":")
        member = PACKS[pack][1] + name + (".wav" if pack == "swish" else ".ogg")
        out = self.tmp / f"{pack}_{Path(member).name}"
        if not out.exists():
            out.write_bytes(self.zips[pack].read(member))
        return out


def chain(c):
    """Фильтры одного слоя: моно, обрезка, срез тишины в начале, высота тона, затухание хвоста."""
    f = ["aformat=channel_layouts=mono", f"aresample={RATE}"]
    if c["start"] is not None or c["dur"] is not None:
        f.append(f"atrim=start={c['start'] or 0}" + (f":duration={c['dur']}" if c["dur"] else ""))
        f.append("asetpts=PTS-STARTPTS")
    f.append("silenceremove=start_periods=1:start_threshold=-50dB")
    if c["pitch"] != 1.0:
        f += [f"asetrate={RATE * c['pitch']:.0f}", f"aresample={RATE}"]
    f += ["afade=t=in:d=0.003", "areverse", f"afade=t=in:d={c['fade']}", "areverse"]
    return ",".join(f)


def render_sfx(c, src, out):
    inputs = ["-i", str(src.get(c["src"]))]
    graph = f"[0:a]{chain(c)}[a0]"
    last = "[a0]"
    if c["layer"]:
        inputs += ["-i", str(src.get(c["layer"]["src"]))]
        graph += f";[1:a]{chain(c['layer'])},volume={c['layer_vol']}[a1];[a0][a1]amix=inputs=2:duration=longest:normalize=0[m]"
        last = "[m]"
    # пик — к -1 дБ: громкость события потом задаётся в sfx.json
    peak = re.search(r"max_volume: (-?[\d.]+) dB",
                     ff(*inputs, "-filter_complex", graph + f";{last}volumedetect[o]", "-map", "[o]", "-f", "null", "-", capture=True))
    gain = -1.0 - float(peak.group(1)) if peak else 0.0
    ff(*inputs, "-filter_complex", graph + f";{last}volume={gain:.2f}dB[o]", "-map", "[o]", "-c:a", "pcm_s16le", str(out))


def render_track(name, file, lufs, loop, fmt):
    src = SRC / file
    out = OUT / f"{name}.{fmt}"
    pre = "silenceremove=start_periods=1:start_threshold=-60dB,areverse,silenceremove=start_periods=1:start_threshold=-60dB,areverse"
    # 1-й проход loudnorm: замер; 2-й — линейно (динамика фортепиано не сжимается)
    stats = ff("-i", str(src), "-af", f"{pre},loudnorm=I={lufs}:TP=-1.5:LRA=11:print_format=json", "-f", "null", "-", capture=True)
    m = json.loads(stats[stats.rindex("{"):stats.rindex("}") + 1])
    norm = (f"loudnorm=I={lufs}:TP=-1.5:LRA=11:linear=true:measured_I={m['input_i']}:measured_TP={m['input_tp']}:"
            f"measured_LRA={m['input_lra']}:measured_thresh={m['input_thresh']}:offset={m['target_offset']}")
    codec = ["-c:a", "libmp3lame", "-b:a", "224k"] if fmt == "mp3" else ["-c:a", "pcm_s16le"]
    if loop:
        # бесшовный луп: конец плавно переходит в первые 4 с, которые затем срезаются с начала
        xf = 4
        graph = (f"[0:a]{pre},aresample={RATE},asplit[a][b];[a]atrim=0:{xf},asetpts=PTS-STARTPTS[head];"
                 f"[b]atrim=start={xf},asetpts=PTS-STARTPTS[body];[body][head]acrossfade=d={xf}:c1=qsin:c2=qsin,{norm}[o]")
        ff("-i", str(src), "-filter_complex", graph, "-map", "[o]", "-ar", str(RATE), *codec, str(out))
    else:
        ff("-i", str(src), "-af", f"{pre},afade=t=in:d=0.5,areverse,afade=t=in:d=2,areverse,{norm}", "-ar", str(RATE),
           *codec, str(out))
    return out


def main():
    if not shutil.which("ffmpeg"):
        sys.exit("Нужен ffmpeg: brew install ffmpeg")
    missing = [f for f, _ in PACKS.values() if not (SRC / f).exists()] + \
              [t[0] for t in TRACKS.values() if not (SRC / t[0]).exists()] + [f for f in (ROAR, TROLL) if not (SRC / f).exists()]
    if missing:
        sys.exit(f"Нет файлов в {SRC}: {', '.join(missing)} (ссылки — в SOUNDS.md)")

    sfx_root = OUT / "SFX"
    for d in (OUT / "Music", OUT / "Ambience", sfx_root):
        d.mkdir(parents=True, exist_ok=True)
    specs = []
    with tempfile.TemporaryDirectory() as tmp:
        src = Sources(tmp)
        for name, (variants, vol, p0, p1, gap) in EVENTS.items():
            folder = sfx_root / name
            if folder.exists():  # пересобираем папку целиком; .meta Unity создаст заново
                for f in folder.iterdir():
                    if f.suffix in (".wav", ".ogg") or f.name.endswith((".wav.meta", ".ogg.meta")):
                        f.unlink()
            folder.mkdir(exist_ok=True)
            for i, c in enumerate(variants, 1):
                render_sfx(c, src, folder / f"{name}_{i:02d}.wav")
            specs.append(dict(name=name, vol=vol, p0=p0, p1=p1, gap=gap))
            print(f"  {name:13s} {len(variants)} вар.")
    (OUT / "sfx.json").write_text(json.dumps({"events": specs}, ensure_ascii=False, indent=1))

    for name, (file, lufs, loop, fmt) in TRACKS.items():
        out = render_track(name, file, lufs, loop, fmt)
        print(f"  {name:15s} {duration(out):6.1f} с  {out.stat().st_size / 2**20:5.1f} МБ")
    print(f"Готово: {len(EVENTS)} звуковых событий, {len(TRACKS)} дорожки → {OUT.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
