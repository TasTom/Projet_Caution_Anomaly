#!/usr/bin/env python3
"""
Générateur du kit de RELIEF 2.5D sur GRILLE CARRÉE 128x128 (PPU 128) — style Moonlighter.

Produits générés via FLUX 3 Image Klein (ComfyUI local) puis découpés/composés au pixel près
en tuiles carrées 128x128 raccordables (aucun losange, grille rectangulaire 128x128) :
  1. Falaise terre & roche moussue (terrasses naturelles en herbe, hauteur 1 ou 2 tuiles) :
     - falaise_centre.png, falaise_gauche.png, falaise_droite.png (paroi verticale 128x128 avec
       rebord d'herbe organique qui déborde en haut et ombre de contact au pied)
     - falaise_haut_g.png, falaise_haut_d.png (bordures latérales de crête d'herbe)
  2. Muret de soutènement en pierre taillée (pour la place centrale surélevée & terrasse du Sage) :
     - muret_centre.png, muret_gauche.png, muret_droite.png (paroi verticale en pierre chaude
       128x128 avec chaperon biseauté en haut, pilastres d'angle et ombre portée au pied)
     - muret_bord_g.png, muret_bord_d.png, muret_bord_haut.png (bordures basses de parapet)
  3. Escaliers 2.5D en pierre taillée (face sud, 128x128) :
     - escalier_centre.png, escalier_gauche.png, escalier_droite.png (4 marches en pierre chaude
       avec contremarches ombrées, garde-corps/joues latérales en pierre pour les bords G/D)
  4. Ponton/bordures & ombres portées directionnelles 2.5D (soleil haut-gauche -> ombre bas-droite).
"""
import argparse
import os
import sys
import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, HERE)
from comfy_client import ComfyClient  # noqa: E402
from generer_village_128 import (  # noqa: E402
    STYLE_BASE,
    detourage_chroma,
    generer_brut,
    rendre_seamless,
    styliser_pixel_art_rgb,
)

RAW_DIR = os.path.join(HERE, "bruts_village_128")
SOL_DIR = os.path.join(ROOT, "Assets", "Art", "Village128", "Sol")
RELIEF_DIR = os.path.join(ROOT, "Assets", "Art", "Village128", "Relief25D")

TEXTURES_RELIEF = {
    "tex_falaise_terre": {
        "seed": 6101,
        "prompt": (
            "Seamless tileable 2D pixel art RPG vertical earthen cliff and rocky embankment wall texture filling the entire 1024x1024 frame. "
            "Inspired by Moonlighter (2018) and Sea of Stars 2.5D top-down cliffs: rich warm chestnut-brown layered cliff rock and packed earth "
            "with chunky rounded warm grey-ochre boulders, crisp layered strata cracks and tiny green moss accents, "
            "straight front vertical cliff wall elevation (90-degree flat front view), uniform even lighting, zero vignette, zero borders. "
            + STYLE_BASE
        ),
    },
    "tex_muret_pierre": {
        "seed": 6102,
        "prompt": (
            "Seamless tileable 2D pixel art RPG medieval warm sandstone terrace retaining wall masonry texture filling the entire 1024x1024 frame. "
            "Inspired by Moonlighter (2018) Rynoka town plaza stonework: horizontal courses of chunky hand-cut warm cream, beige and golden-taupe stone blocks "
            "with clean dark warm-brown mortar seams, slight chamfered block highlights on top edges and sparse tiny moss specks, "
            "straight flat front elevation masonry wall, uniform even lighting, zero vignette, zero borders. "
            + STYLE_BASE
        ),
    },
    "tex_escalier_pierre": {
        "seed": 6103,
        "prompt": (
            "Top-down 2.5D oblique RPG wide stone staircase tile texture filling the entire 1024x1024 frame horizontally from left to right. "
            "Inspired by Moonlighter (2018) Rynoka plaza stairs: four clean horizontal broad medieval warm sandstone steps descending straight down toward the viewer, "
            "each step has a sunlit pale cream-beige stone tread on top and a clearly shaded warm brown-taupe vertical stone riser underneath, "
            "handcrafted crisp pixel art flagstones, strictly straight horizontal parallel steps edge-to-edge, NO handrails, NO walls, NO grass, NO perspective tilt. "
            + STYLE_BASE
        ),
    },
}


