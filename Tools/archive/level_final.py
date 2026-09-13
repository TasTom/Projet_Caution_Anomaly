"""Niveau complet : trace, autotiling, teinte de corruption, props.

IDEE DIRECTRICE
---------------
Le niveau est contamine par l'anomalie situee au NE. Plus le joueur s'en approche,
plus le sol se teinte de violet et se desseche. C'est un degrade continu calcule
par distance a l'anomalie, applique par teinte sur chaque cellule de la tilemap.

Cela donne :
  - une lecture immediate de la progression (le joueur voit qu'il avance)
  - une tension croissante sans changer les tuiles
  - une carte unique, impossible a obtenir avec un tileset seul

Sorties :
  level_tiles.txt   : la tuile de chaque cellule (G<idx> ou S<idx>)
  level_tint.txt    : la teinte de chaque cellule (r,g,b en 0-255, separes par des virgules)
  level_props.csv   : les decors a poser
  level_points.csv  : les points remarquables (depart, arene, anomalie, PNJ)
"""
import csv
import math
import os
from collections import deque

HERE = os.path.dirname(os.path.abspath(__file__))
OX, OY = 411.5, 281.5

# ============================================================
# 1) GRILLE DE NAVIGATION (obstacles existants : arbres, murs)
# ============================================================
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

rows = list(csv.DictReader(
    open(os.path.join(HERE, "level_data.csv"), newline="", encoding="utf-8"),
    delimiter=";"))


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


def libre_w(wx, wy):
    cx, cy = int(round(wx - WX0)), int(round(wy - WY0))
    return 0 <= cx < GW and 0 <= cy < GH and not bloque[cy][cx]


def nearest_free(wx, wy, rad=24):
    cx, cy = int(round(wx - WX0)), int(round(wy - WY0))
    if libre_w(wx, wy):
        return cx, cy
    for r in range(1, rad):
        for dy in range(-r, r + 1):
            for dx in range(-r, r + 1):
                if 0 <= cx + dx < GW and 0 <= cy + dy < GH and not bloque[cy + dy][cx + dx]:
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
# 2) POINTS REMARQUABLES
# ============================================================
depart = None
pnjs = []
arene = None
for r in rows:
    if r["type"] == "joueur":
        depart = (num(r["x"]), num(r["y"]))
    elif r["type"] == "pnj":
        pnjs.append((num(r["x"]), num(r["y"]), r["nom"]))
    elif r["type"] == "arene":
        arene = (num(r["x"]), num(r["y"]))

# L'anomalie : au-dela de l'arene, vers le NE
anomalie = (arene[0] + 9, arene[1] + 11) if arene else (475, 400)
print("depart    : %s" % (depart,))
print("arene     : %s" % (arene,))
print("anomalie  : %s" % (anomalie,))

# ============================================================
# 3) TRACE DU NIVEAU
# ============================================================
CX0, CY0 = -46, -46
CX1, CY1 = 134, 142
W = CX1 - CX0
H = CY1 - CY0

pave = set()


def disque(cx, cy, rayon):
    for dy in range(-rayon, rayon + 1):
        for dx in range(-rayon, rayon + 1):
            if math.hypot(dx, dy) <= rayon:
                pave.add((cx + dx, cy + dy))


def cellule(p):
    return int(round(p[0] - OX)), int(round(p[1] - OY))


# --- 3a) Avenue principale reliant les stations ---
pnjs.sort(key=lambda s: math.dist(depart, (s[0], s[1])))
waypoints = [depart] + [(p[0], p[1]) for p in pnjs] + ([arene] if arene else [])
chemin = []
for i in range(len(waypoints) - 1):
    seg = bfs(waypoints[i], waypoints[i + 1])
    if seg:
        chemin.extend(seg)

for (wx, wy) in chemin:
    cx, cy = cellule((wx, wy))
    disque(cx, cy, 2)   # 5 cases de large : une vraie avenue

# --- 3b) Places et arenes ---
for (wx, wy, nom) in pnjs:
    cx, cy = cellule((wx, wy))
    disque(cx, cy, 7)

if arene:
    ax, ay = cellule(arene)
    disque(ax, ay, 14)

