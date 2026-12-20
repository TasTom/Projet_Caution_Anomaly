"""Genere les 4 sprites 52 degres manquants des PNJ du Tuto (Vieille, Mineur, Femme,
Silhouette encapuchonnee) et la Plaque officielle du Consignat (LORE.md §6), avec leurs
ombres portees correspondantes et les entrees de pivots_60deg.json.

    python Tools/pnj_et_plaque_52.py
"""
import json
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

RACINE = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
V60 = os.path.join(RACINE, "Assets", "Art", "Village60")
PNJ_DIR = os.path.join(V60, "PNJ")
PROPS_DIR = os.path.join(V60, "Props")
OMBRES_DIR = os.path.join(V60, "Ombres")
MANIFEST_PATH = os.path.join(V60, "pivots_60deg.json")


def rgb_to_hsv(arr_rgb):
    r, g, b = arr_rgb[..., 0], arr_rgb[..., 1], arr_rgb[..., 2]
    mx = np.maximum(np.maximum(r, g), b)
    mn = np.minimum(np.minimum(r, g), b)
    df = mx - mn
    h = np.zeros_like(mx)
    mask = df > 1e-5
    rm = mask & (mx == r)
    gm = mask & (mx == g)
    bm = mask & (mx == b)
    h[rm] = (60.0 * ((g[rm] - b[rm]) / df[rm]) + 360.0) % 360.0
    h[gm] = (60.0 * ((b[gm] - r[gm]) / df[gm]) + 120.0) % 360.0
    h[bm] = (60.0 * ((r[bm] - g[bm]) / df[bm]) + 240.0) % 360.0
    s = np.where(mx > 1e-5, df / np.maximum(mx, 1e-5), 0.0)
    return h, s, mx


def teinter_par_luminance(lum, c_sombre, c_moyen, c_clair):
    t = np.clip(lum, 0.0, 1.0)[..., None]
    s = np.array(c_sombre, dtype=np.float32)
    m = np.array(c_moyen, dtype=np.float32)
    c = np.array(c_clair, dtype=np.float32)
    bas = s + (m - s) * np.clip(t / 0.52, 0.0, 1.0)
    haut = m + (c - m) * np.clip((t - 0.52) / 0.48, 0.0, 1.0)
    return np.where(t < 0.52, bas, haut)


def creer_ombre(img_rgba):
    w, h = img_rgba.size
    alpha = np.array(img_rgba)[..., 3]
    sh_h = max(32, int(round(h * 0.68)))
    shear_px = int(round(h * 0.52))
    out_w = w + shear_px + 20
    out_h = sh_h + 24

    mask_img = Image.fromarray(alpha, mode="L").resize((w, sh_h), Image.BILINEAR)
    m_arr = np.array(mask_img)
    c_arr = np.zeros((out_h, out_w), dtype=np.uint8)
    for y in range(sh_h):
        t = 1.0 - (y / max(1.0, sh_h - 1.0))
        dx = int(round(10 + t * shear_px))
        dy = int(round(12 + y * 0.72 + t * 14))
        if 0 <= dy < out_h:
            x1 = min(out_w, dx + w)
            if x1 > dx:
                c_arr[dy, dx:x1] = np.maximum(c_arr[dy, dx:x1], m_arr[y, : x1 - dx])

    canvas = Image.fromarray(c_arr, mode="L").filter(ImageFilter.GaussianBlur(radius=2.8))
    c_arr = np.array(canvas, dtype=np.float32) * 0.58
    rgba = np.zeros((out_h, out_w, 4), dtype=np.uint8)
    rgba[..., 0] = 36
    rgba[..., 1] = 26
    rgba[..., 2] = 52
    rgba[..., 3] = np.clip(c_arr, 0, 255).astype(np.uint8)

    piv_x = round((10.0 + w * 0.5) / out_w, 4)
    piv_y = round(1.0 - ((12.0 + sh_h * 0.72) / out_h), 4)
    return Image.fromarray(rgba, mode="RGBA"), [piv_x, piv_y]


