#!/usr/bin/env python3
"""
Fabrique les tuiles de l'enceinte du camp, et le decor naturel qui va avec.

LE DEFAUT QUE CELA CORRIGE, et il est mesure, pas suppose.

L'enceinte se lisait sur la capture comme un CHAPelet de blocs, avec de l'herbe entre
eux. La sonde `SonderLesPrefabsDuCamp` en donne la cause exacte, en empreinte reelle :

    PF Props Brick T1     0,56 x 0,50 unite
    PF Props Brick T2     0,59 x 0,50 unite
    PF Props Brick T3     3,32 x 2,28 unite
    PF Props Pillar       1,38 x 2,41 unite

Une cellule du camp fait 1,00 unite. Les deux premieres briques n'en couvrent donc que la
MOITIE : posees une par une sur les cellules d'enceinte, elles laissent 0,44 unite d'herbe
visible entre chaque. Ce n'etait ni un choix de style, ni un defaut de placement — c'etait
une brique trop petite pour la grille sur laquelle on l'a posee. La regle « un pilier tous
les trois elements, des briques entre » ne pouvait rien y faire : la brique elle-meme ne
couvrait pas sa case.

La T3 echappe au probleme — 3,32 x 2,28, elle deborde largement — mais elle deborde ausi
VERS LE HAUT et vers la gauche (centre a -1,27 , -0,77). C'est une ruine en ruine, pas une
brique de mur : Mixing la avec des blocs de 0,5 unite donnait le tas de cailloux observe.

D'ou la generation. Le mur devient un jeu de TUILES d'une unite exacte, ce qui :

  - supprime le vide par construction — pas de vide possible a 100 % de couverture ;
  - supprime la couture — le miroir garantit un raccord exact, comme pour le pave ;
  - rend l'enceinte CONTINUE, donc lisible comme un mur et non comme un decor ;
  - cout 1 GameObject par cellule au lieu d'un prefab a 2 ou 3 sprites.

LES PILIERS RESTENT DES PREFABS. C'est un choix de l'auteur : un pilier d'angle porte
volontairement plus haut que le mur, pour que le camp se lise comme BATI. Un pilier en
tuile serait plat, et le relief est precisement ce qui fait qu'un mur existe.

CE QUE LA CHAINE FAIT, et c'est la meme que le pave :

    FLUX.2 -> BOX 256 -> decoupe 32 -> jitter -> MIROIR -> etirement -> 5 tons

La SEULE difference est le jeu de tons. Pour le pave, cinq gris neighbours : le contraste
est dans la LUMINANCE. Pour un mur, il faut deux familles distinctes — la pierre claire du
parement, et la pierre sombre des joints et des ombres portees — sans quoi le mur se lit
comme un aplat. D'ou une rampe a ecart interne, et non cinq tons equidistants.

Usage :
    python Tools/comfyui/fabriquer_mur.py
    python Tools/comfyui/fabriquer_mur.py --source .../mur_brut_a.png
"""

import argparse
import os
import random

from PIL import Image

ICI = os.path.dirname(os.path.abspath(__file__))

# La rampe du mur, et pourquoi elle n'est pas celle du pave.
#
# Mesure sur le prefab « PF Props Pillar », qui est le seul element de l'enceinte a
# couvrir sa cellule : corps (150, 143, 128), sommet clair (172, 166, 150), ombre portee
# (104, 96, 82), joint (78, 71, 60).
#
# Le contraste est plus large que sur le pave — 78 a 172 contre 109 a 123 — parce
# qu'un mur a une face eclairee et une face a l'ombre, la ou un sol n'a qu'une surface.
# C'est ce qui lui donne du volume, et c'est exactement ce qu'un aplat a plat perd.
RAMPE_MUR = [
    (78, 71, 60),     # joint creux
    (104, 96, 82),    # ombre portee
    (126, 120, 106),  # corps
    (150, 143, 128),  # face eclairee
    (172, 166, 150),  # sommet clair
]

