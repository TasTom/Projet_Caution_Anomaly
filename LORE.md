# LORE.md — Projet Caution Anomaly

> Bible de lore du jeu. Écrite avec l'auteur.
>
> **Statut** : deuxième rédaction. Elle **remplace intégralement** la première, dont l'axe central
> — « le joueur absorbe l'anomalie et en devient le vecteur » — a été rejeté par l'auteur.
>
> **Convention de lecture**
>
> - `[CANON]` — déjà écrit dans le jeu. Chaque citation de ce document a été **relue dans
>   `Roguelike.unity`** avant d'être recopiée ici, et elle est recopiée **telle quelle, sans
>   accents** : c'est son orthographe réelle dans la scène (voir §11).
> - `[PROPOSITION]` — de moi, en attente de validation par l'auteur.
> - `[À CRÉER]` — n'existe pas encore dans le jeu ; suppose un asset, un texte ou du code neufs.
>
> Les décisions à prendre sont regroupées au **§13**.

---

## 1. Note d'intention

### Les trois inspirations, et ce que chacune apporte

| Inspiration | Ce qu'on lui prend | Ce qu'on ne lui prend pas |
|---|---|---|
| **Dead Cells** | La corruption comme **fait central du monde** et non comme décor ; la **mort du joueur comme donnée diégétique** — les runs *sont* le récit ; une boucle qui recommence sans que le monde, lui, se répare | L'humour pince-sans-rire, l'île, le Roi |
| **Sephiria** | Un **village animal et doux**, menacé par un ** présage** annoncé d'avance — le joueur sauve un endroit en le quittant. La **descente verticale** comme structure de run. Un pixel-art top-down lisible, et un ton qui reste tendre alors que tout est perdu | Le coop jusqu'à quatre, la gestion d'inventaire et d'artefacts, la horde de démons, l'héroïsme assumé |
| ***Logging 10,000 Years into the Future*** | **Le héros est le seul héritier d'un monde disparu.** Il n'invente rien : il redécouvre une méthode accumulée par une civilisation éteinte, prend de l'avance sur tout le monde, et **n'a personne à qui transmettre** | Le cadre contemporain (arts martiaux, monstres, guerre), le power-fantasy assumé, la faible place laissée aux relations |

> **Sephiria, vérifié.** La première rédaction n'avait pas pu documenter ce jeu et l'avait laissé
> en suspens. C'est fait : *Sephiria* (TEAM HORAY, éditeurs de *Dungreed*) est un action-RPG
> roguelite top-down en pixel-art. Le pitch officiel : « Save Bunnyville from a doomed fate »,
> « On the Day of Destiny, a terrible omen strikes Bunnyville », et la menace est annoncée sans
> détour — les villageois lapins seront massacrés par une horde de démons **à moins que** le joueur
> ne l'empêche. Le jeu est décrit comme un « fate-defying action roguelite », et la boucle consiste
> à descendre une tour.
>
> Ce que cela confirme : notre `Roguelike.unity` a **exactement la même charpente** qu'un jeu
> cité en référence — un hameau doux, une menace annoncée d'avance, un départ du village comme
> seul salut possible. Ce n'est pas une coïncidence à corriger, c'est un terrain commun à assumer.

### La règle des noms

`[CANON]` Le jeu **ne nomme presque rien** : ni le monde, ni le village, ni la forêt, ni la chose.
L'anomalie n'est jamais appelée que « la source », « la lumière », « la pierre violette »,
« l'anomalie », « une blessure ».

`[PROPOSITION]` **C'est un choix, pas un oubli, et j'en fais une règle.** On nomme ce que les
humains possèdent : le val, le hameau, la forêt, le sentier. On ne nomme **jamais** la chose —
parce que lui donner un nom, c'est prétendre l'avoir comprise, et personne dans ce monde ne l'a
comprise. Les PNJ disent « la source » comme on dit « le truc là-bas » : par économie, pas par
savoir. Le vrai mot n'est prononcé par personne, et c'est précisément ce que le jeu raconte (§3).

Corollaire : le **titre du jeu**, *Caution Anomaly*, est un terme de laboratoire, pas un terme
d'habitant. C'est le mot de quelqu'un qui étudie la chose de loin. Personne dans le val ne parle
comme ça — le titre est un regard **extérieur** posé sur le jeu, et il est faux de la même façon
que l'est la plaque du Consignat (§6).

---

## 2. Le monde avant l'effacement

`[CANON]` Le monde d'avant s'appelait **Vaudreuse**. Ce n'était ni un empire ni une civilisation
de conquérants : c'était un pays de **Scribes** qui avaient poussé jusqu'au bout un seul geste —
consigner. Chaque pierre nommée, chaque marée notée, chaque mort écrite, chaque outil recensé.
Ils appelaient cela **la Clôture**, et ils la croyaient bonne.

`[PROPOSITION]` Un monde entièrement consigné n'a plus rien à faire advenir : il n'a plus de place
pour l'imprévu, donc **il s'arrête**. Vaudreuse ne meurt pas d'une guerre, d'une peste ou d'un
cataclysme — elle **se referme** sur elle-même comme une phrase qu'on achève. Ce qui reste n'est
pas un cadavre : c'est une chose **terminée**. La distinction est le pivot de tout le lore. Un
reste terminé n'est pas un reste mort : il est **en suspens**, et une chose en suspens attend.

`[PROPOSITION]` La Clôture n'a pas été propre. Pour fermer, il a fallu **percer le monde** quelque
part, et cette plaie n'a jamais été recousue. C'est la seule chose de Vaudreuse qui soit encore
*ouverte* — donc la seule qui puisse bouger.

`[CANON]` Le canon dit déjà tout cela sans le nommer. Le Mineur extrait de la pierre violette qui
**pulse**, et la seule chose que le hameau trouve à en dire est :

> `[CANON]` — MAINTENANT ELLE PULSE. ON DIRAIT QU'ELLE RESPIRE.

Une chose close n'est pas morte. Elle respire lentement.