def tracer_trait_pixel(draw, p0, p1, epaisseur, couleur, contour=(34, 22, 34, 255)):
    draw.line([p0, p1], fill=contour, width=epaisseur + 4)
    draw.line([p0, p1], fill=couleur, width=epaisseur)


def generer_capuche():
    """La Silhouette encapuchonnee : cape indigo nuit unifiee, visage dans l'ombre, sacoche cuir."""
    src = Image.open(os.path.join(PNJ_DIR, "pnj_herboriste.png")).convert("RGBA")
    arr = np.array(src, dtype=np.float32)
    rgb = arr[..., :3] / 255.0
    a = arr[..., 3]
    h, s, v = rgb_to_hsv(rgb)
    lum = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
    H, W = a.shape
    yy, xx = np.mgrid[0:H, 0:W]

    out = arr.copy()
    opaque = a > 128
    est_contour = opaque & (v < 0.22)

    # Tout ce qui est vert/olive (cape + ombres de cape) -> indigo nuit profond
    cape = opaque & (h >= 36) & (h <= 175) & (~est_contour)
    out[cape, :3] = teinter_par_luminance(lum * 0.86, (22, 20, 40), (44, 42, 72), (82, 78, 118))[cape]

    # Robe violette -> ourlet sombre ardoise-nuit
    robe = opaque & (h >= 210) & (h <= 330) & (~est_contour)
    out[robe, :3] = teinter_par_luminance(lum * 0.78, (18, 16, 32), (34, 30, 54), (60, 54, 88))[robe]

    # Main droite -> gant sombre
    main = opaque & (yy >= H * 0.54) & (xx > W * 0.60) & (h < 50) & (~est_contour)
    out[main, :3] = teinter_par_luminance(lum * 0.72, (28, 24, 38), (52, 46, 66), (78, 70, 92))[main]

    # Visage a l'interieur de la capuche -> ombre veloutee (zero yeux lumineux, LORE.md)
    visage = opaque & (((xx - W * 0.44) / (W * 0.27)) ** 2 + ((yy - H * 0.34) / (H * 0.165)) ** 2 < 1.0)
    peau_haut = opaque & (h < 42) & (yy < H * 0.48) & (xx > W * 0.15) & (xx < W * 0.76)
    zone_vis = (visage | peau_haut) & (~est_contour)
    out[zone_vis, :3] = teinter_par_luminance(lum * 0.28, (12, 10, 22), (20, 16, 34), (32, 26, 50))[zone_vis]

    out[est_contour, :3] = np.array([18, 14, 26], dtype=np.float32)
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA")


def generer_vieille():
    """La Vieille : chale prune-gris unifie, meches argentees, robe brun-ocre chaude, fuseau fin."""
    src = Image.open(os.path.join(PNJ_DIR, "pnj_herboriste.png")).convert("RGBA")
    arr = np.array(src, dtype=np.float32)
    rgb = arr[..., :3] / 255.0
    a = arr[..., 3]
    h, s, v = rgb_to_hsv(rgb)
    lum = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
    H, W = a.shape
    yy, xx = np.mgrid[0:H, 0:W]

    out = arr.copy()
    opaque = a > 128
    est_contour = opaque & (v < 0.22)

    # Visage et mains proteges (peau chaude)
    zone_visage = (yy >= H * 0.22) & (yy <= H * 0.49) & (xx >= W * 0.20) & (xx <= W * 0.72)
    zone_main = (yy >= H * 0.56) & (yy <= H * 0.80) & (xx >= W * 0.65)
    est_peau = opaque & (zone_visage | zone_main) & (h >= 8) & (h <= 42) & (v > 0.52)

    # Toute la capuche/chale verte (G > R) -> chale prune-taupe doux unifie sans jamais toucher la peau
    chale = opaque & (rgb[..., 1] > rgb[..., 0] * 0.96) & (h >= 50) & (h <= 175) & (~est_peau) & (~est_contour)
    out[chale, :3] = teinter_par_luminance(lum, (68, 50, 74), (118, 92, 126), (174, 148, 178))[chale]

    # Cheveux bruns dans la capuche -> meches argentees douces (hors yeux et peau)
    cheveux = opaque & (yy >= H * 0.16) & (yy <= H * 0.34) & (xx >= W * 0.22) & (xx <= W * 0.72) & (h < 35) & (v <= 0.55) & (~est_contour)
    out[cheveux, :3] = teinter_par_luminance(lum * 1.35, (128, 124, 138), (192, 188, 200), (238, 236, 244))[cheveux]

    # Robe violette -> laine brun-ocre chaude
    robe = opaque & (h >= 210) & (h <= 330) & (yy >= H * 0.48) & (~est_peau) & (~est_contour)
    out[robe, :3] = teinter_par_luminance(lum, (78, 52, 38), (132, 94, 66), (178, 138, 100))[robe]

    img = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA")
    # Petit fuseau fin dans la main gauche (cote droit de la besace)
    d = ImageDraw.Draw(img)
    tracer_trait_pixel(d, (12, 108), (22, 82), 2, (164, 114, 66, 255))
    d.ellipse([12, 90, 22, 100], fill=(234, 226, 210, 255), outline=(56, 38, 46, 255), width=2)
    return img