if depart:
    dx0, dy0 = cellule(depart)
    disque(dx0, dy0, 10)

if anomalie:
    nx, ny = cellule(anomalie)
    disque(nx, ny, 7)

# --- 3c) Salles laterales (le niveau doit recompenser l'exploration) ---
# Chaque salle part de l'avenue et se termine par une petite chambre.
SALLES = []
pts_avenue = [cellule((wx, wy)) for (wx, wy) in chemin]

# Les directions partent de l'avenue vers l'exterieur de la carte pour
# eviter d'empieter sur les zones deja tracees.
# IMPORTANT : les branches sont creusees APRES le lissage morphologique, sinon
# elles se font eroder (elles sont plus fines que l'avenue).
BRANCHES = []
ROOMS = []

for frac, longueur in [
        (0.14, 12), (0.20, 14), (0.28, 11), (0.34, 15),
        (0.42, 12), (0.48, 14), (0.55, 11), (0.62, 15),
        (0.68, 12), (0.76, 14), (0.84, 11), (0.92, 13)]:
    if not pts_avenue:
        break
    base = pts_avenue[int(len(pts_avenue) * frac)]

    # 4 directions axiales seulement : un trace en escalier se ferait trouer
    meilleur = None
    for (dx, dy) in ((-1, 0), (0, -1), (1, 0), (0, 1)):
        branche = []
        for i in range(1, longueur + 1):
            x, y = base[0] + dx * i, base[1] + dy * i
            if not libre_w(OX + x, OY + y):
                break
            for j in (-1, 0, 1):
                if dx == 0:
                    branche.append((x + j, y))
                else:
                    branche.append((x, y + j))
        if len(branche) < longueur * 2:
            continue
        recouvre = sum(1 for (x, y) in branche if (x, y) in pave)
        if recouvre > len(branche) * 0.40:
            continue
        if meilleur is None or len(branche) > len(meilleur[1]):
            meilleur = ((dx, dy), branche)

    if meilleur is None:
        continue
    (dx, dy), branche = meilleur
    BRANCHES.append(branche)

    fin = sorted(branche, key=lambda c: abs(c[0] - base[0]) + abs(c[1] - base[1]))[-1]
    cible = (fin[0] + dx * 2, fin[1] + dy * 2)
    if libre_w(OX + cible[0], OY + cible[1]):
        ROOMS.append(cible)
        SALLES.append(cible)

print("branches laterales : %d" % len(BRANCHES))

# --- 3d) Lissage morphologique (uniquement l'avenue et les places) ---
for _ in range(6):
    a_ajouter = set()
    for (cx, cy) in pave:
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                n = (cx + dx, cy + dy)
                if n in pave:
                    continue
                v = 0
                for b in (-1, 0, 1):
                    for a in (-1, 0, 1):
                        if (n[0] + a, n[1] + b) in pave:
                            v += 1
                if v >= 6:
                    a_ajouter.add(n)
    pave |= a_ajouter

    a_retirer = set()
    for (cx, cy) in pave:
        v = 0
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                if dx == 0 and dy == 0:
                    continue
                if (cx + dx, cy + dy) in pave:
                    v += 1
        if v < 5:
            a_retirer.add((cx, cy))
    pave -= a_retirer

# --- 3e) Creusement des branches et des chambres (apres lissage) ---
for branche in BRANCHES:
    for c in branche:
        pave.add(c)
for (rx, ry) in ROOMS:
    disque(rx, ry, 5)
    # un renfoncement pour casser la forme ronde
    for (ox, oy) in ((5, 0), (-5, 0), (0, 5), (0, -5)):
        if libre_w(OX + rx + ox, OY + ry + oy):
            disque(rx + ox, ry + oy, 3)
            break

print("chambres latérales : %d" % len(ROOMS))

pierre = [[False] * W for _ in range(H)]
for (cx, cy) in pave:
    gx, gy = cx - CX0, cy - CY0
    if 0 <= gx < W and 0 <= gy < H:
        pierre[gy][gx] = True

n_pierre = sum(sum(1 for v in row if v) for row in pierre)
print("cases pavees : %d (%.1f%%)  fenetre %dx%d" % (n_pierre, 100.0 * n_pierre / (W * H), W, H))

