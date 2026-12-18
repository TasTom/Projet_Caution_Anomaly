#!/usr/bin/env python3
"""
Passe artistique "Moonlighter Lisse" (Cel-Shading Pixel Art HD 128 PPU) :
  1. Genere 3 nouvelles planches de sol 512x512 seamless ultra-lisses facon Moonlighter :
     - sol_herbe_512.png  : prairie ensoleillee veloutee vert-pomme chaud, touffes rares et propres, ZERO grain.
     - sol_terre_512.png  : chemin sable-creme lisse et chaleureux, petits galets doux, ZERO gravier bruite.
     - sol_dalles_512.png : grandes dalles peintes lisses aux joints nets et biseaux doux, ZERO bruit rocheux.
  2. Retraite TOUS les sprites 52° (37 Village60 + 20 Personnages52 + 2 flore Village128) depuis
     les bruts 1024x1024 FLUX 3 Klein avec lissage preservant les contours (Mean-Shift + Bilateral OpenCV),
     suppression de l'UnsharpMask granuleux, palette cel-art harmonieuse (32-52 teintes) et chaleur Moonlighter,
     en conservant AU PIXEL PRES la perspective 52°, les silhouettes, les pivots et les ombres 3D !
"""
import json
import math
import os
import sys
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, HERE)

from generer_village_128 import detourage_chroma  # noqa: E402
from styliser_60deg import ASSETS_60, OUT_ROOT as OUT_VILLAGE, RAW_FLUX_DIR as RAW_VILLAGE, filtrer_ilots_parasites  # noqa: E402
from generer_personnages_et_ui import SPRITES_52, OUT_ROOT as OUT_PERSOS, RAW_FLUX_DIR as RAW_PERSOS, generer_miroirs_gauche, planche_contact  # noqa: E402


# =========================================================================
# 1. SOLS 512x512 SEAMLESS ULTRA-LISSES FACON MOONLIGHTER
# =========================================================================

def _bruit_periodique(size, freq, seed):
    """Bruit lisse 100% periodique (raccord parfait en X et Y sans aucune couture)."""
    rng = np.random.default_rng(seed)
    grid = rng.uniform(0.0, 1.0, (freq, freq)).astype(np.float32)
    y = np.linspace(0.0, freq, size, endpoint=False, dtype=np.float32)
    x = np.linspace(0.0, freq, size, endpoint=False, dtype=np.float32)
    iy0 = np.floor(y).astype(np.int32) % freq
    ix0 = np.floor(x).astype(np.int32) % freq
    iy1 = (iy0 + 1) % freq
    ix1 = (ix0 + 1) % freq
    fy = y - np.floor(y)
    fx = x - np.floor(x)
    # Smoothstep cubique
    fy = fy * fy * (3.0 - 2.0 * fy)
    fx = fx * fx * (3.0 - 2.0 * fx)
    v00 = grid[iy0[:, None], ix0[None, :]]
    v10 = grid[iy0[:, None], ix1[None, :]]
    v01 = grid[iy1[:, None], ix0[None, :]]
    v11 = grid[iy1[:, None], ix1[None, :]]
    top = v00 * (1.0 - fx[None, :]) + v10 * fx[None, :]
    bot = v01 * (1.0 - fx[None, :]) + v11 * fx[None, :]
    return top * (1.0 - fy[:, None]) + bot * fy[:, None]


def _dessiner_wrap(draw_fn, size, x, y, *args, **kwargs):
    """Dessine un motif en le dupliquant sur les bords opposes pour garantir un pavage 100% seamless."""
    for ox in (-size, 0, size):
        for oy in (-size, 0, size):
            draw_fn(x + ox, y + oy, *args, **kwargs)


