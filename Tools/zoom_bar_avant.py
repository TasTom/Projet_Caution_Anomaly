"""Zooms sur des zones des apercus du HUD pour inspection fine."""
import sys
from PIL import Image

base = r"c:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly\Tools\preview" + "\\"

# 1) Barre de vie en bas de l'ecran
im = Image.open(base + "_bar_avant.png").convert("RGB")
crop = im.crop((690, 980, 1240, 1065))
crop = crop.resize((crop.width * 3, crop.height * 3), Image.NEAREST)
crop.save(base + "_zoom_bar_avant.png")
print("zoom HUD :", crop.size)

# 2) Boutons du menu pause
im2 = Image.open(base + "02_pause.png").convert("RGB")
crop2 = im2.crop((780, 340, 1140, 660))
crop2 = crop2.resize((crop2.width * 2, crop2.height * 2), Image.NEAREST)
crop2.save(base + "_zoom_pause.png")
print("zoom pause :", crop2.size)