# ============================================================
# 4) AUTOTILING
# ============================================================
SOL_PLAT = 9
SOL_CAILLOUX = [4, 12, 14, 20, 28, 30, 37, 38, 39, 40, 42, 46]
BORD_HERBE_EN_HAUT = [36, 37, 38, 39]
BORD_HERBE_EN_BAS = [44, 45, 46, 47]
BORD_HERBE_A_GAUCHE = [34, 42, 50]
BORD_HERBE_A_DROITE = [35, 43, 51]
COIN_HB_D = [52]
COIN_HB_G = [53]
COIN_HD_D = [54]
COIN_HD_G = [55]
HERBE_DOUCE = [1, 2, 4, 6, 8, 10, 16, 18, 21, 24, 26, 28]
HERBE_FLEUR = [12, 13, 14, 15]


def br(x, y, sel=0):
    h = (x + sel * 7919) * 73856093 ^ (y - sel * 104729) * 19349663
    h = (h ^ (h >> 13)) * 1274126177
    return (h ^ (h >> 16)) & 0x7fffffff


def sol(gx, gy):
    if 0 <= gx < W and 0 <= gy < H:
        return pierre[gy][gx]
    return False


tiles = []
for gy in range(H):
    ligne = []
    for gx in range(W):
        if not sol(gx, gy):
            r = br(gx, gy) % 100
            if r < 96:
                ligne.append("G0")
            elif r < 99:
                ligne.append("G%d" % HERBE_DOUCE[br(gx, gy, 1) % len(HERBE_DOUCE)])
            else:
                ligne.append("G%d" % HERBE_FLEUR[br(gx, gy, 2) % len(HERBE_FLEUR)])
            continue

        haut, bas = sol(gx, gy + 1), sol(gx, gy - 1)
        gauche, droite = sol(gx - 1, gy), sol(gx + 1, gy)
        ouv = (1 if haut else 0) + (1 if bas else 0) + (1 if gauche else 0) + (1 if droite else 0)

        if ouv == 4:
            ligne.append("S%d" % (SOL_CAILLOUX[br(gx, gy, 8) % len(SOL_CAILLOUX)]
                                  if br(gx, gy, 4) % 8 == 0 else SOL_PLAT))
        elif ouv == 3:
            if not haut:
                ligne.append("G%d" % BORD_HERBE_EN_HAUT[br(gx, gy, 5) % 4])
            elif not bas:
                ligne.append("G%d" % BORD_HERBE_EN_BAS[br(gx, gy, 5) % 4])
            elif not gauche:
                ligne.append("G%d" % BORD_HERBE_A_GAUCHE[br(gx, gy, 5) % 3])
            else:
                ligne.append("G%d" % BORD_HERBE_A_DROITE[br(gx, gy, 5) % 3])
        elif ouv == 2:
            if (haut and bas) or (gauche and droite):
                ligne.append("S%d" % SOL_PLAT)
            elif bas and droite:
                ligne.append("G%d" % COIN_HB_D[0])
            elif bas and gauche:
                ligne.append("G%d" % COIN_HB_G[0])
            elif haut and droite:
                ligne.append("G%d" % COIN_HD_D[0])
            else:
                ligne.append("G%d" % COIN_HD_G[0])
        else:
            ligne.append("S%d" % SOL_PLAT)
    tiles.append(" ".join(ligne))

with open(os.path.join(HERE, "level_tiles.txt"), "w", encoding="utf-8") as f:
    f.write("%d %d %d %d\n" % (CX0, CY0, W, H))
    f.write("\n".join(tiles))

# ============================================================
# 5) TEINTE DE CORRUPTION
# ============================================================
# Distance a l'anomalie -> facteur de corruption 0 (sain) a 1 (contamine).
# ATTENTION : corruption() recoit des indices de GRILLE, il faut donc ramener
# l'anomalie dans ce repere.
_an = cellule(anomalie)
anx, any_ = _an[0] - CX0, _an[1] - CY0
PORTEE = 120.0   # au-dela, plus aucune corruption
print("anomalie en grille : (%d, %d)" % (anx, any_))

