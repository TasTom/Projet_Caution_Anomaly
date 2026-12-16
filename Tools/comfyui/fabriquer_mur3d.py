#!/usr/bin/env python3
"""
Fabrique un mur de 3 CELLULES DE HAUT, en 2.5D, avec son ombre.

LE CHANGEMENT DE GEOMETRIE, et pourquoi une seule tuile ne suffisait plus.

Jusqu'ici le mur tenait dans UNE cellule : trois quarts de couronnement, un quart de face.
C'est un mur aplati — on ne voit que le dessus, et la face est une bande collee en bas.
L'auteur demande un mur de 3 tuiles de haut : la face doit alors etre aussi haute que le
mur est épais en profondeur, et le couronnement doit flotter 2 cellules au-dessus du sol.

Une seule image ne suffit donc plus a decrire ce volume. Il en faut DEUX par mur, empilees
sur la meme colonne de cellules :

    y +2  ....  +#######+     <- couronnement, vu du ciel
                  |||||||         2 cellules de FACE entre les deux
    y +1  ....  +#######+
                  |||||||         la face est la projection verticale du mur :
    y    ....  +#######+          3 cellules de haut vues de haut = 3 cellules de face

    ===== sol =====  y    ......  le sol, ou le joueur marche

C'est la projection 2.5D : ce qu'on voit de la face est la HAUTEUR du mur, pas sa
profondeur. Un mur de 3 unites de haut occupe 3 cellules a l'ecran.

ET LA CONSQUENCE TECHNIQUE, qu'il faut dire parce qu'elle est invisible :

    Unity dessine les tuiles d'un Tilemap dans l'ordre de leur Y croissant. La cellule
    de sol en y=4 est donc dessinee APRÈS celle de y=3, et par-dessus.

Un mur de 3 cellules pose en y=3 deborde jusqu'a y=5. Les cellules de sol qu'il recouvre
sont en y=4 et y=5 — donc DESSUS. Le sol masquerait le mur.

Il faut donc un SECOND Tilemap, dessine apres le sol, sur un calque de tri superieur. Le
projet en a un : « Mur », juste au-dessus de « Sol ». C'est fait pour ca.

Ce que produit ce fichier, en tout :

    4 pieces de mur, 32 x 96 px  (3 cellules de haut)
    3 pieces d'ombre, degradees  (forte, moyenne, faible)
"""

import argparse
import os
import random
import sys

from PIL import Image

ICI = os.path.dirname(os.path.abspath(__file__))

TAILE = 32
HAUTEUR_CELULES = 3
HAUTEUR = TAILE * HAUTEUR_CELULES          # 96 px

# Le couronnement occupe la cellule du HAUT, la face les deux du bas.
# C'est le rapport de la projection : on voit le dessus sur une cellule, et la face sur
# les deux qui restent.
LIGNE_COURONNEMENT = TAILE                 # y 64..95
LIGNE_FACE = TAILE * 2                     # y  0..63

RAMPE = [
    (78, 71, 60),
    (104, 96, 82),
    (126, 120, 106),
    (150, 143, 128),
    (172, 166, 150),
]

# LA LUMIÈRE ZÉNITHALE, ET CE QU'ELLE IMPOSE — c'est la regle qui a ete respectee de
# travers une premiere fois.
#
# En 2.5D, lumiere venue du dessus :
#
#     le DESSUS est eclairé  -> valeur CLAIRE
#     la FACE est a l'ombre  -> valeur SOMBRE, et elle s'assombrit vers le bas
#
# La premiere version projetait les deux sur la MEME rampe, et le resultat mesure etait
#
#     couronnement  59      <- SOMBRE
#     face haute    119      <- CLAIRE
#     face au sol   125
#
# C'est l'inverse exact, et ca se voyait a l'oeil : le mur se lisait comme un mur plat de
# trois briques, sans volume. Le dessus doit etre le plus clair de toute la piece — c'est
# Le dessus doit etre le plus clair de toute la piece — c'est lui qui recoit la
# lumiere, et c'est cette clarte qui dit au joueur « on voit d'en haut ».
#
# 1.25 n'est pas un gout : c'est l'ecart mesure qui manquait. Le pave median est a
# 137, le couronnement sortait a 124. Il fallait retrouver au moins une vingtaine
# de points d'ecart, et x1.25 les donne (158). Voir l'application, plus bas.
COEF_COURONNEMENT = 1.25
COEF_FACE_HAUTE = 0.72
COEF_FACE_BASSE = 0.52

