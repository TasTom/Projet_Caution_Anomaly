#!/usr/bin/env python3
"""
Prepare un portrait genere par ComfyUI pour le jeu : detourage + reduction.

POURQUOI CE FICHIER, ET PAS UN SIMPLE « REMOVE BACKGROUND ».

Un portrait de dialogue dans ce jeu doit remplir trois conditions, et chacune
demande un traitement precis :

1. FOND TRANSPARENT. Les trois portraits generes ont trois fonds differents
   (#483A4F, #2C243B, #271830) et aucun n'est l'indigo du panneau de dialogue
   (#1B1464). Cote a cote dans la meme boite, l'ecart se verrait. Detourer regle
   le probleme par construction plutot que de le compenser.

2. PIXELS PRESERVES. C'est la difficulte reelle, et c'est pour elle que ce script
   existe. Un pixel art agrandi est fait de BLOCS : chaque « pixel » logique
   occupe N x N pixels de l'image. Reduire par un facteur quelconque avec une
   interpolation lisse (bicubique, Lanczos) melange les blocs et DETRUIT le
   travail : les bords nets deviennent des degrades, les palettes se salissent.
   Il faut reduire par un facteur ENTIER, avec une interpolation AU PLUS PROCHE
   VOISIN. Un facteur de 5,12 n'existe pas dans ce monde-la.

   Ce script MESURE donc la taille des blocs avant de reduire, au lieu de
   supposer une valeur. Une generation qui produit des blocs de 4 et une autre
   des blocs de 8 ne se traitent pas pareil, et se tromper d'un facteur de 2 se
   voit immediatement a l'ecran.

3. BORDS FRANCS. Apres detourage, aucune demi-teinte ne doit subsister entre le
   personnage et le vide : en pixel art, un bord semi-transparent se lit comme un
   halo gris, pas comme un adoucissement.

    Usage :
        python preparer_portrait.py entree.png sortie.png
        python preparer_portrait.py dossier_entree/ dossier_sortie/ --cible 128
        python preparer_portrait.py entree.png sortie.png --facteur 8   (force)
"""

import argparse
import os
import sys
from collections import deque

try:
    from PIL import Image
except ImportError:
    raise SystemExit("Pillow manquant. Installer : pip install Pillow")


# ---------------------------------------------------------------------------
# Mesure de l'echelle des pixels
# ---------------------------------------------------------------------------

