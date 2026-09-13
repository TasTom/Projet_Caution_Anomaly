"""Analyse chaque tuile bord par bord pour construire un autotiling.

Pour chaque tuile on mesure la proportion de PIERRE sur :
  - le bord haut, bas, gauche, droite
  - le centre (3x3 au milieu)

Cela permet d'associer chaque tuile a un motif de connexion
(ex : pierre en haut+droite, herbe ailleurs = coin).
"""
import json
import os
from PIL import Image

A = r"c:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly\Assets\TileSheet\Sols_Murs"
TILE = 32


def est_pierre(c):
    r, g, b, a = c
    if a < 128:
        return False
    mx, mn = max(r, g, b), min(r, g, b)
    return (mx - mn) < 34 and 55 < mx < 235


def analyse(chemin, noms, prefixe):
    im = Image.open(chemin).convert("RGBA")
    px = im.load()
    COLS = im.width // TILE
    ROWS = im.height // TILE
    res = {}

    for row in range(ROWS):
        for col in range(COLS):
            idx = row * COLS + col
            x0, y0 = col * TILE, row * TILE

            def frac(pts):
                if not pts:
                    return 0.0
                n = sum(1 for (x, y) in pts if est_pierre(px[x, y]))
                return round(100.0 * n / len(pts))

            # bords : 3 pixels d'epaisseur
            haut = [(x0 + i, y0 + d) for i in range(TILE) for d in (0, 1, 2)]
            bas = [(x0 + i, y0 + TILE - 1 - d) for i in range(TILE) for d in (0, 1, 2)]
            gauche = [(x0 + d, y0 + i) for i in range(TILE) for d in (0, 1, 2)]
            droite = [(x0 + TILE - 1 - d, y0 + i) for i in range(TILE) for d in (0, 1, 2)]
            centre = [(x0 + TILE // 2 + dx, y0 + TILE // 2 + dy)
                      for dx in (-6, -3, 0, 3, 6) for dy in (-6, -3, 0, 3, 6)]
            plein = [(x0 + x, y0 + y) for x in range(TILE) for y in range(TILE)]

            res[idx] = {
                "haut": frac(haut), "bas": frac(bas),
                "gauche": frac(gauche), "droite": frac(droite),
                "centre": frac(centre), "total": frac(plein),
            }

    return res


g = analyse(os.path.join(A, "TX Tileset Grass_purple.png"), 64, "herbe")
s = analyse(os.path.join(A, "TX Tileset Stone Ground.png"), 64, "pierre")

print("=== BLOC 32-63 (pierre avec bords) : profil de connexion ===")
print("%4s %6s %6s %6s %6s %6s %6s   motif" % ("idx", "haut", "bas", "gauche", "droite", "centre", "total"))
for i in range(32, 64):
    v = g[i]
    # motif : quels cotes sont ouverts (pierre continue)
    ouverts = ""
    if v["haut"] > 65: ouverts += "H"
    if v["bas"] > 65: ouverts += "B"
    if v["gauche"] > 65: ouverts += "G"
    if v["droite"] > 65: ouverts += "D"
    print("%4d %6d %6d %6d %6d %6d %6d   %s" % (
        i, v["haut"], v["bas"], v["gauche"], v["droite"], v["centre"], v["total"], ouverts or "-"))

print()
print("=== PIERRE (Stone Ground) 0-49 : tuiles pleines ===")
for i in range(50):
    v = s[i]
    if v["total"] > 90:
        print("  %2d : plein (total=%d)" % (i, v["total"]))

# Sauvegarde
with open(r"c:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly\Tools\tiles_profile.json", "w", encoding="utf-8") as f:
    json.dump({"herbe": g, "pierre": s}, f, indent=1)
print()
print("profils ecrits dans tiles_profile.json")