# Palette cible quand la corruption est maximale
CORRUPTION = (0.52, 0.16, 0.72)   # violet profond
DESECHEMENT = (0.72, 0.62, 0.44)  # jaunissement intermediaire


def corruption(gx, gy):
    d = math.hypot(gx - anx, gy - any_)
    t = max(0.0, 1.0 - d / PORTEE)
    return t * t   # courbe quadratique : la corruption reste discrete loin, forte pres


teintes = []
n_corrompues = 0
for gy in range(H):
    ligne = []
    for gx in range(W):
        t = corruption(gx, gy)
        if t < 0.02:
            ligne.append("255,255,255")
            continue
        n_corrompues += 1

        # deux etapes : jaunissement puis violet
        if t < 0.5:
            k = t / 0.5
            r = 1.0 + (DESECHEMENT[0] - 1.0) * k
            g = 1.0 + (DESECHEMENT[1] - 1.0) * k
            b = 1.0 + (DESECHEMENT[2] - 1.0) * k
        else:
            k = (t - 0.5) / 0.5
            r = DESECHEMENT[0] + (CORRUPTION[0] - DESECHEMENT[0]) * k
            g = DESECHEMENT[1] + (CORRUPTION[1] - DESECHEMENT[1]) * k
            b = DESECHEMENT[2] + (CORRUPTION[2] - DESECHEMENT[2]) * k

        # variation organique pour eviter un degrade trop lisse
        bruit = 1.0 + ((br(gx, gy, 9) % 21) - 10) / 100.0
        ligne.append("%d,%d,%d" % (min(255, int(r * 255 * bruit)),
                                   min(255, int(g * 255 * bruit)),
                                   min(255, int(b * 255 * bruit))))
    teintes.append(" ".join(ligne))

with open(os.path.join(HERE, "level_tint.txt"), "w", encoding="utf-8") as f:
    f.write("%d %d %d %d\n" % (CX0, CY0, W, H))
    f.write("\n".join(teintes))

print("cellules teintees : %d (%.1f%%)" % (n_corrompues, 100.0 * n_corrompues / (W * H)))

# ============================================================
# 6) PROPS
# ============================================================
M = "Assets/Assets Market/Pixel Art Top Down - Basic/Prefab/"
PF = {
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
    "cube": M + "Props/PF Props Stone Cube.prefab",
    "autel": M + "Props/PF Props Altar.prefab",
    "arbre1": "Assets/Assets Market/Pixel Art Top Down - Basic/Prefab/Plant/PF Props Tree T1.prefab",
    "arbre2": "Assets/Assets Market/Pixel Art Top Down - Basic/Prefab/Plant/PF Props Tree T2.prefab",
    "souche": M + "Props/PF Props Pot B.prefab",
}


def libre_et_herbe(wx, wy):
    cx, cy = int(round(wx - WX0)), int(round(wy - WY0))
    if not (0 <= cx < GW and 0 <= cy < GH) or bloque[cy][cx]:
        return False
    gx, gy = int(round(wx - OX)) - CX0, int(round(wy - OY)) - CY0
    if not (0 <= gx < W and 0 <= gy < H):
        return False
    return not pierre[gy][gx]


# Parcours des cellules de pierre depuis le depart
cells = set((gx, gy) for gy in range(H) for gx in range(W) if pierre[gy][gx])
dep_cell = cellule(depart)
best = min(cells, key=lambda c: math.dist(c, (dep_cell[0] - CX0, dep_cell[1] - CY0)))
dist = {best: 0.0}
q = deque([best])
while q:
    c = q.popleft()
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        n = (c[0] + dx, c[1] + dy)
        if n in dist or n not in cells:
            continue
        dist[n] = dist[c] + 1.0
        q.append(n)

ordre = sorted(dist, key=lambda k: dist[k])
total = max(1.0, max(dist.values()))

bordure = []
for (gx, gy) in ordre:
    for dy in (-2, -1, 0, 1, 2):
        for dx in (-2, -1, 0, 1, 2):
            n = (gx + dx, gy + dy)
            if n in cells:
                continue
            wx, wy = OX + CX0 + n[0], OY + CY0 + n[1]
            if libre_et_herbe(wx, wy):
                bordure.append((dist[(gx, gy)], n[0], n[1]))

