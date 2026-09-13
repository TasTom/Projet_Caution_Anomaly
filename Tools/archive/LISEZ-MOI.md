# archive/ — anciens générateurs de niveau

Ces deux scripts **ne doivent plus être exécutés**. Ils sont conservés comme
référence de lecture, conformément à `CLAUDE.md` §5 (« les fichiers de `Tools/`
restent en lecture seule, comme référence du niveau actuel »).

## Pourquoi ils sont ici

Ils écrivent `level_tiles.txt` dans un format que `Assets/Editor/LevelBuilder.cs`
ne sait pas lire :

- la ligne de bornes n'est **pas** préfixée par `#` ;
- la grille contient des **noms symboliques** (`G3`, `S12`) au lieu d'indices
  renumérotés, et aucune légende `#0=Assets/...` n'est écrite.

`LevelBuilder` range donc la ligne de bornes dans la grille — puisqu'elle ne
commence pas par `#` — ne trouve aucune entête, et s'arrête sur
`entete de bornes illisible`, **sans toucher la scène**.

`level_final.py` fait le même défaut pour `level_tint.txt`.

## Ce que le déplacement neutralise, et pourquoi c'est vérifié

Les deux scripts résolvent leurs chemins par
`HERE = os.path.dirname(os.path.abspath(__file__))` : **tout ce qu'ils lisent et
tout ce qu'ils écrivent suit l'emplacement du script**. Dans `Tools/archive/`,
ils ne trouvent plus leurs entrées — `level_murs.txt` et `level_data.csv` sont
restés dans `Tools/` — et échouent au premier `open`, **avant la moindre
écriture**.

Vérifié le 2026-09-13 : les deux sortent en `FileNotFoundError` sur
`Tools/archive/level_murs.txt`, et le md5 de `Tools/level_tiles.txt` est
identique avant et après exécution (`d380cab1ac4342d8bbd2cdc2a7504510`).

## Le format attendu, et qui le produit

```
# CX0 CY0 LARGEUR HAUTEUR
#0=Assets/.../tuile.asset
12 12 5 5 ...
```

C'est **`Tools/niveau_v2.py`** qui produit ce format — c'est le générateur
courant, resté à la racine de `Tools/`.

## Si l'un de ces scripts devait vraiment être relancé

Le déplacer d'abord à côté de ses entrées, et **sauvegarder `Tools/level_tiles.txt`
et `Tools/level_tint.txt` avant** : c'est précisément l'écrasement de ces deux
fichiers que ce dossier existe pour empêcher.
