"""Implante les props le long du nouveau trace autotile.

Le plan de reference est level_tiles.txt : une case 'S' = pierre, 'G' = herbe.
Les props sont poses sur l'HERBE, en bordure du pave, pour ne jamais bloquer
le passage.

Repartition narrative le long du parcours :
  campement -> foret -> approche -> ruines -> arene
"""
import csv
import math
import os
from collections import deque

HERE = os.path.dirname(os.path.abspath(__file__))
OX, OY = 411.5, 281.5

# --- Plan ---
with open(os.path.join(HERE, "level_tiles.txt"), encoding="utf-8") as f:
    ent = f.readline().split()
    CX0, CY0, W, H = (int(v) for v in ent)
    lignes = [l.split() for l in f]

pierre = [[(t[0] == "S") for t in ligne] for ligne in lignes]
print("plan : %dx%d  origine (%d,%d)" % (W, H, CX0, CY0))


def est_pierre(gx, gy):
    if 0 <= gx < W and 0 <= gy < H:
        return pierre[gy][gx]
    return False


# --- Grille d'obstacles (arbres, murs) ---
GW, GH = 170, 185
WX0, WY0 = 375, 235
with open(os.path.join(HERE, "level_murs.txt"), encoding="utf-8") as f:
    murs = [l.rstrip("\n") for l in f]

bloque = [[False] * GW for _ in range(GH)]


def wmark(wx, wy):
    cx, cy = int(round(wx - WX0)), int(round(wy - WY0))
    if 0 <= cx < GW and 0 <= cy < GH:
        bloque[cy][cx] = True


for ri, line in enumerate(murs):
    wy = 281 + (len(murs) - 1 - ri)
    for ci, ch in enumerate(line):
        if ch == "#":
            wmark(409 + ci, wy)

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


def libre_et_herbe(wx, wy):
    """La case est-elle de l'herbe sans obstacle ?"""
    cx, cy = int(round(wx - WX0)), int(round(wy - WY0))
    if not (0 <= cx < GW and 0 <= cy < GH) or bloque[cy][cx]:
        return False
    gx, gy = int(round(wx - OX)) - CX0, int(round(wy - OY)) - CY0
    if not (0 <= gx < W and 0 <= gy < H):
        return False
    return not pierre[gy][gx]


# --- Points de reference ---
depart = None
stations = []
arene = None
for r in rows:
    if r["type"] == "joueur":
        depart = (num(r["x"]), num(r["y"]))
    elif r["type"] == "pnj":
        stations.append((num(r["x"]), num(r["y"]), r["nom"]))
    elif r["type"] == "arene":
        arene = (num(r["x"]), num(r["y"]))

# --- Parcours : BFS sur les cellules de pierre ---
cells = [(gx, gy) for gy in range(H) for gx in range(W) if pierre[gy][gx]]
dep_cell = (int(round(depart[0] - OX)) - CX0, int(round(depart[1] - OY)) - CY0)

dist = {}
q = deque()
best = min(cells, key=lambda c: math.dist(c, dep_cell))
dist[best] = 0
q.append(best)
while q:
    c = q.popleft()
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        n = (c[0] + dx, c[1] + dy)
        if n in dist or not est_pierre(*n):
            continue
        dist[n] = dist[c] + 1
        q.append(n)

ordre = sorted(dist, key=lambda k: dist[k])
total = float(max(1, max(dist.values())))
print("cellules de pierre atteintes : %d / %d" % (len(ordre), len(cells)))

