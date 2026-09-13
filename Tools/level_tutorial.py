"""Implantation du tutoriel le long du parcours reel du joueur.

Le niveau est decoupe en etapes pedagogiques. Chaque etape a :
  - une position (calculee sur le chemin par pathfinding, donc toujours accessible)
  - un PNJ ou un message d'consigne
  - un groupe de creatures adapte a ce qu'on enseigne

Sortie : level_tutorial.csv (role;id;x;y)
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
    return None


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


path = bfs(depart, boss)
arc = [0.0]
for i in range(1, len(path)):
    arc.append(arc[-1] + math.dist(path[i - 1], path[i]))
total = arc[-1]
print("parcours : %.0f u" % total)


def at(frac):
    d = total * frac
    for i in range(1, len(arc)):
        if arc[i] >= d:
            t = (d - arc[i - 1]) / max(1e-6, arc[i] - arc[i - 1])
            a, b = path[i - 1], path[i]
            return (X0 + a[0] + (b[0] - a[0]) * t, Y0 + a[1] + (b[1] - a[1]) * t)
    return (X0 + path[-1][0], Y0 + path[-1][1])


def degage(cx, cy, rayon):
    for dy in range(-rayon, rayon + 1):
        for dx in range(-rayon, rayon + 1):
            if not libre(cx + dx, cy + dy):
                return False
    return True


def place(frac, rayon):
    """Trouve le centre degage le plus proche du point du parcours."""
    bx, by = at(frac)
    cx, cy = int(round(bx - X0)), int(round(by - Y0))
    for r in range(0, 26):
        for dy in range(-r, r + 1):
            for dx in range(-r, r + 1):
                if degage(cx + dx, cy + dy, rayon):
                    return (X0 + cx + dx, Y0 + cy + dy)
    return None


# ============================================================
# PLAN DU TUTORIEL
# ============================================================
# (fraction, role, identifiant, rayon de degagement, nombre de mobs, type)
plan = [
    (0.00, "pnj", "sage", 2, 0, ""),          # reveil + deplacement
    (0.12, "mob", "groupe1", 2, 2, "slime"),  # premier combat (attaque)
    (0.26, "pnj", "vieille", 2, 0, ""),       # lecon d'esquive
    (0.30, "mob", "groupe2", 3, 2, "chomp"),
    (0.44, "mob", "groupe3", 3, 3, "chomp"),  # endurance
    (0.58, "pnj", "mineur", 2, 0, ""),        # lecon d'experience
    (0.62, "mob", "groupe4", 3, 3, "slime"),
    (0.72, "mob", "groupe5", 3, 3, "chomp"),
    (0.84, "pnj", "capuche", 2, 0, ""),       # lore final
    (0.88, "mob", "groupe6", 3, 5, "chomp"),  # dernier obstacle
    (0.97, "mob", "gardes", 3, 3, "slime"),   # gardes de l'arene
    (0.99, "mob", "garde_boss", 2, 1, "chomp"),
]

sortie = []
for frac, role, nom, rayon, nb, typ in plan:
    pos = place(frac, rayon)
    if pos is None:
        print("  ! echec a %.0f%% (%s)" % (frac * 100, nom))
        continue

    if role == "pnj":
        sortie.append(("pnj", nom, pos[0], pos[1]))
        print("  PNJ  %-8s %.0f%% -> (%.0f, %.0f)" % (nom, frac * 100, pos[0], pos[1]))
    else:
        for k in range(nb):
            ang = 2 * math.pi * k / max(1, nb) + frac
            px = pos[0] + rayon * math.cos(ang)
            py = pos[1] + rayon * math.sin(ang)
            f = nearest_free(px, py)
            if f is None:
                continue
            sortie.append(("mob", typ, X0 + f[0], Y0 + f[1]))
        print("  MOBS %-8s %.0f%% -> %d x %s a (%.0f, %.0f)" % (nom, frac * 100, nb, typ, pos[0], pos[1]))

# --- PNJ d'ambiance, places pres du parcours ---
for frac, nom in [(0.05, "enfant"), (0.66, "femme"), (0.40, "chien")]:
    pos = place(frac, 1)
    if pos:
        sortie.append(("pnj", nom, pos[0], pos[1]))
        print("  PNJ  %-8s %.0f%% (ambiance) -> (%.0f, %.0f)" % (nom, frac * 100, pos[0], pos[1]))

# --- Zones de message (consignes de tutoriel) ---
zones = [
    (0.03, "msg_deplacement"),
    (0.10, "msg_attaque"),
    (0.28, "msg_esquive"),
    (0.46, "msg_degats"),
    (0.60, "msg_xp"),
    (0.86, "msg_arene"),
]
for frac, nom in zones:
    pos = place(frac, 2)
    if pos:
        sortie.append(("zone", nom, pos[0], pos[1]))
        print("  ZONE %-16s %.0f%% -> (%.0f, %.0f)" % (nom, frac * 100, pos[0], pos[1]))

# --- Recapitulatif ---
nb_slime = sum(1 for r in sortie if r[1] == "slime")
nb_chomp = sum(1 for r in sortie if r[1] == "chomp")
print()
print("recapitulatif : %d slimes, %d chomps (disponibles : 8 et 14)" % (nb_slime, nb_chomp))
print("                %d PNJ, %d zones" % (
    sum(1 for r in sortie if r[0] == "pnj"),
    sum(1 for r in sortie if r[0] == "zone")))

with open(os.path.join(HERE, "level_tutorial.csv"), "w", newline="", encoding="utf-8") as f:
    w = csv.writer(f, delimiter=";")
    w.writerow(["role", "id", "x", "y"])
    for role, nom, x, y in sortie:
        w.writerow([role, nom, "%.2f" % x, "%.2f" % y])

print()
print("ecrit : level_tutorial.csv")
