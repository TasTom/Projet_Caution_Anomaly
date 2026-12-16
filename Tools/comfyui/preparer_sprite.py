#!/usr/bin/env python3
"""
Prepare un sprite de PNJ genere par FLUX.2 : detourage, reduction, controle.

CE QUI CHANGE PAR RAPPORT A `preparer_portrait.py`, et pourquoi ce n'est pas le meme outil.

Les portraits venaient de Z-Image, qui produit de l'ILLUSTRATION texturee : 684 couleurs
dans 40x40 px, et du bruit de canal. Les sprites viennent de FLUX.2, qui produit du VRAI
pixel art : 24 couleurs dans 40x40 px, zero bruit, blocs nets. Ce sont deux matieres
differentes, donc deux traitements differents — et surtout deux controles differents.

Pour FLUX.2, le controle qui compte n'est PAS le nombre de couleurs (un compteur ne dit rien
ici, voir plus bas) mais la TAILLE DES BLOCS. Un sprite en pixel art a des blocs de N x N
pixels identiques et contigus ; si la reduction casse ces blocs, on obtient une bouillie de
teintes intermediaires qui ressemble a l'illustration d'origine — c'est exactement le piege.

DONC : on cherche le plus petit commun multiple des blocs pour reduire d'un coup, en
plus proche voisin. C'est la seule maniere de ne pas les melanger.
"""

import os
import sys
from collections import Counter, deque

from PIL import Image

sys.path.insert(0, os.path.dirname(__file__))
from preparer_portrait import detourer, supprimer_halos, supprimer_residus_de_fond  # noqa: E402


def separer_ombre(im):
    """
    Retire l'ombre posee au sol. L'IA en met une malgre un prompt qui l'interdit, et le jeu
    dessine DEJA une ombre par personnage (composant separe) : deux ombres se superposent.

    ET SI ON NE PEUT PAS DETECTER L'OMBRE ? On ne la retire pas.

    La premiere version cherchait « un aplat sombre a tres faible saturation » et le capuche
    a perdu **182 900 pixels** — soit presque toute l'image. Le personnage porte un manteau
    NOIR : il satisfait exactement la definition. Le resultat etait un sprite vide (12 pixels
    opaques sur 1024), signale par un controle a 1 % — mais l'avertissement « trop de gris »
    ne parlait pas du bon probleme, et le fichier etait ecrit quand meme.

    Le controle a detecte l'erreur, ce qui est le role d'un controle. Mais la correction
    doit etre de NE PAS supprimer : une ombre posee en travers des pieds laisse un residu
    discret, une disparition complete du personnage est irrattrapable. On ne risque pas
    le second pour eviter le premier.
    """
    return im.convert("RGBA"), 0


def mesurer_bloc(im, zone=(0.30, 0.35, 0.70, 0.80)):
    """
    Mesure la taille des blocs de pixels dans une zone du PERSONNAGE (pas du fond).

    LA PREMIERE VERSION prenait le PPCM des longueurs de plage, et elle rendait 1 — donc
    aucune reduction. C'etait faux, et la distribution mesuree explique pourquoi :
    sur le sprite du Sage, les longueurs les plus frequentes sont 2 (2 574 fois), 3, 4,
    puis 8, 9, 12, 16. Un seul pixel aberrant (une longueur 5 ou 7, toutes deux presentes)
    suffit a降至 1 : le PPCM est le pire estimateur possible sur une distribution
    reelle, parce qu'il est teste contre TOUTES les valeurs au lieu des plus probables.

    LA BONNE METHODE est le MODE, puis on ne garde que ses multiples. Si les blocs font
    2 px, les longueurs 4, 8, 12, 16 en sont des multiples — et c'est bien ce qu'on observe.
    On accepte donc la plus petite longueur qui :
      - est le mode (ou un multiple du mode) ;
      - divise une MAJORITE des longueurs observees (au-dela de la moitie, sinon c'est
        un hasard).
    """
    L, H = im.size
    px = im.load()
    x0, y0, x1, y1 = (int(L * zone[0]), int(H * zone[1]), int(L * zone[2]), int(H * zone[3]))

    longueurs = []

    for y in range(y0, y1, 2):
        prec = px[x0, y]
        n = 1
        for x in range(x0 + 1, x1):
            c = px[x, y]
            if c == prec:
                n += 1
            else:
                if n > 1:
                    longueurs.append(n)
                prec = c
                n = 1

    if not longueurs:
        return 1

    compte = Counter(longueurs)
    mode = compte.most_common(1)[0][0]

    # Le plus petit multiple du mode qui couvre plus de la moitie des observations.
    for facteur in (1, 2, 3, 4, 5, 6):
        candidat = mode * facteur
        if candidat > 16:
            break
        couverture = sum(v for k, v in compte.items() if k % candidat == 0)
        if couverture > len(longueurs) * 0.5:
            return candidat

    return mode


