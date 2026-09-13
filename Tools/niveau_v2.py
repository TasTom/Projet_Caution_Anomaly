"""Genere le niveau a partir des tuiles REELLEMENT mesurees.

Format de sortie (level_tiles.txt) :
    #CX0 CY0 LARGEUR HAUTEUR
    #0=Assets/.../tuile_a.asset
    #1=Assets/.../tuile_b.asset
    ... puis une grille d'indices, une ligne par gy

Les indices renvoient a la legende, ce qui evite toute ambiguite de nom.
"""
import csv
import json
import math
import os
from collections import deque

HERE = os.path.dirname(os.path.abspath(__file__))
OX, OY = 411.5, 281.5

TUILE = json.load(open(os.path.join(HERE, "tuiles.json"), encoding="utf-8"))


def chemin_asset(nom):
    return TUILE[nom]["chemin"]


# ============================================================
# Tuiles de bord : indices MESURES depuis tuiles.json + tuiles_qualite.json
# ============================================================
# La base doit etre SANS COUTURE et SANS LISERE : mesure (tuiles_qualite.json)
#   Stone Ground_31 : lisere 0.957, couture 0.96  <- la meilleure pierre
#   Stone Ground_29 : lisere 0.977, couture 4.82  <- variante acceptable
#   Stone Ground_0  : couture 57   -> dessine une grille, a proscrire
BASE_PIERRE_VARIANTES = ["TX Tileset Stone Ground_31", "TX Tileset Stone Ground_29"]
BASE_PIERRE = BASE_PIERRE_VARIANTES[0]

# herbe en HAUT / BAS / GAUCHE / DROITE (mesure : le bord nomme est en herbe)
BORD = {
    "haut":   ["TX Tileset Stone Ground_4", "TX Tileset Stone Ground_5",
               "TX Tileset Stone Ground_17", "TX Tileset Stone Ground_34",
               "TX Tileset Stone Ground_36"],
    "bas":    ["TX Tileset Stone Ground_1", "TX Tileset Stone Ground_12",
               "TX Tileset Stone Ground_13", "TX Tileset Stone Ground_44",
               "TX Tileset Stone Ground_48"],
    "gauche": ["TX Tileset Stone Ground_6", "TX Tileset Stone Ground_10",
               "TX Tileset Stone Ground_14", "TX Tileset Stone Ground_37",
               "TX Tileset Stone Ground_40"],
    "droite": ["TX Tileset Stone Ground_7", "TX Tileset Stone Ground_8",
               "TX Tileset Stone Ground_15", "TX Tileset Stone Ground_38",
               "TX Tileset Stone Ground_42"],
}
COIN = {
    ("bas", "gauche"):   ["TX Tileset Stone Ground_43", "TX Tileset Stone Ground_47"],
    ("bas", "droite"):   ["TX Tileset Stone Ground_45", "TX Tileset Stone Ground_49"],
    ("haut", "gauche"):  ["TX Tileset Stone Ground_33"],
    ("haut", "droite"):  ["TX Tileset Stone Ground_35"],
}

# L'herbe : uniquement les tuiles MESUREES sans couture (couture <= 0.7).
# Melanger des verts differents dessinait un patchwork visible.
HERBE_SIMPLE = ["TX Tileset Grass_54", "TX Tileset Grass_36", "TX Tileset Grass_37",
                "TX Tileset Grass_39", "TX Tileset Grass_38", "TX Tileset Grass_55"]
HERBE_SIMPLE = [n for n in HERBE_SIMPLE if n in TUILE]
print("tuiles d'herbe sans couture retenues : %d -> %s" % (len(HERBE_SIMPLE), HERBE_SIMPLE))
if not HERBE_SIMPLE:
    raise SystemExit("aucune tuile d'herbe sans couture")

# Decalques d'herbe rares : on n'en garde que de tres proches de la base.
HERBE_DECORS = [n for n in ("TX Tileset Grass_50", "TX Tileset Grass_51", "TX Tileset Grass_42",
                            "TX Tileset Grass_35", "TX Tileset Grass_34")
                if n in TUILE]

# ============================================================
# Trace (identique a la version precedente, validee visuellement)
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

anomalie = (arene[0] + 9, arene[1] + 11) if arene else (475, 400)

# Fenetre de sol. Elle doit couvrir TOUT ce que le joueur peut atteindre, sinon
# on voit le vide au bord de la carte. L'arene etant au nord-est, on deborde
# largement de ce cote.
CX0, CY0, CX1, CY1 = -52, -52, 162, 176
W, H = CX1 - CX0, CY1 - CY0

