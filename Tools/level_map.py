"""Carte du tutoriel : parcours + stations pedagogiques + PNJ + creatures.

Affiche le trajet du joueur, l'ordre des etapes et la position de chaque element.
"""
import csv
import math
import os
from collections import deque
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "preview", "_tutoriel.png")

X0, Y0 = 380.0, 240.0
X1, Y1 = 545.0, 420.0
SCALE = 9

W = int((X1 - X0) * SCALE)
H = int((Y1 - Y0) * SCALE)

GW, GH = 170, 185
WALL_X0, WALL_Y0 = 409, 281


def num(s):
    return float(s.replace(",", "."))


def px(wx, wy):
    return ((wx - X0) * SCALE, H - (wy - Y0) * SCALE)


rows = list(csv.DictReader(open(os.path.join(HERE, "level_data.csv"), newline="", encoding="utf-8"), delimiter=";"))

# --- Grille de navigation pour tracer le parcours ---
with open(os.path.join(HERE, "level_murs.txt"), encoding="utf-8") as f:
    murs = [l.rstrip("\n") for l in f]

bloque = [[False] * GW for _ in range(GH)]


def mark(wx, wy):
    cx, cy = int(round(wx - X0)), int(round(wy - Y0))
    if 0 <= cx < GW and 0 <= cy < GH:
        bloque[cy][cx] = True


for ri, line in enumerate(murs):
    wy = WALL_Y0 + (len(murs) - 1 - ri)
    for ci, ch in enumerate(line):
        if ch == "#":
            mark(WALL_X0 + ci, wy)

for r in rows:
    if r["type"] != "mur":
        continue
    w, h = num(r["w"]), num(r["h"])
    if w > 10 or h > 10:
        continue
    rx, ry = max(1, int(round(w / 2))), max(1, int(round(h / 2)))
    for dy in range(-ry, ry + 1):
        for dx in range(-rx, rx + 1):
            mark(num(r["x"]) + dx, num(r["y"]) + dy)

depart = boss = None
for r in rows:
    if r["type"] == "joueur":
        depart = (num(r["x"]), num(r["y"]))
    elif r["type"] == "mob" and "500" in r["nom"] and boss is None:
        boss = (num(r["x"]), num(r["y"]))


def libre(cx, cy):
    return 0 <= cx < GW and 0 <= cy < GH and not bloque[cy][cx]


def nearest_free(wx, wy, rad=20):
    cx, cy = int(round(wx - X0)), int(round(wy - Y0))
    if libre(cx, cy):
        return cx, cy
    for r in range(1, rad):
        for dy in range(-r, r + 1):
            for dx in range(-r, r + 1):
                if libre(cx + dx, cy + dy):
                    return cx + dx, cy + dy


def bfs(a, b):
    s, g = nearest_free(*a), nearest_free(*b)
    prev, vu = {}, {s}
    q = deque([s])
    while q:
        c = q.popleft()
        if c == g:
            p = [c]
            while c in prev:
                c = prev[c]
                p.append(c)
            p.reverse()
            return p
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (c[0] + dx, c[1] + dy)
            if n in vu or not libre(*n):
                continue
            vu.add(n)
            prev[n] = c
            q.append(n)
    return None


img = Image.new("RGB", (W, H), (24, 20, 30))
d = ImageDraw.Draw(img)

# Terrain
for y in range(GH):
    for x in range(GW):
        if bloque[y][x]:
            sx, sy = px(X0 + x, Y0 + y)
            d.rectangle([sx, sy - SCALE, sx + SCALE, sy], fill=(78, 62, 105))

# Parcours
path = bfs(depart, boss)
if path:
    for (cx, cy) in path:
        sx, sy = px(X0 + cx, Y0 + cy)
        d.rectangle([sx + 2, sy - SCALE + 2, sx + SCALE - 2, sy - 2], fill=(42, 132, 86))

# Creatures
for r in rows:
    if r["type"] != "mob":
        continue
    sx, sy = px(num(r["x"]), num(r["y"]))
    bossmob = "500" in r["nom"]
    slime = "slime" in r["nom"]
    col = (255, 0, 255) if bossmob else ((255, 95, 75) if slime else (255, 180, 50))
    rad = 8 if bossmob else 5
    d.ellipse([sx - rad, sy - rad, sx + rad, sy + rad], fill=col, outline=(0, 0, 0))

# Consignes
for r in rows:
    if r["type"] != "consigne":
        continue
    sx, sy = px(num(r["x"]), num(r["y"]))
    d.rectangle([sx - 7, sy - 7, sx + 7, sy + 7], outline=(255, 235, 120), width=2)

# Arene
for r in rows:
    if r["type"] != "arene":
        continue
    sx, sy = px(num(r["x"]), num(r["y"]))
    d.line([sx - 140, sy, sx + 140, sy], fill=(120, 220, 255), width=3)

# PNJ
for r in rows:
    if r["type"] != "pnj":
        continue
    sx, sy = px(num(r["x"]), num(r["y"]))
    d.ellipse([sx - 9, sy - 9, sx + 9, sy + 9], fill=(90, 220, 255), outline=(0, 0, 0), width=2)
    # etiquette courte
    court = r["nom"].replace("LE ", "").replace("LA ", "").replace("L'", "")[:10]
    d.text((sx + 11, sy - 6), court, fill=(150, 230, 255))

# Depart
sx, sy = px(*depart)
d.ellipse([sx - 10, sy - 10, sx + 10, sy + 10], fill=(80, 255, 130), outline=(0, 60, 0), width=2)
d.text((sx + 13, sy - 6), "DEPART", fill=(140, 255, 160))

img.save(OUT)
print("carte :", OUT, img.size)
print()
print("vert clair = parcours du joueur")
print("bleu       = personnages (PNJ)")
print("jaune      = zones de consigne")
print("rouge/orange = creatures, magenta = boss")
print("bleu clair = barre d'entree de l'arene")
