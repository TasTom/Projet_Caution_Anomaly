"""Genere le niveau avec AUTOTILING : chaque cellule recoit une tuile precise.

Decodage du tileset (mesure par tile_profile.py) :
  Les tuiles 32-63 sont des tuiles de PIERRE avec de l'herbe qui deborde d'un cote.
    36-39 : herbe en BAS  -> a poser quand la case du dessous est de l'herbe
    44-47 : herbe en HAUT -> case du dessus en herbe
    34/42/50 : herbe a GAUCHE -> case de gauche en herbe
    35/43/51 : herbe a DROITE
    52 : herbe bas+droite   53 : herbe bas+gauche
    54 : herbe haut+droite  55 : herbe haut+gauche
    32/33/40/41/48/49 : pleines (interieur)

  Stone Ground fournit 37 tuiles pleines pour varier l'interieur.

Sortie : level_tiles.txt, une ligne par rangee, un index de tuile par cellule.
"""
import csv
import math
import os
from collections import deque

HERE = os.path.dirname(os.path.abspath(__file__))
OX, OY = 411.5, 281.5

# ============================================================
# GRILLE DE NAVIGATION (obstacles a respecter)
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


def nearest_free(wx, wy, rad=22):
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
# TRACE DU NIVEAU
# ============================================================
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

# --- Etendue : on elargit vers le sud et l'ouest pour un niveau plus grand ---
CX0, CY0 = -46, -46
CX1, CY1 = 132, 138
W = CX1 - CX0
H = CY1 - CY0

# "pierre" = case pavee. On construit d'abord un masque bool.
pave = set()

# 1) Avenue principale : chemin de 3 cases le long du parcours
stations.sort(key=lambda s: math.dist(depart, (s[0], s[1])))
waypoints = [depart] + [(s[0], s[1]) for s in stations] + ([arene] if arene else [])

chemin = []
for i in range(len(waypoints) - 1):
    seg = bfs(waypoints[i], waypoints[i + 1])
    if seg:
        chemin.extend(seg)

for (wx, wy) in chemin:
    cx, cy = int(round(wx - OX)), int(round(wy - OY))
    for dy in range(-2, 3):
        for dx in range(-2, 3):
            if abs(dx) + abs(dy) <= 3:
                pave.add((cx + dx, cy + dy))

# 2) Places : disque de pierre autour de chaque PNJ et de l'arene
for (wx, wy, nom) in stations:
    cx, cy = int(round(wx - OX)), int(round(wy - OY))
    for dy in range(-6, 7):
        for dx in range(-6, 7):
            if math.hypot(dx, dy) <= 6:
                pave.add((cx + dx, cy + dy))

if arene:
    ax, ay = int(round(arene[0] - OX)), int(round(arene[1] - OY))
    for dy in range(-13, 14):
        for dx in range(-13, 14):
            if math.hypot(dx, dy) <= 12:
                pave.add((ax + dx, ay + dy))

# 3) Amenagements secondaires (le niveau doit vivre)
#    - place de depart elargie
if depart:
    dx0, dy0 = int(round(depart[0] - OX)), int(round(depart[1] - OY))
    for dy in range(-8, 9):
        for dx in range(-8, 9):
            if math.hypot(dx, dy) <= 8:
                pave.add((dx0 + dx, dy0 + dy))

#    - bras lateraux : petits chemins qui partent de l'avenue vers des recoins
def bras(depuis, direction, longueur):
    cx, cy = int(round(depuis[0] - OX)), int(round(depuis[1] - OY))
    dx, dy = direction
    for i in range(longueur):
        x, y = cx + dx * i, cy + dy * i
        if not libre_w(OX + x, OY + y):
            return
        for j in (-1, 0, 1):
            if dx == 0:
                pave.add((x + j, y))
            else:
                pave.add((x, y + j))


# Chercher des points sur l'avenue pour greffer des bras
pts_avenue = []
for (wx, wy) in chemin:
    pts_avenue.append((int(round(wx - OX)), int(round(wy - OY))))

for frac, direction in [(0.18, (-1, 0)), (0.30, (1, 0)), (0.52, (-1, 0)), (0.68, (1, 0)), (0.88, (-1, 0))]:
    if not pts_avenue:
        break
    p = pts_avenue[int(len(pts_avenue) * frac)]
    bras((OX + p[0], OY + p[1]), direction, 9)

