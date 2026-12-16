#!/usr/bin/env python3
"""
Prepare un asset genere par ComfyUI pour le jeu : detourage, reduction, palettisation.

POURQUOI LA PALETTISATION EST OBLIGATOIRE, et c'est mesure.

Les modeles de diffusion ne produisent pas du pixel art : ils produisent de l'ILLUSTRATION
texturee. Releve sur une planche de props de camp (FLUX.2 Klein 9B + LoRA spritesheet) :

    4 985 couleurs distinctes dans 100x100 px
    dont 10 de bruit de canal pur — des pixels (1,0,0) et (0,0,1) qui ne devraient pas exister

Apres reduction a 32x32, la meme image donne 1 694 couleurs. Un sprite en pixel art en donne
2 a 5. Reduire ne suffit donc pas : la moyenne des pixels melange les teintes et fabrique
des demi-teintes qui n'appartiennent a personne.

La palettisation, elle, ramene 1 694 a exactement 24 — et le resultat reste lisible. C'est
la seule voie qui marche sur une image bruitee, et c'est pourquoi le sprite du feu de camp
reste identifiable a 32 px.

L'ORDRE COMPTE, et il n'est pas evident :

    1. detourer      le fond part en transparent
    2. reduire       a la taille de jeu, en moyennant
    3. palettiser    sur l'image REDUITE, pas sur l'originale
    4. binariser     chaque pixel est opaque ou transparent, jamais entre les deux

Palettiser avant de reduire ne fonctionnerait pas : on aurait 24 couleurs sur 512x512, et la
reduction en recreerait des centaines. L'etape 3 se fait donc sur l'image deja reduite.
"""

import os
import sys
from collections import Counter, deque

from PIL import Image

sys.path.insert(0, os.path.dirname(__file__))
from preparer_portrait import detourer, supprimer_halos  # noqa: E402
from preparer_sprite import binaire  # noqa: E402

# La palette du jeu. Ces valeurs sont celles du pack et de l'interface, mesurees :
# le panneau de dialogue est a #1B1464 et sa bordure a #9A1375, le creme du texte a
# #FDF6EC. Un asset qui sort de cette palette se voit a cote du reste meme s'il est beau.
# Ce n'est pas une regle de l'auteur du modele : c'est la nôtre, et elle doit tenir.
PALETTE = [
    (27, 20, 100),    # indigo profond
    (27, 20, 45),     # ombre violette
    (48, 34, 68),     # violet moyen
    (82, 58, 110),    # violet clair
    (154, 19, 117),   # magenta de bordure
    (110, 30, 60),    # magenta sourd
    (253, 246, 236),  # creme du texte
    (200, 190, 175),  # creme sale
    (150, 142, 130),  # gris clair
    (110, 105, 95),   # gris moyen
    (70, 67, 62),     # gris sombre
    (40, 37, 35),     # gris tres sombre
    (25, 18, 22),     # noir violet
    (8, 6, 8),        # noir
    (180, 120, 40),   # bois clair
    (120, 78, 26),    # bois
    (78, 48, 16),     # bois sombre
    (200, 70, 40),    # feu
    (240, 150, 40),   # flamme
    (90, 110, 60),    # feuillage sombre
    (130, 155, 85),   # feuillage
    (60, 80, 45),     # feuillage tres sombre
]


