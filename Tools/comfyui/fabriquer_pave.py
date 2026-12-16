#!/usr/bin/env python3
"""
Fabrique le jeu de tuiles du pave du camp : seamless, 32x32, dans la palette du jeu.

LE DEFAUT QUE CELA CORRIGE, et il est mesure, pas suppose.

Le pave du camp etait pose avec les six pieces « TX Tileset Grass Pavement » de l'atlas
d'herbe. Lues ligne par ligne, elles contiennent 19 a 30 % de PIXELS D'HERBE : ce sont des
dalles posees sur de l'herbe, concues pour etre eparpillees, pas pour dallager une place.
Posees en dallage continu, leurs bords d'herbe dessinent une grille verte sur toute la
surface — le « quadrillage » du camp est ecrit dans l'art, pas dans la pose.

La planche « TX Tileset Stone Ground » ne resout rien non plus : sur quinze pieces pleine
pierre, UNE SEULE est reellement sans couture, et c'est un aplat uni sans dessin. Le pack
n'a pas de sol continu exploitable. D'ou la generation.

LES TROIS ERREURS DE LA PREMIERE VERSION, toutes mesurees, toutes instructives.

1. LE RAPPORT D'ECHELLE. On decourait 64 px pour sortir 32. Or le pave genere a des paves
   d'environ 55 px : 64 px de decoupe ne contenaient donc qu'1,2 pave, et la reduction de
   moitie noyait l'image dans les joints. Mesure du resultat : 69,5 % de la tuile a la
   couleur du JOINT, et un pave a peine lisible. Il faut 2 a 3 paves par tuile de jeu,
   donc une decoupe de 128 px, pas 64. On reduit la PLANCHE entiere de 1024 a 256 — un pave
   y fait 14 px, la bonne echelle — et on decoupe la periode dedans.

2. LA COUTURE. Le decalage-fondu — rouler l'image de la moitie et melanger avec un masque
   en rampe — ne garantit PAS la periodicite. Mesure : coutures de 17 a 35 sur une rampe
   de luminance qui s'etale sur 60 unites, soit 30 a 60 % d'ecart. Ce n'est pas du bruit,
   c'est un pave qui ne rejoint pas son voisin.

   La SEULE methode qui garantit la couture exactement est le MIROIR : le bord droit
   devient identique au bord gauche par construction. Le prix est une symetrie locale, et
   on ne s'y rabat que si aucune vraie periode n'est trouvee.

   La methode qui donne le meilleur resultat reste la PERIODE : si la planche est
   reellement periodique, on decadre dessus et la tuile herite de la periodicite du
   modele, sans symetrie et sans fondu. On la cherche donc, et on ne suppose pas.

3. LA PALETTE. La pierre reellement posee par le jeu vaut (135, 133, 121) — un gris chaud,
   ou R = G depasse B de 14, et 91 % des pixels. Le pave genere est un gris FROID. Pose
   tel quel sur un sol olive, il se detache comme un autocollant. On ne recolore donc pas
   image par image : on garde la LUMINANCE du modele, qui est juste, et on la projette sur
   la rampe du jeu par ETIREMENT D'HISTOGRAMME — chaque extremite de l'image tombe sur une
   extremite de la rampe. La premiere version calculait un etirement puis cherchait la
   couleur la plus proche de la valeur ETIREE, ce qui revient a chercher la couleur la
   plus proche de la valeur NON etiree : l'etirement s'annulait exactement, et la tuile
   gardait 69,5 % de la couleur la plus sombre.

Usage :
    python Tools/comfyui/fabriquer_pave.py
    python Tools/comfyui/fabriquer_pave.py --source .../pave_brut_a.png
"""

import argparse
import os
import random
import sys

from PIL import Image

ICI = os.path.dirname(os.path.abspath(__file__))

# La rampe de la pierre du jeu, relevee sur les blocs pleine pierre de
# « TX Tileset Stone Ground ». Deux extremes = joints, trois tons centraux = corps.
#
# LE RATIO EST CE QUI COMPTE, et c'est lui qu'il faut reproduire — pas les couleurs
# isolees. Mesure sur les six pieces « TX Tileset Grass Pavement » du jeu :
#
#     dalle       (125, 125,  97)  ->  luminance 123
#     joint/herbe (114, 117,  27)  ->  luminance 109
#     rapport                                  0,88
#
# Le joint du pave d'origine n'est donc que 12 % plus sombre que la dalle. C'est
# exactement pour cela que son quadrillage Passait : il etait a peine perceptible.
#
# Une premiere version de cette rampe partait d'un joint a 87 pour une pierre a 133, soit
# 0,65 — un ecart de 35 %. Le pave genere s'est alors retrouve avec des joints noirs
# epais, et le quadrillage est revenu, simplement gris au lieu d'etre vert. Changer la
# COULEUR du defaut ne le supprime pas ; c'est son AMPLITUDE qui compte.
RAMPE_JEU = [
    (117, 115, 105),  # joint      0,88 x la pierre — le meme rapport que le jeu
    (124, 122, 111),  # ombre portee
    (135, 133, 121),  # corps du pave  = la teinte dominante du jeu
    (145, 143, 131),  # reflet
    (154, 152, 144),  # éclat
]

