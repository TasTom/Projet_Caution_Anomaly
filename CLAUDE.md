# CLAUDE.md — Projet Caution Anomaly

> **Direction du village actualisée le 30 septembre 2026 par l'auteur** : viser
> l'esprit visuel de **Moonlighter**, retirer les murailles, utiliser des maisons
> habillées avec toits et des chemins dans une prairie. Cette demande remplace
> les décisions historiques ci-dessous concernant l'enceinte et les maisons en
> coupe du village. `VillageOuvert` est le générateur actif, via `PoserLeVillage`.
> Les illustrations sont découpées en modules éditables. Voir
> `Docs/AI/VillageDirectionArtistique.md` pour les sources et les limites.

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

- **Six scènes dans le build** : `Menu` → `Tuto` → `Village` → `ForetPourpre` → `LeBornage` → `Mirevaux` (portails
  `PortailScene`, fondu `TransitionScene`). Vérifié : 0 script manquant, 0 référence
  cassée, tous les portails pointent une scène du build.
- **Le build WebGL passe** (0 erreur, ~62 Mo) et a été joué dans un navigateur : Menu, Tuto et Village
  démarrent sans erreur. WebGL n'a **aucun compute shader** : `FOVManager` (brouillard de guerre du
  Tuto) se désactive de lui-même quand `SystemInfo.supportsComputeShaders` est faux.
- 37 scripts C# de gameplay (~4 600 lignes) + 37 outils d'éditeur dans `Assets/Editor/`.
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

**Les questions sont le point de validation — et il ne faut pas hésiter à les poser.** Une
question n'est ni un coût ni un échec : elle coûte une phrase, là où une décision prise à la
place de l'auteur coûte une réécriture. Mieux vaut une question de trop qu'un choix que
personne n'a fait.

Le doute ne se limite pas aux choix de conception. Il faut aussi demander quand :

- une instruction semble contredire le code, la scène ou la documentation ;
- une vérification **ne conclut pas** — deux relevés qui ne concordent pas, une sonde muette,
  un résultat surprenant qu'on s'apprête à expliquer plutôt qu'à vérifier ;
- l'étendue de la demande est ambiguë : jusqu'où aller, ce qui est inclus, ce qui ne l'est pas.

**Le moment compte autant que la question.** Un doute se pose **quand il apparaît**, pas à la
fin du travail. Posée après l'écriture du code, la question est déjà une réécriture ; posée
avant, c'est une phrase. Un doute qui surgit en cours de route **arrête le travail** — il ne
part pas dans le compte rendu final sous la forme « à toi de choisir ».

Dès qu'un choix est ambigu — équilibrage, direction artistique, orientation du lore, arbitrage
entre deux correctifs défendables — poser la question et attendre la réponse **avant** d'écrire
le code. Ne pas trancher à la place de l'auteur, ne pas livrer les deux options « au choix » :
une bonne question expose le défaut, les options et ce que disent les indices, puis laisse la
décision.