def generer_sol_herbe_moonlighter(dst_path, size=512):
    """Prairie Moonlighter : aplat veloute vert-pomme ensoleille + larges ondulations douces + touffes d'herbe propres."""
    n1 = _bruit_periodique(size, 4, 101)
    n2 = _bruit_periodique(size, 8, 102)
    wave = 0.65 * n1 + 0.35 * n2  # 0..1 tres doux

    # Palette exacte des prairies de Moonlighter (images 2 & 6 de reference)
    c_mid = np.array([150.0, 186.0, 62.0], dtype=np.float32)
    c_sun = np.array([164.0, 198.0, 72.0], dtype=np.float32)
    c_shd = np.array([136.0, 172.0, 54.0], dtype=np.float32)

    # Paliers cel-art tres doux (plages lisses au lieu de bruit pixel par pixel)
    arr = np.zeros((size, size, 3), dtype=np.float32)
    t_sun = np.clip((wave - 0.52) / 0.28, 0.0, 1.0)
    t_shd = np.clip((0.44 - wave) / 0.28, 0.0, 1.0)
    arr = c_mid[None, None, :] * (1.0 - t_sun[..., None] - t_shd[..., None]) \
        + c_sun[None, None, :] * t_sun[..., None] \
        + c_shd[None, None, :] * t_shd[..., None]

    # Quantifie le fond en 5 bandes veloutees tres proches (zero bruit, rendu peint lisse)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB")
    draw = ImageDraw.Draw(img)
    rng = np.random.default_rng(202601)

    # Quelques touffes d'herbe propres (3 petits brins nets style Moonlighter, bien espaces -> 92% de surface lisse !)
    pts_herbe = []
    for _ in range(280):
        if len(pts_herbe) >= 34:
            break
        px = int(rng.integers(0, size))
        py = int(rng.integers(0, size))
        # Distance minimale torique pour eviter les paquets
        ok = True
        for qx, qy in pts_herbe:
            dx = min(abs(px - qx), size - abs(px - qx))
            dy = min(abs(py - qy), size - abs(py - qy))
            if dx * dx + dy * dy < 54 * 54:
                ok = False
                break
        if ok:
            pts_herbe.append((px, py))

    def draw_tuft(cx, cy, style):
        col_dark = (110, 148, 42)
        col_light = (176, 208, 84)
        # Base d'ombre douce
        draw.rectangle([cx - 5, cy + 1, cx + 5, cy + 3], fill=(122, 158, 48))
        # 3 brins pixel art nets
        draw.line([(cx - 4, cy + 1), (cx - 7, cy - 5)], fill=col_dark, width=2)
        draw.line([(cx,     cy + 1), (cx + (1 if style else -1), cy - 7)], fill=col_dark, width=2)
        draw.line([(cx + 4, cy + 1), (cx + 7, cy - 4)], fill=col_dark, width=2)
        draw.point((cx - 7, cy - 6), fill=col_light)
        draw.point((cx + (1 if style else -1), cy - 8), fill=col_light)

    for i, (px, py) in enumerate(pts_herbe):
        _dessiner_wrap(draw_tuft, size, px, py, i % 2)

    # 9 petites fleurettes discretes (creme / jaune bouton d'or) facon Moonlighter
    def draw_flower(cx, cy, c_petal):
        draw.ellipse([cx - 3, cy - 1, cx + 3, cy + 3], fill=(116, 152, 44))
        draw.rectangle([cx - 2, cy - 2, cx + 2, cy + 1], fill=c_petal)
        draw.point((cx, cy - 1), fill=(246, 210, 86))

    for i in range(9):
        fx = int(rng.integers(0, size))
        fy = int(rng.integers(0, size))
        c_p = (250, 244, 216) if i % 3 != 0 else (252, 224, 112)
        _dessiner_wrap(draw_flower, size, fx, fy, c_p)

    img.save(dst_path)
    print(f"[sol-lisse] {dst_path} OK (Moonlighter prairie veloutee)", flush=True)


