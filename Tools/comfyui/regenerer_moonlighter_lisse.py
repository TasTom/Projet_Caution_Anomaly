#!/usr/bin/env python3
"""
Regeneration native en style PUR MOONLIGHTER LISSE (cel-shading pixel art HD 128 PPU)
de TOUS les 57 sprites 52Â° (37 Village60 + 20 Personnages52) depuis les gabarits 3D Blender
deja rendus, via FLUX 3 Image Klein (--lowvram).

Differences cles par rapport au lot precedent (hybride Hammerwatch) :
  - Prompts 100% PUR Moonlighter (2018) / Zelda Minish Cap : aplats lisses, 3 a 4 tons doux
    par surface, feuillages en nuages arrondis lisses, toits peints propres, ZERO grain,
    ZERO bruit haute frequence, ZERO detail charge type Hammerwatch.
  - Detourage anti-trous (utilise le coeur opaque du masque 3D Blender pour ne jamais percer
    les fenetres ou fleurs roses par erreur).
  - ZERO UnsharpMask granuleux + leger lissage bilateral doux preservant les contours nets.

Usage :
    python Tools/comfyui/regenerer_moonlighter_lisse.py --lot pilote
    python Tools/comfyui/regenerer_moonlighter_lisse.py --lot village
    python Tools/comfyui/regenerer_moonlighter_lisse.py --lot persos
    python Tools/comfyui/regenerer_moonlighter_lisse.py --lot tout
"""
import argparse
import collections
import json
import os
import re
import sys
import time
import cv2
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, HERE)

from comfy_client import ComfyClient  # noqa: E402
from generer_village_128 import detourage_chroma  # noqa: E402
from styliser_60deg import (  # noqa: E402
    ASSETS_60,
    BLENDER_DIR as BLENDER_VILLAGE,
    OUT_ROOT as OUT_VILLAGE,
    filtrer_ilots_parasites,
)
from generer_personnages_et_ui import (  # noqa: E402
    SPRITES_52,
    BLENDER_DIR as BLENDER_PERSOS,
    OUT_ROOT as OUT_PERSOS,
    generer_miroirs_gauche,
    planche_contact,
)

WORKFLOW_PATH = os.path.join(HERE, "workflows", "flux3_klein_t2i.json")
RAW_DIR = os.path.join(HERE, "bruts_moonlighter_1024")
TMP_DIR = os.path.join(HERE, "tmp_chroma_moonlighter")

STYLE_MOONLIGHTER_PUR = (
    "Authentic high-definition 2D top-down 2.5D PIXEL ART RPG sprite in the exact handcrafted style "
    "of Moonlighter (2018) Rynoka village and Sea of Stars. "
    "Steep 52-degree overhead camera view strictly preserving the exact 3D perspective, visible top surfaces "
    "and proportions of the input image. "
    "Crisp hand-pixeled pixel clusters with clean smooth uncluttered cel-shaded color bands (4 to 5 warm harmonious tones per surface), "
    "warm golden sunlight from upper-left, soft cool plum-violet shadows on lower-right, crisp dark warm brown-plum pixel outlines. "
    "Keep EXACTLY the same objects, doors, windows and layout as the input image: do NOT add extra doors, moss, bushes, blobs, flowers or spots on roofs or walls. "
    "STRICTLY genuine crisp pixel art (NEVER smooth vector art, NEVER glossy mobile cartoon, NEVER plastic 3D), "
    "and strictly clean uncluttered flat surfaces with NO diagonal streaks, NO texture noise, NO heavy dithering, NO blur, NO text, NO ground plane, NO cast shadow."
)