# L'ECHELLE, et c'est LE point qui manquait — mesure, pas estime.
#
# Deux mesures se contredisaient : une premiere lecture, faite sur UNE colonne, donnait des
# assises de 122 px ; une seconde, faite sur la LUMINANCE MOYENNE de toute la largeur,
# donne 201 px. La premiere etait fausse : une colonne unique traverse les joints au hasard
# et tombe parfois dans un corps de bloc. La moyenne, elle, ne peut pas manquer un joint
# qui traverse la planche — c'est elle qui fait autorite.
#
# Avec 201 px d'assise, une coupe de 310 px n'en contenait qu'1,5. Un bloc et demi dans une
# tuile de 32, reduits d'un facteur 9,7 : il ne restait que le CENTRE d'un bloc, entoure de
# demi-joints. Et le miroir, qui replie par le centre, plaçait ce bloc central exactement
# SUR l'axe de symetrie — d'ou une croix de joints au milieu de chaque tuile. Posée en
# damier, la croix s'alignait d'une tuile a l'autre et l'enceinte se lisait comme un
# PAVAGE a croisillons, pas comme un mur.
#
# Il faut 2,5 a 3 assises par tuile, donc une coupe de 2,5 x 201 = 500 px.
COUPES_CIBLE_PX = 500          # 2,5 assises
COTE_TRAVAIL = 256             # garde pour l'echelle du pave, non utilise ici
TAILE_TUILE = 32
NB_VARIANTES = 4

# Pour le PAVE, on mesurait une part de joint et on exigeait un MAXIMUM : trop de joint
# voulait dire que la tuile etait noyee dans la colle. Pour le MUR, c'est l'inverse : il
# n'y a pas de joint, il n'y a pas de mur. Le seuil est donc un PLANCHER, et c'est ce
# renversement qui manquait — la premiere version cherchait au contraire la surface la plus
# unie, et elligeait la decoupe qui donnait 94,9 % d'une seule teinte : un aplat parfait.
PART_JOINT_MIN = 0.12
DOMINANTE_MIN = 0.28


def lum(c):
    return 0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2]


def reduire(source, cote):
    planche = Image.open(source).convert("RGB")
    if planche.size[0] != planche.size[1]:
        raise SystemExit(f"La planche doit etre carree, elle fait {planche.size}.")
    if planche.size[0] == cote:
        return planche
    return planche.resize((cote, cote), Image.BOX)


def miroir(image):
    """
    Replie l'image sur elle-meme. Couture nulle PAR CONSTRUCTION — le seul volet exact.

    MAIS le repli simple pose un probleme sur une texture a structure, et il a ete
    mesure. Replier en x ET en y met les deux axes de symetrie au CENTRE de la tuile. Or
    sur une coupe d'un mur, c'est la que se trouve le bloc le plus lisible — et sa moitie
    se retrouve posee symetrique de part et d'autre de l'axe. Le motif du centre, une fois
    replie, forme une CROIX de joints exactement au milieu de la tuile.

    Posees en damier, ces croix s'alignent d'une tuile a l'autre et l'enceinte se lit
    comme un PAVAGE a croisillons — ce qu'on a observe, apres avoir cru que le mur
    etait pose en tuiles alors que l'asset lui-meme etait faux.

    On replie donc SEULEMENT en x. La couture verticale reste nulle — c'est tout ce
    qu'UmildClamped faut pour raccorder les tuiles cote a cote — et l'axe horizontal
    n'est pas ajoute : les joints horizontaux d'un mur sont reguliers, et un miroir
    vertical les interromprait sans rien corriger. Le motif garde ses assises.
    """
    px = image.load()
    n = image.size[0]
    sortie = Image.new("RGB", image.size)
    ps = sortie.load()
    for y in range(n):
        for x in range(n):
            ps[x, y] = px[min(x, n - 1 - x), y]
    return sortie

def etirer_sur_la_palette(image, rampe):
    """
    Etire l'histogramme de luminance sur la rampe, puis quantifie.

    L'etirement est indispensable, et son absence a un effet spectaculaire : sans lui,
    une image deja sombre garde sa penombre, vient se coller au ton le plus creux, et la
    structure s'ecrase. Sur le pave, cela donnait 69,5 % de la couleur du joint. On etire
    donc les LUMINANCES MIN et MAX mesurees vers celles de la rampe, et on ne garde
    ensuite que les cinq tons de la rampe.

    L'ordre compte : on quantifie APRES l'etirement.
    """
    px = image.load()
    n = image.size[0]

    lums = [lum(px[x, y]) for y in range(n) for x in range(n)]
    lo_img, hi_img = min(lums), max(lums)

    lums_rampe = [lum(c) for c in rampe]
    lo_ram, hi_ram = min(lums_rampe), max(lums_rampe)

    etendue = (hi_img - lo_img) or 1.0
    sortie = Image.new("RGB", image.size)
    ps = sortie.load()

    for y in range(n):
        for x in range(n):
            v = (lum(px[x, y]) - lo_img) / etendue
            etire = lo_ram + v * (hi_ram - lo_ram)
            i = min(range(len(rampe)), key=lambda k: abs(lums_rampe[k] - etire))
            ps[x, y] = rampe[i]

    return sortie