`[PROPOSITION]` Vaudreuse s'étendait sur **quatre Veillées** — quatre ères, quatre peuplements
successifs du même sol, chacun bâtissant sur les ruines du précédent sans le savoir. Le mot du Val
pour désigner tout cet empilement est **« l'Avant »** : un mot qui écrase douze siècles et quatre
civilisations en une syllabe. C'est un mensonge par paresse, et c'est le mensonge qui tue.

---

## 3. L'anomalie

### Ce qu'elle est

`[CANON]` L'anomalie n'est pas un objet posé dans le monde : c'est **la matière du monde**. La
pierre violette est dans le mortier des murs, dans les dalles du Sentier de Pierre, dans les
fondations du hameau. La détruire reviendrait à détruire le Val — qui s'en sert pour vivre depuis
quatre-vingts ans.

`[CANON]` Le jeu dit déjà le bon verbe, et personne ne le remarque : la Silhouette dit
« TU PEUX LA FERMER », la bannière dit « ANOMALIE NEUTRALISEE » — neutraliser, pas détruire.

`[PROPOSITION]` Elle remonte par **deux mouvements**, et ce sont les deux seuls du lore. Tout le
reste en découle.

**Le premier mouvement : on a bâti dessus, et on l'a creusée.**
Le Val est fait de Vaudreuse et ne le sait pas. Et surtout, on l'a **minée** : la Carrière a vidé
Vaudreuse par le dessous. Un monde qu'on creuse pousse vers le haut ce qu'il a dedans, comme le gel
pousse les pierres hors de la terre. C'est **le Soulevement** — un fait géologique, lent, sans
intention, sans état-major.

**Le deuxième mouvement : quelqu'un le récite.**
Il y a quarante ans, une consignatrice nommée **Perrine Vaux** a quitté son ordre en emportant un
volume du **Registre** — le monde de Vaudreuse écrit par Vaudreuse. Elle le lit à voix haute depuis,
chaque jour. Réciter un monde clos, c'est **veiller pour lui** : cela le remet en forme. C'est
elle, et non le joueur, la **cause directe** de la corruption actuelle. Et elle le sait.

### Ce qui regarde à travers

`[CANON]` La Silhouette encapuchonnée est la seule à formuler la chose correctement, et elle la
formule en deux temps :

> `[CANON]` — CE N'EST PAS UNE LUMIERE. C'EST UNE BLESSURE.
> `[CANON]` — LE CIEL A ETE OUVERT, ET QUELQUE CHOSE REGARDE A TRAVERS.

`[PROPOSITION]` **Ce qui regarde à travers**, c'est ce qui a fermé Vaudreuse — et qui n'a jamais
fini de fermer. Le jeu ne le montrera jamais, ne le nommera jamais, n'en fera jamais un boss. Le
fait qu'il soit là — et qu'il soit *le même geste* que celui qu'on demande au joueur — est tout le
sujet.

> **Point de structure.** L'anomalie agit seule pendant 90 % du jeu : sans porte-parole, sans
> faction, sans visage. Le Soulevement n'a pas d'état-major. Le conflit humain (§8) est un dernier
> acte, pas le sujet.

---

## 4. Le monde aujourd'hui : les poches qui tiennent

`[CANON]` Décision actée avec l'auteur : le monde est perdu **par poches**. Il est majoritairement
absent ou corrompu ; quelques refuges tiennent encore. **Le refuge du tutoriel est l'un d'eux.**

### La règle principale

`[PROPOSITION]` Un lieu tient debout tant que **trois appuis** tiennent :

| Appui | Ce que c'est | Ce qui le rompt |
|---|---|---|
| **Un nom** qu'on prononce encore | Le lieu est nommé à voix haute par quelqu'un | On cesse de le dire → le lieu perd son nom (Bois de la Verne → **la Pourpre**) |
| **Un geste** qu'on répète encore | Un métier, un entretien, une routine | On cesse le geste → le lieu se défait (le filon s'arrête → la Verne vacille) |
| **Une attente** | Quelqu'un qui attend quelqu'un | L'attente se **finit** → la poche se **ferme** |

Rien d'autre. Pas de magie, pas de dôme, pas de gardiens : de l'**attention**. On appelle une poche
qui tient **une veillée**.

### La règle secondaire — pourquoi un lieu tient *là* et pas ailleurs

`[PROPOSITION]` Un refuge n'est stable que posé sur du sol **qui a déjà perdu sa forme** : un
terril de mine, une platière salée, un champ de labour, une forêt brûlée. Un sol sans forme ne peut
plus être *défait*. Corollaire immédiat, et c'est un drame quotidien : **réparer, daller, replanter
redonne une forme au sol, donc accélère la chute.** La Verne vit sur les terrils que ses propres
habitants ont broyés pendant trois générations — et le Sage interdit qu'on répare les toits.

**Conséquence : le même geste tient la poche et creuse le trou.** Le Mineur entretient le terril
(il tient la Verne) *et* vide Vaudreuse par le dessous (il la noie). Personne dans le hameau ne
peut voir les deux ensemble. C'est le nœud du tutoriel.

### Le mot « veiller »

`[CANON]` Il est **déjà dans la scène, deux fois, mot pour mot** :

> `[CANON]` message : DEUX GARDIENS VEILLENT SUR LA SOURCE
> `[CANON]` — DEUX GARDIENS VEILLENT SUR ELLE.

`[PROPOSITION]` Les gens du Val croient que « veiller sur » veut dire « garder ». Cela veut dire
**tenir une veillée** — rester éveillé auprès de quelqu'un, comme on veille un mort.

**Décision de l'auteur (tranchée) :** c'est bien un **diagnostic de villageois**, faux comme tous
les diagnostics de villageois du jeu. **Les deux gardiens n'existent pas.** Les deux seuls êtres qui
veillent réellement au hameau sont **le Sage** (il attend quelqu'un) et **le Chien** (il tient le
guet) — et ni l'un ni l'autre ne garde quoi que ce soit.

### L'entre-deux