# La ligne de separation, entre le couronnement et la face. Elle est ce qui fait
# comprendre ou passe l'arête du mur : sans elle, les deux zones se fondent et le mur
# redevient un aplat de trois cases.
LIGNE_ARETE = 3        # pixels de la couleur la plus sombre de la rampe

# L'ombre : trois pieces, de la plus forte a la plus faible. Un degrade est indispensable
# — une ombre d'intensite uniforme sur 3 cellules se lit comme une bande posee, pas comme
# une projection.
OMBRES = [(0.42, 0.62), (0.24, 0.75), (0.10, 0.88)]   # (alpha, luminance du noir)


def lum(c):
    return 0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2]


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

    # Meme piege que dans `miroir_x`, et meme raison : boucler sur la LARGEUR ne
    # parcourt que la moitie haute d'une image rectangulaire. Sur la face du mur — 32 x 64
    # — les 32 lignes du bas restaient noires, et l'etirement ne les voyait meme pas dans
    # son calcul de minimum et de maximum. C'est ce qui donnait un profil « face basse : 0 ».
    for y in range(hauteur):
        for x in range(largeur):
            v = (lum(px[x, y]) - lo_i) / etendue
            e = lo_r + v * (hi_r - lo_r)
            i = min(range(len(rampe)), key=lambda k: abs(lums_r[k] - e))
            ps[x, y] = rampe[i]
    return out


def miroir_x(im):
    """Replie sur l'axe vertical : la couture horizontale devient nulle par construction."""
    px = im.load()
    largeur, hauteur = im.size
    out = Image.new("RGB", im.size)
    ps = out.load()

    # LA BOUCLE VA SUR LA HAUTEUR, PAS SUR LA LARDEUR. C'etait le bug, et il etait
    # silencieux : la fonction borlait par `n = im.size[0]`, donc elle ne parcourait que
    # les 32 premieres lignes d'une image de 64 — et la moitie basse restait NOIRE. Sur
    # une image carree 32x32, le defaut ne se voyait jamais ; il n'apparait qu'a la
    # premiere image rectangulaire, c'est-a-dire des la face du mur.
    for y in range(hauteur):
        for x in range(largeur):
            ps[x, y] = px[min(x, largeur - 1 - x), y]
    return out


def lignes_de_lum(im):
    px = im.load()
    n = im.size[0]
    return [sum(lum(px[x, y]) for x in range(n)) / n for y in range(n)]


def choisir_coupe(planche, taille, prefixe=""):
    """La zone la plus UNIFORME : l'ecart-type des lignes le plus faible."""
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
    print(f"  {prefixe}meilleure coupe : ({cx}, {cy})   uniformite {var:.1f}")
    return cx, cy


