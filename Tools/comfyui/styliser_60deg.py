#!/usr/bin/env python3
"""
Pipeline Blender 5.2 (60° plongeant) -> FLUX 3 Image Klein (img2img) -> Pixel Art HD 128 PPU
pour Projet Caution Anomaly (hybride Moonlighter + Heroes of Hammerwatch II).

Chaque asset utilise :
  1. Le rendu Blender 3D `<nom>_color.png` (vrai angle plongeant 56°, 100% cohérent)
     composé sur fond chroma -> stylisé en Pixel Art HD par FLUX 3 Image Klein (img2img)
     avec `denoise` contrôlé pour VERROUILLER la perspective plongeante !
  2. Le masque exact de Blender (légèrement dilaté) + détourage chroma -> contour ultra propre.
  3. L'ombre portée 3D réelle `<nom>_shadow.png` issue du shadow-catcher Cycles de Blender,
     calée au pixel près sur le même pivot au sol (z = 0) pour Unity `Ombre_Sol`.

Usage :
    python Tools/comfyui/styliser_60deg.py --lot pilote
    python Tools/comfyui/styliser_60deg.py --lot tout
"""
import argparse
import collections
import json
import math
import os
import sys
import time
import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, HERE)
from comfy_client import ComfyClient  # noqa: E402
from generer_village_128 import detourage_chroma, rendre_seamless, styliser_pixel_art_rgb  # noqa: E402

WORKFLOW_PATH = os.path.join(HERE, "workflows", "flux3_klein_t2i.json")
BLENDER_DIR = os.path.join(HERE, "gabarits_blender_60")
RAW_FLUX_DIR = os.path.join(HERE, "bruts_flux_60")
OUT_ROOT = os.path.join(ROOT, "Assets", "Art", "Village60")
MANIFEST_PATH = os.path.join(OUT_ROOT, "pivots_60deg.json")

CAM_ROT_X_DEG = 38.0  # identique à rendre_gabarits_60deg.py (52° plongeant)
SHADOW_ORTHO_MULT = 1.65  # identique à rendre_gabarits_60deg.py (capture toute l'ombre bas-droite)

STYLE_60 = (
    "High-definition 2D top-down 2.5D pixel art RPG sprite blending the warm cozy colors of Moonlighter (2018) "
    "with the rich handcrafted detail of Heroes of Hammerwatch II. "
    "Steep high-angle 60-degree downward camera view strictly preserving the exact 3D perspective, roof dominance, "
    "visible top surfaces and proportions of the input image. "
    "Crisp pixel clusters, clean dark warm brown-plum pixel outlines (never pure black), "
    "warm golden sunlight from upper-left, soft cool violet shadows on lower-right faces, "
    "handcrafted shingles, weathered wood grain, masonry texture, zero blur, zero photorealism, zero text, zero ground plane."
)

