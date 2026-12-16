#!/usr/bin/env python3
"""
Fabrique les tuiles du RANG INTERIEUR du mur epais, et le poseur qui va avec.

LE PROBLEME QUE CES PIECES RESOLVENT, et c'est geometrique.

Un mur d'une cellule de large, vu du ciel, ne montre qu'une bande de couronnement de
pierre. C'est le cas de la facade EST et de la facade OUEST de l'enceinte, ou la paroi est
vue PAR LA TRANCHE : le joueur y voit une bande plate, sans epaisseur, qui se confond avec
le pave. Les facades nord et sud, elles, montrent la face — parce qu'elles sont vues de
front.

Un vrai jeu 2.5D donne au mur DEUX cellules de large. La cellule exterieure porte le
couronnement, la cellule interieure porte la face. Le mur a alors reellement une epaisseur,
et ses quatre cotes se lisent de la meme facon.

LE CONTRASTE AVEC LA PIECE EXTERIEURE, et il n'est pas du detail.

La piece exterieure est un assemblage de 3 cellules : couronnement en haut, face en bas.
La piece interieure est DIFFERENTE, et elle ne peut pas etre la meme image decalee :

    piece exterieure   32 x 96 px   couronnement + face + arête
    piece interieure   32 x 64 px   face seule, du haut au pied du mur

Si on posait la piece exterieure sur le rang interieur, son couronnement tomberait DANS le
camp — sur une case de sol, a la mauvaise hauteur, et devant le joueur qui longe le mur.
C'est un défaut visible immediatement, et c'est pour cela qu'il faut deux jeux distincts
plutot qu'un seul decale.

LE RENDU ATTENDU, en vue de haut, cote interieur :

    rang interieur   ......    le sol du camp, jusqu'a la face
    rang exterieur   +#######+  couronnement
                      |||||||    face, sur deux cellules
                    +#######+
                      |||||||
    ===== le sol =====  pied du mur

Et sur la facade OUEST, vue d'en haut, on voit la MEME chose qu'a l'est — c'est tout
l'interet de l'epaisseur : le mur n'a plus de face privilegiee.
"""

import argparse
import os
import random

from PIL import Image

ICI = os.path.dirname(os.path.abspath(__file__))

TAILE = 32
HAUTEUR = TAILE * 2          # 64 px : la face seule, deux cellules

RAMPE = [
    (78, 71, 60),
    (104, 96, 82),
    (126, 120, 106),
    (150, 143, 128),
    (172, 166, 150),
]

COEF_FACE_HAUTE = 0.72
COEF_FACE_BASSE = 0.52

NB_VARIANTES = 4
COUPE = 300


def lum(c):
    return 0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2]