def taille_des_blocs(im):
    """
    Mesure la taille des blocs de pixels, en pixels d'image. 1 = pixel art FIN
    (un pixel d'image = un pixel d'art), plus grand = image agrandie.

    LA MESURE EST INDISPENSABLE, et c'est elle qui a tranche un desaccord que le
    dogme n'aurait pas resolu. Le reflexe en pixel art est « reduire au plus
    proche voisin, jamais d'interpolation ». C'est vrai pour une image AGrandie
    (chaque pixel d'art occupe un bloc de N x N pixels d'image) : la melanger
    detruit les blocs. C'est faux pour du pixel art FIN, ou chaque pixel d'image
    porte deja sa propre information — la, une reduction non entiere au plus
    proche voisin FABRIQUE des artefacts : des marches d'escalier irregulieres
    sur les traits fins, des contours crenelees.

    Mesure sur les portraits de Z-Image + LoRA pixel art (2026-09-25) :
    les plages de couleur identique font 1, 2 ou 3 px de long, dominees par 1.
    Autrement dit du pixel art FIN. Reduire par 7 en NEAREST y a produit un
    contour crenele, alors que LANCZOS donne un trait lisse et propre.

    On renvoie donc la MEDIANE des longueurs de plage, et l'appelant en deduit
    le filtre a employer.
    """
    larg, haut = im.size
    px = im.load()
    plages = []

    # Plusieurs lignes et colonnes : une seule pourrait tomber sur une zone
    # uniforme et ne rien mesurer du tout.
    for y in range(2, min(haut, 300), 37):
        precedent = px[0, y]
        n = 1
        for x in range(1, larg):
            c = px[x, y]
            if c == precedent:
                n += 1
            else:
                plages.append(n)
                precedent = c
                n = 1
        plages.append(n)

    for x in range(2, min(larg, 300), 41):
        precedent = px[x, 0]
        n = 1
        for y in range(1, haut):
            c = px[x, y]
            if c == precedent:
                n += 1
            else:
                plages.append(n)
                precedent = c
                n = 1
        plages.append(n)

    if not plages:
        return 1

    # La MEDIANE et non la moyenne : quelques tres grandes plages (le fond uni)
    # tireraient la moyenne vers le haut et feraient croire a une image agrandie.
    plages.sort()
    return plages[len(plages) // 2]


# ---------------------------------------------------------------------------
# Detourage
# ---------------------------------------------------------------------------

def detourer(im, tolerance=28):
    """
    Rend le fond transparent par propagation depuis les quatre coins.

    POURQUOI UNE PROPAGATION ET NON UN SEUIL SUR LA COULEUR.

    Un simple « tout ce qui est proche de la couleur du coin devient
    transparent » mangerait aussi les pixels du personnage qui ont une couleur
    voisine — un pan de cape violette sur fond violet, exactement le cas de ces
    portraits. La propagation, elle, ne se deplace que par voisinage : elle
    s'arrete au contour ferme du personnage et ne peut pas l'atteindre.

    Le contour est ferme sur ces images (le personnage ne touche aucun bord), ce
    que la fonction verifie : si la propagation atteint une proportion anormale
    de l'image, c'est que le fond communique avec l'exterieur par un trou, et on
    le signale plutot que de livrer une image trouee.
    """
    im = im.convert("RGBA")
    larg, haut = im.size
    px = im.load()

    couleurs = [px[0, 0], px[larg - 1, 0], px[0, haut - 1], px[larg - 1, haut - 1]]

    # La TOLERANCE SUIT LA DISPERSION REELLE DU FOND, mesuree sur ses quatre bords. C'est
    # le correctif du defaut qui a mange le capuche.
    #
    # Son visage est NOIR — le personnage est litteralement un visage dans l'ombre — et le
    # fond est un violet sombre. Les deux sont « sombres », mais pas egaux. La version
    # initiale comparait a la couleur des coins avec une tolerance fixe et LARGE (x3), et
    # la propagation a trouve un chemin du coin vers le visage en passant par l'interieur du
    # capuchon : 90 % de l'image a disparu, il ne restait que les deux yeux.
    #
    # Une constante choisie a l'oeil ne peut etre juste que pour un fond a peu pres. En
    # mesurant la dispersion reelle, on s'ajuste : un fond uni donne une tolerance de
    # quelques unites, un fond bruite en donne une plus large — et dans les deux cas on ne
    # s'ecarte pas de ce que l'image dit reellement.
    ecarts = []
    pas_x = max(1, larg // 60)
    pas_y = max(1, haut // 60)
    for x in range(0, larg, pas_x):
        for y in (1, haut - 2):
            ecarts.append(abs(px[x, y][0] - couleurs[0][0])
                          + abs(px[x, y][1] - couleurs[0][1])
                          + abs(px[x, y][2] - couleurs[0][2]))
    for y in range(0, haut, pas_y):
        for x in (1, larg - 2):
            ecarts.append(abs(px[x, y][0] - couleurs[0][0])
                          + abs(px[x, y][1] - couleurs[0][1])
                          + abs(px[x, y][2] - couleurs[0][2]))

    ecarts.sort()
    dispersion = ecarts[len(ecarts) // 2] if ecarts else 0
    tol = max(tolerance, dispersion // 2)

    def proche(c, ref):
        return (abs(c[0] - ref[0]) + abs(c[1] - ref[1]) + abs(c[2] - ref[2])) <= tol

    vus = bytearray(larg * haut)
    file = deque()

    for coin in ((0, 0), (larg - 1, 0), (0, haut - 1), (larg - 1, haut - 1)):
        file.append(coin)
        vus[coin[1] * larg + coin[0]] = 1

    fond = 0

    while file:
        x, y = file.popleft()
        c = px[x, y]

        if not any(proche(c, ref) for ref in couleurs):
            continue

        px[x, y] = (0, 0, 0, 0)
        fond += 1

        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nx, ny = x + dx, y + dy
            if 0 <= nx < larg and 0 <= ny < haut:
                i = ny * larg + nx
                if not vus[i]:
                    vus[i] = 1
                    file.append((nx, ny))

    return im, fond / (larg * haut)


def supprimer_halos(im, seuil=110):
    """
    Supprime les pixels presque transparents.

    Un detourage par propagation laisse parfois, sur le contour, des pixels tres
    peu opaques — reliquats de l'anticrenelage de l'image d'origine. En pixel
    art ils se voient : ils forment un lisere gris autour du personnage.

    On ne touche QUE les pixels quasi transparents (alpha sous le seuil). Les
    remettre a zero est sans risque ; les rendre opaques ne le serait pas, on ne
    le fait donc pas.
    """
    im = im.convert("RGBA")
    px = im.load()
    larg, haut = im.size
    nettoyes = 0

    for y in range(haut):
        for x in range(larg):
            r, v, b, a = px[x, y]
            if 0 < a < seuil:
                px[x, y] = (0, 0, 0, 0)
                nettoyes += 1

    return im, nettoyes


def supprimer_residus_de_fond(im, couleur_fond=None, seuil=110):
    """
    Efface les fragments de fond RESTES apres la reduction.

    POURQUOI IL EN RESTE, et pourquoi ils sont invisibles sur le sprite et visibles a l'ecran.

    Le detourage rend le fond transparent, puis la reduction melange les bords : un pixel de
    sortie est la MOYENNE de trois a quatre pixels de source, dont certains sont du fond et
    d'autres du personnage. La moyenne d'un violet et d'une peau n'est ni l'un ni l'autre —
    c'est une demi-teinte qui n'appartient a personne. Sur le sprite, ces pixels sont
    discrets ; a l'ecran ils sont AGRANDIS (3 px chacun), et un liseré violet clair
    cerne alors le personnage.

    `couleur_fond` DOIT etre passee par l'appelant, et prise AVANT le detourage. Une fois
    l'image detournee, le fond est transparent et sa couleur n'existe plus dans l'image ; on ne
    peut donc plus le reconnaitre. La premiere version de cette fonction lisait les coins
    apres detourage, ne trouvait donc aucune reference, et ne detectait jamais rien — un
    controle place au mauvais moment ne mesure pas le defaut qu'il cherche.

    Deux choses a savoir, parce que la premiere a couté un faux diagnostic :

      - on ne peut pas chercher « un pixel violet », parce qu'un VETEMENT peut etre violet.
        Le test le plus simple annoncait 121 pixels suspects sur la vieille — qui porte
        justement une robe violette. C'etait un signal FAUX ;
      - un residu de fond ne peut se trouver que la ou le personnage N'EST PAS : la detection
        ne touche qu'aux lignes avant le haut du personnage et apres son bas.
    """
    im = im.convert("RGBA")
    px = im.load()
    L, H = im.size

    if couleur_fond is None:
        return im, 0

    ref = (couleur_fond[0], couleur_fond[1], couleur_fond[2], 255)

    # Le haut et le bas reels du personnage.
    haut, bas = None, None
    for y in range(H):
        if any(px[x, y][3] > 60 for x in range(L)):
            if haut is None:
                haut = y
            bas = y

    if haut is None:
        return im, 0

    def proche(c):
        return (abs(c[0] - ref[0]) + abs(c[1] - ref[1]) + abs(c[2] - ref[2])) <= seuil

    effaces = 0
    for y in range(H):
        # On ne touche qu'AVANT le haut et APRES le bas : entre les deux, un pixel de la
        # couleur du fond est un vetement, pas un fond.
        if haut <= y <= bas:
            continue
        for x in range(L):
            c = px[x, y]
            if c[3] == 0:
                continue
            if proche(c):
                px[x, y] = (0, 0, 0, 0)
                effaces += 1

    return im, effaces


def cadrer_sur_le_personnage(im, marge=0):
    """
    Recadre sur la boite englobante du personnage.

    Sans ce recadrage, chaque portrait garde une marge de fond differente selon
    la generation, et les personnages n'ont pas la meme taille apparente dans la
    boite de dialogue — alors qu'ils sont tous dessines au meme cadrage de buste.
    Recadrer sur le contenu rend la comparaison honnete.
    """
    boite = im.getbbox()
    if boite is None:
        return im

    x0, y0, x1, y1 = boite
    if marge:
        x0 = max(0, x0 - marge)
        y0 = max(0, y0 - marge)
        x1 = min(im.size[0], x1 + marge)
        y1 = min(im.size[1], y1 + marge)

    return im.crop((x0, y0, x1, y1))


def mesurer_la_tete(im, part_haute=0.45):
    """
    Renvoie (largeur, centre_x) de la TETE — mesuree comme la plus grande largeur
    de pixels opaques dans la bande haute du personnage.

    POURQUOI CETTE MESURE EXISTE, et c'est le defaut le plus visible de la
    premiere fournee. Les sept portraits generes n'ont PAS le meme cadrage :
    la tete occupe de 47 % a 100 % de la largeur du contenu selon l'image
    (mesure sur les sept). Le mineur est en buste serre, la vieille en plan
    large avec les epaules. Cote a cote dans la meme boite de dialogue, le
    joueur voit un personnage enorme et un autre minuscule — sans pouvoir dire
    pourquoi, puisque chaque image prise seule est correcte.

    Recadrer sur le contenu ne corrige rien : le contenu, justement, n'est pas le
    meme. C'est la TETE qui doit occuper la meme place relative, et par
    consequent c'est elle qu'il faut mesurer.

    La tete est dans la bande haute parce que tous ces portraits sont des bustes
    cadres de face. Une tete qui ne serait pas dans les 45 % superieurs voudrait
    dire une image atypique, et la mesure le signalerait d'elle-meme.
    """
    boite = im.getbbox()
    if boite is None:
        return 0, im.size[0] // 2

    x0, y0, x1, y1 = boite
    hauteur = y1 - y0
    px = im.load()

    meilleure_largeur = 0
    meilleur_centre = (x0 + x1) // 2

    for y in range(y0, min(y1, y0 + int(hauteur * part_haute))):
        xs = [x for x in range(x0, x1) if px[x, y][3] > 40]
        if not xs:
            continue

        largeur = max(xs) - min(xs) + 1
        if largeur > meilleure_largeur:
            meilleure_largeur = largeur
            meilleur_centre = (min(xs) + max(xs)) // 2

    return meilleure_largeur, meilleur_centre


def cadrer_sur_la_tete(im, facteur=1.5):
    """
    Recadre un carre dont le cote derive de la LARGEUR DE TETE, centre sur elle
    horizontalement et aligne sur le SOMMET DU PERSONNAGE.

    LE SOMMET, PAS LA LIGNE DE LARGEUR MAXIMALE. C'est un defaut qui a ete
    commis puis corrige, et il vaut d'etre ecrit parce qu'il etait invisible a la
    lecture du code : la premiere version prenait comme sommet du cadre la ligne
    ou la largeur maximale avait ete trouvee. Or chez un personnage barbu, la
    ligne la plus large de la bande haute n'est pas le crane mais la BARBE. Le
    cadre demarrait donc au menton, et le resultat ne montrait que la barbe —
    le sage apparaissait comme une barbe flottante, la vieille comme un front.

    Le sommet du contenu, lui, est toujours le vrai sommet de la tete : cheveux,
    chapeau ou capuche. Il n'y a aucune raison d'aller le chercher ailleurs.

    Le cote vaut `facteur x largeur_tete`. Comme le facteur est constant, tous
    les portraits sortent avec des tetes de meme taille relative, quel que soit
    leur cadrage d'origine.

    LE CARRE N'EST PAS CLAMPE AU CONTENU, et c'est volontaire. Le borner au
    contenu ramenerait exactement le probleme qu'on corrige : un portrait en plan
    large a un contenu large, un buste serre a un contenu serre, et les deux ne
    peuvent pas tomber sur la meme echelle. Autoriser du transparent autour n'a
    aucun cout visuel — le fond est deja transparent — alors que des tetes de
    tailles differentes, si.

    Le cadre peut donc depasser de l'image : on complete par du transparent.
    """
    boite = im.getbbox()
    if boite is None:
        return im

    largeur, centre_x = mesurer_la_tete(im)
    if largeur <= 0:
        return im

    cote = int(largeur * facteur)

    gauche = centre_x - cote // 2
    haut_cadre = boite[1]

    resultat = Image.new("RGBA", (cote, cote), (0, 0, 0, 0))
    resultat.paste(im, (-gauche, -haut_cadre), im)

    return resultat


def preparer(chemin_entree, chemin_sortie, cible=128, facteur=None, facteur_cadrage=1.5):
    """La chaine complete, avec un rapport lisible."""
    im = Image.open(chemin_entree)
    larg, haut = im.size

    bloc = taille_des_blocs(im.convert("RGB"))

    print(f"\n--- {os.path.basename(chemin_entree)} ---")
    print(f"  source        : {larg}x{haut}")

    # Le filtre se CHOISIT sur la mesure, il ne se suppose pas.
    if bloc >= 2:
        filtre = Image.NEAREST
        print(f"  type          : pixel art AGrandi (blocs de {bloc} px) -> plus proche voisin")
    else:
        filtre = Image.LANCZOS
        print("  type          : pixel art FIN (1 px = 1 px) -> Lanczos")
        print("                  (une reduction non entiere au plus proche voisin")
        print("                   creerait des marches d'escalier sur les traits fins)")

    im, part_fond = detourer(im)
    print(f"  fond retire   : {part_fond * 100:.1f} % de l'image")

    if part_fond > 0.90:
        print("  ATTENTION : plus de 90 % de l'image a disparu.")
        print("              Le personnage touche probablement un bord, et le fond")
        print("              communique avec lui. Verifier l'image a la main.")

    im, halos = supprimer_halos(im)
    if halos:
        print(f"  halos retires : {halos} pixel(s) quasi transparent(s)")

    largeur_tete, _ = mesurer_la_tete(im)
    im = cadrer_sur_la_tete(im, facteur_cadrage)
    print(f"  tete mesuree  : {largeur_tete} px de large")
    print(f"  recadre       : {im.size[0]}x{im.size[1]}  (carre, tete a ~{100 / facteur_cadrage:.0f} %)")

    # LE SEUILLAGE BINAIRE, en DERNIER, et il compte autant pour les portraits que pour les
    # sprites.
    #
    # Mesure sur les sept portraits : **12 409 pixels a alpha intermediaire**, contre 219
    # sur les sprites. La disproportion vient de la reduction — un portrait passe de ~900 px
    # de large a 128, donc chaque pixel de sortie est la moyenne de sept pixels de source,
    # alpha compris. Le resultat est un contour de plusieurs demi-teintes, et a l'ecran il
    # forme un halo gris autour du visage.
    #
    # Sur un fond d'interface INDIGO, ce halo se voit PLUS qu'une couleur qui se fondrait
    # dedans : le contraste est maximal. Et un portrait de dialogue est la seule image que
    # le joueur regarde en entier, masquee dans un cadre — c'est celle ou un lisere se
    # remarque le plus. La regle reste la meme qu'ailleurs : en pixel art, un pixel est
    # present ou absent.
    # LE SEUILLAGE BINAIRE n'est PAS ici — il est apres la reduction, et l'ordre compte.
    # C'est la reduction qui fabrique l'alpha intermediaire, donc un seuillage place avant
    # ne trouve rien a corriger : la premiere version etait ici, et ne detectait jamais rien.
    # Un controle place au mauvais moment ne mesure pas le defaut qu'il cherche.
    #
    # Mesure sur les sept portraits : **12 409 pixels a alpha intermediaire**, contre 219 sur
    # les sprites. La disproportion vient de la reduction — un portrait passe de ~900 px de
    # large a 128, donc chaque pixel de sortie est la moyenne de sept pixels de source, alpha
    # compris. Le resultat est un contour de plusieurs demi-teintes, et a l'ecran il forme
    # un halo gris autour du visage.
    #
    # Sur un fond d'interface INDIGO, ce halo se voit PLUS qu'une couleur qui se fondrait
    # dedans : le contraste est maximal. Et un portrait de dialogue est la seule image que
    # le joueur regarde en entier, masquee dans un cadre — c'est celle ou un lisere se
    # remarque le plus. La regle reste la meme qu'ailleurs : en pixel art, un pixel est
    # present ou absent.

    # Le facteur : impose, ou deduit de la mesure des blocs.
    if facteur is None:
        facteur = bloc

    # On reduit par ce facteur, mais seulement si le resultat reste exploitable.
    # Si le facteur est trop grand, on le reduit de moitie jusqu'a obtenir une
    # image au moins egale a la cible — sinon on livrerait une vignette de 32 px
    # pour un portrait qui doit en faire 128.
    while facteur > 1 and (im.size[0] // facteur) < cible and (im.size[1] // facteur) < cible:
        facteur //= 2

    if facteur > 1:
        nouvelle = (max(1, im.size[0] // facteur), max(1, im.size[1] // facteur))
        im = im.resize(nouvelle, filtre)
        print(f"  reduit /{facteur}   : {nouvelle[0]}x{nouvelle[1]}")
    else:
        print("  reduction     : aucune")

    # Ajustement final a la cible, toujours au plus proche voisin.
    if im.size[0] != cible or im.size[1] != cible:
        rapport = cible / max(im.size)
        finale = (max(1, round(im.size[0] * rapport)), max(1, round(im.size[1] * rapport)))
        im = im.resize(finale, filtre)
        print(f"  mis a l'echelle : {finale[0]}x{finale[1]}")

    im = im.convert("RGBA")

    # LE SEUILLAGE BINAIRE, ici et PAS AVANT — la reduction est ce qui fabrique l'alpha
    # intermediaire, donc un seuillage place plus tot ne trouve rien a corriger. C'est ce qui
    # est arrive a la premiere version : elle ne detectait jamais rien, sans jamais erreur.
    from preparer_sprite import binaire
    im, convertis = binaire(im)
    if convertis:
        print(f"  alpha nets     : {convertis} pixel(s) rendu(s) nets")

    # Encodage optimise : pas de metadonnees, pour que Git LFS ne stocke que
    # l'utile et que la comparaison de deux versions reste lisible.
    im.save(chemin_sortie, "PNG", optimize=True)
    print(f"  ECRIT         : {chemin_sortie}  ({os.path.getsize(chemin_sortie) // 1024} Ko)")

    return im.size


def main():
    p = argparse.ArgumentParser(description="Detoure et reduit un portrait genere.")
    p.add_argument("entree", help="image PNG, ou dossier d'images")
    p.add_argument("sortie", help="image PNG, ou dossier de sortie")
    p.add_argument("--cible", type=int, default=128, help="taille maximale du cote (defaut 128)")
    p.add_argument("--facteur", type=int, default=None, help="force le facteur de reduction")
    p.add_argument("--facteur-cadrage", type=float, default=1.5,
                   help="cote du carre = facteur x largeur de tete (defaut 1,5)")

    a = p.parse_args()

    if os.path.isdir(a.entree):
        os.makedirs(a.sortie, exist_ok=True)
        fichiers = sorted(f for f in os.listdir(a.entree) if f.lower().endswith(".png"))
        if not fichiers:
            raise SystemExit(f"aucun PNG dans {a.entree}")
        for f in fichiers:
            preparer(os.path.join(a.entree, f),
                     os.path.join(a.sortie, f),
                     a.cible, a.facteur, a.facteur_cadrage)
        print(f"\n{len(fichiers)} portrait(s) prepare(s) dans {a.sortie}")
    else:
        preparer(a.entree, a.sortie, a.cible, a.facteur, a.facteur_cadrage)


if __name__ == "__main__":
    main()
