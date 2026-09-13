"""Analyse de parcours du niveau.

Construit une grille de navigation a partir des murs du tilemap et des arbres
(empreinte reelle des colliders), puis mesure le trajet reel par BFS.
Verifie aussi si le joueur peut atteindre la victoire sans affronter le boss.
"""
import csv
import math
import os
from collections import deque
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
X0, Y0 = 375, 235
GW, GH = 170, 185
WALL_X0, WALL_Y0 = 409, 281

with open(os.path.join(HERE, "level_murs.txt"), encoding="utf-8") as f:
    murs = [l.rstrip("\n") for l in f]

bloque = [[False] * GW for _ in range(GH)]


def mark(wx, wy):
    cx, cy = int(round(wx - X0)), int(round(wy - Y0))
    if 0 <= cx < GW and 0 <= cy < GH:
        bloque[cy][cx] = True


# --- Murs du tilemap ---
for ri, line in enumerate(murs):
    wy = WALL_Y0 + (len(murs) - 1 - ri)
    for ci, ch in enumerate(line):
        if ch == "#":
            mark(WALL_X0 + ci, wy)

n_murs = sum(sum(1 for v in row if v) for row in bloque)

# --- Arbres : empreinte reelle (collider ~2x2 unites) ---
rows = list(csv.DictReader(open(os.path.join(HERE, "level_data.csv"), newline="", encoding="utf-8"), delimiter=";"))


def num(s):
    return float(s.replace(",", "."))


n_arbres = 0
for r in rows:
    if r["type"] != "mur":
        continue
    w, h = num(r["w"]), num(r["h"])
    if w > 10 or h > 10:
        continue
    cx, cy = num(r["x"]), num(r["y"])
    rx = max(1, int(round(w / 2)))
    ry = max(1, int(round(h / 2)))
    for dy in range(-ry, ry + 1):
        for dx in range(-rx, rx + 1):
            mark(cx + dx, cy + dy)
    n_arbres += 1

n_tot = sum(sum(1 for v in row if v) for row in bloque)
print("blocage : %d murs + %d arbres -> %d cellules bloquees (%.1f%% du niveau)"
      % (n_murs, n_arbres, n_tot, 100.0 * n_tot / (GW * GH)))

# --- Points cles ---
pts = {}
villes = {}
for r in rows:
    if r["type"] == "joueur":
        pts["depart"] = (num(r["x"]), num(r["y"]))
    elif r["type"] == "zone":
        pts["zone"] = (num(r["x"]), num(r["y"]))
        villes[len(pts)] = r["nom"]
    elif r["type"] == "mob" and "500" in r["nom"]:
        pts.setdefault("boss", (num(r["x"]), num(r["y"])))

print("points cles :", {k: (round(v[0]), round(v[1])) for k, v in pts.items()})


def libre(cx, cy):
    return 0 <= cx < GW and 0 <= cy < GH and not bloque[cy][cx]


def nearest_free(wx, wy):
    cx, cy = int(round(wx - X0)), int(round(wy - Y0))
    if libre(cx, cy):
        return cx, cy
    for rad in range(1, 12):
        for dy in range(-rad, rad + 1):
            for dx in range(-rad, rad + 1):
                if libre(cx + dx, cy + dy):
                    return cx + dx, cy + dy
    return None


def bfs(start, goal):
    s = nearest_free(*start)
    g = nearest_free(*goal)
    if s is None or g is None:
        return None
    prev = {}
    vu = {s}
    q = deque([s])
    while q:
        c = q.popleft()
        if c == g:
            path = [c]
            while c in prev:
                c = prev[c]
                path.append(c)
            path.reverse()
            return path
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (c[0] + dx, c[1] + dy)
            if n in vu or not libre(*n):
                continue
            vu.add(n)
            prev[n] = c
            q.append(n)
    return None


SCALE = 7
img = Image.new("RGB", (GW * SCALE, GH * SCALE), (26, 22, 34))
d = ImageDraw.Draw(img)

for y in range(GH):
    for x in range(GW):
        if bloque[y][x]:
            sx = x * SCALE
            sy = (GH - 1 - y) * SCALE
            d.rectangle([sx, sy, sx + SCALE, sy + SCALE], fill=(120, 110, 150))


def px(wx, wy):
    return ((wx - X0) * SCALE, (Y0 + GH - wy) * SCALE - SCALE)


# --- Chemins ---
cibles = [("boss", pts.get("boss")), ("zone", pts.get("zone"))]
for nom, cible in cibles:
    if cible is None:
        continue
    path = bfs(pts["depart"], cible)
    if path is None:
        print("%-8s : INACCESSIBLE" % nom)
        continue
    longueur = sum(math.dist(path[i - 1], path[i]) for i in range(1, len(path)))
    vol = math.dist(pts["depart"], cible)
    print("%-8s : %.0f u de trajet (%.0f u a vol d'oiseau) -> detour x%.2f, %.0f s de marche"
          % (nom, longueur, vol, longueur / max(1, vol), longueur / 6.0))
    for (cx, cy) in path:
        sx, sy = px(X0 + cx, Y0 + cy)
        d.rectangle([sx + 1, sy + 1, sx + SCALE - 1, sy + SCALE - 1], fill=(45, 160, 95))

for nom, (wx, wy) in pts.items():
    sx, sy = px(wx, wy)
    col = (60, 255, 120) if nom == "depart" else (255, 0, 255) if nom == "boss" else (90, 200, 255)
    d.ellipse([sx - 7, sy - 7, sx + 7, sy + 7], fill=col)
    d.text((sx + 10, sy), nom, fill=col)

img.save(os.path.join(HERE, "preview", "_parcours.png"))
print()
print("image : Tools/preview/_parcours.png")

# --- Le boss est-il evitables ? ---
path = bfs(pts["depart"], pts["zone"])
if path and "boss" in pts:
    bx, by = int(round(pts["boss"][0] - X0)), int(round(pts["boss"][1] - Y0))
    mini = min(math.dist(c, (bx, by)) for c in path)
    print("passage le plus proche du boss sur le trajet : %.1f u" % mini)
    print("  -> le joueur %s le boss" % ("PEUT EVITER" if mini > 4 else "DOIT LE TRAVERSER"))
