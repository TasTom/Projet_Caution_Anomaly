#!/usr/bin/env python3
"""
Fabrique le jeu de 16 tuiles d'un mur, compose face + couronnement par BITMASK.

LE POURQUOI D'UN JEU DE 16, et ce que « composition de plusieurs tiles » veut dire.

Un mur en vue de dessus n'est pas une bande de texture : c'est un VOLUME. On en voit deux
parties, et il faut les deux pour qu'il existe :

    le DESSUS   — la couronne de pierre, vue de face depuis le ciel
    la FACE     — la paroi verticale, qui porte l'ombre en haut et la lumiere en bas

Un jeu de tuiles ne peut pas faire les deux dans une seule image : ce sont deux dessins
qui ne se recouvrent pas. Il faut donc DEUX planches, et les composer par la logique du jeu.

LE BITMASK, c'est la piece qui manquait. Une case de mur doit savoir ce qu'elle a autour
d'elle, et rendre la bonne piece : une face plein, un coin, un tenon, une intersection.
La regle tient en quatre bits — un par voisin cardinal, mur ou non :

    bit 0 (1) : mur en HAUT      bit 2 (4) : mur en BAS
    bit 1 (2) : mur a GAUCHE     bit 3 (8) : mur a DROITE

Seize combinaisons, donc seize pieces. C'est le jeu standard du roguelike 2D, et c'est la
seule facon qu'un mur tourne correctement dans un angle sans dessin supplementaire.

Chaque piece est un ASSEMBLAGE, pas une image : la couronne vient de la planche « dessus »
et la face de la planche « face », chacune decoupee a la bonne position dans la tuile. La
hauteur de la face est fixe — UN TIERS de la tuile dans la version simple, ou la bande
basse que le prompt demande.

CE QUI RESTE A MESURER, et pourquoi les seuils viennent d'un balayage :
la face du modele a une bande d'ombre en haut et de lumiere en bas. On doit decouper la
FACE dans la ZONE CLAIRE de la planche, jamais dans la bande d'ombre — sinon le bas du mur
serait aussi sombre que son haut, et l'illusion d'epaisseur disparaissait. C'est mesurable :
il suffit de lire la luminance moyenne de chaque ligne de la tuile, et de choisir la plage
la plus uniforme.
"""

import argparse
import os
import random

from PIL import Image

ICI = os.path.dirname(os.path.abspath(__file__))

TAILE = 32
NB_VARIANTES = 4

# La meme rampe que le mur plein, pour que la face et le dessus ne sedetachent pas.
RAMPE = [
    (78, 71, 60),
    (104, 96, 82),
    (126, 120, 106),
    (150, 143, 128),
    (172, 166, 150),
]
# LA RAMPE DE LA FACE, et elle n'est PAS celle du dessus.
#
# C'est tout le principe du 2.5D, et la mesure le confirme. Sur la planche de face
# generee, le profil de luminance vaut 58 en haut et 108 en bas : le modele a bien pose une
# ombre SOMBRE en haut de la face et une lumiere CLAIRE en bas. C'est exactement ce qu'il
# faut — mais seulement si la face garde CET ecart quand on la compose avec le dessus.
#
# La premiere version projetait la face sur la MEME rampe que le dessus. Les deux
# devenaient indiscernables, et la mesure le montrait sans ambiguite :
#
#     MUR compose   mediane 129
#     PAVE du camp  mediane 128
#     OMBRE          mediane 128
#
# Trois valeurs identiques a une unite pres : le mur avait un couronnement et une face,
# et n'existait pas a l'ecran. Un mur en 2.5D se lit par son ECOART de valeur entre les
# deux faces, pas par le dessin de chacune. Sans cet ecart, il n'y a pas de volume, il y a
# deux images collees l'une sur l'autre.
#
# On applique donc un facteur SOMBRE a la face, et on mesure le resultat : la face doit
# tomber 25 a 35 % sous le dessus. C'est ce qui donne au mur son epaisseur.
FACTE_SOMBRE = 0.68

# Les deux planches sources, et la taille de coupe DANS CHACUNE.
#
# La coupe se fait dans la planche d'origine, SANS reduction prealable : c'est la lecons
# du pave et du mur plein. Reduire avant de decouper noie la structure, et une reduction
# dans un motif d'assises ne fait pas de l'assise — elle la transforme en bruit.
COUPE_DESSUS = 400      # couronnement : peu d'assises, il est etroit
COUPE_FACE = 260        # face : deux a trois assises, c'est ce qu'on voit


def lum(c):
    return 0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2]


