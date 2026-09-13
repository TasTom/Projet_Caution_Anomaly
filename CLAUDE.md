# CLAUDE.md — Projet Caution Anomaly

> Document de travail pour les sessions Claude qui interviennent sur ce projet.
> Écrit avec l'auteur du jeu. À mettre à jour dès qu'une décision change.

## 1. Le projet

**Projet Caution Anomaly** est un **roguelike action 2D en vue top-down**, développé sous
**Unity 6000.6.0f1**, cible de build **WebGL**.

- Boucle de jeu comparable à **Dead Cells**. Autre référence citée : **Sephiria** (Steam).
- `Assets/Scenes/Roguelike.unity` est la **scène tutoriel** : elle pose les bases narratives
  et de gameplay, et sert de porte d'entrée dans le monde. Ce n'est pas un niveau parmi
  d'autres, c'est l'introduction — tout ce qui y est écrit doit tenir ce rôle.
- **Le tuto n'est PAS le lieu de l'anomalie.** La scène *contient* un objet nommé `Anomalie`
  (cœur de cristal, 10 éclats, lumière violette) et les textes « SOURCE DE L'ANOMALIE » /
  « ANOMALIE NEUTRALISEE », mais **ce n'est pas le climax du jeu** et ça ne doit pas être lu
  comme tel.
- **Les deux « boss » du tuto sont un examen de fin de tutoriel.** Ils vérifient que le joueur
  a acquis les mécaniques. Ce ne sont **pas** les Gardiens de la Source, ils ne gardent rien.
  **Ne pas construire de lore sur ces deux ennemis** — c'est l'erreur qui a invalidé la
  première version de `LORE.md`.
- Système de niveaux et de montée en puissance du joueur.
- **Tout est en français** : commentaires, documentation, texte joueur, noms de lieux.

**Le lore** : écrit, il est dans **`LORE.md`** — c'est le document de référence, et `CLAUDE.md`
ne le résume pas. Trois règles en survol, pour ne pas les contredire par mégarde :

