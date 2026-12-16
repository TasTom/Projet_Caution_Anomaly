# CHANTIER TILEMAP — document de reprise

> Écrit le **2026-09-19** à la fin d'une session qui a construit le générateur de forêt.
> **Ce document sert à reprendre le chantier dans une nouvelle session.** Il dit ce qui est
> fait, ce qui est mesuré, ce qui reste ouvert, et surtout **où sont les pièges** — ceux
> dans lesquels je suis tombé.
>
> Il ne remplace pas `CLAUDE.md` (règles de travail, architecture, dette) ni `LORE.md`
> (le lore). Il couvre **le chantier de la tilemap et rien d'autre**.
>
> **À supprimer quand le chantier est terminé** et que ce qu'il contient est passé dans
> `CLAUDE.md`.

---

## 1. La demande, et où elle en est

**Demande d'origine** : « Enfaite je veux que tu fasses vraiment la tile map stp » — générer
la tilemap du tuto avec **les outils Unity**, pas avec le pipeline Python (abandonné,
`CLAUDE.md` §5).

**Dernière instruction de l'auteur** : « reprends tout comme toi tu le penses que c'est le
meiux l'objecif est d'avoir une scene professionnelle avecle meilleur rendu possible stp »
→ **autorité de décision complète** sur les questions ouvertes, l'objectif étant le rendu.

**État** : le plan est généré et posé, la forêt et le camp sont plantés en prefabs, le sol
est écrit, **le bord du sentier est réglé (§4)**, **la forêt s'affiche enfin** et
**l'ancien décor a été retiré de la scène** — 8 037 objets. Voir §4bis, qui est le compte
rendu de la session du 2026-09-19 et qui remplace §4.

---

## 2. Ce qui est en place, et qui marche

### Les quatre fichiers du chantier

Trois générateurs, séparés par métier — c'est volontaire, et c'est ce qui a permis de
trouver les défauts un par un :

| Fichier | Rôle |
|---|---|
| `Assets/Editor/GenerateurForet.cs` | décide **ce qu'est chaque cellule** (le plan) |
| `Assets/Editor/PoseDesBords.cs` | décide **quelle tuile représente chaque cellule** |
| `Assets/Editor/PoserLaForet.cs` | **écrit dans la scène** (tuiles + prefabs) |

Et deux sondes de diagnostic, qui ne modifient rien :

| Fichier | Rôle |
|---|---|
| `Assets/Editor/LectureTuiles.cs` | lire les pixels d'une tuile **correctement** (voir §5) |
| `Assets/Editor/SonderLesTuiles.cs` | mesurer les bords réels des tuiles du pack |
| `Assets/Editor/SonderAlpha.cs` | mesurer la forme réelle (opaque / transparent) |

### Le plan (`GenerateurForet`)

`TAILLE = 150`, `GRAINE = 20260914`, `DEMI_CAMP = 11`, `LARGEUR_SENTIER = 4`.
Camp à `(75, 14)`, village à `(75, 144)`.

Cinq passes, dans cet ordre : fond d'herbe → forêt (190 grappes + 22 clairières + pourtour
en mur) → **les gardes d'abord, puis le chemin qui passe par eux** → le camp → les traces.

L'ordre de la passe 2 est le fond du sujet : « éliminer les ennemis sur le passage pour que
le camp et nous puissions rejoindre le village ». Un garde qu'on peut contourner ne garde
rien — donc le chemin est **contraint** de traverser chaque point de garde, il n'est pas
cherché « au plus court ».

Dernier relevé du plan : `7010 Mur, 13390 Herbe, 416 Fleurie, 144 Corrompu, 1459 Pierre,
81 Enceinte` sur 22 500 cellules.

### Le vocabulaire — et pourquoi `Enceinte` existe

`Nature` a 7 valeurs : `Herbe`, `Fleurie`, `Pierre`, `Mur`, `Corrompu`, `Vide`, `Enceinte`.

**`Enceinte` a été ajoutée** quand l'auteur a tranché « le camp se construit avec les
prefabs du pack ». Sans cette valeur, l'enceinte du camp était `Mur` comme la forêt, et la
passe de pose y aurait **planté des arbres**. C'est un mur qui se bâtit en piliers et en
briques, pas en arbres — le plan n'a pas besoin de savoir avec quoi, mais la pose si.

### La pose (`PoserLaForet`)

Dernier relevé, **259 ms** :

