#!/usr/bin/env python3
"""
Génération des personnages 52° 128 PPU (Héros Veilleur, Ennemis Slime/Chomp/Boss),
props d'expédition (Forêt Pourpre), 7 portraits HD dialogue/HUD et fond Menu Principal 16:9
via Blender 5.2 + FLUX 3 Image Klein (--lowvram).

Usage :
    python Tools/comfyui/generer_personnages_et_ui.py --etape tout
    python Tools/comfyui/generer_personnages_et_ui.py --etape sprites --seul hero_bas_1 --forcer
"""
import argparse
import json
import os
import sys
import time
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, HERE)
from comfy_client import ComfyClient  # noqa: E402
from generer_village_128 import detourage_chroma  # noqa: E402
from styliser_60deg import filtrer_ilots_parasites, SHADOW_ORTHO_MULT  # noqa: E402

WORKFLOW_PATH = os.path.join(HERE, "workflows", "flux3_klein_t2i.json")
BLENDER_DIR = os.path.join(HERE, "gabarits_persos_52")
RAW_FLUX_DIR = os.path.join(HERE, "bruts_persos_52")
OUT_ROOT = os.path.join(ROOT, "Assets", "Art", "Personnages52")
OUT_UI = os.path.join(ROOT, "Assets", "Art", "UI")
MANIFEST_PATH = os.path.join(OUT_ROOT, "pivots_persos52.json")

STYLE_PERSO = (
    "High-definition 2D top-down 2.5D pixel art RPG sprite blending Moonlighter (2018) charm "
    "with Heroes of Hammerwatch II handcrafted detail. "
    "Steep 52-degree overhead downward camera angle strictly preserving the exact pose, facing direction, "
    "3D perspective and proportions of the input image. "
    "Crisp pixel clusters, clean dark warm brown-plum pixel outlines (never pure black), "
    "warm golden sunlight from upper-left, soft cool violet shading on lower-right, "
    "zero blur, zero photorealism, zero text, zero ground plane, zero cast shadow on background."
)

HERO_BASE_DESC = (
    "Cute heroic chibi medieval adventurer watchman sprite inspired by Will from Moonlighter (2018): "
    "fluffy snowy-white tousled hair, warm teal-blue adventurer tunic with dark navy hooded cloak, "
    "golden-ochre neck scarf, brown leather belt and travel backpack, dark brown boots, silver shortsword. "
)