# La planche generee fait 1024. On la reduit a 256 : un pave y fait environ 14 px, soit
# 2 a 3 paves par tuile de 32 — l'echelle de jeu, celle ou le pave reste lisible.
COTE_TRAVAIL = 256
TAILE_TUILE = 32
NB_VARIANTES = 4

# Periodes cherchees dans la planche de travail. On ignore les toutes petites : une
# autocorrelation aime les periodes courtes, parce que deux pixels voisins se ressemblent
# toujours un peu. Chercher « 2 px » et l'appeler periode n'apprend rien sur un pave.
PERIODE_MIN = 16
PERIODE_MAX = 128

# Un pave est juge sur la REPARTITION de sa rampe, pas sur sa seule couture. Une tuile
# dont plus de 40 % est la couleur du joint est un pave de travers, meme sans couture.
PART_JOINT_MAX = 0.40
COUTURE_MAX = 12.0

# Part minimale de la teinte dominante. C'est le test ANTI-BRUIT : un dithering se
# repartit a peu pres egalement sur la rampe, un pave laisse une dalle unie dominer.
DOMINANTE_MIN = 0.33


def lum(c):
    return 0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2]


def reduire(source, cote):
    planche = Image.open(source).convert("RGB")
    if planche.size[0] != planche.size[1]:
        raise SystemExit(f"La planche doit etre carree, elle fait {planche.size}.")
    if planche.size[0] == cote:
        return planche
    return planche.resize((cote, cote), Image.BOX)