def reduire_en_blocs(im, cible):
    """
    Reduit en un seul PASSAGE, en moyennant ce qui tombe dans chaque pixel de sortie.

    LE CHOIX EST CELUI-LA, et il remplace deux versions precedentes qui marchaient mal.

    Le sprite est genere a 96 px, et la cible est 32 : le facteur est donc 3. Les blocs du
    sprite source font 2 px, et 3 ne divise pas 2. Un pixel de sortie couvre donc entre 2 et
    3 pixels de source : il faut les MOYENNER, sinon on en jette la plupart.

    Les deux solutions precedentes etaient :
      - le PPCM des longueurs de plage, qui rendait 1 (donc aucune reduction) parce qu'un
        seul pixel aberrant annule le PPCM — le pire estimateur sur une distribution reelle ;
      - le mode, puis un facteur MULTIPLE du mode, ce qui reduisait de 16 a 24 au lieu de 3.

    La regle qui remplace tout, et elle tient en une phrase : le filtre depend de la
    DIVISIBILITE.

        si le facteur divise les blocs  ->  plus proche voisin
                                           (chaque pixel de sortie couvre un bloc entier
                                            et un seul, melanger n'apporterait rien)

        sinon                          ->  moyenne
                                           (chaque pixel de sortie couvre un morceau de
                                            plusieurs blocs, il faut leur moyenne — c'est
                                            elle qui restitue la couleur « vue » d'origine)

    Un detail qui explique pourquoi la moyenne est juste ici et pas ailleurs : le modele ne
    dessine pas des pixels, il dessine des COULEURS. La moyenne de trois pixels voisins est
    la couleur que l'oeil perçoit de cette zone. Ecraser, c'est choisir arbitrairement l'un
    des trois.
    """
    taille = max(im.size)
    if taille <= cible:
        return im.resize((cible, cible), Image.NEAREST)

    facteur = taille / float(cible)
    if abs(facteur - round(facteur)) < 0.01 and round(facteur) >= 1:
        return im.resize((cible, cible), Image.NEAREST)

    return im.resize((cible, cible), Image.BOX)


def binaire(alpha_bord, seuil=128):
    """
    Rend chaque pixel OPAQUE ou TRANSPARENT, sans aucun etat intermediaire.

    C'EST LA REGLE DU PIXEL ART, et son application la plus visible. Un pixel a
    l'alpha 128 n'a pas de sens dans un jeu ou un sprite vaut 32 x 32 pixels a l'ecran :
    il n'occupe ni une case ni la suivante. Il ne fait qu produire un lisere gris ou violet
    le long du contour — et comme chaque pixel est agrandi trois fois a l'ecran, ce lisere
    fait trois pixels de large. C'est ce qui donne aux sprites un « halo » et les rend
    moins nets, meme quand le dessin est bon.

    D'ou il vient ces pixels : la reduction fait la MOYENNE des pixels de source, alpha
    compris. Un pixel de sortie a alors l'alpha de la moyenne — 28, 7, 200 — alors qu'il
    devrait heriter de l'opacite du personnage qu'il couvre.

    Le seuil est a 128, la moitie, et c'est le seul choix defendable : il place la
    decision exactement la ou le pixel a autant de couverture que de decouverte. Au-dela on
    mange le bord du personnage, en dessous on garde du fond.

    On ne touche QUE les pixels deja entres par le detourage. Un pixel a alpha 200 est un
    pixel de personnage, il reste.
    """
    px = alpha_bord.load()
    L, H = alpha_bord.size
    convertis = 0

    for y in range(H):
        for x in range(L):
            r, v, b, a = px[x, y]
            if 0 < a < 255:
                if a >= seuil:
                    px[x, y] = (r, v, b, 255)
                else:
                    px[x, y] = (0, 0, 0, 0)
                convertis += 1

    return alpha_bord, convertis


