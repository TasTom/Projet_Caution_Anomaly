"""Planche de contact des portraits prepares. Diagnostic jetable."""
from PIL import Image, ImageDraw
import glob
import os

fichiers = sorted(f for f in glob.glob('Tools/comfyui/prepares/*.png')
                  if not os.path.basename(f).startswith('_'))

if not fichiers:
    raise SystemExit("aucun portrait prepare")

cote = 128
gouttiere = 12
colonnes = 4
lignes = (len(fichiers) + colonnes - 1) // colonnes

# Damier de fond pour que la transparence se voie : un fond uni cacherait
# justement les bords, et c'est ce qu'on veut verifier.
largeur = colonnes * cote + (colonnes + 1) * gouttiere
hauteur = lignes * (cote + 20) + (lignes + 1) * gouttiere

planche = Image.new("RGB", (largeur, hauteur), (26, 20, 35))
dessin = ImageDraw.Draw(planche)

for i, f in enumerate(fichiers):
    col = i % colonnes
    lig = i // colonnes
    x = gouttiere + col * (cote + gouttiere)
    y = gouttiere + lig * (cote + 20 + gouttiere)

    # Damier sous le portrait
    for cy in range(0, cote, 16):
        for cx in range(0, cote, 16):
            if (cx // 16 + cy // 16) % 2 == 0:
                dessin.rectangle([x + cx, y + cy, x + cx + 15, y + cy + 15],
                                 fill=(52, 40, 68))

    im = Image.open(f).convert("RGBA")
    im.thumbnail((cote, cote), Image.LANCZOS)
    planche.paste(im, (x + (cote - im.size[0]) // 2, y + (cote - im.size[1]) // 2), im)

    nom = os.path.basename(f).replace('_01.png', '')
    dessin.text((x + 2, y + cote + 4), nom, fill=(230, 220, 240))

planche.save('Tools/comfyui/prepares/_planche.png')
print("planche :", planche.size, "->", len(fichiers), "portraits")