def _charger_sol_256(nom):
    p = os.path.join(SOL_DIR, f"{nom}_sheet256.png")
    return np.asarray(Image.open(p).convert("RGB"), dtype=np.float32)


def _charger_tex_256(nom):
    raw = Image.open(os.path.join(RAW_DIR, f"{nom}.png")).convert("RGB")
    seamless = rendre_seamless(raw)
    return np.asarray(styliser_pixel_art_rgb(seamless, (256, 256), n_colors=56), dtype=np.float32)


def _construire_kit_falaise(herbe_256, falaise_256):
    """
    Construit les tuiles 128x128 de falaise naturelle (herbe surélevée sur talus terre/roche) :
    - falaise_centre.png : face sud pleine largeur (128x128) avec lèvre d'herbe organique en haut (y=0..22)
      et ombre portée au pied (y=114..127)
    - falaise_gauche.png / falaise_droite.png : coins arrondis sud-ouest et sud-est (128x128)
    - falaise_bord_g.png / falaise_bord_d.png : bordure verticale latérale de crête d'herbe (128x128)
    """
    out = os.path.join(RELIEF_DIR, "Falaise")
    os.makedirs(out, exist_ok=True)
    yy, xx = np.mgrid[0:128, 0:128].astype(np.float32)

    # Profil ondulé organique de la lèvre d'herbe retombante (en clusters pixel-art de 4 px)
    rng = np.random.default_rng(6201)
    lip_1d = np.repeat(rng.uniform(14.0, 26.0, 32).astype(np.float32), 4)
    lip_y = lip_1d[xx.astype(np.int32)]

    # Base de falaise (face verticale 128x128)
    wall = falaise_256[:128, :128].copy()
    # Ombre sous la lèvre d'herbe + léger assombrissement AO vers le pied
    under_lip = np.clip((yy - lip_y) / 14.0, 0.0, 1.0)
    shade_top = 0.62 + 0.38 * under_lip
    shade_bot = 1.0 - 0.24 * np.clip((yy - 88.0) / 40.0, 0.0, 1.0)
    wall_shaded = wall * (shade_top * shade_bot)[..., None]

    # Lèvre d'herbe retombant par-dessus la falaise
    grass = herbe_256[:128, :128].copy()
    in_lip = yy <= lip_y
    lip_edge = in_lip & (yy >= lip_y - 3.0)
    lip_hi = in_lip & (yy <= 6.0)
    grass_col = np.where(lip_hi[..., None], np.clip(grass * 1.10, 0, 255), grass)
    grass_col = np.where(lip_edge[..., None], grass * 0.56, grass_col)

    centre_rgb = np.where(in_lip[..., None], grass_col, wall_shaded)
    # Fine ligne sombre de base au contact du sol inférieur (y=124..127)
    foot_line = yy >= 124.0
    centre_rgb = np.where(foot_line[..., None], centre_rgb * 0.55, centre_rgb)

    # 1. Centre plein (128x128)
    rgba_c = np.dstack([np.clip(centre_rgb, 0, 255).astype(np.uint8), np.full((128, 128), 255, dtype=np.uint8)])
    Image.fromarray(rgba_c, "RGBA").save(os.path.join(out, "falaise_centre.png"))

    # 2. Coins Sud-Ouest (gauche) et Sud-Est (droite) arrondis + éclairage latéral 2.5D
    for side in ("gauche", "droite"):
        rgb = centre_rgb.copy()
        alpha = np.full((128, 128), 255, dtype=np.uint8)
        # Arrondi sur le bord extérieur (marge 12 px qui rejoint le bord latéral de la terrasse)
        edge_x = xx if side == "gauche" else (127.0 - xx)
        # Légère pente vers l'intérieur au pied pour donner un vrai volume de colline
        inset = 10.0 + 8.0 * np.clip((yy - 24.0) / 104.0, 0.0, 1.0)
        # Bruit pixel-art 4px sur le profil latéral
        prof = np.repeat(rng.uniform(-3.0, 3.0, 32).astype(np.float32), 4)[yy.astype(np.int32)]
        outside = edge_x < (inset + prof)
        rim = (~outside) & (edge_x < (inset + prof + 4.0))
        # Éclairage : côté gauche sunlit, côté droit ombré violet-bleu
        if side == "gauche":
            side_shade = np.where(edge_x < inset + 26.0, 1.06, 1.0)
            rgb = np.clip(rgb * side_shade[..., None], 0, 255)
        else:
            side_shade = np.where(edge_x < inset + 28.0, 0.78, 1.0)
            rgb[:, :, 0] *= side_shade
            rgb[:, :, 1] *= side_shade * 0.97 + 0.03
            rgb[:, :, 2] *= np.where(edge_x < inset + 28.0, 0.90, 1.0)
        rgb = np.where(rim[..., None], rgb * 0.52, rgb)
        alpha = np.where(outside, 0, 255).astype(np.uint8)
        Image.fromarray(np.dstack([np.clip(rgb, 0, 255).astype(np.uint8), alpha]), "RGBA").save(
            os.path.join(out, f"falaise_{side}.png")
        )

    # 3. Bordures latérales sculptées (vrai talus rocheux/terre 2.5D visible sur les flancs ouest/est)
    for side in ("gauche", "droite"):
        edge_x = xx if side == "gauche" else (127.0 - xx)
        prof = np.repeat(rng.uniform(-4.0, 4.0, 32).astype(np.float32), 4)[yy.astype(np.int32)]
        inset = 12.0 + prof
        vis = edge_x >= inset
        rim_outer = vis & (edge_x < inset + 4.0)
        cliff_strip = vis & (edge_x >= inset + 4.0) & (edge_x < inset + 34.0)
        grass_lip = vis & (edge_x >= inset + 32.0) & (edge_x < inset + 38.0)
        rgb = grass.copy()
        if side == "gauche":
            c_col = falaise_256[:128, :128] * 1.02
            rgb = np.where(cliff_strip[..., None], c_col, rgb)
        else:
            c_dark = falaise_256[:128, :128] * np.array([0.66, 0.63, 0.76])[None, None, :]
            rgb = np.where(cliff_strip[..., None], c_dark, rgb)
        rgb = np.where(grass_lip[..., None], grass * 0.62, rgb)
        rgb = np.where(rim_outer[..., None], rgb * 0.48, rgb)
        alpha = np.where(vis, 255, 0).astype(np.uint8)
        Image.fromarray(np.dstack([np.clip(rgb, 0, 255).astype(np.uint8), alpha]), "RGBA").save(
            os.path.join(out, f"falaise_flanc_{side}.png")
        )

    print(f"[relief] Kit Falaise 2.5D généré dans {out}")


