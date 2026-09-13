"""Planche des sprites PNJ disponibles pour le tutoriel."""
import os
from PIL import Image, ImageDraw

ASSETS = r"c:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly\Assets"
NPC = os.path.join(ASSETS, "Characters", "NPC", "npc")

# (dossier, fichier, etiquette)
items = [
    ("Sage", "1.png", "SAGE"),
    ("OldWoman", "1.png", "VIEILLE FEMME"),
    ("miner", "1.png", "MINEUR"),
    ("Woman", "1.png", "FEMME"),
    ("Girl", "1.png", "FILLE"),
    ("kid", "1.png", "ENFANT"),
    ("hood", "poor-kid1.png", "CAPUCHE"),
    ("cap", "1.png", "CASQUETTE"),
    ("dog", "1.png", "CHIEN"),
    ("frog", "frog1.png", "GRENOUILLE"),
]

SCALE = 6
COLS = 5
LABEL_H = 20
PAD = 12

cell_w = 16 * SCALE + PAD * 2
cell_h = 16 * SCALE + LABEL_H + PAD
rows = (len(items) + COLS - 1) // COLS

W = cell_w * COLS
H = cell_h * rows

img = Image.new("RGB", (W, H), (32, 28, 40))
d = ImageDraw.Draw(img)

for i, (folder, fname, label) in enumerate(items):
    p = os.path.join(NPC, folder, fname)
    if not os.path.exists(p):
        print("ABSENT :", p)
        continue
    sp = Image.open(p).convert("RGBA")
    big = sp.resize((sp.width * SCALE, sp.height * SCALE), Image.NEAREST)

    col = i % COLS
    row = i // COLS
    x = col * cell_w + PAD
    y = row * cell_h + LABEL_H

    # damier
    for by in range(0, big.height, 12):
        for bx in range(0, big.width, 12):
            if (bx // 12 + by // 12) % 2 == 0:
                d.rectangle([x + bx, y + by, x + bx + 11, y + by + 11], fill=(52, 46, 64))

    img.paste(big, (x, y), big)
    d.text((col * cell_w + PAD, row * cell_h + 4), label, fill=(240, 235, 250))
    print("OK :", folder, sp.size)

out = os.path.join(ASSETS, "..", "Tools", "preview", "_npc.png")
img.save(out)
print("\nplanche :", out, img.size)
