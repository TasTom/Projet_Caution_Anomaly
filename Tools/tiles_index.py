"""Affiche le tileset herbe avec l'index de chaque tuile, pour choisir les bonnes."""
import os
from PIL import Image, ImageDraw

A = r"c:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly\Assets\TileSheet\Sols_Murs"
P = os.path.join(A, "TX Tileset Stone Ground.png")

im = Image.open(P).convert("RGBA")
TILE = 32
COLS = im.width // TILE
ROWS = im.height // TILE

SCALE = 4
CELL = TILE * SCALE
LBL = 14

W = COLS * CELL
H = ROWS * CELL

img = Image.new("RGB", (W, H), (26, 22, 32))
d = ImageDraw.Draw(img)

for row in range(ROWS):
    for col in range(COLS):
        idx = row * COLS + col
        tile = im.crop((col * TILE, row * TILE, (col + 1) * TILE, (row + 1) * TILE))
        big = tile.resize((CELL, CELL), Image.NEAREST)

        x = col * CELL
        y = row * CELL

        # damier pour la transparence
        for by in range(0, CELL, 16):
            for bx in range(0, CELL, 16):
                if (bx // 16 + by // 16) % 2 == 0:
                    d.rectangle([x + bx, y + by, x + bx + 15, y + by + 15], fill=(48, 42, 58))

        img.paste(big, (x, y), big)
        # numero de la tuile, en haut a gauche, sur fond opaque
        d.rectangle([x, y, x + LBL * 2, y + LBL], fill=(0, 0, 0))
        d.text((x + 2, y + 2), str(idx), fill=(255, 240, 120))

out = os.path.join(A, "..", "..", "..", "Tools", "preview", "_tiles_index_stone.png")
img.save(out)
print("planche indexee :", out, img.size)
print("grille %d x %d" % (COLS, ROWS))

