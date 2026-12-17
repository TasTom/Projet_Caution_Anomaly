#!/usr/bin/env python3
"""
Génère une planche de contrôle qualité (QA) des 28 sprites 52° + leurs ombres 3D Blender
posés sur fond prairie verte pour détecter instantanément tout résidu chroma, découpe ou écart d'échelle.
"""
import json
import math
import os
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT_ROOT = os.path.join(ROOT, "Assets", "Art", "Village60")
MANIFEST = os.path.join(OUT_ROOT, "pivots_60deg.json")
DEST = os.path.join(HERE, "planche_village60.png")


def main():
    with open(MANIFEST, encoding="utf-8") as f:
        manifest = json.load(f)

    noms = list(manifest.keys())
    cols = 7
    rows = math.ceil(len(noms) / cols)
    cell_w, cell_h = 340, 340
    pad = 12
    canvas = Image.new("RGBA", (cols * cell_w + pad, rows * cell_h + pad), (108, 146, 78, 255))
    draw = ImageDraw.Draw(canvas)

    for idx, nom in enumerate(noms):
        r, c = divmod(idx, cols)
        x0 = pad + c * cell_w
        y0 = pad + r * cell_h
        # Fond damier prairie doux pour repérer instantanément la transparence et tout artefact chroma
        draw.rectangle([x0, y0, x0 + cell_w - pad, y0 + cell_h - pad], fill=(124, 166, 86, 255), outline=(60, 82, 46, 255), width=2)

        info = manifest[nom]
        sp_path = os.path.join(OUT_ROOT, info["sprite_rel"])
        sh_path = os.path.join(OUT_ROOT, info["shadow_rel"])
        sp = Image.open(sp_path).convert("RGBA")
        sh = Image.open(sh_path).convert("RGBA") if os.path.exists(sh_path) else None

        # Ajuste au cadre en conservant le ratio
        max_w = cell_w - pad - 24
        max_h = cell_h - pad - 44
        scale = min(1.0, max_w / max(1, sp.width), max_h / max(1, sp.height))
        nw = max(1, int(round(sp.width * scale)))
        nh = max(1, int(round(sp.height * scale)))
        sp_r = sp.resize((nw, nh), Image.Resampling.NEAREST)

        # Place l'ombre alignée via les pivots normalisés !
        anchor_x = x0 + (cell_w - pad) // 2
        anchor_y = y0 + cell_h - pad - 34
        px, py = info["sprite_pivot"]
        sp_x = int(round(anchor_x - px * nw))
        sp_y = int(round(anchor_y - (1.0 - py) * nh))

        if sh is not None:
            snw = max(1, int(round(sh.width * scale)))
            snh = max(1, int(round(sh.height * scale)))
            sh_r = sh.resize((snw, snh), Image.Resampling.BILINEAR)
            spx, spy = info["shadow_pivot"]
            sh_x = int(round(anchor_x - spx * snw))
            sh_y = int(round(anchor_y - (1.0 - spy) * snh))
            # Découpe à la cellule
            cell_layer = Image.new("RGBA", (cell_w - pad, cell_h - pad), (0, 0, 0, 0))
            cell_layer.alpha_composite(sh_r, (sh_x - x0, sh_y - y0))
            cell_layer.alpha_composite(sp_r, (sp_x - x0, sp_y - y0))
            canvas.alpha_composite(cell_layer, (x0, y0))
        else:
            canvas.alpha_composite(sp_r, (sp_x, sp_y))

        draw.rectangle([x0 + 4, y0 + cell_h - pad - 24, x0 + cell_w - pad - 4, y0 + cell_h - pad - 4], fill=(32, 26, 22, 210))
        draw.text((x0 + 10, y0 + cell_h - pad - 20), f"{nom} ({sp.width}x{sp.height})", fill=(250, 240, 210, 255))

    canvas.convert("RGB").save(DEST)
    print(f"Planche QA générée : {DEST} ({len(noms)} assets)")


if __name__ == "__main__":
    main()
