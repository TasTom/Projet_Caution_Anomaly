"""Zooms sur une barre de mob et sur la barre du joueur pour inspection."""
from PIL import Image

base = r"c:\Users\tomta\Desktop\projet_git\Projet_Caution_Anomaly\Tools\preview" + "\\"

im = Image.open(base + "_bar_mob2.png").convert("RGB")

# Barre de mob (au-dessus du mob de droite)
mob = im.crop((880, 460, 1060, 620))
mob = mob.resize((mob.width * 4, mob.height * 4), Image.NEAREST)
mob.save(base + "_zoom_mobbar.png")
print("zoom barre mob :", mob.size)

# Barre du joueur
pl = im.crop((720, 1000, 1210, 1060))
pl = pl.resize((pl.width * 3, pl.height * 3), Image.NEAREST)
pl.save(base + "_zoom_playerbar.png")
print("zoom barre joueur :", pl.size)

# Barre du joueur a 25 % de vie
im2 = Image.open(base + "_bar_apres_25.png").convert("RGB")
pl2 = im2.crop((720, 1000, 1210, 1060))
pl2 = pl2.resize((pl2.width * 3, pl2.height * 3), Image.NEAREST)
pl2.save(base + "_zoom_playerbar_25.png")
print("zoom barre joueur 25% :", pl2.size)