`[PROPOSITION]` Entre deux poches, le monde n'est ni corrompu ni détruit : il est **absent**.
Façades plates sans intérieur dont on ne peut pas faire le tour. Trous en forme de gens dans les
murs, là où quelqu'un se tenait quand la poche a lâché. Un pont qui s'arrête au milieu de sa
portée. Et à travers ces absences, on voit **Vaudreuse** : la seconde architecture, violette, sous
la première et *dans* la première.

La corruption ne se rend **pas** en tentacules ni en VFX. Elle se rend **en tuiles**.

### Les routes, et pourquoi le trajet change

`[CANON]` « LA ROUTE EST ENCORE LONGUE' »

`[PROPOSITION]` Entre les poches, on circule par des **chemins de service** que le Consignat relit
à voix haute chaque saison. Une route qu'on ne relit pas devient de l'entre-deux et mange les
voyageurs. Chaque relecture est découpée sur le Soulevement du moment : **le trajet n'est jamais
deux fois le même.** C'est la justification diégétique du niveau qui change à chaque run — sans
boucle temporelle, sans simulation, sans explication à donner au joueur.

`[PROPOSITION]` **La Marée de Pierre** — la respiration du sol, qui monte et descend sur un cycle
long. Un run = **un reflux** : le point bas, celui où les passages s'ouvrent. Quand la marée
remonte, la voie se referme : le joueur est rappelé ou écrasé. C'est le chronomètre de run, et il
est diégétique — la Rose du tutoriel bat au même rythme, en plus lent.

---

## 5. Le Hameau de la Verne

`[CANON]` **Le Hameau de la Verne.** Sept habitants, un puits, un filon de mine épuisé, une rose de
cristal. C'est la zone du tutoriel.

`[PROPOSITION]` **Pourquoi il tient :** un seul fil — **la Femme n'a jamais fini son deuil.** C'est
un compte à rebours, pas une jolie image.

### Les sept ne sont pas sept personnages, ce sont sept attentes

| Qui | Ce qu'il attend | Ce qu'il tient | Canon |
|---|---|---|---|
| **Le Sage** | « quelqu'un » | la porte du nord, l'arrivée | « LES VILLAGEOIS ONT FUI. JE SUIS RESTE POUR ATTENDRE QUELQU'UN. » |
| **La Femme** | son mari remonté du puits | **toute la poche** | « MON MARI N'EST PAS REVENU DU PUITS. » / « ARRETE-LA. POUR NOUS. » |
| **Le Mineur** | que le filon rouvre | le geste — celui qui creuse la poche où il habite | « L'ENERGIE QU'ELLES LACHENT TE REVIENT. » |
| **L'Enfant** | sa mère, partie devant | la lisière sud | « MAMAN EST PARTIE DEVANT. ELLE A DIT DE NE PAS M'APPROCHER DE LA LUMIERE. » |
| **La Vieille** | que « ça repasse » | la mémoire longue ; dernière à savoir l'ancien nom du bois | « LES GROSSES BETES CHARGENT DROIT SUR TOI. ELLES NE S'ARRETENT PAS. » |
| **Le Chien** | tout le monde, à la borne | **le guet** | « IL SEMBLE VOULOIR TE SUIVRE. » / « IL NE DEPASSE PAS LE BOUT DU SENTIER. » |
| **La Silhouette encapuchonnée** | rien | rien | placée exactement au seuil |

**Commentaire, PNJ par PNJ.**

- Le Sage ne sait pas qu'il est la plus vieille borne du Val. Il dit « TU ES ENFIN REVEILLE » —
  *réveillé*, c'est-à-dire **rappelé** (§7).
- La Femme tient tout, et c'est **parce que son deuil ne finit pas** qu'elle tient. Un seuil qu'on
  ne peut pas fermer.
- Le Mineur tient le geste, et son geste est exactement ce qui creuse sous lui. Il ne le verra
  jamais. Il dit vrai et n'en dit que la moitié.
- L'Enfant est déjà, à sept ans, un veilleur qui ne le sait pas : il monte la garde au bord du
  chemin par où sa mère est partie.
- La Vieille est la **seule cause directe** de la perte de la forêt : elle sait le nom, elle ne le
  dit plus. Le joueur ne peut pas l'en convaincre de son plein gré — il doit **gagner le droit** de
  le lui redemander (§7).
- Le Chien est le seul être du jeu qui **sache où est la limite**, et il ne peut pas le dire. Il ne
  peut pas quitter son poste.
- La Silhouette n'attend rien, donc ne tient rien, donc est la seule à pouvoir **sortir** — la seule
  à formuler la chose correctement et la seule à ne rien demander. Elle est posée au seuil.

### La vie quotidienne

`[PROPOSITION]` Le hameau **compte**. Chaque soir, on compte les habitants et les objets, et le
compte doit tomber juste — c'est ainsi qu'on sait que personne n'a été effacé. Le Sage interdit
explicitement qu'on répare les toits. Le Mineur trie son terril. La Vieille file. L'Enfant compte
les poteaux du sentier. La Femme tire de l'eau qu'elle ne boit pas. Le Chien passe et repasse le
bout du sentier.

Ce comptage du soir donne aux sept un métier et un drame jouable en trois lignes de dialogue — et
il prépare le mot du §5.4.

### « FIN D'ÉPREUVE » — le mot à trois sens

`[PROPOSITION] [À CRÉER]` — la chaîne « FIN D'EPREUVE » n'existe pas encore dans la scène ; c'est le
titre que je propose pour l'écran de fin du tutoriel.

1. **L'épreuve** = le test de qualification. Un candidat veilleur doit faire tomber les deux bêtes
   d'examen. Ce ne sont **pas** des gardiens, ce sont **le matériel de l'épreuve**.
2. **Une épreuve** = la page tirée d'une presse, la première page imprimée. « Fin d'épreuve », c'est
   **la page tirée**. Le joueur repart avec la première page de son Carnet : niveau 1, licence de
   veilleur.
3. **Le compte du soir** : le hameau compte, le compte tombe juste, **le joueur est inscrit**.