def generer_mineur():
    """Le Mineur : chapeau et tablier ardoise poussiereux, pioche sur l'epaule, petit eclat violet."""
    src = Image.open(os.path.join(PNJ_DIR, "pnj_forgeron.png")).convert("RGBA")
    w0, h0 = src.size
    canvas = Image.new("RGBA", (w0 + 24, h0 + 8), (0, 0, 0, 0))
    canvas.paste(src, (4, 8))
    arr = np.array(canvas, dtype=np.float32)
    rgb = arr[..., :3] / 255.0
    a = arr[..., 3]
    h, s, v = rgb_to_hsv(rgb)
    lum = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
    H, W = a.shape
    yy, xx = np.mgrid[0:H, 0:W]

    out = arr.copy()
    opaque = a > 128
    est_contour = opaque & (v < 0.20)

    # Tout le chapeau (jusqu'a 0.56*H pour inclure le rebord inferieur) -> feutre gris-ardoise
    chapeau = opaque & (yy < H * 0.57) & (~est_contour)
    out[chapeau, :3] = teinter_par_luminance(lum, (52, 50, 64), (96, 92, 110), (144, 140, 158))[chapeau]

    # Mains protegees (petites zones a gauche et droite vers y 0.72..0.85)
    mains = opaque & (yy >= H * 0.70) & (yy <= H * 0.85) & ((xx < W * 0.24) | (xx > W * 0.64))
    visage = opaque & (yy >= H * 0.56) & (yy <= H * 0.68) & (xx > W * 0.30) & (xx < W * 0.62)

    # Tunique / tablier / bottes -> gris-charbon poussiereux unifie (hors mains et visage)
    corps = opaque & (yy >= H * 0.57) & (~mains) & (~visage) & (~est_contour)
    out[corps, :3] = teinter_par_luminance(lum, (44, 42, 52), (86, 82, 92), (138, 132, 136))[corps]

    img = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA")
    d = ImageDraw.Draw(img)

    # Pioche sur l'epaule droite
    tracer_trait_pixel(d, (80, 114), (108, 36), 4, (148, 96, 54, 255))
    d.polygon([(89, 30), (110, 26), (122, 46), (114, 52), (104, 38), (92, 38)],
              fill=(136, 146, 166, 255), outline=(32, 24, 38, 255))
    d.line([(92, 31), (109, 29), (118, 45)], fill=(198, 208, 226, 255), width=2)

    # Discret eclat de pierre violette glisse a la ceinture (cote gauche)
    d.polygon([(38, 108), (43, 99), (48, 108), (43, 115)],
              fill=(174, 84, 232, 255), outline=(44, 20, 66, 255))
    d.polygon([(40, 107), (43, 101), (45, 107)], fill=(232, 186, 255, 255))
    return img