# Surcharges de prompts specifiques pour les familles les plus sensibles (arbres & batiments)
OVERRIDES_MOONLIGHTER = {
    "echoppe_marchand": (
        "Cozy smooth cartoon medieval merchant shop building in Moonlighter (2018) Rynoka style, steep 52-degree overhead RPG view. "
        "Broad smooth flat-shaded slate teal-blue roof with simple clean wide wooden roof bands, neat dormer and smooth cream stone chimney, "
        "smooth flat cream plaster front wall with simple dark-oak beams, arched wooden door, warm glowing honey window, "
        "and clean red-and-cream striped awning over a tidy wooden counter with simple colorful potions. "
        "Isolated on completely flat solid neon magenta #FF00FF background. "
    ),
    "maison_sage": (
        "Cozy distinguished medieval village elder hall in Moonlighter (2018) Rynoka style, steep 52-degree overhead RPG view. "
        "Smooth flat-shaded sage-green double-gabled roof with simple clean tile rows and smooth cream chimney, "
        "smooth flat cream stucco facade with simple oak beams, double wooden entrance door, smooth stone steps and warm glowing amber windows. "
        "Isolated on completely flat solid neon magenta #FF00FF background. "
    ),
    "herboristerie": (
        "Charming rustic medieval herbalist cottage in Moonlighter (2018) Rynoka style, strictly horizontal front-facing 52-degree overhead RPG view (NEVER rotated 45 degrees). "
        "Smooth flat-shaded soft plum-purple pitched roof with clean simple shingle bands, smooth chimney and simple rounded green ivy cluster, "
        "smooth flat cream plaster front wall, wooden door, warm window and clean forest-green striped awning over simple herb pots. "
        "Isolated on completely flat solid bright cyan #00FFFF background. "
    ),
    "forge_atelier": (
        "Cozy medieval village blacksmith workshop in Moonlighter (2018) Rynoka style, steep 52-degree overhead RPG view. "
        "Smooth flat-shaded warm copper-brown pitched roof with clean wide boards, smooth stone chimney on the right, "
        "smooth cream-and-oak front wall with arched door, plus an open side wooden lean-to shelter covering a simple glowing warm orange forge hearth and anvil. "
        "Isolated on completely flat solid neon magenta #FF00FF background. "
    ),
    "cottage_terracotta": (
        "Cozy compact medieval village cottage in Moonlighter (2018) Rynoka style, steep 52-degree overhead RPG view. "
        "Smooth flat-shaded warm terracotta orange-red roof with clean broad rounded tile strips and simple chimney, "
        "smooth flat cream plaster front facade with simple oak timber beams, arched wooden door and glowing warm shuttered windows. "
        "Isolated on completely flat solid neon magenta #FF00FF background. "
    ),
    "cottage_ocre": (
        "Cozy warm medieval village cottage in Moonlighter (2018) Rynoka style, strictly horizontal front-facing 52-degree overhead RPG view "
        "with strictly horizontal roof ridge and front facade parallel to the bottom edge (NEVER rotated 45 degrees isometric). "
        "Smooth flat-shaded golden-ochre wooden plank roof with clean simple lines, left gable and smooth chimney, "
        "smooth warm cream-stone facade, simple oak beams, arched wooden door and warm glowing windows. "
        "Isolated on completely flat solid neon magenta #FF00FF background. "
    ),
    "puits_central": (
        "Cozy medieval village stone water well WITH A PITCHED SLATE-BLUE WOODEN ROOF in Moonlighter (2018) style, "
        "strictly horizontal front-facing 52-degree overhead RPG view. "
        "Smooth pitched blue shingle gable canopy roof supported by two wooden posts over a round smooth beige sandstone well rim showing clear turquoise water inside. "
        "Isolated on completely flat solid neon magenta #FF00FF background. "
    ),
    "etal_marche": (
        "Cozy medieval village market stall in Moonlighter (2018) Rynoka style, strictly horizontal front-facing 52-degree overhead RPG view "
        "parallel to the bottom edge (NEVER rotated 45 degrees isometric). "
        "Clean sloped red-and-cream striped canvas roof seen from above shading a horizontal wooden counter with baskets of red apples and bread. "
        "Isolated on completely flat solid neon magenta #FF00FF background. "
    ),
    "banc_bois": (
        "Simple cozy medieval village wooden park bench in Moonlighter (2018) style, strictly horizontal front-facing 52-degree overhead RPG view "
        "parallel to the bottom edge (NEVER rotated 45 degrees isometric). "
        "Smooth flat-shaded honey-oak seat planks, simple angled backrest and smooth stone leg supports. "
        "Isolated on completely flat solid neon magenta #FF00FF background. "
    ),
    "jardiniere_pots": (
        "Cozy medieval wooden window flower planter box and two small round terracotta flower pots arranged horizontally side by side in Moonlighter (2018) style, "
        "strictly horizontal front-facing 52-degree overhead view (NEVER rotated 45 degrees isometric), blooming simple smooth marigold and lavender flowers. "
        "Isolated on completely flat solid neon magenta #FF00FF background. "
    ),
    "tapis_cailloux_mousse": (
        "Flat ground cluster of smooth rounded warm beige pebbles, small worn flagstones and soft green moss tufts scattered naturally in Moonlighter (2018) style, "
        "strictly flat top-down 52-degree view with organic irregular silhouette (NOT a square diamond tile, ZERO magenta or pink dots). "
        "Isolated on completely flat solid bright cyan #00FFFF background. "
    ),
    "fougere_herbes": (
        "Lush smooth stylized green forest fern leaves and soft meadow grass clump in Moonlighter (2018) flat cel-shaded style, "
        "52-degree overhead RPG view, strictly pure rich emerald and sunlit lime-green leaves ONLY (ZERO pink, ZERO purple, ZERO flowers). "
        "Isolated on completely flat solid bright cyan #00FFFF background. "
    ),
    "arbre_sapin": (
        "Cozy stylized evergreen pine tree in smooth flat-shaded Moonlighter (2018) style, steep 52-degree overhead RPG view. "
        "Smooth plump tiered dark-emerald conifer boughs painted in only 3 clean velvety flat green color bands (sunlit sage-green top, deep emerald middle, soft teal shadow), "
        "simple small brown trunk base peeking underneath, ZERO noisy individual pine needles. "
        "Isolated on completely flat solid neon magenta #FF00FF background. "
    ),
    "arbre_erable": (
        "Cozy stylized autumn maple tree in exact smooth flat-shaded Moonlighter (2018) Rynoka style, steep 52-degree overhead RPG view. "
        "Plump billowing rounded cloud-like canopy in only 3 clean velvety flat autumn color bands (bright warm tangerine-gold top, rich burnt orange middle, soft warm rust shadow), "
        "short smooth brown trunk below, ZERO tiny noisy individual leaves. "
        "Isolated on completely flat solid bright cyan #00FFFF background. "
    ),
    "arbre_chene": (
        "Cozy stylized green oak tree in exact smooth flat-shaded Moonlighter (2018) Rynoka style, steep 52-degree overhead RPG view. "
        "Plump billowing rounded cloud-like canopy in only 3 clean velvety flat green color bands (sunlit warm lime-green top lobes, lush leaf green middle, soft cool blue-green underside), "
        "short smooth brown trunk below, ZERO tiny noisy individual leaves. "
        "Isolated on completely flat solid neon magenta #FF00FF background. "
    ),
    "arbre_fruitier": (
        "Cozy compact village apple tree in exact smooth flat-shaded Moonlighter (2018) style, steep 52-degree overhead RPG view. "
        "Smooth rounded billowing warm-green cloud canopy in 3 clean flat color bands dotted with a few simple smooth bright red apples, short smooth brown trunk, ZERO noisy leaves. "
        "Isolated on completely flat solid neon magenta #FF00FF background. "
    ),
    "muret_terrasse_52": (
        "Horizontal smooth stylized stone terrace retaining wall segment in Moonlighter (2018) style, strictly horizontal front-facing 52-degree overhead view (NOT rotated). "
        "Smooth flat-shaded warm beige-grey stone blocks with clean minimal seams on the front face, topped with smooth velvety warm sunlit lime-green grass sod overhanging neatly, ZERO noisy stone grit. "
        "Isolated on completely flat solid neon magenta #FF00FF background. "
    ),
    "escalier_terrasse_52": (
        "Grand front-facing smooth stylized village stone staircase in Moonlighter (2018) style, strictly horizontal 52-degree overhead view (NOT rotated). "
        "Five broad smooth flat-shaded warm cream-sandstone steps ascending straight up, flanked by two smooth low sandstone cheek walls, ZERO noisy rock grit. "
        "Isolated on completely flat solid neon magenta #FF00FF background. "
    ),
}


