"""Classifie les tuiles du tileset herbe : quelle tuile est de l'herbe, quel est un chemin.

Les tuiles sont disposees en grille de 32x32 px. On mesure la proportion de violet
(herbe #6B4C7A environ) contre le gris (pierre) pour classer chaque cellule.
"""
import os
from PIL import Image

A = r"c:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly\Assets\TileSheet\Sols_Murs"
P = os.path.join(A, "TX Tileset Grass_purple.png")

im = Image.open(P).convert("RGBA")
W, H = im.size
TILE = 32
COLS = W // TILE
ROWS = H // TILE
print("grille : %d x %d tuiles de %dpx" % (COLS, ROWS, TILE))

px = im.load()


def est_pierre(c):
    """Gris : les 3 canaux proches et peu satures."""
    r, g, b, a = c
    if a < 128:
        return False
    mx, mn = max(r, g, b), min(r, g, b)
    return (mx - mn) < 30 and 60 < mx < 230


def est_herbe(c):
    """Violet : rouge et bleu nets, vert plus faible."""
    r, g, b, a = c
    if a < 128:
        return False
    return r > g + 15 and b > g + 15


print()
print("idx  col row  pierre%  herbe%   type")
print("-" * 52)

classification = {}
for row in range(ROWS):
    for col in range(COLS):
        idx = row * COLS + col
        n_p = n_h = n_tot = 0
        for y in range(row * TILE, (row + 1) * TILE):
            for x in range(col * TILE, (col + 1) * TILE):
                c = px[x, y]
                if c[3] < 128:
                    continue
                n_tot += 1
                if est_pierre(c):
                    n_p += 1
                elif est_herbe(c):
                    n_h += 1
        if n_tot == 0:
            t = "VIDE"
            pp = hh = 0
        else:
            pp = 100.0 * n_p / n_tot
            hh = 100.0 * n_h / n_tot
            if pp > 80:
                t = "CHEMIN"
            elif pp > 40:
                t = "BORD"
            elif hh > 80:
                t = "HERBE"
            else:
                t = "MIXTE"
        classification[idx] = (t, round(pp), round(hh))
        print("%3d  %2d  %2d   %5d%%  %5d%%   %s" % (idx, col, row, pp, hh, t))

# Recapitulatif
from collections import Counter
c = Counter(v[0] for v in classification.values())
print()
print("recapitulatif :", dict(c))

# Ecrit la liste des tuiles par type
out = []
for t in ("HERBE", "BORD", "CHEMIN", "MIXTE"):
    idxs = sorted([k for k, v in classification.items() if v[0] == t])
    out.append("%s (%d) : %s" % (t, len(idxs), ", ".join("TX Tileset Grass_purple_%d" % i for i in idxs)))

with open(r"c:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly\Tools\tileset_classes.txt", "w", encoding="utf-8") as f:
    f.write("\n".join(out))

print()
for l in out:
    print(l)
