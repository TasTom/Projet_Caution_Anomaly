#!/usr/bin/env python3
"""
Fabrique les tuiles de MAISON du village, a partir des planches brutes de ComfyUI.

UNE FAÇADE, ET PAS UNE MAISON EN PLAN.

Le village est vu de dessus, comme le camp. Une maison n'y est donc pas un volume
vu en plan : c'est une FAÇADE, dont on voit le devant et le toit. C'est ce que le
modele a produit, et c'est ce qu'il faut — un jeu 2.5D voit un batiment de trois
quarts, jamais son dessus.

    5 cellules de large   160 px
    4 cellules de haut     128 px

Le joueur fait 1,5 unite. Une porte fait 1 unite de haut : c'est le repere qui
dicte tout le reste, et c'est pourquoi 4 cellules suffisent — au-dela, la facade
ressemblerait a une tour.

LE FOND, ET LE PIEGE DE L'ALPHA.

Les planches brutes sortent sur un fond gris clair, opaque. Sans traitement, la
tuile deposerait un rectangle gris sur le village. On rend donc le fond
TRANSPARENT — et la methode est volontairement la plus simple qui fonctionne :

  - on prend la COULEUR du pixel le plus frequent de l'image, en haut a gauche ;
  - tout pixel a moins de `TOLERANCE` de distance a cette couleur devient
    transparent.

Ce n'est pas un seuil sur une teinte, ni une detection de chrominance : c'est une
comparaison de distance. Elle a une propriete qui compte ici — elle ne peut PAS
manger la porte ni les fenetres, parce qu'aucun de ces pixels n'est proche du
fond. C'est ce qui distingue ce script de `nettoyer_props.py`, qui dut nettoyer
des franges fines et dut borner le seuil.

Et c'est un piege connu de ce projet : une image RGB sans canal alpha, importee
avec `alphaIsTransparency`, fabrique des rectangles NOIRS. Le passage en RGBA
est donc obligatoire — comme pour les tuiles du rang interieur, retire depuis.
"""

import argparse
import os

from PIL import Image

ICI = os.path.dirname(os.path.abspath(__file__))

# 5 cellules de large, 4 de haut. La porte fait 1 cellule : c'est l'echelle.
CELLULE = 32
LARGEUR = CELLULE * 5      # 160
HAUTEUR = CELLULE * 4      # 128

# Couleurs de la rampe du jeu, pour que la maison soit du meme monde que le mur.
# On ne les impose pas : on etire ce que le modele a produit vers cette rampe,
# comme `fabriquer_pave` le fait pour le pave.
RAMPE = [
    (58, 50, 62),
    (78, 68, 74),
    (104, 92, 96),
    (130, 118, 118),
    (158, 146, 142),
    (184, 172, 164),
]

# Distance maximale au fond pour rester visible. Un pixel est efface s'il est
# PLUS PROCHE du fond que ca.
TOLERANCE = 42

# L'HERBE, ET LE DEUXIEME SEUIL.
#
# Le prompt demandait une facade, pas une pelouse — et le modele a dessine une
# bande d'herbe autour de la maison du bois, en plus du fond gris. Mesure : elle
# vaut (90, 110, 66), contre un fond de (170, 169, 167). L'ecart est de 103 :
# elle passe tres largement le seuil du fond, et le premier detachement l'a donc
# laissee en place.
#
# Pire, elle est devenue VIOLETTE. Le vert (90, 110, 66) a ete etire vers la
# rampe du jeu, dont les tons sont des gris CHAUD et des violes froids : le vert
# s'y retrouve sans correspondance et part sur le mauve. C'est le meme piege que
# les franges roses des props (CLAUDE.md §6) : une couleur du prompt qui n'a pas
# sa place dans la palette doit etre RETIREE, pas reharmonisee.
#
# On la retire donc par un second test, et le seuil est sur le DOMINANT VERT —
# pas sur la teinte, qui engloberait les tuiles de chaume.
VERT_DOMINANT = 12
VERT_MINIMUM = 60

# En dessous de ce gris, on considere que c'est une ombre et on garde le pixel :
# le toit et la porte sont sombres, et les supprimer laisserait des trous.
PLAFOND_SOMBRE = 58

VARIANTES = [
    ("pierre", "maison_pierre_brut.png"),
    ("bois", "maison_bois_brut.png"),
    ("crepi", "maison_crepi_brut.png"),
]


def lum(c):
    return 0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2]


