"""Conception des rencontres : place les mobs le long du parcours en clusters.

Le niveau est une vaste plaine (86% de cases libres) ou les 24 mobs sont disperses
au hasard. Ce script repartit les mobs en groupes de combat echelonnes du depart
jusqu'a l'arene du boss, en verifiant que chaque position est bien degagee.

Sortie : level_encounters.csv (index;type;x;y) a appliquer dans Unity.
"""
import csv
import math
import os
from collections import deque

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


for ri, line in enumerate(murs):
    wy = WALL_Y0 + (len(murs) - 1 - ri)
    for ci, ch in enumerate(line):
        if ch == "#":
            mark(WALL_X0 + ci, wy)

rows = list(csv.DictReader(open(os.path.join(HERE, "level_data.csv"), newline="", encoding="utf-8"), delimiter=";"))


def num(s):
    return float(s.replace(",", "."))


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

depart = None
boss = None
for r in rows:
    if r["type"] == "joueur":
        depart = (num(r["x"]), num(r["y"]))
    elif r["type"] == "mob" and "500" in r["nom"] and boss is None:
        boss = (num(r["x"]), num(r["y"]))


def libre(cx, cy):
    return 0 <= cx < GW and 0 <= cy < GH and not bloque[cy][cx]


def nearest_free(wx, wy, rad=14):
    cx, cy = int(round(wx - X0)), int(round(wy - Y0))
    if libre(cx, cy):
        return cx, cy
    for r in range(1, rad):
        for dy in range(-r, r + 1):
            for dx in range(-r, r + 1):
                if libre(cx + dx, cy + dy):
                    return cx + dx, cy + dy
    return None


def bfs(a, b):
    s, g = nearest_free(*a), nearest_free(*b)
    if not s or not g:
        return None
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


path = bfs(depart, boss)
if path is None:
    raise SystemExit("chemin introuvable")

# arcs cumules le long du chemin
arc = [0.0]
for i in range(1, len(path)):
    arc.append(arc[-1] + math.dist(path[i - 1], path[i]))
total = arc[-1]
print("parcours depart -> boss : %.0f u" % total)


def point_a(dist):
    """Position monde a une distance donnee le long du parcours."""
    for i in range(1, len(arc)):
        if arc[i] >= dist:
            t = (dist - arc[i - 1]) / max(1e-6, arc[i] - arc[i - 1])
            a, b = path[i - 1], path[i]
            return (X0 + a[0] + (b[0] - a[0]) * t, Y0 + a[1] + (b[1] - a[1]) * t)
    return (X0 + path[-1][0], Y0 + path[-1][1])


def degage(cx, cy, rayon):
    """La zone est-elle libre sur un carre de la taille demandee ?"""
    for dy in range(-rayon, rayon + 1):
        for dx in range(-rayon, rayon + 1):
            if not libre(cx + dx, cy + dy):
                return False
    return True


# --- Schema de rencontres : groupes echelonnes du depart a l'arene ---
# Le niveau contient 8 slimes et 14 chomps : le schema les emploie tous.
# (fraction du parcours, nombre de mobs, type, rayon de degagement)
schema = [
    (0.14, 4, "slime", 2),   # premier contact, mobs lents
    (0.36, 4, "chomp", 3),   # premiere meute
    (0.58, 5, "chomp", 3),   # meute principale
    (0.78, 5, "chomp", 3),   # avant-garde avant le boss
    (0.93, 4, "slime", 2),   # garde rapprochee de l'arene
]

rencontres = []
for frac, nb, typ, rayon in schema:
    base = point_a(total * frac)
    bx = int(round(base[0] - X0))
    by = int(round(base[1] - Y0))

    # chercher un centre degage proche du parcours
    centre = None
    for r in range(0, 22):
        for dy in range(-r, r + 1):
            for dx in range(-r, r + 1):
                if degage(bx + dx, by + dy, rayon):
                    centre = (bx + dx, by + dy)
                    break
            if centre:
                break
        if centre:
            break

    if centre is None:
        print("  ! pas de degagement a %.0f%% du parcours" % (frac * 100))
        continue

    # repartir les mobs en cercle autour du centre
    for k in range(nb):
        ang = 2 * math.pi * k / nb
        px = centre[0] + rayon * math.cos(ang)
        py = centre[1] + rayon * math.sin(ang)
        cx, cy = nearest_free(X0 + px, Y0 + py)
        if cx is None:
            continue
        rencontres.append((typ, X0 + cx, Y0 + cy))

print()
print("rencontres placees :")
par_type = {}
for t, x, y in rencontres:
    par_type[t] = par_type.get(t, 0) + 1
for k, v in par_type.items():
    print("  %-6s %d" % (k, v))

with open(os.path.join(HERE, "level_encounters.csv"), "w", newline="", encoding="utf-8") as f:
    w = csv.writer(f, delimiter=";")
    w.writerow(["type", "x", "y"])
    for t, x, y in rencontres:
        w.writerow([t, "%.2f" % x, "%.2f" % y])

print()
print("ecrit : level_encounters.csv")
print("total mobs reemployes : %d (sur 22 hors boss)" % len(rencontres))
