"""Mesure les VRAIES tuiles du pack depuis les atlas PNG.

Pourquoi ce detour : les noms d'assets mentent (l'herbe utilise un espace dans son
nom de fichier, la pierre un underscore), et un nom ne dit rien de ce que contient
la tuile. Les indices de bord doivent donc etre MESURES, pas supposes.

On lit :
  - les .meta des atlas  -> rect de chaque sprite + son internalID
  - les .asset des tuiles -> m_Sprite.fileID -> rect

Puis on mesure la composition de chaque bord (herbe ou pierre) en lisant les pixels
reels, et on ecrit tuiles.json.

Sortie : tuiles.json  +  tuiles_planche.png (planche de controle visuel)
"""
import json
import os
import re

from PIL import Image

RACINE = r"C:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly"
PACK = os.path.join(RACINE, "Assets", "Assets Market", "Pixel Art Top Down - Basic")
TEX = os.path.join(PACK, "Texture")
PAL = os.path.join(PACK, "Tile Palette")
HERE = os.path.dirname(os.path.abspath(__file__))

ATLAS = {
    "grass": os.path.join(TEX, "TX Tileset Grass.png"),
    "stone": os.path.join(TEX, "TX Tileset Stone Ground.png"),
}


# ---------------------------------------------------------------- meta
from PIL import ImageDraw


def lit_sprites(chemin_png):
    """Renvoie {internalID: (nom, (x, y, w, h))} depuis le .meta de l'atlas.

    Le bloc d'un sprite ressemble a :
        - serializedVersion: 2
          name: TX Tileset Grass 0
          rect:
            serializedVersion: 2
            x: 0
            y: 0
            width: 32
            height: 32
          ...
          internalID: 21300000
    """
    with open(chemin_png + ".meta", encoding="utf-8") as f:
        lignes = f.read().splitlines()

    sprites = {}
    i = 0
    while i < len(lignes):
        l = lignes[i]
        if l.strip().startswith("name:"):
            nom = l.split("name:", 1)[1].strip()
            # cherche le bloc rect et l'internalID dans les 20 lignes suivantes
            x = y = w = h = None
            sid = None
            for j in range(i + 1, min(len(lignes), i + 26)):
                s = lignes[j].strip()
                if s.startswith("x:"):
                    x = int(s.split(":", 1)[1])
                elif s.startswith("y:"):
                    y = int(s.split(":", 1)[1])
                elif s.startswith("width:"):
                    w = int(s.split(":", 1)[1])
                elif s.startswith("height:"):
                    h = int(s.split(":", 1)[1])
                elif s.startswith("internalID:"):
                    sid = int(s.split(":", 1)[1])
                    break
            if None not in (x, y, w, h, sid):
                sprites[sid] = (nom, (x, y, w, h))
        i += 1
    return sprites


# ---------------------------------------------------------------- tuiles
def lit_tuiles(dossier, atlas_guid):
    """Renvoie [(nom de tuile, internalID du sprite)] pour un dossier de tuiles."""
    out = []
    for f in sorted(os.listdir(dossier)):
        if not f.endswith(".asset"):
            continue
        with open(os.path.join(dossier, f), encoding="utf-8") as fh:
            txt = fh.read()
        m_nom = re.search(r"m_Name:\s*(.+?)\s*$", txt, re.M)
        m = re.search(r"m_Sprite:\s*\{fileID:\s*(-?\d+),\s*guid:\s*([0-9a-f]+)", txt)
        if not (m_nom and m):
            continue
        if m.group(2) != atlas_guid:
            continue
        out.append((m_nom.group(1), int(m.group(1))))
    return out


def guid_de(chemin):
    with open(chemin + ".meta", encoding="utf-8") as f:
        m = re.search(r"guid:\s*([0-9a-f]+)", f.read())
    return m.group(1) if m else None


# ---------------------------------------------------------------- analyse
HERBE = (96, 152, 78)   # reference approximative, sert seulement au rapport


def classe_pixel(p):
    """Un pixel est 'pierre' s'il est gris/desature, 'herbe' s'il est vert."""
    r, g, b, a = p[0], p[1], p[2], p[3] if len(p) > 3 else 255
    if a < 40:
        return "vide"
    if g > r + 14 and g > b + 10:
        return "herbe"
    if abs(r - g) < 26 and abs(g - b) < 26:
        return "pierre"
    return "autre"