SPRITES_52 = {
    # --- HÉROS VEILLEUR (9 poses 52°, même échelle que les PNJ du Village : ortho=2.8, wscale=0.65) ---
    "hero_bas_1": {
        "subdir": "Hero", "chroma": "magenta", "ortho": 2.8, "wscale": 0.65, "denoise": 0.78, "seed": 8101, "colors": 64,
        "prompt": HERO_BASE_DESC + (
            "Facing straight DOWN toward the viewer, front 3/4 overhead view, right boot stepping slightly forward, "
            "smiling determined chibi face visible under snowy-white bangs, shortsword sheathed at hip. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_PERSO
        ),
    },
    "hero_bas_2": {
        "subdir": "Hero", "chroma": "magenta", "ortho": 2.8, "wscale": 0.65, "denoise": 0.78, "seed": 8102, "colors": 64,
        "prompt": HERO_BASE_DESC + (
            "Facing straight DOWN toward the viewer, front overhead walking stride with left boot stepping forward, "
            "determined chibi face under fluffy white hair, golden scarf fluttering slightly, sword at hip. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_PERSO
        ),
    },
    "hero_haut_1": {
        "subdir": "Hero", "chroma": "magenta", "ortho": 2.8, "wscale": 0.65, "denoise": 0.76, "seed": 8103, "colors": 64,
        "prompt": HERO_BASE_DESC + (
            "Facing straight UP away from the viewer (back view), clearly showing the back of his fluffy white hair, "
            "hooded navy cloak, sturdy brown leather travel backpack and golden scarf edge, walking away with right foot forward. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_PERSO
        ),
    },
    "hero_haut_2": {
        "subdir": "Hero", "chroma": "magenta", "ortho": 2.8, "wscale": 0.65, "denoise": 0.76, "seed": 8104, "colors": 64,
        "prompt": HERO_BASE_DESC + (
            "Facing straight UP away from the viewer (back view), showing fluffy white hair crown, dark navy cloak, "
            "brown leather travel backpack, walking stride with left foot forward. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_PERSO
        ),
    },
    "hero_droite_1": {
        "subdir": "Hero", "chroma": "magenta", "ortho": 2.8, "wscale": 0.65, "denoise": 0.77, "seed": 8105, "colors": 64,
        "prompt": HERO_BASE_DESC + (
            "Facing RIGHT in crisp 3/4 side-profile overhead view, looking right with fluffy snowy-white hair, "
            "brown backpack on back, teal tunic, navy cloak, sword at side, right boot stepping forward to the right. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_PERSO
        ),
    },
    "hero_droite_2": {
        "subdir": "Hero", "chroma": "magenta", "ortho": 2.8, "wscale": 0.65, "denoise": 0.77, "seed": 8106, "colors": 64,
        "prompt": HERO_BASE_DESC + (
            "Facing RIGHT in crisp 3/4 side-profile overhead view, walking stride to the right with opposite leg forward, "
            "snowy-white hair, golden scarf, brown backpack on back, navy cloak fluttering. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_PERSO
        ),
    },
    "hero_attaque": {
        "subdir": "Hero", "chroma": "magenta", "ortho": 3.0, "wscale": 0.68, "denoise": 0.76, "seed": 8107, "colors": 72,
        "prompt": HERO_BASE_DESC + (
            "Dynamic action melee sword swing pose leaning forward-right, swinging his glowing steel shortsword "
            "with a crisp golden-cream pixel art slash arc trail in front of him, cloak billowing dramatically. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_PERSO
        ),
    },
    "hero_esquive": {
        "subdir": "Hero", "chroma": "magenta", "ortho": 2.8, "wscale": 0.65, "denoise": 0.76, "seed": 8108, "colors": 64,
        "prompt": HERO_BASE_DESC + (
            "Compact acrobatic dodge roll dash pose tucked forward to the right, fluffy white hair peeking forward, "
            "dark navy cloak and golden scarf streaming behind in motion. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_PERSO
        ),
    },
    "hero_mort": {
        "subdir": "Hero", "chroma": "magenta", "ortho": 2.8, "wscale": 0.65, "denoise": 0.76, "seed": 8109, "colors": 64,
        "prompt": HERO_BASE_DESC + (
            "Defeated RPG hero collapsed flat on the ground seen from steep 52-degree overhead view, "
            "white hair and closed eyes, teal tunic, backpack beside him and silver sword dropped nearby. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_PERSO
        ),
    },

    # --- ENNEMIS CORROMPUS (6 sprites 52°, chroma cyan pour les teintes violettes !) ---
    "slime_1": {
        "subdir": "Ennemis", "chroma": "cyan", "ortho": 2.4, "wscale": 0.56, "denoise": 0.78, "seed": 8201, "colors": 56,
        "prompt": (
            "Cute-menacing corrupted purple amethyst crystal slime RPG monster seen from a steep 52-degree overhead view. "
            "Squishy glossy violet gelatinous dome body with a glowing magenta-violet crystal shard sprouting from its top, "
            "luminous violet core and two bright glowing amber eyes peering forward. "
            "Isolated on completely flat solid bright cyan #00FFFF background. " + STYLE_PERSO
        ),
    },
    "slime_2": {
        "subdir": "Ennemis", "chroma": "cyan", "ortho": 2.4, "wscale": 0.56, "denoise": 0.78, "seed": 8202, "colors": 56,
        "prompt": (
            "Corrupted purple amethyst crystal slime RPG monster mid-hop stretched upward in a bouncy jump pose, "
            "glossy violet jelly body with tiny jelly droplets below, glowing magenta crystal spire on top and bright amber eyes. "
            "Isolated on completely flat solid bright cyan #00FFFF background. " + STYLE_PERSO
        ),
    },
    "boss_slime": {
        "subdir": "Ennemis", "chroma": "cyan", "ortho": 3.6, "wscale": 0.92, "denoise": 0.78, "seed": 8203, "colors": 72,
        "prompt": (
            "Colossal corrupted Anomaly King Slime RPG boss monster seen from a steep 52-degree overhead view. "
            "Massive bubbling deep-purple and obsidian gelatinous body crowned with five sharp glowing violet-magenta crystal spires, "
            "radiant glowing violet crystal core and three fierce glowing golden-amber eyes. "
            "Isolated on completely flat solid bright cyan #00FFFF background. " + STYLE_PERSO
        ),
    },
    "chomp_1": {
        "subdir": "Ennemis", "chroma": "cyan", "ortho": 2.8, "wscale": 0.66, "denoise": 0.78, "seed": 8204, "colors": 64,
        "prompt": (
            "Fierce corrupted dark-plum forest hound beast ('Chomp') RPG monster seen from a steep 52-degree overhead view. "
            "Stocky muscular dark purple-charcoal beast with jagged glowing violet crystal spines along its back, "
            "white bared fangs, sturdy dark claws and glowing amber predator eyes. "
            "Isolated on completely flat solid bright cyan #00FFFF background. " + STYLE_PERSO
        ),
    },
    "chomp_2": {
        "subdir": "Ennemis", "chroma": "cyan", "ortho": 2.8, "wscale": 0.66, "denoise": 0.78, "seed": 8205, "colors": 64,
        "prompt": (
            "Fierce corrupted dark-plum forest hound beast ('Chomp') mid-lunge pouncing forward with snapping jaws wide open, "
            "glowing violet mouth interior, sharp white fangs, glowing amethyst crystal spines bristling along its back and fiery amber eyes. "
            "Isolated on completely flat solid bright cyan #00FFFF background. " + STYLE_PERSO
        ),
    },
    "boss_chomp": {
        "subdir": "Ennemis", "chroma": "cyan", "ortho": 3.8, "wscale": 0.95, "denoise": 0.78, "seed": 8206, "colors": 72,
        "prompt": (
            "Massive armored Alpha Corrupted Chomp RPG boss beast seen from a steep 52-degree overhead view. "
            "Heavy obsidian-armored dire hound monster with twin jagged glowing violet crystal horns on its head, "
            "crystalline spine crest, gaping glowing purple-magenta fanged maw and blazing amber eyes. "
            "Isolated on completely flat solid bright cyan #00FFFF background. " + STYLE_PERSO
        ),
    },

    # --- PROPS FORÊT POURPRE 52° ---
    "anomalie_cristal_52": {
        "subdir": "ForetPourpre", "chroma": "cyan", "ortho": 4.6, "wscale": 0.95, "denoise": 0.78, "seed": 8301, "colors": 72,
        "prompt": (
            "Dramatic cluster of towering faceted glowing violet and magenta anomaly crystal spires erupting from cracked dark obsidian and mossy stone, "
            "seen from a steep 52-degree top-down RPG view, luminous crystalline facets with internal purple glow. "
            "Isolated on completely flat solid bright cyan #00FFFF background. " + STYLE_PERSO
        ),
    },
    "borne_rappel_52": {
        "subdir": "ForetPourpre", "chroma": "magenta", "ortho": 4.2, "wscale": 0.88, "denoise": 0.76, "seed": 8302, "colors": 72,
        "prompt": (
            "Ancient carved medieval sandstone teleportation waystone archway seen from a steep 52-degree front-facing top-down RPG view. "
            "Weathered mossy stone pillars and carved lintel with a golden rune crest framing a serene shimmering turquoise-gold portal orb floating inside. "
            "Isolated on completely flat solid neon magenta #FF00FF background. " + STYLE_PERSO
        ),
    },
    "ruine_pilier_52": {
        "subdir": "ForetPourpre", "chroma": "cyan", "ortho": 4.0, "wscale": 0.86, "denoise": 0.78, "seed": 8303, "colors": 64,
        "prompt": (
            "Weathered broken medieval carved stone ruin pillar with fallen stone drum beside it, green forest moss draped on top "
            "and a small glowing violet crystal shard sprouting from a crack at its base, seen from a steep 52-degree top-down RPG view. "
            "Isolated on completely flat solid bright cyan #00FFFF background. " + STYLE_PERSO
        ),
    },
}

