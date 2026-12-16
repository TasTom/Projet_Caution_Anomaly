"""Mesure la COHERENCE chromatique de la scene : sol, foret, personnages, portraits.

Pourquoi un outil plutot qu'un avis a l'oeil : la coherence de couleur ne se discute pas,
elle se compte. Deux assets peuvent paraitre « pareils » a l'ecran et n'avoir aucune couleur
commune, ou l'inverse.

Ce que chaque mesure doit etre LUE comme :
  - TEINTE dominante  la couleur qui DEFINIT l'asset. C'est le MODE des teintes, pas leur
                       moyenne : la moyenne d'un bleu et d'un rouge donne un violet qui
                       n'existe dans aucune des deux images.
  - SATURATION        un asset tres sature et un autre tres desature se lisent comme deux
                       jeux differents, meme a dominante egale.
  - LUMINOSITE        un personnage sombre sur un sol sombre disparait, meme si les deux
                       ont « la meme couleur ».

La comparaison la plus utile n'est pas la moyenne contre la moyenne : c'est l'ECART entre
chaque famille et le JOUEUR, qui est le sprite de reference du jeu.
"""

import glob
import os
from collections import Counter

from PIL import Image


def pixels_significatifs(chemin):
    """Les pixels dessines : on ignore le fond et les bords a alpha partiel."""
    im = Image.open(chemin).convert("RGBA")
    px = im.load()
    L, H = im.size
    out = []
    for y in range(H):
        for x in range(L):
            r, v, b, a = px[x, y]
            if a > 200:
                out.append((r, v, b))
    return out


def vers_hsl(c):
    r, g, b = [v / 255.0 for v in c]
    maxi, mini = max(r, g, b), min(r, g, b)
    l = (maxi + mini) / 2.0

    if maxi == mini:
        return 0.0, 0.0, l

    d = maxi - mini
    s = d / (2 - maxi - mini) if l > 0.5 else d / (maxi + mini)

    if maxi == r:
        h = ((g - b) / d) % 6
    elif maxi == g:
        h = (b - r) / d + 2
    else:
        h = (r - g) / d + 4

    return h * 60, s, l


def profil(chemin, etiquette):
    px = pixels_significatifs(chemin)
    if not px:
        print("  %-28s AUCUN PIXEL OPAQUE" % etiquette)
        return None

    hsl = [vers_hsl(c) for c in px]

    # Le MODE des teintes, par bins de 15 degres. C'est ce qui distingue « une image
    # violette » d'« une image qui contient du violet et du bleu » : le mode dit lequel
    # des deux domine reellement.
    bins = Counter(int(h / 15) * 15 for h, s, l in hsl if s > 0.15)
    teinte = bins.most_common(1)[0][0] if bins else 0

    sat = sum(s for _, s, _ in hsl) / len(hsl)
    lum = sum(l for _, _, l in hsl) / len(hsl)

    print("  %-28s dominante %3d deg   saturation %3d %%   luminosite %3d %%"
          % (etiquette, teinte, round(sat * 100), round(lum * 100)))

    return {"teinte": teinte, "sat": sat, "lum": lum, "fichier": chemin}


def ecart(a, b):
    """Ecart entre deux profils, en trois composantes lisibles."""
    dt = abs(a["teinte"] - b["teinte"])
    if dt > 180:
        dt = 360 - dt
    return (round(dt), round(abs(a["sat"] - b["sat"]) * 100),
            round(abs(a["lum"] - b["lum"]) * 100))


def main():
    print("=== PROFILS CHROMATIQUES ===")
    print("(la dominante est le MODE des teintes, pas la moyenne)\n")

    resultats = {}

    print("--- LES SPRITES DE PERSONNAGE (32x32) ---")
    for f in sorted(glob.glob("Assets/Characters/NPC/Sprites/*.png")):
        nom = os.path.basename(f)[:-4]
        p = profil(f, nom)
        if p:
            resultats[nom] = p

    print("\n--- LES PORTRAITS (128x128) ---")
    for f in sorted(glob.glob("Assets/Characters/Portraits/*.png")):
        nom = "portrait_" + os.path.basename(f)[:-4]
        p = profil(f, nom)
        if p:
            resultats[nom] = p

    print("\n--- LE JOUEUR (le sprite de reference du jeu) ---")
    joueur = profil("Assets/Characters/Hero/Perso_base/perso_pilot_idle.png", "joueur")
    if joueur:
        resultats["joueur"] = joueur

    print("\n--- LES PLANCHES DU PACK (la source de la scene) ---")
    for motif in ("TX Tileset Grass", "TX Plant", "TX Tree", "TX Ground"):
        trouve = None
        for f in glob.glob("Assets/**/%s*.png" % motif, recursive=True):
            if os.path.getsize(f) > 2000:
                trouve = f
                break
        if trouve:
            p = profil(trouve, motif)
            if p:
                resultats[motif] = p

    print("\n=== ECARTS AVEC LE JOUEUR ===")
    print("  (teinte en degres, saturation et luminosite en %)")
    print("  au-dela de 60 deg de teinte, ou 25 % de saturation, l'ecart se voit.\n")

    for nom, p in sorted(resultats.items()):
        if nom == "joueur":
            continue
        t, s, l = ecart(p, joueur)
        ligne = "  %-28s teinte %3d   saturation %3d   luminosite %3d" % (nom, t, s, l)

        if t > 60:
            ligne += "   <- DIVERGENCE DE TEINTE"
        elif s > 25:
            ligne += "   <- DIVERGENCE DE SATURATION"
        elif l > 25:
            ligne += "   <- DIVERGENCE DE LUMINOSITE"

        print(ligne)


if __name__ == '__main__':
    main()