# ============================================================
# LISSAGE MORPHOLOGIQUE
# ============================================================
# Le trace brut est tres decoupe. On comble les encoches puis on retire les pointes,
# ce qui donne un contour propre comme dans un niveau dessine a la main.
for _ in range(6):
    # fermeture : une case avec au moins 6 voisins paves (sur 8) devient pavee
    a_ajouter = set()
    for (cx, cy) in pave:
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                n = (cx + dx, cy + dy)
                if n in pave:
                    continue
                voisins = 0
                for dy2 in (-1, 0, 1):
                    for dx2 in (-1, 0, 1):
                        if (n[0] + dx2, n[1] + dy2) in pave:
                            voisins += 1
                if voisins >= 6:
                    a_ajouter.add(n)
    pave |= a_ajouter

    # ouverture stricte : on retire toute case qui n'a pas au moins 5 voisins.
    # C'est ce qui supprime les petits plots qui depassaient du contour.
    a_retirer = set()
    for (cx, cy) in pave:
        voisins = 0
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                if dx == 0 and dy == 0:
                    continue
                if (cx + dx, cy + dy) in pave:
                    voisins += 1
        if voisins < 5:
            a_retirer.add((cx, cy))
    pave -= a_retirer

# --- Masque final dans la fenetre de sortie ---
pierre = [[False] * W for _ in range(H)]
for (cx, cy) in pave:
    gx, gy = cx - CX0, cy - CY0
    if 0 <= gx < W and 0 <= gy < H:
        pierre[gy][gx] = True

n_pierre = sum(sum(1 for v in row if v) for row in pierre)
print("cases pavees : %d  (%.1f%% de la zone)" % (n_pierre, 100.0 * n_pierre / (W * H)))
print("fenetre : %dx%d  origine cellule (%d,%d)" % (W, H, CX0, CY0))

# ============================================================
# AUTOTILING
# ============================================================
# Tuiles de sol Stone Ground.
# Verifie par repetition 4x4 (seamless_test.py) :
#   - 9 est parfaitement plate -> base
#   - 4, 12, 14, 20, 28, 30, 37, 38, 39, 40, 42, 46, 58 ont des cailloux, sans ligne de bord
#   - 1, 6, 52, 56, 57 ONT une ligne de bord -> EXCLUES (elles dessinaient une grille)
SOL_PLAT = 9
SOL_CAILLOUX = [4, 12, 14, 20, 28, 30, 37, 38, 39, 40, 42, 46]

# Tuiles de bord : (indices) selon le cote ou l'herbe deborde DANS la tuile.
# Mesure : 'haut=0' signifie qu'il n'y a pas de pierre sur le bord haut de la tuile,
# donc de l'herbe. La tuile s'utilise quand le VOISIN de ce cote est de l'herbe.
BORD_HERBE_EN_HAUT = [36, 37, 38, 39]    # herbe sur le bord haut  -> voisin du haut = herbe
BORD_HERBE_EN_BAS = [44, 45, 46, 47]     # herbe sur le bord bas   -> voisin du bas = herbe
BORD_HERBE_A_GAUCHE = [34, 42, 50]       # herbe a gauche          -> voisin de gauche = herbe
BORD_HERBE_A_DROITE = [35, 43, 51]       # herbe a droite          -> voisin de droite = herbe
COIN_HERBE_BAS_DROITE = [52]             # herbe en bas + a droite
COIN_HERBE_BAS_GAUCHE = [53]             # herbe en bas + a gauche
COIN_HERBE_HAUT_DROITE = [54]            # herbe en haut + a droite
COIN_HERBE_HAUT_GAUCHE = [55]            # herbe en haut + a gauche

# Herbe pure (0-31) : 0 = unie, le reste = decals
HERBE_UNIE = 0
# Decals doux uniquement : les tuiles 19 et 27 (terre) formaient un mouchetis disgracieux.
HERBE_DOUCE = [1, 2, 4, 6, 8, 10, 16, 18, 21, 24, 26, 28]
HERBE_FLEUR = [12, 13, 14, 15]


def hash2(x, y, sel=0):
    h = (x + sel * 7919) * 73856093 ^ (y - sel * 104729) * 19349663
    h = (h ^ (h >> 13)) * 1274126177
    return (h ^ (h >> 16)) & 0x7fffffff