# --- Prefabs ---
M = "Assets/Assets Market/Pixel Art Top Down - Basic/Prefab/"
PREFABS = {
    "tonneau": M + "Props/PF Props Barrel.prefab",
    "caisse": M + "Props/PF Props Crate.prefab",
    "coffre": M + "Props/PF Props Chest.prefab",
    "pot": M + "Props/PF Props Pot A.prefab",
    "puits": M + "Props/PF Props Well.prefab",
    "panneau": M + "Props/PF Props Road Sign E.prefab",
    "buisson1": M + "Plant/PF Props Bush T1.prefab",
    "buisson2": M + "Plant/PF Props Bush T3.prefab",
    "buisson3": M + "Plant/PF Props Bush T5.prefab",
    "lanterne": M + "Props/PF Props Stone Lantern.prefab",
    "pilier": M + "Props/PF Props Pillar.prefab",
    "pilierRune": M + "Props/PF Props Rune Pillar X2.prefab",
    "tombe1": M + "Props/PF Props Gravestone A.prefab",
    "tombe2": M + "Props/PF Props Gravestone B.prefab",
    "tombe3": M + "Props/PF Props Gravestone C.prefab",
    "cerceuil": M + "Props/PF Props Stone Coffin V.prefab",
    "banc": M + "Props/PF Props Stone Bench S.prefab",
    "statue": M + "Props/PF Props Statue.prefab",
    "brique": M + "Props/PF Props Brick T1.prefab",
    "autel": M + "Props/PF Props Altar.prefab",
}

# --- Bordure du pave ---
bordure = []
for (gx, gy) in ordre:
    for dy in (-2, -1, 0, 1, 2):
        for dx in (-2, -1, 0, 1, 2):
            n = (gx + dx, gy + dy)
            if est_pierre(*n):
                continue
            wx = OX + CX0 + n[0]
            wy = OY + CY0 + n[1]
            if libre_et_herbe(wx, wy):
                bordure.append((dist[(gx, gy)], n[0], n[1]))

vus = set()
bordure_u = []
for d, gx, gy in sorted(bordure):
    if (gx, gy) in vus:
        continue
    vus.add((gx, gy))
    bordure_u.append((d, gx, gy))

print("cases de bordure libres : %d" % len(bordure_u))

props = []
for i, (d, gx, gy) in enumerate(bordure_u):
    if i % 6 != 0:
        continue
    frac = d / total
    if frac < 0.08:
        typ = ["tonneau", "caisse", "coffre", "pot", "brique"][i % 5]
    elif frac < 0.20:
        typ = ["buisson1", "panneau", "buisson2", "buisson3"][i % 4]
    elif frac < 0.38:
        typ = ["buisson2", "lanterne", "buisson1", "buisson3"][i % 4]
    elif frac < 0.56:
        typ = ["lanterne", "buisson3", "pot", "buisson1"][i % 4]
    elif frac < 0.72:
        typ = ["lanterne", "pilierRune", "buisson2", "tombe1"][i % 4]
    elif frac < 0.88:
        typ = ["tombe1", "tombe2", "pilierRune", "tombe3"][i % 4]
    else:
        typ = ["cerceuil", "statue", "pilier", "tombe2"][i % 4]

    props.append((PREFABS[typ], OX + CX0 + gx, OY + CY0 + gy))

# --- Lanternes autour de chaque station ---
for (wx, wy, nom) in stations:
    pose = 0
    for rayon in (5, 6, 7, 8):
        for ang in range(0, 360, 30):
            a = math.radians(ang)
            px = wx + rayon * math.cos(a)
            py = wy + rayon * math.sin(a)
            if libre_et_herbe(px, py):
                props.append((PREFABS["lanterne"], px, py))
                pose += 1
                break
        if pose >= 2:
            break

# Puits au campement
for rayon in (7, 8, 9, 10):
    for ang in range(0, 360, 20):
        a = math.radians(ang)
        px = depart[0] + rayon * math.cos(a)
        py = depart[1] + rayon * math.sin(a)
        if libre_et_herbe(px, py):
            props.append((PREFABS["puits"], px, py))
            break
    break

# Autel dans l'arene
if arene:
    props.append((PREFABS["autel"], arene[0], arene[1] + 6))

# --- Recapitulatif ---
from collections import Counter
c2 = Counter(os.path.basename(p).replace("PF Props ", "").replace(".prefab", "") for p, _, _ in props)
print()
print("props poses : %d" % len(props))
for k, v in sorted(c2.items()):
    print("   %-14s %d" % (k, v))

with open(os.path.join(HERE, "level_props.csv"), "w", newline="", encoding="utf-8") as f:
    w = csv.writer(f, delimiter=";")
    w.writerow(["prefab", "x", "y"])
    for p, x, y in props:
        w.writerow([p, "%.2f" % x, "%.2f" % y])

print()
print("ecrit : level_props.csv")