pave = set()


def disque(cx, cy, rayon):
    for dy in range(-rayon, rayon + 1):
        for dx in range(-rayon, rayon + 1):
            if math.hypot(dx, dy) <= rayon:
                pave.add((cx + dx, cy + dy))


def cellule(p):
    return int(round(p[0] - OX)), int(round(p[1] - OY))


pnjs.sort(key=lambda s: math.dist(depart, (s[0], s[1])))
waypoints = [depart] + [(p[0], p[1]) for p in pnjs] + ([arene] if arene else [])
chemin = []
for i in range(len(waypoints) - 1):
    seg = bfs(waypoints[i], waypoints[i + 1])
    if seg:
        chemin.extend(seg)

for (wx, wy) in chemin:
    cx, cy = cellule((wx, wy))
    disque(cx, cy, 2)

for (wx, wy, nom) in pnjs:
    disque(cellule((wx, wy))[0], cellule((wx, wy))[1], 7)
if arene:
    disque(cellule(arene)[0], cellule(arene)[1], 14)
if depart:
    disque(cellule(depart)[0], cellule(depart)[1], 10)
if anomalie:
    disque(cellule(anomalie)[0], cellule(anomalie)[1], 7)

BRANCHES, ROOMS, SALLES = [], [], []
pts_avenue = [cellule((wx, wy)) for (wx, wy) in chemin]
for frac, longueur in [(0.14, 12), (0.20, 14), (0.28, 11), (0.34, 15), (0.42, 12), (0.48, 14),
                       (0.55, 11), (0.62, 15), (0.68, 12), (0.76, 14), (0.84, 11), (0.92, 13)]:
    if not pts_avenue:
        break
    base = pts_avenue[int(len(pts_avenue) * frac)]
    meilleur = None
    for (dx, dy) in ((-1, 0), (0, -1), (1, 0), (0, 1)):
        branche = []
        for i in range(1, longueur + 1):
            x, y = base[0] + dx * i, base[1] + dy * i
            if not libre_w(OX + x, OY + y):
                break
            for j in (-1, 0, 1):
                branche.append((x + j, y) if dx == 0 else (x, y + j))
        if len(branche) < longueur * 2:
            continue
        recouvre = sum(1 for c in branche if c in pave)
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

# lissage
for _ in range(6):
    aj = set()
    for (cx, cy) in pave:
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                n = (cx + dx, cy + dy)
                if n in pave:
                    continue
                v = sum(1 for b in (-1, 0, 1) for a in (-1, 0, 1) if (n[0] + a, n[1] + b) in pave)
                if v >= 6:
                    aj.add(n)
    pave |= aj
    ret = set()
    for (cx, cy) in pave:
        v = sum(1 for dy in (-1, 0, 1) for dx in (-1, 0, 1)
                if not (dx == 0 and dy == 0) and (cx + dx, cy + dy) in pave)
        if v < 5:
            ret.add((cx, cy))
    pave -= ret

for branche in BRANCHES:
    for c in branche:
        pave.add(c)
for (rx, ry) in ROOMS:
    disque(rx, ry, 5)
    for (ox, oy) in ((5, 0), (-5, 0), (0, 5), (0, -5)):
        if libre_w(OX + rx + ox, OY + ry + oy):
            disque(rx + ox, ry + oy, 3)
            break

pierre = [[False] * W for _ in range(H)]
for (cx, cy) in pave:
    gx, gy = cx - CX0, cy - CY0
    if 0 <= gx < W and 0 <= gy < H:
        pierre[gy][gx] = True
print("cases pavees : %d" % sum(sum(1 for v in r if v) for r in pierre))


def br(x, y, sel=0):
    h = (x + sel * 7919) * 73856093 ^ (y - sel * 104729) * 19349663
    h = (h ^ (h >> 13)) * 1274126177
    return (h ^ (h >> 16)) & 0x7fffffff


def sol(gx, gy):
    if 0 <= gx < W and 0 <= gy < H:
        return pierre[gy][gx]
    return False