En revanche, un défaut **vérifié** (bug démontré par lecture du code ou par les valeurs
sérialisées de la scène) se corrige directement : ce n'est pas une décision de conception,
c'est une réparation. **Mais si le défaut est certain et que sa réparation prend plusieurs
formes défendables, le défaut se répare et la forme se demande** — c'est le cas de la ligne du
tuto qui promet les flèches : le mensonge est vérifié, le choix entre corriger le texte et
brancher les flèches ne l'est pas.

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
- **Pas de namespace** dans le code de jeu — **deux exceptions**, et elles se paient : une `eval`
  qui les nomme sans les qualifier ne compile pas (`The type or namespace name 'PlayerMovement'
  could not be found`). `Assets/Scripts/PlayerMovement.cs` est dans `Cainos.PixelArtTopDown_Basic`
  (script du pack d'assets modifié sur place), `Assets/Scripts/Effets/AnomalyPulse.cs` dans
  `CautionAnomaly.Effets`.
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
- ~~`BossManager` et `MusicBoss`~~ — **duplication résolue** (2026-09-13). Les deux implémentaient
  le même fondu musical déclenché par trigger, et portaient **le même bug** (§6) : le fondu entrant
  était calculé de 1 vers 1, donc la piste qui arrivait sautait à plein volume au lieu de monter.
  C'est le cas d'école de cette section — **une correction appliquée deux fois parce que le code
  l'était aussi**. `MusicBoss` étant mort (GUID `b2bbc460…` présent nulle part hors de son `.meta`),
  il a été **supprimé** plutôt que corrigé une seconde fois. Ne reste que `BossManager`.
- `LevelBuilder.DumpTuiles` et `Tools/tuiles_reelles.py` — le même travail.
- ~~Trois anciens générateurs écrivent `level_tiles.txt` dans un format que `LevelBuilder` ne sait
  pas lire.~~ — **traité** (§5). Ils étaient **deux** (`level_final.py`, `level_autotile.py`), pas
  trois : `niveau_v2.py` écrit le bon format. Tous deux rangés dans `Tools/archive/`, où ils ne
  peuvent plus écraser `level_tiles.txt`.

Toute correction sur les mobs, la musique ou le pipeline de niveau doit aujourd'hui être appliquée
**deux fois** — et les copies ont déjà commencé à diverger.

## 5. Décisions prises

| Sujet | Décision | État |
|---|---|---|
| Langue du projet | Tout en français (doc, commentaires, texte joueur) | acté |
| Système d'input | Migrer de l'Input Manager legacy vers l'Input System | **acté** |
| Contrôle de version | Git + Git LFS | **acté** |
| Génération des niveaux | **Abandonner le pipeline Python**, passer aux outils natifs Unity | **acté** |
| Scène du tuto | `Roguelike.unity` renommée **`Tuto.unity`** — le nom promettait un niveau parmi d'autres, c'est l'introduction | **acté** || Le village | **Scène séparée**, pas une extension du tuto. La carte fait 200 lignes depuis le 2026-09-29, le village occupe (75,144) | **acté** |
| La forme du village | **Irregulière, jamais un disque.** Bruit de Perlin + écrasement 0,72 + un lobe. Amplitude plafonnée à R/6 | **acté** |
| Les ancres du monde | **Absolues** (`CAMP_X`, `VILLAGE_X`), jamais dérivées de `TAILLE` — sinon agrandir la carte déplace les lieux | **acté** |
| Les maisons | **Construites bloc par bloc** avec les 65 pièces du pack (`TP Wall`), plus quelques pièces générées. Le village est un chantier, pas un décor | **acté** |
| La taille du village | **Rayon 30** — un bourg de 60×60 cellules, 6 rues. C'était un hameau de 15, jugé trop petit | **acté** |
| Le ton du village | **Un village qui ne dit rien.** Les PNJ parlent du quotidien, jamais de l'anomalie | **acté** |
| La transition camp → village | **Fondu noir**, arrivée au sud du village. Le joueur garde niveau, XP et vie | **acté** |
| Orientation du joueur | Le sprite suit la souris (cardinale la plus proche) ; la hitbox vise l'angle exact | **acté** |
| Épaisseur du mur | **Une cellule** (face 2 + couronnement 1, soit 3 unités). Le « rang intérieur » a été supprimé : il ne pouvait pas donner d'épaisseur | **acté** |

### La durée du tuto — allongé à 5–10 minutes (2026-12-20)

Demande de l'auteur, **2026-12-19**, validée et implémentée le **2026-12-20** : le tuto passe
d'environ 2 minutes (125 u, 24 ennemis) à **5 à 10 minutes** d'apprentissage progressif, sur les
mécaniques existantes, dans la carte **170 × 170** grâce à un **grand chemin en lacets** (344 u +
2 poches optionnelles, 51 ennemis dont les 2 examinateurs) :

- **Camp** (`x 62..89, y 0..28`) → **Clairière 1 « Frapper »** (Ouest, 5 Slimes) + **Poche optionnelle 1**
  (extrême Ouest, 3 Slimes) → **Clairière 2 « Esquiver »** (Est, 6 Chomps) → **Clairière 3 « Mêlée Est »**
  (Nord-Est, 4 Slimes + 5 Chomps) → **Halte intermédiaire** (centre-nord, banc + lanterne + bûches) →
  **Clairière 4 « Mêlée Ouest »** (Nord-Ouest, 5 Slimes + 6 Chomps) + **Poche optionnelle 2** (extrême
  Nord-Ouest, 2 Slimes + 3 Chomps, piliers violets) → **Ruines** (3 Slimes + 3 Chomps, tombes et piliers) →
  **Arène finale** (`(118, 146)`, 4 escorte + les 2 examinateurs `Slime (8)` et `Chomp (12)` symétriques
  devant le cristal, `Portail_Vers_Village` derrière).
- Les 24 ennemis historiques (dont les 2 boss référencés par `BossManager`) sont conservés et replacés ;
  les 27 renforts sont régénérés de façon idempotente sous `Ennemis_Tuto_Extra` par le menu **79**.
- **Correctifs de validation (`a0142b1`) embarqués le même jour** :
  - `DialogueUI` masque automatiquement `Rappel_Touches` pendant les dialogues (évite le chevauchement en
    bas à gauche) ;
  - consigne `08_vie` mise à jour (`TA VIE EST EN HAUT A GAUCHE`) et `16_arene` alignée sur le lore
    (`DEUX EPREUVES T'ATTENDENT DEVANT LA PIERRE`, plus de « Gardiens de la Source ») ;
  - `CorrigerLesEnnemis` (menu 82) remplace aussi l'ancienne ombre flottante du joueur par `hero_bas_1_shadow.png` ;
  - `RefondreLeDecorDuTuto` (menu 78) dégage un rayon autour des PNJ du camp (le Sage n'est plus dans un arbre) ;
  - `AmbianceMoonlighter` anime aussi `touffe_*` au vent et passe `FeuillesQuiTombent` hors masque (`_HorsMasque = 1`).
- **Vérification du 2026-12-20** : sonde capsule `VerifierTuto` (344 u + 2 poches, pas 0,1 u : 0 blocage,
  16/16 consignes, `ArenaTrigger`, 51/51 ennemis atteignables à l'épée, 2 boss échelle 1, ombre joueur) +
  **Play Mode réel** dans `Tuto.unity` (masquage `Rappel_Touches`, coups d'épée réels sur Slime, Chomp,
  Boss Slime et Boss Chomp = 20 dégâts exacts sans double-touche ni raté avec les collisions du menu 82,
  mort des 2 examinateurs → `IsVictory`, montée niveau 1→3 et activation de `Portail_Vers_Village`, 0 erreur console) +
  **build WebGL** réussi (0 erreur, 61,7 Mo en 106 s).

### Chantier Lore & Cohérence visuelle — PNJ 52°, Plaque, Carnet et Le Bornage (2026-12-20)

Validé par l'auteur le **2026-12-20** :

| Menu / Fichier | Contenu |
|---|---|
| `Tools/pnj_et_plaque_52.py` | génère les 4 sprites 52° manquants (`pnj_vieille`, `pnj_mineur`, `pnj_femme`, `pnj_capuche`) + `plaque_consignat` et leurs ombres dans `Village60/`, met à jour `pivots_60deg.json` |
| 84 `PoserLoreEtPnj52Tuto.cs` | passe les 7 PNJ du Tuto en 52° (avec `pnj_sage`, `pnj_enfant`, `pnj_chien` déjà prêts) et pose la **Plaque du Consignat** (`LORE.md` §6) près de la Rose |
| `Scripts/CarnetVeilleur.cs` | **Carnet du Veilleur** (`[J]`, rappelé dans `Rappel_Touches`, persistant `PlayerPrefs`) : première page déjà écrite, plaque du Consignat, bestiaire (`MobVaincu`) et lexique de Vaudreuse par zone (`LORE.md` §12A) |
| 85 `ConstruireLeBornage.cs` | **2e zone d'expédition : `Assets/Scenes/LeBornage.unity`** (5e scène du build, reliée depuis la victoire de `ForetPourpre`, borne de rappel vers `Village`, stèle `SUPERPOSITION`, 14 tombes, 14 ennemis spectraux et boss **Le Convoi** — `Le_Convoi_Suite` + `Le_Convoi_Tete`), habillée par le menu **81** (crépuscule argent-lilas, 36 lucioles) |
| **Passe visuelle 1** | `CarnetVeilleur` muni d'un `ScrollRect` + `RectMask2D` (zéro débordement) ; `PostFX.intensifyNearAnomaly` coupe toute aberration chromatique (resserre vignette/teinte à la place) ; `chomp_2.png` passé à 192 PPU (fin de l'étirement vertical en marche) ; `VillageTerrain25D.shader` + menu 81 teintent le sol par biome (`_TeinteHerbe` / `_TeinteTerre` / `_TeinteDalles` : mousse sombre + dalles lavande en Forêt Pourpre, herbe cendrée + dalles améthyste-ardoise au Bornage) ; bandeau du Tuto ramené à 72 px (`HAMEAU DE LA VERNE`) et `NPC_chien` dégagé de sa caisse |
| **Passe visuelle 2** | `HudEsquive` + `PlayerMovement.FractionEsquivePrete` (jauge d'esquive cyan/recharge sur `HUD_Jeu.prefab` et `Tuto.unity`) + piste sombre distincte sous cadre doré pour `Barre_XP` (lisible dès 0 XP avec étiquette `XP`) ; Menu Principal hiérarchisé (`NOUVELLE PARTIE` or bruni + séparateur doré + pied de page cartouche 1 ligne avec `J CARNET`) ; identité visuelle dédiée du boss **Le Convoi** (`Tools/convoi_sprites_52.py` os-argent & cristal cyan 2 frames + `AC_Le_Convoi_Suite`/`Tete` + `EffetConvoi.cs` lien spectral ondulant et sceaux runiques rotatifs au sol) |
| **Chantier Combat 1** | Combo 3 coups (`1.0×` / `1.15×` revers / `1.55×` grande taille dorée), fente critique post-esquive (`1.45×`, arc cyan-or, étiquette `FENTE !`), input buffering (`0,14 s`) et recul ennemis (`PlayerAttack`, `AttackArea`, `PlayerMovement`, `MobHealth`, `JuiceCombat`) ; télégraphe visuel `0,36 s` avant charge sur `MobChomp` ; mécanique de **Superposition** sur **Le Convoi** (`EffetConvoi` : alternance ancré/déphasé `25 %`, Convergence `125 %` sur bascule ou rapprochement `< 2,4 u`, Phase 2 Surcharge `+32 %` vitesse) |
| **Chantier Roguelike 2** | **Le Rappel au Bourg** (`LORE.md` §7) : mourir en expédition (`ForetPourpre`, `LeBornage`, `Mirevaux`) renvoie au Village (`RAPPEL AU BOURG`, compteur `PlayerPrefs`), efface les acquis temporaires de la run tout en conservant le Carnet ; **Marques de Veillée** (`ChoixAmeliorationUI.cs` + `BossManager.cs` + `EtatRunJoueur.cs`) : 3 gestes tactiques tirés au sort parmi 6 après chaque boss d'expédition (`[1]`/`[2]`/`[3]` ou clic), appliqués immédiatement et persistants d'une strate à l'autre |
| 86 `ConstruireMirevaux.cs` | **3e zone d'expédition : `Assets/Scenes/Mirevaux.unity`** (6e scène du build, reliée depuis la victoire du Bornage via `Portail_Vers_Mirevaux`, `LORE.md` §8 & §10.1–10.2) : sprites 52° dédiés (`Tools/mirevaux_assets_52.py` — 10 façades plates sans intérieur, stèle du Greffe, grand cercle de veillée, 4 **Trous-en-forme-de-gens** `TrouSilhouette.cs`), découpes rectangulaires de dalles violettes de Vaudreuse, mot `RECENSER` & entrée `LA PLACE VIDE` dans `CarnetVeilleur`, et boss de contrôle de zone **`LaPlaceVide.cs`** (tenir le cercle jusqu'à 100 % face à 3 vagues d'échos + choix de Marque de Veillée) |

### La carte du Tuto — plan écrit dans le code, décor dans le style du Village

Décisions de l'auteur, **2026-12-19** : style du Village **sans murailles sur toute la carte**, puis
plan validé : **un seul chemin** du sud au nord, camp → clairière « frapper » (slimes seuls) →
« esquiver » (chargeurs) → mélange → ruines → arène, portail derrière les boss.

Deux outils, dans cet ordre (le premier appelle le second) :

| Menu | Fichier | Rôle |
|---|---|---|
| 79 | `ConstruireLaCarteDuTuto.cs` | **le plan** : chemin, clairières, ennemis, consignes, arène, collisions |
| 78 | `RefondreLeDecorDuTuto.cs` | **l'habillage** : sol splatmap, forêt, clôtures, lanternes, ruines, cristal |

**Toute retouche de la carte se fait dans le 79**, jamais à la main dans la scène : il recalcule tout.
Les anciens outils de forêt (`GenerateurForet`, `PoserLaForet`) écraseraient ce plan.

**Ce qui était cassé avant** : les 16 consignes hors de la carte, la zone de boss à côté du chemin,
les clôtures du camp sans collision. Vérifié après : tout est atteignable à pied, le portail est
inaccessible sans déclencher le combat, les 16 consignes se déclenchent sur le parcours.

**Combats joués le 2026-12-19** par un pilote sans esquive : 24 ennemis tués, victoire, portail, Village
chargé. Vie perdue : 50 (frapper), 50 (esquiver), **80 (mélange, la zone la plus dure)**, 70 (arène) ;
les montées de niveau soignent. Parcours d'environ 2 minutes, loin des 5 à 10 demandées pour plus tard.

**Peaufinage du même jour** (dans le 78) : le canal A du sol reste à zéro (c'est le sol sous le blé du
village, il faisait des plaques jaunes), le sous-bois est lu entre les cellules (marches rectangulaires),
et la prairie ne sème plus `fougere_herbes` (un bac à muret) ni `ble_dore_touffe`. La barre de vie et la
boîte de dialogue du Tuto sont ancrées en bas : centrées, la barre sortait de l'écran au-delà du 16:9.

> **Piège — tester l'accès avec la forme du joueur, au pas fin.** Des sondes carrées espacées d'une
> cellule ont déclaré le chemin libre alors que le joueur butait sous la porte nord : l'ancien portail
> gardait un collider de porte fermée de 1,1 × 0,1, passé entre deux sondes. Suivre `CHEMIN` avec la
> capsule (0,59 × 0,88) tous les 0,1.

> **Restent hors de la carte**, non traités : `FOWPlane` (brouillard de guerre, donc inactif) et
> `Brume`. Rebrancher le brouillard demanderait aussi de régénérer la carte FOV.

### Le rendu pixel art — à l'essai sur le Tuto

Retour de l'auteur, **2026-12-19** : « le jeu ne fait pas assez pixel art ». Parmi quatre rendus, il a
choisi d'**essayer** celui à 16 pixels par case, palette fixe et personnages cernés. **F2** compare avec
le rendu d'origine. **La palette a été abandonnée** le même jour (voir la section Moonlighter
ci-dessous) : le menu 80 ne sert plus qu'à revenir à cet ancien rendu.

| Fichier | Rôle |
|---|---|
| `Assets/Scripts/RenduPixelArt.cs` | entre la `PixelPerfectCamera` et `PostFX` : réduit de moitié, palette, contour |
| `Assets/Shader/MasquePersonnage.shader` | second passage qui repère les personnages visibles |
| `Assets/Editor/InstallerLeRenduPixelArt.cs` | menu **80** : fabrique la palette et pose le composant |

La palette a **48 couleurs + 16 réservées aux teintes rares**, lue en huit points de la carte, comparée
en **Oklab**. **Relancer le menu 80** quand le décor ou les personnages changent de teintes.

> **Piège — une palette se juge sur les grandes surfaces.** Comparée en RVB, elle donnait au dallage des
> plaques roses et aux cheveux du héros une teinte rose ; et selon le tirage de départ le dallage se
> coupait en deux tons. D'où Oklab, plusieurs tirages dont on garde le plus fidèle, et une couleur finale
> calée sur les pixels réels de chaque groupe.

> **Piège — la couche « interface » n'est pas l'interface.** Les habitants et une partie du décor du Tuto
> sont sur la couche 5, héritée de la racine du monde nommée `Canvas`. L'exclure du masque les effaçait.

**Demandé ensuite** : regénérer les sprites et les assets à la bonne taille (16 px par case : héros
17×29, puits 31×33, sapin 32×41). Un petit lot d'essai se valide avant le reste, sans écraser les
originaux.

**Essai du lot, 2026-12-19** (héros, puits, banc, sapin, tonneaux — rien n'est entré dans le projet) :
les images FLUX.2 Klein sont fidèles en grand, mais **moins bonnes en jeu** qu'une simple réduction des
originaux. Leurs couleurs saturées tombent mal sur la palette (toit du puits violet, banc rouge uni) et
le détail disparaît à 16 px. La réduction directe est instantanée ; en jeu elle diffère surtout des
images actuelles par le contour des objets. Choix en attente.

### « Le plus beau possible, proche de Moonlighter » — Village, Tuto et Forêt

Objectif donné par l'auteur le **2026-12-19**. Comparé aux captures officielles : Moonlighter rend en
pixels nets d'environ 480×270 (la même taille que notre rendu à 16 pixels par case), avec une lumière
dorée, des aplats chauds, des ombres nettes et un décor qui bouge. **La palette réduite à 64 couleurs
allait à l'encontre** : elle voile les dégradés ; sans elle, les couleurs d'origine tiennent.

Posé sur les trois scènes de jeu par le menu **81** (`InstallerLAmbianceMoonlighter.cs`), à relancer si
un générateur refait une caméra. Essayé sur le Village, puis étendu **à la demande de l'auteur** :

| Élément | Où |
|---|---|
| gros pixels sans palette, lumière dorée, vignette, contour | `RenduPixelArt` (`palette` vide, `chaleur`, `vignette`) |
| ombres plates qui ne s'additionnent pas (stencil) | `Shader/OmbreNette.shader` |
| vent sur les arbres et les plantes | `Shader/Vent.shader` |
| feuilles qui tombent ; pose des deux shaders à l'exécution, d'après le nom des sprites | `Scripts/AmbianceMoonlighter.cs` |
| plaques d'herbe dorée | `_Automne` du shader de terrain (0 sur le Tuto) |

| Lieu | Ambiance |
|---|---|
| Village | dorée, vignette du rendu (il n'a pas de PostFX), feuilles orange |
| Tuto | dorée, vignette de PostFX, feuilles orange |
| Forêt Pourpre | crépuscule violet (`teinteClairs` / `teinteOmbres`), teinte de PostFX gardée, pétales violets |

Sans PixelPerfectCamera, la caméra est à **8,4375** (270 pixels de haut, facteur entier en 1080p). Le menu,
déjà en pixel art, n'est pas touché.

> **Piège — deux étalonnages s'additionnent.** `PostFX` ajoutait saturation et contraste par-dessus les
> nôtres : l'herbe du Tuto devenait fluo. Le menu 81 les remet à 1 et coupe les lignes de balayage.

> **Piège — ouvrir une scène décharge les matériaux modifiés.** Sans `SaveAssetIfDirty` juste après
> `SetFloat`, le réglage est perdu sans message.

> **Piège — une couleur passée à un shader sans `Properties` n'est pas convertie.** En espace linéaire,
> le trait « presque noir » sortait lavande. De même, une branche de shader qui rend une couleur gamma
> doit la reconvertir, sinon l'image entière est délavée.

### Peaufinage « au max » (2026-12-20)

Demande de l'auteur : « peaufiner au max, tout parfait ». Deux choix lui ont été posés : les boss du Tuto
à la taille **« comme dans la forêt »**, et le muret de terrasse du Village **cassé en morceaux**.

| Menu | Fait |
|---|---|
| 81 `InstallerLAmbianceMoonlighter` | aussi : vie du décor (`PetiteVie` : fumées, braises, papillons, lucioles, poussière, rémanences), barres de vie au pixel (`BarresEnnemis`), décor qui s'efface devant le héros (`VoirDerriere`), flash blanc et éclats (`JuiceCombat` + `SpriteEclat`), PNJ qui respirent, `RafraichirLaVegetation` ; **désactive la PixelPerfectCamera du Tuto** (la vue changeait avec la taille de la fenêtre) |
| 82 `CorrigerLesEnnemis` | une fois : boss à l'échelle 1 avec les collisions de la forêt, collisions des petits ennemis remontées sur le corps, pivot de `slime_1` / `slime_2` recentré, ombres |
| 83 `RefaireLInterface` | HUD du Tuto en haut à gauche avec portrait, bandeau des consignes, fond de « [E] PARLER », rappel des touches dessiné (aussi dans `HUD_Jeu`) |

Sol : textures lisses dessinées par `Tools/textures_sol.py`, plantes par `Tools/touffes.py`.

**Après un menu 79 ou 78 (carte du Tuto), relancer 81, 82 et 83.**

> **Piège — aucun effet d'image après la réduction ne doit déplacer les pixels.** L'aberration chromatique
> de `PostFX` (0,22 sur le Tuto et la Forêt) passait après `RenduPixelArt` : environ la moitié des blocs
> n'étaient plus unis, et l'auteur voyait des « pixels de tailles différentes ». Sa base est à **0** ; seule
> la montée près de l'anomalie la rallume, volontairement. Vérifier en mesurant les blocs de 4×4 à 1080p.

> **Piège — tout effet doit passer par `Eclats.HorsMasque`.** Le contour des personnages se lit sur un
> masque : une particule ou une barre dessinée par-dessus le découpait, et tout avait l'air collé.

> **Piège — une ombre portée est un objet à part.** Le muret cassé sans ses `Ombre_Muret_*` redessinait le
> même trait continu en travers du village.

### La carte s'est agrandie — et les ancres se sont décollées

Décision de l'auteur, **2026-09-27**. `GenerateurForet.TAILLE` passe de **150 à 170**.
Le village fait 31 cellules et son ancre était en Y = 144 : il débordait de dix lignes
au nord, et la boucle de sol plantait sur `IndexOutOfRangeException`.

**Le piège n°1 — une ancre dérivée ne dépend pas d'un lieu, elle dépend d'un tableau.**
`Camp` et `Village` étaient `TAILLE / 2` et `TAILLE - 6`. Agrandir la carte les a donc
déplacés **sans que rien ne les signale** : le camp est resté en (75, 14) par chance
(170/2 = 85… et `PoserLaForet` a bien remposé la porte à **85** au lieu de 75). La
conquête : `TrouverOuvertureNord` calculait son centre par `taille / 2`.

Elles sont devenues des **constantes absolues** (`CAMP_X`, `CAMP_Y`, `VILLAGE_X`,
`VILLAGE_Y`) dans `GenerateurForet`, et les cinq autres fichiers qui recopiaient
`75` ou `taille / 2` lisent désormais ces constantes. Vérifié : **zéro occurrence
restante** de `TAILLE / 2` en dehors des commentaires.

> Cette duplication existait déjà — `75` était recopié dans `PoserLeMurDuCamp`,
> `PoserLaForet` et `GenerateurForet` — et elle ne s'est jamais révélée, jusqu'à ce qu'un
> changement de taille de carte la mette en défaut. **Une valeur recopiée n'a qu'une seule
> manière de se montrer fausse : qu'elle soit utilisée là où l'original ne l'est pas.**

**Le piège n°2 — un lieu au bord d'une carte n'est pas un cas particulier, c'est une
frontière.** Le village est en Y = 144 sur une carte de 170 lignes : il a désormais
25 lignes de forêt au-delà. Le poseur garde une garde explicite
(`Mathf.Min(TAILLE - 1, VY + DEMI)`) et **avertit** quand le village déborde, plutôt que
de laisser une boucle écrire hors du tableau.

### La quantification transforme une nuance en damier

Trouvé le **2026-09-27**, sur les 300 cellules pavées du village.

| | avant | après |
|---|---|---|
| Médiane de `pave_0` … `pave_3` | 132 / 142 / 142 / 132 | **142 / 142 / 142 / 142** |
| Écart max−min | 10 | **0** |

Les quatre tuiles ont la **même rampe** (114, 121, 132, 142, 152) — et des médianes
qui diffèrent de 10. Ce n'était pas la teinte : c'était la **répartition**. Le jitter
de `fabriquer_pave.py` s'applique **avant** `etirer_sur_la_palette`, qui ne compte que
cinq tons. La quantification ne fait pas qu'approximer, elle **discrétise** : tout
écart qui franchit un palier change le ton du pixel.

À ±0,135, le ton médian de 132 bougeait de ±18 — soit **1,5 palier**. La variante
changeait de ton, et quatre tuiles de même rampe posées au hasard faisaient un damier.
Porté à ±0,045 (±6 lum, **un demi-palier**), la nuance existe encore — deux pavés
voisins diffèrent pixel à pixel — mais plus aucune tuile ne change de ton.

> C'est le **même défaut de famille** que le `COEF_COURONNEMENT` mort à 1.00, et que
> le `COEF_COURONNEMENT` du pavage. Trois fois, le réglage était là, et le code ne
> l'appliquait pas — ou l'appliquait avant une transformation qui annulait son effet.
> **Un réglage appliqué avant une quantification n'est pas un réglage : c'est un
> tirage aléatoire dont on croit qu'il est petit.**

### Le village n'est pas un disque — et le bruit a une limite dure

Décision de l'auteur, **2026-09-29** : « je veux pas un village uniforme rond, on est
sur du pixel art, je veux pas de forme géométrique de construction ».

**CE QUI ALLAIT PAS, mesuré.** Le village était un disque parfait — `Mathf.Sqrt` sans
rien autour — et les maisons sur **trois anneaux concentriques**. Deux géométries, pas
une. Une figure de géométrie se voit.

**LA FORME, et ses trois termes** (`PoserLeVillage.RayonEn`) :

| terme | rôle | valeur |
|---|---|---|
| écrasement vertical | un village est plus large que haut | 0,72 |
| bruit de Perlin | des redents sans patron | ±2,5 cellules |
| un lobe, dans une direction | allonger le village comme le long d'un chemin | 5 cellules |

Le bruit est la **même technique** que les façades du camp (`DeformationDeFacade`), à
fréquence plus basse : une façade fait 30 cellules, un village 60.

**LA LIMITE DURE, et elle a coûté deux villageages fracturés.** À ±12 cellules de
bruit sur un rayon de 30 — soit 40 % — le village ne devenait pas irrégulier, il
devenait **fracturé** : mesure, **23 % du pavé en morceaux isolés**, et la clôture qui
traversait le village en diagonale. Un contour ne peut pas avoir des encoches plus
profondes que la moitié de son rayon sans se séparer de lui-même.

> **La règle : sur un rayon R, le bruit de bord ne dépasse jamais R/6.** Ici 5 sur 30.
> Assez pour que la forme cesse d'être un cercle, pas assez pour ouvrir une brèche.

**Les deux lobes s'annulaient.** La première version en mettait deux en sens opposés,
d'amplitude 5 et 4 : `cos(a-0,6)·5 + cos(a-0,6+π)·4` se réduit à `cos(a-0,6)·1` —
soit **une cellule** d'amplitude résiduelle. Ils ne cassaient rien. Un bruit est symétrique
en moyenne ; seul un lobe peut allonger un village.

**Une seule formule.** Il y avait `RayonEn(angle, x, y)` et `RayonEn(x, y)`, et elles ne
donnaient pas le même résultat : les lobes lisaient l'angle fourni, le bruit lisait la
direction de la cellule. Deux appels au même endroit donnaient deux rayons, et la diffusion
s'arrêtait sur la couture — d'où un village coupé en deux. Il n'y a plus qu'une formule,
qui déduit l'angle de la cellule.

**Vérifié après correction** : 1826 cellules de pavé, **0 isolée**, 100 % atteignable
depuis le centre. Le village est continu *et* irrégulier.

> **Piège de mesure — une formule qui renvoie toujours la même valeur ne mesure rien.**
> `RapportDeForme` appelait `RayonEn(a, VX, VY)`, où la distance est nulle : la fonction
> renvoyait `DEMI` par son cas de garde, et le rapport affichait « étendue 0 » quel que
> soit le village. Même famille que la colonne tombée dans la porte (§7) et l'herbe
> échantillonnée sur une bordure. **La position de mesure se demande, elle ne se devine pas.**


### Renommer une scène ne renomme pas ses références

Décision de l'auteur, **2026-09-27** : `Roguelike.unity` devient **`Tuto.unity`**. Le
GUID est conservé (`cb8de9bc…`), `EditorBuildSettings` suit tout seul.

**Le piège, et il est certain.** Renommer un fichier asset ne touche à **aucune** des
valeurs sérialisées qui le désignent par **nom**. Ici, il n'y en avait qu'une, et elle
cassait le jeu au démarrage :

- `MainMenu` ne lit pas un GUID, il lit un nom — `SceneManager.LoadScene(levelToLoad)` ;
- `levelToLoad: Roguelike` est **sérialisé dans `Menu.unity`**.

Après le renommage, ce champ pointait donc vers une scène inexistante, et le bouton
« Jouer » n'aurait rien chargé. `rename_asset` répond `success` : il a bien renommé le
fichier, et c'est tout.

**La parade, et elle est générale.** Après un renommage, chercher le **nom** de
l'asset dans `Assets/` et dans `ProjectSettings/` — pas seulement le GUID :

```powershell
Select-String -Path "Assets\**\*.unity","Assets\**\*.prefab","ProjectSettings\*.asset" -Pattern "Roguelike"
```

Et **relire sur disque** après toute écriture, jamais se fier à la réponse :

```powershell
Select-String -Path "Assets\Scenes\Menu.unity" -Pattern 'levelToLoad'
```

C'est le même piège que le pivot du sprite et que la hauteur de tuile : **une valeur
sérialisée continue de désigner ce qu'elle désignait, même quand ce qu'elle nomme a
changé de nom.** Seule une écriture explicite la corrige.

> L'outil qui a fait la correction (`RenommerLaSceneDuTuto.cs`) a été **supprimé** après
> coup : un renommage n'est pas une opération répétable. Ce paragraphe est ce qui reste
> de sa valeur — d'où la règle « garder le raisonnement, supprimer l'outil à usage unique ».

### Le mur — une cellule de large, et pourquoi pas deux

Décision de l'auteur, **2026-09-27**. Le mur fait **trois unités de haut** : deux de face,
une de couronnement. L'enceinte garde une cellule de large.

**Ce qu'un « rang intérieur » essayait de faire, et pourquoi il ne peut pas.** Une paroi
d'une cellule vue du ciel ne montre qu'une bande de couronnement : sur une façade, elle
n'a pas d'épaisseur et se confond avec le pavé. L'idée était d'ajouter une seconde rangée
pour que le mur ait deux cellules et que ses quatre côtés se lisent pareil. Elle a été
posée, générée, montée en place — et retirée, pour deux raisons mesurées :

- **Elle était posée à côté du mur, pas dessous.** La tuile intérieure occupait la case
  voisine *vers le centre du camp*. Or elle fait 2 unités de haut quand le mur en fait 3 :
  son sommet arrive donc toujours **une unité sous** celui du mur. Elle n'ajoutait jamais
  d'épaisseur — elle ne faisait que repeindre par-dessus.
- **Elle remplaçait le couronnement.** La pièce intérieure ne porte qu'une *face*
  verticale ; le couronnement est une *surface horizontale*. Les deux ne sont pas
  interchangeables, et poser l'une à la place de l'autre est une incohérence 2.5D, pas
  un réglage d'esthétique.

Le second point était le plus visible. Sur une façade qui court **nord-sud**, chaque
cellule a un mur au sud : les 12 cellules du mur est de `x=84` ont donc toutes reçu la
pièce intérieure, et leur dessus a été remplacé par une face. Résultat mesuré : une
bande sombre et uniforme de 12 cellules qui remontait à travers le camp pavé — l'inverse
de l'effet visé. Le mur horizontal, lui, était correct, ce qui masque le défaut sur une
vue d'ensemble.

**Ce qu'il faudrait pour un vrai mur épais** — pas une tuile posée à côté, mais deux
cellules **d'empreinte** : dilater l'enceinte vers l'intérieur, garder `mur3d_couvert` sur
la rangée nord, et refaire la collision, le sol du camp et la place des props. Le mur
passerait de 3 à 4 unités (face 2 + couronnement 2).

> **Piège général — une surface ne se remplace pas par une face.** En 2.5D vue de haut,
> `couronnement` = horizontal, `face` = vertical. Les deux se ressemblent en luminance
> moyenne et se substituents donc sans prévenir, alors qu'elles disent des choses
> opposées. Le test qui distingue : *quelle surface la caméra voit-elle ?* Couronnement
> sur une paroi vue du dessus, face sur un plan vertical. Un cas où l'un remplace l'autre
> est à considérer comme suspect avant d'être une question d'apparence.

#### Le dessus du mur doit être plus clair que le pavé — il ne l'était pas

Trouvé et corrigé le **2026-09-27**, en mesurant le rendu plutôt qu'en jugeant à l'œil.

| | avant | après |
|---|---|---|
| Couronnement (tuile) | 124 | **155** |
| Couronnement (rendu) | 112 | **148** |
| Pavé du camp | 129 | 129 (inchangé) |
| Herbe hors mur | 92 | 92 (inchangée) |
| Couronne / face | 1,53 : 1 | **2,03 : 1** |

**La cause n'était pas la texture, c'était un réglage mort.** `fabriquer_mur3d.py` déclarait
`COEF_COURONNEMENT = 1.00` — et ne l'utilisait nulle part. Le couronnement sortait donc de
`etirer()` à la valeur **brute** de la rampe. La règle écrite dix lignes plus haut dans ce
même fichier — « le dessus doit être le plus clair de toute la pièce » — était vraie, et le
code ne la respectait pas. Porté à `1.25` et réellement appliqué, après `etirer()` comme la
face.

**Pourquoi c'est un défaut et pas une préférence.** Le dessus d'un mur est une surface
horizontale surélevée : elle reçoit *plus* de lumière que le sol, et c'est précisément sa
clarté qui dit au joueur « on voit d'en haut ». À 124 contre 129, le mur était **plus sombre
que le pavé** — il se lisait comme un fossé, l'inverse exact de l'effet visé. Les lignes
d'arête, présentes une fois par cellule, l'abaissaient encore jusqu'à 112 au rendu.

**Vérifié après correction, au rendu** (mur sud, à l'ouest de la porte) :

| | valeur | rôle |
|---|---|---|
| Couronne (y 27) | **154** | surface horizontale, la plus claire |
| Face haute (y 26) | 68 | verticale, à l'ombre |
| Face basse (y 25) | 52 | verticale, au pied |
| Pavé du camp | 128 | sol |
| Herbe au nord | 129 | sol |

Rapport couronne/face = **2,98 : 1**. Les trois paliers sont strictement décroissants :
c'est exactement ce que la lumière zénithale impose, et le mur se lit comme un volume.

> **Piège de mesure — la hauteur d'une tuile ancree en bas, et la porte.** Une tuile
> posée en `(x, 25)` avec l'ancre `(0.5, 0)` occupe `y 25 → 28` : **la couronne n'est
> pas dans la cellule, elle est deux unités au-dessus.** J'ai d'abord échantillonné
> `y 25.05..25.9` en croyant y lire la couronne, et j'ai obtenu 52 — la face. Deux
> erreurs d'affectation dans la même prise, dont une **sur la porte** (x=75, y=25),
> qui n'est pas du mur. Les positions de mesure se demandent au plan, elles ne se
> devinent pas.

> **Piège de mesure — une valeur prise au mauvais endroit ne prouve rien.** J'ai d'abord
> mesuré « l'herbe » à 128, contre 92 aujourd'hui. L'échantillon tombait à cheval sur le
> bord du mur et sur sa ligne d'arête. Le même genre d'erreur que la colonne tombée dans
> la porte (§7) : une position non vérifiée donne une conclusion fausse, avec d'autant
> plus de force qu'elle a l'air précise. **Les positions de mesure se demandent au plan**
> (`SonderLaColonneDuMur` recensait colonnes et rangées), elles ne se devinent pas.

Restent 11 tuiles dans `Assets/TileSheet/Mur3D/` : 4 `mur3d` (face visible), 4
`mur3d_couvert` (face transparente), 3 `ombre3d`. Les 4 `mur3d_int` ont été supprimées,
et `Tools/comfyui/fabriquer_mur_interieur.py` est passé dans
`Tools/comfyui/archive/` avec son raisonnement.

> **Deux « rangs intérieurs » homonymes, à ne pas confondre.** Le *rang intérieur de la
> bande* (`SonderLaBandeDuMur`) est le bord de l'enceinte qui longe le camp — une notion
> de **plan**, toujours vraie. Le *rang intérieur du mur* (`mur3d_int_*`) était une
> **tuile** posée à côté du mur, retirée le 2026-09-27 parce qu'elle ne pouvait pas
> donner d'épaisseur. Même mot, deux choses sans rapport.


### L'Input System — lectures directes

Décision de l'auteur, **exécutée le 2026-09-13**. Le projet lisait l'Input Manager legacy
(`Input.GetKey`, `Input.GetAxisRaw`, `Input.GetMouseButtonDown`) ; il lit désormais le
périphérique directement. Onze sites de lecture, dans sept fichiers.

**Ce qui a été écarté, et pourquoi.** Un asset `.inputactions` avec un `PlayerInput` et des
callbacks aurait ajouté une couche d'indirection entre la touche et l'action, pour onze lectures.
Décision de l'auteur : **lectures directes** — `Keyboard.current` / `Mouse.current`, pas d'asset,
pas de wrapper généré, pas de nouvelle couche. Clavier + souris seulement.

**Aucun fichier n'a été ajouté à `Assets/` pour l'input.** Le `InputSystemUIInputModule` posé sur
les deux `EventSystem` référence son `m_ActionsAsset` par GUID `ca9f5fa95ffab41fb9a615ab714db018`
— c'est le `DefaultInputActions.inputactions` **livré dans le paquet**, sous
`Library/PackageCache/`, pas un asset du projet. Le seul fichier neuf est
`Assets/Scripts/TouchesClavier.cs`. Le `StandaloneInputModule` des deux `EventSystem`
(`Roguelike.unity`, `Menu.unity`) a été remplacé : c'était le **seul** composant resté sur le
backend legacy, et il ne porte **aucune** garde `#if ENABLE_INPUT_SYSTEM`.

> **« Both » et non « Input System Package (New) ». Vérifié, et c'est volontaire.**
> `activeInputHandler: 2` dans `ProjectSettings/ProjectSettings.asset`. Le projet contient encore
> du code qui lit l'Input Manager legacy, **tous hors de `Assets/Scripts/`** :
> `Assets/FOVMapping/Scripts/PlayerController.cs` (4 appels) et les exemples de TextMesh Pro
> (`CameraController.cs`, `TMP_TextSelector_A/B.cs`, `TMP_TextEventHandler.cs`). Passer en « New »
> seul casserait ces scènes-là **dans l'éditeur**. FOVMapping étant un outil que `Roguelike.unity`
> référence par GUID via `FOVMapArray`, on garde « Both ».

#### Le piège n°1 — `KeyCode` et `Key` ne partagent pas leurs valeurs

`DialogueUI.advanceKey`, `DialogueUI.skipKey` et `NpcDialogue.talkKey` étaient des champs
`KeyCode` exposés à l'inspecteur. `Keyboard` n'accepte que `Key`, et **le paquet ne fournit aucun
convertisseur** (vérifié : `ToKeyCode`, `FromKeyCode`, `KeyCodeToKey`, `KeyToKeyCode` — zéro
occurrence dans tout le runtime du paquet). Les trois champs sont donc devenus des `Key`.

Le problème : **changer le type ne change pas la valeur sérialisée**, qui reste un entier.
`KeyCode.E` valait **101**, et `Key` 101 vaut **F8**. `KeyCode.Space` valait **32**, et `Key` 32
vaut **R**. Sans réparation, les neuf champs de `Roguelike.unity` auraient silencieusement répondu
à F8 et à R — les dialogues seraient devenus injouables, sans le moindre message.

Les neuf valeurs ont été réécrites via le CLI (`Key.E` = 19, `Key.Space` = 1) puis relues sur
disque : `advanceKey: 19`, `skipKey: 1`, et `talkKey: 19` sur les sept PNJ. **Le piège vaut pour
tout champ `KeyCode` → `Key` futur** : l'inspecteur affiche « E » et « Space » dans les deux cas,
donc l'œil ne peut pas le voir.

#### Le piège n°2 — l'indexeur de `Keyboard` **lève**, il ne renvoie pas `null`

`Keyboard.current[touche]` **lève** une `ArgumentOutOfRangeException` hors bornes (`Keyboard.cs`,
indexeur `this[Key]`) au lieu de renvoyer `null`. `Key.None` vaut 0, donc `(int)key - 1` vaut −1 et
**sort déjà de la liste**. Un champ laissé à `Key.None` — ou une valeur legacy comme
`KeyCode.Mouse0` (323) — ferait planter `Update` **à chaque frame**, sans message.

D'où `Assets/Scripts/TouchesClavier.cs`, seul point de lecture pour `DialogueUI` et `NpcDialogue`.
Il passe par `allKeys`, qui ne peut pas lever. L'équivalence avec l'indexeur est exacte et vérifiée
à la source : `Keyboard.cs` documente `this[Key]` comme « equivalent to `allKeys[(int)key - 1]` »,
et `FinishSetup` écrit `m_Keys[i].keyCode = (Key)(i + 1)`. Regroupé dans un helper plutôt que
recopié dans les deux scripts — c'est exactement la duplication qui a fait diverger
`MobBasic`/`MobChomp`, puis `BossManager`/`MusicBoss`.

#### Le piège n°3 — un front lu dans `FixedUpdate` perd des appuis

`wasPressedThisFrame` **n'est pas** `Time.frameCount` : il compare `InputUpdate.s_UpdateStepCount`
(`ButtonControl.cs`), un compteur qui avance **une fois par pas d'entrée**, c'est-à-dire une fois
par `Update`. Or `PlayerMovement.FixedUpdate` tourne 0, 1 ou 2 fois par frame rendue. Un appui
tombé pendant une frame **sans pas physique** n'est donc jamais observé : l'esquive disparaît.

À 60 images par seconde pour un pas fixe de 0,02 s, la plupart des frames font 16,7 ms et
n'exécutent aucun `FixedUpdate` — l'appui est perdu une fois sur plusieurs, sans erreur et sans
trace. C'est le piège que la documentation Unity signale pour `GetKeyDown` dans `FixedUpdate`, et
c'est pourquoi l'ancien code lisait `Input.GetKey` — un **état**. `PlayerMovement` lit donc
`clavier.spaceKey.isPressed`, qui reproduit l'ancien comportement à l'identique, y compris le fait
qu'**Espace maintenu relance une esquive** dès que la récupération le permet.

Les quatre autres lectures (`PlayerAttack`, `PauseMenu`, `DialogueUI`, `NpcDialogue`) sont dans
`Update`, où `wasPressedThisFrame` est le bon outil et traduit exactement les `GetKeyDown`
d'origine.

#### Le clic sur l'interface n'attaque plus

Décision de l'auteur. `PlayerAttack` teste `EventSystem.current.IsPointerOverGameObject()`. Le
panneau de pause est **plein écran** : sans ce filtre, cliquer sur son bouton « Reprendre »
déclenchait une attaque en revenant au jeu. (`IsPointerOverGameObject` est bien redéfini par
`InputSystemUIInputModule` — vérifié — sinon le filtre serait resté sans effet.)

**Contrepartie acceptée** : un clic qui tombe sur le HUD n'attaque plus non plus.

> **Vérifié — le filtre ne peut pas avaler un clic destiné à un mob.** `IsPointerOverGameObject` ne
> voit que les canvas sondées par l'`EventSystem`, donc celles qui portent un `GraphicRaycaster`.
> Les **24 canvas `MobBar`** (barres de vie, en WorldSpace) n'en ont **aucun** : leurs
> `raycastTarget` sont inertes. Le seul canvas sondé est le HUD, dont la plus grande cible mesure
> 470×30 — aucune ne couvre l'écran.

#### La manette était déjà morte, et `InputManager.asset` ne sert plus à rien

Les axes `Horizontal`/`Vertical` de l'Input Manager portent bien des liaisons joystick, mais
`PlayerMovement` gate chacun derrière un `GetKey` sur une touche **clavier** (`a`/`d`, `w`/`s`) :
l'axe n'était lu que si une touche était enfoncée, si bien que **la manette ne l'atteignait
jamais**. Le code migré reproduit ce gate, donc la manette reste non jouable — c'était déjà le cas.

Vérifié dans `ProjectSettings/InputManager.asset` : `Horizontal` = `a` négatif / `d` positif,
`Vertical` = `s` négatif / `w` positif — ce qui donne exactement le `dir.x = droite - gauche` du
nouveau code, et confirme que les **flèches** ne déplacent toujours pas le joueur (elles sont
liées à l'axe, mais le gate ne les lisait pas).

> **Périmé depuis** : `PlayerMovement` lit désormais aussi les flèches (vérifié dans le code le
> 2026-12-19). La réplique du Sage qui les promet est donc juste.

**Conséquence à connaître** : cet asset (18 axes) n'est désormais **lu par rien**. Il reste en
place parce que « Both » est actif et que du code tiers le lit encore.

### L'orientation — le joueur regarde la souris

Décision de l'auteur, implémentée et vérifiée en exécution. Le sprite se tourne **en permanence**
vers le curseur, quantifié à la cardinale la plus proche ; la **hitbox** d'attaque, elle, pointe
l'angle **exact**.

L'art du personnage n'existe qu'en quatre directions — `Mouv_Gauche/Droite/Haut/Bas`, et aucune
diagonale, ni en marche, ni en esquive, ni en attaque. Le sprite ne *peut* donc pas montrer l'angle
exact ; c'est ce qui justifie les deux traitements.

- `OrientationSouris.cs` (sur `Player`) est le **seul écrivain** des paramètres d'orientation de
  l'animator. `PlayerMovement` les écrivait depuis les touches ; ces six écritures ont été retirées,
  car deux sources se combattraient — la dernière de la frame gagnerait et l'orientation
  clignoterait.
- `Horizontal`/`Vertical` sont les `m_BlendParameter`/`m_BlendParameterY` des **quatre** blend trees
  du controller `AC Player` (idle, marche, attaque, esquive). C'est le seul mécanisme qui choisit la
  direction : le controller n'a **aucune** transition conditionnée sur ces paramètres.
- Pendant un dialogue (`DialogueUI.IsOpen`), l'orientation est gelée, comme le déplacement et
  l'attaque.

**Conséquence assumée** : marcher à l'opposé du curseur joue l'animation de marche à l'envers — le
personnage « moonwalk ». C'est le prix de l'orientation souris avec un art à quatre directions.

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
- **Neutralisé le 2026-09-13** — c'était la ligne classée « Danger immédiat ». La note d'origine
  disait : « trois anciens générateurs écrivent `level_tiles.txt` dans un format que
  `LevelBuilder` ne sait pas lire. Une exécution malheureuse corrompt **silencieusement** le
  prochain build. » **Vérification faite, elle était fausse sur les deux points :**
  - ils sont **deux**, pas trois — `level_final.py` et `level_autotile.py`. Le troisième
    écrivain, `niveau_v2.py`, produit exactement le format attendu : c'est lui qui a généré le
    `level_tiles.txt` en place.
  - ce n'est **pas silencieux**. Les cinq menus de `LevelBuilder` ont été relus : chaque échec
    est un `Debug.LogError` suivi d'un `return`, **avant** `ClearAllTiles()`. Le fichier mal
    formé fait s'arrêter `ReconstruireSol` sur « entete de bornes illisible », sans toucher la
    scène.

  Le risque réel était autre, et il était bien réel : ces scripts **écrasent l'unique copie
  lisible** de `Tools/level_tiles.txt` (et de `level_tint.txt` pour `level_final.py`). Ce n'est
  pas la scène qui se corrompait, c'est la **donnée source** qui disparaissait — le niveau
  devenait non reconstructible.

  Les deux scripts sont **déplacés dans `Tools/archive/`** (`git mv`, historique conservé). Le
  déplacement neutralise **par construction** : ils résolvent leurs chemins par
  `os.path.dirname(os.path.abspath(__file__))`, donc depuis `archive/` ils ne trouvent plus leurs
  entrées — `level_murs.txt`, `level_data.csv`, restés dans `Tools/` — et échouent au premier
  `open`. **Vérifié en les exécutant** : `FileNotFoundError` sur `Tools/archive/level_murs.txt`
  dans les deux cas, md5 de `Tools/level_tiles.txt` inchangé avant et après
  (`d380cab1ac4342d8bbd2cdc2a7504510`). Voir `Tools/archive/LISEZ-MOI.md`.

## 6. Dette technique connue

**Corrigés** (correctifs écrits, recompilation et valeurs sérialisées vérifiées dans l'éditeur) :

- **La grille verte du camp.** Le sol pavé affichait un quadrillage vert sur toute la place.
  Ce n'était **pas** un défaut de pose : les six pièces « `TX Tileset Grass Pavement` »
  du pack contiennent, lues ligne par ligne, **19 à 30 % de pixels d'herbe**. Ce sont des
  dalles posées *sur* de l'herbe, conçues pour être éparpillées sur une prairie ; en
  dallage continu — ce qu'est une place pavée — leurs bords d'herbe dessinaient la grille.
  Aucune reprise de la pose ne l'aurait effacée.

  `Stone Ground` ne donnait rien de mieux : sur ses quinze pièces pleine pierre, **une
  seule** est réellement sans couture, et c'est un aplat uni. Le pack n'a pas de sol
  continu exploitable. Décision de l'auteur : **générer le pavage avec ComfyUI**.

  Chaîne retenue (`Tools/comfyui/fabriquer_pave.py`, vérifiée sur la capture du camp) :

  ```
  FLUX.2 Klein 9B + LoRA spritesheet, 1024
    → BOX 256                    (le pavé passe de 55 px à 14 px : 2 à 3 par tuile de 32)
    → découpe 32 × 32
    → jitter de teinte (les 4 variantes)
    → MIROIR                     (couture 0,0 mesurée)
    → étirement d'histogramme sur la rampe du jeu
    → quantification à 5 tons
  ```

  Mesures de sortie : couture **0,0 / 0,0**, teinte dominante **46-63 %**, joint **3-5 %**,
  couverture **100 %** de la cellule. Quatre tuiles en `Assets/TileSheet/Pave/`, posées par
  `InstallerLePave` (filtre **Point**, compression **nulle**, PPU **32** — sans quoi le
  dallage se floute et les joints disparaissent). `PoseDesBords` les charge en priorité et
  **replie sur le pack** si le dossier est absent.

  > **C'est l'amplitude du joint qui faisait le défaut, pas sa couleur.** Mesuré sur les
  > pièces du pack : dalle à 123 de luminance, joint à 109, soit un ratio de **0,88** —
  > un joint à peine plus sombre, donc invisible. Une première rampe à 0,65 fit revenir un
  > quadrillage **noir** au lieu du quadrillage vert. Changer la couleur du joint ne
  > supprime pas la grille ; changer son **écart** la supprime.

  > **Deux pièges, tous deux dans le domaine public.** Le *décalage-fondu* (rouler l'image
  > de la moitié et fondre) **ne garantit pas** la périodicité : coutures mesurées de 17 à
  > 35 sur une rampe de 60 unités. Le **miroir** est la seule méthode exacte — le bord droit
  > devient identique au bord gauche par construction. Et l'**autocorrelation est un
  > piège** : elle trouve une « période » dans le simple bruit de tramage (117 px puis
  > 127 px en tête, deux découpages sans aucun pavé). Elle classe, elle ne juge pas —
  > d'où le test de teinte dominante à 33 % qui rejette le bruit.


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

- **La mort était un cul-de-sac.** `PlayerHealth.Respawn()` remettait bien `Die` à `false`, mais
  **aucune transition n'écoutait ce paramètre** : l'état `Player Die` du controller `AC Player`
  était terminal (`m_Transitions: []`). Le joueur redevenait donc vivant et mobile
  (`rb.simulated = true`) **en restant figé sur la pose de mort, pour toujours**. Le bouton
  « Relancer » échappait au bug par accident — il recharge la scène. Le bouton « Reprendre », qui
  ranime sur place, y tombait en plein. Corrigé par une transition `Player Die → AM Player Idle`
  conditionnée sur `Die == false` (voir ci-dessous).

- **La musique du boss arrivait à plein volume au lieu de monter.** `BossManager.Crossfade` lisait
  `startIn` — le volume de la piste entrante — **avant** de la remettre à zéro, deux lignes plus
  bas ; puis il s'en servait comme origine du fondu. La remise à zéro était donc défaite dès la
  première frame : `Mathf.Lerp(1f, 1f, t)` vaut `1` pour tout `t`. La piste entrante **sautait** à
  plein volume pendant que seule la sortante s'effaçait — un fondu à moitié, sur la rencontre qui
  porte le climax du tuto. La scène rendait le défaut systématique : les trois `AudioSource`
  (`933868847` ambiance, `2026385775` boss, `1442869096` victoire) sérialisent tous `m_Volume: 1`,
  donc `startIn` valait toujours 1. Corrigé en supprimant la lecture : la source entrante vient
  d'être mise à zéro juste avant, **zéro est la seule origine possible** — et le fondu entrant
  s'écrit désormais `fadeIn.volume = t`.
  `MusicBoss` — la seconde implémentation du même fondu, **code mort** (GUID `b2bbc460…` présent
  nulle part hors de son `.meta`) — portait exactement le même défaut (`startA`), corrigé puis
  **le fichier supprimé** (décision de l'auteur : une duplication morte n'a pas à être maintenue à
  jour). Son commentaire d'origine décrivait d'ailleurs ce que le code **aurait dû** faire
  (« La musique entrante demarre immediatement, a volume nul ») et non ce qu'il faisait : le
  commentaire était juste, le code non.

### La reprise en place, et pourquoi elle est paramétrable

`GameOverManager.ResumeButton()` ranime le joueur **là où il est tombé**, sans recharger la scène :
position conservée, ennemis déjà tués conservés. C'est inhabituel pour un roguelike — mourir n'y
coûte rien — mais c'est **voulu dans le tuto**, où la mort ne doit pas sanctionner un joueur qui
apprend.

Le champ `repriseAutorisee` (vrai par défaut) porte ce choix. Quand il est faux :

- le bouton « Reprendre » est **masqué** — pas grisé, masqué : un bouton grisé laisse croire à une
  indisponibilité passagère, et le joueur chercherait pourquoi il ne peut pas cliquer ;
- `ResumeButton()` sort immédiatement, même si un appui arrivait malgré tout (bouton mal ciblé
  dans une future scène, ou appel programmé).

**À faire quand d'autres scènes existeront** : passer `repriseAutorisee` à `false` partout ailleurs
que dans le tuto. Aujourd'hui la scène `Roguelike` est la seule, donc le champ reste à vrai.

### Le flux de mort — les défauts frères

Le cul-de-sac de `Player Die` n'était pas seul. Un audit adversarial du flux
mort → écran de fin → réapparition (quatre cartographes sur des angles distincts, puis un
réfuteur indépendant par défaut remonté) en a trouvé quatre autres, tous vérifiés par lecture du
code et des valeurs sérialisées de la scène. Tous ont la même forme — **un état global figé que la
mort ne libère pas** — c'est-à-dire exactement le motif du `Player Die` sans transition.

- **La conversation n'était pas refermée.** `DialogueUI.IsOpen` n'est remis à `false` que par
  `Awake` et par `Close()`, et `Close()` n'était appelable que par la touche `E` du joueur.
  Mourir pendant un dialogue laissait donc le drapeau à `true` — or `PlayerMovement`,
  `PlayerAttack` et `OrientationSouris` sortent tous en tête tant qu'il vaut `true`. « Reprendre »
  ranimait un joueur **vivant mais paralysé** : ni déplacement, ni attaque, ni orientation, et la
  boîte de dialogue restait dessinée **par-dessus** l'écran de fin. Corrigé par
  `DialogueUI.ForceClose()`, appelé par `GameOverManager.OnPlayerDeath()`. La conversation n'est
  pas perdue : si le joueur ranimé reste à portée du PNJ, `E` la rouvre.
- **Le menu pause s'ouvrait par-dessus l'écran de fin.** `PauseMenu.Update()` ne testait que
  `gameIsPaused`. Échap sur l'écran de mort mettait `Time.timeScale` à 0 et affichait un panneau
  plein écran (`raycastTarget: 1`, frère **postérieur** de `GameOverMenu` dans le Canvas) qui
  **recouvrait** les boutons Rejouer / Reprendre / Menu principal — devenus incliquables. Corrigé
  par la propriété `GameOverManager.EcranDeMortAffiche`, **déduite** de `gameOverUI.activeSelf`
  plutôt que tenue dans un drapeau séparé : un drapeau finirait par se désynchroniser de
  l'affichage réel.
- **La réapparition ne donnait aucun i-frame.** `Respawn()` remettait `OnHitTime` à `0`, alors que
  tout autre dégât en accorde 0,76 s. Sur le chemin « Reprendre », qui ne recharge pas la scène, le
  mob qui a porté le coup fatal est resté sur le cadavre — l'écran de fin ne met pas le jeu en
  pause, et `MobBasic`/`MobChomp` poursuivent la position du joueur sans regarder son état. La
  capsule se réactivait donc **dans** son collider : le premier pas physique encaissait
  `damageCollision = 10` sans la moindre immunité. **Décision de l'auteur : parité** — la
  réapparition accorde la même durée qu'un coup normal, ce n'est pas un cas à part.
- **`OnHitTime` était le dernier 0,76 en dur du projet.** `TakeDamage()` l'écrivait en littéral,
  alors que le pendant mobile (`MobHealth.hitImmunityDuration`) était déjà devenu un réglage. Le
  champ `OnHitTime` exposé à l'inspecteur est une **minuterie**, pas un réglage : toute valeur
  saisie y était écrasée dès le premier coup reçu, sans aucun message — un réglage qui ne prend
  pas et ne le dit pas. Ajout de `PlayerHealth.hitImmunityDuration = 0.76f`, miroir exact du champ
  mobile ; la valeur est inchangée, seul le point d'écriture change.

Deux corrections de la même famille, **hors du flux de mort** mais trouvées par le même audit :

- **Les mobs ne s'arrêtaient pas pendant un dialogue.** Le joueur y est entièrement figé ; les
  mobs, eux, ne lisaient jamais `DialogueUI.IsOpen` et continuaient de poursuivre et de charger une
  cible immobile. Le joueur pouvait donc mourir au milieu d'une conversation sans aucun moyen de
  réagir — c'est ce qui rendait le premier défaut ci-dessus atteignable. **Décision de l'auteur :
  les mobs sont gelés pendant le dialogue**, comme le joueur (`MobBasic` et `MobChomp`, sortie en
  tête de `FixedUpdate`, avec `IsMoving` retombé pour ne pas figer le mob sur une pose de marche).
- **Le dialogue ignorait la pause.** `NpcDialogue.Update()` et `DialogueUI.Update()` lisaient `E`
  sans test de pause : une conversation pouvait s'ouvrir et défiler alors que `Time.timeScale`
  valait 0, dessinée **au-dessus** du menu de pause, et le joueur la retrouvait à moitié avancée en
  reprenant. L'entrée est désormais gelée pendant la pause. Le **texte**, lui, continue de s'écrire
  (`WaitForSecondsRealtime`) : c'est un choix assumé, on n'y a pas touché.

Trois derniers défauts de la même famille, tous `mineur` et **sans effet visible aujourd'hui**,
corrigés dans la foulée :

- **`hitCooldown` était un réglage qui ne réglait rien.** Le champ était déclaré trois fois
  (`MobBasic`, `MobChomp`, `PlayerMovement`), documenté « Temps de récupération entre chaque coup »,
  et **lu nulle part** dans tout `Assets/Scripts`. La cadence réelle des dégâts de contact est celle
  du rebond (`bounceCooldown`, 2 s en scène) ; côté joueur, c'est
  `PlayerHealth.hitImmunityDuration`. La scène serialisait `hitCooldown: 0` sur les 24 mobs et `3`
  sur le Player — deux valeurs qui n'ont jamais rien gouverné. **Supprimé plutôt que branché**,
  comme `dodgeDistance` avant lui : le brancher aurait changé le ressenti, ce qui est une décision
  d'équilibrage, pas une réparation.
- **`DontDestroyOnLoadScene.objects` est vide** (`objects: []`, `Roguelike.unity`). Les deux boucles
  du script — `Awake` et `RemoveFromDontDestroyOnLoad` — itèrent donc dans le vide : le mécanisme de
  persistance du projet est inerte **dans les deux sens**. Le commentaire de `RetryButton()` qui
  justifiait l'ordre « soigner puis recharger » par un joueur « qui survit via
  `DontDestroyOnLoadScene` » décrivait un cas impossible ; il est réécrit. L'appel est conservé — il
  est correct, sans effet observable, et c'est le seul ordre qui tienne si le tableau est rempli un
  jour.
- **`DialogueUI.IsOpen` survivait à sa scène.** Le chemin réel n'était pas le retour au menu depuis
  l'écran de mort — la mort ferme déjà la conversation — mais **`PauseMenu.LoadMainMenu()`** : Échap
  n'est pas bloqué pendant un dialogue (la garde de `DialogueUI.Update` ne coupe que `E` et
  `Espace`), et la scène `Menu` ne contient aucun `DialogueUI` — vérifié, le GUID du script
  n'apparaît que dans `Roguelike.unity` — donc rien n'y remettait le drapeau à `false`.
  `DialogueUI.ForceClose()` est désormais appelé par `PauseMenu.LoadMainMenu()` et par
  `GameOverManager.ResetGlobalState()`. Sans effet visible aujourd'hui, mais la protection est
  fragile : `Awake()` remet bien `IsOpen` à `false` au chargement d'une scène qui contient un
  `DialogueUI`, **à condition que l'ancienne instance ait été détruite** — le retour anticipé
  `if (instance != null && instance != this)` protège exactement le cas où elle ne l'est pas, celui
  d'un `DialogueUI` passé en `DontDestroyOnLoad`.

- **L'esquive survivait au dialogue qui l'interrompait.** `PlayerMovement.FixedUpdate` sort en tête
  quand `DialogueUI.IsOpen`, **avant** la remise à `false` de `IsDodge` et **avant** le bloc qui rend
  son collider au joueur. Un dialogue ouvert en plein dodge laissait donc `IsDodge` à `true` et le
  `CapsuleCollider2D` **désactivé pendant toute la conversation** — joueur invulnérable tant que la
  boîte restait ouverte, et esquive qui reprenait ensuite où elle s'était arrêtée, décalant d'autant
  la récupération. Sans conséquence aujourd'hui (les mobs sont gelés pendant un dialogue), mais
  l'invariant « capsule désactivée = esquive en cours » était faux.
  **Décision de l'auteur : la conversation interrompt l'esquive**, elle ne la met pas en attente —
  comme le déplacement, qui est purement coupé. Le reliquat est abandonné et la capsule rendue
  immédiatement. Le cooldown, lui, **reste consommé** : le rembourser permettrait d'esquiver,
  d'ouvrir un dialogue et de récupérer l'esquive autant de fois qu'on veut.
- **Le joueur mort pouvait encore frapper.** `PlayerAttack.Update` ne testait que `DialogueUI.IsOpen` :
  rien n'y lisait la mort, alors que l'écran de fin ne désactive pas le script (`m_Enabled: 1` sur le
  composant) et ne met pas le jeu en pause. Or le bouton Unity se déclenche au **relâchement** du clic,
  `Input.GetMouseButtonDown` à l'**appui** : le clic sur « Reprendre » — en fait **n'importe quel clic
  gauche** sur l'écran de fin, le bouton n'étant que le cas où l'on voit les deux effets — partait donc
  en attaque **avant** `Respawn()`. La hitbox s'ouvrait, `IsAttack` passait à `true`, `timeAttack`
  s'armait pour 0,5 s. Pendant la mort elle-même les dégâts ne partent pas — `rb.simulated = false`
  sort la hitbox de la simulation — mais l'attaque restait **armée après la ranimation** : le joueur
  ressuscitait en plein coup, avec une zone active capable de toucher le mob qui venait de le tuer, de
  le tuer à son tour, et de monter de niveau (`MobHealth` crédite l'XP sans condition, et `PlayerLevel`
  augmente les dégâts et soigne à fond). Corrigé par une garde unique en tête de `Update`, alimentée
  par `PlayerHealth.EstMort` — et non par l'écran de fin : un `gameOverUI` mal câblé ne peut pas rendre
  muet un drapeau du joueur. Le test est écrit pour **ne jamais bloquer** si le singleton manque : un
  joueur qui ne peut plus attaquer du tout serait bien pire que le défaut corrigé.

  > **Correction d'une affirmation trop forte.** La première rédaction présentait `isDead` privé comme
  > « la cause racine » du défaut. C'est faux, et la relecture adversariale l'a montré : l'information
  > était déjà atteignable par trois canaux publics — `currentHealth`, `PlayerHealth.instance`, et le
  > bool `Die` de l'animator, que `PlayerAttack` détient déjà. Le code ne testait pas la mort parce que
  > **personne ne l'avait écrit**, pas parce que c'était impossible. `EstMort` reste le bon choix — le
  > drapeau qui fait autorité pour `TakeDamage` et `Die` — mais c'est une commodité, pas la levée d'un
  > verrou.

- **Le cadavre pouvait encore esquiver.** `PlayerMovement.FixedUpdate` ne gardait lui aussi que
  `DialogueUI.IsOpen` : la mort n'y était pas lue. Sur l'écran de fin, `Espace` lançait donc une
  esquive — `IsDodge` passait à `true` et le `CapsuleCollider2D` était désactivé, le bloc de fin de
  `FixedUpdate` ne connaissant que `IsDodge`. Sans effet pendant la mort (`TakeDamage` sort déjà sur
  `isDead`), mais le joueur **ressuscitait en plein dodge**, avec l'invulnérabilité de l'esquive
  par-dessus les i-frames de réapparition — exactement la fuite d'état que le projet avait déjà
  corrigée deux fois (le rebond, puis le dialogue). Corrigé en rangeant la mort dans la **même garde**
  que le dialogue, qui sort avant la lecture d'`Espace` : aucune esquive ne peut plus démarrer sur un
  cadavre.

  Reste écarté volontairement : `OrientationSouris` laisse aussi le cadavre pivoter vers la souris.
  C'est invisible — l'écran de fin couvre la scène — et sans conséquence depuis que l'attaque est
  refusée. Non corrigé, et documenté comme tel.

> **Requalifié — pas corrigé.** Les 9 statiques (`public static X instance`) pointent bien des objets
> détruits après un retour au menu, mais **chaque consommateur les teste** — vérifié ligne à ligne :
> toutes les lectures du dépôt sont gardées, y compris les helpers statiques internes
> (`MessageDisplay.IsBusy`, `DialogueUI.Show/Close`). Unity fait de toute façon passer un objet
> détruit pour `null` : le `!= null` répond faux, et le comportement est **identique** à celui d'un
> vrai `null`. Trois des neuf (`MessageDisplay`, `DialogueUI`, `PlayerMovement`) n'ont même aucun
> consommateur externe. **Décision de l'auteur : ne rien changer, documenter** — corriger demanderait
> un mécanisme neuf pour zéro effet observable.
>
> **Le piège à consigner.** Remettre les statiques à zéro dans `GameOverManager.ResetGlobalState()`
> paraît le geste évident, et il est **nuisible** — mais seulement par le chemin « Reprendre », et
> seulement après le premier appui. `ResumeButton()` appelle `ResetGlobalState()` **sans recharger la
> scène** : le premier clic fonctionne (`Respawn()` passe avant), puis les objets restent vivants avec
> `instance` à `null` pour le reste de la session — et rien ne les réarme, `instance = this` n'existant
> que dans les neuf `Awake`, sans aucun `FindObjectOfType` dans `Assets/`. La mort suivante n'appelle
> plus `OnPlayerDeath()` : **plus d'écran de fin**, `rb.simulated` reste à `false`, `Die` reste à
> `true`. C'est un **soft-lock**, pas un blocage total — Échap rouvre le menu pause et « Menu
> principal » reste atteignable. Les dégâts collatéraux débordent l'écran de fin : `PlayerLevel` ne
> crédite plus d'XP, `BossManager` coupe `PostFX` et `ArenaTrigger`, `DialogueUI` rend `ForceClose()`
> inopérant, et `PlayerHealth` figerait `peutAgir` à `false` dans `PlayerAttack`. Sur « Relancer » et
> « Menu principal », la même remise à zéro serait **sans effet** : les objets y sont déjà détruits,
> donc déjà « `null` » au sens d'Unity. Toute remise à zéro devrait passer par
> `SceneManager.sceneUnloaded`, qui ne se déclenche que quand les objets meurent réellement.
>
> **Tranché** : `DontDestroyOnLoadScene` **reste tel quel** — gardé inerte et documenté comme tel,
> à remplir le jour où une transition de scène devra conserver quelque chose (le passage du tuto au
> monde, par exemple). Le script et ses deux appels ne sont pas retirés.

**Vérifié en main** :

- **Le ressenti de combat a été joué et validé par l'auteur** (2026-09-13). Les correctifs
  d'attaque, d'esquive et de rebond ci-dessus, jusque-là vérifiés par lecture du code seulement,
  le sont désormais manette en main — ainsi que la visée souris (§5).
- **Le flux de mort a été rejoué et se comporte comme prévu** (2026-09-13, retour de l'auteur).
  Les quatre scénarios qui étaient le point faible du chantier — tout le reste n'ayant été
  vérifié que par lecture du code — sont passés en jeu :
  1. mourir, cliquer « Reprendre » — le sprite repart en idle, le joueur se déplace ;
  2. mourir pendant un dialogue, cliquer « Reprendre » — le joueur bouge et attaque, et la boîte
     de dialogue n'est plus dessinée ;
  3. Échap sur l'écran de fin — rien ne s'ouvre, les trois boutons restent cliquables ;
  4. « Reprendre » collé au mob qui vient de tuer — pas de dégâts encaissés immédiatement.
  Les correctifs du flux de mort ne reposent donc plus sur la seule lecture du code.

- **Les trois chantiers suivants ont été joués et validés par l'auteur** (2026-09-13). Ils ne
  reposent donc plus sur la seule lecture du code :

  1. **La migration vers l'Input System.** Elle était bloquée par un redémarrage d'Unity — le
     backend natif ne se charge qu'au démarrage de l'éditeur, et dans la session précédente la
     sonde disait `clavier=NULL | souris=NULL | peripheriques=0`. Après redémarrage, les onze
     sites fonctionnent : déplacement, esquive sur Espace, attaque au clic gauche, pause sur
     Échap, `E`/`Espace` chez les sept PNJ, **le filtre de clic sur l'interface**, et les
     **boutons des deux menus** — c'est ce dernier point qui manquait, et c'est la portée du
     remplacement d'`EventSystem`.

     Mesuré au banc avant la validation manuelle, sur deux exécutions complètes :
     `IsPointerOverGameObject` distingue bien le HUD du monde, un clic sur le HUD ne déclenche
     pas d'attaque (`timeAttack` reste à 0,00) et un clic dans le monde en déclenche une
     (`timeAttack` monte à 0,50, soit `initialTimeAttack`). **Les deux moitiés comptent** : le
     test du HUD seul passerait aussi si le filtre avalait *tous* les clics. Le banc a été
     supprimé après usage — `Assets/` n'en contient plus une seule occurrence.

  2. **Le fondu musical**, écouté et validé. Il n'était vérifié que par lecture du code, par la
     recompilation et par les valeurs sérialisées — c'est-à-dire par tout sauf l'oreille, seul
     juge en matière de son. Entrée dans l'arène : la piste de combat **monte** depuis le
     silence pendant que l'ambiance s'efface (`fadeDuration: 1`), au lieu de sauter à plein
     volume. Enchaînement de victoire validé aussi.

  3. **Les correctifs d'interruption**, joués manette en main :
     1. **esquive interrompue par un dialogue** — à la fermeture, le joueur est au repos,
        mobile, capsule active, et le cooldown d'esquive est bien consommé ;
     2. **attaque refusée une fois mort** — « Reprendre » ne rejoue pas l'animation d'attaque et
        ne repart pas avec une hitbox armée ;
     3. **esquive refusée une fois mort** — `Espace` sur l'écran de fin ne lance rien, et le
        joueur revient sans invulnérabilité d'esquive par-dessus les i-frames de réapparition.

**Changements de scène du 2026-09-13 (décisions de l'auteur)** :

- **`LE SAGE` ne promet plus les flèches.** Sa cinquième réplique disait
  `MARCHE AVEC Z Q S D — OU AVEC LES FLECHES.` Or les flèches n'ont **jamais** déplacé le
  joueur : l'ancien code liait bien les flèches à l'axe `Horizontal`/`Vertical`, mais ne lisait
  cet axe que derrière un `GetKey` sur `A` ou `D` — la migration a reproduit ce gate à
  l'identique. Le texte est devenu `MARCHE AVEC Z Q S D OU AVEC LES FLECHES.`, sans tiret
  cadratin. Décision : **corriger le texte**, pas brancher les flèches — c'est le seul correctif
  qui ne déborde pas du chantier de migration, qui reproduisait le comportement existant.
- **`autoStart` est à `0` sur les sept PNJ.** `LE SAGE` le portait à `1` avec un
  `interactionRadius: 6.6`, et le joueur apparaît **dans** ce rayon : la conversation s'ouvrait
  seule au lancement et le figeait jusqu'à `E`. Le Sage se comporte désormais comme les six
  autres — on s'approche, on appuie sur `E`. Son `interactionRadius: 6.6` est conservé (les
  autres sont à 2,7) : c'est un confort de portée, il ne déclenche plus rien tout seul.
  `CLAUDE.md` décrivait `autoStart` comme voulu pour un tuto ; la règle reste vraie, elle ne
  s'applique simplement pas à ce spawn-ci.

> **Piège recontré — `set_component_properties` ment sur les tableaux.** Les deux changements
> ci-dessus sont passés par le CLI. `autoStart`, un booléen, est passé du premier coup. La
> réplique, elle, a demandé **quatre** appels : `set_component_properties` répondait
> `"success": true` **et renvoyait dans sa réponse le tableau corrigé**, alors que ni la scène
> en mémoire ni le disque ne changeaient. La route qui écrit est
> `set_serialized_field --field "lines.Array.data[4]" --value "..."`, et le chemin exact se lit
> avec `get_serialized_fields --component <Type>`. **Ne jamais croire la réponse d'une
> écriture : relire.** C'est le même piège que `recompile` qui répond `up_to_date` (§7).
> Deux dégâts collatéraux ont été causés puis réparés par ces essais : la sixième réplique
> (« LA SOURCE EST AU NORD… ») avait été perdue, et l'apostrophe de « QUELQU'UN » mangée par le
> JSON. Les deux sont restaurés et relus sur disque.

   de pavé que la seconde. **Les cinq parcelles non pavées autour du camp ne sont pas un
   défaut** : c'est l'enceinte, et elle est faite de prefabs (piliers, briques), pas de
   tuiles. Une cellule `Enceinte` laisse donc voir de l'herbe en dessous, **par conception** —
> une sonde qui lit « pas de tuile `Enceinte` » comme « herbe » signalera une fausse
> alerte. Les 622 pavés et les 107 cellules d'enceinte s'additionnent : 729 des deux côtés.

**Le village n'existe pas encore.** Le camp est en (75, 14) sur une carte de 150×150, le
village en (75, 144) — soit **au bord nord de la carte**, et le chemin s'y arrête. La
frontière est donc un **bord de carte**, pas un trou : 26 % de la capture du village est du
hors-carte noir, et c'est exact. **Décision de l'auteur (2026-09-27) : ne rien faire pour
l'instant** — la transition de scène se fera quand la scène existera. Aucun code de
chargement de scène n'existe depuis `Roguelike` à ce jour.

**Nettoyage** :

- **`Tools/vues/` est ignoré par git** (règle ajoutée le 2026-09-27). C'est le dossier
  d'**écriture** de `CaptureVues.cs` : chaque appel y dépose un PNG, soit 20 Mo de
  captures de travail que `Capturer()` reconstruit en une seconde. **La règle ne touche
  pas aux fichiers déjà suivis** — les six vues de référence (camp, avenue, ruines,
  arène, anomalie, cratère) restent dans le dépôt. Pour en ajouter une malgré la règle :
  `git add -f Tools/vues/<nom>.png`.
- **Les sondes `Sonder*.cs` se suppriment après usage**, sauf celles qui mesurent un
  état durable (`SonderLaHauteurDuMur`, `SonderLaBandeDuMur`, `SonderLEpaisseurDuMur`).
  Trois sondes ont été supprimées le 2026-09-27 parce qu'elles testaient des choses
  devenues fausses : `SonderLeRangInterieur` (rang intérieur retiré), `SonderLeMurDuCamp`
  et `SonderLaFacade` ne dupliquaient plus rien. **Une sonde qui ment est pire
  qu'une sonde absente** : elle donne une réponse fausse avec l'air d'une mesure.
- **`01_camp.png` est une vue de référence, pas une capture de travail.** Elle est suivie
  par git, donc `.gitignore` ne la protège pas : la régénérer la modifie. C'est
  volontaire — le camp ayant changé, la référence doit suivre — mais c'est un point à
  vérifier avant chaque commit (`git status` la fait apparaître).
- **Vérifier l'intégrité des `.meta` après tout nettoyage.** C'est un piège récurrent du
  projet : un `delete_asset` mal ciblé laisse un `.meta` sans asset, et un asset ajouté à
  la main s-importe avec un GUID neuf qui casse les références. La vérification tient en
  deux lignes, et elle vaut à chaque fin de chantier :
  ```powershell
  Get-ChildItem "Assets" -Recurse -Filter "*.meta" | ForEach-Object { $a=$_.FullName -replace '\.meta$',''; if (-not (Test-Path $a)) { "ORPHELIN : " + $_.Name } }
  ```
- **`Assets/Settings/InputManager.preset` est un orphelin** (54,3 Ko, 1 826 lignes). Il déclare
  `m_Axes.Array.size: 30` et remplit les indices 0 à 29, alors que l'asset vivant
  `ProjectSettings/InputManager.asset` en compte **18**. Son GUID (`d32a4a57bc95762439c2efe1c9c03c3a`)
  n'apparaît **nulle part** dans `Assets/` ni `ProjectSettings/` : c'est un preset jamais appliqué.
  Il est suivi par git. **Sans danger aujourd'hui** — rien ne le référence, et depuis la migration
  plus rien ne lit les axes legacy — mais l'appliquer un jour remplacerait 18 axes par 30 sans
  prévenir. À supprimer, ou à garder en le sachant.
- `Assets/Scripts/Bounce.cs` n'est référencé par **aucune** scène ni prefab — code mort.
- **Cinq scènes et prefabs de démonstration portent encore un `StandaloneInputModule`**, donc
  restent liés au backend legacy : `Assets Market/Fantasy Wooden GUI Free/Scene/Demo.unity`,
  `OArielG/2DSimpleUIPack/Examples/Scenes/Main-Menu-Example.unity` et son
  `Examples/Prefabs/Canvas.prefab`, `SimplePixelUI/ExamleScene.unity`, `TextMesh Pro/Examples &
  Extras/Scenes/12a - Text Interactions.unity`. **Aucun n'est dans `EditorBuildSettings`**, qui ne
  liste que `Menu` et `Roguelike` : c'est inerte. C'est aussi la raison de garder
  `activeInputHandler: 2` plutôt que « New » seul.
- **`Assets/Scripts/MusicBoss.cs` supprimé** (2026-09-13). Son GUID (`b2bbc460…`) n'apparaissait
  nulle part dans `Assets/` hors de son propre `.meta` — aucune scène, aucun prefab, et le nom
  « MusicBoss » n'apparaissait que dans le fichier lui-même. Supprimé via `delete_asset` (le `.meta`
  est parti avec), sans orphelin. C'était la seconde implémentation du fondu de `BossManager`, et
  elle avait déjà divergé — la garder aurait condamné la prochaine correction musicale à être
  écrite deux fois.
- **Deux scènes de travail supprimées** (`Roguelike_Forest.unity`, `Menu_test.unity`, 2026-09-13).
  Aucune des deux n'était dans `EditorBuildSettings` — qui ne liste que `Menu` et `Roguelike`,
  seules scènes actives — et ni l'une ni l'autre ne contenait un seul système de jeu : une Grid,
  deux Tilemaps, une caméra et un Canvas pour la première ; caméra, Canvas et EventSystem pour la
  seconde. Supprimées via `delete_asset`, sans `.meta` orphelin.
- `Assets/Scenes/SampleScene.unity` reste présent mais **désactivé du build** (`enabled: 0`) —
  c'est la scène par défaut d'Unity, sans rapport avec le projet.
- `Assets/Scenes/New Folder/` est un dossier **vide** — reste d'une création accidentelle.
- `Assets/FOVMapping/` est un outil tiers dont la scène est désactivée du build.
- Le client Unity Version Control n'est pas configuré, ce qui produit 4 erreurs console
  bruyantes et sans rapport avec le projet (`client.conf not found`).

## 7. Aide-mémoire CLI

> **Jouer le jeu depuis le CLI — ce qui marche et ce qui ne marche pas (2026-12-18).**
>
> - **Le build WebGL est le banc le plus fiable.** `unity command build --target WebGL --outputPath <dossier hors projet> --confirm true`
>   (~100 s en incrémental), un `python -m http.server` sur le dossier, puis le navigateur intégré : de vrais clics et de
>   vraies touches, et la console du navigateur montre les erreurs propres à WebGL (c'est comme ça qu'on a trouvé le
>   `Kernel 'ReadPixels' not found` de `FOVManager`, invisible dans l'éditeur).
> - **Injecter des entrées dans l'éditeur dépend du focus de la fenêtre Unity.** `InputSystem.QueueStateEvent` pose la
>   touche ou le clic, mais `backgroundBehavior = ResetAndDisableNonBackgroundDevices` remet le clavier à zéro tant que
>   `Application.isFocused` est faux — ce qui est le cas par défaut depuis le CLI. `unity command editor_focus` ramène la
>   fenêtre devant, **mais ne réussit pas à chaque fois** : toujours vérifier `Application.isFocused` dans le banc.
>   Constaté le 2026-12-18 : avec `isFocused = true`, un clic gauche injecté sur un slime lui retire 25 PV (75 → 50 → 25 → 0),
>   **un seul coup par clic** (les deux colliders du mob ne doublent pas les dégâts), sans erreur — l'attaque réelle est
>   donc vérifiée. Avec `isFocused = false`, le clavier (`E`) s'enregistre (`isPressed`) mais n'ouvre pas le dialogue : non
>   concluant, à ne pas lire comme un défaut.
>   **`E` a été vérifié de bout en bout dans le build WebGL** (vraies touches dans le navigateur) : il ouvre le dialogue du
>   Sage au spawn du Tuto et le fait avancer, sans erreur console.
>   **Le déplacement se teste aussi dans le navigateur** : `key w repeat 100` ne bouge rien (chaque appui est trop bref pour
>   `FixedUpdate`, qui lit `isPressed`), mais un `KeyboardEvent` `keydown` synthétique envoyé au `window` et au `canvas`, suivi
>   d'un `keyup` 1,5 s plus tard (`javascript_tool`), fait avancer le joueur du Village jusqu'à la place du puits (2026-12-18). Aucun réglage d'`InputSettings` n'y a rien changé. Pour la logique pure, l'appel
>   direct (`TakeDamage`, `DialogueUI.Open`, `TransitionScene.ChargerScene`) depuis une classe d'éditeur temporaire reste
>   le plus fiable.
> - **`capture_game_view --source screen`** pour voir le HUD et les dialogues (la source `camera` ne les montre pas).
> - **Une `eval` ne peut pas contenir de littéral de chaîne** : une classe d'éditeur temporaire avec des méthodes nommées
>   est plus simple que d'écrire les chaînes caractère par caractère. Elle se supprime après usage (§6).
> - **Les ennemis ne doivent pas être à portée de poursuite de l'arrivée.** `MobBasic` poursuit dans un rayon de 8 : tout
>   ennemi plus proche que ça d'un point d'apparition attaque le joueur avant qu'il ait bougé. La ForetPourpre l'a
>   démontré (20 PV perdus en 3 s à l'arrivée) ; les deux premiers slimes sont désormais à plus de 9,9 unités de (0, 16).
> - **Unity re-sérialise `Oswald Bold SDF.asset` (pack TextMesh Pro) à chaque ouverture** : `git checkout --` sur ce
>   fichier avant de commiter.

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

> **Prouver qu'une modification est bien compilée.** `recompile` qui répond `up_to_date` ne suffit
> pas : il dit que *cet* éditeur n'a rien à recompiler, pas que l'assembly chargé contient la
> dernière écriture. Et le `target.port` de la réponse n'est pas une preuve non plus — plusieurs
> éditeurs peuvent coexister sur ce projet. La sonde qui tranche compare les deux dates :
>
> ```bash
> unity command eval 'var cs = Application.dataPath + "/Scripts/<Fichier>.cs"; var dll = System.IO.Path.GetFullPath(Application.dataPath + "/../Library/ScriptAssemblies/Assembly-CSharp.dll"); return "cs=" + System.IO.File.GetLastWriteTime(cs).ToString("o") + " | dll=" + System.IO.File.GetLastWriteTime(dll).ToString("o");' --format json
> ```
>
> Si `dll` est **postérieur** à `cs`, l'assembly compilé contient la modification — la question est
> close. Les scripts de jeu vont dans `Assembly-CSharp.dll`, ceux de `Assets/Editor/` dans
> `Assembly-CSharp-Editor.dll`. C'est la méthode à préférer à « quelle version tourne ? », qui peut
> coûter plusieurs appels bloqués sans jamais répondre.

> Les chemins passés à `--save_path` sont résolus **sous `Assets/`** (racine d'authoring).
> Capturer dans `Assets/` crée donc de vrais dossiers dans le projet — les supprimer après
> usage avec `unity command delete_asset --asset <chemin> --confirm true`.

> **Piège — `eval` mange les guillemets, et un test qui n'a pas tourné ne prouve rien.**
> `unity command eval` retire les `"` de son expression. Tous les appels de la forme
> `eval 'return(...CapturerAu("90murouest", ...))'` **échouent** : la sortie dit
> `Invalid number` ou `The name 'urdebug' does not exist`, selon ce que le contenu
> devient. Corollaires :
>
> - **Aucun littéral de chaîne ne peut être passé à `eval`.** Un filtre
>   `s.name.Contains("int")` devient `Contains(int)` — le mot-clé — et ne compile pas.
>   Le test échoue, la commande rend une erreur, et si l'on redirige la sortie
>   (`| Out-Null`) **l'échec passe inaperçu**.
> - **Un nom de capture libre est impossible.** Il faut une vue nommée dans
>   `CaptureVues.cs` (d'où `VueMurOuest`).
> - **Les tirets bas sont encore pires** : `"90_mur"` est lu `90` puis `_mur` comme un
>   séparateur de chiffres C#.
>
> C'est exactement ce qui a produit une fausse alerte de rendu : un test comparait deux
> captures, la commande de retrait échouait en silence, l'image « comparée » était
> l'ancienne à chaque fois — d'où un « le rang intérieur ne se dessine pas » qui était
> faux. **Le test de référence, lui, passe par une méthode compilée**
> (`SonderLeRecouvrementDuMur.RetirerLeRangInterieur`) : retirer 84 cellules change
> l'image, les remettre la restitue. Masquer la sortie d'un `eval` n'est jamais neutre :
> c'est souvent là que se cache l'échec.

Les commandes `unity` sont aussi disponibles en **MCP** : le serveur est configuré pour
Claude Code et VS Code, et expose ~151 outils.