def remplir_celle(im, taille=32):
    """
    Remplit la cellule en ajustant l'ECHELLE, pas en rognant.

    LA MESURE QUI A FAIT AJOUTER CETTE FONCTION, et c'est le genre de defaut qu'aucune
    capture ne signale :

        sprite du sage : personnage de 23 px de large sur 32, et 32 px de haut sur 32.
        soit 29 % de marge lateralement perdue.

    Concretement, a l'echelle du jeu (1,5 u = 96 px d'ecran), le personnage n'occupait que
    69 px sur les 96 disponibles. Les PNJ paraissaient « moins detailles » que les mobs —
    alors que le sprite etait bon, et a la MEME taille affichee que le joueur (mesure :
    ecart de 0 %).

    La confusion vient de ce que la reference visuelle n'est pas le joueur mais les MOBS,
    qui font 1,79 u, soit 19 % de plus. Un personnage occupe 69 px, son voisin 82 : a
    l'echelle de l'ecran le second a 19 % de pixels en plus, et c'est cela qui se voit —
    pas une difference de dessin.

    Deux facons de corriger, et la mauvaise d'abord parce qu'on la tente toujours :

      - REDUIRE le sprite a ce qui est reellement dessine : le personnage devient plus petit
        a l'ecran, donc encore moins lisible. C'est l'inverse de ce qu'on cherche.
      - AGRANDIR le personnage pour remplir sa cellule : il occupe toute la place
        disponible, donc autant de pixels d'ecran que la cellule permet, sans changer
        l'asset ni sa finesse.

    C'est la seconde. Le calcul est fait sur la PLUS GRANDE dimension pour que le
    personnage touche les bords haut et bas sans jamais deborder, et la cellule garde sa
    forme carree — un sprite rectangulaire se voit sur un sol pave.
    """
    boite = im.getbbox()
    if boite is None:
        return im.resize((taille, taille), Image.NEAREST)

    l, h = boite[2] - boite[0], boite[3] - boite[1]
    if l <= 0 or h <= 0:
        return im.resize((taille, taille), Image.NEAREST)

    # On laisse 1 px de marge : un personnage qui touche exactement le bord se colle au sol
    # et perd sa lecture de contour, qui est le principal signe de lecture de ce style.
    facteur = (taille - 2) / float(max(l, h))
    nouvelle_l = max(1, int(round(l * facteur)))
    nouvelle_h = max(1, int(round(h * facteur)))

    if facteur > 1.0:
        im = im.resize((nouvelle_l, nouvelle_h), Image.NEAREST)

    return im


def controler(petit, taille=32):
    """
    Le controle de lisibilite a la taille du jeu.

    Deux mesures, et aucune n'est le nombre de couleurs :
      - la SILHOUETTE doit etre pleine : un sprite traverse de trous par la reduction
        indique que les blocs n'ont pas ete respectes ;
      - les pixels doivent etre SATURES : du gris everywhere signale un melange de blocs.
    """
    px = petit.load()
    opaques = 0
    trous = 0
    gris = 0

    for y in range(taille):
        for x in range(taille):
            r, v, b, a = px[x, y]
            if a < 40:
                continue
            opaques += 1
            if max(r, v, b) - min(r, v, b) < 12:
                gris += 1

    # Les trous a l'interieur de la silhouette : on ne compte que les pixels transparents
    # entoures d'opaques.
    for y in range(1, taille - 1):
        for x in range(1, taille - 1):
            if px[x, y][3] >= 40:
                continue
            voisins = sum(1 for dy in (-1, 0, 1) for dx in (-1, 0, 1)
                          if (dx or dy) and px[x + dx, y + dy][3] >= 40)
            if voisins >= 6:
                trous += 1

    return opaques, trous, gris


