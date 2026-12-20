"""Trois petites plantes au pixel du jeu (16 px par case).

Elles remplacent « fougere_herbes », qui est en fait une jardiniere a muret posee en pleine
prairie, et une partie des 118 tas de cailloux identiques du Tuto.

    python Tools/touffes.py
"""
import os
import numpy as np
from PIL import Image

NATURE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Art", "Village60", "Nature")

OMBRE = (30, 52, 40, 90)
FONCE = (62, 104, 42, 255)
MOYEN = (104, 146, 46, 255)
CLAIR = (156, 190, 60, 255)
VIF = (196, 212, 84, 255)


def poser(a, x, y, c):
    if 0 <= x < a.shape[1] and 0 <= y < a.shape[0]:
        a[y, x] = c


def ombre(a, cx, cy, rx, ry):
    for y in range(a.shape[0]):
        for x in range(a.shape[1]):
            if ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 <= 1.0 and a[y, x, 3] == 0:
                a[y, x] = OMBRE


def brin(a, x0, base, hauteur, penche, clair):
    """Un brin continu : deux pixels de large au pied, un seul vers la pointe."""
    for i in range(hauteur * 3):
        t = i / (hauteur * 3 - 1)
        x = int(round(x0 + penche * t * t))
        y = base - int(round(t * (hauteur - 1)))
        if t < 0.34:
            c = FONCE
        elif t < 0.75:
            c = CLAIR if clair else MOYEN
        else:
            c = VIF if clair else CLAIR
        poser(a, x, y, c)
        if t < 0.6:
            poser(a, x + 1, y, FONCE if t < 0.34 else MOYEN)


def herbes(graine, largeur, hauteur, brins, taille):
    rng = np.random.default_rng(graine)
    a = np.zeros((hauteur, largeur, 4), np.uint8)
    base = hauteur - 3
    cx = largeur / 2.0 - 0.5
    for k in range(brins):
        u = (k / (brins - 1)) * 2 - 1
        h = int(round(taille * (1.0 - 0.38 * abs(u)) * rng.uniform(0.9, 1.1)))
        brin(a, cx + u * largeur * 0.20, base, max(4, h), u * largeur * 0.22, k % 2 == 1)
    # Le pied de la touffe, plein, pour qu'elle tienne au sol.
    for x in range(int(cx - largeur * 0.26), int(cx + largeur * 0.26) + 2):
        for y in (base, base - 1):
            poser(a, x, y, FONCE)
    ombre(a, cx, base + 0.8, largeur * 0.36, 2.2)
    return a


def buisson(graine, largeur, hauteur, fleur):
    rng = np.random.default_rng(graine)
    a = np.zeros((hauteur, largeur, 4), np.uint8)
    cx, cy = largeur / 2.0, hauteur - 8.0
    boules = [(-4, 1.5, 4.2), (4, 1.5, 4.0), (0, -1.0, 5.2)]
    for bx, by, r in boules:
        for y in range(hauteur):
            for x in range(largeur):
                dx, dy = x - (cx + bx), y - (cy + by)
                if dx * dx + dy * dy <= r * r:
                    lumiere = (-dx * 0.45 - dy) / r
                    c = VIF if lumiere > 0.62 else (CLAIR if lumiere > 0.2 else (MOYEN if lumiere > -0.45 else FONCE))
                    a[y, x] = c
    plein = np.argwhere(a[..., 3] == 255)
    for y, x in plein[rng.choice(len(plein), 5, replace=False)]:
        for ddx, ddy in ((0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)):
            poser(a, x + ddx, y + ddy, fleur)
        poser(a, x, y, (246, 200, 70, 255))
    ombre(a, cx - 0.5, hauteur - 3.0, largeur * 0.40, 2.4)
    return a


if __name__ == "__main__":
    for nom, image in (("touffe_herbes.png", herbes(3, 18, 13, 7, 9)),
                       ("touffe_haute.png", herbes(11, 16, 17, 5, 13)),
                       ("touffe_fleurie.png", buisson(5, 20, 17, (250, 244, 224, 255)))):
        Image.fromarray(image, "RGBA").save(os.path.join(NATURE, nom))
    print("ok")