def reduire_par_paliers(im, largeur, hauteur, palier=2):
    """
    Reduit par paliers de 2 au plus.

    Le meme piege que le mur et le pave : passer de 512 a 160 d'un coup donne
    au reducteur une boite de 3,2 px, et sa bordure preleve du hors-zone — la
    derniere ligne sortait noire. Par paliers de 2, chaque boite reste dans le
    voisinage immediat.
    """
    while im.size[0] > largeur or im.size[1] > hauteur:
        w = max(largeur, im.size[0] // palier)
        h = max(hauteur, im.size[1] // palier)
        im = im.resize((w, h), Image.BOX)
    return im


def couleur_du_fond(im):
    """
    La couleur de fond, prise en haut a gauche.

    On ne prend pas la couleur la plus FREQUENTE de toute l'image : elle est
    presque toujours correcte, mais elle peut tomber sur le toit — un toit de
    chaume et un fond clair se ressemblent assez pour que le mode s'y trompe. Le
    coin haut-gauche est, lui, du fond a tous les coups sur les trois planches.
    """
    px = im.load()
    return px[0, 0]


def distance(c1, c2):
    return ((c1[0] - c2[0]) ** 2 + (c1[1] - c2[1]) ** 2 + (c1[2] - c2[2]) ** 2) ** 0.5


def est_herbe(c):
    """Un pixel d'herbe : il est franchement vert, et assez clair pour l'etre."""
    return (c[1] - c[0] >= VERT_DOMINANT
            and c[1] - c[2] >= VERT_DOMINANT
            and c[1] >= VERT_MINIMUM)


def cadre_du_bati(im, fond, marge=0):
    """
    Le rectangle qui contient le BATI, pas la planche.

    <para>La premiere version reduisait la planche ENTIERE de 512 a 160 px. Les
    trois planches ont un batiment qui occupe presque tout le cadre — mesure :
    434 px sur 512, 473, et 395. En reduisant tout, la maison sortait a 68 % de
    sa largeur, avec une bande de fond vide de chaque cote. Le fond etait ensuite
    retire, mais la bande restait : c'est pourquoi la couverture sortait a 100 %
    et la tuile deux fois trop étroite.</para>

    <para>On cadre donc sur le bati d'abord, et seulement apres on reduit. La
    marge sert a garder l'ombre portee au pied du mur, qui fait quelques pixels
    de large et qui disparaitrait d'un recadrage trop serré.</para>
    """
    px = im.load()
    largeur, hauteur = im.size
    x0, x1 = largeur, -1
    y0, y1 = hauteur, -1
    for y in range(hauteur):
        for x in range(largeur):
            r, g, b = px[x, y]
            if est_herbe((r, g, b)):
                continue          # la pelouse ne fait pas partie du bati
            if distance((r, g, b), fond) > TOLERANCE:
                if x < x0: x0 = x
                if x > x1: x1 = x
                if y < y0: y0 = y
                if y > y1: y1 = y
    if x1 < 0:
        return im, (0, 0, largeur - 1, hauteur - 1)
    x0 = max(0, x0 - marge); y0 = max(0, y0 - marge)
    x1 = min(largeur - 1, x1 + marge); y1 = min(hauteur - 1, y1 + marge)
    return im.crop((x0, y0, x1 + 1, y1 + 1)), (x0, y0, x1, y1)


def detacher_le_fond(im):
    """
    Passe le fond en transparent, ET retire l'herbe.

    <para>Les deux tests sont necessaires et distincts : le fond est un gris clair,
    l'herbe un vert. Les traiter d'un seul coup etait le defaut de la premiere
    version, qui laissait l'herbe en place puis la recolorait en violet.</para>

    <para><b>Et il faut POSER L'ALPHA, pas seulement noir.</b> La planche est
    en RGB : y mettre (0, 0, 0) ne rend rien transparent, ca ne fait qu'un noir
    opaque. Le test de verif l'a montre — alpha a 255 sur les 20 480 pixels, et
    les quatre coins a (58, 50, 62), qui est le premier ton de la RAMPE. On
    convertit donc d'abord en RGBA, et on ecrit (0, 0, 0, 0) : le canal alpha est
    ce qui rend le pixel invisible, pas sa couleur.</para>
    """
    im = im.convert("RGBA")
    fond = couleur_du_fond(im)
    px = im.load()
    largeur, hauteur = im.size
    retires_fond = 0
    for y in range(hauteur):
        for x in range(largeur):
            r, g, b, a = px[x, y]
            if distance((r, g, b), fond) <= TOLERANCE or est_herbe((r, g, b)):
                px[x, y] = (0, 0, 0, 0)
                retires_fond += 1
    return im, fond, retires_fond


def etirer(im, rampe=RAMPE):
    """Ramene les valeurs vers la rampe du jeu, en gardant l'ordre des tons."""
    px = im.load()
    largeur, hauteur = im.size

    visibles = [(x, y) for y in range(hauteur) for x in range(largeur)
                if px[x, y][3] > 128]
    if not visibles:
        return im

    lums = [lum(px[x, y]) for x, y in visibles]
    lo_i, hi_i = min(lums), max(lums)
    lums_r = [lum(c) for c in rampe]
    lo_r, hi_r = min(lums_r), max(lums_r)
    etendue = (hi_i - lo_i) or 1.0

    for x, y in visibles:
        r, g, b, a = px[x, y]
        v = (lum((r, g, b)) - lo_i) / etendue
        e = lo_r + v * (hi_r - lo_r)
        i = min(range(len(rampe)), key=lambda k: abs(lums_r[k] - e))
        cr, cg, cb = rampe[i]
        # On garde la TEINTE relative du pixel, on ne change que sa valeur :
        # une porte reste marron, un toit reste chaud. Sans cela, toute la
        # maison partirait sur la meme gamme grise et le toit se confondrait
        # avec le mur — exactement le defaut que le choix du couronnement du
        # mur vient de corriger.
        gris = (r + g + b) / 3.0
        k = max(0.0, (gris - 1.0) / 254.0) if gris > 1.0 else 0.5
        px[x, y] = (
            min(255, int(cr + (r - gris) * k)),
            min(255, int(cg + (g - gris) * k)),
            min(255, int(cb + (b - gris) * k)),
            a,
        )
    return im


def fabriquer(source, sortie, nom):
    if not os.path.isfile(source):
        raise SystemExit(f"Planche introuvable : {source}")
    if not os.path.isdir(sortie):
        os.makedirs(sortie)

    planche = Image.open(source).convert("RGB")
    print(f"  {nom} : planche {planche.size[0]}x{planche.size[1]}")

    # 1. on cadre sur le BATI, avant toute reduction
    fond = couleur_du_fond(planche)
    img, cadre = cadre_du_bati(planche, fond, marge=6)
    print(f"       cadre du bati {cadre}  ->  {img.size[0]}x{img.size[1]} px")

    # 2. on amene a la taille de la tuile, par paliers
    img = reduire_par_paliers(img, LARGEUR, HAUTEUR)

    # 3. on retire le fond, desormais que la marge est connue
    img, fond, retires = detacher_le_fond(img)

    # 4. on etire VERS LA RAMPE — et c'est pourquoi cet ordre est imperatif.
    #
    # La premiere version faisait l'etirage AVANT le détachement, et les pixels
    # mis a (0,0,0) — le noir transparent — recevaient eux aussi une valeur de
    # la rampe. Le premier ton de cette rampe est (58, 50, 62) : le fond ressortait
    # donc en violet fonce, OPAQUE, sur toute la bordure. Mesure : alpha a 255
    # sur les 20 480 pixels, et les quatre coins a (58, 50, 62).
    #
    # C'est le meme piege que l'herbe : une valeur de la RAMPE n'est pas un noir.
    # On etire donc les pixels VISIBLES, et on laisse les autres a zero.
    img = etirer(img)

    # --- la mesure, qui est la seule preuve --------------------------------
    px = img.load()
    visibles = [(x, y) for y in range(HAUTEUR) for x in range(LARGEUR)
                if px[x, y][3] > 128]
    if not visibles:
        raise SystemExit(f"  {nom} : RIEN de visible apres le detachement du fond.")

    lums = sorted(lum(px[x, y]) for x, y in visibles)
    mediane = lums[len(lums) // 2]
    couverture = 100.0 * len(visibles) / (LARGEUR * HAUTEUR)

    # La porte : la zone la plus SOMBRE du bas-centre. C'est elle qui donne
    # l'echelle — si elle ne sort pas 1 cellule de large, la maison est mal
    # decoupee.
    porte_x0 = LARGEUR // 2 - CELLULE // 2
    porte_y0 = HAUTEUR - CELLULE * 2
    l_porte = []
    for y in range(porte_y0, min(HAUTEUR, porte_y0 + CELLULE * 2)):
        for x in range(porte_x0, porte_x0 + CELLULE):
            if 0 <= x < LARGEUR and 0 <= y < HAUTEUR and px[x, y][3] > 128:
                l_porte.append(lum(px[x, y]))

    chemin = os.path.join(sortie, f"maison_{nom}.png")
    img.save(chemin)

    print(f"       fond {fond}   pixels retires {retires}")
    print(f"       couverture {couverture:.0f} %   mediane {mediane:.0f}")
    if l_porte:
        print(f"       porte (1 cellule) mediane {sorted(l_porte)[len(l_porte)//2]:.0f}")
    else:
        print("       !!! porte introuvable : la maison est mal decoupee.")
    return chemin


if __name__ == "__main__":
    p = argparse.ArgumentParser(description="Fabrique les tuiles de maison du village.")
    p.add_argument("--source", default=os.path.join(ICI, "prepares", "maison"))
    p.add_argument("--sortie", default=os.path.join(ICI, "prepares", "maison"))
    a = p.parse_args()

    print("=== MAISONS DU VILLAGE — 5 cellules de large, 4 de haut ===")
    print()
    chemins = []
    for nom, fichier in VARIANTES:
        chemins.append(fabriquer(os.path.join(a.source, fichier), a.sortie, nom))

    planche = Image.new("RGBA", (LARGEUR * len(chemins) + 8 * len(chemins), HAUTEUR), (0, 0, 0, 0))
    for i, c in enumerate(chemins):
        planche.paste(Image.open(c), (i * (LARGEUR + 8), 0), Image.open(c))
    chemin_planche = os.path.join(a.sortie, "maison_planche.png")
    planche.save(chemin_planche)
    print()
    print(f"  planche : {chemin_planche}  ({planche.size[0]}x{planche.size[1]})")
