"""Recadre et agrandit des zones de l'apercu pour inspection fine."""
import sys
from PIL import Image

src = r"c:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly\Tools\preview\02_options.png"
out = r"c:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly\Tools\preview\_zoom.png"

im = Image.open(src).convert("RGB")
W, H = im.size

# Le panneau d'options occupe le centre. On recadre la zone des 3 lignes de reglages.
# x de 600 a 1300, y de 380 a 620 (repere ecran, origine en haut)
box = (650, 400, 1260, 590)
crop = im.crop(box)
crop = crop.resize((crop.width * 2, crop.height * 2), Image.NEAREST)
crop.save(out)
print("zoom sauvegarde:", out, crop.size)

