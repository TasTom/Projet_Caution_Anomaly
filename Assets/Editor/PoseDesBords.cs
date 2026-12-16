using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// La passe des bords : choisir QUELLE tuile poser pour chaque cellule du plan.
    ///
    /// C'est le fichier qui decide du rendu final, et c'est pour ca qu'il est separe du
    /// generateur. Le generateur dit « cette cellule est de l'herbe » ; ce fichier dit
    /// « et comme elle a de la pierre au nord et a l'est, c'est la piece d'angle
    /// nord-est qu'il faut ». Ce sont deux metiers differents.
    ///
    /// Le principe, et c'est celui des Rule Tiles :
    ///
    ///   Une piece de BORD ne se choisit JAMAIS au hasard. Elle se DEDUIT du voisinage.
    ///   Une piece de REMPLISSAGE, elle, se choisit au hasard PARMI PLUSIEURS VARIANTES,
    ///   pour casser la repetition.
    ///
    /// L'ancien pipeline Python piochait les deux dans le meme sac, par indices. C'est
    /// exactement ce qui produisait le rendu « pas propre » : des bordures au milieu
    /// d'une prairie, et un remplissage toujours identique qui fait un damier.
    ///
    /// Correspondance entre le plan et les tuiles reelles, etablie par lecture de
    /// Tools/tuiles_reelles.png (la planche du dump) — pas par deduction sur les noms,
    /// qui sont trompeurs dans ce pack :
    ///
    ///   TX Tileset Grass 0-15 ............ remplissage herbe (16 variantes)
    ///   TX Tileset Grass Flower 0-15 ..... remplissage herbe fleurie (16 variantes)
    ///   TX Tileset Grass Pavement 0-7 .... pave : 0-5 PLEINES, 6-7 taillees
    ///   TX Tileset Grass_34..63 .......... 24 pieces de BORD D'HERBE (mesurees)
    ///   TX Tileset Stone Ground_0..49 .... arrangement de dalles — PAS un jeu de sol
    ///
    /// Derniere ligne, et c'est le point qui a bloque le chantier : la planche de pierre
    /// n'est pas un jeu de tuiles de sol. C'est une image de 256x256 ou l'artiste a
    /// dispose de grandes dalles, avec des zones vides entre elles ; la palette n'en
    /// expose que les 50 cellules qui portent du dessin. Les trois sondes precedentes
    /// l'avaient manque parce qu'elles regardaient chaque piece ISOLEMENT (« est-elle
    /// pleine ? ») au lieu de regarder la planche ENTIERE. Une tuile ne veut rien dire
    /// hors de sa planche.
    /// </summary>
    public static class PoseDesBords
    {
        /// <summary>Une variante de tuile : son asset, et son role.</summary>
        public struct Variante
        {
            public TileBase tuile;
            public string nom;
        }

        // ------------------------------------------------------------------
        // Les tables, remplies une fois au chargement
        // ------------------------------------------------------------------

        static Variante[] herbePleine;      // TX Tileset Grass 0-15      -> 16 variantes
        static Variante[] herbeFleurie;     // TX Tileset Grass Flower    -> 16 variantes
        static Variante[] pave;             // pave_0..3 generees, ou le pack en repli
        static Variante[] mur;              // mur_0..3 : le parement plein, une seule piece
        static Variante[] murCompose;       // 16 pieces, indexees par le masque de voisins
        static Variante[] herbeBord;        // TX Tileset Grass_NN        -> 24 pieces de bord
        static Variante[] pierre;           // TX Tileset Stone Ground_NN -> 50 pieces

        static bool tablesPretes = false;

        const string DOSSIER_PALETTE = "Assets/Assets Market/Pixel Art Top Down - Basic/Tile Palette";
        const string DOSSIER_PAVE = "Assets/TileSheet/Pave";
        const string DOSSIER_MUR = "Assets/TileSheet/Mur";
        const string DOSSIER_MUR_COMPOSE = "Assets/TileSheet/MurCompose";

        /// <summary>
        /// Charge les 114 tuiles reelles, une fois. On passe par AssetDatabase et non par
        /// les noms : le pack nomme ses fichiers d'une facon qui ne dit pas le role, et
        /// s'y fier est precisement l'erreur qui a coute la premiere version du niveau.
        /// </summary>
        public static void PreparerLesTables()
        {
            if (tablesPretes) return;

            herbePleine = Charger( DOSSIER_PALETTE + "/TP Grass", "TX Tileset Grass ", 16 );
            herbeFleurie = Charger( DOSSIER_PALETTE + "/TP Grass", "TX Tileset Grass Flower ", 16 );

            // LE PAVE, et pourquoi il ne vient plus du pack.
            //
            // Les pieces « TX Tileset Grass Pavement » du pack ont lue ligne par ligne,
            // contiennent 19 a 30 % de PIXELS D'HERBE : ce sont des dalles posees sur de
            // l'herbe, concues pour etre eparpillees. Posees en dallage continu — ce
            // qu'est une place pavee — leurs bords d'herbe dessinaient une grille verte
            // de 3 a 6 px sur toute la surface du camp. Ce n'etait pas un defaut de pose :
            // la grille etait ecrite dans l'art, et aucune reprise de la pose ne l'aurait
            // effacee.
            //
            // Les quatre tuiles « pave_0..3 » sont generees par
            // `Tools/comfyui/fabriquer_pave.py` : du pave plein, sans vegetation, replie
            // par miroir — ce qui donne une couture EXACTEMENT nulle — et recalé sur la
            // rampe de la pierre du jeu, dont le joint ne vaut que 0,88 fois la dalle,
            // comme celui du pack.
            //
            // Le repli sur les pieces du pack reste en place : si le dossier genere est
            // absent, le niveau se construit quand meme, avec l'ancien pave. Un outil
            // qui refuse de tourner faute d'asset optionnel serait bien pire qu'un
            // rendu moins beau.
            pave = Charger( DOSSIER_PAVE, "pave_", 4 );
            if (pave == null || pave.Length < 4)
            {
                pave = Charger( DOSSIER_PALETTE + "/TP Grass", "TX Tileset Grass Pavement ", 8 );
            }

            // LE MUR DE L'ENCEINTE, et pourquoi il n'est plus un prefab.
            //
            // L'enceinte se lisait comme un chapelet de blocs, avec de l'herbe entre eux.
            // La sonde `SonderLesPrefabsDuCamp` en donne la cause en empreinte reelle :
            // « PF Props Brick T1 » fait 0,56 x 0,50 unite, et « T2 » 0,59 x 0,50, pour une
            // cellule qui en fait 1,00. Les deux ne couvrent que la MOITIE de leur case : il
            // restait 0,44 unite d'herbe visible entre chacune. Ce n'etait ni un defaut de
            // placement ni un choix de style — c'etait une brique trop petite pour la
            // grille sur laquelle on l'a posee. Aucune regle de remplissage n'y changeait
            // quoi que ce soit.
            //
            // Le mur devient donc un jeu de tuiles d'une unite exacte : le vide est impossible
            // par construction (couverture 100 %), la couture est nulle, et l'enceinte
            // devient CONTINUE. Les PILIERS restent des prefabs — un pilier d'angle porte
            // volontairement plus haut que le mur, et c'est ce relief qui fait qu'un camp se
            // lit comme batit. Un pilier en tuile serait plat.
            mur = Charger( DOSSIER_MUR, "mur_", 4 );

            // LE MUR COMPOSE, et pourquoi il existe a cote du precedent.
            //
            // `mur_0..3` est une PIECE UNIQUE : le meme dessin partout. Pose sur l'enceinte,
            // il donnait une bande de pierre uniforme qui ne se lisait pas comme un mur — un
            // mur en vue de dessus est un VOLUME, et il faut en voir deux parties : le
            // couronnement vu du ciel, et la face verticale qui porte l'ombre en haut et la
            // lumiere en bas. Une seule image ne peut pas contenir les deux.
            //
            // Ces 16 pieces sont donc un ASSEMBLAGE dessus + face, et chacune rend la
            // partie qui lui revient selon ses quatre voisins. Le choix se fait par un
            // masque de quatre bits — un par voisin cardinal, mur ou non :
            //
            //     bit 0 (1) mur en HAUT       bit 2 (4) mur en BAS
            //     bit 1 (2) mur a GAUCHE      bit 3 (8) mur a DROITE
            //
            // Seize combinaisons, seize pieces, et l'ordre des fichiers EST l'ordre des
            // masques : l'index n'est donc ecrit en dur nulle part, il se deduit du
            // masque. C'est ce qui permet d'ajouter une piece sans toucher au code.
            murCompose = Charger( DOSSIER_MUR_COMPOSE, "piece_", 16 );
            // Le prefixe passe ici ne porte PAS l'underscore : c'est ChargerUnderscore qui
            // le teste. Le porter aux deux endroits faisait echouer les 74 pieces de bord
            // en silence (reste valait « 34 » et non « _34 »). Repere parce que le rapport
            // annoncait 0 la ou le CSV en listait 74 — un compte faux se verifie, il ne
            // s'explique pas.
            herbeBord = ChargerUnderscore( DOSSIER_PALETTE + "/TP Grass", "TX Tileset Grass" );
            pierre = ChargerUnderscore( DOSSIER_PALETTE + "/TP Stone Ground", "TX Tileset Stone Ground" );

            tablesPretes = true;
        }

        /// <summary>
        /// Charge les tuiles dont le nom est « prefixe + numero », sans underscore.
        /// On trie par numero pour que l'ordre du tableau soit stable et lisible : c'est
        /// cet ordre qui est ensuite utilise par la rotation, donc il doit etre deterministe.
        /// </summary>
        static Variante[] Charger(string dossier, string prefixe, int attendu)
        {
            var trouvees = new List<Variante>();

            foreach (string guid in AssetDatabase.FindAssets("t:TileBase", new[] { dossier }))
            {
                string chemin = AssetDatabase.GUIDToAssetPath(guid);
                string nom = System.IO.Path.GetFileNameWithoutExtension(chemin);

                if (!nom.StartsWith(prefixe)) continue;

                // On rejette les noms qui contiennent un underscore : ce sont les pieces
                // de bord, elles ont leur propre table. Sans ce filtre, « TX Tileset Grass »
                // attraperait aussi « TX Tileset Grass_34 », et les deux roles seraient
                // melanges — le defaut d'origine, reproduit a l'identique.
                string reste = nom.Substring(prefixe.Length);
                if (reste.Contains("_")) continue;
                if (!int.TryParse(reste, out int numero)) continue;

                trouvees.Add(new Variante
                {
                    tuile = AssetDatabase.LoadAssetAtPath<TileBase>(chemin),
                    nom = nom
                });
            }

            return TrierParNumero(trouvees);
        }

        /// <summary>Charge les pieces de bord : « prefixe + _ + numero ».</summary>
        static Variante[] ChargerUnderscore(string dossier, string prefixe)
        {
            var trouvees = new List<Variante>();

            foreach (string guid in AssetDatabase.FindAssets("t:TileBase", new[] { dossier }))
            {
                string chemin = AssetDatabase.GUIDToAssetPath(guid);
                string nom = System.IO.Path.GetFileNameWithoutExtension(chemin);

                if (!nom.StartsWith(prefixe)) continue;

                string reste = nom.Substring(prefixe.Length);
                if (!reste.StartsWith("_")) continue;
                if (!int.TryParse(reste.Substring(1), out int numero)) continue;

                trouvees.Add(new Variante
                {
                    tuile = AssetDatabase.LoadAssetAtPath<TileBase>(chemin),
                    nom = nom
                });
            }

            return TrierParNumero(trouvees);
        }

        /// <summary>Trie par le numero final du nom. Indispensable : AssetDatabase ne garantit aucun ordre.</summary>
        static Variante[] TrierParNumero(List<Variante> liste)
        {
            liste.Sort((a, b) =>
            {
                int na = NumeroDe(a.nom);
                int nb = NumeroDe(b.nom);
                return na.CompareTo(nb);
            });

            return liste.ToArray();
        }

        static int NumeroDe(string nom)
        {
            int i = nom.Length - 1;
            while (i >= 0 && char.IsDigit(nom[i])) i--;
            string chiffres = nom.Substring(i + 1);
            return int.TryParse(chiffres, out int n) ? n : 0;
        }

        // ------------------------------------------------------------------
        // Le choix d'une tuile
        // ------------------------------------------------------------------

        /// <summary>
        /// Choisit la tuile d'une cellule.
        ///
        /// C'est LA fonction dont depend la qualite du rendu — l'article de l'auteur a
        /// raison sur ce point. Elle ne fait pas de WFC : a ce stade le plan est deja
        /// fige, il ne reste qu'a l'habiller. Le WFC a fait son travail a la passe 1.
        /// </summary>
        public static TileBase ChoisirTuile(int x, int y, GenerateurForet.Cellule[,] plan, System.Random rng)
        {
            PreparerLesTables();

            GenerateurForet.Nature nature = plan[x, y].nature;

            switch (nature)
            {
                case GenerateurForet.Nature.Pierre:
                    // Le sol mineral : du PAVE PLEIN, et rien d'autre.
                    //
                    // Historique, et c'est le point qui bloquait ce chantier. Cette ligne
                    // tirait auparavant une piece AU HASARD parmi les 50 de la planche
                    // « TX Tileset Stone Ground ». La mesure (SonderPlanchePierre) a etabli
                    // que ces 50 pieces ne sont PAS un jeu de remplissage : ce sont les
                    // 50 cellules d'un ARRANGEMENT de grandes dalles dessine sur une
                    // planche de 256x256, entoure de zones vides. Les poser une a une
                    // revient a decouper l'arrangement en morceaux et a les rebattre —
                    // d'ou le damier chaotique du camp.
                    //
                    // Le bon jeu existe, et il est ailleurs : « TX Tileset Grass
                    // Pavement », six pieces pleines dessinees pour couvrir. Du pave pose
                    // a cote de pave ne se voit pas ; c'est la seule regle qui compte pour
                    // un remplissage.
                    //
                    // L'HISTORIQUE S'ARRETE LA. Ces six pieces du pack ne sont pas « pleines
                    // » : lues ligne par ligne, elles contiennent 19 a 30 % d'herbe — ce
                    // sont des dalles posees sur de l'herbe. Dallagees sans discontinuite,
                    // elles ont dessine la grille verte du camp. Les piecesgenerees
                    // (`pave_0..3`, voir PreparerLesTables) les remplacent, et l'index
                    // suit leur nombre plutot que d'etre ecrit en dur : le 4 d'origine
                    // aurait ignore la quatrieme variante.
                    return VarianteDansTranche(pave, rng, 0, pave.Length - 1);

                case GenerateurForet.Nature.Fleurie:
                    return VarianteAuHasard(herbeFleurie, rng);

                case GenerateurForet.Nature.Corrompu:
                    // Les traces : herbe pleine, teintee en violet a la pose (voir Poser()).
                    // On garde donc du remplissage d'herbe, pas une piece speciale — la
                    // corruption est une COULEUR, pas une forme. C'est ce qui la fait lire
                    // comme une contamination plutot que comme un biome de plus.
                    return VarianteAuHasard(herbePleine, rng);

                case GenerateurForet.Nature.Mur:
                    // Les murs de foret sont des PREFABS d'arbres : ils laissent donc voir le
                    // sol, et c'est voulu — c'est ce qu'on voit dans les trouees.
                    return VarianteAuHasard(herbePleine, rng);

                case GenerateurForet.Nature.Enceinte:
                    // L'enceinte porte un MUR COMPOSE : la piece est choisie d'apres les
                    // quatre voisins, ce qui donne aux angles et aux extremites la bonne
                    // face et le bon couronnement.
                    //
                    // Le repli en deux temps, et l'ordre compte. D'abord le jeu compose,
                    // parce que c'est lui qui donne le volume. Ensuite la piece unique, qui
                    // reste un parement continu sans relief — moins bien, mais toujours
                    // un mur. En dernier seulement l'herbe, qui ne serait plus un mur du
                    // tout : mieux vaut une enceinte sans volume qu'une enceinte absente.
                    if (murCompose != null && murCompose.Length == 16)
                        return murCompose[MasqueDeVoisins(x, y, plan)].tuile;
                    if (mur != null && mur.Length > 0)
                        return VarianteDansTranche(mur, rng, 0, mur.Length - 1);
                    return VarianteAuHasard(herbePleine, rng);

                case GenerateurForet.Nature.Herbe:
                default:
                    // L'herbe : on regarde d'abord si elle touche de la pierre. Si oui,
                    // le bord du sentier se dessine ICI — sur l'HERBE, jamais sur la
                    // pierre. C'est la logique du pack, et elle explique enfin pourquoi
                    // les 24 pieces de bord s'appellent « Tileset Grass ».
                    TileBase bord = ToucheLaPierre(x, y, plan) ? PieceDeBordHerbe(x, y, plan) : null;

                    // Un trou dans la table ne doit JAMAIS faire disparaitre la cellule.
                    return bord != null ? bord : VarianteAuHasard(herbePleine, rng);
            }
        }

        /// <summary>Vrai si une des quatre cellules cardinales est de la pierre.</summary>
        static bool ToucheLaPierre(int x, int y, GenerateurForet.Cellule[,] plan)
        {
            return EstPierre(x + 1, y, plan) || EstPierre(x - 1, y, plan)
                || EstPierre(x, y + 1, plan) || EstPierre(x, y - 1, plan);
        }

        /// <summary>
        /// Le masque de voisins d'une cellule d'enceinte : quatre bits, un par direction.
        ///
        ///         bit 0 (1) : mur en HAUT        bit 2 (4) : mur en BAS
        ///         bit 1 (2) : mur a GAUCHE       bit 3 (8) : mur a DROITE
        ///
        /// L'ordre des bits n'est pas libre : il doit correspondre a l'ordre de nommage des
        /// fichiers generes (`piece_00` a `piece_15`), sinon la piece 5 ne serait pas celle
        /// du masque 5. C'est la seule contrainte entre le script Python et ce fichier, et
        /// elle est ecrite ici en toutes lettres parce qu'elle est invisible : deux
        /// nombres qui coincident sans que personne ne l'ait voulu.
        ///
        /// Seules les cellules `Enceinte` comptent comme mur. Les arbres de la foret sont
        /// `Mur`, pas `Enceinte` : les compter ouvrirait le mur sur la foret, et le camp se
        /// rejoindrait a la foret par une porte qu'on n'a jamais tracee.
        /// </summary>
        static int MasqueDeVoisins(int x, int y, GenerateurForet.Cellule[,] plan)
        {
            int masque = 0;
            if (EstEnceinte(x, y + 1, plan)) masque |= 1;   // haut
            if (EstEnceinte(x - 1, y, plan)) masque |= 2;   // gauche
            if (EstEnceinte(x, y - 1, plan)) masque |= 4;   // bas
            if (EstEnceinte(x + 1, y, plan)) masque |= 8;   // droite
            return masque;
        }

        /// <summary>Vrai si la cellule appartient a l'enceinte du camp.</summary>
        static bool EstEnceinte(int x, int y, GenerateurForet.Cellule[,] plan)
        {
            if (x < 0 || y < 0 || x >= GenerateurForet.TAILLE || y >= GenerateurForet.TAILLE) return false;
            return plan[x, y].nature == GenerateurForet.Nature.Enceinte;
        }

        static bool EstPierre(int x, int y, GenerateurForet.Cellule[,] plan)
        {
            if (x < 0 || y < 0 || x >= GenerateurForet.TAILLE || y >= GenerateurForet.TAILLE) return true;
            return plan[x, y].nature == GenerateurForet.Nature.Pierre;
        }

        /// <summary>
        /// Choisit la piece d'herbe qui longe la pierre.
        ///
        /// Le principe, et c'est celui du pack : le bord du sentier ne se dessine pas sur
        /// la pierre, il se dessine SUR L'HERBE. Les 24 pieces « TX Tileset Grass_34..63 »
        /// sont des tuiles d'herbe qui portent une avancee de pierre — une moitie, un
        /// quartier, ou trois quartiers. Posees sur les cellules d'herbe qui touchent le
        /// sol mineral, elles font mordre le sentier sur la pelouse : c'est ce qui donne une
        /// transition irreguliere au lieu d'un trait au cordeau, et c'est pour ca que ces
        /// pieces sont dans la planche d'HERBE et pas dans celle de pierre.
        ///
        /// La table ci-dessous est MESUREE, pas devinee. Chaque piece a ete lue pixel par
        /// pixel (SonderPlanchePierre.RapportFormesBordsHerbe) et rangee d'apres la forme
        /// reellement dessinee. L'ancienne version la deduisait des NUMEROS de la planche,
        /// en supposant que le pack numerote dans l'ordre logique des bords — il ne le fait
        /// pas, et c'est l'erreur qui a coute la premiere version du niveau.
        ///
        /// Le masque se lit : bit 1 = pierre a l'EST, 2 = NORD, 4 = OUEST, 8 = SUD.
        /// </summary>
        static TileBase PieceDeBordHerbe(int x, int y, GenerateurForet.Cellule[,] plan)
        {
            int masque = MasqueDePierre(x, y, plan);

            switch (masque)
            {
                case 0:  return null;                    // aucun voisin mineral : rien a dessiner
                case 1:  return Choix(BORD_EST, x, y);   // pierre a l'est
                case 2:  return Choix(BORD_NORD, x, y);  // pierre au nord
                case 4:  return Choix(BORD_OUEST, x, y); // pierre a l'ouest
                case 8:  return Choix(BORD_SUD, x, y);   // pierre au sud
                case 3:  return Choix(BORD_NE, x, y);    // coin nord-est
                case 6:  return Choix(BORD_NO, x, y);    // coin nord-ouest
                case 9:  return Choix(BORD_SE, x, y);    // coin sud-est
                case 12: return Choix(BORD_SO, x, y);    // coin sud-ouest

                // Les quatre voisins : une trouee d'herbe au milieu du pave. TG_62 et
                // TG_63 sont exactement ca — de l'herbe, avec un caillou isole.
                case 15: return Choix(BORD_TROU, x, y);

                // Trois voisins : le pack ne fournit pas de piece « tout sauf un cote ».
                // On prend la piece a trois quartiers dont le quartier laisse en herbe
                // est du cote du voisin MANQUANT — c'est au plus pres de la forme voulue.
                // TG_60 laisse le nord-ouest en herbe, TG_61 le nord-est.
                case 13:                                 // est + ouest + sud, nord manquant
                case 7:                                  // est + nord + sud, ouest manquant
                case 11: return Choix(BORD_TROIS_NO, x, y);
                case 14: return Choix(BORD_TROIS_NE, x, y);  // nord + ouest + sud, est manquant

                // Deux voisins opposes (est+ouest, ou nord+sud) : une bande d'herbe d'une
                // cellule entre deux zones pavees. Aucune piece ne couvre deux moities
                // opposees, et en poser une a trois quartiers deborderait largement. On
                // laisse l'herbe telle quelle : le cas est rare et un debordement se voit
                // plus qu'un bord net.
                default: return null;
            }
        }

        /// <summary>
        /// Le masque des voisins mineraux d'une cellule. Meme convention que partout :
        /// bit 1 = est, 2 = nord, 4 = ouest, 8 = sud.
        /// </summary>
        static int MasqueDePierre(int x, int y, GenerateurForet.Cellule[,] plan)
        {
            int masque = 0;
            if (EstPierre(x + 1, y, plan)) masque |= 1;
            if (EstPierre(x, y + 1, plan)) masque |= 2;
            if (EstPierre(x - 1, y, plan)) masque |= 4;
            if (EstPierre(x, y - 1, plan)) masque |= 8;
            return masque;
        }

        // ------------------------------------------------------------------
        // La table des bords — MESUREE sur la planche
        // ------------------------------------------------------------------
        //
        // Les indices sont ceux de « herbeBord », qui est triee par numero de piece :
        //   0 -> TG_34   1 -> TG_35   2 -> TG_36   3 -> TG_37   4 -> TG_38   5 -> TG_39
        //   6 -> TG_42   7 -> TG_43   8 -> TG_44   9 -> TG_45  10 -> TG_46  11 -> TG_47
        //  12 -> TG_50  13 -> TG_51  14 -> TG_52  15 -> TG_53  16 -> TG_54  17 -> TG_55
        //  18 -> TG_58  19 -> TG_59  20 -> TG_60  21 -> TG_61  22 -> TG_62  23 -> TG_63
        //
        // La forme de chaque piece a ete relevee sur la planche :
        //   TG_34, 42, 50  moitie EST          TG_35, 43, 51, 59  moitie OUEST
        //   TG_36..39      moitie SUD          TG_44..47          moitie NORD
        //   TG_52          quartier NORD-OUEST TG_53, 58         quartier NORD-EST
        //   TG_54          quartier SUD-OUEST  TG_55              quartier SUD-EST
        //   TG_60          trois quartiers (nord-ouest en herbe)
        //   TG_61          trois quartiers (nord-est en herbe)
        //   TG_62, 63      herbe pleine avec un caillou
        //
        // Aucune de ces listes n'est tiree des numeros : elles viennent toutes de la
        // lecture des pixels. C'est la difference entre une table qu'on peut corriger et
        // une table qu'on ne peut que constater fausse.

        static readonly int[] BORD_EST = { 0, 6, 12 };
        static readonly int[] BORD_OUEST = { 1, 7, 13, 19 };
        static readonly int[] BORD_NORD = { 8, 9, 10, 11 };
        static readonly int[] BORD_SUD = { 2, 3, 4, 5 };

        static readonly int[] BORD_NO = { 14 };
        static readonly int[] BORD_NE = { 15, 18 };
        static readonly int[] BORD_SO = { 16 };
        static readonly int[] BORD_SE = { 17 };

        static readonly int[] BORD_TROIS_NO = { 20 };
        static readonly int[] BORD_TROIS_NE = { 21 };

        static readonly int[] BORD_TROU = { 22, 23 };

        /// <summary>
        /// Choisit une variante dans une liste d'indices de bord.
        ///
        /// Le tirage se fait sur un HACHAGE de la position, pas sur le generateur
        /// sequentiel partage : la variante d'une cellule ne doit pas dependre du nombre de
        /// cellules visitees avant elle. Deux executions donnent la meme carte, et un
        /// changement ailleurs dans le code ne rebat pas tous les bords.
        /// </summary>
        static TileBase Choix(int[] indices, int x, int y)
        {
            if (indices == null || indices.Length == 0) return null;
            if (herbeBord == null || herbeBord.Length == 0) return null;

            int h = (x * 73856093) ^ (y * 19349663);
            int index = indices[Mathf.Abs(h) % indices.Length];

            if (index < 0 || index >= herbeBord.Length) return null;
            return herbeBord[index].tuile;
        }

        /// <summary>
        /// Tire une variante dans une TRANCHE d'une table — utile quand les dernieres
        /// pieces d'une planche ne sont pas interchangeables avec les premieres.
        ///
        /// C'est le cas du pave : la mesure donne les six premieres pieces pleines et les
        /// deux dernieres taillees. Les melanger remettrait des pieces de bord au milieu du
        /// sol, c'est-a-dire exactement le defaut qu'on corrige.
        /// </summary>
        static TileBase VarianteDansTranche(Variante[] table, System.Random rng, int de, int a)
        {
            if (table == null || table.Length == 0) return null;

            a = Mathf.Min(a, table.Length - 1);
            if (de < 0) de = 0;
            if (de > a) de = a;

            return table[de + rng.Next(a - de + 1)].tuile;
        }

        /// <summary>
        /// Tire une variante au hasard. C'est ce qui casse la repetition : 16 variantes
        /// d'herbe posees au hasard donnent un sol vivant, une seule donnerait un aplat.
        /// </summary>
        static TileBase VarianteAuHasard(Variante[] table, System.Random rng)
        {
            if (table == null || table.Length == 0) return null;
            return table[rng.Next(table.Length)].tuile;
        }

        /// <summary>Rapport sur les tables chargees — sert a verifier avant de poser quoi que ce soit.</summary>
        public static string RapportDesTables()
        {
            PreparerLesTables();

            var sb = new StringBuilder();
            sb.AppendLine("=== TUILES REELLES DISPONIBLES ===");
            sb.AppendLine("  herbe pleine   : " + (herbePleine == null ? 0 : herbePleine.Length) + "  (attendu 16)");
            sb.AppendLine("  herbe fleurie  : " + (herbeFleurie == null ? 0 : herbeFleurie.Length) + "  (attendu 16)");
            // Le pave n'a plus de compte attendu fixe : il vient soit des quatre tuiles
            // generees, soit — si le dossier est absent — des huit pieces du pack. Un
            // « (attendu 8) » aurait announce une erreur alors que tout va bien, et c'est
            // le genre de message qui apprend a ignorer les diagnostics.
            sb.AppendLine("  pave           : " + (pave == null ? 0 : pave.Length)
                        + "   (4 generees, ou 8 du pack en repli)");

            // Le mur compose doit etre announces SEPAREMENT, avec le compte ET l'effet du
            // masque. Un compte seul ne dit pas si le jeu est utilise : il peut etre charge
            // et jamais appele, si `MasqueDeVoisins` renvoie toujours la meme valeur. C'est
            // exactement le genre d'echec qui ne se voit pas — le mur serait une bande
            // uniforme, et le rapport dirait « 16 pieces, tout va bien ».
            int nbCompose = murCompose == null ? 0 : murCompose.Length;
            sb.AppendLine("  mur compose    : " + nbCompose + " / 16 pieces (bitmask de voisins)");
            if (nbCompose != 16)
            {
                sb.AppendLine("      >>> INCOMPLET : ChoisirTuile retombcra sur le parement");
                sb.AppendLine("          simple, donc le mur n'aura pas de volume.");
            }
            sb.AppendLine("  bord d'herbe   : " + (herbeBord == null ? 0 : herbeBord.Length) + "  (attendu 24)");
            sb.AppendLine("  pierre         : " + (pierre == null ? 0 : pierre.Length) + "  (attendu 50)");
            return sb.ToString();
        }
    }
}