def _construire_kit_muret_pierre(pave_256, muret_256):
    """
    Construit les tuiles 128x128 du muret de soutènement en pierre taillée (pour la place centrale
    et la terrasse du Sage façon Rynoka) :
    - muret_centre.png : chaperon de pierre clair en haut (y=0..22) + assises de pierre taillée + ombre pied
    - muret_gauche.png / muret_droite.png : pilastres d'angle en pierre sculptée aux extrémités G/D
    - parapet_gauche.png / parapet_droite.png : bordures basses en pierre taillée sur les flancs O/E
    """
    out = os.path.join(RELIEF_DIR, "MuretPierre")
    os.makedirs(out, exist_ok=True)
    yy, xx = np.mgrid[0:128, 0:128].astype(np.float32)

    wall = muret_256[:128, :128].copy()
    coping = pave_256[:128, :128].copy()

    # Chaperon supérieur (dalles de couronnement claires y=0..22)
    cap_h = 22.0
    in_cap = yy < cap_h
    cap_hi = yy < 5.0
    cap_lip = (yy >= cap_h - 4.0) & (yy < cap_h)
    cap_rgb = np.where(cap_hi[..., None], np.clip(coping * 1.12, 0, 255), coping * 1.04)
    cap_rgb = np.where(cap_lip[..., None], coping * 0.62, cap_rgb)

    # Paroi verticale sous le chaperon avec ombre portée directe sous la corniche + AO en bas
    under_cap = np.clip((yy - cap_h) / 14.0, 0.0, 1.0)
    wall_shade = (0.58 + 0.36 * under_cap) * (1.0 - 0.18 * np.clip((yy - 92.0) / 36.0, 0.0, 1.0))
    # Teinte légèrement plus froide sur la paroi verticale (contraste surface horizontale vs verticale !)
    wall_col = wall * (wall_shade[..., None] * np.array([0.88, 0.85, 0.92])[None, None, :])
    wall_col = np.where((yy >= 123.0)[..., None], wall_col * 0.52, wall_col)

    centre_rgb = np.where(in_cap[..., None], cap_rgb, wall_col)
    Image.fromarray(
        np.dstack([np.clip(centre_rgb, 0, 255).astype(np.uint8), np.full((128, 128), 255, dtype=np.uint8)]),
        "RGBA",
    ).save(os.path.join(out, "muret_centre.png"))

    # Pilastres d'angle gauche / droite
    for side in ("gauche", "droite"):
        rgb = centre_rgb.copy()
        edge_x = xx if side == "gauche" else (127.0 - xx)
        outside = edge_x < 6.0
        pillar = (edge_x >= 6.0) & (edge_x < 34.0)
        pillar_rim = (edge_x >= 6.0) & (edge_x < 10.0)
        pillar_in_rim = (edge_x >= 32.0) & (edge_x < 35.0)
        # Bloc pilastre légèrement plus clair et massif
        p_col = np.where(in_cap[..., None], np.clip(cap_rgb * 1.08, 0, 255), np.clip(wall_col * (1.12 if side == "gauche" else 0.86), 0, 255))
        rgb = np.where(pillar[..., None], p_col, rgb)
        rgb = np.where((pillar_rim | pillar_in_rim)[..., None], rgb * 0.55, rgb)
        alpha = np.where(outside, 0, 255).astype(np.uint8)
        Image.fromarray(np.dstack([np.clip(rgb, 0, 255).astype(np.uint8), alpha]), "RGBA").save(
            os.path.join(out, f"muret_{side}.png")
        )

    # Bordures latérales (flanc ouest et flanc est de la place pavée)
    for side in ("gauche", "droite"):
        edge_x = xx if side == "gauche" else (127.0 - xx)
        vis = edge_x >= 6.0
        rim = (edge_x >= 6.0) & (edge_x < 10.0)
        curb = (edge_x >= 10.0) & (edge_x < 26.0)
        curb_in = (edge_x >= 26.0) & (edge_x < 29.0)
        rgb = pave_256[:128, :128].copy()
        curb_col = np.clip(coping * (1.10 if side == "gauche" else 0.84), 0, 255)
        rgb = np.where(curb[..., None], curb_col, rgb)
        rgb = np.where((rim | curb_in)[..., None], rgb * 0.56, rgb)
        alpha = np.where(vis, 255, 0).astype(np.uint8)
        Image.fromarray(np.dstack([np.clip(rgb, 0, 255).astype(np.uint8), alpha]), "RGBA").save(
            os.path.join(out, f"muret_flanc_{side}.png")
        )

    print(f"[relief] Kit Muret Pierre 2.5D généré dans {out}")