STYLE_PORTRAIT = (
    "Charming high-definition 2D pixel art RPG character dialogue bust portrait in the warm cozy style of Moonlighter (2018) and Stardew Valley. "
    "Chest-up 3/4 view centered against a soft warm parchment-amber vignette background, expressive eyes, crisp pixel clusters, "
    "rich warm brown-plum pixel outlines, warm sunlit rim light, zero text, zero UI border, zero frame."
)

PORTRAITS = {
    "portrait_marchande": (8401, "Friendly warm medieval village woman shopkeeper with tied brown hair, rosy cheeks, cream blouse, burgundy apron and warm welcoming smile. " + STYLE_PORTRAIT),
    "portrait_forgeron":  (8402, "Jovial burly medieval village blacksmith with thick brown beard, wide-brimmed worn leather hat, soot smudge on cheek and hearty grin. " + STYLE_PORTRAIT),
    "portrait_herboriste":(8403, "Gentle kind medieval village herbalist woman wearing a forest-green hooded shawl with tiny dried lavender flowers tucked near her ear, calm serene smile. " + STYLE_PORTRAIT),
    "portrait_sage":      (8404, "Wise elderly medieval village sage with snowy-white hair, long white beard, kind twinkling eyes, teal-and-ochre scholar collar. " + STYLE_PORTRAIT),
    "portrait_enfant":    (8405, "Cheerful energetic medieval village child with messy chestnut hair, bright curious eyes, freckles and warm golden-yellow tunic, wide playful grin. " + STYLE_PORTRAIT),
    "portrait_chien":     (8406, "Adorable fluffy golden-brown and cream village dog wearing a bright red bandana around its neck, tongue playfully out, happy sparkling eyes. " + STYLE_PORTRAIT),
    "portrait_hero":      (8407, "Young determined medieval adventurer hero inspired by Will from Moonlighter: fluffy snowy-white tousled hair, teal tunic, dark navy hood collar and golden scarf, confident warm gaze. " + STYLE_PORTRAIT),
}

