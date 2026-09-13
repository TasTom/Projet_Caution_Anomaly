"""Assemble une planche des sprites de barres de vie pour comparaison visuelle."""
from PIL import Image, ImageDraw
import os

assets = r"c:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly\Assets\SimplePixelUI\artwork"

items = [
    ("halfcustomizible/square/health_bar.png", "halfcustom square health_bar 118x16 (JOUEUR)"),
    ("colorCustomizible/square/health_bar.png", "colorCustom square health_bar 118x16"),
    ("colorCustomizible/rounded/bar_rounded_CC_horizontal.png", "rounded CC horizontal 59x8"),
    ("halfcustomizible/rounded/bar_rounded_HCC_horizontal.png", "rounded HCC horizontal 59x8"),
]

SCALE = 6
PAD = 10
LABEL_H = 22

loaded = []
for rel, label in items:
    p = os.path.join(assets, rel.replace("/", os.sep))
    if not os.path.exists(p):
        print("ABSENT:", p)
        continue
    im = Image.open(p).convert("RGBA")
    loaded.append((im, label))
    print("OK:", label, im.size)

if not loaded:
    raise SystemExit("aucun sprite")

width = max(im.width for im, _ in loaded) * SCALE + PAD * 2
height = sum(im.height * SCALE + LABEL_H + PAD for im, _ in loaded)

canvas = Image.new("RGBA", (width, height), (30, 30, 38, 255))
draw = ImageDraw.Draw(canvas)

y = PAD
for im, label in loaded:
    big = im.resize((im.width * SCALE, im.height * SCALE), Image.NEAREST)
    # damier pour voir la transparence
    for by in range(0, big.height, 12):
        for bx in range(0, big.width, 12):
            if (bx // 12 + by // 12) % 2 == 0:
                draw.rectangle([PAD + bx, y + LABEL_H + by, PAD + bx + 11, y + LABEL_H + by + 11],
                               fill=(60, 60, 70, 255))
    canvas.alpha_composite(big, (PAD, y + LABEL_H))
    draw.text((PAD, y + 4), label, fill=(240, 240, 250, 255))
    y += big.height + LABEL_H + PAD

out = r"c:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly\Tools\preview\_bars.png"
canvas.save(out)
print("planche:", out, canvas.size)