def _construire_kit_escalier(pave_256, muret_256, escalier_raw_path):
    """
    Construit 3 tuiles d'escalier 2.5D en pierre taillée (128x128 px) :
    - escalier_centre.png : 4 marches larges et nettes de pierre chaude (giron clair + contremarche ombrée)
    - escalier_gauche.png / escalier_droite.png : marches avec parapet/limon en pierre sur le bord extérieur
    """
    out = os.path.join(RELIEF_DIR, "Escalier")
    os.makedirs(out, exist_ok=True)
    yy, xx = np.mgrid[0:128, 0:128].astype(np.float32)

    # On utilise l'image FLUX 3 Klein d'escalier si propre, renforcée par un contraste net de 4 marches
    esc_img = Image.open(escalier_raw_path).convert("RGB")
    w, h = esc_img.size
    crop = esc_img.crop((int(w * 0.05), int(h * 0.05), int(w * 0.95), int(h * 0.95)))
    esc_128 = np.asarray(styliser_pixel_art_rgb(crop, (128, 128), n_colors=56), dtype=np.float32)

    # Synthèse hybride garantie 100% alignée : 4 marches exactes (32 px chacune : 22 px giron + 10 px contremarche)
    # mêlant la texture FLUX 3 Klein des dalles et celle de l'escalier !
    centre = np.zeros((128, 128, 3), dtype=np.float32)
    for step in range(4):
        y0 = step * 32
        y_riser = y0 + 21
        y1 = y0 + 32
        # Giron (dessus de la marche) : pierre chaude de la place mélangée à l'escalier FLUX
        tread_src = pave_256[(step * 48) % 128 : (step * 48) % 128 + 21, :128]
        tread_esc = esc_128[y0:y_riser, :]
        tread = tread_src * 0.65 + tread_esc * 0.35
        tread = np.clip(tread * (1.10 - step * 0.03), 0, 255)
        # Biseau lumineux sur le nez de marche (2 px avant la contremarche)
        tread[-3:-1, :] = np.clip(tread[-3:-1, :] * 1.12, 0, 255)
        tread[-1:, :] = tread[-1:, :] * 0.65
        centre[y0:y_riser, :] = tread

        # Contremarche (face verticale ombrée sous le nez)
        riser_src = muret_256[(step * 37) % 128 : (step * 37) % 128 + 11, :128]
        riser = riser_src * np.array([0.62, 0.59, 0.70])[None, None, :]
        riser[-2:, :] *= 0.68  # creux d'ombre au pied de la marche
        centre[y_riser:y1, :] = riser

    Image.fromarray(
        np.dstack([np.clip(centre, 0, 255).astype(np.uint8), np.full((128, 128), 255, dtype=np.uint8)]),
        "RGBA",
    ).save(os.path.join(out, "escalier_centre.png"))

    # Bords gauche / droite avec limon (joue latérale) en pierre taillée de 18 px
    for side in ("gauche", "droite"):
        rgb = centre.copy()
        edge_x = xx if side == "gauche" else (127.0 - xx)
        curb = edge_x < 20.0
        curb_rim = (edge_x < 3.0) | ((edge_x >= 18.0) & (edge_x < 21.0))
        curb_tex = pave_256[:128, :128] * (1.06 if side == "gauche" else 0.84)
        # Dégradé léger vers le bas pour suivre la descente des marches
        curb_tex = curb_tex * (1.05 - 0.14 * (yy / 128.0))[..., None]
        rgb = np.where(curb[..., None], curb_tex, rgb)
        rgb = np.where(curb_rim[..., None], rgb * 0.52, rgb)
        Image.fromarray(
            np.dstack([np.clip(rgb, 0, 255).astype(np.uint8), np.full((128, 128), 255, dtype=np.uint8)]),
            "RGBA",
        ).save(os.path.join(out, f"escalier_{side}.png"))

    print(f"[relief] Kit Escalier 2.5D généré dans {out}")


