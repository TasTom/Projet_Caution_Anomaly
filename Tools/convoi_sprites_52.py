"""Genere les sprites pixel-art 52 degres dedies au boss Le Convoi (Le Bornage) :
- convoi_suite_52.png & convoi_suite_52_2.png (variante spectrale ardoise-argent & cristaux cyan glacial)
- convoi_tete_52.png  & convoi_tete_52_2.png  (variante ossuaire os-argent & crete cyan-glace)
- sceau_convoi_52.png (sceau rituel spectral au sol 128x128 pour la superposition des plans)
"""
from __future__ import annotations

import colorsys
import math
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SRC_SLIME = ROOT / "Assets/Art/Personnages52/Ennemis/boss_slime.png"
SRC_CHOMP = ROOT / "Assets/Art/Personnages52/Ennemis/boss_chomp.png"
OUT_DIR = ROOT / "Assets/Art/Personnages52/LeBornage"


def clamp01(v: float) -> float:
    return 0.0 if v < 0.0 else (1.0 if v > 1.0 else v)


def remapper_convoi_suite(img: Image.Image, frame2: bool) -> Image.Image:
    src = img.convert("RGBA")
    w, h = src.size
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    sp = src.load()
    dp = out.load()

    for y in range(h):
        for x in range(w):
            r, g, b, a = sp[x, y]
            if a == 0:
                continue
            rf, gf, bf = r / 255.0, g / 255.0, b / 255.0
            hue, sat, val = colorsys.rgb_to_hsv(rf, gf, bf)
            hdeg = hue * 360.0

            # 1. Yeux chauds (jaune/peche) -> braises blanches-cyan spectrales
            if 10.0 <= hdeg <= 70.0 and sat > 0.22 and val > 0.42:
                nh = 186.0 / 360.0
                ns = clamp01(sat * 0.42)
                nv = clamp01(val * (1.18 if frame2 else 1.10))
            # 2. Cristaux magenta/violet vifs -> cristal cyan-glace de la Veilee
            elif 266.0 <= hdeg <= 345.0 and sat > 0.36 and val > 0.38:
                nh = (188.0 + (hdeg - 295.0) * 0.16) / 360.0
                ns = clamp01(sat * 0.86)
                nv = clamp01(val * (1.16 if frame2 else 1.07))
            # 3. Corps gelatineux violet -> ardoise lunaire argentee et indigo spectral
            else:
                # Garde les contours tres sombres nets
                if val < 0.18:
                    nh = 225.0 / 360.0
                    ns = clamp01(sat * 0.45)
                    nv = val * 0.96
                else:
                    nh = 216.0 / 360.0
                    ns = clamp01(sat * 0.42)
                    # Eclaircit legerement les hauts pour un aspect spectral argente
                    lift = 1.0 + 0.14 * (1.0 - y / max(1, h))
                    nv = clamp01(val * lift * (1.04 if frame2 else 1.0))

            nr, ng, nb = colorsys.hsv_to_rgb(nh % 1.0, ns, nv)
            dp[x, y] = (int(nr * 255), int(ng * 255), int(nb * 255), a)

    # Ajoute de fines flammeches spectrales cyan au sommet en frame 2
    if frame2:
        wisps = [
            (w // 2, 8, (186, 252, 255, 220)),
            (w // 2 - 2, 12, (124, 236, 255, 195)),
            (w // 2 + 3, 14, (218, 255, 255, 210)),
            (int(w * 0.27), 44, (144, 244, 255, 200)),
            (int(w * 0.74), 46, (144, 244, 255, 200)),
        ]
        for wx, wy, col in wisps:
            for dy in range(-2, 3):
                for dx in range(-1, 2):
                    if abs(dx) + abs(dy) <= 2:
                        px, py = wx + dx, wy + dy
                        if 0 <= px < w and 0 <= py < h and dp[px, py][3] == 0:
                            dp[px, py] = col

    return out


def remapper_convoi_tete(img: Image.Image, frame2: bool) -> Image.Image:
    src = img.convert("RGBA")
    w, h = src.size
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    sp = src.load()
    dp = out.load()

    for y in range(h):
        for x in range(w):
            r, g, b, a = sp[x, y]
            if a == 0:
                continue
            rf, gf, bf = r / 255.0, g / 255.0, b / 255.0
            hue, sat, val = colorsys.rgb_to_hsv(rf, gf, bf)
            hdeg = hue * 360.0

            # 1. Cristaux lavande/violet (corne centrale, ailes jugales, gueule) -> cyan-glace electrique
            if 240.0 <= hdeg <= 340.0 and sat > 0.24 and val > 0.24:
                nh = (186.0 + (hdeg - 280.0) * 0.14) / 360.0
                ns = clamp01(sat * 0.94)
                nv = clamp01(val * (1.14 if frame2 else 1.05))
            # 2. Plaques de carapace bronze/brun -> os argente & acier-ardoise pale
            elif (hdeg <= 60.0 or hdeg >= 340.0) and val >= 0.17:
                # Les yeux situes dans la bande mediane brillent en cyan glacial
                if 0.62 * h <= y <= 0.76 * h and 0.30 * w <= x <= 0.70 * w and val > 0.45 and sat > 0.28:
                    nh = 186.0 / 360.0
                    ns = 0.48
                    nv = clamp01(val * (1.28 if frame2 else 1.18))
                else:
                    nh = 218.0 / 360.0
                    ns = clamp01(sat * 0.22 + 0.06)
                    nv = clamp01(val * 1.18)
            # 3. Zones tres sombres et contours -> indigo profond net
            else:
                nh = 224.0 / 360.0
                ns = clamp01(sat * 0.40)
                nv = clamp01(val * (1.03 if frame2 else 0.98))

            nr, ng, nb = colorsys.hsv_to_rgb(nh % 1.0, ns, nv)
            dp[x, y] = (int(nr * 255), int(ng * 255), int(nb * 255), a)

    # Flammeches glaciales autour de la grande corne en frame 2
    if frame2:
        wisps = [
            (w // 2 - 4, 14, (164, 248, 255, 215)),
            (w // 2 + 5, 22, (206, 255, 255, 210)),
            (int(w * 0.10), int(h * 0.36), (132, 238, 255, 195)),
            (int(w * 0.90), int(h * 0.36), (132, 238, 255, 195)),
        ]
        for wx, wy, col in wisps:
            for dy in range(-2, 3):
                for dx in range(-1, 2):
                    if abs(dx) + abs(dy) <= 2:
                        px, py = wx + dx, wy + dy
                        if 0 <= px < w and 0 <= py < h and dp[px, py][3] == 0:
                            dp[px, py] = col

    return out


def generer_sceau_convoi() -> Image.Image:
    """Anneau runique pixel-art 128x128 (perspective 52° aplatie en ellipse) pour le sol."""
    sz = 128
    img = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    px = img.load()
    cx = cy = (sz - 1) * 0.5

    for y in range(sz):
        for x in range(sz):
            dx = (x - cx) / 56.0
            dy = (y - cy) / 56.0
            r = math.hypot(dx, dy)
            ang = math.atan2(dy, dx)

            a = 0.0
            # Anneau exterieur fin
            if 0.84 <= r <= 0.94:
                a = max(a, 0.78)
            # Anneau interieur pointille (12 encoches de veille)
            if 0.62 <= r <= 0.70:
                sect = (ang + math.pi) / (2.0 * math.pi) * 12.0
                if (sect % 1.0) < 0.62:
                    a = max(a, 0.62)
            # Quatre bornes cardinales
            if 0.70 <= r <= 0.96:
                for k in range(4):
                    diff = abs(((ang - k * math.pi * 0.5 + math.pi) % (2.0 * math.pi)) - math.pi)
                    if diff < 0.07:
                        a = max(a, 0.92)
            # Voile central tres leger
            if r < 0.62:
                a = max(a, 0.14 * (1.0 - r / 0.62))

            if a > 0.01:
                # Degrade cyan-glace vers lavande pale
                t = clamp01((r - 0.55) / 0.40)
                cr = int(128 + 52 * (1.0 - t))
                cg = int(234 - 28 * (1.0 - t))
                cb = 255
                px[x, y] = (cr, cg, cb, int(clamp01(a) * 255))

    return img


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    slime = Image.open(SRC_SLIME)
    chomp = Image.open(SRC_CHOMP)

    remapper_convoi_suite(slime, False).save(OUT_DIR / "convoi_suite_52.png")
    remapper_convoi_suite(slime, True).save(OUT_DIR / "convoi_suite_52_2.png")
    remapper_convoi_tete(chomp, False).save(OUT_DIR / "convoi_tete_52.png")
    remapper_convoi_tete(chomp, True).save(OUT_DIR / "convoi_tete_52_2.png")
    generer_sceau_convoi().save(OUT_DIR / "sceau_convoi_52.png")
    print("OK : 5 sprites Convoi generes dans", OUT_DIR)


if __name__ == "__main__":
    main()
