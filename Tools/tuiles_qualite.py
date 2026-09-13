"""Classe les tuiles selon deux criteres mesurables :

1. EFFACEMENT DU LISERE -- une tuile de base ne doit pas avoir de contour sombre,
   sinon la repeter dessine une grille. On compare la luminance du bord a celle
   du centre.

2. CONTINUITE DE COUTURE -- quand on repete la tuile, le bord droit touche le bord
   gauche. Si leurs luminances diffèrent, on voit une couture. Idem haut/bas.
   Pour une tuile sans couture, la moyenne des colonnes 0 et 31 doit etre proche,
   et surtout la VARIATION le long de ces colonnes doit etre faible.

On ecrit tuiles_qualite.json avec le classement.
"""
import json
import os
from statistics import mean

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
RACINE = r"C:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly"
ATLAS = {
    "grass": os.path.join(RACINE, "Assets", "Assets Market", "Pixel Art Top Down - Basic",
                          "Texture", "TX Tileset Grass.png"),
    "stone": os.path.join(RACINE, "Assets", "Assets Market", "Pixel Art Top Down - Basic",
                          "Texture", "TX Tileset Stone Ground.png"),
}

TUILE = json.load(open(os.path.join(HERE, "tuiles.json"), encoding="utf-8"))
_cache = {}


def extrait(d):
    if d["atlas"] not in _cache:
        _cache[d["atlas"]] = Image.open(ATLAS[d["atlas"]]).convert("RGBA")
    src = _cache[d["atlas"]]
    r = d["rect"]
    y_haut = src.height - r[1] - r[3]
    return src.crop((r[0], y_haut, r[0] + r[2], y_haut + r[3]))


def lum(p):
    return 0.299 * p[0] + 0.587 * p[1] + 0.114 * p[2]


def analyse(pet):
    w, h = pet.size
    px = pet.load()

    # --- lisere : bande de 1 px sur le pourtour contre le centre 12x12 ---
    bord = []
    for x in range(w):
        bord.append(lum(px[x, 0]))
        bord.append(lum(px[x, h - 1]))
    for y in range(h):
        bord.append(lum(px[0, y]))
        bord.append(lum(px[w - 1, y]))

    centre = []
    for y in range(h // 2 - 6, h // 2 + 6):
        for x in range(w // 2 - 6, w // 2 + 6):
            centre.append(lum(px[x, y]))

    mb, mc = mean(bord), mean(centre)
    # 1.0 = bord aussi clair que le centre (pas de lisere)
    rapport_lisere = mb / mc if mc > 1 else 1.0

    # --- couture : ecart entre colonne 0 et colonne w-1, ligne 0 et ligne h-1 ---
    cg = [lum(px[0, y]) for y in range(h)]
    cd = [lum(px[w - 1, y]) for y in range(h)]
    rh = [lum(px[x, 0]) for x in range(w)]
    rb = [lum(px[x, h - 1]) for x in range(w)]
    couture = (mean([abs(a - b) for a, b in zip(cg, cd)])
               + mean([abs(a - b) for a, b in zip(rh, rb)])) / 2.0

    # --- ecart-type de la luminance : une tuile tres uniforme se voit moins ---
    toutes = [lum(px[x, y]) for y in range(h) for x in range(w)]
    m = mean(toutes)
    ecart = (sum((v - m) ** 2 for v in toutes) / len(toutes)) ** 0.5

    return {
        "rapport_lisere": round(rapport_lisere, 3),
        "couture": round(couture, 2),
        "ecart_type": round(ecart, 2),
        "luminance": round(m, 1),
    }


resultats = {}
for nom, d in TUILE.items():
    c = d["profil"]["centre"]
    # On analyse les tuiles PLEINES : soit pleines de pierre, soit pleines d'herbe.
    if not (c > 0.90 or c < 0.10):
        continue
    resultats[nom] = analyse(extrait(d))

for atlas in ("stone", "grass"):
    sous = {n: v for n, v in resultats.items() if TUILE[n]["atlas"] == atlas}
    if not sous:
        continue
    # On separe pierre et herbe a l'interieur de chaque atlas : une tuile d'herbe
    # est sombre (luminance < 120), une tuile de pierre est claire.
    for genre, seuil in (("pierre", 120.0), ("herbe", 120.0)):
        if genre == "pierre":
            sous2 = {n: v for n, v in sous.items() if v["luminance"] >= seuil}
        else:
            sous2 = {n: v for n, v in sous.items() if v["luminance"] < seuil}
        if not sous2:
            continue
        print()
        print("=== %s / %s : %d tuiles, classees par lisere croissant ===" % (atlas.upper(), genre, len(sous2)))
        print("%-30s %8s %8s %8s %8s" % ("tuile", "lisere", "couture", "ecart", "lumin."))
        for n in sorted(sous2, key=lambda k: sous2[k]["rapport_lisere"]):
            v = sous2[n]
            print("%-30s %8.3f %8.2f %8.2f %8.1f" % (n, v["rapport_lisere"], v["couture"], v["ecart_type"], v["luminance"]))

with open(os.path.join(HERE, "tuiles_qualite.json"), "w", encoding="utf-8") as f:
    json.dump(resultats, f, indent=1)

print()
print("-> tuiles_qualite.json")
