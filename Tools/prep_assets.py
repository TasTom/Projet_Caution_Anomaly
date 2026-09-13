"""Prepare les assets generes : detourage du fond gris + reduction propre.

Le LoRA produit sur fond gris uniforme. On le rend transparent, on reduit a une
taille de sprite utilisable, et on quantifie les couleurs pour rester en pixel art.
"""
import os
from collections import Counter
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "gen")
DST = r"C:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly\Assets\Image_Art\Anomaly"

# Taille finale du sprite (doit rester un multiple de la grille de pixels)
CIBLE = 128

os.makedirs(DST, exist_ok=True)


def fond_gris(px, tol=26):
    """Le fond genere est un gris chaud uniforme autour de (200,195,190)."""
    r, g, b = px[0], px[1], px[2]
    mx, mn = max(r, g, b), min(r, g, b)
    return (mx - mn) < tol and 150 < mx < 235


def traite(nom_fichier, sortie):
    p = os.path.join(SRC, nom_fichier)
    if not os.path.exists(p):
        print("ABSENT :", p)
        return

    im = Image.open(p).convert("RGBA")
    W, H = im.size

    # --- 1) Detection du sujet : tout ce qui n'est pas le fond ---
    px = im.load()

    # Le fond est pris dans les coins
    coins = [px[2, 2], px[W - 3, 2], px[2, H - 3], px[W - 3, H - 3]]
    fr = sum(c[0] for c in coins) // 4
    fg = sum(c[1] for c in coins) // 4
    fb = sum(c[2] for c in coins) // 4
    print("%s : fond (%d,%d,%d)" % (nom_fichier, fr, fg, fb))

    def est_fond(c):
        return abs(c[0] - fr) < 24 and abs(c[1] - fg) < 24 and abs(c[2] - fb) < 24

    # --- 2) Bounding box du sujet ---
    minx, miny, maxx, maxy = W, H, 0, 0
    for y in range(H):
        for x in range(W):
            if not est_fond(px[x, y]):
                if x < minx: minx = x
                if x > maxx: maxx = x
                if y < miny: miny = y
                if y > maxy: maxy = y

    if maxx <= minx or maxy <= miny:
        print("  aucun sujet detecte")
        return

    # marge de 2 px
    minx = max(0, minx - 2); miny = max(0, miny - 2)
    maxx = min(W - 1, maxx + 2); maxy = min(H - 1, maxy + 2)
    print("  sujet : %dx%d" % (maxx - minx + 1, maxy - miny + 1))

    sujet = im.crop((minx, miny, maxx + 1, maxy + 1))

    # --- 3) Reduction a la taille cible (NEAREST pour garder le pixel art) ---
    # On garde le ratio, le plus grand cote fait CIBLE.
    sw, sh = sujet.size
    if sw >= sh:
        nw = CIBLE
        nh = max(1, int(round(sh * CIBLE / float(sw))))
    else:
        nh = CIBLE
        nw = max(1, int(round(sw * CIBLE / float(sh))))
    petit = sujet.resize((nw, nh), Image.NEAREST)

    # --- 4) Fond transparent ---
    p2 = petit.load()
    for y in range(nh):
        for x in range(nw):
            c = p2[x, y]
            if est_fond(c):
                p2[x, y] = (0, 0, 0, 0)

    # --- 5) Quantification : ramener a une palette limitee (esprit pixel art) ---
    opaques = [p2[x, y] for y in range(nh) for x in range(nw) if p2[x, y][3] > 128]
    if opaques:
        couleur = Counter((c[0] // 16 * 16, c[1] // 16 * 16, c[2] // 16 * 16) for c in opaques)
        print("  couleurs distinctes apres reduction : %d" % len(couleur))

    f = os.path.join(DST, sortie)
    petit.save(f)
    print("  -> %s  (%dx%d)" % (f, nw, nh))


traite("anomaly_core.png", "Anomaly_Core.png")
traite("anomaly_monolith.png", "Anomaly_Monolith.png")
print()
print("dossier :", DST)
