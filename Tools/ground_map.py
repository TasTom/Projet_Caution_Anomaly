"""Rendu du nouveau trace du terrain."""
import csv
import os
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
OX, OY = 411.5, 281.5

with open(os.path.join(HERE, "level_ground.txt"), encoding="utf-8") as f:
    header = f.readline().split()
    CX0, CY0, W, H = (int(v) for v in header)
    grille = [[int(c) for c in line.rstrip("\n")] for line in f]

print("grille : %dx%d origine (%d,%d)" % (W, H, CX0, CY0))

SCALE = 6
img = Image.new("RGB", (W * SCALE, H * SCALE), (52, 36, 62))
d = ImageDraw.Draw(img)

COUL = {
    0: (104, 76, 122),   # herbe violette
    1: (150, 146, 130),  # chemin pierre
    2: (120, 100, 136),  # bord
    3: (170, 166, 150),  # dalle
}

for gy in range(H):
    for gx in range(W):
        v = grille[gy][gx]
        x = gx * SCALE
        y = (H - 1 - gy) * SCALE
        d.rectangle([x, y, x + SCALE - 1, y + SCALE - 1], fill=COUL[v])

# Superposer les reperes
rows = list(csv.DictReader(open(os.path.join(HERE, "level_data.csv"), newline="", encoding="utf-8"), delimiter=";"))


def num(s):
    return float(s.replace(",", "."))


def px(wx, wy):
    cx, cy = wx - OX, wy - OY
    return ((cx - CX0) * SCALE, (H - 1 - (cy - CY0)) * SCALE)


for r in rows:
    if r["type"] == "pnj":
        x, y = px(num(r["x"]), num(r["y"]))
        d.ellipse([x - 6, y - 6, x + 6, y + 6], fill=(90, 220, 255), outline=(0, 0, 0))
    elif r["type"] == "mob":
        x, y = px(num(r["x"]), num(r["y"]))
        boss = "500" in r["nom"]
        col = (255, 0, 255) if boss else ((255, 95, 75) if "slime" in r["nom"] else (255, 180, 50))
        rr = 6 if boss else 4
        d.ellipse([x - rr, y - rr, x + rr, y + rr], fill=col)
    elif r["type"] == "joueur":
        x, y = px(num(r["x"]), num(r["y"]))
        d.ellipse([x - 7, y - 7, x + 7, y + 7], fill=(80, 255, 130), outline=(0, 60, 0), width=2)
    elif r["type"] == "arene":
        x, y = px(num(r["x"]), num(r["y"]))
        d.rectangle([x - 90, y - 3, x + 90, y + 3], fill=(120, 230, 255))

out = os.path.join(HERE, "preview", "_ground.png")
img.save(out)
print("image :", out, img.size)
print()
print("violet fonce = herbe | gris = chemin | gris clair = dalle/clairiere")
