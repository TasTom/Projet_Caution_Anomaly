"""Reduction d'un sprite de PNJ a la taille du jeu, avec controle de lisibilite.

But : verifier ce qu'un sprite IA donne reellement a 32x32, avant de le brancher.
Un sprite qui parait excellent en 1024 peut etre illisible a la taille du jeu.
"""
from PIL import Image
from collections import deque
import sys
import os

sys.path.insert(0, os.path.dirname(__file__))
from preparer_portrait import detourer, supprimer_halos, mesurer_la_tete


def separer_ombre(im):
    """
    Retire l'ombre posee au sol — le petit aplat sombre sous les pieds.

    Elle est unwanted PARTOUT : dans ce jeu l'ombre est un composant separe, dessine
    par le jeu lui-meme, et une ombre peinte DANS le sprite fait deux ombres. Mais
    surtout elle parasite le contour du personnage : la propagation depuis les coins
    ne l'atteint pas (elle est au sol, pas contre le bord), et elle se retrouve au
    milieu du sprite detourne.
    """
    im = im.convert("RGBA")
    px = im.load()
    L, H = im.size

    # L'ombre est une bande HORIZONTALE sombre, large, et tout en bas. On la repere
    # par sa forme : plusieurs lignes ou la largeur est quasi constante et ou aucun
    # pixel n'est clair.
    boite = im.getbbox()
    if boite is None:
        return im, 0

    bas = boite[3]
    haut_tete = im.size[0]
    l, c = mesurer_la_tete(im)
    if l > 0:
        # ligne ou la tete est la plus large : la surface au sol est plus bas
        for y in range(bas - 1, max(0, bas - 400), -1):
            xs = [x for x in range(L) if px[x, y][3] > 40]
            if xs and (max(xs) - min(xs) + 1) > l * 0.9:
                haut_tete = y
                break

    supprimees = 0
    for y in range(min(haut_tete + 4, H), H):
        for x in range(L):
            if px[x, y][3] > 0:
                px[x, y] = (0, 0, 0, 0)
                supprimees += 1

    return im, supprimees


def reduire_a_cible(chemin, cible=32, nom=None):
    im = Image.open(chemin)
    print("\n--- %s ---" % (nom or os.path.basename(chemin)))
    print("  source : %dx%d" % im.size)

    im, part = detourer(im)
    print("  fond   : %.1f %% retire" % (part * 100))

    im, n = separer_ombre(im)
    print("  ombre  : %d px supprimes sous les pieds" % n)

    im, halos = supprimer_halos(im)
    if halos:
        print("  halos  : %d px" % halos)

    b = im.getbbox()
    if b is None:
        print("  ECHEC : plus rien a l'image apres le fond et l'ombre")
        return None
    im = im.crop(b)
    print("  rogne  : %dx%d" % im.size)

    # Remplir en carre : un sprite de jeu occupe une cellule carree, et un
    # personnage non carre se voit dans le placement.
    c = max(im.size)
    carre = Image.new("RGBA", (c, c), (0, 0, 0, 0))
    carre.paste(im, ((c - im.size[0]) // 2, (c - im.size[1]) // 2), im)

    # Lanczos : le pixel art genere par ce modele est FIN (mesure a 1-3 px par
    # plage), donc une reduction non entiere au plus proche voisin creerait des
    # marches d'escalier. Voir preparer_portrait.taille_des_blocs.
    petit = carre.resize((cible, cible), Image.LANCZOS)
    print("  final  : %dx%d" % petit.size)

    # --- CONTROLE DE LISIBILITE ---
    # Le test qui compte : a la taille du jeu, le personnage garde-t-il du detail ?
    # On compte les couleurs distinctes et les pixels opaques.
    px = petit.load()
    couleurs = set()
    opaques = 0
    for y in range(cible):
        for x in range(cible):
            p = px[x, y]
            if p[3] > 40:
                couleurs.add(p[:3])
                opaques += 1
    print("  controle : %d couleurs, %d/%d pixels opaques (%.0f %%)"
          % (len(couleurs), opaques, cible * cible, 100.0 * opaques / (cible * cible)))

    sortie = chemin.replace('_test.png', '_32.png').replace('.png', '_32.png')
    petit.save(sortie, "PNG", optimize=True)
    print("  ecrit   : %s" % sortie)
    return petit


if __name__ == '__main__':
    reduire_a_cible(sys.argv[1] if len(sys.argv) > 1 else 'Tools/comfyui/sprites/sage_test.png')