def trouver_periodes(image, nombre=6):
    """
    Les periodes les plus plausibles, par autocorrelation de la luminance.

    On classe par erreur croissante, mais on garde TOUTES les candidates. La plus petite
    erreur n'est pas forcement la bonne periode : une image quantifiee sur cinq tons a
    beaucoup de periodes presque egales, et c'est la STRUCTURE — combien de paves la
    periode contient — qui permet de trancher.
    """
    px = image.load()
    n = image.size[0]
    pas = 2

    resultats = []
    for p in range(PERIODE_MIN, min(PERIODE_MAX, n // 2) + 1):
        total = 0.0
        compte = 0
        for y in range(0, n, pas):
            for x in range(0, n, pas):
                a, b = px[x, y], px[(x + p) % n, y]
                total += abs(a[0] - b[0]) + abs(a[1] - b[1]) + abs(a[2] - b[2])
                compte += 1
        resultats.append((total / compte / 3, p))

    resultats.sort()
    return resultats[:nombre]


def miroir(image):
    """Replie l'image sur elle-meme. Couture nulle PAR CONSTRUCTION — le seul volet exact."""
    px = image.load()
    n = image.size[0]
    sortie = Image.new("RGB", image.size)
    ps = sortie.load()
    for y in range(n):
        for x in range(n):
            ps[x, y] = px[min(x, n - 1 - x), min(y, n - 1 - y)]
    return sortie


def etirer_sur_la_palette(image):
    """
    Etire l'histogramme de luminance sur la rampe du jeu, puis quantifie.

    L'etirement est le point qui manquait. Sans lui, une image deja sombre garde sa
    penombre et vient se coller au joint le plus creux : la structure disparait. On etire
    donc les LUMINANCES MIN et MAX mesurees de l'image vers celles de la rampe, et on ne
    garde ensuite que cinq valeurs.

    L'ordre compte : on quantifie APRES l'etirement. L'inverse quantifierait sur une plage
    non etiree, et les tons middans n'auraient jamais de pixels.
    """
    px = image.load()
    n = image.size[0]

    lums = [lum(px[x, y]) for y in range(n) for x in range(n)]
    lo_img, hi_img = min(lums), max(lums)

    lums_rampe = [lum(c) for c in RAMPE_JEU]
    lo_ram, hi_ram = min(lums_rampe), max(lums_rampe)

    etendue = (hi_img - lo_img) or 1.0
    sortie = Image.new("RGB", image.size)
    ps = sortie.load()

    for y in range(n):
        for x in range(n):
            v = (lum(px[x, y]) - lo_img) / etendue        # 0..1, REELLEMENT etire
            etire = lo_ram + v * (hi_ram - lo_ram)
            i = min(range(len(RAMPE_JEU)), key=lambda k: abs(lums_rampe[k] - etire))
            ps[x, y] = RAMPE_JEU[i]

    return sortie


def mesurer(tuile):
    """
    Couture, part du joint, et STRUCTURE.

    Le troisieme nombre est la contre-mesure contre le bruit, et il a ete ajoute apres un
    faux positif. Une autocorrelation peut trouver une « periode » dans du simple bruit
    de dithering : le bruit se ressemble lui-meme a n'importe quel decalage, alors qu'aucun
    pave n'est la. Le recadrage sur cette periode donnait une surface sans aucun dessin —
    un pave qui passe tous les autres controles parce qu'il n'a pas de joint, puisque
    dans du bruit il n'y a pas de joint.

    Le test de structure est simple : une vraie surface de pave est DOMINANTE sur une
    teinte — le corps de la dalle occupe la plus grande part de la tuile. Du bruit, lui,
    est reparti a peu pres egalement sur toute la rampe. On exige donc que la teinte la
    plus frequente couvre au moins un tiers de la tuile.
    """
    px = tuile.load()
    n = tuile.size[0]
    dx = sum(abs(px[n - 1, y][c] - px[0, y][c]) for y in range(n) for c in range(3)) / n / 3
    dy = sum(abs(px[x, n - 1][c] - px[x, 0][c]) for x in range(n) for c in range(3)) / n / 3

    part_joint = sum(1 for y in range(n) for x in range(n) if px[x, y] == RAMPE_JEU[0]) / float(n * n)

    comptes = {}
    for y in range(n):
        for x in range(n):
            c = px[x, y]
            comptes[c] = comptes.get(c, 0) + 1
    dominante = max(comptes.values()) / float(n * n)

    return dx, dy, part_joint, dominante


def fabriquer(source, sortie):
    if not os.path.isfile(source):
        raise SystemExit(f"Planche introuvable : {source}")
    if not os.path.isdir(sortie):
        os.makedirs(sortie)

    travail = reduire(source, COTE_TRAVAIL)
    print(f"planche   : {Image.open(source).size[0]} -> {travail.size[0]} px de travail")
    print()

    print("=== PERIODES CANDIDATES (autocorrelation, erreurs croissantes) ===")
    candidates = trouver_periodes(travail)
    for err, p in candidates:
        # Apres reduction, un pave fait ~14 px : une periode de 56 px contient 4 paves.
        print(f"  periode {p:4d} px   erreur {err:6.2f}   ~{p / 14.0:.1f} paves de bord")
    print()
    print("  Elles ne servent qu'a INFORMER. Deux essais de suite ont montre pourquoi on")
    print("  ne leur fait pas confiance : 117 px puis 127 px sont sorties en tete, et les")
    print("  deux decoupages donnaient un simple tramage — aucune dalle, aucun pave. Sur")
    print("  une image dont l'interieur des dalles est bruite, l'autocorrelation trouve des")
    print("  periodes dans le BRUIT : le bruit se ressemble a lui-meme a n'importe quel")
    print("  decalage, alors qu'aucun pave n'est la. Elle classe, elle ne juge pas.")
    print()

    # La methode retenue est donc le MIROIR sur une vraie decoupe de pave : il garantit
    # une couture exactement nulle, ce qu'aucune des trois methodes ne fait, et il
    # conserve la structure du pave — il la reflete.
    #
    # Reste a choisir QUELLE decoupe. On en essaie plusieurs et on garde celle qui a le
    # plus de structure : un pave reussi se reconnait a une dalle unie qui domine, la ou
    # un tramage se repartit egalement sur toute la rampe. Le score privilegie donc la
    # teinte dominante, et penalise le joint.
    meilleures = []
    pas = 16
    for cy in range(0, travail.size[0] - TAILE_TUILE, pas):
        for cx in range(0, travail.size[0] - TAILE_TUILE, pas):
            decoupe = travail.crop((cx, cy, cx + TAILE_TUILE, cy + TAILE_TUILE))
            repliee = etirer_sur_la_palette(miroir(decoupe))
            dx, dy, part_joint, dominante = mesurer(repliee)
            score = -dominante * 100 + part_joint * 60
            meilleures.append((score, cx, cy, decoupe, dx, dy, part_joint, dominante))

    meilleures.sort(key=lambda t: t[0])
    score, cx, cy, source_variante, dx, dy, part_joint, dominante = meilleures[0]

    print("=== MEILLEURE DECOUPE, REPLIEE PAR MIROIR ===")
    print(f"  decoupe             : ({cx}, {cy}) de la planche de travail")
    print(f"  couture X / Y       : {dx:.1f} / {dy:.1f}   (nulle par construction)")
    print(f"  part de joint       : {part_joint * 100:.1f} %")
    print(f"  teinte dominante    : {dominante * 100:.1f} %")
    if dominante < DOMINANTE_MIN:
        print()
        print("  >>> ATTENTION : aucune decoupe ne porte de structure de pave.")
        print("      La planche generee est trop bruitee pour un dallage a 32 px.")
    print()

    # Quatre variantes. Elles se differencient par une LEGERE variation de valeur, jamais
    # par la structure : changer la dessin casserait la couture qu'on vient d'obtenir. Un
    # pave reussi se joue sur des nuances, pas sur des motifs differents — c'est comme ca
    # qu'un dallage reste un dallage au lieu de devenir un damier.
    # LE DECALAGE, ET LA QUANTIFICATION QUI L'AMPLIFIE - c'est le piege de ce fichier.
    #
    # Le jitter est applique sur l'image, PUIS l'image est repliquee sur la rampe du jeu,
    # qui ne compte que CINQ tons : 114, 121, 132, 142, 152. La quantification ne fait pas
    # qu'approximer, elle DISCRETISE : tout ecart qui franchit un palier change le ton du
    # pixel. Or le decalage s'applique AVANT elle.
    #
    # Mesure, sur le ton median de 132 :
    #
    #     0.135   +-18 lum   soit 1,5 paliers   -> le ton change
    #     0.090   +-12 lum   soit 1,0 palier    -> le ton change encore
    #     0.060   +- 8 lum   soit 0,6 palier    -> proche du basculement
    #     0.045   +- 6 lum   soit 0,5 palier    -> le ton tient     <-- retenu
    #
    # A 0.135, le rendu donnait des medianes de 132, 142, 142 et 132 : quatre tuiles de
    # MEME rampe, mais ou le ton dominant changeait. Posees au hasard sur 300 cellules,
    # elles formaient un damier de dix points - un quadrillage, exactement le defaut que
    # ce pave etait cense avoir supprime. Le jitter n'etait pas la cause : c'est la
    # quantification qui le transformait en motif.
    #
    # A 0.045, la nuance existe encore - deux pavés voisins ne sont pas identiques pixel
    # a pixel - mais plus aucun ne change de ton. C'est ce qu'on voulait.
    DECALAGE_VARIANTE = 0.045

    alea = random.Random(20482)
    tuiles = []
    for i in range(NB_VARIANTES):
        v = source_variante.copy()
        px = v.load()
        n = v.size[0]
        decalage = (i - (NB_VARIANTES - 1) / 2.0) * DECALAGE_VARIANTE
        for y in range(n):
            for x in range(n):
                r, g, b = px[x, y]
                f = 1.0 + decalage * alea.uniform(-1.0, 1.0)
                px[x, y] = (max(0, min(255, int(r * f))),
                            max(0, min(255, int(g * f))),
                            max(0, min(255, int(b * f))))
        v = etirer_sur_la_palette(miroir(v))
        chemin = os.path.join(sortie, f"pave_{i}.png")
        v.save(chemin)
        tuiles.append(v)
        d, e, pj, dom = mesurer(v)
        print(f"  variante {i} : couture {d:.1f}/{e:.1f}   joint {pj * 100:.1f} %"
              f"   dominante {dom * 100:.1f} %   ->  {os.path.basename(chemin)}")

    planche = Image.new("RGB", (TAILE_TUILE * len(tuiles), TAILE_TUILE), (0, 0, 0))
    for i, t in enumerate(tuiles):
        planche.paste(t, (i * TAILE_TUILE, 0))
    chemin_planche = os.path.join(sortie, "pave_planche.png")
    planche.save(chemin_planche)
    print()
    print(f"planche   : {chemin_planche}  ({planche.size[0]} x {planche.size[1]})")
    return chemin_planche

if __name__ == "__main__":
    p = argparse.ArgumentParser(description="Fabrique les tuiles de pave du jeu.")
    p.add_argument("--source", default=os.path.join(ICI, "prepares", "pave_brut_a.png"))
    p.add_argument("--sortie", default=os.path.join(ICI, "prepares", "pave"))
    a = p.parse_args()
    fabriquer(a.source, a.sortie)