def generer_femme():
    """La Femme pres du puits : robe bleu-ardoise calme, expression sereine, petit seau en bois."""
    src = Image.open(os.path.join(PNJ_DIR, "pnj_marchande.png")).convert("RGBA")
    w0, h0 = src.size
    canvas = Image.new("RGBA", (w0 + 22, h0), (0, 0, 0, 0))
    canvas.paste(src, (2, 0))
    arr = np.array(canvas, dtype=np.float32)
    rgb = arr[..., :3] / 255.0
    a = arr[..., 3]
    h, s, v = rgb_to_hsv(rgb)
    lum = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
    H, W = a.shape
    yy, xx = np.mgrid[0:H, 0:W]

    out = arr.copy()
    opaque = a > 128
    est_contour = opaque & (v < 0.20)

    # Tablier bordeaux -> bleu-ardoise doux (inclut les bretelles bordeaux pres du col)
    bordeaux = opaque & (yy > H * 0.50) & ((h > 310) | (h < 16)) & (s > 0.26) & (~est_contour)
    out[bordeaux, :3] = teinter_par_luminance(lum * 1.15, (46, 64, 90), (80, 106, 136), (124, 152, 182))[bordeaux]

    # Cheveux chataigne sombre homogene (uniquement les pixels brun fonce, jamais les manches creme)
    cheveux = opaque & (yy < H * 0.54) & (h >= 6) & (h <= 34) & (v < 0.62) & (s > 0.25) & (~est_contour)
    out[cheveux, :3] = teinter_par_luminance(lum * 0.82, (36, 26, 36), (68, 50, 56), (104, 78, 74))[cheveux]

    # Remplace uniquement la bouche souriante par la teinte exacte de peau voisine + petit trait calme
    peau_ref = arr[54, 42, :3]
    bouche = opaque & (yy >= 55) & (yy <= 66) & (xx >= 34) & (xx <= 52)
    out[bouche, :3] = peau_ref

    img = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA")
    d = ImageDraw.Draw(img)
    d.line([(39, 60), (47, 60)], fill=(138, 84, 68, 255), width=2)

    # Petit seau en bois cerclee de fer a cote de sa main droite
    bx0, by0, bx1, by1 = 76, 94, 98, 124
    d.polygon([(bx0 + 2, by0), (bx1 - 2, by0), (bx1 - 4, by1), (bx0 + 4, by1)],
              fill=(146, 98, 58, 255), outline=(42, 26, 32, 255))
    d.ellipse([bx0 + 2, by0 - 3, bx1 - 2, by0 + 5], fill=(96, 152, 188, 255), outline=(42, 26, 32, 255), width=2)
    d.line([(bx0 + 3, by0 + 11), (bx1 - 3, by0 + 11)], fill=(78, 84, 98, 255), width=3)
    d.line([(bx0 + 4, by1 - 6), (bx1 - 4, by1 - 6)], fill=(78, 84, 98, 255), width=3)
    d.arc([bx0 + 3, by0 - 12, bx1 - 3, by0 + 6], start=180, end=360, fill=(68, 72, 86, 255), width=2)
    return img