vus = set()
bordure_u = []
for d, gx, gy in sorted(bordure):
    if (gx, gy) in vus:
        continue
    vus.add((gx, gy))
    bordure_u.append((d, gx, gy))

props = []
for i, (d, gx, gy) in enumerate(bordure_u):
    if i % 5 != 0:
        continue
    frac = d / total
    cx = gx + CX0
    cy = gy + CY0
    t = corruption(cx, cy)

    # plus on approche, plus le decor se desseche et devient funeraire
    if t > 0.55:
        typ = ["tombe1", "pilierRune", "cerceuil", "tombe2", "pilier", "statue"][i % 6]
    elif t > 0.3:
        typ = ["pilierRune", "buisson3", "lanterne", "tombe3", "brique"][i % 5]
    elif frac < 0.1:
        typ = ["tonneau", "caisse", "coffre", "pot", "brique"][i % 5]
    elif frac < 0.3:
        typ = ["buisson1", "panneau", "buisson2", "arbre1"][i % 4]
    else:
        typ = ["buisson2", "lanterne", "arbre2", "buisson3", "banc"][i % 5]

    props.append((PF[typ], OX + cx, OY + cy))

# Lanternes autour des PNJ
for (wx, wy, nom) in pnjs:
    pose = 0
    for rayon in (5, 6, 7):
        for ang in range(0, 360, 30):
            a = math.radians(ang)
            px, py = wx + rayon * math.cos(a), wy + rayon * math.sin(a)
            if libre_et_herbe(px, py):
                props.append((PF["lanterne"], px, py))
                pose += 1
                break
        if pose >= 2:
            break

# Puits au campement
for rayon in (8, 9, 10):
    for ang in range(0, 360, 20):
        a = math.radians(ang)
        px, py = depart[0] + rayon * math.cos(a), depart[1] + rayon * math.sin(a)
        if libre_et_herbe(px, py):
            props.append((PF["puits"], px, py))
            break
    break

# Autel au centre de l'arene
if arene:
    props.append((PF["autel"], arene[0], arene[1] + 5))
    # cercle de piliers autour
    for ang in range(0, 360, 45):
        a = math.radians(ang)
        px, py = arene[0] + 9 * math.cos(a), arene[1] + 9 * math.sin(a)
        if libre_et_herbe(px, py):
            props.append((PF["pilierRune"], px, py))

# Autour de l'anomalie : monolithes brisees
for ang in range(0, 360, 60):
    a = math.radians(ang)
    px, py = anomalie[0] + 6 * math.cos(a), anomalie[1] + 6 * math.sin(a)
    if libre_et_herbe(px, py):
        props.append((PF["pilier"], px, py))

with open(os.path.join(HERE, "level_props.csv"), "w", newline="", encoding="utf-8") as f:
    w = csv.writer(f, delimiter=";")
    w.writerow(["prefab", "x", "y"])
    for p, x, y in props:
        w.writerow([p, "%.2f" % x, "%.2f" % y])

print("props : %d" % len(props))

# ============================================================
# 7) POINTS REMARQUABLES
# ============================================================
with open(os.path.join(HERE, "level_points.csv"), "w", newline="", encoding="utf-8") as f:
    w = csv.writer(f, delimiter=";")
    w.writerow(["type", "x", "y", "info"])
    w.writerow(["depart", "%.2f" % depart[0], "%.2f" % depart[1], ""])
    w.writerow(["arene", "%.2f" % arene[0], "%.2f" % arene[1], ""])
    w.writerow(["anomalie", "%.2f" % anomalie[0], "%.2f" % anomalie[1], ""])
    for (wx, wy, nom) in pnjs:
        w.writerow(["pnj", "%.2f" % wx, "%.2f" % wy, nom])
    for (cx, cy) in SALLES:
        w.writerow(["salle", "%.2f" % (OX + cx), "%.2f" % (OY + cy), ""])
print()
print("=== FICHIERS ECRITS ===")
print("  level_tiles.txt  (%dx%d)" % (W, H))
print("  level_tint.txt   (corruption depuis l'anomalie)")
print("  level_props.csv  (%d decors)" % len(props))
print("  level_points.csv (%d salles + points cles)" % len(SALLES))