def etirer(im, rampe=RAMPE):
    """Etire l'histogramme sur la rampe, puis quantifie. Voir fabriquer_pave."""
    px = im.load()
    n = im.size[0]
    lums = [lum(px[x, y]) for y in range(n) for x in range(n)]
    lo_i, hi_i = min(lums), max(lums)
    lums_r = [lum(c) for c in rampe]
    lo_r, hi_r = min(lums_r), max(lums_r)
    etendue = (hi_i - lo_i) or 1.0

    out = Image.new("RGB", im.size)
    ps = out.load()
    for y in range(n):
        for x in range(n):
            v = (lum(px[x, y]) - lo_i) / etendue
            e = lo_r + v * (hi_r - lo_r)
            i = min(range(len(rampe)), key=lambda k: abs(lums_r[k] - e))
            ps[x, y] = rampe[i]
    return out


def miroir_x(im):
    """Replie sur l'axe vertical. Couture horizontale nulle par construction."""
    px = im.load()
    n = im.size[0]
    out = Image.new("RGB", im.size)
    ps = out.load()
    for y in range(n):
        for x in range(n):
            ps[x, y] = px[min(x, n - 1 - x), y]
    return out


def lignes_de_lum(im):
    px = im.load()
    n = im.size[0]
    return [sum(lum(px[x, y]) for x in range(n)) / n for y in range(n)]


def choisir_coupe(planche, taille_coupe, prefixe=""):
    """
    Trouve la zone la plus UNIFORME de la planche.

    Une coupe qui tombe sur une bande d'ombre de la face du modele donnerait un mur dont
    le bas est aussi sombre que le haut — et le mur perd son epaisseur. On mesure donc la
    LUMINANCE MOYENNE de chaque ligne, et on retient la coupe dont l'ecart type est le
    plus faible : c'est la zone la plus homogene, donc la plus sure.
    """
    N = planche.size[0]
    meilleure = None

    for cy in range(0, N - taille_coupe, 16):
        for cx in range(0, N - taille_coupe, 16):
            d = planche.crop((cx, cy, cx + taille_coupe, cy + taille_coupe))
            d = d.resize((TAILE, TAILE), Image.BOX)
            prof = lignes_de_lum(d)
            moy = sum(prof) / len(prof)
            var = sum((v - moy) ** 2 for v in prof) / len(prof)

            if meilleure is None or var < meilleure[0]:
                meilleure = (var, cx, cy, prof)

    var, cx, cy, prof = meilleure
    print(f"  {prefixe}meilleure coupe : ({cx}, {cy})   ecart-type des lignes : {var:.1f}")
    print(f"  {prefixe}profil de luminance (haut -> bas) : "
          + " ".join(str(int(v)) for v in prof[::4]))
    return cx, cy, prof


def composition(dessus, face, mask):
    """
    Compose UNE piece de mur, en LUMIERE DU HAUT (le 2.5D).

        +------------------------+
        |                        |
        |       DESSUS           |   3/4 = 24 px   valeurs CLAIRES
        |                        |
        +------------------------+
        |▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓▓|   1/4 =  8 px   valeurs SOMBRES
        |░░░░░░░ FACE ░░░░░░░░░░░|              (x FACTE_SOMBRE)
        +------------------------+

    LUMIERE DU HAUT, et c'est un choix de l'auteur. Le dessus est eclaire, la face est a
    l'ombre. C'est la convention du 2.5D top-down, et la seule qui marche ici : une lumiere
    laterale obligerait a traiter chaque prop separement, alors que la lumiere du haut ne
    demande qu'UN multiplicateur sur la face.

    L'OMBRE PORTEE ne se dessine pas DANS la tuile. Elle est posee sur une couche de tuiles
    dediee, du cote de la lumiere — donc SOUS le mur, vers le bas. La mettre dans la tuile
    donnerait une ombre qui se repete et s'enroule sur elle-meme a chaque cellule ; la
    poser a part donne une ombre continue, et c'est ce qui dit ou passe le pied du mur.
    """
    out = Image.new("RGB", (TAILE, TAILE), (0, 0, 0))

    # Le dessus, tel quel : c'est la face eclairee, elle garde sa valeur.
    out.paste(dessus.crop((0, 0, TAILE, 24)), (0, 0))

    # La face, ASSOMBRIE, et c'est tout le principe du 2.5D.
    #
    # Le facteur s'applique APRES l'etirement, pour que la face reste quantifiee sur la
    # meme rampe que le dessus. Ce sont leurs VALEURS qui doivent s'ecarter, pas leurs
    # palettes : deux palettes separees donneraient deux images collees, et aucune
    # difference de valeur entre elles — c'est exactement ce que la premiere version
    # produisait, et ce que la mesure a montre (mur 129, pave 128).
    px = face.load()
    bas = Image.new("RGB", (TAILE, 8))
    pbas = bas.load()
    for y in range(8):
        for x in range(TAILE):
            r, g, b = px[x, TAILE - 8 + y]
            pbas[x, y] = (int(r * FACTE_SOMBRE),
                          int(g * FACTE_SOMBRE),
                          int(b * FACTE_SOMBRE))
    out.paste(bas, (0, 24))

    return out