def _construire_ombre_bande_25d():
    """Crée une tuile 128x128 d'ombre portée douce au pied des falaises/murets (dégradé vers le sud)."""
    os.makedirs(RELIEF_DIR, exist_ok=True)
    yy, _ = np.mgrid[0:128, 0:128].astype(np.float32)
    # Ombre concentrée sur les 42 pixels supérieurs (juste au pied sud du mur), fondue doucement vers le bas
    a = np.clip(1.0 - yy / 48.0, 0.0, 1.0) ** 1.6 * 0.42
    rgba = np.zeros((128, 128, 4), dtype=np.uint8)
    rgba[:, :, 0] = 36
    rgba[:, :, 1] = 26
    rgba[:, :, 2] = 62
    rgba[:, :, 3] = np.clip(a * 255.0, 0, 255).astype(np.uint8)
    Image.fromarray(rgba, "RGBA").save(os.path.join(RELIEF_DIR, "ombre_pied_mur.png"))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--forcer", action="store_true")
    ap.add_argument("--retraiter", action="store_true")
    args = ap.parse_args()
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")

    client = None if args.retraiter else ComfyClient()
    for nom, spec in TEXTURES_RELIEF.items():
        if not args.retraiter:
            generer_brut(client, nom, spec["prompt"], spec["seed"], forcer=args.forcer)

    herbe = _charger_sol_256("sol_herbe")
    pave = _charger_sol_256("sol_pave")
    falaise = _charger_tex_256("tex_falaise_terre")
    muret = _charger_tex_256("tex_muret_pierre")

    _construire_kit_falaise(herbe, falaise)
    _construire_kit_muret_pierre(pave, muret)
    _construire_kit_escalier(pave, muret, os.path.join(RAW_DIR, "tex_escalier_pierre.png"))
    _construire_ombre_bande_25d()
    print("[relief] Kit complet 2.5D carré 128x128 prêt !")


if __name__ == "__main__":
    main()
