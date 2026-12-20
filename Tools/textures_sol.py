"""Textures du sol « facon Moonlighter » : dalles irregulieres, herbe et terre sans bandes.

Demande de l'auteur (2026-12-20, « peaufiner au max ») : le pavage d'origine est un mur de briques
en rangees, et les textures d'herbe et de terre portent de grandes taches qui se repetent toutes les
quatre cases en bandes visibles. Les originaux ne sont pas modifies.

    python Tools/textures_sol.py
"""
import os
import numpy as np
from PIL import Image

SOL = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Art", "Village60", "Sol")
N = 512  # 4 x 4 cases a 128 pixels


def lire(nom):
    return np.array(Image.open(os.path.join(SOL, nom)).convert("RGB")).astype(float)


def ecrire(nom, a):
    Image.fromarray(np.clip(a + 0.5, 0, 255).astype(np.uint8)).save(os.path.join(SOL, nom))


def flou_periodique(canal, sigma):
    """Flou gaussien par FFT : periodique par construction, la texture reste raccordable."""
    fy = np.fft.fftfreq(canal.shape[0])[:, None]
    fx = np.fft.fftfreq(canal.shape[1])[None, :]
    g = np.exp(-2.0 * (np.pi * sigma) ** 2 * (fx ** 2 + fy ** 2))
    return np.real(np.fft.ifft2(np.fft.fft2(canal) * g))


def sans_taches(nom, sortie, garde, sigma=40):
    """Retire les grandes taches (basses frequences) et garde les touffes, fleurs et cailloux."""
    a = lire(nom)
    res = np.empty_like(a)
    for c in range(3):
        bas = flou_periodique(a[..., c], sigma)
        res[..., c] = a[..., c] - (1.0 - garde) * (bas - bas.mean())
    ecrire(sortie, res)


def bruit(rng, sigma, amplitude):
    b = flou_periodique(rng.standard_normal((N, N)), sigma)
    return b / (np.abs(b).max() + 1e-9) * amplitude


def dalles(sortie, graine=7, colonnes=5, rangees=6):
    """Pierres irregulieres : Voronoi sur grille secouee, raccordable, avec relief 2.5D."""
    rng = np.random.default_rng(graine)
    points = []
    for j in range(rangees):
        for i in range(colonnes):
            px = (i + 0.5 * (j % 2) + 0.5 + rng.uniform(-0.28, 0.28)) * N / colonnes
            py = (j + 0.5 + rng.uniform(-0.25, 0.25)) * N / rangees
            points.append((px % N, py % N))
    points = np.array(points)

    y, x = np.mgrid[0:N, 0:N].astype(float)
    x = x + bruit(rng, 9, 7.0)
    y = y + bruit(rng, 9, 7.0)
    d = np.empty((len(points), N, N))
    for k, (px, py) in enumerate(points):
        dx = np.abs(x - px) % N
        dy = np.abs(y - py) % N
        dx = np.minimum(dx, N - dx)
        dy = np.minimum(dy, N - dy) * 1.15
        # Melange euclidien / carre : des pierres taillees, pas des galets ronds.
        d[k] = 0.55 * np.sqrt(dx * dx + dy * dy) + 0.45 * np.maximum(dx, dy)
    ordre = np.argsort(d, axis=0)
    qui = ordre[0]
    d1 = np.take_along_axis(d, ordre[0:1], axis=0)[0]
    d2 = np.take_along_axis(d, ordre[1:2], axis=0)[0]
    joint = (d2 - d1) < 9.0  # un pixel de jeu (8) et un peu plus

    # Couleurs relevees sur l'ancien pavage, pour rester dans la palette du sol.
    tons = np.array([[209, 199, 176], [198, 188, 167], [217, 208, 188], [203, 191, 166], [192, 184, 166]], float)
    teinte = tons[rng.integers(0, len(tons), len(points))]
    res = teinte[qui]

    pierre = ~joint
    haut = pierre & np.roll(joint, 9, axis=0)     # joint juste au-dessus : arete eclairee
    bas = pierre & np.roll(joint, -10, axis=0)    # joint juste en dessous : tranche a l'ombre
    res[haut] = res[haut] * 1.075
    res[bas] = res[bas] * 0.875
    res += bruit(rng, 3, 4.0)[..., None]
    res[joint] = np.array([133, 121, 101], float)

    # Mousse : des amas irreguliers qui suivent les joints, pas des motifs repetes.
    cand = np.argwhere(joint)
    amas = np.zeros((N, N), bool)
    for yy, xx in cand[rng.choice(len(cand), 11, replace=False)]:
        for _ in range(int(rng.integers(5, 14))):
            cy, cx = yy + int(rng.normal(0, 11)), xx + int(rng.normal(0, 11))
            t = int(rng.integers(3, 6))
            amas[np.ix_((np.arange(-t, t) + cy) % N, (np.arange(-t, t) + cx) % N)] = True
    res[amas & joint] = np.array([122, 148, 62], float)
    ecrire(sortie, res)


if __name__ == "__main__":
    dalles("sol_dalles_irregulieres_512.png")
    sans_taches("sol_herbe_512.png", "sol_herbe_lisse_512.png", garde=0.25)
    sans_taches("sol_terre_512.png", "sol_terre_lisse_512.png", garde=0.4)
    print("ok")
