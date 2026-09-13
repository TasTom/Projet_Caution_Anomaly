"""Genere le nouveau trace du niveau : chemins, clairieres, variantes d'herbe.

Principe :
  - l'herbe de base est conservee mais variee (aucune zone de couleur unie)
  - un chemin de pierre relie toutes les stations du tutoriel
  - chaque station (PNJ, groupe de creatures, arene) a une clairiere

Sortie : level_ground.csv (cellule -> type de tuile a poser)
"""
import csv
import math
import os
from collections import deque

HERE = os.path.dirname(os.path.abspath(__file__))

# Origine de la tilemap : cellule (0,0) = monde (411.5, 281.5)
OX, OY = 411.5, 281.5

# Etendue a traiter (cellules), couvre toute la zone jouable
CX0, CY0 = -40, -50
CX1, CY1 = 130, 140
W = CX1 - CX0
H = CY1 - CY0

# --- Grille de navigation (pour tracer des chemins valides) ---
GW, GH = 170, 185
WX0, WY0 = 375, 235
WALL_X0, WALL_Y0 = 409, 281

with open(os.path.join(HERE, "level_murs.txt"), encoding="utf-8") as f:
    murs = [l.rstrip("\n") for l in f]

bloque = [[False] * GW for _ in range(GH)]


def wmark(wx, wy):
    cx, cy = int(round(wx - WX0)), int(round(wy - WY0))
    if 0 <= cx < GW and 0 <= cy < GH:
        bloque[cy][cx] = True


for ri, line in enumerate(murs):
    wy = WALL_Y0 + (len(murs) - 1 - ri)
    for ci, ch in enumerate(line):
        if ch == "#":
            wmark(WALL_X0 + ci, wy)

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
            wmark(num(r["x"]) + dx, num(r["y"]) + dy)


def libre(wx, wy):
    cx, cy = int(round(wx - WX0)), int(round(wy - WY0))
    return 0 <= cx < GW and 0 <= cy < GH and not bloque[cy][cx]


def nearest_free(wx, wy, rad=20):
    cx, cy = int(round(wx - WX0)), int(round(wy - WY0))
    if libre(wx, wy):
        return cx, cy
    for r in range(1, rad):
        for dy in range(-r, r + 1):
            for dx in range(-r, r + 1):
                if 0 <= cx + dx < GW and 0 <= cy + dy < GH and not bloque[cy + dy][cx + dx]:
                    return cx + dx, cy + dy


def bfs_path(a, b):
    """Chemin en cellules monde entre deux points monde."""
    s = nearest_free(*a)
    g = nearest_free(*b)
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
            return [(WX0 + x, WY0 + y) for (x, y) in p]
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (c[0] + dx, c[1] + dy)
            if n in vu or not (0 <= n[0] < GW and 0 <= n[1] < GH) or bloque[n[1]][n[0]]:
                continue
            vu.add(n)
            prev[n] = c
            q.append(n)
    return None


# ============================================================
# STATIONS : dans l'ordre du parcours
# ============================================================
stations = []
for r in rows:
    if r["type"] == "pnj":
        stations.append(("pnj", r["nom"], num(r["x"]), num(r["y"])))
    elif r["type"] == "arene":
        stations.append(("arene", "ARENE", num(r["x"]), num(r["y"])))

# Depart = joueur
depart = None
for r in rows:
    if r["type"] == "joueur":
        depart = (num(r["x"]), num(r["y"]))

# Trie les stations le long du parcours depuis le depart
stations.sort(key=lambda s: math.dist(depart, (s[2], s[3])))
print("ordre des stations :")
for s in stations:
    print("   %-9s %-28s %.0f u du depart" % (s[0], s[1], math.dist(depart, (s[2], s[3]))))

# ============================================================
# CONSTRUCTION DU CHEMIN
# ============================================================
waypoints = [depart] + [(s[2], s[3]) for s in stations]
chemin = []
for i in range(len(waypoints) - 1):
    seg = bfs_path(waypoints[i], waypoints[i + 1])
    if seg is None:
        print("  ! segment %d introuvable" % i)
        continue
    chemin.extend(seg)

print()
print("chemin : %d cellules monde" % len(chemin))

# ============================================================
# GRILLE DE SORTIE
# ============================================================
# 0 = herbe, 1 = chemin, 2 = bord, 3 = dalle (clairiere)

# --- 1) On calcule d'abord les deux ensembles, puis on les combine ---
# (evite qu'un type ecrase l'autre selon l'ordre d'application)
pave_chemin = set()
pave_dalle = set()

# Chemin : 3 cellules de large, comme dans le niveau d'origine
RAYON_CHEMIN = 1
for (wx, wy) in chemin:
    cx, cy = int(round(wx - OX)), int(round(wy - OY))
    for dy in range(-RAYON_CHEMIN, RAYON_CHEMIN + 1):
        for dx in range(-RAYON_CHEMIN, RAYON_CHEMIN + 1):
            if abs(dx) + abs(dy) <= RAYON_CHEMIN + 1:
                pave_chemin.add((cx + dx, cy + dy))

# Clairieres : place de dalle autour de chaque station
for (typ, nom, wx, wy) in stations:
    cx, cy = int(round(wx - OX)), int(round(wy - OY))
    rayon = 8 if typ == "arene" else 4
    for dy in range(-rayon, rayon + 1):
        for dx in range(-rayon, rayon + 1):
            if math.hypot(dx, dy) <= rayon:
                pave_dalle.add((cx + dx, cy + dy))

# --- 2) Composition ---
grille = [[0] * W for _ in range(H)]


def dans(cx, cy):
    return CX0 <= cx < CX0 + W and CY0 <= cy < CY0 + H


def ecrit(cx, cy, val):
    if dans(cx, cy):
        grille[cy - CY0][cx - CX0] = val


# Les dalles d'abord, le chemin par-dessus (le chemin doit rester lisible)
for (cx, cy) in pave_dalle:
    ecrit(cx, cy, 3)
for (cx, cy) in pave_chemin:
    ecrit(cx, cy, 1)

# Bords : toute cellule d'herbe voisine d'une zone pavee
pave = pave_chemin | pave_dalle
bords = set()
for (cx, cy) in pave:
    for dy in (-2, -1, 0, 1, 2):
        for dx in (-2, -1, 0, 1, 2):
            n = (cx + dx, cy + dy)
            if n not in pave and dans(*n):
                bords.add(n)
for (cx, cy) in bords:
    ecrit(cx, cy, 2)

# --- Comptage ---
from collections import Counter
c = Counter()
for gy in range(H):
    for gx in range(W):
        c[grille[gy][gx]] += 1
noms = {0: "herbe", 1: "chemin", 2: "bord", 3: "dalle"}
print()
for k in sorted(c):
    print("  %-8s %6d cellules" % (noms[k], c[k]))

# --- Ecriture ---
out = []
for gy in range(H):
    out.append("".join(str(v) for v in grille[gy]))

with open(os.path.join(HERE, "level_ground.txt"), "w", encoding="utf-8") as f:
    f.write("%d %d %d %d\n" % (CX0, CY0, W, H))
    f.write("\n".join(out))

print()
print("ecrit : level_ground.txt  (%d x %d, origine cellule %d,%d)" % (W, H, CX0, CY0))