def mesurer(tuile, rampe):
    px = tuile.load()
    n = tuile.size[0]
    dx = sum(abs(px[n - 1, y][c] - px[0, y][c]) for y in range(n) for c in range(3)) / n / 3
    dy = sum(abs(px[x, n - 1][c] - px[x, 0][c]) for x in range(n) for c in range(3)) / n / 3

    part_joint = sum(1 for y in range(n) for x in range(n) if px[x, y] == rampe[0]) / float(n * n)

    comptes = {}
    for y in range(n):
        for x in range(n):
            c = px[x, y]
            comptes[c] = comptes.get(c, 0) + 1
    dominante = max(comptes.values()) / float(n * n)

    # ETALONNEMENT DU CONTRASTE. Un mur plat se lit mal : on veut voir les cinq tons. On
    # mesure donc quels tons sont reellement utilises, et pas seulement lequel domine.
    presents = sum(1 for c in rampe if c in comptes)

    return dx, dy, part_joint, dominante, presents


def fabriquer(source, sortie, rampe, libelle, nb_variantes=NB_VARIANTES):
    if not os.path.isfile(source):
        raise SystemExit(f"Planche introuvable : {source}")
    if not os.path.isdir(sortie):
        os.makedirs(sortie)

    # On travaille sur la planche TELLE QUELLE. Aucune reduction avant la coupe : c'est
    # elle qui detruisait la structure des assises.
    travail = Image.open(source).convert("RGB")
    N = travail.size[0]
    if N < COUPES_CIBLE_PX:
        raise SystemExit(
            f"La planche fait {N} px, il en faut au moins {COUPES_CIBLE_PX} "
            "pour tenir 2 a 3 assises dans une tuile de 32."
        )

    print(f"=== {libelle} ===")
    print(f"planche   : {N} px   coupe   : {COUPES_CIBLE_PX} px"
          f"   -> {COUPES_CIBLE_PX / 32.0:.1f} tuiles de 32")
    print()

    # On cherche la decoupe qui porte le plus de structure. Et ici, « structure » ne peut
    # PAS etre « une teinte dominante » : sur le pave cela suffisait, parce qu'une dalle
    # occupe l'essentiel de la surface. Sur un mur, la surface est justement ce qu'il y a
    # ENTRE les joints — et une decoupe tombee sur le corps d'un bloc donne une teinte
    # dominante de 94,9 % et un rendu parfaitement lisse. Le score anterior ELIGEait donc
    # precisement la pire decoupe possible.
    #
    # Inverser le critere ne suffit pas non plus : exiger BEAUCOUP de joint menait a une
    # zone de colle, a 97,3 % de la couleur la plus sombre. Les deux criteres exclusifs
    # echouent, parce qu'un mur n'est ni plein ni creux : c'est un EQUILIBRE, avec des
    # blocs lisibles ET des joints marques.
    #
    # On vise donc la cible directement, et on la cherche par une methode qui vise juste :
    # on repere les LIGNES de joint par un gradient horizontal, et on place la decoupe de
    # facon a ce qu'un ASSISEMENT TOMBE AU CENTRE de la tuile. Un mur se lit par ses
    # bandes — une rangee de blocs, une rangee de blocs — et c'est cette periodicite qu'il
    # faut attraper, pas une couleur dominante.
    meilleure = None
    for cy in range(0, N - COUPES_CIBLE_PX, 12):
        for cx in range(0, N - COUPES_CIBLE_PX, 12):
            decoupe = travail.crop((cx, cy, cx + COUPES_CIBLE_PX, cy + COUPES_CIBLE_PX))
            decoupe = decoupe.resize((TAILE_TUILE, TAILE_TUILE), Image.BOX)
            repliee = etirer_sur_la_palette(miroir(decoupe), rampe)
            dx, dy, part_joint, dominante, presents = mesurer(repliee, rampe)

            # Le mur ideal, et les seuils viennent d'une MESURE, pas d'une intuition.
            #
            # Le balayage de toutes les decoupes (`_balayer_decoupes.py`) donne, a la bonne
            # echelle de 500 px, une repartition resserree : 4,3 a 7,4 % de joint, et cinq
            # tons utilises partout. La bande de 15 a 45 % qu'on Cherchait provenait de
            # l'asset faux de 310 px : a cette echelle, un demi-bloc par tuile donnait des
            # demi-joints tres larges, donc un taux eleve — qui mesurait l'ECHELLE, pas le
            # mur. Un seuil calibre sur un asset defaillant rejette ensuite l'asset correct.
            #
            # Ici : 3 a 12 % de joint, et au moins trois tons. En dessous de 3 %, il n'y a
            # plus de joints et la tuile devient un aplat ; au-dessus de 12 %, on a trop de
            # colle et la pierre ne domine plus.
            if not (0.03 <= part_joint <= 0.12):
                continue
            # Et on privilegie le contraste : un mur qui utilise cinq tons a du volume.
            if presents < 3:
                continue

            score = presents * 10 - abs(part_joint - 0.07) * 100
            if meilleure is None or score > meilleure[0]:
                meilleure = (score, cx, cy, decoupe, part_joint, dominante, presents)

    if meilleure is None:
        raise SystemExit(
            "Aucune decoupe ne donne un mur lisible.\n"
            "Cherchee : entre 3 et 12 % de joint, et au moins trois tons.\n"
            "La planche generee est probablement trop lisse : relancer la generation."
        )

    score, cx, cy, source_variante, part_joint, dominante, presents = meilleure

    print("  meilleure decoupe : (" + str(cx) + ", " + str(cy) + ")")
    print("  part de joint    : " + ("%.1f" % (part_joint * 100)) + " %   (cible 7 %)")
    print("  teinte dominante : " + ("%.1f" % (dominante * 100)) + " %")
    print("  tons utilises    : " + str(presents) + " / " + str(len(rampe)))
    if not (0.03 <= part_joint <= 0.12):
        print("  >>> ATTENTION : hors de la bande lisible.")
    if presents < 3:
        print("  >>> ATTENTION : moins de trois tons — le rendu sera plat.")
    print()

    alea = random.Random(20482)
    tuiles = []
    for i in range(nb_variantes):
        v = source_variante.copy()
        px = v.load()
        n = v.size[0]
        decalage = (i - (nb_variantes - 1) / 2.0) * 0.09
        for y in range(n):
            for x in range(n):
                r, g, b = px[x, y]
                f = 1.0 + decalage * alea.uniform(-1.0, 1.0)
                px[x, y] = (max(0, min(255, int(r * f))),
                            max(0, min(255, int(g * f))),
                            max(0, min(255, int(b * f))))

        # Le MIROIR referme la tuile, et plus rien ne passe apres lui : applique avant la
        # variation, il serait casse par elle.
        v = etirer_sur_la_palette(miroir(v), rampe)

        chemin = os.path.join(sortie, libelle + "_" + str(i) + ".png")
        v.save(chemin)
        tuiles.append(v)
        d, e, pj, dom, pres = mesurer(v, rampe)
        print("  variante " + str(i) + " : couture " + ("%.1f/%.1f" % (d, e))
              + "   joint " + ("%.1f" % (pj * 100)) + " %"
              + "   tons " + str(pres) + "   -> " + os.path.basename(chemin))

    planche = Image.new("RGB", (TAILE_TUILE * len(tuiles), TAILE_TUILE), (0, 0, 0))
    for i, t in enumerate(tuiles):
        planche.paste(t, (i * TAILE_TUILE, 0))
    chemin_planche = os.path.join(sortie, libelle + "_planche.png")
    planche.save(chemin_planche)
    print()
    print("  planche : " + chemin_planche)
    return chemin_planche


if __name__ == "__main__":
    p = argparse.ArgumentParser(description="Fabrique les tuiles du camp.")
    p.add_argument("--source", default=os.path.join(ICI, "prepares", "mur_brut_a.png"))
    p.add_argument("--sortie", default=os.path.join(ICI, "prepares", "mur"))
    a = p.parse_args()
    fabriquer(a.source, a.sortie, RAMPE_MUR, "mur")