`[CANON]` La bannière « ANOMALIE NEUTRALISEE » n'est pas une victoire : c'est un **tampon**. Le
Consignat a mesuré le soulevement, l'a fait casser, et l'a consigné.

**Le prix du tutoriel, payé tout le jeu :** répondre à une attente, c'est la **finir**. En
franchissant l'épreuve, le joueur répond au Sage — et une attente satisfaite ne tient plus. À
partir du tutoriel, la Verne ne tient plus que par **la Femme**, et ce fil est la montre du jeu
entier. **Le joueur commence par sauver le village en le quittant.**

---

## 6. La Rose : l'objet « Anomalie » du tutoriel

`[CANON]` La scène contient un objet nommé `Anomalie` : cœur de cristal, dix éclats frères
(`Eclat_0`…`Eclat_9`), lumière violette, textes « SOURCE DE L'ANOMALIE » et « ANOMALIE
NEUTRALISEE ». Ce n'est **pas** le lieu de l'anomalie et **pas** le climax. C'est une petite
manifestation : une avancée locale vue de loin.

`[PROPOSITION]` C'est **la Rose de la Verne** : une fleur de pierre violette sortie du sol il y a
une trentaine d'années, quand le filon a été vidé. Cœur de cristal, dix éclats, pulsation lente.
Elle est vivante parce qu'elle est faite de la matière de Vaudreuse — et Vaudreuse n'est pas morte,
elle est **close**.

`[CANON]` Le code qui la fait pulser a déjà raison, et son commentaire le dit :
*« L'anomalie doit sembler vivante, pas posée là »* — et il continue de pulser **quand le jeu est
en pause**, *« ce qui la rend plus inquiétante »*. Ce n'est pas un décor, c'est un organisme.

### Pourquoi les villageois l'appellent « la source », et pourquoi c'est faux

`[PROPOSITION]` Ils croient que la pierre vient de là. C'est l'inverse : la pierre vient d'en bas,
et la Rose est **une issue**, une bouche, pas une origine. Le Val a le sens du flux à l'envers — et
c'est l'erreur la plus lourde du jeu.

### La plaque

`[PROPOSITION]` `[À CRÉER — rien de tel n'existe aujourd'hui dans la scène ni dans les scripts]`
La Rose est signalée par une **plaque du Consignat**, posée par un Recenseur dans le vocabulaire
technique d'une administration. Deux vocabulaires sur le même objet — celui des gens qui vivent là
et celui des gens qui mesurent — et **c'est le second qui est faux**. Le joueur lit « anomalie » en
haut de son écran, le monde dit « la source », et personne ne dit le vrai mot : **un reste**.

C'est un asset à produire (un sprite de plaque + un texte) ; le §13.3 demande s'il faut le faire.

### Pourquoi ce n'est pas le climax, et pourquoi c'est quand même satisfaisant

`[PROPOSITION]` Elle est petite, ancienne, **cataloguée**. Mesurée, numérotée, elle sert d'**objet
d'examen**. Casser une Rose n'apprend rien à personne : celle-là est déjà consignée. La Source, elle,
est **en bas**, sous la Carrière, et personne dans le Val n'y est descendu — sauf le mari de la
Femme, qui n'est pas remonté.

**Le tutoriel apprend à lire une anomalie ; il ne la résout pas, il la range.**

`[PROPOSITION]` **Coût zéro, fort rendement :** après la bannière « ANOMALIE NEUTRALISEE », **la
forêt reste violette.** Le tampon est administrativement vrai et matériellement inutile. Les deux
textes du tutoriel sont de vrais diagnostics de villageois : exacts, et sans effet. Le thème passe
sans une ligne de dialogue et sans un asset nouveau.

`[PROPOSITION]` Les deux bêtes d'examen s'appellent « Slime (8) » et « Chomp (12) ». Ces parenthèses
se lisent comme des **numéros de spécimen du Consignat** : les bêtes de l'épreuve sont numérotées
comme du matériel. **On ne construit rien sur elles pour autant** — un numéro d'inventaire n'est pas
un personnage. Elles ne gardent rien, elles ne ferment rien, elles ne reviennent pas.

---

## 7. La boucle : le Rappel, le Carnet, les niveaux

### 7.1 Le Rappel

`[PROPOSITION]` Personne n'est effacé tant que quelqu'un le veille. Un être tenu par une veillée ne
meurt pas : il est **rappelé** — tiré en arrière jusqu'au dernier endroit qui se souvient de lui
sous sa bonne forme. Alors le Hameau le rappelle.

`[CANON]` C'est exactement ce que le canon dit de son arrivée :

> `[CANON]` — TU ES ENFIN REVEILLE.

**Le joueur existe ici parce qu'on l'attend, et c'est pour cela qu'il peut revenir.**

### 7.2 Le prix du Rappel, chiffré

`[PROPOSITION]` La Verne tient par **dix cordes** : sept **attentes** (une par PNJ), deux **bornes**
(les deux extrémités du sentier), une **rose**. Un Rappel se paie **dans la mémoire de la poche qui
le tire** : 1 corde pour une mort dans la première strate, jusqu'à 3 au fond.

Ce que la perte d'une corde retire, **dans cet ordre** :

1. La pulsation de la Rose ralentit — lisible à l'écran dès le hub.
2. Les inscriptions des bornes s'effacent : une branche du sentier disparaît de la carte.
3. Un PNJ perd des lignes de dialogue, puis ferme son **service** (le Mineur ne vend plus, la
   Vieille ne donne plus d'indices).
4. L'Enfant **oublie le nom du joueur** : les entrées du Carnet commencent à se **barrer**.
   Mécaniquement, une entrée barrée suspend son bonus.
5. **La dernière corde est la Femme.** Tant qu'elle tient, la Verne tient. Si elle tombe, le Rappel
   n'existe plus : la prochaine mort est définitive.

`[PROPOSITION]` **Le joueur ne perd jamais ses statistiques en mourant** : il perd ce qu'il
**portait** (PV, objets de run, XP non encore reconnue) et il garde ce qu'il a **reconnu** (entrées
du Carnet). **La mort coûte au monde, pas au héros.**