# ============================================================
# Autotiling avec les vrais indices
# ============================================================
grille = []
for gy in range(H):
    ligne = []
    for gx in range(W):
        if not sol(gx, gy):
            # herbe : quasi toujours la base, de rares decalques a peine differents
            r = br(gx, gy) % 100
            if r < 94:
                ligne.append(HERBE_SIMPLE[br(gx, gy, 3) % len(HERBE_SIMPLE)])
            else:
                ligne.append(HERBE_DECORS[br(gx, gy, 5) % len(HERBE_DECORS)])
            continue

        haut, bas = sol(gx, gy + 1), sol(gx, gy - 1)
        gauche, droite = sol(gx - 1, gy), sol(gx + 1, gy)

        bords_herbe = []
        if not haut: bords_herbe.append("haut")
        if not bas: bords_herbe.append("bas")
        if not gauche: bords_herbe.append("gauche")
        if not droite: bords_herbe.append("droite")

        if len(bords_herbe) == 0:
            ligne.append(BASE_PIERRE_VARIANTES[br(gx, gy, 21) % len(BASE_PIERRE_VARIANTES)]
                         if br(gx, gy, 4) % 5 == 0 else BASE_PIERRE)
        elif len(bords_herbe) == 1:
            b = bords_herbe[0]
            ligne.append(BORD[b][br(gx, gy, 7) % len(BORD[b])])
        elif len(bords_herbe) == 2:
            cle = tuple(sorted(bords_herbe))
            if cle in COIN:
                ligne.append(COIN[cle][br(gx, gy, 9) % len(COIN[cle])])
            else:
                # deux bords opposes : on prend un des deux
                b = bords_herbe[br(gx, gy, 11) % 2]
                ligne.append(BORD[b][br(gx, gy, 13) % len(BORD[b])])
        else:
            # trois bords ou plus : un coin parmi ceux disponibles
            dispo = [c for c in COIN if c[0] in bords_herbe and c[1] in bords_herbe]
            if dispo:
                cle = dispo[br(gx, gy, 15) % len(dispo)]
                ligne.append(COIN[cle][br(gx, gy, 17) % len(COIN[cle])])
            else:
                ligne.append(BORD[bords_herbe[0]][br(gx, gy, 19) % len(BORD[bords_herbe[0]])])
    grille.append(ligne)

# ============================================================
# Ecriture avec legende
# ============================================================
legendes = []
index = {}
for ligne in grille:
    for n in ligne:
        if n not in index:
            index[n] = len(legendes)
            legendes.append(n)

with open(os.path.join(HERE, "level_tiles.txt"), "w", encoding="utf-8") as f:
    f.write("# %d %d %d %d\n" % (CX0, CY0, W, H))
    for i, n in enumerate(legendes):
        f.write("#%d=%s\n" % (i, chemin_asset(n)))
    for ligne in grille:
        f.write(" ".join(str(index[n]) for n in ligne) + "\n")

print("tuiles distinctes utilisees : %d" % len(legendes))
for n in sorted(legendes):
    print("   " + n)

# ============================================================
# Teinte de corruption
# ============================================================
# Regle apprise : une teinte qui MULTIPLIE par des valeurs sombres ecrase la
# luminance et transforme le sol en marais rougeatre. On decale donc la TEINTE
# en gardant la luminosite : le maximum reste clair, simplement violet.
_an = cellule(anomalie)
anx, any_ = _an[0] - CX0, _an[1] - CY0
PORTEE = 62.0
CORRUPTION = (0.74, 0.54, 1.06)    # violet franc, luminance preservee
DESECHEMENT = (0.99, 0.93, 0.78)   # jaunissement a peine sensible


def corruption(gx, gy):
    d = math.hypot(gx - anx, gy - any_)
    t = max(0.0, 1.0 - d / PORTEE)
    return t * t


teintes = 0
with open(os.path.join(HERE, "level_tint.txt"), "w", encoding="utf-8") as f:
    f.write("# %d %d %d %d\n" % (CX0, CY0, W, H))
    for gy in range(H):
        ligne = []
        for gx in range(W):
            t = corruption(gx, gy)
            if t < 0.02:
                ligne.append("255,255,255")
                continue
            teintes += 1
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
            bruit = 1.0 + ((br(gx, gy, 23) % 21) - 10) / 100.0
            ligne.append("%d,%d,%d" % (min(255, int(r * 255 * bruit)),
                                       min(255, int(g * 255 * bruit)),
                                       min(255, int(b * 255 * bruit))))
        f.write(" ".join(ligne) + "\n")
print("cellules teintees : %d" % teintes)

# les points remarquables (reutilises par Unity)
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
print("-> level_tiles.txt, level_tint.txt, level_points.csv")
