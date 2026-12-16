#!/usr/bin/env python3
"""
Nettoie les props prepares : supprime le fond qui a fui et les teintes hors sujet.

LE DEFAUT, ET IL EST MESURABLE.

Les props sont generes sur un fond « solid dark magenta » — une couleur qu'aucun jeu
n'utilise, choisie precisement parce qu'elle ne se trouve ni dans la peau ni dans le bois.
C'est une bonne technique de detourage.

Mais « pas dans le jeu » ne veut pas dire « absente de la palette du jeu » : le magenta
est justement une des TEINTES de l'interface, a cote du violet de l'ombre. Le mappage de
`preparer_prop` le reconnait donc comme une couleur legitime, et le conserve — d'ou les
franges roses sur le pourtour des props, visibles sur la tente et la charrette.

Le deuxieme probleme est plus visible : le modele met du VERT ACIDE sur le fanion de la
banniere. Le vert est lui aussi dans la palette (feuillage), donc il passe lui aussi. Il
est plus clair et plus satuре que le feuillage du jeu, ce qui le trahit — mais un mappage
au plus proche ne le sait pas.

CE QUE FAIT CE SCRIPT, dans l'ordre, et pourquoi l'ordre compte :

  1. FOND : tout pixel proche du magenta de fond devient TRANSPARENT. C'est fait AVANT la
     reduction de palette, donc sur l'image encore grande — un residu de 2 px disparait
     alors qu'il serait ete conserve sur 32 px.

  2. VERT ACIDE : identifie comme « vert plus clair et plus sature que le feuillage du
     jeu », et ramene sur le feuillage le plus proche.

  3. PAS DE RE-DETOURAGE. On ne repasse pas dans `detourer` : le contour est deja propre,
     et un second passage rognerait les pixelsresiduels deja transparents.
"""

import os
import sys

from PIL import Image

ICI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, ICI)

# Le fond des prompts, et la tolerance autour. Un fond « dark magenta » est un (150, 0, 150)
# approximatif selon le modele : 0,58 de saturation, pasforcement la meme nuance a chaque
# generation. On prend donc une zone, pas une valeur.
FOND = (150, 0, 150)
TOLERANCE_FOND = 90

# Le feuillage du jeu : la reference contre laquelle on juge un vert trop clair.
FEUILLAGE_JEU = (130, 155, 85)
SEUIL_VERT_ACIDE = 175     # luminance au-dessus de laquelle un vert est suspect


def est_du_fond(r, g, b):
    """Vrai si le pixel est proche du fond magenta."""
    return (abs(r - FOND[0]) < TOLERANCE_FOND
            and abs(g - FOND[1]) < TOLERANCE_FOND
            and abs(b - FOND[2]) < TOLERANCE_FOND)


def est_vert_acide(r, g, b):
    """
    Vrai pour un vert trop clair et trop sature.

    Le feuillage du jeu est un vert DESSATURE et SOMBRE. Ce que le modele met sur un
    fanion est un vert vif : luminance bien plus haute, et un ecart R/B bien plus grand.
    On demande les deux, sinon un beige clair serait pris pour un vert.
    """
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    if g < r or g < b:              # pas vert du tout
        return False
    if lum < SEUIL_VERT_ACIDE:       # assez sombre pour etre du feuillage
        return False
    # Et clairement plus sature que le feuillage du jeu.
    ecart_jeu = FEUILLAGE_JEU[1] - max(FEUILLAGE_JEU[0], FEUILLAGE_JEU[2])
    ecart_pixel = g - max(r, b)
    return ecart_pixel > ecart_jeu * 1.6


def nettoyer(chemin, sortie, seuil_alphas=90):
    im = Image.open(chemin).convert("RGBA")
    px = im.load()
    n = im.size[0]

    fond = acide = 0
    for y in range(n):
        for x in range(n):
            r, g, b, a = px[x, y]
            if a == 0:
                continue

            if est_du_fond(r, g, b):
                px[x, y] = (0, 0, 0, 0)
                fond += 1
            elif est_vert_acide(r, g, b):
                px[x, y] = (FEUILLAGE_JEU[0], FEUILLAGE_JEU[1], FEUILLAGE_JEU[2], a)
                acide += 1

    # Un pixel semi-transparent apres le nettoyage est un residu de bord : il forme un
    # liseré gris une fois compose sur le pave. On le rend opaque s'il est clair, ou
    # transparent s'il est sombre — dans les deux cas, plus de degrade.
    for y in range(n):
        for x in range(n):
            r, g, b, a = px[x, y]
            if 0 < a < seuil_alphas:
                lum = 0.299 * r + 0.587 * g + 0.114 * b
                px[x, y] = (r, g, b, 255 if lum > 90 else 0)

    im.save(sortie, "PNG", optimize=True)
    return fond, acide


if __name__ == "__main__":
    entree = sys.argv[1]
    sortie = sys.argv[2]

    os.makedirs(sortie, exist_ok=True)
    fichiers = [f for f in sorted(os.listdir(entree)) if f.lower().endswith(".png")]

    for f in fichiers:
        fond, acide = nettoyer(os.path.join(entree, f), os.path.join(sortie, f))
        nom = f.replace("_brut.png", "")
        print("  %-12s fond %3d px   vert acide %3d px" % (nom, fond, acide))

    print()
    print("%d prop(s) nettoye(s) -> %s" % (len(fichiers), sortie))