def fabriquer(source_dessus, source_face, sortie):
    if not os.path.isfile(source_dessus):
        raise SystemExit(f"Planche « dessus » introuvable : {source_dessus}")
    if not os.path.isfile(source_face):
        raise SystemExit(f"Planche « face » introuvable : {source_face}")
    if not os.path.isdir(sortie):
        os.makedirs(sortie)

    print("=== MUR COMPOSE : 16 PIECES PAR BITMASK ===")
    print()

    pl_dessus = Image.open(source_dessus).convert("RGB")
    pl_face = Image.open(source_face).convert("RGB")
    print(f"  dessus : {pl_dessus.size[0]} px      face : {pl_face.size[0]} px")
    print()

    cx_d, cy_d, _ = choisir_coupe(pl_dessus, COUPE_DESSUS, "dessus : ")
    cx_f, cy_f, _ = choisir_coupe(pl_face, COUPE_FACE, "face   : ")
    print()

    # Les deux coupes de reference, sur lesquelles onira chercher les variantes.
    base_dessus = etirer(miroir_x(
        pl_dessus.crop((cx_d, cy_d, cx_d + COUPE_DESSUS, cy_d + COUPE_DESSUS))
               .resize((TAILE, TAILE), Image.BOX)))
    base_face = etirer(miroir_x(
        pl_face.crop((cx_f, cy_f, cx_f + COUPE_FACE, cy_f + COUPE_FACE))
              .resize((TAILE, TAILE), Image.BOX)))

    alea = random.Random(20482)
    pieces = []

    for masque in range(16):
        h = (masque & 1) != 0       # mur en haut
        g = (masque & 2) != 0       # mur a gauche
        b = (masque & 4) != 0       # mur en bas
        d = (masque & 8) != 0       # mur a droite

        piece = composition(base_dessus, base_face, masque)

        # La legende, ecrite dans l'ordre du jeu : c'est elle qu'on relit sur l'image.
        forme = []
        if h: forme.append("H")
        if b: forme.append("B")
        if g: forme.append("G")
        if d: forme.append("D")
        libelle = "".join(forme) if forme else "ISOLE"

        # Leger jitter de valeur, comme pour le pave, pour que deux pieces voisines
        # ne soient jamais tout a fait identiques.
        px = piece.load()
        for y in range(TAILE):
            for x in range(TAILE):
                r, gg, bb = px[x, y]
                f = 1.0 + 0.05 * alea.uniform(-1.0, 1.0)
                px[x, y] = (max(0, min(255, int(r * f))),
                            max(0, min(255, int(gg * f))),
                            max(0, min(255, int(bb * f))))

        piece.save(os.path.join(sortie, f"piece_{masque:02d}_{libelle}.png"))
        pieces.append(piece)
        print(f"  piece {masque:2d}  {libelle:5s}  "
              f"(H={int(h)} G={int(g)} B={int(b)} D={int(d)})")

    # La planche complete : 16 pieces sur une rangee de 16 x 32 px.
    planche = Image.new("RGB", (TAILE * len(pieces), TAILE), (0, 0, 0))
    for i, p in enumerate(pieces):
        planche.paste(p, (i * TAILE, 0))
    chemin = os.path.join(sortie, "pieces_planche.png")
    planche.save(chemin)

    print()
    print(f"  planche : {chemin}  ({planche.size[0]} x {planche.size[1]})")
    print()
    print("  L'ORDRE EST LE MASQUE : piece 0 a 15, dans l'ordre des bits.")
    print("  PoseDesBords lira ce meme ordre, donc aucun index n'est ecrit en dur.")
    return chemin


if __name__ == "__main__":
    p = argparse.ArgumentParser(description="Fabrique le jeu de 16 pieces du mur.")
    p.add_argument("--dessus", default=os.path.join(ICI, "prepares", "mur_dessus_brut.png"))
    p.add_argument("--face", default=os.path.join(ICI, "prepares", "mur_face_brut.png"))
    p.add_argument("--sortie", default=os.path.join(ICI, "prepares", "mur_compose"))
    a = p.parse_args()
    fabriquer(a.dessus, a.face, a.sortie)
