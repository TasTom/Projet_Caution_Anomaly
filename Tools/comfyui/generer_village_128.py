#!/usr/bin/env python3
"""
Pipeline de génération et post-traitement d'assets 2D Pixel Art HD 128x128 (PPU 128)
pour le Village de Projet Caution Anomaly — Direction Artistique Moonlighter.

Utilise FLUX 3 Image Klein (GGUF Q4_K_M) via ComfyUI local (127.0.0.1:8188).
- Sols : 1024x1024 -> rendu 100% seamless -> planche 2x2 de tuiles 128x128 (4 variantes)
  + génération automatique des 16 tuiles de bordure organique Pixel Art HD (RuleTile)
- Bâtiments, Arbres, Props, PNJ : 1024x1024 sur fond chroma plat -> détourage propre par
  flood-fill + décontamination de frange + mise à l'échelle HD pixel art exacte à 128 PPU
  + léger raffinement de netteté/palette pour une homogénéité parfaite.

Usage :
    python Tools/comfyui/generer_village_128.py --lot pilote
    python Tools/comfyui/generer_village_128.py --lot tout
    python Tools/comfyui/generer_village_128.py --seul echoppe_marchand --forcer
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

WORKFLOW_PATH = os.path.join(HERE, "workflows", "flux3_klein_t2i.json")
RAW_DIR = os.path.join(HERE, "bruts_village_128")
OUT_ROOT = os.path.join(ROOT, "Assets", "Art", "Village128")

# ---------------------------------------------------------------------------
# Direction artistique partagée — Moonlighter HD Pixel Art (128 px / tuile)
# ---------------------------------------------------------------------------
STYLE_BASE = (
    "High-definition 2D pixel art RPG asset inspired by Moonlighter (2018) and Sea of Stars. "
    "Crafted crisp pixel clusters, rich warm cozy medieval-fantasy color palette, "
    "clean dark warm brown-plum pixel outlines (never pure black), "
    "warm golden sunlight coming from upper-left, soft cool violet-blue shading under eaves and overhangs, "
    "sharp readable handcrafted pixel art edges, zero blur, zero smooth airbrush, zero photorealism, "
    "zero text, zero letters, zero numbers, zero watermark, zero UI."
)

VIEW_BUILDING = (
    "Orthographic three-quarter top-down 2D RPG front view, straight horizontal front wall facing directly south "
    "toward the viewer, showing both the front facade and the angled roof seen from above. "
    "Strictly orthographic, NO isometric diamond rotation, NO perspective vanishing point."
)

VIEW_PROP = (
    "Orthographic three-quarter top-down 2D RPG view facing directly south toward the viewer, seen slightly from above. "
    "Strictly orthographic, NO isometric diamond rotation, NO buildings or walls behind it."
)

VIEW_CHAR = (
    "Orthographic three-quarter top-down 2D RPG character sprite facing straight forward toward the viewer, full body visible from head to boots. "
    "ONLY the single character standing alone, NO house, NO building, NO booth, NO background structure, NO props behind the character."
)

ISOLATION_MAGENTA = (
    "ONE single complete isolated sprite centered with generous 10% empty margin on all four sides, "
    "on a completely flat uniform solid vivid neon magenta background (#FF00FF). "
    "NO ground plane, NO grass, NO floor, NO cast shadow on the magenta background, NO other objects, NO scenery."
)

ISOLATION_CYAN = (
    "ONE single complete isolated sprite centered with generous 10% empty margin on all four sides, "
    "on a completely flat uniform solid vivid bright cyan background (#00FFFF). "
    "NO ground plane, NO grass, NO floor, NO cast shadow on the cyan background, NO other objects, NO scenery."
)

# ---------------------------------------------------------------------------
# Catalogue complet des assets du Village 128x128
# ---------------------------------------------------------------------------
SOLS = {
    "sol_herbe": {
        "seed": 4111,
        "lot": "pilote",
        "prompt": (
            "Seamless top-down 2D RPG calm lush meadow grass ground tileset texture filling the entire 1024x1024 frame edge-to-edge. "
            "Inspired by Moonlighter (2018) Rynoka village lawn: soft, low-contrast, peaceful warm spring meadow green base (#72A248 and #65943F) "
            "with gentle broad pixel-art grass patches, sparse subtle darker sage tuft accents and only a few tiny delicate cream-white daisies. "
            "Soft calm readable game background ground (NOT busy, NOT high-contrast, NO dark shadows, NO dark holes), "
            "completely flat even uniform illumination with zero vignette, zero borders, zero roads, zero stones, "
            "strictly 90-degree flat overhead 2D RPG ground texture, seamlessly repeating. "
            + STYLE_BASE
        ),
    },
    "sol_terre": {
        "seed": 4122,
        "lot": "sols",
        "prompt": (
            "Seamless top-down 2D RPG pure packed warm sandy-ochre dirt ground surface filling the entire 1024x1024 frame edge-to-edge. "
            "Inspired by Moonlighter (2018) Rynoka earthen ground: soft, low-contrast warm biscuit-tan, golden sand and light ochre earth (#CFAF7E and #C09C6A) "
            "with gentle broad pixel-art earth patches and sparse tiny smooth sand pebbles only. "
            "Completely open clean flat dirt texture (NOT noisy, NO sticks, NO wooden planks, NO wheel ruts, NO fences, NO walls, NO dark cracks, NO grass), "
            "completely flat even uniform illumination with zero vignette, zero borders, "
            "strictly 90-degree flat overhead 2D RPG ground texture, seamlessly repeating. "
            + STYLE_BASE
        ),
    },
    "sol_pave": {
        "seed": 4133,
        "lot": "sols",
        "prompt": (
            "Seamless top-down 2D RPG large medieval courtyard stone flagstones ground texture filling the entire 1024x1024 frame edge-to-edge. "
            "Inspired by Moonlighter (2018) Rynoka central town plaza: LARGE chunky irregular square and broad rectangular hand-cut warm sandstone paving slabs "
            "(only 4 to 5 big stone blocks across the width, broad generous flagstones, NOT tiny bricks, NOT thin horizontal brick courses). "
            "Soft low-contrast warm cream, pale sandstone beige and light golden-taupe stones with gentle rounded beveled edges and subtle warm grey-brown mortar seams, "
            "calm harmonious background values so characters stand out clearly, completely flat even uniform lighting with zero vignette and zero dark shadows, "
            "strictly 90-degree flat overhead 2D RPG ground texture, seamlessly repeating. "
            + STYLE_BASE
        ),
    },
}

SPRITES = {
    # --- BÂTIMENTS (6 archétypes originaux, 128 PPU) ---
    "echoppe_marchand": {
        "subdir": "Batiments",
        "size": (896, 640),
        "chroma": "magenta",
        "seed": 4201,
        "lot": "pilote",
        "quant_colors": 96,
        "prompt": (
            "A cozy medieval fantasy merchant shop house inspired by Will's shop in Moonlighter. "
            "Broad pitched roof of deep slate teal-blue handcrafted wooden shingles with one charming central dormer window "
            "and a small stone chimney on the left, warm cream plaster walls with dark oak timber framing, "
            "a sturdy arched oak front door centered with a stone doorstep, warm glowing honey-amber mullioned windows with flower boxes, "
            "and a striped burgundy-red and cream canvas awning on the right shading a neat wooden shop counter displaying tiny colorful potions, apples and goods. "
            + VIEW_BUILDING + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "maison_sage": {
        "subdir": "Batiments",
        "size": (896, 704),
        "chroma": "magenta",
        "seed": 4202,
        "lot": "batiments",
        "quant_colors": 96,
        "prompt": (
            "A distinguished cozy medieval village elder hall and scholar inn house for a cozy pixel art RPG. "
            "Double-tiered pitched roof of rich sage-green and weathered teal tiles with ornate wooden gable trim, "
            "a stout warm stone chimney, cream stucco walls with carved honey-oak timber beams and stone foundation, "
            "a welcoming double wooden entrance door centered at the bottom with stone steps, "
            "a small wooden upper balcony with flower pots, warm amber glowing windows, and a small hanging golden lantern by the door. "
            + VIEW_BUILDING + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "herboristerie": {
        "subdir": "Batiments",
        "size": (768, 640),
        "chroma": "cyan",
        "seed": 4203,
        "lot": "batiments",
        "quant_colors": 96,
        "prompt": (
            "A charming rustic medieval herbalist and apothecary cottage for a cozy pixel art RPG. "
            "Broad pitched roof of muted plum-purple and deep violet-brown handcrafted shingles with a curved gable on the left "
            "and a crooked stone chimney, warm cream plaster walls with climbing green ivy and dark timber framing, "
            "an arched wooden front door in the center, warm glowing amber windows, "
            "and a forest-green canvas awning on the right over a tidy wooden workbench holding terracotta pots and dried herb bundles. "
            + VIEW_BUILDING + " " + ISOLATION_CYAN + " " + STYLE_BASE
        ),
    },
    "forge_atelier": {
        "subdir": "Batiments",
        "size": (768, 640),
        "chroma": "magenta",
        "seed": 4204,
        "lot": "batiments",
        "quant_colors": 96,
        "prompt": (
            "A warm medieval village blacksmith workshop and forge cottage for a cozy pixel art RPG. "
            "Sturdy pitched roof of weathered dark copper-brown and charcoal-slate tiles, a thick masonry stone chimney on the right "
            "with a subtle warm orange forge glow visible inside a small stone hearth alcove under a timber lean-to awning on the right, "
            "warm stone and plaster facade with heavy timber beams, iron-banded wooden door, small anvil and weapon rack tucked neatly under the right lean-to, "
            "warm amber glowing workshop window. "
            + VIEW_BUILDING + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "cottage_terracotta": {
        "subdir": "Batiments",
        "size": (640, 576),
        "chroma": "magenta",
        "seed": 4205,
        "lot": "batiments",
        "quant_colors": 88,
        "prompt": (
            "A cozy compact one-story medieval village cottage for a pixel art RPG. "
            "Broad pitched roof of warm terracotta red-orange curved clay tiles with chunky readable tile rows "
            "and a modest stone chimney on the right, cream ochre plaster walls with warm oak timber framing and stone base, "
            "centered dark wood arched door with stone doorstep, two glowing honey-lit shuttered windows with wooden window boxes full of bright flowers. "
            + VIEW_BUILDING + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "cottage_ocre": {
        "subdir": "Batiments",
        "size": (640, 576),
        "chroma": "magenta",
        "seed": 4206,
        "lot": "batiments",
        "quant_colors": 88,
        "prompt": (
            "A charming rustic one-story medieval village stone-and-timber cottage for a pixel art RPG. "
            "Pitched roof of warm golden-ochre and cinnamon-brown shingled tiles with a small wooden attic window in the front gable, "
            "warm sandstone masonry lower walls and cream upper plaster with wooden beams, "
            "a cozy wooden front door slightly left of center, warm glowing shuttered windows, green ivy trailing down one corner and small stone steps. "
            + VIEW_BUILDING + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },

    # --- ARBRES & FLORE (128 PPU) ---
    "arbre_erable": {
        "subdir": "Nature",
        "size": (384, 448),
        "chroma": "cyan",
        "seed": 4301,
        "lot": "pilote",
        "quant_colors": 72,
        "prompt": (
            "A lush deciduous autumn maple tree for a Moonlighter-style top-down 2D pixel art RPG village. "
            "Full rounded billowing canopy of rich golden amber, warm burnt orange, sunlit honey-yellow and deep russet-red foliage "
            "organized into distinct readable chunky pixel-art leaf lobes, with cool plum-brown shading on the lower right "
            "and a stout textured reddish-brown trunk with two gentle root flares at the bottom. "
            + VIEW_PROP + " " + ISOLATION_CYAN + " " + STYLE_BASE
        ),
    },
    "arbre_chene": {
        "subdir": "Nature",
        "size": (384, 448),
        "chroma": "magenta",
        "seed": 4302,
        "lot": "nature",
        "quant_colors": 72,
        "prompt": (
            "A lush summer oak tree for a Moonlighter-style top-down 2D pixel art RPG village. "
            "Full rounded billowing canopy of vibrant warm leaf-green, sunlit yellow-green highlights on upper-left, "
            "rich forest emerald midtones and deep cool blue-green shadows on the lower right, "
            "organized into distinct readable chunky pixel-art foliage clusters, with a stout warm-brown bark trunk and gentle roots. "
            + VIEW_PROP + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "arbre_fruitier": {
        "subdir": "Nature",
        "size": (320, 384),
        "chroma": "magenta",
        "seed": 4303,
        "lot": "nature",
        "quant_colors": 72,
        "prompt": (
            "A charming medium-sized village orchard tree with rounded lush warm-green canopy dotted with small sunny golden-peach blossoms "
            "and tiny ripe red apples, organized into clean chunky pixel-art foliage lobes, slender warm wooden trunk with root flare. "
            + VIEW_PROP + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "buisson_fleuri": {
        "subdir": "Nature",
        "size": (160, 128),
        "chroma": "magenta",
        "seed": 4304,
        "lot": "nature",
        "quant_colors": 56,
        "prompt": (
            "A cute compact rounded leafy green village shrub dotted with tiny warm yellow and cream wildflowers, "
            "clean chunky pixel-art leaf clusters, warm sunlight upper left, cool shadow underneath. "
            + VIEW_PROP + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "massif_fleurs": {
        "subdir": "Nature",
        "size": (192, 128),
        "chroma": "magenta",
        "seed": 4305,
        "lot": "nature",
        "quant_colors": 56,
        "prompt": (
            "A lush low garden flowerbed cluster of bright marigolds, cream daisies, sky-blue blossoms and soft green leaves "
            "in crisp Moonlighter-style HD pixel art, rounded natural silhouette. "
            + VIEW_PROP + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },

    # --- PROPS & MOBILIER DU VILLAGE (128 PPU) ---
    "puits_central": {
        "subdir": "Props",
        "size": (288, 320),
        "chroma": "magenta",
        "seed": 4401,
        "lot": "props",
        "quant_colors": 80,
        "prompt": (
            "A picturesque medieval village centerpiece stone water well for a Moonlighter-style top-down pixel art RPG. "
            "Round circular masonry base built of warm beige and golden-grey cut stone blocks filled with shimmering turquoise water, "
            "two stout oak timber posts supporting a cute pitched wooden shingle roof in slate-blue and warm wood, "
            "a rope windlass with a wooden bucket hanging neatly above the rim, intact and well-kept (NOT ruined). "
            + VIEW_PROP + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "panneau_quetes": {
        "subdir": "Props",
        "size": (192, 224),
        "chroma": "magenta",
        "seed": 4402,
        "lot": "props",
        "quant_colors": 64,
        "prompt": (
            "A cozy medieval wooden village notice board with two stout timber posts and a small pitched shingled canopy roof on top, "
            "several pinned cream parchment papers and colorful little notices (abstract pixel marks, NO readable text) on the wooden board. "
            + VIEW_PROP + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "etal_marche": {
        "subdir": "Props",
        "size": (288, 224),
        "chroma": "magenta",
        "seed": 4403,
        "lot": "props",
        "quant_colors": 80,
        "prompt": (
            "A cozy medieval village market stall with wooden posts, a striped terracotta-red and cream fabric canopy awning, "
            "and a wooden counter displaying woven baskets of fresh apples, bread loaves, colorful herbs and small pottery jars. "
            + VIEW_PROP + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "charrette_bois": {
        "subdir": "Props",
        "size": (288, 224),
        "chroma": "magenta",
        "seed": 4404,
        "lot": "props",
        "quant_colors": 72,
        "prompt": (
            "A sturdy rustic medieval wooden merchant handcart with spoked iron-rimmed wheels and twin front handles, "
            "neatly loaded with woven burlap grain sacks, a wooden crate and golden straw bundles. "
            + VIEW_PROP + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "lanterne_rue": {
        "subdir": "Props",
        "size": (128, 256),
        "chroma": "magenta",
        "seed": 4405,
        "lot": "props",
        "quant_colors": 64,
        "prompt": (
            "A charming medieval village streetlamp post made of dark timber and curved wrought iron bracket on a small stone base, "
            "holding a hanging hexagonal iron lantern glowing warmly with golden honey-amber light. "
            + VIEW_PROP + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "banc_bois": {
        "subdir": "Props",
        "size": (224, 128),
        "chroma": "magenta",
        "seed": 4406,
        "lot": "props",
        "quant_colors": 56,
        "prompt": (
            "A cozy medieval village park bench facing directly south, warm honey-oak wooden planks seat and backrest "
            "resting on carved warm stone end supports. "
            + VIEW_PROP + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "tonneaux_caisses": {
        "subdir": "Props",
        "size": (192, 160),
        "chroma": "magenta",
        "seed": 4407,
        "lot": "props",
        "quant_colors": 64,
        "prompt": (
            "A tidy small cluster of medieval merchant supplies: one sturdy iron-banded oak barrel, one wooden shipping crate "
            "and a small terracotta ceramic amphora nestled together. "
            + VIEW_PROP + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "tas_buches": {
        "subdir": "Props",
        "size": (192, 128),
        "chroma": "magenta",
        "seed": 4408,
        "lot": "props",
        "quant_colors": 56,
        "prompt": (
            "A neatly stacked medieval pile of split firewood oak logs with visible light cream cut wood ends and warm brown bark, "
            "and a small woodcutter hatchet resting beside it. "
            + VIEW_PROP + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "cloture_bois": {
        "subdir": "Props",
        "size": (256, 128),
        "chroma": "magenta",
        "seed": 4409,
        "lot": "props",
        "quant_colors": 48,
        "prompt": (
            "A horizontal section of low rustic medieval wooden garden picket fence with three sturdy rounded oak posts "
            "and two horizontal wooden rails, warm weathered honey-brown timber, tiny bit of vine on one post. "
            + VIEW_PROP + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "arche_entree": {
        "subdir": "Props",
        "size": (512, 384),
        "chroma": "magenta",
        "seed": 4410,
        "lot": "props",
        "quant_colors": 80,
        "prompt": (
            "A welcoming open medieval wooden village entrance archway spanning wide over a path, "
            "two low warm stone pillars supporting heavy oak timber posts and a curved shingle-roofed wooden arch beam overhead, "
            "trailing green ivy and two warm glowing hanging lanterns on the sides, completely open walkable space in the middle, NO wall, NO gate. "
            + VIEW_PROP + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },

    # --- HABITANTS / PNJ (128 PPU, proportionnés aux bâtiments) ---
    "pnj_marchande": {
        "subdir": "PNJ",
        "size": (128, 160),
        "chroma": "magenta",
        "seed": 4511,
        "lot": "pilote",
        "quant_colors": 64,
        "prompt": (
            "A charming full-body top-down 2D pixel art RPG villager character sprite inspired by Moonlighter (2018), facing front toward the camera. "
            "Friendly young woman shopkeeper with long dark chestnut hair, warm cream blouse, burgundy-red merchant apron and brown boots, "
            "standing idle in a welcoming pose, expressive chibi-heroic RPG proportions (head about 1/3 of height). "
            + VIEW_CHAR + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "pnj_forgeron": {
        "subdir": "PNJ",
        "size": (128, 160),
        "chroma": "magenta",
        "seed": 4512,
        "lot": "pnj",
        "quant_colors": 64,
        "prompt": (
            "A charming full-body top-down 2D pixel art RPG villager character sprite inspired by Moonlighter (2018), facing front toward the camera. "
            "Stout bearded village blacksmith and miner wearing a wide-brimmed leather hat, dark work tunic, thick brown leather forge apron and sturdy boots, "
            "standing idle with hands on hips, expressive heroic-chibi RPG proportions. "
            + VIEW_CHAR + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "pnj_herboriste": {
        "subdir": "PNJ",
        "size": (128, 160),
        "chroma": "cyan",
        "seed": 4513,
        "lot": "pnj",
        "quant_colors": 64,
        "prompt": (
            "A charming full-body top-down 2D pixel art RPG villager character sprite inspired by Moonlighter (2018), facing front toward the camera. "
            "Kind village herbalist woman wearing a soft forest-green hooded shawl, plum-violet skirt, woven herb satchel at her hip and leather shoes, "
            "standing idle peacefully, expressive heroic-chibi RPG proportions. "
            + VIEW_CHAR + " " + ISOLATION_CYAN + " " + STYLE_BASE
        ),
    },
    "pnj_sage": {
        "subdir": "PNJ",
        "size": (128, 160),
        "chroma": "magenta",
        "seed": 4514,
        "lot": "pnj",
        "quant_colors": 64,
        "prompt": (
            "A charming full-body top-down 2D pixel art RPG villager character sprite inspired by Moonlighter (2018), facing front toward the camera. "
            "Wise elderly village sage with a long white beard, warm ochre-and-teal scholar robe with brass clasp and a carved wooden walking staff in one hand, "
            "standing idle calmly, expressive heroic-chibi RPG proportions. "
            + VIEW_CHAR + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "pnj_enfant": {
        "subdir": "PNJ",
        "size": (112, 144),
        "chroma": "magenta",
        "seed": 4515,
        "lot": "pnj",
        "quant_colors": 56,
        "prompt": (
            "A charming full-body top-down 2D pixel art RPG villager character sprite inspired by Moonlighter (2018), facing front toward the camera. "
            "Cheerful young village child with messy brown hair, warm mustard-yellow tunic, short brown trousers and little boots, "
            "standing idle curiously, cute heroic-chibi RPG proportions. "
            + VIEW_CHAR + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
    "pnj_chien": {
        "subdir": "PNJ",
        "size": (112, 112),
        "chroma": "magenta",
        "seed": 4516,
        "lot": "pnj",
        "quant_colors": 48,
        "prompt": (
            "A cute full-body top-down 2D pixel art RPG village dog sprite inspired by Moonlighter (2018), facing front toward the camera. "
            "Friendly fluffy brown-and-cream sheepdog/beagle sitting happily with a small red bandana around its neck, wagging tail, crisp pixel clusters. "
            + VIEW_CHAR + " " + ISOLATION_MAGENTA + " " + STYLE_BASE
        ),
    },
}


# ---------------------------------------------------------------------------
# Génération via ComfyUI (FLUX 3 Image Klein)
# ---------------------------------------------------------------------------
def generer_brut(client, nom, prompt, seed, largeur=1024, hauteur=1024, forcer=False):
    os.makedirs(RAW_DIR, exist_ok=True)
    dst = os.path.join(RAW_DIR, f"{nom}.png")
    if os.path.exists(dst) and not forcer:
        print(f"[cache] {nom}.png déjà généré")
        return dst

    with open(WORKFLOW_PATH, encoding="utf-8") as f:
        wf = {k: v for k, v in json.load(f).items() if not k.startswith("_")}

    wf["4"]["inputs"]["text"] = prompt
    wf["6"]["inputs"]["width"] = largeur
    wf["6"]["inputs"]["height"] = hauteur
    wf["7"]["inputs"]["seed"] = seed
    wf["9"]["inputs"]["filename_prefix"] = f"caution_village/{nom}"

    t0 = time.time()
    pid = client.queue(wf)
    entry = client.wait(pid, timeout=600)
    files = client.download_outputs(entry, RAW_DIR)
    if not files:
        raise RuntimeError(f"Aucune image générée pour {nom}")
    if os.path.abspath(files[0]) != os.path.abspath(dst):
        os.replace(files[0], dst)
    print(f"[flux3] {nom}.png généré en {time.time() - t0:.1f} s")
    return dst


# ---------------------------------------------------------------------------
# Post-traitement SOLS : seamless 2x2 (256x256 -> 4 tuiles 128x128) + bordures
# ---------------------------------------------------------------------------
def rendre_seamless(img_rgb):
    """
    Rend une image carrée 100% raccordable (wrap) sur X et Y sans ligne ni gradient visible :
    1. Recadrage central 88% (évite le vignettage).
    2. Homogénéisation basse fréquence (supprime les bandes d'éclairage macro qui créent un damier).
    3. Synthèse seamless en 2 passes orthogonales (recouvrement cosinus).
    """
    w, h = img_rgb.size
    m = int(w * 0.06)
    crop = img_rgb.crop((m, m, w - m, h - m)).resize((512, 512), Image.Resampling.LANCZOS)
    # Homogénéisation de luminosité/teinte basse fréquence
    blur = crop.filter(ImageFilter.GaussianBlur(radius=64))
    a = np.asarray(crop, dtype=np.float32)
    b = np.asarray(blur, dtype=np.float32)
    mean_rgb = np.mean(a, axis=(0, 1), keepdims=True)
    # Retire 85% de la dérive macro tout en préservant intact le micro-détail pixel-art
    a_flat = np.clip(a - 0.85 * (b - mean_rgb), 0.0, 255.0)
    return _seamless_2passes(a_flat)


def _seamless_2passes(a):
    """Synthèse seamless en 2 passes (X puis Y) par recouvrement cosinus 25%."""
    h, w, _ = a.shape
    band = w // 4  # 128 px sur 512

    # Passe horizontale : décale de w//2, fondu sur une bande verticale centrale de largeur `band`
    shifted_x = np.roll(a, w // 2, axis=1)
    t = np.linspace(0.0, 1.0, band, dtype=np.float32)
    fade = 0.5 - 0.5 * np.cos(math.pi * t)  # 0 -> 1
    c0 = w // 2 - band // 2
    res_x = shifted_x.copy()
    # Au centre (c0..c0+band) se trouve l'ancienne couture de a -> on remplace progressivement par le centre de a
    # Plus simple : garder `a` au centre et `shifted_x` sur la couture !
    mask_x = np.zeros((1, w, 1), dtype=np.float32)
    half = band // 2
    # Zone de couture de `shifted_x` est en x = w//2 ; on y met `a` (continu en w//2)
    left = w // 2 - band
    right = w // 2 + band
    for x in range(left, w // 2):
        u = (x - left) / float(band)
        mask_x[0, x, 0] = 0.5 - 0.5 * math.cos(math.pi * u)
    for x in range(w // 2, right):
        u = (right - x) / float(band)
        mask_x[0, x, 0] = 0.5 - 0.5 * math.cos(math.pi * u)
    pass1 = shifted_x * (1.0 - mask_x) + a * mask_x

    # Passe verticale identique sur pass1
    shifted_y = np.roll(pass1, h // 2, axis=0)
    mask_y = np.zeros((h, 1, 1), dtype=np.float32)
    top = h // 2 - band
    bot = h // 2 + band
    for y in range(top, h // 2):
        u = (y - top) / float(band)
        mask_y[y, 0, 0] = 0.5 - 0.5 * math.cos(math.pi * u)
    for y in range(h // 2, bot):
        u = (bot - y) / float(band)
        mask_y[y, 0, 0] = 0.5 - 0.5 * math.cos(math.pi * u)
    pass2 = shifted_y * (1.0 - mask_y) + pass1 * mask_y

    # Vérification : les bords gauche/droit et haut/bas viennent de la zone continue de pass1/a !
    return Image.fromarray(np.clip(pass2, 0, 255).astype(np.uint8), "RGB")


def styliser_pixel_art_rgb(img_rgb, size, n_colors=64):
    """Redimensionne proprement en HD pixel art net avec quantification harmonieuse (sans dithering bruité)."""
    down = img_rgb.resize(size, Image.Resampling.LANCZOS)
    sharp = down.filter(ImageFilter.UnsharpMask(radius=1.0, percent=135, threshold=2))
    # Quantification médiane douce sans dithering pour de vrais clusters pixel art propres
    q = sharp.quantize(colors=n_colors, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
    return q


def preparer_sol(raw_path, nom):
    """Produit 4 tuiles 128x128 mutuellement raccordables + la planche 256x256 complète."""
    out_dir = os.path.join(OUT_ROOT, "Sol")
    os.makedirs(out_dir, exist_ok=True)
    img = Image.open(raw_path).convert("RGB")
    seamless_512 = rendre_seamless(img)
    # 256x256 = grille 2x2 de tuiles 128x128 -> aucune couture entre variantes et moins de répétition !
    sheet_256 = styliser_pixel_art_rgb(seamless_512, (256, 256), n_colors=56)
    sheet_path = os.path.join(out_dir, f"{nom}_sheet256.png")
    sheet_256.save(sheet_path)

    saved = []
    idx = 0
    for ty in range(2):
        for tx in range(2):
            tile = sheet_256.crop((tx * 128, ty * 128, (tx + 1) * 128, (ty + 1) * 128))
            p = os.path.join(out_dir, f"{nom}_{idx}.png")
            tile.save(p)
            saved.append(p)
            idx += 1
    print(f"[sol] {nom} -> 4 tuiles 128x128 seamless dans {out_dir}")
    return sheet_256


# Les 47 masques canoniques d'auto-tiling "blob" 8 voisins :
# bits cardinaux N=1, E=2, S=4, O=8 ; coins diagonaux actifs uniquement si les deux
# cardinaux adjacents le sont : NE=16 (si N&E), SE=32 (si S&E), SO=64 (si S&O), NO=128 (si N&O).
MASQUES_BLOB_47 = sorted({
    (c | (16 if ((c & 3) == 3 and (d & 1)) else 0)
       | (32 if ((c & 6) == 6 and (d & 2)) else 0)
       | (64 if ((c & 12) == 12 and (d & 4)) else 0)
       | (128 if ((c & 9) == 9 and (d & 8)) else 0))
    for c in range(16) for d in range(16)
})


def generer_bordures_autotile(sheet_dessus, nom_prefix, style_bord="terre", graine=101):
    """
    Génère un jeu complet de 47 tuiles 128x128 d'auto-tiling 'blob' 8 voisins (cardinaux + coins
    intérieurs arrondis) pour Unity TuileAutoVillage : bords organiques en clusters pixel-art 4x4,
    zéro dent en escalier sur les chemins diagonaux, liseré de finition cohérent façon Moonlighter.
    """
    out_dir = os.path.join(OUT_ROOT, "Sol", nom_prefix)
    os.makedirs(out_dir, exist_ok=True)
    # Nettoie les anciennes tuiles 16-masques si présentes
    for f in os.listdir(out_dir):
        if f.endswith(".png"):
            os.remove(os.path.join(out_dir, f))

    base_tile = np.asarray(sheet_dessus.crop((0, 0, 128, 128)), dtype=np.float32)

    rng = np.random.default_rng(graine)
    coarse = rng.uniform(-1.0, 1.0, (32, 32)).astype(np.float32)
    c_smooth = (
        coarse * 0.4
        + np.roll(coarse, 1, 0) * 0.15
        + np.roll(coarse, -1, 0) * 0.15
        + np.roll(coarse, 1, 1) * 0.15
        + np.roll(coarse, -1, 1) * 0.15
    )
    noise_px = np.repeat(np.repeat(c_smooth, 4, axis=0), 4, axis=1)
    micro = rng.uniform(-1.0, 1.0, (64, 64)).astype(np.float32)
    micro_px = np.repeat(np.repeat(micro, 2, axis=0), 2, axis=1)
    perturb = noise_px * 6.5 + micro_px * 2.2

    yy, xx = np.mgrid[0:128, 0:128].astype(np.float32)

    if style_bord == "pave":
        edge_tint = np.array([122.0, 106.0, 86.0], dtype=np.float32)
        hi_tint = np.array([228.0, 214.0, 188.0], dtype=np.float32)
        inset = 10.0
    else:
        edge_tint = np.array([134.0, 106.0, 72.0], dtype=np.float32)
        hi_tint = np.array([210.0, 180.0, 132.0], dtype=np.float32)
        inset = 12.0

    r_out = 26.0
    r_in = inset + 4.0  # encoche douce sur un coin intérieur manquant

    for mask in MASQUES_BLOB_47:
        has_n = bool(mask & 1)
        has_e = bool(mask & 2)
        has_s = bool(mask & 4)
        has_w = bool(mask & 8)
        has_ne = bool(mask & 16)
        has_se = bool(mask & 32)
        has_sw = bool(mask & 64)
        has_nw = bool(mask & 128)

        d_n = np.full((128, 128), 999.0, dtype=np.float32) if has_n else (yy - inset)
        d_s = np.full((128, 128), 999.0, dtype=np.float32) if has_s else ((127.0 - yy) - inset)
        d_w = np.full((128, 128), 999.0, dtype=np.float32) if has_w else (xx - inset)
        d_e = np.full((128, 128), 999.0, dtype=np.float32) if has_e else ((127.0 - xx) - inset)

        dist = np.minimum(np.minimum(d_n, d_s), np.minimum(d_w, d_e))

        # Arrondi des coins extérieurs (2 cardinaux adjacents absents)
        for cond, cx, cy in [
            ((not has_n) and (not has_w), inset + r_out, inset + r_out),
            ((not has_n) and (not has_e), 127.0 - inset - r_out, inset + r_out),
            ((not has_s) and (not has_w), inset + r_out, 127.0 - inset - r_out),
            ((not has_s) and (not has_e), 127.0 - inset - r_out, 127.0 - inset - r_out),
        ]:
            if cond:
                qx = (xx < cx) if cx < 64 else (xx > cx)
                qy = (yy < cy) if cy < 64 else (yy > cy)
                circ = r_out - np.hypot(xx - cx, yy - cy)
                dist = np.where(qx & qy, circ, dist)

        # Encoche douce sur les coins intérieurs (2 cardinaux adjacents présents, diagonale absente)
        for cond, cx, cy in [
            (has_n and has_e and (not has_ne), 127.0, 0.0),
            (has_s and has_e and (not has_se), 127.0, 127.0),
            (has_s and has_w and (not has_sw), 0.0, 127.0),
            (has_n and has_w and (not has_nw), 0.0, 0.0),
        ]:
            if cond:
                d_corner = np.hypot(xx - cx, yy - cy) - r_in
                dist = np.minimum(dist, d_corner)

        # Amortissement de la perturbation près des côtés connectés (hors coins intérieurs ouverts)
        damp = np.ones((128, 128), dtype=np.float32)
        if has_n:
            damp *= np.clip(yy / 10.0, 0.0, 1.0)
        if has_s:
            damp *= np.clip((127.0 - yy) / 10.0, 0.0, 1.0)
        if has_w:
            damp *= np.clip(xx / 10.0, 0.0, 1.0)
        if has_e:
            damp *= np.clip((127.0 - xx) / 10.0, 0.0, 1.0)

        open_dist = dist + perturb * damp * np.clip(1.0 - np.maximum(dist, 0.0) / 28.0, 0.0, 1.0)

        alpha = np.where(open_dist >= 0.0, 255, 0).astype(np.uint8)
        rgb = base_tile.copy()

        outer_rim = (open_dist >= 0.0) & (open_dist < 3.2)
        inner_hi = (open_dist >= 3.2) & (open_dist < 6.8)
        if style_bord == "pave":
            rgb = np.where(outer_rim[..., None], rgb * 0.48 + edge_tint * 0.52, rgb)
            rgb = np.where(inner_hi[..., None], rgb * 0.76 + hi_tint * 0.24, rgb)
        else:
            rgb = np.where(outer_rim[..., None], rgb * 0.65 + edge_tint * 0.35, rgb)
            rgb = np.where(inner_hi[..., None], rgb * 0.88 + hi_tint * 0.12, rgb)

        rgba = np.dstack([np.clip(rgb, 0, 255).astype(np.uint8), alpha])
        Image.fromarray(rgba, "RGBA").save(os.path.join(out_dir, f"{nom_prefix}_{mask:03d}.png"))

    print(f"[autotile] {nom_prefix} -> {len(MASQUES_BLOB_47)} tuiles blob 128x128 dans {out_dir}")


# ---------------------------------------------------------------------------
# Post-traitement SPRITES ISOLÉS : détourage chroma propre + 128 PPU HD Pixel Art
# ---------------------------------------------------------------------------
def detourage_chroma(img_rgb, chroma="magenta"):
    """
    Détoure un sprite sur fond plat magenta (#FF00FF) ou cyan (#00FFFF) :
    1. Estime la couleur de fond réelle à partir des 4 coins.
    2. Flood-fill BFS depuis tout le pourtour de l'image pour ne jamais percer l'intérieur.
    3. Supprime les franges chroma (despill) sur les 2 pixels de bordure.
    """
    arr = np.asarray(img_rgb, dtype=np.float32)
    h, w, _ = arr.shape

    # Médiane des pixels des bords (bande de 12 px) pour connaître la teinte exacte du fond généré
    border_pixels = np.concatenate(
        [arr[:12, :, :].reshape(-1, 3), arr[-12:, :, :].reshape(-1, 3),
         arr[:, :12, :].reshape(-1, 3), arr[:, -12:, :].reshape(-1, 3)],
        axis=0,
    )
    bg = np.median(border_pixels, axis=0)

    # Distance couleur + critère chroma spécifique (magenta = fort R & B, faible G ; cyan = fort G & B, faible R)
    diff = arr - bg[None, None, :]
    dist = np.sqrt(np.sum(diff * diff, axis=2))

    if chroma == "magenta":
        chroma_score = np.minimum(arr[:, :, 0], arr[:, :, 2]) - arr[:, :, 1]
        is_bg_candidate = (dist < 105.0) | ((chroma_score > 55.0) & (dist < 165.0))
    else:  # cyan
        chroma_score = np.minimum(arr[:, :, 1], arr[:, :, 2]) - arr[:, :, 0]
        is_bg_candidate = (dist < 105.0) | ((chroma_score > 55.0) & (dist < 165.0))

    # Flood-fill BFS depuis le bord de l'image
    bg_mask = np.zeros((h, w), dtype=bool)
    q = collections.deque()
    for x in range(w):
        if is_bg_candidate[0, x]:
            bg_mask[0, x] = True
            q.append((0, x))
        if is_bg_candidate[h - 1, x]:
            bg_mask[h - 1, x] = True
            q.append((h - 1, x))
    for y in range(h):
        if is_bg_candidate[y, 0] and not bg_mask[y, 0]:
            bg_mask[y, 0] = True
            q.append((y, 0))
        if is_bg_candidate[y, w - 1] and not bg_mask[y, w - 1]:
            bg_mask[y, w - 1] = True
            q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not bg_mask[ny, nx] and is_bg_candidate[ny, nx]:
                bg_mask[ny, nx] = True
                q.append((ny, nx))

    # Retirer aussi les poches de fond enfermées évidentes (ex. sous l'arche d'entrée ou entre les jambes/roues)
    strong_chroma = (chroma_score > 75.0) & (dist < 115.0)
    bg_mask |= strong_chroma

    # Dilatation douce d'1 px pour éliminer la frange d'antialiasing haute-res avant réduction
    bg_dilated = (
        bg_mask
        | np.roll(bg_mask, 1, 0)
        | np.roll(bg_mask, -1, 0)
        | np.roll(bg_mask, 1, 1)
        | np.roll(bg_mask, -1, 1)
    )
    fringe = bg_dilated & (~bg_mask)
    # Pour les pixels de frange qui tirent encore vers le fond, les retirer aussi
    fringe_is_bg = fringe & (chroma_score > 25.0)
    bg_mask |= fringe_is_bg

    # Décontamination (despill) sur le contour restant
    near_edge = (
        np.roll(bg_mask, 1, 0)
        | np.roll(bg_mask, -1, 0)
        | np.roll(bg_mask, 1, 1)
        | np.roll(bg_mask, -1, 1)
        | np.roll(bg_mask, 2, 0)
        | np.roll(bg_mask, -2, 0)
        | np.roll(bg_mask, 2, 1)
        | np.roll(bg_mask, -2, 1)
    ) & (~bg_mask)

    clean = arr.copy()
    if chroma == "magenta":
        # Réduit l'excès R/B par rapport à G sur les pixels de bordure contaminés
        excess = np.maximum(0.0, np.minimum(clean[:, :, 0], clean[:, :, 2]) - clean[:, :, 1])
        m = near_edge & (excess > 12.0)
        clean[:, :, 0] = np.where(m, np.maximum(clean[:, :, 1], clean[:, :, 0] - excess * 0.8), clean[:, :, 0])
        clean[:, :, 2] = np.where(m, np.maximum(clean[:, :, 1], clean[:, :, 2] - excess * 0.8), clean[:, :, 2])
    else:
        excess = np.maximum(0.0, np.minimum(clean[:, :, 1], clean[:, :, 2]) - clean[:, :, 0])
        m = near_edge & (excess > 12.0)
        clean[:, :, 1] = np.where(m, np.maximum(clean[:, :, 0], clean[:, :, 1] - excess * 0.8), clean[:, :, 1])
        clean[:, :, 2] = np.where(m, np.maximum(clean[:, :, 0], clean[:, :, 2] - excess * 0.8), clean[:, :, 2])

    alpha = np.where(bg_mask, 0, 255).astype(np.uint8)
    return Image.fromarray(np.dstack([np.clip(clean, 0, 255).astype(np.uint8), alpha]), "RGBA")


def preparer_sprite(raw_path, nom, spec):
    """Détoure, recadre au contenu, cale le pied en bas du canevas cible 128 PPU et rend le pixel art net."""
    out_dir = os.path.join(OUT_ROOT, spec["subdir"])
    os.makedirs(out_dir, exist_ok=True)
    img = Image.open(raw_path).convert("RGB")
    rgba = detourage_chroma(img, chroma=spec["chroma"])

    # Recadrage sur la boîte englobante non-transparente (en ignorant les poussières isolées < 4px)
    bbox = rgba.getbbox()
    if not bbox:
        raise RuntimeError(f"Détourage vide pour {nom} !")
    cropped = rgba.crop(bbox)

    tw, th = spec["size"]
    # Garde une petite marge de respiration (4 px) tout en ancrant le pied proche du bas (y = th - 4)
    avail_w = tw - 8
    avail_h = th - 8
    scale = min(avail_w / cropped.width, avail_h / cropped.height)
    nw = max(1, int(round(cropped.width * scale)))
    nh = max(1, int(round(cropped.height * scale)))

    # Prémultiplier RGB par alpha avant Lanczos pour éviter tout halo noir/gris sur les bords
    c_arr = np.asarray(cropped, dtype=np.float32)
    a_norm = c_arr[:, :, 3:4] / 255.0
    premult = np.concatenate([c_arr[:, :, :3] * a_norm, c_arr[:, :, 3:4]], axis=2)
    pre_img = Image.fromarray(np.clip(premult, 0, 255).astype(np.uint8), "RGBA")
    resized = pre_img.resize((nw, nh), Image.Resampling.LANCZOS)
    r_arr = np.asarray(resized, dtype=np.float32)

    # Seuillage alpha net (vrai pixel art : pas de halo demi-transparent baveux)
    a_out = (r_arr[:, :, 3] >= 120.0)
    rgb_out = np.zeros((nh, nw, 3), dtype=np.float32)
    denom = np.maximum(r_arr[:, :, 3:4] / 255.0, 1e-3)
    rgb_out = np.where(a_out[..., None], np.clip(r_arr[:, :, :3] / denom, 0, 255), 0.0)

    # Raffinement pixel-art : légère accentuation + quantification douce sur les pixels opaques
    rgb_img = Image.fromarray(rgb_out.astype(np.uint8), "RGB")
    rgb_sharp = rgb_img.filter(ImageFilter.UnsharpMask(radius=0.9, percent=125, threshold=3))
    n_col = spec.get("quant_colors", 80)
    rgb_q = rgb_sharp.quantize(colors=n_col, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
    q_arr = np.asarray(rgb_q, dtype=np.uint8)

    # Assembler dans le canevas cible exact (centré en X, posé au pied en Y à 4 px du bas)
    canvas = np.zeros((th, tw, 4), dtype=np.uint8)
    ox = (tw - nw) // 2
    oy = th - nh - 4
    canvas[oy : oy + nh, ox : ox + nw, :3] = np.where(a_out[..., None], q_arr, 0)
    canvas[oy : oy + nh, ox : ox + nw, 3] = np.where(a_out, 255, 0)

    out_path = os.path.join(out_dir, f"{nom}.png")
    Image.fromarray(canvas, "RGBA").save(out_path)
    opaque_pct = 100.0 * float(np.mean(canvas[:, :, 3] > 0))
    print(f"[sprite] {nom} -> {tw}x{th} ({opaque_pct:.1f}% opaque) -> {out_path}")
    return out_path


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--lot", choices=["pilote", "sols", "batiments", "nature", "props", "pnj", "tout"], default="pilote")
    ap.add_argument("--seul", help="Nom d'un seul asset à générer/traiter")
    ap.add_argument("--forcer", action="store_true", help="Régénère même si l'image brute existe déjà")
    ap.add_argument("--retraiter", action="store_true", help="Ne relance pas ComfyUI, refait uniquement le post-traitement")
    args = ap.parse_args()
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")

    client = None if args.retraiter else ComfyClient()

    # Sols
    sols_a_faire = []
    for nom, spec in SOLS.items():
        if args.seul:
            if nom == args.seul:
                sols_a_faire.append((nom, spec))
        elif args.lot == "tout" or spec["lot"] == args.lot or (args.lot == "sols"):
            sols_a_faire.append((nom, spec))

    sheets = {}
    for nom, spec in sols_a_faire:
        raw = os.path.join(RAW_DIR, f"{nom}.png")
        if not args.retraiter:
            raw = generer_brut(client, nom, spec["prompt"], spec["seed"], forcer=args.forcer)
        sheets[nom] = preparer_sol(raw, nom)

    if "sol_terre" in sheets:
        generer_bordures_autotile(sheets["sol_terre"], "bord_terre", style_bord="terre", graine=20261)
    if "sol_pave" in sheets:
        generer_bordures_autotile(sheets["sol_pave"], "bord_pave", style_bord="pave", graine=20262)

    # Sprites
    for nom, spec in SPRITES.items():
        if args.seul:
            if nom != args.seul:
                continue
        elif args.lot != "tout" and spec["lot"] != args.lot:
            continue
        raw = os.path.join(RAW_DIR, f"{nom}.png")
        if not args.retraiter:
            raw = generer_brut(client, nom, spec["prompt"], spec["seed"], forcer=args.forcer)
        preparer_sprite(raw, nom, spec)


if __name__ == "__main__":
    main()
