"""Genere le parcours complet du tutoriel le long du nouveau trace.

Chaque etape a un texte de consigne et une position sur le chemin.
Le texte est ecrit en majuscules sans accents (police pixel ThaleahFat).
"""
import csv
import math
import os
from collections import deque

HERE = os.path.dirname(os.path.abspath(__file__))
OX, OY = 411.5, 281.5

with open(os.path.join(HERE, "level_tiles.txt"), encoding="utf-8") as f:
    ent = f.readline().split()
    CX0, CY0, W, H = (int(v) for v in ent)
    lignes = [l.split() for l in f]

pierre = [[(t[0] == "S") for t in ligne] for ligne in lignes]
print("plan %dx%d origine (%d,%d)" % (W, H, CX0, CY0))

rows = list(csv.DictReader(open(os.path.join(HERE, "level_data.csv"), newline="", encoding="utf-8"), delimiter=";"))


def num(s):
    return float(s.replace(",", "."))


depart = None
for r in rows:
    if r["type"] == "joueur":
        depart = (num(r["x"]), num(r["y"]))

# --- Parcours : BFS sur les cellules de pierre depuis le depart ---
cells = set((gx, gy) for gy in range(H) for gx in range(W) if pierre[gy][gx])
dep_cell = (int(round(depart[0] - OX)) - CX0, int(round(depart[1] - OY)) - CY0)
best = min(cells, key=lambda c: math.dist(c, dep_cell))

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
total = max(dist.values())
print("parcours : %d cellules, longueur %.0f" % (len(ordre), total))


def at(frac):
    cible = total * frac
    precedent = ordre[0]
    for c in ordre:
        if dist[c] >= cible:
            return c
        precedent = c
    return ordre[-1]


# ============================================================
# ETAPES DU TUTORIEL
# ============================================================
# (fraction, identifiant, texte)
ETAPES = [
    (0.02, "01_deplacement",
     "Z Q S D POUR TE DEPLACER"),
    (0.07, "02_attaquer",
     "CLIC GAUCHE POUR FRAPPER"),
    (0.12, "03_degats",
     "LES CREATURES TE REPOUSSENT AU CONTACT"),
    (0.18, "04_esquive",
     "ESPACE POUR ESQUIVER\nTU ES INVULNERABLE UN INSTANT"),
    (0.24, "05_cooldown",
     "L'ESQUIVE A UN TEMPS DE RECUPERATION\nGARDE-LA POUR LE BON MOMENT"),
    (0.30, "06_experience",
     "TUER TE FAIT GAGNER DE L'EXPERIENCE"),
    (0.36, "07_niveau",
     "CHAQUE NIVEAU AUGMENTE TES DEGATS ET TA VIE"),
    (0.42, "08_vie",
     "TA VIE EST EN BAS DE L'ECRAN\nELLE SE RECHARGE AU NIVEAU SUIVANT"),
    (0.48, "09_pause",
     "ECHAP POUR METTRE LE JEU EN PAUSE"),
    (0.54, "10_parler",
     "APPUIE SUR E PRES DES VILLAGEOIS\nPOUR LEUR PARLER"),
    (0.60, "11_soin",
     "REPRENDS TON SOUFFLE\nLA ROUTE EST ENCORE LONGUE"),
    (0.68, "12_danger",
     "LES GROS DEVORENT\nESQUIVE LEURS CHARGES"),
    (0.76, "13_approche",
     "LA PIERRE DEVIENT VIOLETTE\nQUELQUE CHOSE VIT ICI"),
    (0.83, "14_ruines",
     "CES TOMBES SONT ANCIENNES\nLES VILLAGEOIS N'ONT PAS OSE ALLER PLUS LOIN"),
    (0.90, "15_anomalie",
     "TU SENS LA SOURCE\nELLE EST TOUT PRES"),
    (0.96, "16_arene",
     "DEUX GARDIENS VEILLENT SUR LA SOURCE"),
]

sortie = []
for frac, nom, texte in ETAPES:
    c = at(frac)
    sortie.append((nom, OX + CX0 + c[0], OY + CY0 + c[1], texte))

print()
print("=== ETAPES DU TUTORIEL ===")
for nom, x, y, texte in sortie:
    print("  %-16s (%.0f, %.0f)  %s" % (nom, x, y, texte.replace("\n", " / ")[:48]))

with open(os.path.join(HERE, "level_tuto_etapes.csv"), "w", newline="", encoding="utf-8") as f:
    w = csv.writer(f, delimiter=";")
    w.writerow(["id", "x", "y", "texte"])
    for nom, x, y, texte in sortie:
        w.writerow([nom, "%.2f" % x, "%.2f" % y, texte.replace("\n", "\\n")])

print()
print("ecrit : level_tuto_etapes.csv (%d etapes)" % len(sortie))
