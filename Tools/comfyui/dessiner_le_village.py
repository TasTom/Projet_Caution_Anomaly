#!/usr/bin/env python3
"""
La carte du village — A DESSINER, pas a calculer.

LE CHOIX, et pourquoi la geometrie a ete abandonnee.

Trois villages ont ete calcules a partir d'une formule :

  1. un DISQUE PARFAIT — `Mathf.Sqrt` sans rien autour. Mesure : 325 px de haut
     sur 1280 de large. Une figure de geometrie, lisible d'un coup d'oeil.
  2. un village FRACTURE — bruit de bord a +-12 sur un rayon de 30, soit 40 %.
     Mesure : 23 % du pave en morceaux isoles, et une cloture qui traversait le
     village en diagonale, de laFacade a l'autre.
  3. un LOSANGE, puis un FUSEAU — bruit indexe sur le vecteur unitaire de la
     direction. Sur un quart de tour, ce point parcourt un ARC DE RAYON 1, et un
     bruit de basse frequence sur un arc donne des PALIERS. Le contour herite la
     facette, et le village devient un losange.

Les trois etaient irregulieres, et aucune ne ressemblait a un village. La regle
qui en sort, et elle vaut pour tout le projet :

    **UN CONTOUR CONSTRUIT PAR FORMULE NE PEUT PAS DONNER AUTRE CHOSE
     QU'UNE FORMULE.**

Un bruit ajoute de l'aleatoire, pas de l'intention. Pour avoir un village, il
faut ecrire ou sont les rues.

LE LECTEUR :

    #  mur d'enceinte      (la PORTE est un espace, pas un caractere)
    .  pave                (une rue, une place)
    ,  herbe               (un jardin, une lisière, un angle)
    M  la case ou batir une maison — son MUR SUD
    c  le cote de la maison — son MUR NORD, la porte

    (espace)  on ne pose rien — l'interieur d'une maison

CE QU'IL RESTE A FAIRE, et c'est le dessin :

  - tracer deux ou trois RUES qui ne se coupent pas au meme endroit, et qui ne
    sont pas droites ;
  - une PLACE, la ou deux rues se croisent ;
  - des MAISONS des deux cotes, dont la porte regarde la rue ;
  - des JARDINS aux angles et aux cotes — c'est l'herbe qui casse la geometrie ;
  - une PORTE au sud, la ou le sentier du tuto arrive ;
  - un espace de six cases au sud de la porte, pour le joueur.

Ce qui n'a PAS besoin d'etre invente : la carte fait 60 x 60 et le reste du
pipeline sait la poser.
"""

import os
import sys

ICI = os.path.dirname(os.path.abspath(__file__))

LARGEUR = 60
HAUTEUR = 60
X0, Y0 = 45, 115

# ---------------------------------------------------------------------------
# LA CARTE. C'est ici qu'on dessine.
#
# Une ligne par rangee, de gauche a droite, en partant de x = 45.
# Les lignesfont 60 caracteres. Une rangee d'herbe s'ecrit :
#     "#" + "," * 58 + "#"
# ---------------------------------------------------------------------------
LIGNES = [
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
    "................................................................",
]


def carte():
    lignes = list(LIGNES)
    while len(lignes) < HAUTEUR:
        lignes.append("." * LARGEUR)
    lignes = lignes[:HAUTEUR]
    return [l.ljust(LARGEUR, ".")[:LARGEUR] for l in lignes]


def valider(c):
    """Tout ce qui peut etre faux SANS que la carte soit dessinee."""
    erreurs = []
    for i, l in enumerate(c):
        if len(l) != LARGEUR:
            erreurs.append(f"  y={Y0+i} : {len(l)} caracteres au lieu de {LARGEUR}")
    interdits = set("M c") & set("".join(c))
    if len(c) != HAUTEUR:
        erreurs.append(f"  {len(c)} rangees au lieu de {HAUTEUR}")
    return erreurs


if __name__ == "__main__":
    c = carte()
    err = valider(c)
    if err:
        print("CARTE INVALIDE :")
        for e in err:
            print(e)
        sys.exit(1)

    comptes = {}
    for l in c:
        for ch in l:
            comptes[ch] = comptes.get(ch, 0) + 1

    dessinee = comptes.get("#", 0) + comptes.get(".", 0) + comptes.get(",", 0)
    if dessinee == 0:
        print("=== LA CARTE EST VIDE ===")
        print()
        print("  C'est normal au depart : le squelette est en place, la carte")
        print("  reste a dessiner. Remplis LIGNES dans ce fichier.")
        print()
        print(f"  Cadre : {HAUTEUR} rangees de {LARGEUR} colonnes")
        print(f"  monde : x {X0}..{X0+LARGEUR-1},  y {Y0}..{Y0+HAUTEUR-1}")
        sys.exit(0)

    print("=== LE VILLAGE DESSINE ===")
    print()
    print(f"  {HAUTEUR} rangees de {LARGEUR} colonnes")
    print(f"  monde : x {X0}..{X0+LARGEUR-1},  y {Y0}..{Y0+HAUTEUR-1}")
    print()
    for ch in sorted(comptes):
        nom = {"#": "mur d'enceinte", ".": "pave", ",": "herbe",
               "M": "case de maison", "c": "cote de maison"}.get(ch, "?")
        print(f"    '{ch}'  {nom:<22} {comptes[ch]:>4}")
    print()
    print("  --- la carte ---")
    print()
    print("    " + "".join(str((X0 + i) // 10 % 10) for i in range(LARGEUR)))
    print("    " + "".join(str((X0 + i) % 10) for i in range(LARGEUR)))
    for i, l in enumerate(c):
        print(f"{Y0+i:4d}" + l)
