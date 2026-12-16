#!/usr/bin/env python3
"""
Identifie les 65 pieces de « TP Wall » et les exporte une a une, avec leur NOM.

POURQUOI CE SCRIPT EXISTE.

Le pack fournit 61 pieces de mur et 4 pieces d'ombre, toutes en 32x32 — une
cellule. C'est un systeme de CONSTRUCTION, pas des images de batiment : une maison
se bat piece par piece, et le joueur peut la demonter. C'est exactement ce qu'il
faut pour un village style Moonlighter.

Mais les pieces ne sont nommees que « TX Tileset Wall_0 » a « _60 », dans un
ordre de planche qui ne dit rien. Sans savoir laquelle est un coin, laquelle est
une porte et laquelle est un remplissage, on ne peut pas batir : on empile des
rectangles au hasard.

CE QUE FAIT CE SCRIPT :

  1. decoupe la planche de 512x512 en 16x16 cellules de 32 px ;
  2. ignore les cellules entierement vides ;
  3. classe chaque piece par FORME — ce qu'elle dessine, pas son numero ;
  4. exporte un PNG nomme par sa fonction, dans `Assets/TileSheet/MurPack/`.

LE CLASSEMENT EST AUTOMATIQUE, et c'est ce qui le rend fiable : il ne suppose
rien, il mesure.

  - bords opaques qui touchent les 4 cotes  -> piece pleine, brique
  - bord gauche ou droit seul                 -> jambage
  - un seul pixel au centre                   -> cegout, divers
  - trou rectangulaire                        -> linteau, ce qui s'ouvre

Ce que la classification ne sait pas dire, et qu'il faut mesurer a part : si une
piece est un MUR ou une CHEMINEE, cela depend de ce qu'elle dessine a
l'interieur. La lecture se fait sur l'export.
"""

import os

from PIL import Image
import numpy as np

ICI = os.path.dirname(os.path.abspath(__file__))

SOURCE = os.path.join(
    ICI, "..", "..", "Assets", "Assets Market", "Pixel Art Top Down - Basic",
    "Texture", "TX Tileset Wall.png")
SORTIE = os.path.join(ICI, "..", "..", "Assets", "TileSheet", "MurPack")

CELLULE = 32
COLONNES = 16


def decouper(source):
    """Les pieces non vides de la planche, avec leur coordonnee."""
    im = Image.open(source).convert("RGBA")
    pieces = []
    for cy in range(im.size[1] // CELLULE):
        for cx in range(im.size[0] // CELLULE):
            tuile = im.crop((cx * CELLULE, cy * CELLULE,
                             cx * CELLULE + CELLULE, cy * CELLULE + CELLULE))
            a = np.asarray(tuile, dtype=np.uint8)
            if not (a[:, :, 3] > 16).any():
                continue          # cellule vide de la planche
            pieces.append(((cx, cy), tuile, a))
    return pieces


def classer(a):
    """
    Nomme une piece par sa FORME.

    On regarde l'opacite, jamais la couleur : la couleur vient du dithering du
    pack et ne dit rien de la fonction. Ce qu'on cherche, c'est la SILHOUETTE.
    """
    op = a[:, :, 3] > 16

    gauche = op[:, 0].mean() > 0.5
    droite = op[:, CELLULE - 1].mean() > 0.5
    haut = op[0, :].mean() > 0.5
    bas = op[CELLULE - 1, :].mean() > 0.5

    # Un trou, c'est une plage TRANSPARENTE au coeur de la piece opaque.
    centre = op[6:26, 6:26]
    trou_centre = (~centre).mean() if centre.size else 0.0

    if gauche and droite and haut and bas:
        return "mur_plein" if trou_centre < 0.15 else "mur_ajoure"
    if haut and not bas and (gauche or droite):
        return "linteau"
    if bas and not haut and (gauche or droite):
        return "seuil"
    if gauche and not droite:
        return "jambage_gauche"
    if droite and not gauche:
        return "jambage_droit"
    if haut and not bas:
        return "couronnement"
    if not gauche and not droite and not haut and not bas:
        return "detail"
    return "piece"


def main():
    source = os.path.abspath(SOURCE)
    sortie = os.path.abspath(SORTIE)
    if not os.path.isfile(source):
        raise SystemExit(f"Planche introuvable : {source}")
    os.makedirs(sortie, exist_ok=True)

    pieces = decouper(source)
    print(f"=== {len(pieces)} PIECES DE MUR ===")
    print()

    par_classe = {}
    for (cx, cy), tuile, a in pieces:
        nom = classer(a)
        par_classe.setdefault(nom, []).append(((cx, cy), tuile))

    for nom in sorted(par_classe):
        lot = par_classe[nom]
        for i, ((cx, cy), tuile) in enumerate(lot):
            suffixe = f"_{i}" if len(lot) > 1 else ""
            tuile.save(os.path.join(sortie, f"murpack_{nom}{suffixe}.png"))
        positions = " ".join(f"({cx},{cy})" for (cx, cy), _ in lot)
        print(f"  {nom:<18} {len(lot):>2} piece(s)   {positions}")

    print()
    print(f"  {len(pieces)} pieces exportees dans {sortie}")
    return par_classe


if __name__ == "__main__":
    main()