def profil(pet, taille):
    """Mesure les 4 bords d'une tuile : proportion de pierre sur chaque bord."""
    w, h = pet.size
    res = {}
    bords = {
        "haut": [(x, h - 1) for x in range(w)],
        "bas": [(x, 0) for x in range(w)],
        "gauche": [(0, y) for y in range(h)],
        "droite": [(w - 1, y) for y in range(h)],
    }
    for nom, pts in bords.items():
        n_pierre = 0
        for (x, y) in pts:
            if classe_pixel(pet.getpixel((x, y))) == "pierre":
                n_pierre += 1
        res[nom] = round(n_pierre / float(len(pts)), 3)

    # Les 4 coins, sur une fenetre de 8x8
    for nom, (cx, cy) in {
            "hg": (0, h - 1), "hd": (w - 8, h - 1), "bg": (0, 0), "bd": (w - 8, 0)}.items():
        n_p = 0
        tot = 0
        for y in range(cy, min(h, cy + 8)):
            for x in range(cx, min(w, cx + 8)):
                tot += 1
                if classe_pixel(pet.getpixel((x, y))) == "pierre":
                    n_p += 1
        res["coin_" + nom] = round(n_p / float(max(1, tot)), 2)

    # Le centre : determine si la tuile est pleine pierre ou pleine herbe
    n_p = 0
    tot = 0
    for y in range(h // 2 - 6, h // 2 + 6):
        for x in range(w // 2 - 6, w // 2 + 6):
            tot += 1
            if classe_pixel(pet.getpixel((x, y))) == "pierre":
                n_p += 1
    res["centre"] = round(n_p / float(max(1, tot)), 3)
    return res


def main():
    tuiles = {}
    planche_colonnes = 16
    planche = None
    legende = []

    for cle, chemin in ATLAS.items():
        if not os.path.exists(chemin):
            print("atlas absent :", chemin)
            continue
        guid = guid_de(chemin)
        sprites = lit_sprites(chemin)
        print("%s : guid %s, %d sprites, atlas %s" % (cle, guid, len(sprites), Image.open(chemin).size))

        dossier = os.path.join(PAL, "TP Grass" if cle == "grass" else "TP Stone Ground")
        liste = lit_tuiles(dossier, guid)
        print("   %d tuiles reference cet atlas" % len(liste))

        img = Image.open(chemin).convert("RGBA")
        for nom, sid in liste:
            if sid not in sprites:
                continue
            snom, rect = sprites[sid]
            pet = img.crop((rect[0], rect[1], rect[0] + rect[2], rect[1] + rect[3]))
            tuiles[nom] = {
                "atlas": cle,
                "chemin": os.path.relpath(os.path.join(dossier, nom + ".asset"), RACINE).replace("\\", "/"),
                "sprite": snom,
                "rect": rect,
                "profil": profil(pet, rect[2]),
            }

    print()
    print("tuiles mesurees : %d" % len(tuiles))

    # --- Planche de controle : une vignette par tuile, avec son numero ---
    tous = sorted(tuiles.keys())
    T = 48
    cols = 12
    lignes = (len(tous) + cols - 1) // cols
    planche = Image.new("RGBA", (max(1, cols * T), max(1, lignes * T)), (18, 18, 18, 255))
    dessin = ImageDraw.Draw(planche)
    cache = {}
    for i, nom in enumerate(tous):
        d = tuiles[nom]
        chemin_atlas = ATLAS[d["atlas"]]
        if chemin_atlas not in cache:
            cache[chemin_atlas] = Image.open(chemin_atlas).convert("RGBA")
        src = cache[chemin_atlas]
        r = d["rect"]
        # les rects des atlas partent du BAS : on convertit
        y_haut = src.height - r[1] - r[3]
        pet = src.crop((r[0], y_haut, r[0] + r[2], y_haut + r[3]))
        pet = pet.resize((T - 10, T - 18), Image.NEAREST)
        cx, cy = (i % cols) * T, (i // cols) * T
        planche.paste(pet, (cx + 5, cy + 3), pet)
        dessin.text((cx + 3, cy + T - 14), str(i), fill=(255, 220, 90))
        legende.append((i, nom))

    planche.save(os.path.join(HERE, "tuiles_planche.png"))
    with open(os.path.join(HERE, "tuiles_planche.csv"), "w", encoding="utf-8") as f:
        for i, nom in legende:
            f.write("%d;%s\n" % (i, nom))

    with open(os.path.join(HERE, "tuiles.json"), "w", encoding="utf-8") as f:
        json.dump(tuiles, f, indent=1, ensure_ascii=False)

    print("-> tuiles.json, tuiles_planche.png (%d vignettes)" % len(tous))

    # --- Resume : quelles tuiles sont utilisables comme base et comme bord ---
    print()
    print("=== tuiles pleines (centre = pierre) ===")
    for nom in tous:
        p = tuiles[nom]["profil"]
        if p["centre"] > 0.9 and max(p["haut"], p["bas"], p["gauche"], p["droite"]) < 0.05:
            if p["coin_hg"] > 0.9 and p["coin_hd"] > 0.9 and p["coin_bg"] > 0.9 and p["coin_bd"] > 0.9:
                print("   %-30s  PLEINE (aucun bord d'herbe)" % nom)

    print()
    print("=== tuiles avec de l'herbe sur UN bord ===")
    for nom in tous:
        p = tuiles[nom]["profil"]
        bords_herbe = []
        for b in ("haut", "bas", "gauche", "droite"):
            if p[b] < 0.15:
                bords_herbe.append(b.upper())
        if len(bords_herbe) == 1 and p["centre"] > 0.85:
            print("   %-30s  herbe en %s" % (nom, bords_herbe[0]))

    print()
    print("=== tuiles pleines d'herbe ===")
    n = 0
    for nom in tous:
        p = tuiles[nom]["profil"]
        if p["centre"] < 0.05 and max(p["haut"], p["bas"], p["gauche"], p["droite"]) < 0.1:
            print("   " + nom)
            n += 1
            if n > 12:
                break


main()