- L'anomalie est une **corruption du monde qui évolue**. Inspirations assumées : **Sephiria**
  (TEAM HORAY — un village doux menacé par un présage, qu'on sauve en le quittant), **Dead
  Cells**, et le manhwa ***Logging 10,000 Years into the Future*** (le héros est le seul
  héritier d'un monde disparu et n'a personne à qui transmettre).
- **Le joueur n'absorbe pas l'anomalie et n'en est pas le vecteur.** Cet axe a été rejeté et
  `LORE.md` §12 le déclare interdit : le remettre en jeu annule tout le dispositif.
- « Résoudre l'anomalie » veut dire **la sceller**, pas la détruire. Le monde est perdu **par
  poches** : majoritairement absent ou corrompu, quelques refuges tiennent encore.

**Dans `LORE.md`, `[CANON]` veut dire « déjà écrit dans le jeu ».** Toute citation marquée
`[CANON]` a été relue dans `Roguelike.unity` avant d'y être recopiée. Avant d'ajouter une
citation à ce document, **la vérifier dans la scène** — c'est l'erreur qui a coûté la première
version. Les répliques du jeu sont **sans accents** (`REVEILLE`, `FORET`, `ENERGIE`).

### État actuel

- 35 scripts C# de gameplay (~2 800 lignes) + 4 outils d'éditeur dans `Assets/Editor/`.
- `Assets/` pèse **1,6 Go** — beaucoup d'assets de la boutique, à ne pas dupliquer.
- **Contrôle de version actif** : Git + Git LFS. Voir §5, « Le dépôt ».

## 2. Comment travailler ici

### Règle n°1 — ne jamais éditer le YAML Unity à la main

Un éditeur Unity peut être ouvert sur ce projet. **Avant toute modification de scène, de
GameObject, de prefab ou d'asset, vérifier s'il y a un éditeur connecté :**

```bash
unity status        # chercher un état "ready"
```

S'il y en a un, **le piloter via le CLI** — ne jamais éditer `.unity`, `.prefab` ou `.asset`
directement. Trois raisons :

- les fileID et GUID sont assignés à la main et faciles à casser ;
- l'éditeur ne voit pas les modifications de fichier avant un réimport, donc la modif ne
  prend pas effet — elle échoue en silence ;
- on risque d'écrire dans `SampleScene.unity` pendant que la scène active est `Roguelike.unity`,
  ce qui produit du YAML valide qui ne change rien de visible.

Si `unity status` ne montre **aucun** éditeur joignable, le dire explicitement avant d'éditer
un fichier directement.

> **Piège** : si un éditeur tourne mais que le CLI ne s'y connecte pas, il est peut-être en
> **Safe Mode** à cause d'une erreur de compilation. Vérifier avec `unity pipeline list`,
> corriger le C# et redémarrer Unity. Ne pas contourner en éditant les fichiers à la main.

### Répartition du travail

**Claude fait tout le travail. L'auteur guide et valide.**

- **C#** : écrire le code directement dans les `.cs`. Ne pas se contenter de le décrire ni
  de le fournir « à taper » — c'est une erreur qui a déjà été commise.
- **Scène, prefabs, composants, assets** : manipulation directe via le CLI autorisée.
- Dans les deux cas : **expliquer le pourquoi** (le défaut, sa cause, l'effet du correctif)
  et **annoncer ce qui a été fait après coup**.

**Les questions sont le point de validation.** Dès qu'un choix de conception est ambigu —
équilibrage, direction artistique, orientation du lore, arbitrage entre deux correctifs
défendables — poser la question et attendre la réponse **avant** d'écrire le code. Ne pas
trancher à la place de l'auteur, ne pas livrer les deux options « au choix ».

En revanche, un défaut **vérifié** (bug démontré par lecture du code ou par les valeurs
sérialisées de la scène) se corrige directement : ce n'est pas une décision de conception,
c'est une réparation.

### Vérifier son travail

Ne pas supposer qu'un changement a pris. Vérifier :

```bash
unity command editor_status                        # compiling ? playMode ? erreurs ?
unity command console --tail 20 --format json      # erreurs de compilation / runtime
unity command get_scene_hierarchy --format json    # état réel de la scène active
unity command capture_scene_view --width 1280 --height 720 --save_path <chemin>
```

`capture_game_view` (et non `capture_scene_view`) est nécessaire pour voir l'UI en
Screen Space - Overlay.

> **Piège — l'éditeur ne voit pas les `.cs` modifiés depuis l'extérieur.** Unity ne surveille
> les fichiers que lorsqu'il a le focus. Après une modification de script, il faut forcer :
>
> ```bash
> unity command recompile --format json          # répond « up_to_date » si déjà fait
> unity command recompile_status --format json   # à interroger jusqu'à la fin du rechargement
> ```
>
> Et surtout : **une `eval` lancée juste après le `recompile` peut répondre depuis l'ancien
> assembly** — le rechargement de domaine n'est pas terminé. Une réponse surprenante se
> revérifie, elle ne se croit pas du premier coup.

## 3. Conventions de code

Observées dans le code existant — **les respecter** :

- **Commentaires en français**, en `///` XML, qui expliquent le **pourquoi** et l'**historique**
  de la décision, pas le quoi. Exemple réel dans `ArenaTrigger.cs` : « Remplace l'ancienne zone
  qui lançait la musique du boss 39 unités trop tôt ». C'est la meilleure habitude du projet,
  à conserver systématiquement.
- **Champs `public`** exposés à l'inspecteur (224 occurrences), **zéro `[SerializeField]`**.
- **Pas de namespace** dans le code de jeu.
- **Scripts courts et focalisés** : le plus gros fait 256 lignes, la moyenne ~80.
- **Références par l'inspecteur** en priorité.
- **9 singletons** au motif `public static X instance`, assignés dans `Awake` :
  `CurrentSceneManager`, `GameOverManager`, `MessageDisplay`, `DialogueUI`, `BossManager`,
  `DontDestroyOnLoadScene`, `PlayerLevel`, `PlayerHealth`, `PlayerMovement`.
  Aucun ne détruit l'instance en double — un deuxième objet garde son `Update` actif pendant
  que `instance` pointe ailleurs.
- **4 états statiques globaux** en plus des singletons, qui font le vrai couplage entre
  systèmes : `DialogueUI.IsOpen`, `MessageDisplay.IsBusy`, `NpcDialogue.ActiveNpc` (un `static`
  unique **sans comptage de références** — deux triggers qui se chevauchent s'écrasent et le
  second à sortir remet `null` alors que le premier est encore à portée), et
  `PauseMenu.gameIsPaused`.

### Layers et tags du projet

`Sol`(6), `Mur`(7), `Props`(8), `Props_Solide`(9), `Player`(10), `Shadow`(11), `Mob`(12),
`Ombre_Mob`(13). Tags : `Player`, `Mob`.

La matrice de collision de `Physics2DSettings.asset` est **entièrement à 1** : tout le
tri par couche passe par les `ExcludeLayers` de chaque collider. Modifier une couche sans
vérifier les `ExcludeLayers` casse le gameplay silencieusement.

## 4. Architecture

### Le style général

Architecture **plate** : des `MonoBehaviour` indépendants sous `Assets/Scripts`, **sans classe
de base, sans interface, sans `.asmdef`, et sans bus d'événements**. Toute la communication
entre systèmes passe par les singletons statiques du §3. Il n'existe que **deux événements C#
dans tout le projet** : `PlayerHealth.Damaged` (un seul abonné, `PostFX`) — et **rien côté mobs**.

Conséquence pratique : quand tu voudras accrocher une réaction à un événement de jeu (dégâts
subis, mort d'un mob, montée de niveau), **il n'y a aucun point d'accroche prévu**. Soit tu
pollues, soit tu ajoutes un `static` de plus, soit tu crées le premier vrai événement. Créer un
`MobHealth.Damaged` (miroir de `PlayerHealth.Damaged`) est le geste qui débloque les VFX, le son,
les nombres de dégâts et le hitstop d'un coup.

### Les 4 racines de `Roguelike.unity`

La scène fait **7 763 GameObjects** (dont ~7 561 objets de décoration) et 1,36 M de lignes.
Elle a quatre racines :

```
Canvas            ← PIÈGE : racine du MONDE. Transform seul, aucun composant Canvas, layer 5.
                    Contient Grid, Mobs, PNJ, Brume, ArenaTrigger, l'Anomalie.
Canvas            ← le vrai HUD, en ScreenSpaceOverlay. Même nom, rôle opposé.
CurrentSceneManager
GameManager       ← porte 5 MonoBehaviours sans rapport entre eux : GameOverManager,
                    DontDestroyOnLoadScene, PauseMenu, MessageDisplay, BossManager
```

Deux objets nommés `Canvas` aux rôles opposés, et les deux outils du dépôt qui doivent les
distinguer utilisent des heuristiques **inverses** (`LevelBuilder` veut > 100 descendants,
`UiPreviewRenderer` préfère ScreenSpaceOverlay). **Renommer la racine du monde** est une petite
correction à fort rendement.

Hiérarchie utile :

```
Player            → attackArea (index 0 — PlayerAttack l'exige en dur), Shadow
Mobs              → SlimeMob, ChompMob, Boss → « Slime (8) », « Chomp (12) »
Grid              → Tilemap, Tilemap decor solide, Props, PropsSolide
Anomalie          → Coeur_Anomalie, Lueur_Anomalie, Eclat_0..Eclat_9  (tous FRÈRES)
PNJ               → NPC_sage, NPC_vieille, NPC_mineur, NPC_capuche, NPC_enfant, NPC_femme, NPC_chien
MusicPurpleForest, MusicPurpleForestBoss, MusicPurpleForestBossVictory
Brume, ArenaTrigger
```

### Les flux de communication, et pourquoi ils cassent

Le projet ne se transmet pas de références : il se les **re-trouve** à l'exécution, par nom, par
tag ou par position dans la hiérarchie. C'est la source de la majorité des bugs.

| De → vers | Comment | Fragilité |
|---|---|---|
| `AttackArea` → `PlayerAttack` | `GetComponentInParent` | — |
| `AttackArea` → mobs | `GetComponent<MobHealth>` sur le collider touché | — |
| `PlayerAttack` → hitbox | **index d'enfant 0, en dur** | réordonner les enfants casse l'attaque |
| mobs → joueur | `tag == "Player"` puis `GetComponent<PlayerHealth>` | exception à chaque frame si absent |
| `PlayerMovement` → mobs | comparaison au **tag** `"Mob"` | le code mort `Bounce.cs` faisait la même chose par `LayerMask` |
| `PlayerLevel` ← XP | poussé par `MobHealth.MobDie` | sens inversé : le niveau ne va pas chercher l'XP |
| `PostFX` → « l'anomalie » | `BossManager.instance.bosses[0].transform` | **pointe un mob à ~580 unités de l'anomalie** |

Le filtrage physique est **quasi absent** : la matrice de collision (§3) est entièrement à 1, donc
tout le tri se fait par `ExcludeLayers` sur chaque collider.

### L'architecture hors-ligne (le pipeline Python)

Il existe une **seconde architecture que le runtime ne voit jamais** : ~30 scripts dans `Tools/`
transforment un CSV de scène exportée en `level_tiles.txt` / `level_tint.txt` / `level_props.csv`
/ `level_points.csv`, que `Assets/Editor/LevelBuilder.cs` relit via cinq menus **ordonnés** pour
modifier la scène active. `Tools/` n'a ni runner, ni module de constantes partagé (l'origine de la
tilemap est recopiée dans neuf scripts), ni tests.

### Les duplications — le risque structurel dominant

Plusieurs systèmes existent **en double, et ont déjà divergé** :

- `MobBasic` (115 l.) et `MobChomp` (155 l.) — ~90 % de copier-coller, dont tout le bloc de rebond.
  Ils diffèrent par omission : `MobBasic` poursuit dans un rayon de 8 codé en dur, `MobChomp`
  poursuit dans la bande 5-8 et charge en dessous de 5.
- `BossManager` et `MusicBoss` — deux implémentations du même fondu musical déclenché par trigger.
  `MusicBoss` est mort mais compile, et **les deux ont le même bug** : le fondu entrant est calculé
  de 1 vers 1, donc la piste qui arrive saute à plein volume au lieu de monter.
- `LevelBuilder.DumpTuiles` et `Tools/tuiles_reelles.py` — le même travail.
- Trois anciens générateurs écrivent `level_tiles.txt` dans un format que `LevelBuilder` ne sait
  pas lire.

Toute correction sur les mobs, la musique ou le pipeline de niveau doit aujourd'hui être appliquée
**deux fois** — et les copies ont déjà commencé à diverger.

## 5. Décisions prises

| Sujet | Décision | État |
|---|---|---|
| Langue du projet | Tout en français (doc, commentaires, texte joueur) | acté |
| Système d'input | Migrer de l'Input Manager legacy vers l'Input System | **à faire** |
| Contrôle de version | Git + Git LFS | **acté** |
| Génération des niveaux | **Abandonner le pipeline Python**, passer aux outils natifs Unity | **acté** |

### Le dépôt — Git + Git LFS

Un seul commit, `Enregistrement initial`, sur `main`. Remote :
`https://github.com/TasTom/Projet_Caution_Anomaly.git`.
**2 844 fichiers suivis, dont 481 en LFS.** Pack Git : 3,3 Mio ; objets LFS : 113 Mo.

**Ce qui va en LFS** : tout le binaire — audio, images, modèles 3D, archives, documents (règles
`[attr]lfs` du template `gitattributes/Unity.gitattributes`).

**Ce qui reste hors LFS, volontairement** : `.unity`, `.prefab`, `.asset`, `.meta`. Ce sont des
fichiers **YAML texte**, et c'est précisément ce qui les rend fusionnables par `UnityYAMLMerge`
(§2). Les basculer en LFS les rendrait opaques à Git et **on perdrait la fusion de scènes** —
le seul vrai garde-fou contre les conflits dans un projet Unity.

> **Piège — l'ordre compte, et il échoue en silence.** Une règle `lfs` ajoutée à
> `.gitattributes` **ne convertit pas rétroactivement** les fichiers déjà commités ; un fichier
> indexé avant que la règle existe reste un blob brut pour toujours. C'est arrivé au tout premier
> commit de ce dépôt : 158 Mo de binaires bruts, dont une carte FOV de 720 Mo que GitHub aurait
> refusée de toute façon (limite de 100 Mo par fichier). D'où la reconstruction complète du
> dépôt. **Après avoir ajouté une règle `lfs`, vérifier avec `git lfs ls-files`** — s'il renvoie
> 0, la règle n'a rien attrapé.

**`Assets/FOVMapping/FOVMaps/*.asset` est exclu** (1,5 Go de données générées, régénérables
depuis `FOVMapping > Generate FOV Map`). **Ses `.meta` sont conservés** : `Roguelike.unity`
référence `FOVMap1024.asset` par GUID via `FOVMapArray`, et garder le `.meta` fait que la
référence se rebranche seule dès que la carte est régénérée — au lieu de rester cassée pour de
bon.

**`.plastic/` est exclu** : configuration locale du client Unity Version Control.

> Pour tester une règle d'exclusion : `git check-ignore --no-index <chemin>`. Sans `--no-index`,
> la commande ne répond rien pour les fichiers **déjà indexés** — elle les déclare « suivis » et
> laisse croire que le motif ne mord pas.

### Le pipeline de niveaux — abandonné

`Tools/*.py` (~30 scripts) génère des CSV de données de niveau (`level_data.csv`, 9 735 lignes)
que `Assets/Editor/LevelBuilder.cs` relit pour construire les Tilemaps. **Décision actée : on
l'abandonne.** Le Python était du prototypage ; ce qu'il fait doit passer par les outils natifs
d'Unity (Tilemap, palettes de tuiles, Rule Tiles, `LevelBuilder`).

- Ne plus écrire de nouveau script dans `Tools/`, ne plus régénérer les CSV.
- Les fichiers de `Tools/` restent **en lecture seule**, comme référence du niveau actuel,
  jusqu'à ce que `LevelBuilder` soit réécrit.
- **Danger immédiat** : trois anciens générateurs écrivent `level_tiles.txt` dans un format que
  `LevelBuilder` ne sait pas lire. Une exécution malheureuse corrompt silencieusement le
  prochain build. À neutraliser avant de toucher au reste du pipeline.

## 6. Dette technique connue

**Corrigés** (correctifs écrits, recompilation et valeurs sérialisées vérifiées dans l'éditeur) :

- **Un clic d'attaque sur deux était jeté en silence.** C'est le défaut le plus coûteux du jeu.
  `MobHealth.OnHitTime` valait 0,76 s **en dur**, alors que la cadence d'attaque du joueur
  (`initialTimeAttack`) est de 0,5 s : le clic suivant tombait toujours pendant l'immunité et
  disparaissait. Le DPS réel plafonnait à `dégâts / 0,76` au lieu de `dégâts / 0,5` — **34 % de
  dégâts perdus**. Cette immunité servait en réalité à empêcher **un même coup de compter deux
  fois** : chaque mob porte **deux `Collider2D` sur le même GameObject**, donc
  `OnTriggerEnter2D` se déclenche deux fois par coup et les deux appels trouvent le `MobHealth`.
  La baisser naïvement aurait donc rétabli les dégâts doubles. Corrigé en déplaçant cette
  responsabilité dans `AttackArea` : un `HashSet<MobHealth>` de suivi par coup, ouvert par
  `AttackArea.NouveauCoup()` que `PlayerAttack.Attack()` appelle à chaque attaque. L'immunité
  n'est plus qu'un filet de sécurité et redescend à `hitImmunityDuration = 0,3 s`.
- **Attaques en diagonale dans la mauvaise direction.** Les quatre tests de direction de
  `PlayerAttack` étaient des `if` indépendants et `Rotate` est **relatif** : les rotations
  s'accumulaient, et les quatre diagonales tombaient pile sur une cardinale (bas-gauche :
  180° + 270° = 450° = 90°, la hitbox pointait vers le haut). Remplacé par un `Mathf.Atan2`
  qui donne l'angle absolu.
- **Esquive à l'arrêt** : `dodgeDirection` valait `Vector2.zero` sans touche de déplacement —
  le garde-fou existait mais **son corps était vide** — et le cooldown était consommé quand
  même. Esquive désormais dans la dernière direction regardée ; rien n'est consommé s'il n'y
  en a aucune.
- **Le rebond gelait le cooldown d'esquive** : `dodgeCooldownTimer` et la remise à `false` de
  `IsDodge` étaient enfermés dans la branche de marche, elle-même sautée pendant
  `bounceTimer > 0`. Un contact avec un mob coûtait 0,5 s de récupération en plus du recul — et
  une esquive au moment du contact laissait `IsDodge` à `true`, donc le `CapsuleCollider2D`
  désactivé et le joueur **invulnérable**.
- **`dodgeDistance` supprimé.** Il valait 8 dans l'inspecteur et n'était lu nulle part : la vraie
  distance est `speed × 1.1 × dodgeDuration` (5,0 unités en scène). **Supprimé plutôt que
  branché**, pour ne pas changer le ressenti de l'esquive — la formule est documentée dans le
  code à la place du champ.
- **Encodage — 16 caractères accentués détruits** (U+FFFD écrit en dur) dans six fichiers :
  `MobBasic.cs` (5), `MobChomp.cs` (5), `MobHealth.cs` (2), `PlayerAttack.cs` (2),
  `ChangeSortingLayer.cs` (1), `MainMenu.cs` (1). Un outil avait lu un fichier en CP1252, perdu
  les accents, et réenregistré en UTF-8. **Les lettres d'origine sont irrécupérables** : elles ont
  été reconstituées d'après le contexte. Les six fichiers sont réparés — il reste **zéro**
  caractère détruit dans `Assets/`. Attention : `MainMenu.cs` contenait la coquille d'origine
  « Éxecuter », corrigée en « Exécuter » ; le dire si l'original était voulu.

**Non vérifié** :

- **Le ressenti de combat n'a pas été joué.** Les quatre correctifs ci-dessus sont vérifiés par
  lecture du code et par les valeurs sérialisées de la scène, **pas manette en main**. Personne
  n'a encore lancé la scène depuis les changements.

**Nettoyage** :

- `Assets/Scripts/Bounce.cs` n'est référencé par **aucune** scène ni prefab — code mort.
- `Assets/FOVMapping/` est un outil tiers dont la scène est désactivée du build.
- Le client Unity Version Control n'est pas configuré, ce qui produit 4 erreurs console
  bruyantes et sans rapport avec le projet (`client.conf not found`).

## 7. Aide-mémoire CLI

```bash
# État
unity status                                      # éditeur connecté ?
unity command editor_status --format json         # compiling / playMode / heartbeat
unity command console --tail 20 --format json     # logs
unity pipeline list                               # Safe Mode ?

# Découvrir ce que l'éditeur expose
unity command                                     # liste les commandes
unity command <nom> --help                        # params d'une commande

# C# dans l'éditeur en direct (le plus rapide pour inspecter)
unity command eval 'return Application.unityVersion;' --format json

# Scène / assets
unity command get_scene_hierarchy --format json
unity command find_gameobjects --name Player --format json
unity command get_component_properties --target <id> --type Rigidbody2D

# Captures
unity command capture_scene_view --width 1280 --height 720 --save_path <p>
unity command capture_game_view --width 1280 --height 720 --save_path <p>

# Play mode
unity command editor_play
unity command editor_stop
```

> Les chemins passés à `--save_path` sont résolus **sous `Assets/`** (racine d'authoring).
> Capturer dans `Assets/` crée donc de vrais dossiers dans le projet — les supprimer après
> usage avec `unity command delete_asset --asset <chemin> --confirm true`.

Les commandes `unity` sont aussi disponibles en **MCP** : le serveur est configuré pour
Claude Code et VS Code, et expose ~151 outils.
