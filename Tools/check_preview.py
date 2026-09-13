from PIL import Image
from collections import Counter

p = r"c:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly\Tools\preview\MainMenu_preview.png"
im = Image.open(p).convert("RGB")
W, H = im.size
print("taille:", im.size)
px = im.load()

c = Counter()
for x in range(0, W, 8):
    for y in range(0, H, 8):
        c[px[x, y]] += 1

print("couleurs distinctes (echantillon):", len(c))
print("top 6:", c.most_common(6))
print("centre:", px[W // 2, H // 2])
print("coin:", px[5, 5])

lum = [(sum(k), k) for k in c]
lum.sort(reverse=True)
print("plus lumineux:", lum[:3])
