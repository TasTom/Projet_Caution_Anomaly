"""Choisit les tuiles de bord et de coin a partir des profils MESURES.

Regles :
  - base pierre  : centre pierre, aucun bord d'herbe, coins pierre
  - bord         : centre pierre, herbe sur UN bord, les deux coins de ce bord herbe
  - coin         : centre pierre, herbe sur DEUX bords adjacents

On ecrit tuiles_choisies.json, consomme ensuite par la generation du niveau.
"""
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
with open(os.path.join(HERE, "tuiles.json"), encoding="utf-8") as f:
    tuiles = json.load(f)

pierre = {n: d for n, d in tuiles.items() if d["atlas"] == "stone"}
herbe = {n: d for n, d in tuiles.items() if d["atlas"] == "grass"}

print("=== table des tuiles PIERRE (%d) ===" % len(pierre))
print("%-30s %6s %6s %6s %6s | %5s %5s %5s %5s" % (
    "tuile", "haut", "bas", "gauche", "droite", "chg", "chd", "cbg", "cbd"))
tri = sorted(pierre, key=lambda n: int(n.rsplit("_", 1)[1]))
for n in tri:
    p = pierre[n]["profil"]
    print("%-30s %6.2f %6.2f %6.2f %6.2f | %5.2f %5.2f %5.2f %5.2f" % (
        n, p["haut"], p["bas"], p["gauche"], p["droite"],
        p["coin_hg"], p["coin_hd"], p["coin_bg"], p["coin_bd"]))


def herbe_sur(p, seuil=0.30):
    """Liste des bords ou l'on trouve de l'herbe (proportion de pierre faible)."""
    b = []
    if p["haut"] < seuil: b.append("haut")
    if p["bas"] < seuil: b.append("bas")
    if p["gauche"] < seuil: b.append("gauche")
    if p["droite"] < seuil: b.append("droite")
    return b


# ---------------------------------------------------------------- base
# La base : le moins d'herbe possible partout.
base = None
meilleur = 99
for n, d in pierre.items():
    p = d["profil"]
    score = max(p["haut"], p["bas"], p["gauche"], p["droite"])
    if score < meilleur:
        meilleur = score
        base = n
print()
print("base pierre : %s (bord max %.2f, centre %.2f)" % (base, meilleur, pierre[base]["profil"]["centre"]))

# ---------------------------------------------------------------- bords
bords = {}
for n, d in pierre.items():
    if n == base:
        continue
    p = d["profil"]
    liste = herbe_sur(p)
    if len(liste) != 1:
        continue
    b = liste[0]
    # le bord oppose doit etre bien plein
    oppose = {"haut": "bas", "bas": "haut", "gauche": "droite", "droite": "gauche"}[b]
    if p[oppose] < 0.85:
        continue
    bords.setdefault(b, []).append((p[b], n))
for b in bords:
    bords[b].sort()

print()
print("=== bords disponibles ===")
for b in ("haut", "bas", "gauche", "droite"):
    l = bords.get(b, [])
    print("  herbe en %-7s : %d tuiles -> %s" % (b, len(l), ", ".join("%s(%.2f)" % (n.rsplit("_", 1)[1], v) for v, n in l[:6])))

# ---------------------------------------------------------------- coins
coins = {}
for n, d in pierre.items():
    p = d["profil"]
    liste = herbe_sur(p)
    if len(liste) != 2:
        continue
    a, b = liste
    if (a, b) in (("haut", "bas"), ("bas", "haut"), ("gauche", "droite"), ("droite", "gauche")):
        continue   # bande, pas un coin
    coins.setdefault(tuple(sorted(liste)), []).append((max(p[a], p[b]), n))

print()
print("=== coins disponibles ===")
for c in sorted(coins):
    l = sorted(coins[c])
    print("  herbe en %-13s : %d tuiles -> %s" % ("+".join(c), len(l),
                                                  ", ".join(n.rsplit("_", 1)[1] for _, n in l[:6])))

# ---------------------------------------------------------------- herbe pleine
pleines = []
for n, d in herbe.items():
    p = d["profil"]
    if p["centre"] < 0.05 and max(p["haut"], p["bas"], p["gauche"], p["droite"]) < 0.10:
        pleines.append(n)
print()
print("herbe pleine (%d) : %s" % (len(pleines), ", ".join(pleines[:10])))

# La plus simple : celle dont le nom a le plus petit indice sans suffixe de famille
simples = [n for n in pleines if n.startswith("TX Tileset Grass ") and "_" not in n]
print("herbe pleine simple : %s" % (sorted(simples)[:6],))

choix = {
    "base_pierre": base,
    "base_herbe": sorted(simples)[0] if simples else (pleines[0] if pleines else None),
    "bords": {b: [n for _, n in l] for b, l in bords.items()},
    "coins": {",".join(c): [n for _, n in l] for c, l in coins.items()},
    "herbe_decors": sorted([n for n in pleines])[:16],
}
with open(os.path.join(HERE, "tuiles_choisies.json"), "w", encoding="utf-8") as f:
    json.dump(choix, f, indent=1, ensure_ascii=False)
print()
print("-> tuiles_choisies.json")
print("   base herbe : %s" % choix["base_herbe"])