def generer_sol_terre_moonlighter(dst_path, size=512):
    """Chemin de terre Moonlighter : sable-creme chaud tres lisse, nuages ocre doux et rares galets propres."""
    n1 = _bruit_periodique(size, 4, 201)
    n2 = _bruit_periodique(size, 8, 202)
    wave = 0.70 * n1 + 0.30 * n2

    c_mid = np.array([220.0, 198.0, 140.0], dtype=np.float32)
    c_hi  = np.array([232.0, 212.0, 158.0], dtype=np.float32)
    c_lo  = np.array([204.0, 180.0, 122.0], dtype=np.float32)

    t_hi = np.clip((wave - 0.54) / 0.30, 0.0, 1.0)
    t_lo = np.clip((0.46 - wave) / 0.30, 0.0, 1.0)
    arr = c_mid[None, None, :] * (1.0 - t_hi[..., None] - t_lo[..., None]) \
        + c_hi[None, None, :] * t_hi[..., None] \
        + c_lo[None, None, :] * t_lo[..., None]

    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB")
    draw = ImageDraw.Draw(img)
    rng = np.random.default_rng(202602)

    # Quelques rares galets lisses et petites taches ocre tres propres (ZERO gravier granuleux !)
    def draw_pebble(cx, cy, rx, ry, col_top, col_shd):
        draw.ellipse([cx - rx, cy - ry + 1, cx + rx, cy + ry + 1], fill=col_shd)
        draw.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=col_top)

    for i in range(18):
        px = int(rng.integers(0, size))
        py = int(rng.integers(0, size))
        rx = int(rng.integers(3, 6))
        ry = max(2, rx - 1)
        if i % 2 == 0:
            _dessiner_wrap(draw_pebble, size, px, py, rx, ry, (194, 170, 114), (178, 154, 102))
        else:
            _dessiner_wrap(draw_pebble, size, px, py, rx + 2, ry + 1, (236, 218, 168), (214, 192, 136))

    img.save(dst_path)
    print(f"[sol-lisse] {dst_path} OK (Moonlighter sable-creme lisse)", flush=True)


def generer_sol_dalles_moonlighter(dst_path, size=512):
    """Dalles de place Moonlighter : grandes pierres lisses a coins arrondis, biseaux propres, joints nets sans bruit."""
    # Fond de jointure chaud-brun doux
    img = Image.new("RGB", (size, size), (124, 112, 96))
    draw = ImageDraw.Draw(img)
    rng = np.random.default_rng(202603)

    # 8 rangees de 64px de haut (raccord vertical 8*64 = 512 exact !)
    rows = 8
    row_h = size // rows
    # Largeurs modulaires par rangee qui somment exactement a 512 (raccord horizontal 100% seamless !)
    row_patterns = [
        [96, 128, 96, 112, 80],
        [112, 80, 128, 96, 96],
        [80, 112, 96, 128, 96],
        [128, 96, 80, 112, 96],
        [96, 96, 128, 80, 112],
        [112, 128, 80, 96, 96],
        [80, 96, 112, 128, 96],
        [128, 80, 96, 96, 112],
    ]
    palette_dalles = [
        (212, 202, 180),
        (204, 194, 172),
        (218, 210, 190),
        (196, 186, 166),
        (208, 198, 174),
    ]

    for r in range(rows):
        y0 = r * row_h
        y1 = y0 + row_h
        x = (r * 32) % size  # decalage en quinconce
        for w_slab in row_patterns[r]:
            col = palette_dalles[int(rng.integers(0, len(palette_dalles)))]
            col_hi = tuple(min(255, c + 14) for c in col)
            col_lo = tuple(max(0, c - 22) for c in col)
            col_rim = tuple(max(0, c - 44) for c in col)
            gap = 4

            def draw_slab(sx, sy):
                ax0, ay0 = sx + gap, sy + gap
                ax1, ay1 = sx + w_slab - gap, sy + row_h - gap
                # Ombre portee basse de la dalle
                draw.rounded_rectangle([ax0, ay0 + 2, ax1, ay1 + 2], radius=8, fill=col_rim)
                # Corps lisse principal
                draw.rounded_rectangle([ax0, ay0, ax1, ay1], radius=8, fill=col)
                # Biseau bas-droite doux
                draw.rounded_rectangle([ax0 + 3, ay1 - 7, ax1 - 3, ay1 - 1], radius=4, fill=col_lo)
                # Reflet haut-gauche doux
                draw.rounded_rectangle([ax0 + 4, ay0 + 2, ax1 - 6, ay0 + 7], radius=3, fill=col_hi)
                # Remet le plateau central parfaitement lisse par-dessus
                draw.rounded_rectangle([ax0 + 4, ay0 + 6, ax1 - 4, ay1 - 6], radius=5, fill=col)

            _dessiner_wrap(draw_slab, size, x, y0)
            x = (x + w_slab) % size

    # Quelques touffes de mousse plates tres propres dans les intersections de joints
    def draw_moss(cx, cy):
        draw.ellipse([cx - 7, cy - 4, cx + 7, cy + 4], fill=(118, 152, 58))
        draw.ellipse([cx - 5, cy - 3, cx + 3, cy + 2], fill=(144, 178, 72))

    for r in range(0, rows, 2):
        mx = int(rng.integers(0, size))
        my = r * row_h
        _dessiner_wrap(draw_moss, size, mx, my)

    img.save(dst_path)
    print(f"[sol-lisse] {dst_path} OK (Moonlighter dalles lisses)", flush=True)