MENU_PROMPT = (
    "Epic cozy high-definition 2D pixel art RPG title screen landscape illustration blending Moonlighter (2018) and Heroes of Hammerwatch II. "
    "Wide scenic dusk view overlooking a warm sunlit-twilight medieval timber-and-stone village nestled in a lush autumn pine and golden maple forest, "
    "cozy cottage windows and cobblestone lanterns glowing warm honey-amber in the foreground-left and center-right, "
    "while far beyond the dark misty northern forest ridge a mysterious towering violet-magenta crystalline Anomaly spire glows softly against a deep indigo starry twilight sky. "
    "Rich handcrafted pixel art clusters, painterly atmospheric depth, clear darker sky composition in the upper-center for a game title logo, "
    "STRICTLY ZERO TEXT, ZERO LETTERS, ZERO LOGO, ZERO UI BUTTONS, ZERO CHARACTERS IN FOREGROUND."
)


def composer_sur_chroma(blender_color_path, chroma, tmp_path, size=640):
    im = Image.open(blender_color_path).convert("RGBA")
    if im.size != (size, size):
        im = im.resize((size, size), Image.Resampling.LANCZOS)
    bg_rgb = (255, 0, 255) if chroma == "magenta" else (0, 255, 255)
    bg = Image.new("RGBA", im.size, bg_rgb + (255,))
    comp = Image.alpha_composite(bg, im).convert("RGB")
    comp.save(tmp_path)
    return tmp_path