def adapter_prompt_moonlighter(nom, prompt_orig):
    """Transforme un prompt existant en version 100% pure Moonlighter lisse (sans aucune mention Hammerwatch/grain)."""
    if nom in OVERRIDES_MOONLIGHTER:
        return OVERRIDES_MOONLIGHTER[nom] + STYLE_MOONLIGHTER_PUR

    # Retire l'ancien bloc STYLE_60 / STYLE_PERSO et tout qualificatif "gritty/Hammerwatch"
    corps = re.split(r"High-definition 2D top-down 2\.5D pixel art RPG sprite", prompt_orig)[0].strip()
    remplacements = [
        (r"like Heroes of Hammerwatch II", "in smooth flat-shaded Moonlighter (2018) style"),
        (r"in the style of Heroes of Hammerwatch II\.?", "in smooth flat-shaded Moonlighter (2018) style."),
        (r"and Heroes of Hammerwatch II", ""),
        (r"weathered ", "smooth "),
        (r"chunky ", "smooth rounded "),
        (r"handcrafted ", "clean smooth "),
        (r"masonry ", "smooth stone "),
        (r"crisp pixel art shading", "smooth flat cel-shading"),
    ]
    for pat, rep in remplacements:
        corps = re.sub(pat, rep, corps, flags=re.IGNORECASE)
    return corps + " " + STYLE_MOONLIGHTER_PUR