def generer_plaque_consignat():
    """Plaque administrative du Consignat (LORE.md §6) : stele de pierre taillee + plaque bronze."""
    W, H = 44, 54
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    OUTLINE = (32, 22, 38, 255)
    PIERRE_CLAIR = (176, 170, 166, 255)
    PIERRE_MOYEN = (132, 124, 128, 255)
    PIERRE_SOMBRE = (84, 76, 90, 255)
    BRONZE_CLAIR = (206, 166, 92, 255)
    BRONZE_MOYEN = (158, 118, 62, 255)
    BRONZE_SOMBRE = (98, 68, 40, 255)
    GRAVURE = (58, 40, 28, 255)
    MOUSSE = (96, 134, 62, 255)
    MOUSSE_CLAIR = (136, 170, 74, 255)

    # Socle en pierre taillee
    d.rectangle([7, 40, 36, 51], fill=PIERRE_MOYEN, outline=OUTLINE)
    d.rectangle([8, 41, 35, 44], fill=PIERRE_CLAIR)
    d.rectangle([28, 45, 35, 50], fill=PIERRE_SOMBRE)

    # Fut / corps de stele (contour complet sur les 4 cotes)
    d.rectangle([10, 10, 33, 42], fill=PIERRE_MOYEN, outline=OUTLINE)
    d.polygon([(11, 11), (32, 11), (30, 14), (13, 14)], fill=PIERRE_CLAIR)
    d.line([(11, 11), (11, 41)], fill=PIERRE_CLAIR)
    d.rectangle([29, 14, 32, 41], fill=PIERRE_SOMBRE)

    # Plaque de bronze boulonnee au centre
    d.rectangle([13, 16, 30, 35], fill=BRONZE_MOYEN, outline=OUTLINE)
    d.line([(14, 17), (29, 17)], fill=BRONZE_CLAIR)
    d.line([(14, 17), (14, 34)], fill=BRONZE_CLAIR)
    d.line([(29, 18), (29, 34)], fill=BRONZE_SOMBRE)
    d.line([(14, 34), (29, 34)], fill=BRONZE_SOMBRE)

    for rx, ry in [(15, 18), (28, 18), (15, 33), (28, 33)]:
        img.putpixel((rx, ry), GRAVURE)

    # Sceau circulaire du Consignat
    d.ellipse([19, 19, 24, 24], fill=BRONZE_CLAIR, outline=GRAVURE)
    img.putpixel((21, 21), GRAVURE)
    img.putpixel((22, 22), GRAVURE)

    for ly, lx0, lx1 in [(27, 16, 27), (29, 16, 26), (31, 17, 25)]:
        d.line([(lx0, ly), (lx1, ly)], fill=GRAVURE)

    for mx, my, col in [(8, 48, MOUSSE), (9, 47, MOUSSE_CLAIR), (10, 49, MOUSSE),
                        (33, 49, MOUSSE), (34, 48, MOUSSE_CLAIR), (12, 41, MOUSSE)]:
        img.putpixel((mx, my), col)

    return img.resize((W * 2, H * 2), Image.NEAREST)


def enregistrer(manifest, cle, rel_dir, img, piv_y=0.05):
    sp_rel = f"{rel_dir}/{cle}.png"
    sh_rel = f"Ombres/{cle}_shadow.png"
    sp_path = os.path.join(V60, sp_rel.replace("/", os.sep))
    sh_path = os.path.join(V60, sh_rel.replace("/", os.sep))

    os.makedirs(os.path.dirname(sp_path), exist_ok=True)
    os.makedirs(os.path.dirname(sh_path), exist_ok=True)
    img.save(sp_path)

    ombre, sh_piv = creer_ombre(img)
    ombre.save(sh_path)

    manifest[cle] = {
        "sprite_rel": sp_rel,
        "sprite_pivot": [0.5, piv_y],
        "shadow_rel": sh_rel,
        "shadow_pivot": sh_piv,
    }
    print(f"OK {cle:18s} : sprite {img.size}, ombre {ombre.size}, sh_piv={sh_piv}")


def main():
    with open(MANIFEST_PATH, "r", encoding="utf-8") as f:
        manifest = json.load(f)

    enregistrer(manifest, "pnj_vieille", "PNJ", generer_vieille(), piv_y=0.05)
    enregistrer(manifest, "pnj_mineur", "PNJ", generer_mineur(), piv_y=0.05)
    enregistrer(manifest, "pnj_femme", "PNJ", generer_femme(), piv_y=0.05)
    enregistrer(manifest, "pnj_capuche", "PNJ", generer_capuche(), piv_y=0.05)
    enregistrer(manifest, "plaque_consignat", "Props", generer_plaque_consignat(), piv_y=0.04)

    with open(MANIFEST_PATH, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
        f.write("\n")
    print("Manifest mis a jour :", MANIFEST_PATH)


if __name__ == "__main__":
    main()