- 22 500 cellules posées, **0 sans tuile**, 91 tuiles de sol distinctes ;
- **1 909 arbres + 448 buissons** (3/3 prefabs d'arbre, 6/6 de buisson) ;
- camp : `piliers=3 briques=3 mobilier=14 porte=1`, porte posée en **(75, 25)**, 81 éléments
  d'enceinte, 18 meubles.

Les arbres sont des **prefabs** (`PF Props Tree T1/T2/T3`, `PF Props Bush T1`…`T6`), pas des
tuiles. Ils sont dans des **sous-dossiers** (`Plant/`, `Props/`, `Player/`) — voir §5.

---

## 3. Les décisions de l'auteur, à ne pas rouvrir

| Sujet | Décision |
|---|---|
| Forme de la forêt | Camp au sud, **pas d'anomalie, juste des traces**, carte assez complexe |
| But du tuto | Rejoindre le village (autre scène, plus tard) |
| Taille | **150 × 150**, extensible |
| Anomalie | **« Que des traces, l'objet disparaît »** |
| Village | « On quitte le camp vers le village » |
| Ennemis | « Générer le chemin pour passer par les gardes » |
| Forêt | Prefabs du pack (3 arbres + transformation) — ComfyUI proposé, **non retenu** |
| Camp | Prefabs du pack (piliers, briques, puits…) |
| Ressenti de combat | Joué et validé le 2026-09-13 |
| Input System | Lectures directes, « Both » — voir `CLAUDE.md` §5 |

---

## 4. LE POINT BLOQUANT — le bord du sentier

**C'est ici qu'il faut reprendre.** Le reste est utilisable tel quel.

### Le défaut

Le sol du camp est **un damier chaotique**. `PoseDesBords.ChoisirTuile` traite encore les
50 pièces de pierre comme du remplissage interchangeable :

```csharp
case GenerateurForet.Nature.Pierre:
    // Provisoire : on retablit le tirage uniforme le temps de sonder les
    // tuiles. PieceDePierre remplacera cette ligne des que la table des
    // bords sera mesuree — pas devinee.
    return VarianteAuHasard(pierre, rng);
```

Chaque pièce porte ses propres arêtes marquées, semées au hasard au milieu du camp. C'est
**exactement le défaut que `PoseDesBords` existe pour éviter**.

### Ce que la mesure a établi — et qui ferme les deux portes

J'ai cherché la table « tel bord est ouvert → telle pièce ». **Elle n'existe pas.**

**Hypothèse 1 — le pack découperait ses tuiles par transparence.** *Fausse.*
Mesuré : `Stone Ground_0` → **1018/1024 pixels opaques (99 %)**, `_1` → 1024/1024, `_2` →
1018/1024. Les rares trous sont des **chanfreins de 6 px dans un coin** (`_0` en haut à
gauche, `_2` en haut à droite). Aucune pièce ne laisse voir la couche inférieure. Donc
**aucune bordure ne peut se dessiner par transparence**.

**Hypothèse 2 — un bord serait « fermé » quand il porte un trait de joint sombre.** *Fausse
aussi, et c'est la mesure qui l'a dit.* Les 50 pièces sortaient toutes fermées sur les
quatre côtés, ce qui n'a aucun sens pour une planche d'auto-tile. En lisant les arêtes pixel
par pixel :

```
Stone Ground_0    haut[################################] bas[#.-.............................]
                  gauche[################################] droite[...............................#]
Stone Ground_11   haut[#-...........................--#] bas[#-...........................--#]
                  gauche[################################] droite[################################]
Stone Ground_9    haut[................................] bas[................................]
                  gauche[................................] droite[................................]
```

**Le joint trace le RECTANGLE DE LA VIGNETTE, pas une frontière de terrain.** Les pièces du
haut de la planche (0-7, 24-27, 39-44) ont le joint en haut *et* en bas ; celles du bas
l'ont en haut *et* à gauche ; `_11` et `_38` sur les quatre ; `_9` sur aucun. Ce sont
**50 vignettes pleines de maçonnerie**, pas une planche d'auto-tile.

### Les trois sorties possibles — à faire trancher

Le défaut est certain ; **sa réparation prend plusieurs formes défendables, donc la forme se
demande** (règle de `CLAUDE.md` §2).

1. **Tirage uniforme assumé** parmi les 50 pièces pleines. Le moins cher. Le défaut : la
   trame de joints devient visible et régulière sur de grandes surfaces — c'est le damier
   actuel, en moins violent.
2. **Rule Tile native** (`UnityEngine.Tilemaps.RuleTile`), sur une tilemap secondaire.
   C'est l'outil natif vers lequel `CLAUDE.md` §5 dit d'aller (« ce qu'il fait doit passer
   par les outils natifs d'Unity : Tilemap, palettes de tuiles, Rule Tiles »). Mais **la
   rule tile a besoin de pièces de bord** — or il n'y en a pas → il faudrait **fabriquer**
   les pièces (teinter, découper, ou composer depuis plusieurs tuiles).
3. **Bâtir le bord en prefabs** — `PF Props Stone T1`…`T7` existent et **ne sont pas
   utilisés**. C'est une vraie piste, non explorée.

> **Ne pas écrire `PieceDePierre` avant que l'auteur ait tranché.** Écrire la table des
> bords avant de savoir sous quelle forme le bord existe, c'est reproduire l'erreur qui a
> coûté la première version du niveau.

---

## 4bis. RÉSOLU — le bord du sentier, et deux défauts plus gros que lui

> Session du 2026-09-19. **Ce paragraphe remplace §4**, qui proposait trois sorties là où
> la mesure en a imposé une quatrième. À lire avant §4, qui n'est gardé que comme trace du
> raisonnement.

### 4bis.1 La mesure qui a tout tranché

Le blocage venait d'une **erreur de méthode**, pas d'un manque d'information. Les trois
sondes existantes (`SonderAlpha`, `SonderLesTuiles`) regardaient chaque pièce **isolément** :
« cette tuile est-elle pleine ? ». Or une planche de tuiles n'est pas une collection de
pièces isolées, c'est une **image découpée**. La question qui tranche est géométrique.

`SonderPlanchePierre` (nouveau) projette les `textureRect` des 50 pièces sur la grille de la
planche. Résultat, sans ambiguïté :

```
planche 256x256, grille 8x8, 50 cellules fournies sur 64

  7  01234567          y7  ########
  6  89ABCDEF          y6  ########
  5  GHIJKLMN          y5  ########
  4  OPQRS.T.          y4  #####.#.
  3  .....UVW          y3  ...#####
  2  XYZ...#.          y2  ###...#.
  1  #.#.####          y1  #.#.####
  0  ###.####          y0  ###.####
```

**Les 50 pièces forment un ARRANGEMENT de grandes dalles** sur un canevas transparent — pas
un jeu de remplissage, et pas une planche d'auto-tile. Les poser une à une revient à
découper l'arrangement en morceaux et à les rebattre : **c'est le damier du camp, expliqué.**

Et l'hypothèse « aucune bordure n'existe » de §4 tombe aussi : elle avait été conclue sur
`_0`, `_1`, `_2` — trois pièces qui tombent **toutes dans la bande pleine du haut**. Un
échantillon qui ne couvre pas le cas qu'on veut conclure.

### 4bis.2 La décision, et pourquoi

**Le sol minéral se dessine avec la planche d'HERBE, pas avec celle de pierre.** Table
mesurée (`SonderPlanchePierre.RapportFormesBordsHerbe`), classifieur validé par un
histogramme de saturation **parfaitement bimodal** (0,0-0,2 pierre / 0,7-0,8 herbe, rien
entre les deux) :

| Rôle | Pièces |
|---|---|
| remplissage | `TG Pavement 0..4` — pleines, mesurées |
| bord est / ouest | `TG_34,42,50` / `TG_35,43,51,59` |
| bord nord / sud | `TG_44..47` / `TG_36..39` |
| coins NO / NE / SO / SE | `TG_52` / `TG_53,58` / `TG_54` / `TG_55` |
| trois quartiers | `TG_60` / `TG_61` |
| trouée d'herbe | `TG_62,63` |

**Et la logique du pack apparaît alors** : les 24 pièces de bord s'appellent `TX Tileset
**Grass**_*` et non `Stone` parce que **le bord se dessine SUR L'HERBE**. Le sentier ne
borde pas sa pierre : il mord sur la pelouse. C'est ce qui explique aussi pourquoi
`PoseDesBords` avait déjà un `PieceDeBordHerbe` — la bonne piste était là, avec la mauvaise
table.

**La planche de pierre ne sert plus au sol.** Elle reste chargée et documentée : elle est
peut-être une décoration de place, un jour.

### 4bis.3 Le défaut n°2 — la forêt ne s'affichait pas du tout

**2 357 arbres, 6 623 sprites, présents, actifs, correctement dessinés — et rigoureusement
invisibles.** Les prefabs du pack déclarent une couche de tri par un **nom** qui n'existe
pas dans ce projet ; Unity retombe sur `Default`, **valeur 0**. Le sol est sur `Sol`,
**valeur 1**. La comparaison se fait sur la valeur : **le sol passait devant les arbres.**

Corrigé par `PoserLaForet.ForcerLaCoucheDeTri` — forêt sur `Mur` (2), camp sur `Props` (3).

> **Ce qu'il faut en retenir** : « les arbres ne s'affichent pas » a fait chercher une cause
> de *rendu* pendant des heures — teinte, shader, matériau, post-traitement, compression,
> import — alors que la cause était un **ordre**. Un objet peut être parfaitement dessiné et
> ne pas se voir : il suffit qu'il soit dessiné trop tôt.

### 4bis.4 Le défaut n°3 — l'ancien décor était encore là, et c'est lui qui était violet

Le document le disait déjà (§5, piège n°9) : *« les arbres violets […] c'était l'ancien
monde »*. **L'erreur a été refaite.** Quatre captures ont accusé tour à tour le
post-traitement, le shader du pack, le matériau et l'import — tous innocentés par une
mesure. La réponse est venue d'une sonde de trois lignes, `SonderArbres.QuiEstLa` :

> À (78,5 ; 75), au milieu de la carte : **6 sprites**, dont **5 appartiennent à la racine
> `Canvas`** — l'ancien décor — et tirent leur art de
> `Assets/TileSheet/Props/Arbre_buisson/`, un dossier de **recoloration violette**. La forêt
> générée n'y était pour rien.

`NettoyerLeMonde` a retiré **8 037 objets** (racine du monde : 8 202 → 165 descendants) :
`PropsSolide` (7 533), `Decors` (468), `Tilemap decor solide` (30), `Props` (4), `TX Bush_5`.
Suppression **annulable** (`Undo.DestroyObjectImmediate`), et par **liste de retrait** — une
première version raisonnait par liste de conservation et aurait supprimé la caméra, le
joueur, les trois sources audio et le plan de champ de vision.

### 4bis.5 Le défaut n°4 — le voile rouge de `PostFX` tournait dans l'éditeur

Comparaison chiffrée de deux captures du même cadre, avec et sans post-traitement :

| Point | sans FX | avec FX |
|---|---|---|
| herbe | (82, 85, 16) | (127, **66**, 22) |
| arbre | (99, 101, 24) | (112, **91**, **0**) |
| fond hors carte | (20, 18, 28) | (**94**, 0, 23) |

Rouge en hausse, vert et bleu écrasés : la signature exacte de `_DamageColor`
(0,75 ; 0,05 ; 0,12). **`PostFX` porte `[ExecuteAlways]`**, donc `Update` tourne dans
l'éditeur ; `PlayerHealth` n'y est jamais initialisé, `currentHealth` vaut 0, et le voile
« vie basse » se déclenche **à pleine puissance en permanence**. Corrigé par une sortie
anticipée quand `!Application.isPlaying`.

> **Le rendu n'était pas faux : il était faux DANS L'ÉDITEUR, et seulement là.**

Au passage : la vignette du shader appelait `smoothstep(edge0, edge1, x)` avec
`edge0 > edge1` — **comportement indéfini**. Corrigé aussi, même si le calcul s'est révélé
symétrique et donc sans effet visible.

### 4bis.7 Le défaut n°5 — la scène n'était pas jouable, et rien ne le disait

Le plus grave de la session, trouvé après les quatre autres, et il rendait tout le reste
théorique.

La carte occupe les cellules **(0,0) à (150,150)**, à l'origine du monde. Le joueur, les
24 mobs et les 7 PNJ avaient été placés pour l'**ancien** monde, autour de (409, 281) —
celui qui venait d'être retiré de la scène. Personne ne les avait déplacés avec la carte.

| Objet | Avant | |
|---|---|---|
| `Player` | (409, 281) | hors carte |
| 24 mobs | (416–480, 287–401) | **0 sur 24** dans la carte |
| 2 boss | (465–480, 397) | hors carte |
| 7 PNJ | (405–470, 276–372) | **0 sur 7** |

**Le jeu ne démarrait pas « dans un décor vide » : il démarrait 400 unités à côté.** Aucune
capture ne le montrait — la caméra cadrait le camp, le camp était beau, et le joueur était
hors champ. C'est la même leçon que §4bis.4, appliquée une fois de plus.

#### Le manque structurel que ça a révélé

`GenerateurForet` calculait **quatre points de garde** depuis le début — c'est même sa raison
d'être, « générer le chemin pour passer par les gardes » — puis **les jetait**. Les trois
passes les avaient en main, personne d'autre ne pouvait les lire. Rien ne pouvait donc poser
un mob dessus.

Ils sont désormais exposés (`GenerateurForet.Gardes`, `.Chemin`, `.Camp`, `.Village`), et le
rapport du plan les imprime avec leur position sur le trajet :

```
camp    : (75, 14)      village : (75, 144)      sentier : 205 pas
gardes  : 4
  1. (58, 40)    pas  45 / 204   (22 %)
  2. (80, 66)    pas  97 / 204   (48 %)
  3. (91, 92)    pas 132 / 204   (65 %)
  4. (83, 118)   pas 169 / 204   (83 %)
```

#### Le placement (décisions de l'auteur)

`PlacerLeMonde.PlacerTout()` — joueur au **centre du camp**, PNJ en **anneau dans le camp**,
mobs **6 par point de garde**, boss sur le **dernier garde**.

La répartition par type donne une montée en difficulté :

| Garde | Composition |
|---|---|
| 1 (58, 40) | 4 slimes + 2 chomps |
| 2 (80, 66) | 2 slimes + 4 chomps |
| 3 (91, 92) | 1 slime + 5 chomps |
| 4 (83, 118) | 1 slime + 3 chomps + **les 2 boss** |

> **Un anneau et pas un semis, pour une raison qui n'est pas esthétique.** Sept PNJ dans un
> camp de 23 unités avec des rayons d'interaction de 2,7 — et **6,6 pour le Sage** — et
> `NpcDialogue.Talk()` est appelé par **chaque** PNJ à portée qui voit la touche. Deux zones
> qui se chevauchent, et ce sont **deux conversations qui s'ouvrent dans la même frame**.
> Sur un anneau de rayon 9, deux voisins sont à `2 × 9 × sin(180/7) = 7,8` unités : plus que
> le rayon du Sage. Le chevauchement n'est pas une gêne, c'était un bug.

**Résultat mesuré** : `SonderPlacement` ne trouve plus **aucun** objet hors carte — joueur,
24 mobs, 2 boss, 7 PNJ, caméra et `ArenaTrigger` (déplacé au dernier garde, avec les boss).

### 4bis.8 Ce qui a été vérifié, et comment

- **Les colliders** : `Foret_Arbres` en porte **1 983**, `Camp_Enceinte` **100**, la racine
  du monde **75**. Le `Tilemap` du sol n'en a **aucun, et c'est correct** — c'est le sol
  marchable. **L'item « ajouter `TilemapCollider2D` + `CompositeCollider2D` » de §6 est une
  erreur de diagnostic** : il bloquerait tout le niveau. Il datait de l'ancien plan, où les
  murs étaient une tilemap « solide ».
- **Le rendu** : carte entière, camp large, massif d'arbres, avec et sans post-traitement.
  Captures dans `Tools/vues/`.
- **La scène est sauvegardée.**

### 4bis.9 L'outillage laissé en place

| Fichier | Rôle |
|---|---|
| `SonderPlanchePierre` | carte d'une planche, alpha, luminance, nomenclature, PNG zoomé, formes |
| `SonderArbres` | qui est à un point donné, pourquoi un objet est invisible, pixels d'un sprite, colliders |
| `SonderPostFX` | paramètres de l'effet, simulation de l'étalonnage, réimport du shader |
| `SonderPlacement` | les objets de jeu sont-ils dans la carte, détail des effets de plein monde |
| `NettoyerLeMonde` | liste l'arbre du monde, retire l'ancien décor (annulable) |
| `PlacerLeMonde` | place joueur, PNJ, mobs, caméra, arène dans la carte |
| `CaptureVues` | recadré sur la nouvelle carte, points d'entrée par vue et par garde |

---

## 5. LES PIÈGES — à lire avant de toucher au code

### Les quatre pièges de la session du 2026-09-19

**n°11 — Une capture ne dit pas où elle regarde.** C'est la leçon de §4bis.4, et elle a
coûté la session entière. Avant d'accuser un rendu, demander à l'éditeur **ce qui se trouve
au point qu'on regarde** (`SonderArbres.QuiEstLa`). Une forme violette peut être un arbre de
la forêt, le décor d'un monde abandonné, ou un objet témoin qui ne s'est jamais dessiné —
les trois se ressemblent exactement.

**n°12 — Un objet parfaitement dessiné peut être invisible.** Le sol sur `Sol` (valeur 1),
les arbres sur `Default` (valeur 0) : la comparaison se fait sur la **valeur**, pas sur
l'ordre du code. 2 357 arbres ont passé le chantier sous le gazon (§4bis.3).

**n°13 — `[ExecuteAlways]` avec un état non initialisé.** `PostFX` portait
`[ExecuteAlways]` et lisait `PlayerHealth.currentHealth` : 0 dans l'éditeur, donc voile
rouge à pleine puissance en permanence (§4bis.5). **Un composant qui tourne dans l'éditeur
doit savoir ce qu'il fait quand le jeu ne tourne pas.**

**n°14 — Un shader modifié de l'extérieur n'est pas recompilé par `Refresh()`.** Le cache
de shaders garde la version compilée. Après toute modification d'un `.shader`, appeler
`SonderPostFX.Reimporter()` — sinon on capture avec le shader d'avant et on croit que le
correctif n'a pas marché. **C'est le même piège que le rechargement de domaine des scripts
(n°6), appliqué aux shaders.**

**n°15 — Une table de bord devinée coûte plus cher que pas de table du tout.**
`IndexDeBord` rangeait les 24 pièces « dans l'ordre logique des bords ». Le pack ne
numérote pas dans cet ordre. Les 24 pièces ont dû être relues **pixel par pixel** pour que
la table devienne vraie. **Une table qu'on ne peut pas relire est une table qu'on ne peut
que constater fausse.**

**n°16 — `Undo.DestroyObjectImmediate`, jamais `Object.DestroyImmediate`, pour un
nettoyage en masse.** 8 037 objets supprimés sans retour possible sur une scène de 1,36 M de
lignes, c'est un pari. Et **une liste de retrait vaut mieux qu'une liste de conservation** :
la première se trompe en laissant en place, la seconde en effaçant. La première version de
`NettoyerLeMonde` aurait supprimé la caméra, le joueur et les musiques.

### Piège n°1 — `0.262f.ToString()` rend `"0,262"` (locale française)

L'`eval` du CLI formate en **français**. `ToString("0.000")` rend `0,262` malgré tout.
J'ai perdu du temps à lire `"coinBG=0,262 | bordG=0,262"` comme un **couple** `(0, 262)`
alors que c'était un séparateur décimal.

**Faire** : `System.Math.Round(...)` puis `.Replace(",", ".")`, ou n'extraire que le premier
chiffre comme caractère.

### Piège n°2 — `GetPixel` sur une texture non lisible ne dit pas la vérité

Le pack livre ses textures **non lisibles** et en **DXT5**. Trois conséquences, toutes
silencieuses :

- non lisible → la lecture rend du gris (ou lève selon le chemin) — **jamais** une erreur
  exploitable ;
- **DXT5 détruit les bandes de 1 px** : une arête mesurée 0,26 en DXT5 mesure 0,36 en non
  compressé, et les créneaux de maçonnerie disparaissent purement et simplement ;
- **la même planche est importée DEUX FOIS** dans le projet —
  `Assets/Assets Market/Pixel Art Top Down - Basic/Texture/` et `Assets/TileSheet/Sols_Murs/`.
  Selon celle que le sprite tire, la lecture change.

**Faire** : passer par `LectureTuiles.Ouvrir(tex)` / `FermerTout()`, qui bascule en non
compressé + lisible **et restaure les réglages d'origine qu'il a lus** — pas ceux qu'il
suppose. Un outil qui laisse un asset tiers modifié après son passage ment sur l'état du
dépôt.

> Les bascules manuelles que j'ai faites pendant l'exploration (`TX Tileset Grass.png`,
> `TX Tileset Stone Ground.png`) ont **toutes été restaurées** — vérifié :
> `restaure : isReadable=False`. Ne pas refaire ce bricolage à la main.

### Piège n°3 — `AssetDatabase.FindAssets(nom + " t:Prefab")` fait du mot, pas du nom exact

Il rend aussi `T1x2`, `T1x3` quand on demande `T1`. **Filtrer sur le nom exact après coup**,
sinon on charge la mauvaise pièce sans le savoir.

### Piège n°4 — les prefabs sont en SOUS-DOSSIERS

`RACINE_PROPS = "Assets/Assets Market/Pixel Art Top Down - Basic/Prefab"` contient
`Plant/` (25), `Props/` (48), `Player/` (1). **Un chemin construit par concaténation ne les
trouve pas** — `LoadAssetAtPath` rend `null` **sans erreur**.

La première version de `PoserLaForet` concaténait `DOSSIER_PROPS + nom + ".prefab"` et
renvoyait **0 prefab sur 29, sans le moindre message**. Corrigé par `ChargerPrefabs`, qui
passe par `FindAssets` + filtre sur le nom exact → **28/29**.

> `PF Props Stone Bench N` **n'existe pas** — le pack ne livre que `E`, `S`, `W`. Vérifié
> par `FindAssets`, pas supposé.

### Piège n°5 — `set_component_properties` ment sur les tableaux

`"success": true` **et** le tableau corrigé dans la réponse, alors que ni la scène en mémoire
ni le disque ne changent. La route qui écrit est
`set_serialized_field --field "lines.Array.data[4]" --value "..."`, et le chemin exact se lit
avec `get_serialized_fields --component <Type>`.
**Ne jamais croire la réponse d'une écriture : relire.**

### Piège n°6 — l'`eval` lancée juste après un `recompile` répond depuis l'ancien assembly

Le rechargement de domaine n'est pas terminé. Une réponse surprenante **se revérifie**, elle
ne se croit pas du premier coup. Même piège que `recompile` qui répond `up_to_date`.

La sonde qui tranche : comparer `GetLastWriteTime` du `.cs` et de
`Library/ScriptAssemblies/Assembly-CSharp-Editor.dll`. Si la dll est postérieure, l'assembly
contient la modification.

### Piège n°7 — un `python -c` de dépouillement casse quand l'`eval` lève

`json.load(sys.stdin)['data']['result']` vaut `null` quand l'eval a levé →
`TypeError: 'NoneType' object is not subscriptable`, et on perd le message d'erreur réel.
**Tester `success` d'abord**, et afficher `d['errors']` sinon.

### Piège n°8 — les captures s'écrivent SOUS `Assets/`

`--save_path` est résolu sous la racine d'authoring. Capturer crée donc de **vrais dossiers**
dans le projet (`Assets/Captures/`). Les supprimer après usage :
`unity command delete_asset --asset <chemin> --confirm true`.

### Piège n°9 — je me suis trompé sur ce que je voyais

J'ai d'abord annoncé que « les arbres violets » et « les tonneaux en grille » étaient des
défauts de **ma** génération. L'investigation a prouvé que c'était **l'ancien monde**, à
~400 unités, que la caméra cadrait encore. **Ma forêt n'avait jamais été à l'écran.**

Le violet vient de `PostFX` sur `Main Camera` (`tintColor RGBA(0.96,0.92,1.0)`,
`tintAmount 0.1`, `aberration 0.22`, `intensifyNearAnomaly True`), dont la cible est
`BossManager.instance.bosses[0].transform` — **un mob**, le défaut documenté en `CLAUDE.md`
§4. L'art source (`TX Plant.png`) est vert sans ambiguïté.

**Leçon** : prouver ce qu'on regarde avant de conclure. Une capture ne dit pas où elle
regarde.

### Piège n°10 — le `Grid` n'était pas à l'origine

Le « sol invisible » n'était pas absent : le `Grid` était en **(409.09, 280.37)** et la
`Tilemap` en **(411.59, 281.37)**, alors que les 22 500 tuiles étaient écrites aux cellules
(0,0)-(150,150). Le sol s'affichait à 411 unités de là où la caméra regardait.
Corrigé : `g.position = Vector3.zero; tm.transform.localPosition = Vector3.zero;`.

**Corrigé aussi** : `Camera.main.clearFlags` était `Skybox` avec un fond bleu
`RGBA(0.192, 0.302, 0.475)`. Passé en `SolidColor` / `RGBA(0.08, 0.07, 0.10, 1)` — un vrai
gain pour une scène 2D.

---

## 6. Ce qui reste à faire, dans l'ordre

### Fait pendant la session du 2026-09-19

- [x] **Le bord du sentier est réglé** (§4bis.1 et §4bis.2). Table **mesurée**, jamais
      devinée.
- [x] **La forêt s'affiche** (§4bis.3) — couche de tri forcée à la pose.
- [x] **L'ancien décor est retiré** (§4bis.4) — 8 037 objets, suppression annulable.
- [x] **Le voile rouge permanent est corrigé** (§4bis.5).
- [x] **Les colliders sont vérifiés** (§4bis.6) — rien à ajouter, l'item de §6 est faux.
- [x] **Le joueur et les 24 mobs sont placés dans la carte** (§4bis.7) — ils étaient tous
      dehors, la scène n'était pas jouable.
- [x] **Les 7 PNJ sont placés**, en anneau dans le camp.
- [x] **`Anomalie` retirée** (13 objets : cœur, lueur, 10 éclats). Rien ne la référençait.
- [x] **Les points de garde du générateur sont exposés** — ils étaient calculés puis jetés.
- [x] **La scène est sauvegardée.**

### Ce qui reste

- [ ] **`LevelBuilder` est devenu un piège** (voir §4bis.9 ci-dessous). Ses menus 1, 2, 4 et
      5 écrivent dans la scène active à partir des **CSV de l'ancien pipeline** — et le menu
      1 (`Reconstruire le sol`) appelle `ClearAllTiles()` sur la **même** `Tilemap` que le
      générateur. **Un clic effacerait la nouvelle carte.** À neutraliser.
- [ ] **`Brume` et `FOWPlane` sont hors carte** — (368, 290) et (356, 257), surfaces de
      82,6 × 49,9 et 46,3 × 19,7 pour une carte de 150 × 150. Un effet hors carte ne se voit
      pas : il ne fait simplement plus rien.
- [ ] **Renommer la racine du monde `Canvas`** (proposé : `Monde`).
- [ ] **Jouer la carte en mode Play** : c'est la seule vérification qui reste sur la
      jouabilité.
- [ ] **Le poids de la scène** : 8 050 objets en moins, mais `Foret_Arbres` en porte encore
      8 532 pour 2 357 arbres. Pour du WebGL, à mesurer ou à éclaircir.
- [ ] **Texte joueur** : réécrire les répliques du **Sage** et de la **Silhouette**.
- [ ] **Nettoyage structurel** : `InputManager.preset`, `Bounce.cs`, `Assets/Captures/`,
      `Tools/`, les deux `.meta` touchés par `DumpTuiles`.
- [ ] **Documentation** : passer §4bis dans `CLAUDE.md`, puis supprimer ce document.

### Le poids de la scène — le risque structurel suivant

- [ ] **La scène est passée de 8 243 à 17 046 GameObjects.** `Foret_Arbres` à lui seul fait
      **8 533 objets pour 2 357 arbres** : chaque prefab du pack est un assemblage (tronc,
      feuillage, ombre), pas un sprite.
      **Pour une cible WebGL c'est un risque réel**, et il tombe sous le mandat « meilleur
      rendu possible ». Trois formes défendables : garder et **mesurer les FPS réels en
      WebGL**, éclaircir la forêt (1 sur 3 → 1 sur 6), ou ne planter que sur le pourtour du
      massif.
- [ ] **Retirer l'ancien décor du monde** (~8 203 objets à (402, 269) : `Arbre` 755,
      `Bush1` 560, `Herbs` 858, `TX Plant_12` 616…). C'est le **plus gros gain de comptage
      disponible**, une fois confirmé qu'il est bien remplacé.

### Décisions actées, pas encore exécutées

- [ ] **Retirer l'objet `Anomalie`** de la scène (auteur : « Que des traces, l'objet
      disparaît »). Il est toujours là et pilote `PostFX.intensifyNearAnomaly` par la
      mauvaise cible.
- [ ] **Retirer le menu 3 de `LevelBuilder`** (`Poser l'anomalie`) une fois l'objet parti.
- [ ] **Ajouter `TilemapCollider2D` + `CompositeCollider2D`** — la moitié manquante de
      l'étape 6.

### Texte joueur — a besoin de l'auteur

- [ ] Réécrire les répliques `[CANON]` du **Sage** et de la **Silhouette** : elles
      mentionnent une Source / une Anomalie qu'on retire. **Il faut le nouveau texte.**

### Nettoyage structurel

- [ ] **Renommer la racine du monde `Canvas`** (proposé : `Monde`). Deux objets nommés
      `Canvas` aux rôles opposés, et les deux outils du dépôt qui doivent les distinguer
      utilisent des heuristiques **inverses**. Petite correction, fort rendement.
- [ ] **`Assets/Settings/InputManager.preset`** — orphelin (54,3 Ko), GUID présent nulle
      part. Sans danger, mais à supprimer ou à garder en le sachant.
- [ ] **`Assets/Scripts/Bounce.cs`** — code mort, référencé par aucune scène ni prefab.
- [ ] **`Assets/Captures/`** — captures de diagnostic à supprimer via `delete_asset`.
- [ ] **`Tools/`** — les `.py`, `level_*.txt|csv`, `tuiles_reelles.*` à retirer une fois le
      chantier fini.
- [ ] **Vérifier les deux `.meta`** modifiés par le passage de `DumpTuiles`.

### Documentation — **seulement après que la scène est construite**

- [ ] Mettre à jour `CLAUDE.md` §1 et `LORE.md`.
- [ ] Supprimer **ce document** une fois son contenu passé dans `CLAUDE.md`.

---

## 7. Aide-mémoire CLI pour ce chantier

```bash
# Vérifier l'éditeur et la scène active
unity status
unity command eval 'return Application.unityVersion + " | scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;' --format json

# Recompiler et ATTENDRE la fin du rechargement de domaine
unity command recompile --format json
unity command recompile_status --format json     # poller jusqu'à "completed"

# Rejouer la génération complète
unity command eval 'return CautionAnomaly.EditorTools.PoserLaForet.PoserTout();' --format json

# Les sondes
unity command eval 'return CautionAnomaly.EditorTools.SonderLesTuiles.RapportPierre();' --format json
unity command eval 'return CautionAnomaly.EditorTools.SonderAlpha.Rapport();' --format json
unity command eval 'return CautionAnomaly.EditorTools.PoseDesBords.RapportDesTables();' --format json

# Prouver qu'une modification est bien compilée
unity command eval 'var cs = Application.dataPath + "/Editor/<Fichier>.cs"; var dll = System.IO.Path.GetFullPath(Application.dataPath + "/../Library/ScriptAssemblies/Assembly-CSharp-Editor.dll"); return "cs=" + System.IO.File.GetLastWriteTime(cs).ToString("o") + " | dll=" + System.IO.File.GetLastWriteTime(dll).ToString("o");' --format json

# Captures (écrites SOUS Assets/)
unity command capture_scene_view --width 1280 --height 720 --save_path <chemin>
unity command capture_game_view  --width 1280 --height 720 --save_path <chemin>
```

> **Menus Unity déjà en place** : `Caution Anomaly/6. Sonder les tuiles du pack` et
> `Caution Anomaly/7. Sonder l'alpha des tuiles`.

---

## 8. En une phrase

**Le plan, la forêt et le camp sont posés et fonctionnent ; il reste à décider comment
dessiner le bord du sentier, parce que la mesure a prouvé que ce pack de tuiles n'en fournit
aucune pièce — et c'est la seule chose qui bloque un rendu propre.**
