"""Apercu du niveau : tuiles + teinte de corruption, rendu a l'echelle 1 case = 4 px.

Vert  = herbe, gris = pierre, violet = corruption de l'anomalie.
Les bords d'herbe autour de la pierre sont dessines en beige pour lire le trace.
"""
import os
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))


def lit(nom):
    with open(os.path.join(HERE, nom), encoding="utf-8") as f:
        entete = f.readline().split()
        cx0, cy0, w, h = (int(v) for v in entete)
        lignes = [l.split() for l in f.read().splitlines() if l.strip()]
    return cx0, cy0, w, h, lignes


cx0, cy0, W, H, tiles = lit("level_tiles.txt")
_, _, _, _, tint = lit("level_tint.txt")

E = 3  # pixels par case
img = Image.new("RGB", (W * E, H * E), (24, 24, 30))
px = img.load()

n_pierre = n_bord = 0
for gy in range(H):
    for gx in range(W):
        t = tiles[gy][gx]
        idx = int(t[1:])
        pierre = t[0] == "S"
        if pierre:
            n_pierre += 1
            base = (128, 124, 118)
        elif idx in (36, 37, 38, 39, 44, 45, 46, 47, 52, 53, 54, 55):
            n_bord += 1
            base = (168, 146, 108)      # bord d'herbe
        elif idx in (34, 35, 42, 43, 50, 51):
            n_bord += 1
            base = (158, 140, 106)
        elif idx == 0:
            base = (58, 82, 46)         # herbe pleine
        else:
            base = (72, 104, 54)        # decalque d'herbe

        r, g, b = (int(v) for v in tint[gy][gx].split(","))
        c = (base[0] * r // 255, base[1] * g // 255, base[2] * b // 255)

        for dy in range(E):
            for dx in range(E):
                px[gx * E + dx, gy * E + dy] = c

# Marquage des points cles
def marque(wx, wy, coul):
    gx, gy = int(round(wx - 411.5)) - cx0, int(round(wy - 281.5)) - cy0
    for dy in range(-2, 3):
        for dx in range(-2, 3):
            if 0 <= gx + dx < W and 0 <= gy + dy < H:
                for ey in range(E):
                    for ex in range(E):
                        px[(gx + dx) * E + ex, (gy + dy) * E + ey] = coul


import csv
with open(os.path.join(HERE, "level_points.csv"), newline="", encoding="utf-8") as f:
    for r in csv.DictReader(f, delimiter=";"):
        if r["type"] == "depart":
            marque(float(r["x"]), float(r["y"]), (60, 200, 255))
        elif r["type"] == "arene":
            marque(float(r["x"]), float(r["y"]), (255, 60, 60))
        elif r["type"] == "anomalie":
            marque(float(r["x"]), float(r["y"]), (255, 40, 255))
        elif r["type"] == "pnj":
            marque(float(r["x"]), float(r["y"]), (255, 220, 70))
        elif r["type"] == "salle":
            marque(float(r["x"]), float(r["y"]), (90, 255, 140))

out = os.path.join(HERE, "preview_niveau.png")
img.resize((W * E, H * E), Image.NEAREST).save(out)
print("cases pierre : %d   bords d'herbe : %d" % (n_pierre, n_bord))
print("->", out)