# =========================================================================
# 2. LISSAGE CEL-SHADING MOONLIGHTER PRESERVANT LES CONTOURS (OPENCV)
# =========================================================================

def lisser_cel_moonlighter_rgb(rgb_u8, mask_bool, force="normal"):
    """
    Lisse l'interieur du sprite en aplats veloutes style Moonlighter tout en gardant
    100% des contours sombres, fenetres, yeux et silhouettes parfaitement nets :
      - Inpainting doux autour du masque (evite tout saignement du fond noir/chroma).
      - Mean-Shift Filtering + Bilateral Filtering (efface le grain haute frequence).
      - Rehausse subtilement les contours sombres naturels pour la lisibilite pixel art.
    """
    h, w = mask_bool.shape
    # Remplit l'exterieur du masque par dilatation des pixels valides (zero bord sombre)
    inv = (~mask_bool).astype(np.uint8)
    bgr = cv2.cvtColor(rgb_u8, cv2.COLOR_RGB2BGR)
    if inv.any():
        bgr_pad = cv2.inpaint(bgr, inv, inpaintRadius=5, flags=cv2.INPAINT_TELEA)
    else:
        bgr_pad = bgr

    if force == "doux":
        # Pour les petits personnages/visages (preserve les yeux et traits fins !)
        ms = cv2.pyrMeanShiftFiltering(bgr_pad, sp=8, sr=20)
        sm = cv2.bilateralFilter(ms, d=7, sigmaColor=28, sigmaSpace=8)
    else:
        # Pour batiments, arbres, rochers, props (lisse franchement les tuiles/feuilles en aplats Moonlighter)
        ms = cv2.pyrMeanShiftFiltering(bgr_pad, sp=14, sr=28)
        sm = cv2.bilateralFilter(ms, d=9, sigmaColor=40, sigmaSpace=14)
        sm = cv2.bilateralFilter(sm, d=7, sigmaColor=26, sigmaSpace=10)

    # Preserve les vrais contours sombres d'origine (lignes de dessin brun-prune) pour zero effet "flou"
    gray_orig = cv2.cvtColor(bgr_pad, cv2.COLOR_BGR2GRAY).astype(np.float32)
    gray_sm = cv2.cvtColor(sm, cv2.COLOR_BGR2GRAY).astype(np.float32)
    # Les traits sombres marques (difference locale negative forte) sont preserves a 65%
    dark_line = np.clip((gray_sm - gray_orig - 16.0) / 42.0, 0.0, 1.0)
    blend = sm.astype(np.float32) * (1.0 - dark_line[..., None] * 0.55) + bgr_pad.astype(np.float32) * (dark_line[..., None] * 0.55)

    # Legere chaleur & luminosite cozy Moonlighter (+4% saturation douce, ombres moins dures)
    hsv = cv2.cvtColor(np.clip(blend, 0, 255).astype(np.uint8), cv2.COLOR_BGR2HSV).astype(np.float32)
    hsv[:, :, 1] = np.clip(hsv[:, :, 1] * 1.06, 0, 255)
    hsv[:, :, 2] = np.clip(hsv[:, :, 2] * 1.03 + 4.0, 0, 255)
    out_bgr = cv2.cvtColor(hsv.astype(np.uint8), cv2.COLOR_HSV2BGR)
    return cv2.cvtColor(out_bgr, cv2.COLOR_BGR2RGB)