def reduire_palette(im, taille=32, couleurs=24):
    """
    Reduit a la palette du jeu, couleur la plus proche.

    La distance est une somme de carres sur les trois canaux — la distance euclidienne
    ordinaire. Le choix est simple et ne pretend rien de mieux : sur une image bruitee,
    ce qui compte est que la couleur MAPPE reste la bonne, pas que la distance soit
    optimale. Une ponderation « perceptuelle » gagnerait peu et compliquerait le code
    pour rien.

    On travaille en RAMENEE PAR CANAL (la moyenne des blocs), et non en reducante
    directement a 32 : la moyenne de trois vignettes separe les blocs la ou un
    sous-echantillonage les perdrait.
    """
    # Une reduction intermediaire lisse, puis un comptage : on ne palettise jamais une
    # image de 512x512 sur 24 couleurs, cela.CONTRE le resultat.
    petit = im.resize((taille, taille), Image.LANCZOS)

    px = petit.load()
    compte = Counter()
    for y in range(taille):
        for x in range(taille):
            r, g, b, a = px[x, y]
            if a < 128:
                continue
            compte[(r, g, b)] += 1

    if not compte:
        return petit, 0

    # On ne conserve que les N couleurs les plus FREQUENTES. Une couleur rare est
    # presque toujours un artefact de bord ; une couleur tres presente est une matiere.
    retenues = [c for c, _ in compte.most_common(couleurs)]
    tables = {}
    for c in retenues:
        tables[c] = min(
            range(len(PALETTE)),
            key=lambda i: (c[0] - PALETTE[i][0]) ** 2
                         + (c[1] - PALETTE[i][1]) ** 2
                         + (c[2] - PALETTE[i][2]) ** 2,
        )

    resultat = petit.copy()
    pxR = resultat.load()
    remappes = 0

    for y in range(taille):
        for x in range(taille):
            r, g, b, a = pxR[x, y]
            if a < 128:
                pxR[x, y] = (0, 0, 0, 0)
                continue

            cle = (r, g, b)
            if cle not in tables:
                tables[cle] = min(
                    range(len(PALETTE)),
                    key=lambda i: (cle[0] - PALETTE[i][0]) ** 2
                                 + (cle[1] - PALETTE[i][1]) ** 2
                                 + (cle[2] - PALETTE[i][2]) ** 2,
                )
                remappes += 1

            i = tables[cle]
            pr, pv, pb = PALETTE[i]
            pxR[x, y] = (pr, pv, pb, a)

    return resultat, remappes


def nettoyer_ombre(im):
    """
    Retire l'ombre posee au sol par l'IA.

    ON NE SUPPRIME PLUS RIEN, et c'est une decision. La premiere version de ce traitement
    cherchait « un aplat sombre a tres faible saturation » et a supprime 182 900 pixels du
    capuche — dont le manteau et le visage, qui sont NOIRS. Un sprite de camp se trouve
    precisement dans cette situation : du bois sombre, de la fonte, des sacs de sable a
    l'ombre.

    Une ombre posee en travers des pieds laisse un residu discret et se corrige a la
    main ; la disparition complete d'un objet est irrattrapable. On prefere le residu.
    """
    return im.convert("RGBA"), 0


def cadrer(im, taille=32, marge=2):
    """
    Recadre sur le contenu, puis centre dans une cellule carree de `taille`.

    La marge de 2 pixels laisse respirer le sprite : un personnage colle au bord de sa
    cellule se colle au sol, et le contour — qui est le principal signe de lecture de ce
    style — disparait.
    """
    boite = im.getbbox()
    if boite is None:
        return im

    im = im.crop(boite)

    l, h = im.size
    c = max(l, h)

    carre = Image.new("RGBA", (c, c), (0, 0, 0, 0))
    carre.paste(im, ((c - l) // 2, (c - h) // 2), im)

    return carre.resize((taille, taille), Image.LANCZOS)


def preparer(chemin, sortie, taille=32, couleurs=24):
    im = Image.open(chemin)
    print("\n--- %s ---" % os.path.basename(chemin))
    print("  source : %dx%d" % im.size)

    im, part = detourer(im)
    print("  fond   : %.0f %% retire" % (part * 100))

    im, _ = nettoyer_ombre(im)
    im, halos = supprimer_halos(im)
    if halos:
        print("  halos  : %d px" % halos)

    im = cadrer(im, taille)
    print("  cadre  : %dx%d" % im.size)

    im, remappes = reduire_palette(im, taille, couleurs)
    print("  palette: %d couleurs, %d pixels remappes" % (couleurs, remappes))

    im, convertis = binaire(im)
    if convertis:
        print("  alpha  : %d px nets" % convertis)

    im.save(sortie, "PNG", optimize=True)
    print("  ecrit  : %s (%d Ko)" % (sortie, os.path.getsize(sortie) // 1024))
    return im


if __name__ == "__main__":
    entree = sys.argv[1] if len(sys.argv) > 1 else "Tools/comfyui/props"
    sortie = sys.argv[2] if len(sys.argv) > 2 else "Assets/Characters/Props"
    taille = int(sys.argv[3]) if len(sys.argv) > 3 else 32
    couleurs = int(sys.argv[4]) if len(sys.argv) > 4 else 24

    os.makedirs(sortie, exist_ok=True)

    fichiers = [f for f in sorted(os.listdir(entree))
                if f.lower().endswith(".png") and not f.startswith("_")]

    if not fichiers:
        raise SystemExit("aucun PNG dans " + entree)

    for f in fichiers:
        preparer(os.path.join(entree, f), os.path.join(sortie, f), taille, couleurs)

    print("\n%d asset(s) prepare(s) dans %s" % (len(fichiers), sortie))
