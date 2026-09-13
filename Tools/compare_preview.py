"""Compare la luminosite du decor entre les apercus pour verifier les overlays."""
from PIL import Image

base = r"c:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly\Tools\preview" + "\\"
hud = Image.open(base + "01_hud.png").convert("RGB")
pause = Image.open(base + "02_pause.png").convert("RGB")
over = Image.open(base + "03_gameover.png").convert("RGB")

# Points temoins dans le decor, loin du HUD et des boutons
points = [(200, 150), (1700, 900), (300, 800), (1500, 200)]

print("{:<16} {:>18} {:>18} {:>18}".format("point", "hud", "pause", "gameover"))
for pt in points:
    a, b, c = hud.getpixel(pt), pause.getpixel(pt), over.getpixel(pt)
    print("{:<16} {:>18} {:>18} {:>18}".format(str(pt), str(a), str(b), str(c)))

print()
print("ratio de luminosite (1.0 = aucun assombrissement) :")
for pt in points:
    a = sum(hud.getpixel(pt))
    b = sum(pause.getpixel(pt))
    c = sum(over.getpixel(pt))
    print("  {:<16} pause={:.3f}  gameover={:.3f}".format(str(pt), b / max(1, a), c / max(1, a)))