def run_flux3_img2img(client, chroma_path, nom, prompt, seed, denoise, steps=10, forcer=False):
    os.makedirs(RAW_FLUX_DIR, exist_ok=True)
    dst = os.path.join(RAW_FLUX_DIR, f"{nom}.png")
    if os.path.exists(dst) and not forcer:
        print(f"[cache] {nom}.png déjà stylisé", flush=True)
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
    wf["9"]["inputs"]["filename_prefix"] = f"caution_persos52/{nom}"

    t0 = time.time()
    pid = client.queue(wf)
    entry = client.wait(pid, timeout=1800)
    files = client.download_outputs(entry, RAW_FLUX_DIR)
    if not files:
        raise RuntimeError(f"Aucune sortie ComfyUI pour {nom}")
    if os.path.abspath(files[0]) != os.path.abspath(dst):
        os.replace(files[0], dst)
    print(f"[flux3-i2i] {nom}.png (steps={steps}, denoise={denoise}) en {time.time() - t0:.1f} s", flush=True)
    return dst


def run_flux3_t2i(client, nom, prompt, seed, w, h, steps=10, forcer=False):
    os.makedirs(RAW_FLUX_DIR, exist_ok=True)
    dst = os.path.join(RAW_FLUX_DIR, f"{nom}.png")
    if os.path.exists(dst) and not forcer:
        print(f"[cache] {nom}.png déjà généré", flush=True)
        return dst

    with open(WORKFLOW_PATH, encoding="utf-8") as f:
        wf = {k: v for k, v in json.load(f).items() if not k.startswith("_")}

    wf["4"]["inputs"]["text"] = prompt
    wf["6"]["inputs"]["width"] = w
    wf["6"]["inputs"]["height"] = h
    wf["7"]["inputs"]["seed"] = seed
    wf["7"]["inputs"]["steps"] = steps
    wf["7"]["inputs"]["denoise"] = 1.0
    wf["9"]["inputs"]["filename_prefix"] = f"caution_ui/{nom}"

    t0 = time.time()
    pid = client.queue(wf)
    entry = client.wait(pid, timeout=1800)
    files = client.download_outputs(entry, RAW_FLUX_DIR)
    if not files:
        raise RuntimeError(f"Aucune sortie ComfyUI pour {nom}")
    if os.path.abspath(files[0]) != os.path.abspath(dst):
        os.replace(files[0], dst)
    print(f"[flux3-t2i] {nom}.png ({w}x{h}) en {time.time() - t0:.1f} s", flush=True)
    return dst


