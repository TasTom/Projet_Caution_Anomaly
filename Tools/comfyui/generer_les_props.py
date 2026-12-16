#!/usr/bin/env python3
"""
Genere les props du camp et le decor naturel, en lot.

POURQUOI UN LOT PLUTOT QUE DES APPELS A LA MAIN.

Chaque appel a `generer_flux2.py` recharge ~11 Go de modeles si ComfyUI les a decharges,
et surtout il faut se souvenir de la graine, du LoRA et du prompt pour chacun. Un lot garde
tout au meme endroit, et rend une regeneration possible : si un prop sort mal, on le refait
seul en changeant sa graine, sans toucher aux autres.

CE QUI EST GENERE, ET POURQUOI CES PIECES.

Le camp a huit props — feu, enclume, ratelier, sacs, charrette, tonneaux, caisse, buche —
tous fonctionnels : ils disent ce qu'on FABRIQUE ici. Il manque ce qui dit qu'on y VIT :

    tente       ou l'on dort     un camp sans couche n'est pas un camp
    banniere    qui l'occupe     une marque, pour que le lieu ait un proprietaire
    banc        ou l'on s'assoit le seul meuble qui se partage

Et pour la foret, deux pieces de decor naturel :

    pierre      casse la monotonie de l'herbe, et marque les carrefours
    fleurs      dit au joueur qu'une zone est SURE — c'est le vocabulaire du genre

LE STYLE, ET LA CONTRAINTE QUI COMPTE.

Tout passe par le meme LoRA de spritesheet et le meme prompt de base : « 16-bit pixel art
game prop, flat even lighting, crisp hard pixel edges ». Ce sont ces mots qui donnent du
pixel art plutot que de l'illustration — un modele generaliste dessine BIEN, donc pas en
pixels, et c'est ce qui a fait echouer le premier essai du projet avec Z-Image.

Usage :
    python Tools/comfyui/generer_les_props.py
    python Tools/comfyui/generer_les_props.py --seulement tente
"""

import argparse
import os
import subprocess
import sys

ICI = os.path.dirname(os.path.abspath(__file__))
SORTIE = os.path.join(ICI, "props")
GENERATEUR = os.path.join(ICI, "generer_flux2.py")
LORA = "klein-spritesheet-lora.safetensors"

BASE = ("16-bit pixel art game prop, single object, centered, plain flat background, "
        "flat even lighting, muted desaturated palette, crisp hard pixel edges, "
        "no outline, no drop shadow, no text")

# (nom, graine, description)
PROPS = [
    ("tente", 30411,
     "small canvas tent seen from the side, olive drab fabric, two wooden poles, "
     "dark triangular entrance, weathered, rpg camp"),
    ("banniere", 51782,
     "wooden banner pole with a hanging cloth pennant, dark indigo cloth, "
     "weathered wood shaft, rpg camp marker"),
    ("banc", 62093,
     "small wooden bench, weathered planks, dark iron brackets, side view, rpg camp"),
    ("pierre", 73824,
     "single grey boulder, mossy top, rounded weathered stone, rpg outdoor decor"),
    ("fleurs", 84175,
     "cluster of small wildflowers with green stems, tiny white and yellow blossoms, "
     "rpg outdoor decor"),
]


def generer(nom, graine, description, taille, dossier):
    chemin = os.path.join(dossier, nom + ".png")
    prompt = description + ", " + BASE

    print("=" * 62)
    print("  " + nom)
    print("=" * 62)

    commande = [
        sys.executable, GENERATEUR,
        "--taille", str(taille),
        "--graine", str(graine),
        "--lora", LORA,
        "--force-lora", "1.0",
        "--sortie", chemin,
        "--prompt", prompt,
    ]

    resultat = subprocess.run(commande, capture_output=True, text=True)
    if resultat.returncode != 0:
        print("  ECHEC :")
        print("  " + (resultat.stderr or resultat.stdout)[-500:].replace("\n", "\n  "))
        return False

    print("  ecrit : " + chemin)
    return True


if __name__ == "__main__":
    p = argparse.ArgumentParser(description="Genere les props du camp et le decor naturel.")
    p.add_argument("--seulement", default="", help="ne generer qu'un seul prop, par son nom")
    p.add_argument("--taille", type=int, default=1024, help="taille de rendu")
    p.add_argument("--sortie", default=SORTIE)
    a = p.parse_args()

    if not os.path.isdir(a.sortie):
        os.makedirs(a.sortie)

    faits = 0
    for nom, graine, description in PROPS:
        if a.seulement and nom != a.seulement:
            continue
        if generer(nom, graine, description, a.taille, a.sortie):
            faits += 1

    print()
    print("%d prop(s) genere(s) dans %s" % (faits, a.sortie))
    if faits:
        print()
        print("  Etape suivante : preparer les images pour le jeu —")
        print("    python Tools/comfyui/preparer_prop.py")
        print("  C'est cette etape qui detoure, reduit a 32 px, et ramene a 24 couleurs.")
        print("  Sans elle, un prop a 1 694 couleurs se voit a cote du reste.")