def sol(gx, gy):
    """La case est-elle pavee ? (hors fenetre = herbe)"""
    if 0 <= gx < W and 0 <= gy < H:
        return pierre[gy][gx]
    return False


# Encodage : on ecrit "S<idx>" pour Stone Ground, "G<idx>" pour l'herbe
entete = []
corps = []

for gy in range(H):
    ligne = []
    for gx in range(W):
        if not pierre[gy][gx]:
            # --- HERBE ---
            # 96% unie : les decals sont rares pour eviter l'effet mouchetis.
            r = hash2(gx, gy) % 100
            if r < 96:
                ligne.append("G0")
            elif r < 99:
                ligne.append("G%d" % HERBE_DOUCE[hash2(gx, gy, 1) % len(HERBE_DOUCE)])
            else:
                ligne.append("G%d" % HERBE_FLEUR[hash2(gx, gy, 2) % len(HERBE_FLEUR)])
            continue

        # --- PIERRE : choisir la tuile selon les voisins ---
        haut = sol(gx, gy + 1)
        bas = sol(gx, gy - 1)
        gauche = sol(gx - 1, gy)
        droite = sol(gx + 1, gy)

        ouvert = 0
        if haut: ouvert += 1
        if bas: ouvert += 1
        if gauche: ouvert += 1
        if droite: ouvert += 1

        if ouvert == 4:
            # interieur : base plate, cailloux epars (1 case sur 8)
            if hash2(gx, gy, 4) % 8 == 0:
                ligne.append("S%d" % SOL_CAILLOUX[hash2(gx, gy, 8) % len(SOL_CAILLOUX)])
            else:
                ligne.append("S%d" % SOL_PLAT)
        elif ouvert == 3:
            # un cote ferme -> herbe de ce cote
            if not haut:
                ligne.append("G%d" % BORD_HERBE_EN_HAUT[hash2(gx, gy, 5) % len(BORD_HERBE_EN_HAUT)])
            elif not bas:
                ligne.append("G%d" % BORD_HERBE_EN_BAS[hash2(gx, gy, 5) % len(BORD_HERBE_EN_BAS)])
            elif not gauche:
                ligne.append("G%d" % BORD_HERBE_A_GAUCHE[hash2(gx, gy, 5) % len(BORD_HERBE_A_GAUCHE)])
            else:
                ligne.append("G%d" % BORD_HERBE_A_DROITE[hash2(gx, gy, 5) % len(BORD_HERBE_A_DROITE)])
        elif ouvert == 2:
            # deux cotes fermes : coins ou bande
            if haut and bas:
                ligne.append("S%d" % SOL_PLAT)   # bande verticale
            elif gauche and droite:
                ligne.append("S%d" % SOL_PLAT)   # bande horizontale
            elif bas and droite:
                ligne.append("G%d" % COIN_HERBE_HAUT_GAUCHE[0])      # herbe en haut+gauche
            elif bas and gauche:
                ligne.append("G%d" % COIN_HERBE_HAUT_DROITE[0])      # herbe en haut+droite
            elif haut and droite:
                ligne.append("G%d" % COIN_HERBE_BAS_GAUCHE[0])       # herbe en bas+gauche
            else:
                ligne.append("G%d" % COIN_HERBE_BAS_DROITE[0])       # herbe en bas+droite
        else:
            # un seul cote ouvert : extremite d'un bras
            ligne.append("S%d" % SOL_PLAT)

    corps.append(" ".join(ligne))

with open(os.path.join(HERE, "level_tiles.txt"), "w", encoding="utf-8") as f:
    f.write("%d %d %d %d\n" % (CX0, CY0, W, H))
    f.write("\n".join(corps))

print("ecrit : level_tiles.txt")

# --- Statistiques ---
from collections import Counter
c = Counter()
bords = Counter()
for ligne in corps:
    for tok in ligne.split():
        c[tok[0]] += 1
        if tok[0] == "G" and int(tok[1:]) >= 32:
            bords[int(tok[1:])] += 1
print("  pierre : %d   herbe : %d" % (c["S"], c["G"]))
print("  tuiles de bord utilisees : %d" % sum(bords.values()))
for k in sorted(bords):
    print("     G%-3d x%d" % (k, bords[k]))