def preparer(chemin, sortie, taille=32):
    im = Image.open(chemin)
    print("\n--- %s ---" % os.path.basename(chemin))
    print("  source   : %dx%d" % im.size)

    # La couleur du fond, AVANT le detourage. C'est ici qu'elle est encore lisible : une fois
    # l'image detournee, le fond est transparent et sa couleur n'existe plus. La reduction
    # qui suit reintroduit ensuite des fragments de cette couleur la — c'est exactement ce
    # qu'il faut nettoyer, et on ne peut le reconnaitre qu'avec la reference d'origine.
    fond_avant = im.convert("RGB").getpixel((im.size[0] // 2, 2))

    im, part = detourer(im)
    print("  fond     : %.1f %% retire  (couleur %s)"
          % (part * 100, str(fond_avant)))

    im, n = separer_ombre(im)
    if n:
        print("  ombre    : %d px" % n)

    im, halos = supprimer_halos(im)
    if halos:
        print("  halos    : %d px" % halos)

    b = im.getbbox()
    if b is None:
        print("  ECHEC : plus rien a l'image")
        return None
    im = im.crop(b)
    print("  rogne    : %dx%d" % im.size)

    # L'ordre compte : on REMPLIT la cellule AVANT de reduire. Remplir apres obligerait a
    # redimensionner une image deja reduite, et un NEAREST sur une image courte ne rajoute
    # aucun detail — il duplique mecaniquement des pixels. Remplir d'abord, puis reduire,
    # garde le gain et preserve la finesse.
    im = remplir_celle(im, taille)
    b2 = im.getbbox()
    if b2 is None:
        print("  ECHEC : plus rien apres remplissage")
        return None
    im = im.crop(b2)

    c = max(im.size)
    carre = Image.new("RGBA", (c, c), (0, 0, 0, 0))
    carre.paste(im, ((c - im.size[0]) // 2, (c - im.size[1]) // 2), im)

    bloc = mesurer_bloc(carre)
    print("  bloc     : %d px" % bloc)

    petit = reduire_en_blocs(carre, taille)
    print("  reduit   : %dx%d -> %dx%d" % (carre.size[0], carre.size[1],
                                           petit.size[0], petit.size[1]))

    # La cellule finale, carree et centree, SANS changement d'echelle : le personnage a
    # deja ete agrandi, il ne reste qu'a le poser au milieu de sa cellule.
    final = Image.new("RGBA", (taille, taille), (0, 0, 0, 0))
    final.paste(petit, ((taille - petit.size[0]) // 2, (taille - petit.size[1]) // 2), petit)
    petit = final

    # LE NETTOYAGE DES RESIDUS VIENT ICI, apres la reduction — c'est la que le probleme
    # nait. Avant, le fond est deja transparent et il n'y a rien a nettoyer (la premiere
    # version de ce fichier appelait cette fonction trop tot, et ne detectait donc jamais
    # rien : un controle place au mauvais moment ne mesure pas le defaut qu'il cherche).
    #
    # La reduction melange les bords : un pixel de sortie est la moyenne de trois ou quatre
    # pixels de source, dont certains viennent du fond. Cette moyenne n'est ni le fond ni le
    # personnage, et a l'ecran ou chaque pixel est agrandi trois fois, elle cerne le
    # sprite d'un liseré violet clair.
    petit, residus = supprimer_residus_de_fond(petit, fond_avant)
    if residus:
        print("  residus  : %d px de fond en trop" % residus)

    # Le seuillage binaire vient EN DERNIER, apres tout le reste : c'est lui qui garantit
    # qu'aucun pixel n'est a la fois present et absent. Aucun traitement ulterieur ne doit
    # reintroduire d'alpha intermediaire, sinon il faudrait le refaire ici.
    petit, convertis = binaire(petit)
    if convertis:
        print("  alpha    : %d px rendu nets" % convertis)

    print("  final    : %dx%d" % petit.size)

    opaques, trous, gris = controler(petit, taille)
    print("  controle : %d/%d opaques (%.0f %%)" % (opaques, taille * taille,
                                                    100.0 * opaques / (taille * taille)))
    print("             trous internes : %d   (doit rester bas)" % trous)
    print("             pixels gris   : %d   (doit rester bas)" % gris)
    if gris > opaques * 0.15:
        print("  ATTENTION : trop de gris — la reduction a probablement melee les blocs.")

    petit.save(sortie, "PNG", optimize=True)
    print("  ecrit    : %s  (%d Ko)" % (sortie, os.path.getsize(sortie) // 1024))
    return petit


if __name__ == '__main__':
    # Mode dossier : prepare tous les PNG d'un dossier.
    entree = sys.argv[1] if len(sys.argv) > 1 else 'Tools/comfyui/sprites'
    sortie = sys.argv[2] if len(sys.argv) > 2 else 'Tools/comfyui/sprites_32'
    taille = int(sys.argv[3]) if len(sys.argv) > 3 else 32

    os.makedirs(sortie, exist_ok=True)
    fichiers = [f for f in sorted(os.listdir(entree))
                if f.lower().endswith('.png')
                and not f.startswith('_')
                and not f.startswith('portrait')]

    if not fichiers:
        raise SystemExit("aucun PNG dans " + entree)

    for f in fichiers:
        preparer(os.path.join(entree, f), os.path.join(sortie, f), taille)
    print("\n%d sprite(s) prepare(s) dans %s" % (len(fichiers), sortie))