`[PROPOSITION]` **Le remède, et c'est la thèse qui devient mécanique :** dans une zone nettoyée, le
joueur peut **replanter une borne**. Une borne replantée **rend une corde** à la Verne et rouvre la
branche de carte correspondante. On ne répare pas le hub en cliquant dans un menu : on le répare
**en sortant le refermer**.

### 7.3 Les trois verbes de mémoire, en actions jouables

| Verbe | Qui | Action jouable |
|---|---|---|
| **Compter** | le Consignat | **Antagoniste.** Il compte, il ferme. Rencontre rare (§8). |
| **Réciter** | Perrine et les siens | **Antagoniste.** Elle récite, elle rouvre. Chaque récitation fait monter une rue de Vaudreuse. |
| **Témoigner** | le joueur | **Trois actes** : **reconnaître** (une bête vue de près = une entrée = un niveau), **replanter** (une borne = une corde rendue au hub), **tenir** (occuper le sol pendant qu'on referme). |

### 7.4 Les niveaux : le Carnet

`[CANON]` Le Mineur dit vrai et n'en dit que la moitié :

> `[CANON]` — TU DEVIENS PLUS FORT EN TUANT CES CHOSES. L'ENERGIE QU'ELLES LACHENT TE REVIENT.
> `[CANON]` — TU ES DEJA PLUS SOLIDE QUE TOUT A L'HEURE. JE LE VOIS A TA DEMARCHE.

> `[CANON]` message : CHAQUE NIVEAU AUGMENTE TES DEGATS ET TA VIE

`[PROPOSITION]` Ce qui revient, c'est la **lisibilité**, pas la substance. On ne monte pas en
absorbant, on monte en **reconnaissant**. Une créature qu'on a assez approchée pour la **voir** —
et il faut la tuer pour la voir de près — entre au Carnet. **Une entrée = un niveau.** Le Carnet dit
seulement *pourquoi*.

**Comment l'XP existante est relue, sans mentir.** L'XP n'est plus une substance ingérée : c'est le
**temps d'observation**. Le branchement `MobHealth.MobDie` → `PlayerLevel.AddXp` reste tel quel.
L'XP ne devient un niveau **qu'au seuil**, quand l'entrée est écrite. En dessous du seuil, l'XP est
encore « en portage » : elle tombe à la mort. Au-dessus, elle est **écrite** : elle survit au Rappel.

**Pourquoi l'écrit et pas la chair :** le Carnet survit au Rappel parce que **le papier tient mieux
qu'une poche**. C'est la thèse du Consignat, retournée. Écrire peut finir un monde ; écrire peut
aussi sauver une personne.

`[PROPOSITION]` **Le détail qui rattache le joueur au monde :** le Carnet a un en-tête imprimé,
avec un sceau du Consignat — **l'instrument du joueur appartient à ceux qu'il contredira.** Et sa
**première page est déjà écrite, d'une autre main.** Le joueur ne l'a pas écrite. Il la garde. Il ne
sait pas qui (§13.2).

### 7.5 Pourquoi le monde « recommence »

`[PROPOSITION]` Les chemins entre poches sont relus à voix haute chaque saison, et chaque relecture
est découpée sur le Soulevement du moment : **le trajet n'est jamais deux fois le même.** Pas besoin
de boucle temporelle — le sol remue, les routes se refont.

### 7.6 Pourquoi l'anomalie « évolue »

`[PROPOSITION]` Pas parce qu'elle apprend le joueur, pas parce qu'elle le copie. Parce que **chaque
tentative, réussie ou non, creuse**. On ne brise pas une Rose sans remuer la terre. La progression
du joueur et celle de la corruption vont dans le même sens **parce qu'on ne peut pas refermer sans
avoir touché** — jamais parce que le joueur serait la source de quoi que ce soit. La cause directe
reste Perrine et la mine, et le texte le dit à voix haute.

### 7.7 Le désir du joueur

`[PROPOSITION]` Le joueur **veut** quelque chose, et c'est un métier, pas une quête de vengeance : il
veut **être là quand ça finit**. Un veilleur, c'est quelqu'un qui tient compagnie à une agonie pour
que la chose ne meure pas seule — un désir sombre, actif, et parfaitement compatible avec le genre.

**Et il veut savoir qui a écrit la première page.** Le Sage, lui, ne le reconnaît pas : **il
reconnaît le Carnet.** Il a attendu plusieurs personnes, le Carnet est passé de main en main, aucune
n'est revenue. Le joueur est remplaçable, donc plus solitaire — et le fil qui le tire en avant est
un mort qu'il n'a pas connu.

---

## 8. Les antagonistes

Qui s'oppose réellement au joueur, **dans l'ordre des fréquences** :

1. **Le phénomène lui-même — 90 % du jeu, aucun visage.** Le Soulevement, l'entre-deux, les
   Remontées, les Emprunts. Il ne veut rien, il ne négocie pas, il ne tient pas de discours. C'est
   l'antagoniste principal et il n'a pas d'état-major.
2. **Les Recenseurs — rares, élite.** Un agent du Consignat passe **une fois par saison**. Il est
   **poli et terrible, jamais drôle**, jamais ironique, jamais méchant. Il ne veut pas tuer le
   joueur, il veut **son Carnet** : un témoignage n'est pas un recensement, c'est intolérable pour
   une administration. Trois ou quatre rencontres dans la partie, jamais en escorte.
3. **Perrine Vaux et ses quelques-uns — fin de partie.** Pas une armée : **Perrine plus une poignée
   de fidèles**, présents comme voix au début, comme adversaires à la fin. Elle n'a ni uniforme ni
   hiérarchie : elle a **raison**.
4. **Mirevaux — un lieu, pas un ennemi.** Le hameau effacé il y a quarante ans devient une **zone
   jouable**, pas un paragraphe de backstory. C'est là que le crime du Consignat cesse d'être
   raconté et devient **marchable**.

### Le Consignat, en deux phrases

`[PROPOSITION]` L'ordre des gardiens de registre. Né quand des gens du Val ont trouvé un volume du
Registre dans une tombe du Bornage et ont appris d'un monde mort la technique de **veiller par
écrit** : une chose écrite tient debout même si personne ne la visite. C'est pourquoi les lieux les
plus intacts du monde sont des greffes, des bureaux, des archives — et les plus fragiles ceux qu'une
seule vieille se rappelle.

**Le Consignat tient réellement le monde. Et il le tue : un lieu entièrement recensé est un lieu
fini.**

**Sa présence physique dans le jeu, exhaustivement :** une plaque dans le tutoriel (§6, à créer), un
sceau sur le Carnet, un Recenseur qui passe une fois par saison, trois tampons administratifs, et la
Grande Clôture comme rumeur qu'on n'atteint jamais. **Pas de forteresse, pas d'armée, pas de
conseil.**

### Perrine Vaux

`[PROPOSITION]` Consignatrice. Elle a recensé Mirevaux il y a quarante ans et a **regardé une poche
mourir** : des noms archivés, des gens déplacés, un lieu qui **cesse d'exister**. Elle en a conclu
que fermer est un assassinat, que le Consignat fabrique des mondes morts par propreté, et que
Vaudreuse mérite de revenir. Elle a volé un volume du Registre et le **lit à voix haute depuis
quarante ans**.

**Elle a raison sur les faits et tort sur la conclusion.** Rouvrir Vaudreuse, c'est effacer le Val —
exactement ce qu'on a fait à Mirevaux. Et c'est elle, pas le joueur, la cause directe de la
corruption actuelle. **Elle le sait.**

### Le drame tient dans un mot

**Trois verbes de mémoire, et un seul ne finit rien.**

- **COMPTER** (le Consignat) — ferme.
- **RÉCITER** (Perrine) — rouvre.
- **TÉMOIGNER** (le joueur) — tient sans prétendre.

Personne ne s'oppose au scellement par méchanceté. Les deux camps refont la faute de Vaudreuse,
chacun à sa manière. **Le joueur ne peut pas les départager en choisissant un camp : les deux mènent
à la Clôture.**

---

## 9. Le scellement : la fin du jeu

### Ce que le scellement est

`[PROPOSITION]` Pas un combat contre l'anomalie : **on ne se bat pas contre une fermeture.** Le
dernier acte est **une veillée** — redire les noms, replanter les bornes, refaire les gestes justes,
au bord du dernier étage. Le joueur doit **tenir le terrain pendant qu'on referme**, et ce sont les
Réclamants qui attaquent : Perrine et les siens récitent le Registre à l'autre bout du disque, et
deux cérémonies se disputent le même sol.

`[PROPOSITION]` **Le patron du combat final : le boss final n'est pas l'anomalie, c'est une
récitation.** Chaque phase commence par un mot dit à voix haute par Perrine, et **l'arène devient ce
mot** : sa géométrie, ses appuis, ses issues changent parce que le lieu change de nom. Le joueur ne
terrasse pas une créature — il **tient sa position pendant que le sol se renomme sous lui**, puis il
referme. C'est le seul boss du dossier qui soit un vrai boss de roguelike, et c'est la thèse du jeu
transformée en encounter.

### Ce que ça coûte

**Prix intermédiaire — les dalles.** `[CANON]` « LA ROUTE EST ENCORE LONGUE' » Chaque scellement de
poche coûte **une dalle du Sentier de Pierre**. La dalle arrachée ferme la porte et **ne revient
jamais** : la route raccourcit à chaque victoire, et la méta-progression **appauvrit le monde** au
lieu de l'enrichir. Le scellement suivant est plus dur parce qu'il reste moins de chemin pour venir.

`[PROPOSITION]` **Prix final — la Verne.** Pour recoudre la dernière couture, il faut **finir les
attentes** — et la dernière attente du hameau, c'est la Femme. Le joueur doit lui faire comprendre,
ou la laisser comprendre, **que son mari ne remontera pas**. Le deuil se finit, la poche se ferme,
et **le hameau s'efface derrière lui**. Le joueur perd le seul endroit qui se souvenait de lui : **il
ne peut plus être rappelé. Il n'y a plus de hub.**

**La fin ferme la boucle en la cassant :** le roguelike s'arrête parce que le lieu qui rendait la
répétition possible a été **dépensé**.

### Ce que ça laisse

`[PROPOSITION]` Vaudreuse est toujours dessous. La pierre est toujours dans les murs. **Le scellement
est un entretien, pas un mur** : il tiendra tant que quelqu'un veillera.

`[PROPOSITION]` Et le joueur fait la seule chose que le héros du manhwa n'a jamais pu faire : **il
donne le Carnet.** À l'Enfant — celui dont la mère n'est pas revenue, celui qui a demandé « TU VAS
LA CHERCHER ? ». Le livre reste **ouvert à la dernière page**, et la page du témoin suivant est
**blanche**.

`[CANON]` La bannière finale peut rester « ANOMALIE NEUTRALISEE » : un mot administratif, faux, et
c'est très bien ainsi. **Le jeu se termine sur le mensonge officiel, et le joueur est le seul à
savoir ce qu'il y a dessous.**

`[PROPOSITION]` **Les fils qui restent.** La Femme, descendue au puits ou assise au bord. Le Chien,
toujours à la borne, dans un hameau qui n'existe plus. La Silhouette, qui n'attendait rien, qui est
toujours là — et qui, elle, n'a jamais eu besoin d'un carnet pour savoir.

`[PROPOSITION]` **La porte, laissée entrouverte sans être un menu.** Le Carnet survit et un témoin
reste : **une autre veillée est possible ailleurs, plus tard, par quelqu'un d'autre.** Le jeu ne le
propose pas, ne le débloque pas, ne l'annonce pas. Il laisse simplement au monde un porteur.

---

## 10. Bestiaire et lieux

### 10.1 Les ennemis

| Nom | Origine | Ce que c'est | Comportement de combat |
|---|---|---|---|
| **Slime** | `[CANON]` | Faune ordinaire du Val | Poursuite, contact |
| **Chomp** | `[CANON]` | Faune ordinaire du Val | Poursuite dans la bande 5-8, charge en dessous de 5 |
| **Scories** | `[PROPOSITION]` Carrière | Déchets de taille qui gardent la forme qu'on leur donne | **Enflent quand on les frappe de front.** Il faut les prendre de flanc ou les pousser. Leçon de mécanique en une seconde : *on ne détruit pas, on tient.* |
| **Remontées** | `[PROPOSITION]` l'entre-deux | Ce que le sol repousse | **N'attaquent pas.** Le contact ne blesse pas : il **inclut**. Elles revendiquent l'espace, te poussent hors de la plateforme. Un mob dont le danger est la position, pas les PV. `[CANON]` Le jeu a déjà la phrase : « LES CREATURES TE REPOUSSENT AU CONTACT » |
| **Emprunts** | `[PROPOSITION]` l'entre-deux profond | Ce qui n'a pas de mots à soi et **copie** | Prennent la forme et la couleur de ce qu'ils trouvent : variantes de nos propres Slime et Chomp, puis de nous. Générateur d'archétypes gratuit. |
| **Trous-en-forme-de-gens** | `[PROPOSITION]` Mirevaux | Les creux laissés dans les murs là où quelqu'un se tenait | Immobiles. Ils ne se déplacent pas : ils **se remplissent** quand le joueur s'en approche. |

**Boss de zone, un par strate** — `[PROPOSITION]` pour l'ensemble du tableau :

| Strate | Boss | Ce qu'il est | Mécanique |
|---|---|---|---|
| **La Pourpre** | **la Dernière Veille** | Ce qui reste d'une veillée que personne ne relève. Invulnérable tant qu'on ne sait pas son nom. | **Nommer pour ouvrir.** Le nom se trouve dans la zone. Le boss enseigne le geste que le boss final exigera. |
| **Le Bornage** | **le Convoi** | La procession funéraire qui n'est jamais arrivée, agglutinée en une seule chose | **Superposition.** On frappe dans un monde, l'autre agit sur vous. Dégâts uniquement quand les deux plans coïncident. |
| **Mirevaux** | **la Place Vide** | Le centre du hameau effacé, occupé par la forme de ses habitants | **Occupation.** Ne se bat pas : **se remplit**. Le joueur doit tenir une surface, pas vider une barre de vie. |
| **La Carrière** | **le Front de Taille** | Le geste d'extraction lui-même, qui n'a jamais reçu l'ordre d'arrêter | **Ne se tue pas.** Il faut briser sa **consigne** — trois points d'ancrage. Le combat final est un avant-goût. |
| **Vaudreuse** | *(aucun)* | Le dernier étage n'a pas de gardien : il a un **lieu** | Voir §9 : c'est la veillée finale et Perrine. |

### 10.2 Les lieux, dans l'ordre de la traversée

`[PROPOSITION]` **On descend dans le temps** : chaque étage est plus ancien et plus effacé que le
précédent.

1. **LA VERNE** — le hameau du tutoriel. Tient. Sept habitants, un puits, une rose de cristal, un
   terril.
2. **LA POURPRE** — l'ancien Bois de la Verne. Le nom s'est perdu, donc la forêt s'appelle par son
   symptôme. Une veillée qui lâche, tenue par la seule mémoire d'une Vieille qui ne dit plus le nom.
   C'est la zone à teinte de corruption — celle que le pipeline de tuiles sait déjà faire.
3. **LE SENTIER DE PIERRE / LA BORNE-MÈRE** — `[CANON]` « SUIS LE SENTIER DE PIERRE. » L'ancien
   guet de Vaudreuse, entretenu depuis des générations par des gens qui croient que c'est une route.
4. **LE BORNAGE** — les tombes. `[CANON]` « CES TOMBES SONT ANCIENNES. » Une veillée **morte** :
   personne ne fait plus le deuil, donc le lieu est à moitié effacé et les deux mondes s'y voient
   superposés.
5. **MIREVAUX** — le hameau voisin, recensé et fermé par Perrine il y a quarante ans. **Le crime du
   Consignat, jouable.**
6. **LA CLÔTURE** — le disque runique de l'arène. `[CANON]` « SOURCE DE L'ANOMALIE », puis la
   bannière. Le sceau de la tentative précédente, rompu par le soulevement.
7. **LA CARRIÈRE** — la mine du hameau. Elle ne descend pas dans la roche : elle descend dans **une
   ville**. C'est par là que le mari de la Femme est descendu. **Raccord :** la pierre violette qu'on
   extrait ici **est le ciel de Vaudreuse**. Le puits du hameau descend dans un ciel retourné.
8. **VAUDREUSE** — le monde clos lui-même. Dernier étage. Personne dans le Val n'y est jamais allé.

### 10.3 Le lexique, en tant qu'objet de jeu

`[PROPOSITION]` Deux familles de pages dans le Carnet :

- **Les entrées** — une par bête reconnue. Un niveau.
- **Les mots** — le lexique de Vaudreuse, libéré par les êtres de la strate où l'on descend. Un mot
  appris permet de **lire** ce qu'on trouve : un nom de borne, un nom de lieu, un nom de boss. Les
  mots ne donnent **aucune puissance** — ils donnent de la compréhension, et parfois une clé.

---

## 11. Registre et contraintes d'écriture

Observé dans le canon existant — **à respecter strictement** :

- **Tout est en français.**
- **Les répliques de PNJ sont en majuscules**, en **phrases courtes et déclaratives**, sans
  subordination. Le ton est celui de gens qui ont arrêté d'expliquer.
- **Aucun accent dans les textes en jeu.** Vérifié : `REVEILLE`, `FORET`, `ENERGIE`, `DEPASSE`,
  `DEGATS`, `MEME` — partout dans la scène. C'est très probablement une **contrainte de police**
  (beaucoup de polices pixel/bitmap n'ont pas les caractères accentués). Si c'est le cas, ce n'est
  pas une règle de style mais une contrainte technique, et elle doit être documentée comme telle
  dans le code — sinon quelqu'un écrira un jour « forêt » et cassera l'affichage sans comprendre
  pourquoi. **Le tiret cadratin est bien employé**, donc la police gère au moins ça.
  → à confirmer, §13 « Encore ouvert », point 2.
- **Les didascalies sont en minuscules** et se mêlent au texte du personnage dans le même flux :
  « OUAF. / IL REMUE LA QUEUE. IL SEMBLE VOULOIR TE SUIVRE. »
- **Ne jamais expliquer.** Le canon ne dit nulle part ce qu'est l'anomalie. Les PNJ rapportent, ils
  ne théorisent pas. Aucun personnage ne doit jamais dire « un deuil inachevé tient la poche ».

---

## 12. Règles de conduite du lore

Ce sont des interdits d'écriture, pas des préférences. Ils existent pour empêcher les régressions.

**A. Divulgation du vocabulaire.** Un mot nouveau par zone, **jamais deux**. Ordre imposé : Verne
(veillée, appui, borne, guet) → Pourpre (entre-deux) → Sentier (relire) → Bornage (superposition) →
Mirevaux (recenser) → Clôture (soulevement) → Carrière (souterrain) → Vaudreuse (reste, Registre).
Une **scène de lexique** accessible depuis le menu, qui se remplit au fur et à mesure.

**B. Le Consignat est poli et terrible, jamais drôle.** Pas d'ironie administrative, pas de comédie
de bureau. Le canon est sec et sans ironie : s'y tenir.

**C. Le deuil inachevé reste factuel.** C'est une règle du monde, jamais une leçon. On le constate,
on ne l'enseigne pas.

**D. L'entre-deux se rend en tuiles, pas en effets.** Façades plates, silhouettes en creux, découpe
nette du vide, patrons de tuiles violets sous les tuiles du Val. Parti pris visuel explicite — sinon
l'absence se lit comme un trou de level design.

**E. Aucun lore sur les deux bêtes du tutoriel.** Elles ne gardent rien, ne ferment rien, ne
reviennent pas. Un numéro de spécimen n'est pas un personnage.

**F. L'axe rejeté est évité par construction, pas par précaution.** Le joueur n'absorbe pas
l'anomalie, n'en est pas le vecteur, n'en est pas la source. La cause directe est Perrine et la
mine. La faute possible du joueur est **épistémique** : écrire comme un Recenseur, c'est-à-dire
finir ce qu'il décrit. **Si une version ultérieure du lore remet l'absorption en jeu, elle annule
tout ce dispositif.**

---

## 13. Ce qui reste à décider

### Tranché

- **§4 — « DEUX GARDIENS VEILLENT SUR LA SOURCE » se lit comme un diagnostic de villageois.** Le mot
  « veiller » veut dire *tenir une veillée*, pas *garder*. **Les deux gardiens n'existent pas** ; les
  deux qui veillent sont le Sage et le Chien. C'était le seul point du lore qui réinterprétait le
  canon — il est validé, et tout le dispositif tient dessus.
- **§6 — la plaque du Consignat est à créer** : un sprite de plaque et un texte, posés près de la
  Rose. C'est le seul élément du lore qui demande un asset neuf.
- **§1 — les noms propres sont tous retenus tels quels** : **Vaudreuse**, **la Verne**, **la
  Pourpre**, **Mirevaux**, **Perrine Vaux**, **le Consignat**, **le Bornage**, **la Carrière**, **le
  Registre**.

### Encore ouvert

1. **Qui a écrit la première page du Carnet ?** Le lore retient que le joueur tient le carnet d'un
   veilleur mort, et que le Sage reconnaît l'objet, pas l'homme. Que ce veilleur soit ou non **la
   mère de l'Enfant** est laissé ouvert — c'est plus fort si c'est elle, c'est plus propre si le jeu
   ne le dit jamais.

2. **Les accents.** Confirmer que c'est bien une contrainte de police, et le documenter dans le code.
   C'est cinq minutes et ça évite un bug d'affichage en production.

3. **Le prix du Rappel chiffré** (§7.2) — dix cordes, cinq paliers de dégradation, la Femme en
   dernière corde. C'est ce qui donne au hub sa tension, mais ça engage l'équilibrage du jeu entier
   et le HUD.

4. **Le Premier Volume du Registre.** Trois volumes sont localisables (le Consignat, Perrine, le
   Bornage). Le **premier** — celui de la Clôture elle-même — n'est jamais retrouvé. Question laissée
   ouverte par choix : **le joueur ne doit pas pouvoir lire ce qui l'a perdu.**

5. **Qu'est-ce qui a fermé Vaudreuse, et qui n'a jamais fini de fermer ?** Jamais montré, jamais
   nommé, jamais combattu. C'est délibéré : le jeu dit que ça existe et s'arrête là.

6. **Perrine a-t-elle raison ?** Non — mais pas entièrement tort. La dernière scène doit laisser sa
   part de vérité intacte, et le geste final du joueur doit être quelque chose que le Consignat
   aurait refusé de faire.

7. **Le destin de la Femme.** Descendue au puits, ou assise au bord. Le lore ne tranche pas : les
   deux sont une fin de deuil.

8. **Le Chien.** Il est à la borne, dans un hameau qui n'existe plus. Personne ne sait s'il tient
   encore quelque chose — et lui non plus.

9. **Et si le joueur n'était pas le premier à avoir refusé d'écrire comme un Recenseur ?** Question
   ouverte, à ne jamais refermer.

10. **La Silhouette encapuchonnée** — la seule hypothèse que je propose de garder ouverte sans jamais
    la confirmer : elle est **quelqu'un qui est déjà passé par là**. Un précédent veilleur. Elle est
    placée exactement à l'endroit où l'on franchit la limite, et c'est le seul personnage qui se
    tienne du côté de la chose sans rien demander.