def retraiter_sprite_lisse(nom, spec, raw_dir, out_root, force="normal"):
    flux_path = os.path.join(raw_dir, f"{nom}.png")
    if not os.path.exists(flux_path):
        print(f"[skip] brut absent : {flux_path}")
        return None

    out_dir = os.path.join(out_root, spec["subdir"])
    os.makedirs(out_dir, exist_ok=True)

    flux_rgb = Image.open(flux_path).convert("RGB")
    rgba = detourage_chroma(flux_rgb, chroma=spec["chroma"])
    arr = np.asarray(rgba).copy()
    mask_raw = arr[:, :, 3] >= 120

    # Lissage cel-art Moonlighter AVANT mise a l'echelle 128 PPU (qualite maximale !)
    rgb_lisse = lisser_cel_moonlighter_rgb(arr[:, :, :3], mask_raw, force=force)
    arr_lisse = np.dstack([rgb_lisse, arr[:, :, 3]])

    color_full_px = max(64, int(round(spec["ortho"] * spec["wscale"] * 128.0)))
    fa = arr_lisse.astype(np.float32)
    an = fa[:, :, 3:4] / 255.0
    pre = Image.fromarray(np.clip(np.concatenate([fa[:, :, :3] * an, fa[:, :, 3:4]], axis=2), 0, 255).astype(np.uint8), "RGBA")
    resized = pre.resize((color_full_px, color_full_px), Image.Resampling.LANCZOS)
    ra = np.asarray(resized, dtype=np.float32)
    a_out = filtrer_ilots_parasites(ra[:, :, 3] >= 120.0)
    denom = np.maximum(ra[:, :, 3:4] / 255.0, 1e-3)
    rgb_out = np.where(a_out[..., None], np.clip(ra[:, :, :3] / denom, 0, 255), 0.0)

    # Palette cel-shading propre sans UnsharpMask (zero grain !) : 36-54 couleurs harmonieuses
    nb_col = max(28, min(56, int(spec["colors"] * 0.62)))
    rgb_img = Image.fromarray(rgb_out.astype(np.uint8), "RGB")
    rgb_q = rgb_img.quantize(colors=nb_col, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
    qa = np.asarray(rgb_q, dtype=np.uint8)

    full_sprite = np.zeros((color_full_px, color_full_px, 4), dtype=np.uint8)
    full_sprite[:, :, :3] = np.where(a_out[..., None], qa, 0)
    full_sprite[:, :, 3] = np.where(a_out, 255, 0)

    ys, xs = np.nonzero(full_sprite[:, :, 3] > 0)
    if len(xs) == 0:
        raise RuntimeError(f"Sprite vide apres lissage : {nom}")
    x0, x1 = max(0, int(xs.min()) - 4), min(color_full_px, int(xs.max()) + 5)
    y0, y1 = max(0, int(ys.min()) - 4), min(color_full_px, int(ys.max()) + 5)
    cropped = full_sprite[y0:y1, x0:x1].copy()
    cw, ch = x1 - x0, y1 - y0

    # Harmonisation colorimetrique du muret nord avec la nouvelle prairie lisse Moonlighter
    if nom == "muret_terrasse_52":
        cf = cropped.astype(np.float32)
        yy_m = np.arange(ch, dtype=np.float32)[:, None]
        xx_m = np.arange(cw, dtype=np.float32)[None, :]
        is_grass = (yy_m < ch * 0.56) & (cf[:, :, 1] > cf[:, :, 0] * 0.90) & (cf[:, :, 1] > cf[:, :, 2] * 1.10)
        cf[:, :, 0] = np.where(is_grass, np.clip(cf[:, :, 0] * 0.96, 0, 255), cf[:, :, 0])
        cf[:, :, 1] = np.where(is_grass, np.clip(cf[:, :, 1] * 0.92, 0, 255), cf[:, :, 1])
        cf[:, :, 2] = np.where(is_grass, np.clip(cf[:, :, 2] * 0.72, 0, 255), cf[:, :, 2])
        tuft = (np.sin(xx_m * 0.16) * 5.0 + np.sin(xx_m * 0.45 + 1.2) * 2.5)
        top_fade = np.clip((yy_m - (44.0 + tuft)) / 42.0, 0.0, 1.0)
        cf[:, :, 3] = np.where(yy_m < 105.0, cf[:, :, 3] * top_fade, cf[:, :, 3])
        cropped = np.clip(cf, 0, 255).astype(np.uint8)

    sprite_path = os.path.join(out_dir, f"{nom}.png")
    Image.fromarray(cropped, "RGBA").save(sprite_path)

    anchor_x_full = color_full_px * 0.5
    anchor_y_full = float(ys.max()) - 2.0
    piv_x = (anchor_x_full - x0) / float(cw)
    piv_y = (y1 - anchor_y_full) / float(ch)
    print(f"[lisse] {nom} -> {cw}x{ch} ({nb_col} cols)", flush=True)
    return [round(piv_x, 4), round(piv_y, 4)]


def lisser_sprite_existant(path, nb_col=36):
    """Lisse un sprite deja detoure (ex. buisson_fleuri, massif_fleurs de Village128)."""
    if not os.path.exists(path):
        return
    im = Image.open(path).convert("RGBA")
    arr = np.asarray(im)
    mask = arr[:, :, 3] >= 120
    # Upscale 2x -> lisse -> downscale 1x pour douceur propre
    big_rgb = np.asarray(Image.fromarray(arr[:, :, :3]).resize((im.width * 2, im.height * 2), Image.Resampling.LANCZOS))
    big_mask = np.asarray(Image.fromarray(np.where(mask, 255, 0).astype(np.uint8)).resize((im.width * 2, im.height * 2), Image.Resampling.NEAREST)) > 128
    sm_big = lisser_cel_moonlighter_rgb(big_rgb, big_mask, force="doux")
    sm = Image.fromarray(sm_big).resize((im.width, im.height), Image.Resampling.LANCZOS)
    sm_q = sm.quantize(colors=nb_col, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
    out = np.zeros_like(arr)
    out[:, :, :3] = np.where(mask[..., None], np.asarray(sm_q), 0)
    out[:, :, 3] = np.where(mask, 255, 0)
    Image.fromarray(out, "RGBA").save(path)
    print(f"[lisse-128] {os.path.basename(path)} OK", flush=True)


def main():
    # 1. Generer les 3 sols lisses Moonlighter 512x512 seamless
    sol_dir = os.path.join(OUT_VILLAGE, "Sol")
    os.makedirs(sol_dir, exist_ok=True)
    generer_sol_herbe_moonlighter(os.path.join(sol_dir, "sol_herbe_512.png"))
    generer_sol_terre_moonlighter(os.path.join(sol_dir, "sol_terre_512.png"))
    generer_sol_dalles_moonlighter(os.path.join(sol_dir, "sol_dalles_512.png"))

    # 2. Lisser les 37 sprites du Village60 depuis les bruts 1024x1024 FLUX
    v_manifest_path = os.path.join(OUT_VILLAGE, "pivots_60deg.json")
    with open(v_manifest_path, encoding="utf-8") as f:
        v_manifest = json.load(f)
    for nom, spec in ASSETS_60.items():
        force = "doux" if spec["subdir"] == "PNJ" else "normal"
        piv = retraiter_sprite_lisse(nom, spec, RAW_VILLAGE, OUT_VILLAGE, force=force)
        if piv and nom in v_manifest:
            v_manifest[nom]["sprite_pivot"] = piv
    with open(v_manifest_path, "w", encoding="utf-8") as f:
        json.dump(v_manifest, f, indent=2, ensure_ascii=False)

    # 3. Lisser les 20 sprites Personnages52 (Hero + Ennemis + ForetPourpre)
    p_manifest_path = os.path.join(OUT_PERSOS, "pivots_persos52.json")
    with open(p_manifest_path, encoding="utf-8") as f:
        p_manifest = json.load(f)
    for nom, spec in SPRITES_52.items():
        force = "doux" if spec["subdir"] in ("Hero", "Ennemis") else "normal"
        piv = retraiter_sprite_lisse(nom, spec, RAW_PERSOS, OUT_PERSOS, force=force)
        if piv and nom in p_manifest:
            p_manifest[nom]["sprite_pivot"] = piv
    generer_miroirs_gauche(p_manifest)
    with open(p_manifest_path, "w", encoding="utf-8") as f:
        json.dump(p_manifest, f, indent=2, ensure_ascii=False)

    # Planche contact mise a jour
    items = [(k, os.path.join(OUT_PERSOS, v["sprite_rel"])) for k, v in p_manifest.items()]
    planche_contact(items, os.path.join(OUT_PERSOS, "planche_persos52.png"), cell=210, cols=5)

    # 4. Lisser les 2 petits sprites de flore Village128 utilises dans le Village
    for fl in ("buisson_fleuri.png", "massif_fleurs.png"):
        lisser_sprite_existant(os.path.join(ROOT, "Assets", "Art", "Village128", "Nature", fl), nb_col=36)

    print("=== PASSE MOONLIGHTER LISSE TERMINEE ===", flush=True)


if __name__ == "__main__":
    main()