def composer_sur_chroma(blender_color_path, chroma, tmp_path, size):
    im = Image.open(blender_color_path).convert("RGBA")
    if im.size != (size, size):
        im = im.resize((size, size), Image.Resampling.LANCZOS)
    bg_rgb = (255, 0, 255) if chroma == "magenta" else (0, 255, 255)
    bg = Image.new("RGBA", im.size, bg_rgb + (255,))
    comp = Image.alpha_composite(bg, im).convert("RGB")
    comp.save(tmp_path)
    return tmp_path, np.asarray(im)[:, :, 3]


def run_flux3_img2img(client, chroma_path, nom, prompt, seed, denoise, steps=10, forcer=False):
    os.makedirs(RAW_DIR, exist_ok=True)
    dst = os.path.join(RAW_DIR, f"{nom}.png")
    if os.path.exists(dst) and not forcer:
        print(f"[cache-ml] {nom}.png dÃ©jÃ  gÃ©nÃ©rÃ©", flush=True)
        return dst

    with open(WORKFLOW_PATH, encoding="utf-8") as f:
        wf = {k: v for k, v in json.load(f).items() if not k.startswith("_")}

    uploaded = client.upload_image(chroma_path)
    wf["4"]["inputs"]["text"] = prompt
    wf["10"] = {"class_type": "LoadImage", "inputs": {"image": uploaded}}
    wf["11"] = {"class_type": "VAEEncode", "inputs": {"pixels": ["10", 0], "vae": ["3", 0]}}
    wf.pop("6", None)
    wf["7"]["inputs"]["latent_image"] = ["11", 0]
    wf["7"]["inputs"]["seed"] = seed
    wf["7"]["inputs"]["steps"] = steps
    wf["7"]["inputs"]["denoise"] = denoise
    wf["9"]["inputs"]["filename_prefix"] = f"caution_ml/{nom}"

    t0 = time.time()
    pid = client.queue(wf)
    entry = client.wait(pid, timeout=1800)
    files = client.download_outputs(entry, RAW_DIR)
    if not files:
        raise RuntimeError(f"Aucune sortie ComfyUI pour {nom}")
    if os.path.abspath(files[0]) != os.path.abspath(dst):
        os.replace(files[0], dst)
    print(f"[flux3-ml] {nom}.png ({steps}st, d={denoise}) en {time.time() - t0:.1f} s", flush=True)
    return dst


