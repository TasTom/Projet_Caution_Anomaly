"""Genere les sprites pixel-art 52 degres dedies a la Strate 3 : Mirevaux (LORE.md §4, §8, §10.1, §12D) :
- facade_plate_mirevaux_52.png (+ ombre) : facade plate de maison effacee sans interieur, porte ouverte sur le vide violet
- trou_silhouette_52.png (+ ombre)       : Trou-en-forme-de-gens (creux humain decoupe sur trame de Vaudreuse)
- stele_greffe_52.png (+ ombre)          : borne d'archive du Consignat de Mirevaux
- sceau_place_vide_52.png                : grand cercle geometrique du boss « La Place Vide » (256x256)
"""
from __future__ import annotations

import math
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
OUT_DIR = ROOT / "Assets/Art/Personnages52/Mirevaux"


def _pixelize(img: Image.Image, block: int = 2) -> Image.Image:
    """Resserre l'image sur une grille pixel-art franche."""
    w, h = img.size
    small = img.resize((w // block, h // block), Image.Resampling.NEAREST)
    return small.resize((w, h), Image.Resampling.NEAREST)


def _generer_ombre(src: Image.Image, dec_x: int = 26, dec_y: int = 12) -> Image.Image:
    """Cree une ombre projetee plate vers le bas-droite, compatible OmbreNette.shader."""
    w, h = src.size
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    sp = src.load()
    dp = out.load()
    pied_y = h - 8
    for y in range(h):
        for x in range(w):
            if sp[x, y][3] < 40:
                continue
            dist_pied = max(0, pied_y - y)
            sx = int(x + dist_pied * (dec_x / max(1, h)) * 1.15)
            sy = int(pied_y - dist_pied * 0.34 + dec_y * 0.25)
            if 0 <= sx < w and 0 <= sy < h:
                dp[sx, sy] = (20, 14, 34, 150)
    return out


def generer_facade_plate() -> Image.Image:
    """Facade plate sans profondeur (decoupe de theatre) avec vide violet de Vaudreuse."""
    w, h = 128, 128  # dessinee en 128x128 puis doublee en 256x256 pour gros pixels nets
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    contour = (28, 22, 38, 255)
    platre_clair = (204, 198, 210, 255)
    platre_mid = (172, 166, 182, 255)
    platre_ombre = (132, 126, 146, 255)
    bois_pale = (102, 92, 108, 255)
    bois_sombre = (64, 56, 72, 255)
    toit_clair = (114, 106, 134, 255)
    toit_sombre = (76, 70, 96, 255)
    vide_fond = (26, 16, 46, 255)
    vide_grille = (98, 60, 162, 255)
    vide_lueur = (164, 114, 232, 255)

    # 1. Pignon + corps de facade (aucun mur lateral -> effet « decors plat »)
    # Corps principal : x 14..113, y 48..122
    d.rectangle([14, 48, 113, 122], fill=platre_mid, outline=contour)
    # Variation de platre delave / fissures verticales
    d.rectangle([16, 50, 111, 64], fill=platre_clair)
    d.rectangle([16, 108, 111, 120], fill=platre_ombre)
    for px in range(22, 106, 14):
        d.line([(px, 52), (px, 118)], fill=platre_ombre)

    # Pignon triangulaire (y 14..48)
    pignon = [(10, 50), (64, 14), (118, 50)]
    d.polygon(pignon, fill=platre_clair, outline=contour)
    # Bordure de toit fine (tranche d'ardoise pale sans profondeur arriere)
    for k in range(6):
        c = toit_clair if k < 3 else toit_sombre
        d.line([(8, 50 - k), (64, 12 - k), (120, 50 - k)], fill=c, width=2)
    d.line([(8, 44), (64, 6), (120, 44)], fill=contour, width=1)
    d.line([(8, 51), (64, 14), (120, 51)], fill=contour, width=1)

    # Colombages delaves (horizontaux et verticaux)
    d.rectangle([15, 48, 112, 52], fill=bois_pale, outline=bois_sombre)
    d.rectangle([15, 78, 112, 81], fill=bois_pale, outline=bois_sombre)
    for bx in (15, 44, 80, 109):
        d.rectangle([bx, 50, bx + 3, 121], fill=bois_pale, outline=bois_sombre)

    # 2. Porte centrale ouverte sur le vide geometrique de Vaudreuse
    d.rectangle([50, 82, 77, 122], fill=vide_fond, outline=contour)
    for gx in range(54, 76, 6):
        d.line([(gx, 84), (gx, 121)], fill=vide_grille)
    for gy in range(88, 121, 7):
        d.line([(52, gy), (75, gy)], fill=vide_grille)
    # Fine bordure amethyste a l'interieur de l'ouverture
    d.rectangle([51, 83, 76, 121], outline=vide_lueur)

    # 3. Deux fenetres decoupees dans le vide (sans vitres)
    for fx in (23, 88):
        d.rectangle([fx, 60, fx + 16, 74], fill=vide_fond, outline=bois_sombre)
        d.line([(fx + 8, 61), (fx + 8, 73)], fill=vide_grille)
        d.line([(fx + 1, 67), (fx + 15, 67)], fill=vide_grille)
        d.rectangle([fx + 1, 61, fx + 15, 73], outline=vide_lueur)

    # 4. Petit oculus vide dans le pignon
    d.ellipse([57, 27, 71, 41], fill=vide_fond, outline=bois_sombre)
    d.ellipse([59, 29, 69, 39], outline=vide_lueur)

    # 5. Tranche ultra-fine sur le bord droit (souligne que la facade n'a pas d'epaisseur)
    d.rectangle([114, 49, 116, 122], fill=bois_sombre, outline=contour)

    return img.resize((256, 256), Image.Resampling.NEAREST)


def generer_trou_silhouette() -> Image.Image:
    """Trou-en-forme-de-gens (64x80 -> 128x160) : creux humain decoupe sur trame violette."""
    w, h = 64, 80
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = img.load()

    def dans_silhouette(x: float, y: float) -> float:
        """Retourne distance signee (< 0 a l'interieur de la silhouette humaine)."""
        cx = 32.0
        # Tete (cercle en y=19, r=8.5)
        d_tete = math.hypot(x - cx, y - 19.0) - 8.5
        # Cou (y 26..31)
        d_cou = max(abs(x - cx) - 3.6, abs(y - 28.5) - 3.0)
        # Epaules & torse (trapeze doux y 30..53)
        ty = max(0.0, min(1.0, (y - 30.0) / 24.0))
        demi_larg = 13.5 - 3.0 * ty
        d_torse = max(abs(x - cx) - demi_larg, abs(y - 42.0) - 12.5)
        # Jambes (y 52..74, legerement ecartees)
        d_jambe_g = max(abs(x - (cx - 4.8)) - 3.8, abs(y - 63.0) - 11.5)
        d_jambe_d = max(abs(x - (cx + 4.8)) - 3.8, abs(y - 63.0) - 11.5)
        return min(d_tete, d_cou, d_torse, d_jambe_g, d_jambe_d)

    for y in range(h):
        for x in range(w):
            sd = dans_silhouette(x, y)
            if sd > 3.2:
                continue
            if sd > 1.4:
                # Halo externe tres fin lavande-craie
                px[x, y] = (176, 152, 224, 155)
            elif sd > 0.0:
                # Bordure franche coupee au couteau (craie pale / amethyste)
                px[x, y] = (224, 212, 246, 255)
            elif sd > -1.5:
                # Contour interne violet electrique
                px[x, y] = (138, 86, 224, 255)
            else:
                # Interieur abyssal avec fines lignes de dallage Vaudreuse
                grille = (x % 6 == 0) or (y % 6 == 0)
                if grille:
                    px[x, y] = (74, 42, 134, 245)
                else:
                    px[x, y] = (18, 10, 34, 250)

    return img.resize((128, 160), Image.Resampling.NEAREST)


def generer_stele_greffe() -> Image.Image:
    """Borne d'archive du Consignat de Mirevaux (64x80 -> 128x160)."""
    w, h = 64, 80
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    contour = (26, 20, 36, 255)
    pierre_claire = (194, 190, 204, 255)
    pierre_mid = (152, 148, 168, 255)
    pierre_ombre = (104, 98, 122, 255)
    or_sceau = (222, 184, 92, 255)
    encre = (48, 40, 68, 255)

    # Socle
    d.rectangle([12, 66, 51, 76], fill=pierre_ombre, outline=contour)
    d.rectangle([14, 67, 49, 70], fill=pierre_mid)
    # Tablette verticale
    d.rectangle([16, 14, 47, 67], fill=pierre_mid, outline=contour)
    d.rectangle([18, 16, 45, 22], fill=pierre_claire)
    # Cadre dore grave
    d.rectangle([20, 20, 43, 62], outline=or_sceau)
    # Sceau circulaire du Consignat en haut
    d.ellipse([27, 24, 36, 33], fill=or_sceau, outline=encre)
    # Lignes de registre gravees
    for ly in (38, 43, 48, 53, 57):
        d.line([(23, ly), (40, ly)], fill=encre)

    return img.resize((128, 160), Image.Resampling.NEAREST)


def generer_sceau_place_vide() -> Image.Image:
    """Grand cercle de veillee 256x256 (blanc/pale pour teinte dynamique violet -> or)."""
    sz = 256
    img = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    px = img.load()
    cx = cy = (sz - 1) * 0.5

    for y in range(sz):
        for x in range(sz):
            dx = (x - cx) / 118.0
            dy = (y - cy) / 118.0
            r = math.hypot(dx, dy)
            ang = math.atan2(dy, dx)
            if r > 1.0:
                continue

            a = 0.0
            # Double anneau exterieur franc
            if 0.93 <= r <= 0.99:
                a = max(a, 0.92)
            if 0.85 <= r <= 0.89:
                a = max(a, 0.72)
            # 16 graduations d'horloge/registre entre les anneaux
            if 0.80 <= r <= 0.96:
                sect = (ang + math.pi) / (2.0 * math.pi) * 16.0
                if abs((sect % 1.0) - 0.5) < 0.08:
                    a = max(a, 0.88)
            # 4 bornes cardinales plus marquantes
            if 0.72 <= r <= 1.0:
                for k in range(4):
                    diff = abs(((ang - k * math.pi * 0.5 + math.pi) % (2.0 * math.pi)) - math.pi)
                    if diff < 0.045:
                        a = max(a, 0.96)
            # Anneau central discret
            if 0.24 <= r <= 0.28:
                a = max(a, 0.50)
            # Fine trame geometrique a l'interieur
            if r < 0.84:
                if (x % 16 == 0 or y % 16 == 0):
                    a = max(a, 0.16 * (1.0 - r * 0.5))
                else:
                    a = max(a, 0.07 * (1.0 - r * 0.6))

            if a > 0.01:
                px[x, y] = (248, 244, 255, int(min(1.0, a) * 255))

    return _pixelize(img, 2)


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)

    facade = generer_facade_plate()
    facade.save(OUT_DIR / "facade_plate_mirevaux_52.png")
    _generer_ombre(facade, 30, 14).save(OUT_DIR / "facade_plate_mirevaux_52_shadow.png")

    trou = generer_trou_silhouette()
    trou.save(OUT_DIR / "trou_silhouette_52.png")
    _generer_ombre(trou, 16, 8).save(OUT_DIR / "trou_silhouette_52_shadow.png")

    stele = generer_stele_greffe()
    stele.save(OUT_DIR / "stele_greffe_52.png")
    _generer_ombre(stele, 18, 8).save(OUT_DIR / "stele_greffe_52_shadow.png")

    generer_sceau_place_vide().save(OUT_DIR / "sceau_place_vide_52.png")
    print("OK : 7 sprites Mirevaux generes dans", OUT_DIR)


if __name__ == "__main__":
    main()