# ortho_scale (en mètres Blender) + world_scale (facteur d'échelle en unités Unity à 128 PPU)
# + denoise FLUX 3 Klein (assez élevé pour un vrai pixel art artisanal, assez bas pour verrouiller la perspective 60°!)
ASSETS_60 = {
    # --- BÂTIMENTS (6 archétypes, ~60° plongeant : 72% toit, 28% façade avant) ---
    "echoppe_marchand": {
        "subdir": "Batiments", "lot": "pilote", "chroma": "magenta",
        "ortho": 8.4, "wscale": 1.00, "denoise": 0.80, "seed": 7201, "colors": 96,
        "prompt": (
            "Cozy medieval fantasy merchant shop building seen from a steep 60-degree top-down RPG view. "
            "Large pitched roof of deep slate teal-blue handcrafted wooden shingles with central dormer window and stone chimney seen from above, "
            "short foreshortened cream plaster front facade with dark oak beams, arched wooden door, glowing honey window with flowers, "
            "and sloped red-and-cream striped canvas awning over a wooden counter displaying colorful potions and fruits. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "maison_sage": {
        "subdir": "Batiments", "lot": "batiments", "chroma": "magenta",
        "ortho": 9.0, "wscale": 1.00, "denoise": 0.80, "seed": 7202, "colors": 96,
        "prompt": (
            "Distinguished medieval village elder hall and scholar inn seen from a steep 60-degree top-down RPG view. "
            "Broad double-gabled pitched roof of rich sage-green handcrafted tiles with stone chimney seen from above, "
            "foreshortened cream stucco front wall with oak timber beams, double arched wooden entrance door, stone steps, small balcony and warm glowing amber windows. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "herboristerie": {
        "subdir": "Batiments", "lot": "batiments", "chroma": "cyan",
        "ortho": 8.0, "wscale": 1.00, "denoise": 0.72, "seed": 7213, "colors": 96,
        "prompt": (
            "Charming rustic medieval herbalist cottage seen from a steep 60-degree top-down front-facing RPG view "
            "with strictly horizontal roof ridge and front facade parallel to the bottom edge (NEVER rotated 45 degrees isometric). "
            "Dominant pitched roof of deep plum-purple handcrafted wooden shingles with stone chimney and trailing green ivy, "
            "short foreshortened cream plaster front facade with oak timber beams, arched wooden door, warm glowing window, "
            "and sloped forest-green canvas awning over an herb workbench with terracotta pots. "
            "Isolated on completely flat solid bright cyan #00FFFF background. " + STYLE_60
        ),
    },
    "forge_atelier": {
        "subdir": "Batiments", "lot": "batiments", "chroma": "magenta",
        "ortho": 8.2, "wscale": 1.00, "denoise": 0.73, "seed": 7214, "colors": 96,
        "prompt": (
            "Warm medieval village blacksmith forge workshop building seen from a steep 60-degree top-down RPG view. "
            "Complete closed pitched roof of weathered copper-brown handcrafted shingles, single sturdy masonry stone chimney on the right, "
            "short cream-and-timber front facade with arched wooden door and glowing window, "
            "plus an open sloped side timber lean-to shelter on the right covering a glowing orange stone forge hearth and iron anvil seen from above. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "cottage_terracotta": {
        "subdir": "Batiments", "lot": "batiments", "chroma": "magenta",
        "ortho": 7.2, "wscale": 0.96, "denoise": 0.80, "seed": 7205, "colors": 88,
        "prompt": (
            "Cozy compact medieval village cottage seen from a steep 60-degree top-down RPG view. "
            "Broad pitched roof of warm terracotta red-orange clay tiles with chunky tile rows and stone chimney seen from above, "
            "short foreshortened cream plaster front wall with oak beams, arched door, stone step and glowing shuttered windows with flower boxes. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "cottage_ocre": {
        "subdir": "Batiments", "lot": "batiments", "chroma": "magenta",
        "ortho": 7.2, "wscale": 0.96, "denoise": 0.80, "seed": 7206, "colors": 88,
        "prompt": (
            "Rustic medieval stone-and-timber village cottage seen from a steep 60-degree top-down RPG view. "
            "Broad pitched roof of warm golden-ochre and cinnamon wooden shingles with left gable and stone chimney seen from above, "
            "foreshortened warm stone-and-plaster front facade, oak beams, wooden door, glowing windows and trailing green ivy. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },

    # --- ARBRES & NATURE (60° plongeant + dômes feuillus denses façon HoH2 + Moonlighter) ---
    "arbre_sapin": {
        "subdir": "Nature", "lot": "pilote", "chroma": "magenta",
        "ortho": 6.4, "wscale": 0.86, "denoise": 0.80, "seed": 7301, "colors": 72,
        "prompt": (
            "Dense dark-emerald medieval forest pine conifer tree seen from a steep 60-degree top-down RPG view "
            "in the style of Heroes of Hammerwatch II. Layered spiky evergreen pine needle boughs viewed steeply from above, "
            "rich deep forest green with sunlit chartreuse needle tips on upper-left and deep cool shadow underneath, tiny brown trunk base peeking out. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "arbre_erable": {
        "subdir": "Nature", "lot": "nature", "chroma": "cyan",
        "ortho": 6.2, "wscale": 0.85, "denoise": 0.80, "seed": 7302, "colors": 72,
        "prompt": (
            "Lush autumn maple tree seen from a steep 60-degree top-down RPG view like Moonlighter (2018). "
            "Full billowing dome canopy viewed steeply from above in vibrant burnt orange, golden amber and warm honey yellow chunky leaf clusters, "
            "cool russet-plum shadow on lower-right, short stout brown trunk visible at bottom. "
            "Isolated on completely flat solid bright cyan #00FFFF background. " + STYLE_60
        ),
    },
    "arbre_chene": {
        "subdir": "Nature", "lot": "nature", "chroma": "magenta",
        "ortho": 6.4, "wscale": 0.90, "denoise": 0.80, "seed": 7303, "colors": 72,
        "prompt": (
            "Large lush green oak tree seen from a steep 60-degree top-down RPG view like Moonlighter and Heroes of Hammerwatch II. "
            "Full rounded billowing canopy viewed steeply from above in vibrant sunlit lime-green, rich leaf emerald and deep cool blue-green shaded lower lobes, "
            "short sturdy brown trunk base peeking out underneath. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "arbre_fruitier": {
        "subdir": "Nature", "lot": "nature", "chroma": "magenta",
        "ortho": 5.0, "wscale": 0.82, "denoise": 0.80, "seed": 7304, "colors": 72,
        "prompt": (
            "Charming compact village apple orchard tree seen from a steep 60-degree top-down RPG view. "
            "Rounded lush warm-green canopy seen from above dotted with bright red apples and tiny cream blossoms, short wooden trunk at base. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "rochers_moussus": {
        "subdir": "Nature", "lot": "nature", "chroma": "magenta",
        "ortho": 3.4, "wscale": 0.80, "denoise": 0.80, "seed": 7305, "colors": 56,
        "prompt": (
            "Cluster of weathered mossy forest boulders seen from a steep 60-degree top-down RPG view like Heroes of Hammerwatch II. "
            "Chunky grey-beige faceted stone rocks with soft green moss draped over the top surfaces, crisp pixel art shading. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "souche_buches": {
        "subdir": "Nature", "lot": "nature", "chroma": "magenta",
        "ortho": 3.4, "wscale": 0.80, "denoise": 0.80, "seed": 7306, "colors": 56,
        "prompt": (
            "Cut tree stump showing pale wood rings on top beside a mossy fallen oak log seen from a steep 60-degree top-down RPG view "
            "like Heroes of Hammerwatch II, rich weathered bark and small moss patches. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },

    # --- PROPS 2.5D 60° (dessus bien visibles + volume réel) ---
    "puits_central": {
        "subdir": "Props", "lot": "pilote", "chroma": "magenta",
        "ortho": 5.0, "wscale": 0.80, "denoise": 0.78, "seed": 7401, "colors": 80,
        "prompt": (
            "Medieval stone village water well seen from a steep 60-degree top-down RPG view. "
            "Thick round sandstone stone rim viewed from above showing shimmering turquoise water inside, "
            "wooden windlass posts and pitched slate-blue wooden shingle roof seen steeply from above. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "tonneaux_caisses": {
        "subdir": "Props", "lot": "pilote", "chroma": "magenta",
        "ortho": 3.4, "wscale": 0.78, "denoise": 0.78, "seed": 7402, "colors": 64,
        "prompt": (
            "Medieval wooden supply crate showing its full square wooden top lid and nailed planks, iron-banded oak barrel showing its round circular wooden top, "
            "and small terracotta ceramic amphora nestled together, seen from a steep 60-degree top-down RPG view like Moonlighter. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "etal_marche": {
        "subdir": "Props", "lot": "props", "chroma": "magenta",
        "ortho": 4.8, "wscale": 0.82, "denoise": 0.80, "seed": 7403, "colors": 80,
        "prompt": (
            "Medieval village market stall seen from a steep 60-degree top-down RPG view. "
            "Sloped striped red-and-cream canvas canopy roof seen steeply from above shading a wooden counter laden with woven baskets of apples, bread and herbs. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "charrette_bois": {
        "subdir": "Props", "lot": "props", "chroma": "magenta",
        "ortho": 4.8, "wscale": 0.80, "denoise": 0.80, "seed": 7404, "colors": 72,
        "prompt": (
            "Rustic medieval wooden merchant handcart seen from a steep 60-degree top-down RPG view looking down into the wooden cart bed "
            "packed with woven burlap grain sacks and a wooden shipping crate, spoked wheels and twin front wooden handles. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "banc_bois": {
        "subdir": "Props", "lot": "props", "chroma": "magenta",
        "ortho": 3.4, "wscale": 0.72, "denoise": 0.78, "seed": 7405, "colors": 56,
        "prompt": (
            "Medieval village wooden park bench seen from a steep 60-degree top-down RPG view, "
            "showing the full top honey-oak seat planks, top edge of the angled wooden backrest and carved stone supports. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "panneau_quetes": {
        "subdir": "Props", "lot": "props", "chroma": "magenta",
        "ortho": 3.8, "wscale": 0.76, "denoise": 0.80, "seed": 7406, "colors": 64,
        "prompt": (
            "Medieval wooden village notice board with a pitched shingled canopy roof seen from a steep 60-degree top-down RPG view, "
            "cream parchment notices pinned to the wooden board underneath the overhanging roof. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "tas_buches": {
        "subdir": "Props", "lot": "props", "chroma": "magenta",
        "ortho": 3.2, "wscale": 0.76, "denoise": 0.78, "seed": 7407, "colors": 56,
        "prompt": (
            "Neatly stacked pile of split oak firewood logs seen from a steep 60-degree top-down RPG view showing both the warm bark tops and pale cut ends. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "lanterne_rue": {
        "subdir": "Props", "lot": "props", "chroma": "magenta",
        "ortho": 4.2, "wscale": 0.76, "denoise": 0.80, "seed": 7408, "colors": 64,
        "prompt": (
            "Medieval wrought-iron village streetlamp post on a small stone base with a glowing warm golden hanging lantern seen from a steep 60-degree top-down RPG view. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "cloture_bois": {
        "subdir": "Props", "lot": "props", "chroma": "magenta",
        "ortho": 3.4, "wscale": 0.80, "denoise": 0.78, "seed": 7409, "colors": 48,
        "prompt": (
            "Low rustic medieval wooden garden fence section seen from a steep 60-degree top-down RPG view showing the round wooden post tops and sturdy horizontal timber rails. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "arche_entree": {
        "subdir": "Props", "lot": "props", "chroma": "magenta",
        "ortho": 7.6, "wscale": 0.85, "denoise": 0.72, "seed": 7420, "colors": 80,
        "prompt": (
            "Wide welcoming open medieval wooden village entrance archway seen from a steep 60-degree top-down front-facing RPG view. "
            "Horizontal pitched copper-brown shingled timber roof spanning high between two stout sandstone pillars on the far left and far right with small hanging glowing lanterns and ivy. "
            "The wide open archway space underneath between the two pillars is completely empty showing flat solid neon magenta #FF00FF background straight through (NO wall, NO floor, NO dark shadow box underneath). "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },

    # --- 6 PNJ EN VUE PLONGEANTE 60° (comme Will dans Moonlighter img 2/6 et PNJ HoH2 img 11/14) ---
    "pnj_marchande": {
        "subdir": "PNJ", "lot": "pilote", "chroma": "magenta",
        "ortho": 2.8, "wscale": 0.62, "denoise": 0.82, "seed": 7501, "colors": 64,
        "prompt": (
            "Cute top-down 2D pixel art RPG villager woman shopkeeper sprite seen from a steep 60-degree overhead RPG camera angle like Moonlighter (2018). "
            "Clearly looking down at the top of her brown hair, smiling chibi face, shoulders, cream blouse, burgundy apron and foreshortened legs/boots. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "pnj_forgeron": {
        "subdir": "PNJ", "lot": "pnj", "chroma": "magenta",
        "ortho": 2.8, "wscale": 0.65, "denoise": 0.82, "seed": 7502, "colors": 64,
        "prompt": (
            "Stout top-down 2D pixel art RPG village blacksmith sprite seen from a steep 60-degree overhead RPG camera angle like Moonlighter (2018). "
            "Looking down onto his wide-brimmed brown leather hat, broad shoulders, dark leather forge apron, beard and foreshortened boots. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "pnj_herboriste": {
        "subdir": "PNJ", "lot": "pnj", "chroma": "cyan",
        "ortho": 2.8, "wscale": 0.62, "denoise": 0.82, "seed": 7503, "colors": 64,
        "prompt": (
            "Gentle top-down 2D pixel art RPG village herbalist woman sprite seen from a steep 60-degree overhead RPG camera angle like Moonlighter (2018). "
            "Looking down at her forest-green hooded shawl, plum skirt, herb pouch and foreshortened boots. "
            "Isolated on completely flat solid bright cyan #00FFFF background. " + STYLE_60
        ),
    },
    "pnj_sage": {
        "subdir": "PNJ", "lot": "pnj", "chroma": "magenta",
        "ortho": 2.8, "wscale": 0.65, "denoise": 0.82, "seed": 7504, "colors": 64,
        "prompt": (
            "Wise elderly top-down 2D pixel art RPG village sage sprite seen from a steep 60-degree overhead RPG camera angle like Moonlighter (2018). "
            "Looking down at the top of his white hair, white beard, teal-and-ochre scholar robe and carved wooden staff. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "pnj_enfant": {
        "subdir": "PNJ", "lot": "pnj", "chroma": "magenta",
        "ortho": 2.8, "wscale": 0.56, "denoise": 0.82, "seed": 7505, "colors": 56,
        "prompt": (
            "Cheerful young top-down 2D pixel art RPG village child sprite seen from a steep 60-degree overhead RPG camera angle like Moonlighter (2018). "
            "Looking down at messy brown hair, yellow tunic, shorts and tiny boots. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "pnj_chien": {
        "subdir": "PNJ", "lot": "pnj", "chroma": "magenta",
        "ortho": 2.4, "wscale": 0.54, "denoise": 0.74, "seed": 7516, "colors": 48,
        "prompt": (
            "Single isolated cute fluffy golden-brown and cream dog wearing a tiny red bandana, standing alone on four paws, "
            "top-down 2D pixel art RPG animal sprite seen from a steep 60-degree overhead RPG camera angle like Moonlighter. "
            "ONLY the dog itself — strictly NO doghouse, NO kennel, NO building, NO props. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    # --- PASSE POLISH AAA : 9 nouveaux assets 52° (terrasse pierre, blé 2.5D, micro-narration, décals) ---
    "muret_terrasse_52": {
        "subdir": "Props", "lot": "polish", "chroma": "magenta",
        "ortho": 5.4, "wscale": 0.96, "denoise": 0.72, "seed": 7601, "colors": 72,
        "prompt": (
            "Horizontal medieval mossy stone terrace retaining wall segment seen from a steep 60-degree top-down front-facing RPG view "
            "with strictly horizontal top and bottom edges parallel to the bottom of the image (NOT rotated, NOT isometric). "
            "Chunky weathered warm sandstone and grey cut stone masonry blocks on the front face, topped with lush overhanging sunlit emerald grass sod and moss tufts. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "escalier_terrasse_52": {
        "subdir": "Props", "lot": "polish", "chroma": "magenta",
        "ortho": 5.8, "wscale": 0.98, "denoise": 0.72, "seed": 7602, "colors": 72,
        "prompt": (
            "Grand front-facing medieval village stone staircase seen from a steep 60-degree top-down RPG view "
            "strictly horizontal and parallel to the bottom edge (NOT rotated). "
            "Five broad worn warm cream-sandstone steps ascending straight up, flanked by two low chunky mossy stone cheek walls matching village masonry. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "ble_dore_touffe": {
        "subdir": "Nature", "lot": "polish", "chroma": "magenta",
        "ortho": 3.2, "wscale": 0.78, "denoise": 0.78, "seed": 7603, "colors": 56,
        "prompt": (
            "Thick lush patch of tall sunlit golden wheat stalks and warm yellow meadow grass blades in 2.5D volume seen from a steep 60-degree top-down RPG view "
            "just like Moonlighter (2018), billowing golden-amber wheat heads with warm ochre shaded base and crisp chunky pixel clusters. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "fougere_herbes": {
        "subdir": "Nature", "lot": "polish", "chroma": "magenta",
        "ortho": 2.6, "wscale": 0.74, "denoise": 0.78, "seed": 7604, "colors": 56,
        "prompt": (
            "Lush dense cluster of woodland green ferns and tall wild meadow grass tufts seen from a steep 60-degree top-down RPG view "
            "like Heroes of Hammerwatch II, vibrant sunlit lime-green frond tips with deep cool forest-green base shadows. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "panneau_direction": {
        "subdir": "Props", "lot": "polish", "chroma": "magenta",
        "ortho": 3.2, "wscale": 0.72, "denoise": 0.76, "seed": 7605, "colors": 56,
        "prompt": (
            "Cute medieval wooden village crossroads signpost on a small cobblestone base seen from a steep 60-degree top-down RPG view "
            "with two weathered oak arrow boards pointing left and right, blank weathered wood grain (strictly NO text or letters). "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "corde_linge": {
        "subdir": "Props", "lot": "polish", "chroma": "magenta",
        "ortho": 4.2, "wscale": 0.78, "denoise": 0.76, "seed": 7606, "colors": 64,
        "prompt": (
            "Cozy medieval village clothesline strung between two rustic wooden posts seen from a steep 60-degree top-down RPG view like Moonlighter (2018), "
            "with a teal tunic, cream linen cloth and burgundy shirt hanging neatly on the rope in a gentle breeze. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "jardiniere_pots": {
        "subdir": "Props", "lot": "polish", "chroma": "magenta",
        "ortho": 2.8, "wscale": 0.72, "denoise": 0.78, "seed": 7607, "colors": 64,
        "prompt": (
            "Charming rustic cottage garden cluster of wooden herb planter box and terracotta clay flowerpots blooming with marigolds, blue wildflowers and green herbs, "
            "seen from a steep 60-degree top-down RPG view like Moonlighter. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
    "tapis_feuilles_automne": {
        "subdir": "Nature", "lot": "polish", "chroma": "cyan", "no_shadow": True,
        "ortho": 2.8, "wscale": 0.80, "denoise": 0.80, "seed": 7608, "colors": 48,
        "prompt": (
            "Flat scattered ground cluster of fallen autumn maple leaves in burnt orange, crimson red and golden amber lying flat on the ground, "
            "seen from a steep 60-degree top-down RPG view like Heroes of Hammerwatch II, clean individual crisp pixel-art leaves with empty background between them. "
            "Isolated on completely flat solid bright cyan #00FFFF background. " + STYLE_60
        ),
    },
    "tapis_cailloux_mousse": {
        "subdir": "Nature", "lot": "polish", "chroma": "magenta", "no_shadow": True,
        "ortho": 2.8, "wscale": 0.78, "denoise": 0.78, "seed": 7609, "colors": 48,
        "prompt": (
            "Flat scattered ground cluster of worn warm sandstone stepping stones, tiny pebbles and small bright green moss patches lying flat on the ground, "
            "seen from a steep 60-degree top-down RPG view like Moonlighter and Heroes of Hammerwatch II. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_60
        ),
    },
}

SOLS_512 = {
    "sol_herbe_512": {
        "seed": 7701, "colors": 64,
        "prompt": (
            "Seamless tileable top-down 2D HD pixel art RPG meadow grass ground texture spanning a large 4x4 tile expanse, "
            "blending Moonlighter (2018) sunlit warm olive-lime grass with Heroes of Hammerwatch II rich organic grass tufts, subtle clover patches, "
            "varied blade clusters and a few tiny scattered white and cream wildflowers. Strictly flat straight top-down orthographic game floor texture, "
            "even diffuse lighting with zero vignette, zero dark border, zero grid lines, crisp handcrafted pixel art clusters, zero blur, zero photorealism."
        ),
    },
    "sol_terre_512": {
        "seed": 7712, "colors": 56,
        "prompt": (
            "Seamless tileable top-down 2D HD pixel art RPG medieval village packed dirt road ground texture spanning a large 4x4 tile expanse, "
            "calm smooth flat compacted warm ochre-tan and earthy light brown soil with a few sparse subtle tiny pebbles and delicate organic earth grain, "
            "style of Moonlighter and Heroes of Hammerwatch II. Strictly flat even diffuse lighting, zero diagonal ridges, zero dunes, zero waves, zero stripes, "
            "zero vignette, zero dark border, zero grid lines, clean readable pixel art, zero blur."
        ),
    },
    "sol_dalles_512": {
        "seed": 7703, "colors": 64,
        "prompt": (
            "Seamless tileable top-down 2D HD pixel art RPG medieval village courtyard floor made of LARGE weathered irregular stone flagstones (NOT tiny bricks), "
            "broad varied hand-cut sandstone, warm cream-beige and soft grey slabs with subtle worn cracks, dark earthy mortar joints and tiny tufts of green moss and grass peeking between a few cracks, "
            "style of Moonlighter town plaza and Heroes of Hammerwatch II. Strictly flat straight top-down orthographic game floor texture, "
            "even diffuse lighting with zero vignette, zero dark border, crisp handcrafted pixel art, zero blur."
        ),
    },
}


def _dp_seam_vertical(err):
    """Trouve le chemin vertical (de y=0 à y=h-1) de coût minimal dans une bande d'erreur (Efros-Freeman)."""
    h, bw = err.shape
    dp = err.copy()
    back = np.zeros((h, bw), dtype=np.int16)
    for y in range(1, h):
        prev = dp[y - 1]
        left = np.concatenate(([1e12], prev[:-1]))
        mid = prev
        right = np.concatenate((prev[1:], [1e12]))
        stacked = np.stack([left, mid, right], axis=0)
        choice = np.argmin(stacked, axis=0)
        dp[y] += stacked[choice, np.arange(bw)]
        back[y] = choice - 1
    path = np.zeros(h, dtype=np.int32)
    path[h - 1] = int(np.argmin(dp[h - 1]))
    for y in range(h - 2, -1, -1):
        path[y] = np.clip(path[y + 1] + back[y + 1, path[y + 1]], 0, bw - 1)
    return path


def rendre_seamless_efros(img_rgb, size=512):
    """
    Raccord seamless 100% net sans aucun fantôme ni flou (idéal pour dalles de pierre, herbe, terre) :
    1. Recadrage 88% + homogénéisation douce de luminosité macro (supprime le damier lumineux).
    2. Synthèse X puis Y par découpe de chemin de coût minimal (Efros-Freeman) avec micro-lissage de 3 px.
    """
    w0, h0 = img_rgb.size
    m = int(w0 * 0.06)
    crop = img_rgb.crop((m, m, w0 - m, h0 - m)).resize((size, size), Image.Resampling.LANCZOS)
    blur = crop.filter(ImageFilter.GaussianBlur(radius=64))
    a = np.asarray(crop, dtype=np.float32)
    b = np.asarray(blur, dtype=np.float32)
    mean_rgb = np.mean(a, axis=(0, 1), keepdims=True)
    a = np.clip(a - 0.85 * (b - mean_rgb), 0.0, 255.0)

    def _quilt_x(arr):
        h, w, _ = arr.shape
        shifted = np.roll(arr, w // 2, axis=1)
        band = w // 5  # bande centrale de recouvrement autour de la couture w//2
        x0 = w // 2 - band // 2
        x1 = x0 + band
        err = np.sum((shifted[:, x0:x1, :] - arr[:, x0:x1, :]) ** 2, axis=2)
        # Découpe gauche (shifted -> arr) et droite (arr -> shifted) pour refermer proprement sur la couture
        # Plus simple et garanti continu : on garde `shifted` à gauche de la couture dans la moitié gauche,
        # `arr` au centre sur la couture w//2, et `shifted` à droite via 2 chemins indépendants !
        q = band // 2
        p_left = _dp_seam_vertical(err[:, :q])
        p_right = _dp_seam_vertical(err[:, q:]) + q
        xs = np.arange(band)[None, :]
        mask_band = np.clip((xs - p_left[:, None] + 1.5) / 3.0, 0.0, 1.0) * np.clip((p_right[:, None] - xs + 1.5) / 3.0, 0.0, 1.0)
        out = shifted.copy()
        out[:, x0:x1, :] = shifted[:, x0:x1, :] * (1.0 - mask_band[:, :, None]) + arr[:, x0:x1, :] * mask_band[:, :, None]
        return out

    pass_x = _quilt_x(a)
    pass_xy = np.transpose(_quilt_x(np.transpose(pass_x, (1, 0, 2))), (1, 0, 2))
    return Image.fromarray(np.clip(pass_xy, 0, 255).astype(np.uint8), "RGB")


def generer_sols_512(client, forcer=False, retraiter=False):
    """Génère 3 grandes planches sol seamless 512x512 (4x4 tuiles 128px) sans répétition visible."""
    sol_dir = os.path.join(OUT_ROOT, "Sol")
    os.makedirs(sol_dir, exist_ok=True)
    os.makedirs(RAW_FLUX_DIR, exist_ok=True)

    for nom, spec in SOLS_512.items():
        raw_path = os.path.join(RAW_FLUX_DIR, f"{nom}.png")
        if not retraiter and (forcer or not os.path.exists(raw_path)):
            with open(WORKFLOW_PATH, encoding="utf-8") as f:
                wf = {k: v for k, v in json.load(f).items() if not k.startswith("_")}
            wf["4"]["inputs"]["text"] = spec["prompt"]
            wf["6"]["inputs"]["width"] = 1024
            wf["6"]["inputs"]["height"] = 1024
            wf["7"]["inputs"]["seed"] = spec["seed"]
            wf["7"]["inputs"]["denoise"] = 1.0
            wf["9"]["inputs"]["filename_prefix"] = f"caution_60/{nom}"
            t0 = time.time()
            pid = client.queue(wf)
            entry = client.wait(pid, timeout=1800)
            files = client.download_outputs(entry, RAW_FLUX_DIR)
            if not files:
                raise RuntimeError(f"Aucune sortie ComfyUI pour {nom}")
            if os.path.abspath(files[0]) != os.path.abspath(raw_path):
                os.replace(files[0], raw_path)
            print(f"[sol512] {nom} généré en {time.time() - t0:.1f} s", flush=True)
        elif not os.path.exists(raw_path):
            print(f"[skip] {nom} absent du cache", flush=True)
            continue

        img = Image.open(raw_path).convert("RGB")
        # Découpe Efros-Freeman sans couture (zéro fantôme sur les dalles et l'herbe !)
        seamless = rendre_seamless_efros(img, size=512)
        sheet_512 = styliser_pixel_art_rgb(seamless, (512, 512), n_colors=spec["colors"])
        dst = os.path.join(sol_dir, f"{nom}.png")
        sheet_512.save(dst)
        print(f"[ok-sol512] {dst} (512x512 seamless Efros-Freeman 4x4 tuiles)", flush=True)


def composer_sur_chroma(blender_rgba_path, chroma="magenta"):
    im = Image.open(blender_rgba_path).convert("RGBA")
    bg_col = (255, 0, 255, 255) if chroma == "magenta" else (0, 255, 255, 255)
    bg = Image.new("RGBA", im.size, bg_col)
    comp = Image.alpha_composite(bg, im).convert("RGB")
    tmp_path = blender_rgba_path.replace("_color.png", "_chroma.png")
    comp.save(tmp_path)
    return tmp_path, np.asarray(im)[:, :, 3]


def styliser_flux3_img2img(client, chroma_path, nom, prompt, seed, denoise=0.62, forcer=False):
    os.makedirs(RAW_FLUX_DIR, exist_ok=True)
    dst = os.path.join(RAW_FLUX_DIR, f"{nom}.png")
    if os.path.exists(dst) and not forcer:
        print(f"[cache] {nom}.png déjà stylisé")
        return dst

    with open(WORKFLOW_PATH, encoding="utf-8") as f:
        wf = {k: v for k, v in json.load(f).items() if not k.startswith("_")}

    uploaded = client.upload_image(chroma_path)
    wf["4"]["inputs"]["text"] = prompt
    wf["10"] = {"class_type": "LoadImage", "inputs": {"image": uploaded}}
    wf["11"] = {"class_type": "VAEEncode", "inputs": {"pixels": ["10", 0], "vae": ["3", 0]}}
    # Remplace le latent vide par le rendu Blender 60° encodé + denoise contrôlé !
    wf.pop("6", None)
    wf["7"]["inputs"]["latent_image"] = ["11", 0]
    wf["7"]["inputs"]["seed"] = seed
    wf["7"]["inputs"]["denoise"] = denoise
    wf["9"]["inputs"]["filename_prefix"] = f"caution_60/{nom}"

    t0 = time.time()
    pid = client.queue(wf)
    entry = client.wait(pid, timeout=1800)
    files = client.download_outputs(entry, RAW_FLUX_DIR)
    if not files:
        raise RuntimeError(f"Aucune sortie ComfyUI pour {nom}")
    if os.path.abspath(files[0]) != os.path.abspath(dst):
        os.replace(files[0], dst)
    print(f"[flux3-60] {nom}.png (denoise={denoise}) en {time.time() - t0:.1f} s", flush=True)
    return dst


def dilater_masque(mask_bool, rayon=22):
    """Dilate le masque 3D Blender pour autoriser le détail pixel art (tuiles, feuilles) tout en bloquant les débris."""
    m_img = Image.fromarray(np.where(mask_bool, 255, 0).astype(np.uint8), "L")
    # MaxFilter par passes de taille 15 (rapide sans scipy)
    d = m_img
    rest = rayon
    while rest > 0:
        k = min(rest, 7) * 2 + 1
        d = d.filter(ImageFilter.MaxFilter(k))
        rest -= 7
    return np.asarray(d) > 128


def filtrer_ilots_parasites(mask_bool, min_ratio=0.004, min_px=28):
    """Supprime les minuscules pixels isolés hors silhouette sans jamais toucher les détails légitimes (ex. poignée, oiseau, lanterne)."""
    h, w = mask_bool.shape
    total = int(mask_bool.sum())
    if total == 0:
        return mask_bool
    seuil = max(8, min(min_px, int(total * min_ratio)))
    vis = np.zeros((h, w), dtype=bool)
    out = mask_bool.copy()
    ys, xs = np.nonzero(mask_bool)
    for sy, sx in zip(ys.tolist(), xs.tolist()):
        if vis[sy, sx]:
            continue
        comp = []
        q = collections.deque([(sy, sx)])
        vis[sy, sx] = True
        while q:
            cy, cx = q.popleft()
            comp.append((cy, cx))
            for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                if 0 <= ny < h and 0 <= nx < w and not vis[ny, nx] and mask_bool[ny, nx]:
                    vis[ny, nx] = True
                    q.append((ny, nx))
        if len(comp) < seuil:
            for cy, cx in comp:
                out[cy, cx] = False
    return out


def finaliser_sprite_et_ombre(nom, spec, flux_path, blender_alpha, shadow_blender_path):
    """
    1. Détoure la sortie FLUX 3 Klein avec chroma propre (BFS extérieur + poches chroma intérieures + despill)
       et garde-fou masque Blender généreux (+90 px) pour ne jamais rogner un détail stylisé par FLUX.
    2. Met à l'échelle exacte 128 PPU (1 m Blender * wscale = 128 px).
    3. Recadre au contenu tout en conservant l'origine exacte du centre Blender pour que
       l'ombre portée 3D `<nom>_shadow.png` s'aligne AU PIXEL PRÈS dans Unity !
    """
    out_dir = os.path.join(OUT_ROOT, spec["subdir"])
    sh_dir = os.path.join(OUT_ROOT, "Ombres")
    os.makedirs(out_dir, exist_ok=True)
    os.makedirs(sh_dir, exist_ok=True)

    flux_rgb = Image.open(flux_path).convert("RGB")
    rgba = detourage_chroma(flux_rgb, chroma=spec["chroma"])
    arr = np.asarray(rgba).copy()

    # Taille cible exacte du canevas complet 1024 -> 128 PPU
    color_full_px = max(64, int(round(spec["ortho"] * spec["wscale"] * 128.0)))
    # Prémultiplier avant Lanczos (zéro halo sombre ni frange chroma)
    fa = arr.astype(np.float32)
    an = fa[:, :, 3:4] / 255.0
    pre = Image.fromarray(np.clip(np.concatenate([fa[:, :, :3] * an, fa[:, :, 3:4]], axis=2), 0, 255).astype(np.uint8), "RGBA")
    resized = pre.resize((color_full_px, color_full_px), Image.Resampling.LANCZOS)
    ra = np.asarray(resized, dtype=np.float32)
    a_out = filtrer_ilots_parasites(ra[:, :, 3] >= 120.0)
    denom = np.maximum(ra[:, :, 3:4] / 255.0, 1e-3)
    rgb_out = np.where(a_out[..., None], np.clip(ra[:, :, :3] / denom, 0, 255), 0.0)

    # Raffinement pixel art HD net
    rgb_img = Image.fromarray(rgb_out.astype(np.uint8), "RGB")
    rgb_sharp = rgb_img.filter(ImageFilter.UnsharpMask(radius=0.85, percent=120, threshold=3))
    rgb_q = rgb_sharp.quantize(colors=spec["colors"], method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
    qa = np.asarray(rgb_q, dtype=np.uint8)
    full_sprite = np.zeros((color_full_px, color_full_px, 4), dtype=np.uint8)
    full_sprite[:, :, :3] = np.where(a_out[..., None], qa, 0)
    full_sprite[:, :, 3] = np.where(a_out, 255, 0)

    # Boîte englobante du sprite + calcul du pivot au pied (bas du sprite, centré sur le centre X Blender !)
    ys, xs = np.nonzero(full_sprite[:, :, 3] > 0)
    if len(xs) == 0:
        raise RuntimeError(f"Sprite vide après détourage pour {nom}")
    x0, x1 = max(0, int(xs.min()) - 4), min(color_full_px, int(xs.max()) + 5)
    y0, y1 = max(0, int(ys.min()) - 4), min(color_full_px, int(ys.max()) + 5)
    cropped = full_sprite[y0:y1, x0:x1].copy()
    cw, ch = x1 - x0, y1 - y0

    # Harmonisation colorimétrique & fondu touffes d'herbe sur le haut du muret nord pour qu'il se fonde dans sol_herbe_512
    if nom == "muret_terrasse_52":
        cf = cropped.astype(np.float32)
        yy_m = np.arange(ch, dtype=np.float32)[:, None]
        xx_m = np.arange(cw, dtype=np.float32)[None, :]
        # Zone herbeuse supérieure (vert dominant dans la moitié haute)
        is_grass = (yy_m < ch * 0.56) & (cf[:, :, 1] > cf[:, :, 0] * 0.92) & (cf[:, :, 1] > cf[:, :, 2] * 1.12)
        cf[:, :, 0] = np.where(is_grass, np.clip(cf[:, :, 0] * 0.90, 0, 255), cf[:, :, 0])
        cf[:, :, 1] = np.where(is_grass, np.clip(cf[:, :, 1] * 0.77, 0, 255), cf[:, :, 1])
        cf[:, :, 2] = np.where(is_grass, np.clip(cf[:, :, 2] * 0.62, 0, 255), cf[:, :, 2])
        # Fondu progressif du plateau d'herbe supérieur (y = 28..88) pour laisser apparaître la prairie texturée 512px sans couture ni ligne droite,
        # tout en gardant 100% opaque la retombée de brins d'herbe au-dessus des pierres !
        tuft = (np.sin(xx_m * 0.16) * 6.0 + np.sin(xx_m * 0.48 + 1.2) * 3.5 + np.cos(xx_m * 1.05) * 2.0)
        top_fade = np.clip((yy_m - (44.0 + tuft)) / 42.0, 0.0, 1.0)
        cf[:, :, 3] = np.where(yy_m < 105.0, cf[:, :, 3] * top_fade, cf[:, :, 3])
        cropped = np.clip(cf, 0, 255).astype(np.uint8)

    # Le centre caméra Blender est (color_full_px/2, color_full_px/2) en coordonnées image.
    # Le point d'ancrage au sol de référence = (center_x, y_bottom_sprite - 4px)
    anchor_x_full = color_full_px * 0.5
    anchor_y_full = float(ys.max()) - 2.0  # bas exact du pied du bâtiment / tronc / bottes

    # Pivot normalisé Unity (X: 0..1 gauche->droite, Y: 0..1 BAS->HAUT !)
    piv_x = (anchor_x_full - x0) / float(cw)
    piv_y = (y1 - anchor_y_full) / float(ch)

    sprite_path = os.path.join(out_dir, f"{nom}.png")
    Image.fromarray(cropped, "RGBA").save(sprite_path)

    # --- OMBRE PORTÉE 3D RÉELLE DE BLENDER (même ancrage monde exact, vers BAS-DROITE !) ---
    # L'ombre a été rendue avec ortho_scale * SHADOW_ORTHO_MULT autour du MÊME centre caméra !
    if spec.get("no_shadow"):
        sh_crop = np.zeros((16, 16, 4), dtype=np.uint8)
        spiv_x, spiv_y = 0.5, 0.5
    else:
        sh_full_px = max(64, int(round(spec["ortho"] * SHADOW_ORTHO_MULT * spec["wscale"] * 128.0)))
        sh_raw = Image.open(shadow_blender_path).convert("RGBA").resize((sh_full_px, sh_full_px), Image.Resampling.LANCZOS)
        sh_arr = np.asarray(sh_raw, dtype=np.float32)
        # Retire le voile ambiant résiduel du shadow-catcher Cycles (<= 22 -> 0 strict)
        sh_alpha = np.clip((sh_arr[:, :, 3] - 22.0) * 0.58, 0.0, 126.0)
        fade = min(64, sh_full_px // 6)
        if fade > 4:
            ramp = np.linspace(0.0, 1.0, fade, dtype=np.float32)
            wx = np.ones(sh_full_px, dtype=np.float32)
            wx[:fade] = ramp
            wx[-fade:] = ramp[::-1]
            wy = np.ones(sh_full_px, dtype=np.float32)
            wy[:fade] = ramp
            wy[-fade:] = ramp[::-1]
            sh_alpha *= wy[:, None] * wx[None, :]
        sh_alpha_img = Image.fromarray(sh_alpha.astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(radius=1.6))
        sh_alpha_u8 = np.asarray(sh_alpha_img, dtype=np.uint8)
        sh_alpha_u8 = np.where(sh_alpha_u8 <= 4, 0, sh_alpha_u8).astype(np.uint8)

        sh_rgba = np.zeros((sh_full_px, sh_full_px, 4), dtype=np.uint8)
        sh_rgba[:, :, 0] = 24
        sh_rgba[:, :, 1] = 20
        sh_rgba[:, :, 2] = 44
        sh_rgba[:, :, 3] = sh_alpha_u8

        sys_s, sxs_s = np.nonzero(sh_rgba[:, :, 3] > 4)
        if len(sxs_s) > 0:
            sx0, sx1 = max(0, int(sxs_s.min()) - 4), min(sh_full_px, int(sxs_s.max()) + 5)
            sy0, sy1 = max(0, int(sys_s.min()) - 4), min(sh_full_px, int(sys_s.max()) + 5)
            sh_crop = sh_rgba[sy0:sy1, sx0:sx1]
            dx_anchor = anchor_x_full - (color_full_px * 0.5)
            dy_anchor = anchor_y_full - (color_full_px * 0.5)
            sh_ax = (sh_full_px * 0.5) + dx_anchor
            sh_ay = (sh_full_px * 0.5) + dy_anchor
            spiv_x = (sh_ax - sx0) / float(sx1 - sx0)
            spiv_y = (sy1 - sh_ay) / float(sy1 - sy0)
        else:
            sh_crop = np.zeros((16, 16, 4), dtype=np.uint8)
            spiv_x, spiv_y = 0.5, 0.5

    sh_path = os.path.join(sh_dir, f"{nom}_shadow.png")
    Image.fromarray(sh_crop, "RGBA").save(sh_path)
    print(f"[ok-60] {nom} -> sprite {cw}x{ch} piv=({piv_x:.3f},{piv_y:.3f}) | ombre {sh_crop.shape[1]}x{sh_crop.shape[0]} piv=({spiv_x:.3f},{spiv_y:.3f})", flush=True)
    return {
        "sprite_rel": f"{spec['subdir']}/{nom}.png",
        "sprite_pivot": [round(piv_x, 4), round(piv_y, 4)],
        "shadow_rel": f"Ombres/{nom}_shadow.png",
        "shadow_pivot": [round(spiv_x, 4), round(spiv_y, 4)],
    }


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--lot", choices=["pilote", "batiments", "nature", "props", "pnj", "polish", "sols512", "tout"], default="pilote")
    ap.add_argument("--seul")
    ap.add_argument("--forcer", action="store_true")
    ap.add_argument("--retraiter", action="store_true")
    ap.add_argument("--denoise", type=float, help="Force un denoise custom pour test")
    args = ap.parse_args()
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")

    os.makedirs(OUT_ROOT, exist_ok=True)
    manifest = {}
    if os.path.exists(MANIFEST_PATH):
        with open(MANIFEST_PATH, encoding="utf-8") as f:
            manifest = json.load(f)

    client = None if args.retraiter else ComfyClient()

    if args.lot in ("sols512", "tout") and not args.seul:
        generer_sols_512(client, forcer=args.forcer, retraiter=args.retraiter)
        if args.lot == "sols512":
            return

    for nom, spec in ASSETS_60.items():
        if args.seul:
            if nom != args.seul:
                continue
        elif args.lot != "tout" and spec["lot"] != args.lot:
            continue

        b_color = os.path.join(BLENDER_DIR, f"{nom}_color.png")
        b_shadow = os.path.join(BLENDER_DIR, f"{nom}_shadow.png")
        if not os.path.exists(b_color) or not os.path.exists(b_shadow):
            raise FileNotFoundError(f"Gabarit Blender manquant : {b_color}. Lancer rendre_gabarits_60deg.py d'abord.")

        chroma_path, b_alpha = composer_sur_chroma(b_color, chroma=spec["chroma"])
        flux_path = os.path.join(RAW_FLUX_DIR, f"{nom}.png")
        if not args.retraiter:
            dn = args.denoise if args.denoise is not None else spec["denoise"]
            flux_path = styliser_flux3_img2img(client, chroma_path, nom, spec["prompt"], spec["seed"], denoise=dn, forcer=args.forcer)
        elif not os.path.exists(flux_path):
            print(f"[skip] {nom}.png absent du cache brut", flush=True)
            continue

        manifest[nom] = finaliser_sprite_et_ombre(nom, spec, flux_path, b_alpha, b_shadow)
        with open(MANIFEST_PATH, "w", encoding="utf-8") as f:
            json.dump(manifest, f, indent=2, ensure_ascii=False)


if __name__ == "__main__":
    main()