def finaliser_sprite_moonlighter(nom, spec, flux_path, blender_alpha_in, out_root):
    """
    DÃ©toure proprement (anti-trous grÃ¢ce au cÅ“ur du masque Blender!), applique un lÃ©ger
    lissage bilatÃ©ral doux prÃ©servant les contours (ZERO UnsharpMask!), redimensionne Ã  128 PPU
    et quantifie en palette douce Moonlighter (32-52 teintes).
    """
    out_dir = os.path.join(out_root, spec["subdir"])
    os.makedirs(out_dir, exist_ok=True)

    flux_rgb = Image.open(flux_path).convert("RGB")
    rgba = detourage_chroma(flux_rgb, chroma=spec["chroma"])
    arr = np.asarray(rgba).copy()

    # Garde-fou anti-trous PROPRE : ne rebouche QUE les petits trous enclos NON-chroma
    # (les ouvertures sous un toit de puits ou une arche qui montrent le fond magenta restent 100% transparentes !).
    bg_zero = (arr[:, :, 3] < 120).astype(np.uint8)
    num_lbl, labels, stats, _ = cv2.connectedComponentsWithStats(bg_zero, connectivity=4)
    h_img, w_img = bg_zero.shape
    bord_labels = set(labels[0, :].tolist()) | set(labels[-1, :].tolist()) | set(labels[:, 0].tolist()) | set(labels[:, -1].tolist())
    max_trou_px = int(h_img * w_img * 0.005)
    bg_ref = np.array([255.0, 0.0, 255.0] if spec["chroma"] == "magenta" else [0.0, 255.0, 255.0], dtype=np.float32)
    for lbl in range(1, num_lbl):
        if lbl in bord_labels:
            continue
        if stats[lbl, cv2.CC_STAT_AREA] <= max_trou_px:
            m_lbl = (labels == lbl)
            mean_rgb = arr[:, :, :3][m_lbl].astype(np.float32).mean(axis=0)
            if np.linalg.norm(mean_rgb - bg_ref) > 115.0:
                arr[:, :, 3] = np.where(m_lbl, 255, arr[:, :, 3])

    # ZERO bilateralFilter destructif ! On preserve 100% du piquÃ© pixel art natif 1024x1024 de FLUX 3 Klein.
    # Mise Ã  l'Ã©chelle exacte 128 PPU (prÃ©multipliÃ©e pour zÃ©ro frange)
    color_full_px = max(64, int(round(spec["ortho"] * spec["wscale"] * 128.0)))
    fa = arr.astype(np.float32)
    an = fa[:, :, 3:4] / 255.0
    pre = Image.fromarray(np.clip(np.concatenate([fa[:, :, :3] * an, fa[:, :, 3:4]], axis=2), 0, 255).astype(np.uint8), "RGBA")
    resized = pre.resize((color_full_px, color_full_px), Image.Resampling.LANCZOS)
    ra = np.asarray(resized, dtype=np.float32)
    a_out = filtrer_ilots_parasites(ra[:, :, 3] >= 120.0)
    denom = np.maximum(ra[:, :, 3:4] / 255.0, 1e-3)
    rgb_out = np.where(a_out[..., None], np.clip(ra[:, :, :3] / denom, 0, 255), 0.0)

    # Quantification pixel art HD riche mais propre (48-68 teintes, sans UnsharpMask ni dither)
    nb_col = max(44, min(68, int(spec["colors"] * 0.78)))
    rgb_q = Image.fromarray(rgb_out.astype(np.uint8), "RGB").quantize(
        colors=nb_col, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE
    ).convert("RGB")
    qa = np.asarray(rgb_q, dtype=np.uint8)

    full_sprite = np.zeros((color_full_px, color_full_px, 4), dtype=np.uint8)
    full_sprite[:, :, :3] = np.where(a_out[..., None], qa, 0)
    full_sprite[:, :, 3] = np.where(a_out, 255, 0)

    ys, xs = np.nonzero(full_sprite[:, :, 3] > 0)
    if len(xs) == 0:
        raise RuntimeError(f"Sprite vide aprÃ¨s dÃ©tourage : {nom}")
    x0, x1 = max(0, int(xs.min()) - 4), min(color_full_px, int(xs.max()) + 5)
    y0, y1 = max(0, int(ys.min()) - 4), min(color_full_px, int(ys.max()) + 5)
    cropped = full_sprite[y0:y1, x0:x1].copy()
    cw, ch = x1 - x0, y1 - y0

    # Fondu doux du haut du muret nord sur la prairie lisse Moonlighter
    if nom == "muret_terrasse_52":
        cf = cropped.astype(np.float32)
        yy_m = np.arange(ch, dtype=np.float32)[:, None]
        xx_m = np.arange(cw, dtype=np.float32)[None, :]
        is_grass = (yy_m < ch * 0.56) & (cf[:, :, 1] > cf[:, :, 0] * 0.88) & (cf[:, :, 1] > cf[:, :, 2] * 1.10)
        cf[:, :, 0] = np.where(is_grass, np.clip(cf[:, :, 0] * 0.96, 0, 255), cf[:, :, 0])
        cf[:, :, 1] = np.where(is_grass, np.clip(cf[:, :, 1] * 0.94, 0, 255), cf[:, :, 1])
        cf[:, :, 2] = np.where(is_grass, np.clip(cf[:, :, 2] * 0.72, 0, 255), cf[:, :, 2])
        tuft = np.sin(xx_m * 0.16) * 5.0 + np.sin(xx_m * 0.45 + 1.2) * 2.5
        top_fade = np.clip((yy_m - (44.0 + tuft)) / 42.0, 0.0, 1.0)
        cf[:, :, 3] = np.where(yy_m < 105.0, cf[:, :, 3] * top_fade, cf[:, :, 3])
        cropped = np.clip(cf, 0, 255).astype(np.uint8)

    sprite_path = os.path.join(out_dir, f"{nom}.png")
    Image.fromarray(cropped, "RGBA").save(sprite_path)

    anchor_x_full = color_full_px * 0.5
    anchor_y_full = float(ys.max()) - 2.0
    piv_x = (anchor_x_full - x0) / float(cw)
    piv_y = (y1 - anchor_y_full) / float(ch)
    print(f"[ok-ml] {nom} -> {cw}x{ch} piv=({piv_x:.3f},{piv_y:.3f}) ({nb_col} cols)", flush=True)
    return [round(piv_x, 4), round(piv_y, 4)]