def reduire_par_paliers(im, largeur, hauteur, palier=2):
    """
    Reduit par paliers de 2 au plus.

    PIL echantillonne une boite de moyenne. Reduire de 300 px a 64 px en une passe donne une
    boite de 4,7 px, et le reducteur inclut des pixels du bord de la zone — dont certains
    sont hors motif. Le resultat etait une derniere ligne entierement NOIRE, seize pixels
    perdus sans la moindre erreur. Par paliers de 2, chaque boite ne preleve que du
    voisinage immediat.
    """
    while im.size[0] > largeur or im.size[1] > hauteur:
        w = max(largeur, im.size[0] // palier)
        h = max(hauteur, im.size[1] // palier)
        im = im.resize((w, h), Image.BOX)
    return im


def etirer(im, rampe=RAMPE):
    px = im.load()
    largeur, hauteur = im.size

    lums = [lum(px[x, y]) for y in range(hauteur) for x in range(largeur)]
    lo_i, hi_i = min(lums), max(lums)
    lums_r = [lum(c) for c in rampe]
    lo_r, hi_r = min(lums_r), max(lums_r)
    etendue = (hi_i - lo_i) or 1.0

    out = Image.new("RGB", im.size)
    ps = out.load()
    for y in range(hauteur):
        for x in range(largeur):
            v = (lum(px[x, y]) - lo_i) / etendue
            e = lo_r + v * (hi_r - lo_r)
            i = min(range(len(rampe)), key=lambda k: abs(lums_r[k] - e))
            ps[x, y] = rampe[i]
    return out


def miroir_x(im):
    """Replie sur l'axe vertical. Couture horizontale nulle PAR CONSTRUCTION."""
    px = im.load()
    largeur, hauteur = im.size
    out = Image.new("RGB", im.size)
    ps = out.load()
    for y in range(hauteur):
        for x in range(largeur):
            ps[x, y] = px[min(x, largeur - 1 - x), y]
    return out


def lignes_de_lum(im):
    px = im.load()
    return [sum(lum(px[x, y]) for x in range(im.size[0])) / im.size[0] for y in range(im.size[1])]


def choisir_coupe(planche, taille):
    """La zone la plus UNIFORME : ecart-type des lignes le plus faible."""
    N = planche.size[0]
    meilleure = None
    for cy in range(0, N - taille, 16):
        for cx in range(0, N - taille, 16):
            d = planche.crop((cx, cy, cx + taille, cy + taille)).resize((TAILE, TAILE), Image.BOX)
            prof = lignes_de_lum(d)
            moy = sum(prof) / len(prof)
            var = sum((v - moy) ** 2 for v in prof) / len(prof)
            if meilleure is None or var < meilleure[0]:
                meilleure = (var, cx, cy)
    var, cx, cy = meilleure
    print(f"  meilleure coupe : ({cx}, {cy})   uniformite {var:.1f}")
    return cx, cy


def fabriquer(source, sortie):
    if not os.path.isfile(source):
        raise SystemExit(f"Planche introuvable : {source}")
    if not os.path.isdir(sortie):
        os.makedirs(sortie)

    print("=== RANG INTERIEUR DU MUR — LA FACE SEULE ===")
    print()

    planche = Image.open(source).convert("RGB")
    print(f"  planche : {planche.size[0]} px")
    print()

    cx, cy = choisir_coupe(planche, COUPE)
    print()

    face = planche.crop((cx, cy, cx + COUPE, cy + COUPE))
    face = reduire_par_paliers(face, TAILE, HAUTEUR)
    face = etirer(miroir_x(face))

    # LE DEGRADE VA DANS LE SENS OPPOSE, et c'est le second piege de cette piece.
    #
    # Le prompt demandait « dark shadow across the entire top edge fading to mid grey at
    # the bottom » — la face generated porte donc DEJA son propre degrade, sombre en haut.
    # Appliquer par-dessus un degrade sombre-en-bas l'annule : les deux se compensent, et la
    # tuile sortait uniforme. Mesure : 70 en haut, 73 en bas — c'est-a-dire plate.
    #
    # Ce qu'il faut, c'est RENFORCER le degrade deja present dans le sens ou il va, et non
    # en opposer un second. On mesure la luminance haute et basse de l'image traitee, et on
    # applique un coefficient qui accentue l'ecart deja la plutot que de l'annuler.
    px = face.load()
    haut_m = sum(lum(px[x, y]) for y in range(0, TAILE // 2) for x in range(TAILE))
    haut_m /= (TAILE // 2) * TAILE
    bas_m = sum(lum(px[x, y]) for y in range(HAUTEUR - TAILE // 2, HAUTEUR) for x in range(TAILE))
    bas_m /= (TAILE // 2) * TAILE

    # L'ecart qu'on veut : la face au sol est nettement plus sombre que sous l'arête.
    # LE DEGRADE EST DEJA DANS LA PLANCHE — c'est le piege, et il a coute deux essais.
    #
    # Le prompt demandait « dark shadow across the entire top edge fading to mid grey at
    # the bottom », et le modele l'a fait : mesure sur la coupe, 47 de luminance en haut et
    # 83 en bas, soit une pente CROISSANTE de 47 a 141 apres etirement. La face est donc
    # deja exacte.
    #
    # Les deux premieres versions ont applique un degrade PAR-DESSUS : une fois en sens
    # inverse (il annulait celui de la planche, et la tuile sortait plate a 70 puis 73),
    # une fois en l'accentuant (il est parti en zero et la moitie basse est devenue noire).
    #
    # La regle : quand la GENERATION produit deja l'effet voulu, on ne le rejoue pas. On
    # mesure la planche avant d'ajouter quoi que ce soit — et si la pente est deja la bonne,
    # on s'arrete la.
    #
    # On ne garde ici qu'un LEGER assombrissement du haut, qui simule l'ombre portee du
    # couronnement qui surplombe le rang interieur. Deux cellules, pas plus : le mur doit
    # avoir une epaisseur, pas devenir une paroi noire.

    px = face.load()
    for y in range(TAILE):
        t = y / float(TAILE - 1)          # 0 tout en haut, 1 en bas
        poids = 1.0 - 0.14 * (1.0 - t)   # ombre portee, decroissante vers le haut
        for x in range(TAILE):
            r, g, b = px[x, y]
            px[x, y] = (max(0, int(r * poids)),
                        max(0, int(g * poids)),
                        max(0, int(b * poids)))

    alea = random.Random(20482)
    pieces = []

    for i in range(NB_VARIANTES):
        v = face.copy()
        p2 = v.load()
        for y in range(HAUTEUR):
            for x in range(TAILE):
                r, g, b = p2[x, y]
                k = 1.0 + 0.05 * alea.uniform(-1.0, 1.0)
                p2[x, y] = (min(255, int(r * k)), min(255, int(g * k)), min(255, int(b * k)))

        # Le MIROIR referme la tuile, et plus rien ne passe apres lui.
        v = miroir_x(v)

        # LE RANG INTERIEUR DOIT ETRE TRANSPARENT AU-DESSUS DE SA FACE.
        #
        # Il occupe deux cellules, et sa face separee les remplit — mais au-dela de la
        # face, ce n'est pas du mur : c'est ce que montre le rang EXTERIEUR, avec son
        # couronnement. Sans transparence, la tuile deposerait sa pierre sur le vide.
        #
        # Et surtout : une image RGB n'a AUCUN canal alpha. Importee avec
        # `alphaIsTransparency`, Unity n'y trouve rien et fabrique un liseré noir — de
        # grands rectangles noirsposes sur la face, tres visibles. Le passage en RGBA est
        # donc obligatoire, pas cosmetique.
        v = v.convert("RGBA")

        chemin = os.path.join(sortie, f"mur3d_int_{i}.png")
        v.save(chemin)
        pieces.append(v)

    planche_f = Image.new("RGB", (TAILE * len(pieces), HAUTEUR), (0, 0, 0))
    for i, p in enumerate(pieces):
        planche_f.paste(p, (i * TAILE, 0), p if p.mode == "RGBA" else None)
    chemin = os.path.join(sortie, "mur3d_int_planche.png")
    planche_f.save(chemin)

    # --- le controle de volume ---------------------------------------------
    px = pieces[0].load()

    def moyenne(y0, y1):
        t = 0.0
        n = 0
        for y in range(y0, y1):
            for x in range(TAILE):
                t += lum(px[x, y])
                n += 1
        return t / n

    haut = moyenne(0, TAILE // 2)
    bas = moyenne(HAUTEUR - TAILE // 2, HAUTEUR)

    print(f"  planche : {chemin}  ({planche_f.size[0]} x {planche_f.size[1]})")
    print()
    print("  === PROFIL, de haut en bas ===")
    print(f"    face haute  : {haut:3.0f}   <- sous l'arête du couronnement")
    print(f"    face au sol : {bas:3.0f}   <- au contact du pave")
    print()
    if haut < bas:
        print("  L'haut est plus SOMBRE que le bas : c'est l'ombre du")
        print("  couronnement, qui surplombe ce rang. Le mur a une epaisseur.")
    else:
        print("  !!! L'haut n'est pas plus sombre que le bas. L'ombre du")
        print("      couronnement ne se lit pas, et le rang paraitra plat.")
    return chemin


if __name__ == "__main__":
    p = argparse.ArgumentParser(description="Fabrique le rang interieur du mur epais.")
    p.add_argument("--source", default=os.path.join(ICI, "prepares", "mur3d",
                                                   "mur3d_interieur_brut.png"))
    p.add_argument("--sortie", default=os.path.join(ICI, "prepares", "mur3d"))
    a = p.parse_args()
    fabriquer(a.source, a.sortie)
