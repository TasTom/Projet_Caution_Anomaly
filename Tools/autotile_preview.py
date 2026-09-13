"""Rendu du plan autotile pour verifier visuellement les tuiles choisies."""
import os
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
A = r"c:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly\Assets"

GRASS = os.path.join(A, "TileSheet", "Sols_Murs", "TX Tileset Grass_purple.png")
STONE = os.path.join(A, "Assets Market", "Pixel Art Top Down - Basic", "Tile Palette", "TP Stone Ground") 

# La feuille Stone Ground source
STONE_IMG = None
for root, dirs, files in os.walk(os.path.join(A, "Assets Market", "Pixel Art Top Down - Basic")):
    for f in files:
        if f == "Stone Ground.png" or f.startswith("TX Tileset Stone Ground"):
            if f.endswith(".png"):
                STONE_IMG = os.path.join(root, f)
if STONE_IMG is None:
    # chercher une texture 256x256 dont le nom contient 'Stone'
    for root, dirs, files in os.walk(os.path.join(A, "Assets Market")):
        for f in files:
            if "Stone" in f and f.endswith(".png"):
                STONE_IMG = os.path.join(root, f)

print("feuille pierre :", STONE_IMG)

TILE = 32
grass = Image.open(GRASS).convert("RGBA")
stone = Image.open(STONE_IMG).convert("RGBA")


def tuile_grass(idx):
    c, r = idx % 8, idx // 8
    return grass.crop((c * TILE, r * TILE, (c + 1) * TILE, (r + 1) * TILE))


def tuile_stone(idx):
    cols = stone.width // TILE
    c, r = idx % cols, idx // cols
    return stone.crop((c * TILE, r * TILE, (c + 1) * TILE, (r + 1) * TILE))


with open(os.path.join(HERE, "level_tiles.txt"), encoding="utf-8") as f:
    ent = f.readline().split()
    CX0, CY0, W, H = (int(v) for v in ent)
    lignes = [l.split() for l in f]

print("plan : %dx%d origine (%d,%d)" % (W, H, CX0, CY0))

SCALE = 8
out = Image.new("RGBA", (W * SCALE, H * SCALE), (0, 0, 0, 0))

for gy in range(H):
    for gx in range(W):
        tok = lignes[gy][gx]
        idx = int(tok[1:])
        t = tuile_grass(idx) if tok[0] == "G" else tuile_stone(idx)
        t = t.resize((SCALE, SCALE), Image.NEAREST)
        # la ligne 0 du fichier = plus petit y  ->  on la met en BAS de l'image
        out.paste(t, (gx * SCALE, (H - 1 - gy) * SCALE), t)

p = os.path.join(HERE, "preview", "_autotile.png")
out.save(p)
print("image :", p, out.size)

# Zoom sur une zone : le depart (cellule -2,0 -> gx=44, gy=46)
zx, zy = 44 - 22, 46 - 22
crop = out.crop((zx * SCALE, (H - 1 - (zy + 44)) * SCALE, (zx + 44) * SCALE, (H - 1 - zy) * SCALE))
crop = crop.resize((crop.width * 3, crop.height * 3), Image.NEAREST)
p2 = os.path.join(HERE, "preview", "_autotile_zoom.png")
crop.save(p2)
print("zoom :", p2, crop.size)