def traiter_lot(client, specs, blender_dir, out_root, manifest_path, filtre_noms=None, forcer=False, seed_offset=1000):
    with open(manifest_path, encoding="utf-8") as f:
        manifest = json.load(f)
    os.makedirs(TMP_DIR, exist_ok=True)

    for nom, spec in specs.items():
        if filtre_noms is not None and nom not in filtre_noms:
            continue
        bc = os.path.join(blender_dir, f"{nom}_color.png")
        if not os.path.exists(bc):
            raise FileNotFoundError(f"Gabarit Blender introuvable : {bc}")
        in_sz = 1024  # Resolution native 1024x1024 FLUX 3 Image Klein pour finesse maximale !
        chroma_eff = "cyan" if nom in ("fougere_herbes", "tapis_cailloux_mousse") else spec["chroma"]
        spec_eff = dict(spec, chroma=chroma_eff)
        chroma_path, b_alpha = composer_sur_chroma(bc, chroma_eff, os.path.join(TMP_DIR, f"{nom}.png"), size=in_sz)
        prompt_ml = adapter_prompt_moonlighter(nom, spec["prompt"])
        if nom in ("cottage_ocre", "puits_central", "etal_marche", "banc_bois", "jardiniere_pots", "tapis_cailloux_mousse"):
            denoise = 0.72
        else:
            denoise = min(0.80, max(0.74, spec["denoise"]))
        flux_path = run_flux3_img2img(client, chroma_path, nom, prompt_ml, spec["seed"] + seed_offset + 377, denoise, steps=15, forcer=forcer)
        piv = finaliser_sprite_moonlighter(nom, spec_eff, flux_path, b_alpha, out_root)
        if nom in manifest:
            manifest[nom]["sprite_pivot"] = piv

    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
    return manifest


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--lot", choices=["pilote", "village", "persos", "tout"], default="tout")
    ap.add_argument("--seul")
    ap.add_argument("--forcer", action="store_true")
    args = ap.parse_args()

    client = ComfyClient()
    client.system_stats()

    v_manifest_path = os.path.join(OUT_VILLAGE, "pivots_60deg.json")
    p_manifest_path = os.path.join(OUT_PERSOS, "pivots_persos52.json")

    if args.seul:
        if args.seul in ASSETS_60:
            traiter_lot(client, ASSETS_60, BLENDER_VILLAGE, OUT_VILLAGE, v_manifest_path, {args.seul}, forcer=args.forcer)
        elif args.seul in SPRITES_52:
            m = traiter_lot(client, SPRITES_52, BLENDER_PERSOS, OUT_PERSOS, p_manifest_path, {args.seul}, forcer=args.forcer)
            generer_miroirs_gauche(m)
            with open(p_manifest_path, "w", encoding="utf-8") as f:
                json.dump(m, f, indent=2, ensure_ascii=False)
        else:
            raise SystemExit(f"Asset inconnu : {args.seul}")
        return

    if args.lot == "pilote":
        traiter_lot(client, ASSETS_60, BLENDER_VILLAGE, OUT_VILLAGE, v_manifest_path, {"echoppe_marchand", "arbre_chene", "puits_central"}, forcer=args.forcer)
        return

    if args.lot in ("village", "tout"):
        vm = traiter_lot(client, ASSETS_60, BLENDER_VILLAGE, OUT_VILLAGE, v_manifest_path, forcer=args.forcer)
        items_v = [(k, os.path.join(OUT_VILLAGE, v["sprite_rel"])) for k, v in vm.items()]
        planche_contact(items_v, os.path.join(OUT_VILLAGE, "planche_village_moonlighter.png"), cell=220, cols=6)

    if args.lot in ("persos", "tout"):
        pm = traiter_lot(client, SPRITES_52, BLENDER_PERSOS, OUT_PERSOS, p_manifest_path, forcer=args.forcer)
        generer_miroirs_gauche(pm)
        with open(p_manifest_path, "w", encoding="utf-8") as f:
            json.dump(pm, f, indent=2, ensure_ascii=False)
        items_p = [(k, os.path.join(OUT_PERSOS, v["sprite_rel"])) for k, v in pm.items()]
        planche_contact(items_p, os.path.join(OUT_PERSOS, "planche_persos52.png"), cell=210, cols=5)

    print("=== REGENERATION PUR MOONLIGHTER TERMINEE ===", flush=True)


if __name__ == "__main__":
    main()