def finaliser_sprite(nom, spec, flux_path, shadow_blender_path):
    out_dir = os.path.join(OUT_ROOT, spec["subdir"])
    sh_dir = os.path.join(OUT_ROOT, "Ombres")
    os.makedirs(out_dir, exist_ok=True)
    os.makedirs(sh_dir, exist_ok=True)

    flux_rgb = Image.open(flux_path).convert("RGB")
    rgba = detourage_chroma(flux_rgb, chroma=spec["chroma"])
    arr = np.asarray(rgba).copy()

    color_full_px = max(64, int(round(spec["ortho"] * spec["wscale"] * 128.0)))
    fa = arr.astype(np.float32)
    an = fa[:, :, 3:4] / 255.0
    pre = Image.fromarray(np.clip(np.concatenate([fa[:, :, :3] * an, fa[:, :, 3:4]], axis=2), 0, 255).astype(np.uint8), "RGBA")
    resized = pre.resize((color_full_px, color_full_px), Image.Resampling.LANCZOS)
    ra = np.asarray(resized, dtype=np.float32)
    a_out = filtrer_ilots_parasites(ra[:, :, 3] >= 120.0)
    denom = np.maximum(ra[:, :, 3:4] / 255.0, 1e-3)
    rgb_out = np.where(a_out[..., None], np.clip(ra[:, :, :3] / denom, 0, 255), 0.0)

    rgb_img = Image.fromarray(rgb_out.astype(np.uint8), "RGB")
    rgb_sharp = rgb_img.filter(ImageFilter.UnsharpMask(radius=0.85, percent=120, threshold=3))
    rgb_q = rgb_sharp.quantize(colors=spec["colors"], method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
    qa = np.asarray(rgb_q, dtype=np.uint8)
    full_sprite = np.zeros((color_full_px, color_full_px, 4), dtype=np.uint8)
    full_sprite[:, :, :3] = np.where(a_out[..., None], qa, 0)
    full_sprite[:, :, 3] = np.where(a_out, 255, 0)

    ys, xs = np.nonzero(full_sprite[:, :, 3] > 0)
    if len(xs) == 0:
        raise RuntimeError(f"Sprite vide après détourage pour {nom}")
    x0, x1 = max(0, int(xs.min()) - 4), min(color_full_px, int(xs.max()) + 5)
    y0, y1 = max(0, int(ys.min()) - 4), min(color_full_px, int(ys.max()) + 5)
    cropped = full_sprite[y0:y1, x0:x1].copy()
    cw, ch = x1 - x0, y1 - y0

    anchor_x_full = color_full_px * 0.5
    anchor_y_full = float(ys.max()) - 2.0
    piv_x = (anchor_x_full - x0) / float(cw)
    piv_y = (y1 - anchor_y_full) / float(ch)

    sprite_path = os.path.join(out_dir, f"{nom}.png")
    Image.fromarray(cropped, "RGBA").save(sprite_path)

    # Ombre 3D Blender vers bas-droite
    sh_full_px = max(64, int(round(spec["ortho"] * SHADOW_ORTHO_MULT * spec["wscale"] * 128.0)))
    sh_raw = Image.open(shadow_blender_path).convert("RGBA").resize((sh_full_px, sh_full_px), Image.Resampling.LANCZOS)
    sh_arr = np.asarray(sh_raw, dtype=np.float32)
    sh_alpha = np.clip((sh_arr[:, :, 3] - 22.0) * 0.58, 0.0, 124.0)
    fade = min(48, sh_full_px // 6)
    if fade > 4:
        ramp = np.linspace(0.0, 1.0, fade, dtype=np.float32)
        wx = np.ones(sh_full_px, dtype=np.float32); wx[:fade] = ramp; wx[-fade:] = ramp[::-1]
        wy = np.ones(sh_full_px, dtype=np.float32); wy[:fade] = ramp; wy[-fade:] = ramp[::-1]
        sh_alpha *= wy[:, None] * wx[None, :]
    sh_alpha_u8 = np.asarray(Image.fromarray(sh_alpha.astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(radius=1.4)), dtype=np.uint8)
    sh_alpha_u8 = np.where(sh_alpha_u8 <= 4, 0, sh_alpha_u8).astype(np.uint8)

    sh_rgba = np.zeros((sh_full_px, sh_full_px, 4), dtype=np.uint8)
    sh_rgba[:, :, 0] = 24; sh_rgba[:, :, 1] = 20; sh_rgba[:, :, 2] = 44; sh_rgba[:, :, 3] = sh_alpha_u8
    sys_s, sxs_s = np.nonzero(sh_rgba[:, :, 3] > 4)
    if len(sxs_s) > 0:
        sx0, sx1 = max(0, int(sxs_s.min()) - 4), min(sh_full_px, int(sxs_s.max()) + 5)
        sy0, sy1 = max(0, int(sys_s.min()) - 4), min(sh_full_px, int(sys_s.max()) + 5)
        sh_crop = sh_rgba[sy0:sy1, sx0:sx1]
        dx_a = anchor_x_full - (color_full_px * 0.5)
        dy_a = anchor_y_full - (color_full_px * 0.5)
        spiv_x = ((sh_full_px * 0.5 + dx_a) - sx0) / float(sx1 - sx0)
        spiv_y = (sy1 - (sh_full_px * 0.5 + dy_a)) / float(sy1 - sy0)
    else:
        sh_crop = np.zeros((16, 16, 4), dtype=np.uint8)
        spiv_x, spiv_y = 0.5, 0.5

    sh_path = os.path.join(sh_dir, f"{nom}_shadow.png")
    Image.fromarray(sh_crop, "RGBA").save(sh_path)
    print(f"[ok-persos52] {nom} -> {cw}x{ch} piv=({piv_x:.3f},{piv_y:.3f})", flush=True)
    return {
        "sprite_rel": f"{spec['subdir']}/{nom}.png",
        "sprite_pivot": [round(piv_x, 4), round(piv_y, 4)],
        "shadow_rel": f"Ombres/{nom}_shadow.png",
        "shadow_pivot": [round(spiv_x, 4), round(spiv_y, 4)],
    }


def generer_miroirs_gauche(manifest):
    """Crée hero_gauche_1 et hero_gauche_2 en miroir horizontal propre de hero_droite_* (cohérence parfaite !)."""
    for idx in (1, 2):
        src_nom = f"hero_droite_{idx}"
        dst_nom = f"hero_gauche_{idx}"
        if src_nom not in manifest:
            continue
        src_info = manifest[src_nom]
        src_path = os.path.join(OUT_ROOT, src_info["sprite_rel"])
        dst_rel = f"Hero/{dst_nom}.png"
        dst_path = os.path.join(OUT_ROOT, dst_rel)
        im = Image.open(src_path).convert("RGBA").transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        im.save(dst_path)
        px, py = src_info["sprite_pivot"]
        manifest[dst_nom] = {
            "sprite_rel": dst_rel,
            "sprite_pivot": [round(1.0 - px, 4), py],
            # Garde l'ombre bas-droite non inversée pour cohérence solaire !
            "shadow_rel": src_info["shadow_rel"],
            "shadow_pivot": src_info["shadow_pivot"],
        }
        print(f"[miroir] {dst_nom}.png généré depuis {src_nom}.png", flush=True)


def planche_contact(items, dst_path, cell=220, cols=5, bg_color=(48, 56, 46)):
    if not items:
        return
    rows = (len(items) + cols - 1) // cols
    board = Image.new("RGB", (cols * cell, rows * (cell + 26)), bg_color)
    draw = ImageDraw.Draw(board)
    for i, (label, path) in enumerate(items):
        if not os.path.exists(path):
            continue
        r, c = divmod(i, cols)
        x0, y0 = c * cell, r * (cell + 26)
        im = Image.open(path).convert("RGBA")
        scale = min((cell - 16) / max(1, im.width), (cell - 16) / max(1, im.height))
        nw, nh = max(1, int(im.width * scale)), max(1, int(im.height * scale))
        im_r = im.resize((nw, nh), Image.Resampling.NEAREST if scale >= 1.0 else Image.Resampling.LANCZOS)
        ox = x0 + (cell - nw) // 2
        oy = y0 + (cell - nh) // 2
        board.paste(im_r, (ox, oy), im_r)
        draw.text((x0 + 8, y0 + cell + 4), label, fill=(245, 238, 210))
    os.makedirs(os.path.dirname(dst_path), exist_ok=True)
    board.save(dst_path)
    print(f"[planche] {dst_path} ({len(items)} items)", flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--etape", choices=["sprites", "portraits", "menu", "tout"], default="tout")
    ap.add_argument("--seul")
    ap.add_argument("--forcer", action="store_true")
    args = ap.parse_args()

    client = ComfyClient()
    client.system_stats()

    # 1. SPRITES 52° (Blender -> FLUX 3 Klein img2img -> 128 PPU)
    if args.etape in ("sprites", "tout"):
        manifest = {}
        if os.path.exists(MANIFEST_PATH):
            with open(MANIFEST_PATH, encoding="utf-8") as f:
                manifest = json.load(f)

        tmp_dir = os.path.join(HERE, "tmp_chroma_persos52")
        os.makedirs(tmp_dir, exist_ok=True)

        for nom, spec in SPRITES_52.items():
            if args.seul and nom != args.seul:
                continue
            bc = os.path.join(BLENDER_DIR, f"{nom}_color.png")
            bs = os.path.join(BLENDER_DIR, f"{nom}_shadow.png")
            if not os.path.exists(bc):
                raise FileNotFoundError(f"Gabarit Blender manquant : {bc}")
            in_sz = 768 if spec["ortho"] >= 3.6 else 640
            chroma_path = composer_sur_chroma(bc, spec["chroma"], os.path.join(tmp_dir, f"{nom}.png"), size=in_sz)
            flux_path = run_flux3_img2img(client, chroma_path, nom, spec["prompt"], spec["seed"], spec["denoise"], steps=10, forcer=args.forcer)
            manifest[nom] = finaliser_sprite(nom, spec, flux_path, bs)

        generer_miroirs_gauche(manifest)
        os.makedirs(OUT_ROOT, exist_ok=True)
        with open(MANIFEST_PATH, "w", encoding="utf-8") as f:
            json.dump(manifest, f, indent=2, ensure_ascii=False)

        items = [(k, os.path.join(OUT_ROOT, v["sprite_rel"])) for k, v in manifest.items()]
        planche_contact(items, os.path.join(OUT_ROOT, "planche_persos52.png"), cell=210, cols=5)

    # 2. PORTRAITS HD DIALOGUE/HUD (256x256 pixel art Moonlighter)
    if args.etape in ("portraits", "tout"):
        p_dir = os.path.join(OUT_UI, "Portraits")
        os.makedirs(p_dir, exist_ok=True)
        p_items = []
        for nom, (seed, prompt) in PORTRAITS.items():
            if args.seul and nom != args.seul:
                continue
            raw = run_flux3_t2i(client, nom, prompt, seed, 640, 640, steps=10, forcer=args.forcer)
            im = Image.open(raw).convert("RGB").resize((256, 256), Image.Resampling.LANCZOS)
            im = im.filter(ImageFilter.UnsharpMask(radius=0.8, percent=115, threshold=2))
            im = im.quantize(colors=96, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
            dst = os.path.join(p_dir, f"{nom}.png")
            im.save(dst)
            print(f"[portrait] {nom}.png (256x256) OK", flush=True)
            p_items.append((nom, dst))
        if not args.seul:
            planche_contact(p_items, os.path.join(p_dir, "planche_portraits.png"), cell=260, cols=4, bg_color=(36, 28, 30))

    # 3. FOND MENU PRINCIPAL 16:9 (1280x720 HD pixel art)
    if args.etape in ("menu", "tout"):
        if not args.seul or args.seul == "menu_fond_village":
            os.makedirs(OUT_UI, exist_ok=True)
            raw = run_flux3_t2i(client, "menu_fond_village", MENU_PROMPT, 8501, 1280, 720, steps=12, forcer=args.forcer)
            im = Image.open(raw).convert("RGB")
            im = im.filter(ImageFilter.UnsharpMask(radius=0.9, percent=110, threshold=2))
            im = im.quantize(colors=160, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
            dst = os.path.join(OUT_UI, "menu_fond_village.png")
            im.save(dst)
            print(f"[menu] {dst} ({im.size[0]}x{im.size[1]}) OK", flush=True)


if __name__ == "__main__":
    main()