def reduire_par_paliers(im, largeur, hauteur, palier=2):
    """
    Reduit une image par paliers de `palier` au plus, jamais plus d'un coup.

    WHY. PIL echantillonne une boite de moyenne. Reduire de 300 px a 64 px en une passe
    donne une boite de 4,7 px de cote, et le reducteur inclut des pixels du bord de la
    zone — dont certains sont hors du motif. Le resultat etait une derniere ligne entierement
    NOIRE : seize pixels perdus en bas du mur, sans aucune erreur levee.

    Par paliers de 2, chaque boite ne preleve que du voisinage immediat, et le probleme
    disparait. C'est lent — une reduction de 300 a 64 demande huit passes — mais ce
    script tourne une fois, et sa correction ne demande pas d'explication a personne.
    """
    while im.size[0] > largeur or im.size[1] > hauteur:
        w = max(largeur, im.size[0] // palier)
        h = max(hauteur, im.size[1] // palier)
        im = im.resize((w, h), Image.BOX)
    return im


def fabriquer_mur(chemin_dessus, chemin_face, sortie, nb=4):
    print("=== MUR 2.5D — 3 CELLULES DE HAUT ===")
    print()

    if not os.path.isfile(chemin_dessus):
        raise SystemExit(f"Planche « dessus » introuvable : {chemin_dessus}")
    if not os.path.isfile(chemin_face):
        raise SystemExit(f"Planche « face » introuvable : {chemin_face}")

    planche_dessus = Image.open(chemin_dessus).convert("RGB")
    planche_face = Image.open(chemin_face).convert("RGB")

    cx_d, cy_d = choisir_coupe(planche_dessus, 400, "couronnement : ")
    cx_f, cy_f = choisir_coupe(planche_face, 300, "face          : ")
    print()

    # --- le couronnement : une cellule, tel quel -----------------------------
    couronne = planche_dessus.crop((cx_d, cy_d, cx_d + 400, cy_d + 400))
    couronne = reduire_par_paliers(couronne, TAILE, TAILE)
    couronne = etirer(miroir_x(couronne))

    # LE COEFFICIENT DU COURONNEMENT, ET LE FAIT QU'IL N'ETAIT JAMAIS APPLIQUE.
    #
    # `COEF_COURONNEMENT` etait declare a 1.00 — c'est-a-dire neutralise — et n'etait
    # utilise nulle part. Le couronnement sortait donc de `etirer()` a la valeur
    # BRUTE de la rampe, autour de 124. C'est la que le mur se lisait mal, et la
    # cause n'etait pas la texture : c'etait l'absence du reglage.
    #
    # Mesure au 2026-09-27, sur les tuiles installees :
    #
    #     couronnement du mur    124
    #     pave du camp          132 / 142
    #     rendu a l'ecran         112   (les lignes d'arete l'abaissent encore)
    #
    # Le dessus d'un mur est une surface HORIZONTALE, surelevee : elle recoit plus de
    # lumiere que le sol, et son role est precisement de dire au joueur « on voit
    # d'en haut ». A 124, il etait PLUS SOMBRE que le pave — le mur se lisait comme un
    # fosse, ce qui est l'inverse exact de l'effet vise. La regle ecrite plus haut
    # dans ce fichier etait donc vraie, et le code ne la respectait pas.
    #
    # On applique le coefficient APRES `etirer`, comme la face. C'est le meme
    # procede sur les deux zones, et il a un avantage : les cinq tons de la rampe
    # sont mis a l'echelle dans leur ordre, donc le contraste interne du
    # couronnement est conserve. x1.25 donne 98 / 130 / 158 / 188 / 215, une mediane
    # de 158 — soit 21 points au-dessus du pave.
    px = couronne.load()
    for y in range(TAILE):
        for x in range(TAILE):
            r, g, b = px[x, y]
            px[x, y] = (min(255, int(r * COEF_COURONNEMENT)),
                        min(255, int(g * COEF_COURONNEMENT)),
                        min(255, int(b * COEF_COURONNEMENT)))

    # --- la face : deux cellules, degradees du haut vers le bas ---------------
    #
    # LE REDIMENSIONNEMENT EN DEUX TEMPS, parce qu'en un seul il produit du noir.
    #
    # Passer directement de 300 px a 64 px de haut donne un facteur de reduction de 4,7
    # sur chaque axe. PIL echantillonne alors les bords de la boite, et la derniere
    # ligne sortait a (0, 0, 0) — 16 lignes noires en bas du mur. Ce n'etait pas la
    # face qui etait sombre, c'etait le reducteur : un bord qui average des pixels de
    # l'exterieur de la zone.
    #
    # On reduit donc par paliers de 2 au plus. Chaque etape reste dans le voisinage
    # immediat, et la ligne du bord ne peut plus Incorporer du hors-zone.
    face = planche_face.crop((cx_f, cy_f, cx_f + 300, cy_f + 300))
    face = reduire_par_paliers(face, TAILE, LIGNE_FACE)
    face = etirer(miroir_x(face))

    px = face.load()
    for y in range(LIGNE_FACE):
        # Le degrade est lineaire sur toute la hauteur de la face : haute en haut, sombre
        # en bas. C'est l'ombre de la lumiere zénithale, et elle est continue — un palier
        # au milieu donnerait deux bandes sans lien entre elles.
        t = y / float(LIGNE_FACE - 1)          # 0 en haut, 1 en bas
        coef = COEF_FACE_HAUTE + (COEF_FACE_BASSE - COEF_FACE_HAUTE) * t
        for x in range(TAILE):
            r, g, b = px[x, y]
            px[x, y] = (int(r * coef), int(g * coef), int(b * coef))

    alea = random.Random(20482)
    pieces = []
    couverts = []

    for i in range(nb):
        # Leger jitter de valeur, pour que deux murs voisins ne soient jamais identiques.
        # Il s'applique AVANT l'assemblage : apres, il faudrait le faire Piece par piece.
        c = couronne.copy()
        f = face.copy()
        for im2 in (c, f):
            p2 = im2.load()
            w, h = im2.size
            for y in range(h):
                for x in range(w):
                    r, g, b = p2[x, y]
                    k = 1.0 + 0.05 * alea.uniform(-1.0, 1.0)
                    p2[x, y] = (min(255, int(r * k)), min(255, int(g * k)), min(255, int(b * k)))

        piece = Image.new("RGB", (TAILE, HAUTEUR))
        piece.paste(c, (0, 0))
        piece.paste(f, (0, TAILE))

        # LA LIGNE D'ARETE, et c'est elle qui fait comprendre le volume.
        #
        # Sans elle, le couronnement clair et la face sombre se touchent par un degrade
        # de pixels, et l'oeil les lit comme UNE zone. Avec elle, l'arête du mur est la
        # ligne la plus sombre de la piece : on voit exactement ou le dessus s'arrete et
        # ou la face commence.
        #
        # Elle est posee sur le BORD BAS du couronnement — la dernière ligne du dessus —
        # et non entre les deux zones, pour qu'elle ne vole pas un pixel a la face.
        arete = RAMPE[0]
        pp = piece.load()
        for y in range(TAILE - LIGNE_ARETE, TAILE):
            for x in range(TAILE):
                # Un degrade sur la largeur, et non une bande uniforme : une arete droite
                # donnerait un trait de scie sur un mur de pierres.
                t = abs(x - TAILE / 2.0) / (TAILE / 2.0)
                k = 1.0 - 0.35 * t
                pp[x, y] = (int(arete[0] * k), int(arete[1] * k), int(arete[2] * k))

        chemin = os.path.join(sortie, f"mur3d_{i}.png")
        piece.save(chemin)
        pieces.append(piece)

        # --- LA VARIANTE COUVERTE, et c'est le masque qui la choisit -----------
        #
        # LE DEFAUT QU'ELLE CORRIGE, mesure sur la capture du camp : dans une course de
        # murs nord-sud, le profil de valeur alternait 137 / 95 / 137 / 95 — clair,
        # sombre, clair, sombre, une fois par cellule.
        #
        # La cause : CHAQUE cellule de mur dessine sa PROPRE face. Or dans une course
        # nord-sud, une seule face doit se voir — celle du mur le plus au SUD. Les autres
        # sont derriere lui, cachees, et une face cachee n'a rien a dessiner.
        #
        # On produit donc une seconde variante, dont la face est TRANSPARENTE et dont il
        # ne reste que le couronnement et son arete. Le poseur choisit l'une ou l'autre
        # selon qu'il y a un mur au sud, ou non.
        #
        # POURQUOI TRANSPARENTE ET NON « PAS DE SPRITE ». Laisser un trou serait plus
        # econome, mais l'ancre du Tilemap place le sprite depuis le BAS : sans sprite,
        # la cellule n'aurait plus de couronnement du tout, et la crete du mur
        # disparaitrait exactement la ou elle est le plus visible. Garder la couronne et
        # creuser la face donne un mur dont la crete est CONTINUE, ce qui est le but.
        couvert = Image.new("RGBA", (TAILE, HAUTEUR), (0, 0, 0, 0))
        couvert.paste(c, (0, 0))
        pco = couvert.load()
        for y in range(TAILE - LIGNE_ARETE, TAILE):
            for x in range(TAILE):
                t = abs(x - TAILE / 2.0) / (TAILE / 2.0)
                k = 1.0 - 0.35 * t
                pco[x, y] = (int(arete[0] * k), int(arete[1] * k), int(arete[2] * k), 255)

        chemin = os.path.join(sortie, f"mur3d_couvert_{i}.png")
        couvert.save(chemin)
        couverts.append(couvert)

    planche = Image.new("RGB", (TAILE * len(pieces), HAUTEUR), (0, 0, 0))
    for i, p in enumerate(pieces):
        planche.paste(p, (i * TAILE, 0))
    chemin = os.path.join(sortie, "mur3d_planche.png")
    planche.save(chemin)

    # La planche des variantes couvertes, sur damier pour que la transparence se voie.
    damier = Image.new("RGB", (TAILE * len(couverts), HAUTEUR), (0, 0, 0))
    for i, p in enumerate(couverts):
        for by in range(HAUTEUR // 8):
            for bx in range(TAILE // 8):
                clair = (bx + by) % 2 == 0
                c = (90, 90, 90) if clair else (60, 60, 60)
                for yy in range(by * 8, by * 8 + 8):
                    for xx in range(bx * 8, bx * 8 + 8):
                        damier.putpixel((i * TAILE + xx, yy), c)
        damier.paste(p, (i * TAILE, 0), p)
    chemin_couvert = os.path.join(sortie, "mur3d_couvert_planche.png")
    damier.save(chemin_couvert)

    # --- la mesure de reference ----------------------------------------------
    #
    # ATTENTION A L'ORIENTATION. PIL travaille avec l'origine en haut a gauche, et
    # `GetPixel`-equivalent aussi : la ligne y=0 est le HAUT de l'image. Le profil se lit
    # donc de haut en bas par y croissant.
    #
    # La premiere version mesurait « le bas de la face » avec une tranche centree sur
    # y=0..16 — c'est-a-dire le HAUT de l'image, la partie la plus CLAIRE. Elle concluait
    # donc que le bas de la face etait plus clair que la face haute, et signalait un
    # profil inverse alors que l'image etait parfaitement correcte. La mesure, pas
    # l'image, etait fausse.
    px = pieces[0].load()

    def moyenne(y0, y1):
        t = 0.0
        n = 0
        for y in range(y0, y1):
            for x in range(TAILE):
                t += lum(px[x, y])
                n += 1
        return t / n

    couronne = moyenne(0, TAILE)                                  # y   0..31  : le dessus
    face_haut = moyenne(TAILE, TAILE + TAILE // 2)                # y  32..47  : face haute
    face_bas = moyenne(HAUTEUR - TAILE // 2, HAUTEUR)             # y  80..95  : face au sol

    print(f"  planche : {chemin}  ({planche.size[0]} x {planche.size[1]})")
    print()
    print("  === PROFIL DE VALEUR, de haut en bas (y croissant) ===")
    print(f"    DESSUS    (y  0-31)  : {couronne:3.0f}   <- eclaire par la lumiere zenithale")
    print(f"    face haute(y 32-47)  : {face_haut:3.0f}   <- sous l'arete, deja a l'ombre")
    print(f"    face bas  (y 80-95)  : {face_bas:3.0f}   <- au contact du sol")
    print()

    # Les trois paliers doivent etre decroissants : c'est la signature du volume.
    if couronne > face_haut > face_bas:
        print("  Les trois paliers sont decroissants : VOLUME correct.")
    else:
        print("  !!! LE PROFIL N'EST PAS DECROISSANT.")
        print("      Le dessus doit etre le plus clair, la face doit s'assombrir")
        print("      vers le bas. Sans cela, le mur se lit comme un aplat de 3 cases.")

    # --- le controle des deux variantes, et il est indispensable -----------------
    #
    # Une variante couverte dont la face ne serait pas ENTIEREMENT transparente
    # laisserait une bande sombre a chaque cellule, c'est-a-dire exactement le defaut
    # qu'elle est censée supprimer. On compte donc les pixels opaques de la zone de face,
    # et on exige ZERO.
    pc = couverts[0].load()
    opaques = sum(1 for y in range(TAILE, HAUTEUR) for x in range(TAILE)
                  if pc[x, y][3] > 8)

    print()
    print("  === VARIANTES COUVERTES ===")
    print(f"    pixels opaques dans la zone de face : {opaques} / {TAILE * (HAUTEUR - TAILE)}")
    if opaques == 0:
        print("    -> la face est entierement transparente : le masque peut choisir.")
    else:
        print("    !!! IL RESTE DES PIXELS DE FACE. Le defaut d'alternance subsistera.")
    print(f"    planche : {chemin_couvert}")
    print()
    print("  Le poseur choisit : face visible s'il n'y a PAS de mur au sud,")
    print("  couronne seule s'il y en a un. Dans une course nord-sud, une seule")
    print("  face se voit donc — celle du mur le plus au sud, qui est devant.")

    return chemin


def fabriquer_ombres(sortie):
    """Trois pieces d'ombre, de la plus forte a la plus faible."""
    print()
    print("=== OMBRE PORTEE, degradee ===")
    for i, (alpha, noir) in enumerate(OMBRES):
        im = Image.new("RGBA", (TAILE, TAILE), (int(14 * noir), int(14 * noir), int(24 * noir), int(alpha * 255)))
        chemin = os.path.join(sortie, f"ombre3d_{i}.png")
        im.save(chemin)
        print(f"  ombre_{i} : alpha {alpha * 100:3.0f} %   -> {os.path.basename(chemin)}")
    print()
    print("  Trois intensites et non une seule : une ombre uniforme sur trois cellules")
    print("  se lit comme une bande posee sur le sol, pas comme une projection.")


if __name__ == "__main__":
    p = argparse.ArgumentParser(description="Fabrique le mur 2.5D de 3 cellules de haut.")
    p.add_argument("--dessus", default=os.path.join(ICI, "prepares", "mur_dessus_brut.png"))
    p.add_argument("--face", default=os.path.join(ICI, "prepares", "mur_face_brut.png"))
    p.add_argument("--sortie", default=os.path.join(ICI, "prepares", "mur3d"))
    a = p.parse_args()

    if not os.path.isdir(a.sortie):
        os.makedirs(a.sortie)

    fabriquer_mur(a.dessus, a.face, a.sortie)
    fabriquer_ombres(a.sortie)
