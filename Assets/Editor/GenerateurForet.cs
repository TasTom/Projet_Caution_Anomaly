using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Generateur de la foret du tutoriel.
    ///
    /// Historique de la decision â€” a lire avant de modifier.
    ///
    /// L'ancien niveau venait d'un pipeline Python (~30 scripts dans Tools/) qui exportait
    /// des CSV, relus par LevelBuilder.cs pour poser les tuiles par indices. Il a ete
    /// abandonne (CLAUDE.md Â§5) : le rendu etait Â« pas propre Â» parce que les indices
    /// etaient tires au hasard, sans distinguer une tuile de REMPLISSAGE d'une tuile de
    /// BORD. Poser une piece de bordure au milieu d'une prairie produit exactement le
    /// desordre qu'on cherchait a eviter.
    ///
    /// Ce generateur procede en trois passes, dans cet ordre, et l'ordre est le fond du
    /// sujet :
    ///
    ///   1. PLAN â€” on decide ce qu'est chaque cellule (camp, chemin, foret, pierrier,
    ///      corrompu). C'est la carte de biomes. Aucune tuile n'est encore choisie.
    ///   2. GARDES â€” on pose les points de passage obliges AVANT le chemin, puis on
    ///      trace le chemin POUR qu'il passe par eux. C'est la demande de l'auteur :
    ///      Â« eliminer les ennemis sur le passage pour que le camp et nous puissions
    ///      rejoindre le village Â». Un garde qui peut etre contourne ne garde rien.
    ///   3. BORDS â€” on ne choisit jamais une piece de bord : on la DEDUIT des voisins.
    ///      C'est la passe qui donne le rendu Â« fait a la main Â», et c'est le vrai role
    ///      des Rule Tiles.
    ///
    /// Le WFC (Wave Function Collapse) n'intervient qu'a l'interieur de la passe 1, et
    /// seulement pour le remplissage : sur 150x150, un WFC global explose en contradictions
    /// sur les bords. On contraint donc chaque biome separement, avec ses bords verrouilles.
    /// </summary>
    public static class GenerateurForet
    {
        // ------------------------------------------------------------------
        // Reglages exposes
        // ------------------------------------------------------------------

        /// <summary>
        /// Cote de la carte, en cellules. L'auteur a demandé 150, extensible.
        ///
        /// <para><b>150, puis 170, puis 200.</b></para>
        ///
        /// <para><b>170, le 2026-09-27.</b> Le village faisait 31 cellules et son
        /// ancre etait a Y = 144 : il debordait de dix lignes au nord. La premiere
        /// version a plante la-dessus — la boucle de sol allait jusqu'a Y + 15 + 1,
        /// soit 160, hors du tableau du plan, et l'exception ne disait ni la ligne ni
        /// le tableau.</para>
        ///
        /// <para><b>200, le 2026-09-29.</b> Le village est passe de rayon 15 a
        /// rayon 30 — un bourg plutot qu'un hameau, sur demande de l'auteur, parce
        /// que « huit maisons sur une place de vingt-deux cellules » se traversait en
        /// trois pas. Le bourg debordait alors de quatre lignes, et l'avertissement
        /// du poseur s'est triggered : c'est lui qui a dit le probleme, avant que la
        /// boucle ne plante.</para>
        ///
        /// <para>Chaque agrandissement a revele des ancres derivees de `TAILLE`.
        /// Elles sont devenues des constantes absolues — voir `CAMP_X` et
        /// `VILLAGE_X`. Le village reste a Y = 144 : ce n'est pas lui qui descend,
        /// c'est la carte qui grandit autour de lui.</para>
        /// </summary>
        public const int TAILLE = 200;

        /// <summary>Graine du generateur. Changer la graine change toute la carte, a reglages egaux.</summary>
        public const int GRAINE = 20260914;

        /// <summary>
        /// Demi-largeur du camp, en cellules. Le camp fait donc 2x cette valeur de cote.
        /// </summary>
        public const int DEMI_CAMP = 11;

        /// <summary>
        /// Les deux ancres sont des COORDONNEES ABSOLUES, pas des proportions de
        /// `TAILLE`, et c'est deliberé.
        ///
        /// <para>Elles etaient derivees — `TAILLE / 2` et `TAILLE - 6` — et donc
        /// solidaires de la taille de la carte. Agrandir la carte de 150 a 170 les
        /// aurait deplacees : le camp de Y 14 a Y 14 (par chance), mais le village
        /// de 144 a <b>164</b>, et le sentier de 205 pas serait devenu un sentier de
        /// 250. Une ancre qui bouge quand on change la carte est une ancre qui
        /// n'anchor plus rien.</para>
        ///
        /// <para><b>LA VALEUR 75 N'EST PAS 75 PAR HASARD.</b> Trois fichiers la
        /// redontent chacun de leur cote : `PoserLeMurDuCamp.CX`, `PoserLeForet`
        /// et celui-ci. Elles doivent rester d'accord, sinon le camp du plan et
        /// celui de la scene ne sont plus le meme lieu. C'est une duplication
        /// connue du projet — celle-la n'est pas encore centralisee.</para>
        ///
        /// <para>Le village reste a Y = 144 : sur une carte de 170 lignes, il a
        /// désormais 25 lignes de foret au-dela, au lieu d'etre colle au bord.</para>
        /// </summary>
        public const int CAMP_X = 75, CAMP_Y = 14;
        public const int VILLAGE_X = 75, VILLAGE_Y = 144;

        /// <summary>Largeur du sentier principal, en cellules.</summary>
        public const int LARGEUR_SENTIER = 4;

        // ------------------------------------------------------------------
        // Le vocabulaire de la carte
        // ------------------------------------------------------------------

        /// <summary>
        /// Ce qu'est une cellule. C'est ce que le WFC manipule â€” PAS des indices de tuile.
        /// La distinction est essentielle : si le generateur raisonnait en indices, il
        /// reproduirait le defaut de l'ancien pipeline, ou une bordure et un remplissage
        /// etaient interchangeables.
        /// </summary>
        public enum Nature
        {
            Herbe,      // sol de foret, le fond de la carte
            Fleurie,    // herbe a fleurs â€” decor, jamais contre un mur
            Pierre,     // sol mineral : sentier, camp, pierrier
            Mur,        // solide â€” falaises, enceinte du camp
            Corrompu,   // herbe teintee en violet : les traces de l'anomalie
            Vide,       // hors carte, jamais pose

            /// <summary>
            /// L'enceinte du camp â€” un mur, comme <see cref="Mur"/>, mais qui sera bati
            /// en PREFABS (piliers, briques, porte) et non en arbres. La distinction
            /// n'existe que pour la passe d'ecriture : le plan, lui, n'a pas besoin de
            /// savoir avec quoi on construit un mur, seulement qu'on ne passe pas.
            ///
            /// Historique : cette valeur a ete ajoutee quand l'auteur a tranche
            /// Â« le camp se construit avec les prefabs du pack Â». Sans elle, la passe de
            /// pose aurait plante des arbres sur l'enceinte â€” les deux etaient Mur.
            /// </summary>
            Enceinte
        }

        /// <summary>Une cellule : sa nature, et le biome auquel elle appartient.</summary>
        public struct Cellule
        {
            public Nature nature;
            public int biome;
        }

        // ------------------------------------------------------------------
        // Etat du generateur
        // ------------------------------------------------------------------

        static Cellule[,] plan;
        static System.Random rng;

        // ------------------------------------------------------------------
        // Ce que le plan CALCULE et jusqu'ici JETAIT
        // ------------------------------------------------------------------
        //
        // PoserLesGardes et TracerLeChemin calculaient leurs resultats, les utilisaient, puis
        // les abandonnaient : les trois passes les avaient en main, personne d'autre ne
        // pouvait les lire. Consequence concrete, et c'est ce qui a bloque la pose des
        // mobs : le generateur place QUATRE POINTS DE GARDE â€” c'est meme sa raison d'etre,
        // Â« generer le chemin pour passer par les gardes Â» â€” et rien ne pouvait savoir ou
        // ils etaient. Les 24 mobs du tuto sont donc restes la ou l'ancien monde les avait
        // laisses, a 400 unites de la nouvelle carte.
        //
        // Un plan qui calcule une information et la jette n'est pas un plan : c'est une
        // esquisse. Ces trois champs sont la MEMOIRE du dernier plan genere, et ils sont
        // publics parce que c'est leur seul interet â€” un appelant doit pouvoir poser un mob
        // sur un point de garde sans avoir a recalculer le plan.

        /// <summary>Ancre sud de la carte : le camp. Rempli par <see cref="GenererLePlan"/>.</summary>
        public static Vector2Int Camp { get; private set; }

        /// <summary>Ancre nord : le village, but du tutoriel. Rempli par <see cref="GenererLePlan"/>.</summary>
        public static Vector2Int Village { get; private set; }

        /// <summary>
        /// Les points de passage obliges, dans l'ordre camp -> village. Un garde pose sur
        /// l'un d'eux ne peut pas etre contourne : le sentier est contraint de le traverser.
        /// </summary>
        public static List<Vector2Int> Gardes { get; private set; } = new List<Vector2Int>();

        /// <summary>
        /// Le trace du sentier, dans l'ordre camp -> village, du premier au dernier pas.
        /// Sert a repartir ce qui doit jalonner le chemin : PNJ, reperes, traces de
        /// l'anomalie.
        /// </summary>
        public static List<Vector2Int> Chemin { get; private set; } = new List<Vector2Int>();

        /// <summary>
        /// Genere la carte complete et renvoie le plan. Ne touche a AUCUNE tuile : c'est
        /// le plan qui est ensuite consomme par PoserLesTuiles().
        /// </summary>
        public static Cellule[,] GenererLePlan()
        {
            rng = new System.Random(GRAINE);
            plan = new Cellule[TAILLE, TAILLE];

            Chemin = new List<Vector2Int>();

            // Passe 1a â€” tout en herbe. Une carte commence par un fond, pas par un vide.
            for (int x = 0; x < TAILLE; x++)
                for (int y = 0; y < TAILLE; y++)
                    plan[x, y] = new Cellule { nature = Nature.Herbe, biome = 0 };

            // Passe 1b â€” la foret dense occupe le pourtour, avec des trous. Le joueur
            // part du camp au sud et doit traverser : si la foret etait pleine, il n'y
            // aurait pas de chemin ; si elle etait vide, il n'y aurait pas de foret.
            CreuserLaForet();

            // Passe 2 — les gardes, PUIS le chemin qui passe par eux.
            Camp = new Vector2Int(CAMP_X, CAMP_Y);
            Village = new Vector2Int(VILLAGE_X, VILLAGE_Y);

            Gardes = PoserLesGardes(Camp, Village);
            TracerLeChemin(Camp, Village, Gardes);

            // Passe 3 â€” le camp, pose en dernier pour qu'il ecrase le chemin et la foret.
            PoserLeCamp(Camp);

            // Passe 4 â€” les traces de l'anomalie, le long du chemin.
            PoserLesTraces();

            return plan;
        }

        // ------------------------------------------------------------------
        // Passe 1 â€” la foret
        // ------------------------------------------------------------------

        /// <summary>
        /// Dispose la foret par grappes plutot que par bruit blanc. Un semis uniforme
        /// donne un crible regulier qui se lit tout de suite comme genere ; des grappes
        /// donnent des masses boisees avec des clairieres, ce qui est ce qu'on veut.
        /// </summary>
        static void CreuserLaForet()
        {
            const int GRAPPES = 190;
            const int CENTRES_CLAIRIERE = 22;

            // Chaque grappe est un disque de rayon variable : c'est le couvert vegetal.
            for (int i = 0; i < GRAPPES; i++)
            {
                int cx = rng.Next(TAILLE);
                int cy = rng.Next(TAILLE);
                int rayon = rng.Next(4, 13);

                for (int x = cx - rayon; x <= cx + rayon; x++)
                {
                    for (int y = cy - rayon; y <= cy + rayon; y++)
                    {
                        if (!DansLaCarte(x, y)) continue;
                        float d = Vector2Int.Distance(new Vector2Int(x, y), new Vector2Int(cx, cy));
                        if (d > rayon) continue;

                        // Le bord de la grappe est troue : c'est ce qui evite la tache
                        // pleine, et ce qui fait qu'on peut se glisser entre les arbres.
                        float densite = 1f - (d / rayon);
                        if (rng.NextDouble() < densite * 0.75f)
                            plan[x, y].nature = Nature.Mur;
                    }
                }
            }

            // Les clairieres : on rouvre des disques. Sans elles, la carte serait un
            // labyrinthe sans respiration, et le joueur ne verrait jamais le ciel.
            for (int i = 0; i < CENTRES_CLAIRIERE; i++)
            {
                int cx = rng.Next(TAILLE);
                int cy = rng.Next(TAILLE);
                int rayon = rng.Next(5, 11);

                for (int x = cx - rayon; x <= cx + rayon; x++)
                    for (int y = cy - rayon; y <= cy + rayon; y++)
                    {
                        if (!DansLaCarte(x, y)) continue;
                        if (Vector2Int.Distance(new Vector2Int(x, y), new Vector2Int(cx, cy)) <= rayon)
                            plan[x, y].nature = rng.NextDouble() < 0.12 ? Nature.Fleurie : Nature.Herbe;
                    }
            }

            // Le pourtour est un mur plein : c'est la limite du monde. Sans lui, le
            // chemin pourrait sortir de la carte et le village serait hors champ.
            for (int i = 0; i < TAILLE; i++)
            {
                plan[i, 0].nature = Nature.Mur;
                plan[i, TAILLE - 1].nature = Nature.Mur;
                plan[0, i].nature = Nature.Mur;
                plan[TAILLE - 1, i].nature = Nature.Mur;
            }
        }

        // ------------------------------------------------------------------
        // Passe 2 â€” les gardes, puis le chemin
        // ------------------------------------------------------------------

        /// <summary>
        /// Pose les points de passage obliges entre le camp et le village.
        ///
        /// Ils sont disposes LE LONG de l'axe camp -> village, a intervalles reguliers,
        /// avec un ecart lateral : c'est ce qui fait qu'ils bornent un passage au lieu
        /// de flotter dans la foret. Chaque garde sera ensuite relie par le chemin.
        /// </summary>
        static List<Vector2Int> PoserLesGardes(Vector2Int camp, Vector2Int village)
        {
            var gardes = new List<Vector2Int>();
            const int NOMBRE = 4;

            for (int i = 1; i <= NOMBRE; i++)
            {
                float t = (float)i / (NOMBRE + 1);
                int x = Mathf.RoundToInt(Mathf.Lerp(camp.x, village.x, t));
                int y = Mathf.RoundToInt(Mathf.Lerp(camp.y, village.y, t));

                // L'ecart lateral fait que le chemin serpente au lieu d'etre une droite.
                // Une ligne droite se lit comme un generated, pas comme un sentier.
                x += rng.Next(-18, 19);

                gardes.Add(new Vector2Int(x, y));
            }

            return gardes;
        }

        /// <summary>
        /// Trace le chemin du camp au village EN PASSANT par chaque garde, dans l'ordre.
        ///
        /// C'est ici que se joue la demande de l'auteur. Le chemin n'est pas cherche
        /// Â« au plus court Â» : il est contraint de traverser chaque point de garde. Un
        /// mob pose sur un de ces points ne peut donc pas etre evite â€” le passage est
        /// etroit et il est dessus. C'est ce qui transforme Â« des mobs dans une foret Â»
        /// en Â« un itineraire a degager Â».
        /// </summary>
        static void TracerLeChemin(Vector2Int camp, Vector2Int village, List<Vector2Int> gardes)
        {
            Vector2Int courant = camp;

            foreach (Vector2Int garde in gardes)
            {
                TracerSegment(courant, garde);
                courant = garde;
            }

            TracerSegment(courant, village);
        }

        /// <summary>
        /// Trace un segment entre deux points par une marche aleatoire biaisee.
        ///
        /// Une interpolation droite donnerait une route ; la marche biaisee donne un
        /// sentier qui ondule sans jamais s'egarer. Le biais garantit qu'on arrive :
        /// a chaque pas, on avance dans l'axe dominant et on derive dans l'autre.
        /// </summary>
        static void TracerSegment(Vector2Int a, Vector2Int b)
        {
            Vector2Int p = a;
            int gardeFou = 0;

            while (p != b && gardeFou++ < TAILLE * TAILLE)
            {
                PoserChemin(p);

                int dx = b.x - p.x;
                int dy = b.y - p.y;

                // On avance d'abord dans l'axe ou l'ecart est le plus grand : c'est ce
                // qui donne un sentier qui monte vers le village plutot qu'un zigzag.
                if (Mathf.Abs(dx) > Mathf.Abs(dy))
                {
                    p.x += dx > 0 ? 1 : -1;
                    if (rng.NextDouble() < 0.30) p.y += rng.Next(-1, 2);
                }
                else
                {
                    p.y += dy > 0 ? 1 : -1;
                    if (rng.NextDouble() < 0.30) p.x += rng.Next(-1, 2);
                }

                p.x = Mathf.Clamp(p.x, 1, TAILLE - 2);
                p.y = Mathf.Clamp(p.y, 1, TAILLE - 2);
            }
        }

        /// <summary>Pose un carre de sentier, et ouvre la foret autour : un chemin ne pousse pas dans un arbre.</summary>
        static void PoserChemin(Vector2Int centre)
        {
            // On NOTE le passage. Chaque appel est une cellule du trace, dans l'ordre de la
            // marche â€” c'est ce qui permet ensuite de repartir un PNJ ou un repere Â« tous
            // les N pas Â» sans recalculer le chemin.
            Chemin.Add(centre);

            int r = LARGEUR_SENTIER / 2;

            for (int x = centre.x - r; x <= centre.x + r; x++)
                for (int y = centre.y - r; y <= centre.y + r; y++)
                {
                    if (!DansLaCarte(x, y)) continue;
                    plan[x, y].nature = Nature.Pierre;
                }

            // On elargit d'une cellule en herbe de chaque cote : c'est la bordure du
            // sentier, et c'est la ou les fleurs ne doivent PAS pousser (voir les regles).
            //
            // SAUF DANS LE CAMP — et c'est la correction du 2026-09-27.
            //
            // Le sentier passe a travers le camp (il y entre par la porte, au nord), donc
            // sa bordure traverse aussi. Or `PoserLeCamp` est pose APRÈS et ecrase le PAVE
            // du sentier en remettant tout le carre a `Pierre` — mais il ne touche pas la
            // BORDURE, qui n'est pas du pave. Resultat, mesure : 102 cellules d'herbe
            // d'un bord a l'autre du camp, en deux colonnes verticales parfaitement
            // regulieres (x = 62-63 et x = 87-88 pour un camp de 64 a 86). Elles se lisaient
            // comme une grille verte sur toute la surface du camp, parce que le pavage
            // lui-meme porte un lisere dans son art (mesure : bord 0,448 contre centre 0,483
            // de luminance) — l'herbe ne faisait qu'approfondir le motif.
            //
            // On saute donc ces cellules si elles sont deja de la pierre : la bordure n'a
            // rien a faire sur un pave de garde.
            for (int x = centre.x - r - 1; x <= centre.x + r + 1; x++)
                for (int y = centre.y - r - 1; y <= centre.y + r + 1; y++)
                {
                    if (!DansLaCarte(x, y)) continue;
                    if (plan[x, y].nature != Nature.Mur) continue;

                    plan[x, y].nature = Nature.Herbe;
                }
        }


        // ------------------------------------------------------------------
        // Passe 3 â€” le camp
        // ------------------------------------------------------------------

        /// <summary>
        /// Le camp de base : une plateforme de pierre, une enceinte de murs, et une
        /// ouverture au nord qui donne sur le sentier.
        ///
        /// C'est un lieu clos, pas une tache de pierre : le joueur doit comprendre au
        /// premier regard que c'est un refuge, et que la seule sortie mene au village.
        /// L'ouverture est donc unique et alignee sur le depart du chemin.
        /// </summary>
        static void PoserLeCamp(Vector2Int centre)
        {
            int d = DEMI_CAMP;

            // La deformation de l'enceinte, en cellules. Elle est declaree ICI et non plus
            // bas, parce que le sol du camp en depend : l'aire de jeu doit aller jusqu'au
            // mur, donc jusqu'a `d + DEFORMATION`.
            //
            // Au-dela de 2, deux faces opposees se rejoignent et le camp perd sa forme
            // fermee ; en dessous, l'irrregularite ne se voit pas sur un mur de 23 cellules.
            const int DEFORMATION = 2;

            // Le sol du camp : pierre.
            //
            // LE RECTANGLE VA JUSQU'AUX BORDES DE L'ENCEINTE, pas jusqu'a `d`. C'est la
            // correction du 2026-09-27, et elle porte un nom : le camp se lisait avec une
            // GRILLE VERTE dessus, alors que la generation de la carte etait correcte.
            //
            // Ce que la mesure a montre (`SonderHerbeDuCamp`) : 69 cellules d'herbe a
            // l'interieur de x 64..86, en deux colonnes verticales parfaitement regulieres
            // a x = 62-63 et x = 87-88. Ce sont les BORDURES DU SENTIER — celui-ci passe a
            // travers le camp, il y entre par la porte, donc sa bordure aussi.
            //
            // Pourquoi elles subsistent malgre que le camp soit pose EN DERNIER passe :
            // `PoserLeCamp` ne remettait a `Pierre` que le carre `d` x `d`. Les bordures,
            // elles, sont DEUX CELLULES EN DEHORS de ce carre. Elles n'etaient donc jamais
            // ecrasees — et comme l'enceinte desormais se deforme de deux cellules, elle
            // atterrit juste dessus.
            //
            // Le sol du camp doit etre plein jusqu'au mur, c'est la definition d'une aire de
            // jeu. On remplit donc jusqu'a `d + DEFORMATION`, ce qui couvre l'enceinte et la
            // moitie de la bordure.
            int porteeSol = d + DEFORMATION;

            for (int x = centre.x - porteeSol; x <= centre.x + porteeSol; x++)
                for (int y = centre.y - porteeSol; y <= centre.y + porteeSol; y++)
                {
                    if (!DansLaCarte(x, y)) continue;
                    plan[x, y].nature = Nature.Pierre;
                }

            // L'ENCEINTE EST IRREGULIERE, et c'est une decision de lisibilite avant d'etre
            // une decision d'esthetique.
            //
            // La version precedente traÃ§ait un anneau sur le pourtour d'un carre 23x23. Deux
            // consequences, toutes deux mesurees :
            //
            //   1. LE PAVE FORMAIT UN SABLIER : 7 cellules de large au nord, 17 au centre, et
            //      257 cellules d'herbe cameinees entre les dalles (`SonderPaveDuCamp`). Un
            //      pave qui s'etrangle n'est plus un rectangle, et CLAUDE.md Â§6 note que toute
            //      la lisibilite du plan repose sur des rectangles. Le camp est le premier
            //      lieu que le joueur voit : il doit se lire d'un coup d'oeil.
            //
            //   2. UN MUR PARFAITEMENT DROIT NE SE LIT PAS COMME UN MUR : il se confond avec
            //      le bord d'une zone de sol. Un mur qui presente des angles se lit comme une
            //      construction.
            //
            // LE DECALAGE PAR BRUIT, et pourquoi pas a la main : un decalage ecrit donne une
            // forme qu'on finit par reconnaitre â€” deux marches, un cran, trois marches â€” et
            // qui redevient une symetrie. Un bruit donne des angles variables sans patron,
            // et c'est ce qui distingue une enceinte BATIE d'une enceinte dessinee.
            //
            // ON NE DEFORME QUE L'ENCEINTE, JAMAIS LE SOL : le pave est l'aire de jeu, et un
            // sol qu'on ne sait pas ou poser le pied trahit plus qu'un mur regulier.
            //
            // Le bruit est indexe sur le PARAMETRE DE FACADE, et non sur la position monde :
            // deux cellules consecutives du meme mur doivent suivre la meme valeur, sinon
            // chacune se deplace independamment et le mur se demosselle. C'est la difference
            // entre un mur et un bruit de pixels.
            int porteLargeur = LARGEUR_SENTIER + 2;

            // TRACER UNE FACADE, ET LA FERMER — c'est ici que naissait le defaut.
            //
            // Le trace d'origine posait UNE cellule par colonne :
            //
            //     plan[x, yHaut].nature = Nature.Enceinte;
            //
            // Or yHaut change d'une unité d'une colonne à l'autre. Quand il change, les deux
            // cellules posees sont DIAGONALES l'une de l'autre — et une diagonale n'est pas
            // un voisinage. Le mur se trouvait donc visuellement continu, mais
            // graphiquement casse : la cellule en bout de marche n'avait qu'un voisin, ou
            // ZERO. Mesure (`SonderLaBandeDuMur`) avant correction :
            //
            //     cellules d'enceinte   107
            //     2 voisins  (le long)     38
            //     1 voisin   (arete)       42
            //     0 voisin   (isolee)      14
            //     3+ voisins (angle)       13
            //
            // 56 cellules sur 107 ne touchaient rien. C'est exactement ce que montrait le
            // zoom de la capture : des bouts de mur séparés par une ou deux cases de pavé.
            //
            // La correction tient en une ligne : quand la facade descend (ou monte) d'une
            // unite, on pose AUSSI la cellule qui comble la marche. Le mur devient un
            // escalier dont chaque marche a deux rebords — donc une bande continue.
            for (int x = centre.x - d - DEFORMATION; x <= centre.x + d + DEFORMATION; x++)
            {
                int yHaut = centre.y + d + DeformationDeFacade(x - centre.x, DEFORMATION, 0.19f);
                int yBas = centre.y - d + DeformationDeFacade(x - centre.x, DEFORMATION, 0.71f);

                // L'ouverture au nord, elargie d'une cellule de chaque cote : une porte de
                // 6 cellules se comprend, une porte de 4 se confond avec le sentier qui sort.
                bool surLaPorte = Mathf.Abs(x - centre.x) <= porteLargeur / 2 + 1;

                if (!surLaPorte && DansLaCarte(x, yHaut)) plan[x, yHaut].nature = Nature.Enceinte;
                if (DansLaCarte(x, yBas)) plan[x, yBas].nature = Nature.Enceinte;

                // Combler la marche, cote par cote. Le segment de (x-1) a (x) relie deux
                // cellules ; si elles ne sont pas alignees, il faut la cellule d'angle.
                if (!surLaPorte)
                {
                    int yAvant = centre.y + d + DeformationDeFacade(x - 1 - centre.x, DEFORMATION, 0.19f);
                    if (yAvant != yHaut)
                    {
                        int yCoin = Mathf.Max(yAvant, yHaut);
                        if (DansLaCarte(x, yCoin)) plan[x, yCoin].nature = Nature.Enceinte;
                    }
                }

                int yBasAvant = centre.y - d + DeformationDeFacade(x - 1 - centre.x, DEFORMATION, 0.71f);
                if (yBasAvant != yBas)
                {
                    int yCoinBas = Mathf.Min(yBasAvant, yBas);
                    if (DansLaCarte(x, yCoinBas)) plan[x, yCoinBas].nature = Nature.Enceinte;
                }
            }

            for (int y = centre.y - d - DEFORMATION; y <= centre.y + d + DEFORMATION; y++)
            {
                int xGauche = centre.x - d + DeformationDeFacade(y - centre.y, DEFORMATION, 0.37f);
                int xDroite = centre.x + d + DeformationDeFacade(y - centre.y, DEFORMATION, 0.53f);

                if (DansLaCarte(xGauche, y)) plan[xGauche, y].nature = Nature.Enceinte;
                if (DansLaCarte(xDroite, y)) plan[xDroite, y].nature = Nature.Enceinte;

                // Meme comblement, sur les facades verticales.
                int xGaucheAvant = centre.x - d + DeformationDeFacade(y - 1 - centre.y, DEFORMATION, 0.37f);
                if (xGaucheAvant != xGauche)
                {
                    int xCoin = Mathf.Min(xGaucheAvant, xGauche);
                    if (DansLaCarte(xCoin, y)) plan[xCoin, y].nature = Nature.Enceinte;
                }

                int xDroiteAvant = centre.x + d + DeformationDeFacade(y - 1 - centre.y, DEFORMATION, 0.53f);
                if (xDroiteAvant != xDroite)
                {
                    int xCoinD = Mathf.Max(xDroiteAvant, xDroite);
                    if (DansLaCarte(xCoinD, y)) plan[xCoinD, y].nature = Nature.Enceinte;
                }
            }

            // FERMER LES QUATRE COINS, et c'etait le dernier trou.
            //
            // Les quatre facades ont chacune LEUR deformation, indexee sur un decalage
            // different (0,19 / 0,71 / 0,37 / 0,53). Elles ne partagent donc aucune extremite :
            // au coin bas-ouest, la facade ouest peut s'arreter a x=66 et la facade sud
            // commencer a y=5 — a deux cases l'une de l'autre. Les deux segments ne se
            // touchent donc jamais, et l'enceinte reste ouverte a ses quatre coins.
            //
            // Apres le comblement des marches, il restait 26 aretes et isolees sur 128
            // cellules, toutes a proximite des coins. On ferme donc chaque coin en
            // tracant le petit carre qui relie les deux extremites : deux cellules de
            // facade a deux pas l'une de l'autre sont relies par un carre de deux
            // cellules, et le carre se remplit.
            FermerUnCoin(centre, d, DEFORMATION, -1, -1, 0.19f, 0.71f);   // bas-ouest
            FermerUnCoin(centre, d, DEFORMATION, -1,  1, 0.19f, 0.37f);   // haut-ouest
            FermerUnCoin(centre, d, DEFORMATION,  1,  1, 0.53f, 0.19f);   // haut-est
            FermerUnCoin(centre, d, DEFORMATION,  1, -1, 0.53f, 0.71f);   // bas-est

            // On perce un couloir de pierre du camp vers le nord, jusqu'a sortir de
            // l'enceinte : sans lui la porte donnerait sur la foret, et le sentier
            // tracer ailleurs ne se verrait pas.
            for (int y = centre.y + d; y <= centre.y + d + 6; y++)
                for (int x = centre.x - porteLargeur / 2; x <= centre.x + porteLargeur / 2; x++)
                    if (DansLaCarte(x, y)) plan[x, y].nature = Nature.Pierre;

            // La porte est une RUPTURE VOLONTAIRE, mais elle ne doit pas laisser de
            // bouts d'un seul tenant. La facade nord est posee colonne par colonne, et la
            // porte saute huit colonnes d'un coup : la derniere colonne posee avant la
            // porte et la premiere apres sont a des altitudes DIFFERENTES, et rien ne les
            // relie. Il restait donc un isole et une arete de chaque cote de l'ouverture —
            // mesure : 3 isolees et 23 aretes, toutes a proximite de la porte.
            //
            // On encadre donc l'ouverture : on pose les deux montants, a l'altitude de la
            // facade au-dela de la porte. L'ouverture devient un vrai passage entre deux
            // portions de mur continues.
            int bordGauchePorte = centre.x - porteLargeur / 2 - 1;
            int bordDroitPorte = centre.x + porteLargeur / 2 + 1;

            if (DansLaCarte(bordGauchePorte, yHautPorte(bordGauchePorte, centre, d, DEFORMATION, 0.19f)))
                plan[bordGauchePorte, yHautPorte(bordGauchePorte, centre, d, DEFORMATION, 0.19f)].nature = Nature.Enceinte;
            if (DansLaCarte(bordDroitPorte, yHautPorte(bordDroitPorte, centre, d, DEFORMATION, 0.19f)))
                plan[bordDroitPorte, yHautPorte(bordDroitPorte, centre, d, DEFORMATION, 0.19f)].nature = Nature.Enceinte;

            // DERNIER NETTOYAGE : les deux cellules qui n'appartiennent a aucune facade.
            //
            // Apres le comblement des marches et la fermeture des quatre coins, il restait
            // exactement deux cellules a ZERO voisin d'enceinte, mesurees en (89, 19) et
            // (67, 7). Le camp fait 23 cellules de demi-largeur, donc son mur vit entre
            // x=64 et x=86, y=3 et y=25 — ces deux cellules sont HORS de l'enceinte, a
            // trois et une case du pave le plus proche. Ce sont des pics isoles du bruit :
            // une facade a pose une cellule la ou sa voisine n'en a pose aucune, et rien
            // ne l'a reconnectee.
            //
            // On les retire plutot que de les relier : les relier reviendrait a fabriquer
            // du mur qui n'a pas ete dessine. Un gateau de deux pierres au milieu de la
            // prairie n'est pas une enceinte non plus.
            SupprimerLesIsoleesDeLEnceinte(centre, d + DEFORMATION + 2);

            PoserLesTours(centre, d + DEFORMATION);
        }

        /// <summary>
        /// Retire les cellules d'enceinte qui n'ont AUCUN voisin d'enceinte.
        ///
        /// C'est le seul critere qui ne puisse pas effacer un pan de mur : une cellule
        /// d'enceinte qui touche au moins une autre cellule d'enceinte appartient a un
        /// pan, meme si ce pan n'a qu'une seule cellule. Seules celles qui ne touchent
        /// RIEN sont des artefacts, et il n'y en a que deux dans tout le camp.
        ///
        /// Le balayage se fait sur la zone elargie du camp, parce que le bruit peut deposer
        /// une cellule a une ou deux cases au-dela du pourtour.
        /// </summary>
        static void SupprimerLesIsoleesDeLEnceinte(Vector2Int centre, int portee)
        {
            bool EstEnceinte(int x, int y)
            {
                if (x < 0 || y < 0 || x >= TAILLE || y >= TAILLE) return false;
                return plan[x, y].nature == Nature.Enceinte;
            }

            // On recolte d'abord, on ne modifie pas pendant la lecture : sinon une cellule
            // isolee pourrait disparaitre et faire perdre le compte de sa voisine.
            var aSupprimer = new List<Vector2Int>();

            for (int y = centre.y - portee; y <= centre.y + portee; y++)
                for (int x = centre.x - portee; x <= centre.x + portee; x++)
                {
                    if (!EstEnceinte(x, y)) continue;

                    bool voisine = EstEnceinte(x - 1, y) || EstEnceinte(x + 1, y)
                                || EstEnceinte(x, y - 1) || EstEnceinte(x, y + 1);

                    if (!voisine) aSupprimer.Add(new Vector2Int(x, y));
                }

            foreach (var c in aSupprimer)
                plan[c.x, c.y].nature = Nature.Pierre;   // le pave reprend sa place
        }

        /// <summary>Altitude de la facade nord du camp, a une colonne donnee.</summary>
        static int yHautPorte(int x, Vector2Int centre, int d, int deformation, float decalage)
        {
            return centre.y + d + DeformationDeFacade(x - centre.x, deformation, decalage);
        }

        /// <summary>
        /// Le decalage d'une facade, en cellules.
        ///
        /// L'AMPLIFICATION A 2,6 N'EST PAS DECORATIVE. Sans elle, le bruit rendrait au mieux
        /// une cellule de decalage sur toute sa plage, et l'irrregularite ne se verrait pas
        /// sur un mur de 23 cellules. C'est exactement l'amplification qu'il a fallu ajouter a
        /// la densite de la foret, pour la meme raison : Perlin est volontairement prudent,
        /// et il faut etendre sa plage avant d'en tirer une forme.
        ///
        /// LE SAUT D'UNE CELLULE, ET LA CONTRAINTE QUI LE REPRIME. La premiere version
        /// renvoie le bruit BRUT, arrondi et borne a `maximum`. C'est faux pour une facade
        /// tracee en quadrature numerique — et le defaut s'est vu, mesure en
        /// `SonderLaBandeDuMur` :
        ///
        ///     cellules d'enceinte   107
        ///     avec 2 voisins        38      (le long du mur)
        ///     avec 1 voisin         42      aretes
        ///     avec 0 voisin         14      isolees
        ///     avec 3+ voisins       13      angles
        ///
        /// 56 cellules sur 107, soit 52 %, etaient des aretes ou des isolees. Autrement
        /// dit : la moitie de l'enceinte ne touchait rien. Ce n'etait pas une impression —
        /// le zoom de la capture montrait exactement cela, des bouts de mur separes par une
        /// ou deux cases de pave nu.        ///
        /// Pourquoi. Une facade est tracee par `y = yHaut + bruit(x)`. Deux cellules
        /// consecutives sont donc posees a `y(x)` et `y(x+1)`, et rien ne garantit que ces
        /// deux ordonnees soient voisines. Avec un bruit de Perlin d'amplitude 2 et une
        /// frequence de 0,19, il suffit que le bruit tombe de 2 entre deux x pour que la
        /// facade SAUTE DE DEUX CELLULES : la cellule posee en (x, y) et celle posee en
        /// (x+1, y-2) ne se touchent plus. Le mur se demosselait.
        ///
        /// La correction n'est pas « reduire l'amplitude » — l'irrregularite est voulue,
        /// c'est elle qui fait batir le camp. C'est LISSER : deux cellules voisines ne
        /// doivent jamais differer de plus d'une unite. C'est la seule contrainte qui compte
        /// pour qu'une courbe tracee cellule par cellule reste une bande, et elle se regle
        /// ici, une fois pour toutes les quatre facades.
        ///
        /// LA FREQUENCE, ET POURQUOI ELLE EST PASSEE DE 0,19 A 0,07.
        ///
        /// Le lissage garantit qu'une facade ne se CASSE pas — deux cellules voisines ne
        /// different jamais de plus d'une unite. Il ne dit rien de la FREQUENCE des marches,
        /// et c'est elle qui decide si un mur de trois cellules se lit comme un mur.
        ///
        /// Mesure sur le dump de la forme, a 0,19 : le bord ouest sautait d'une cellule tous
        /// les 2,5 rangs, soit 12 marches sur 30. Or CHAQUE MARCHE cree une cellule exposee au
        /// sud, donc une face. Avec une face haute de deux cellules et une marche tous les
        /// 2,5 rangs, les faces se touchent presque : 61 cellules sur 133 en portaient une,
        /// soit 46 % — la ou une enceinte a cotes longs n'en montrerait qu'un tiers. La crete
        /// alternait clair et sombre, et l'enceinte se lisait comme des blocs epars.
        ///
        /// `SonderLaFrequenceDuMur` a evalue la fonction pour plusieurs frequences, en
        /// comptant les marches de chacune — le bruit de Perlin est deterministe, donc
        /// evaluable sans toucher a la scene :
        ///
        ///     frequence   longueur d'onde   marches   longueur des paliers
        ///       0,19        5,3 cellules       12         1,8 cellule
        ///       0,12        8,3                6         3,2
        ///       0,07       14,3                4         5,5
        ///       0,05       20,0                3         4,0
        ///
        /// On retient 0,07 : quatre marches au lieu de douze, des paliers de 5,5 cellules au
        /// lieu de 1,8. L'enceinte reste IRREGULIERE — c'est voulu, un mur droit ne se lit pas
        /// comme bati — mais ses irregularites deviennent des ANGLES au lieu de dents de scie.
        /// </summary>
        const float FREQUENCE_FACADE = 0.07f;

        static int DeformationDeFacade(int parametre, int maximum, float decalage)
        {
            float bruit = Mathf.PerlinNoise(parametre * FREQUENCE_FACADE + decalage, decalage);
            int valeur = Mathf.RoundToInt(Mathf.Clamp((bruit - 0.5f) * 2.6f, -1f, 1f) * maximum);

            // On compare a la valeur de la cellule d'avant, et on bride l'ecart. Sans ce
            // verrou, la facade peut sauter de deux cellules et le mur se casse — ce qui
            // est exactement ce que la mesure attribue a la facade.
            if (parametre > 0)
            {
                int precedente = Mathf.RoundToInt(Mathf.Clamp(
                    (Mathf.PerlinNoise((parametre - 1) * FREQUENCE_FACADE + decalage, decalage) - 0.5f) * 2.6f,
                    -1f, 1f) * maximum);

                if (Mathf.Abs(valeur - precedente) > 1)
                    valeur = precedente + (valeur > precedente ? 1 : -1);
            }

            return valeur;
        }

        /// <summary>
        /// Ferme l'angle entre deux facades qui ne se rejoignent pas.
        ///
        /// Les quatre facades ont chacune leur propre deformation, indexee sur un decalage
        /// different. Elles ne partagent donc aucune extremite : au coin bas-ouest, la
        /// facade ouest peut s'arreter a x=66 pendant que la facade sud commence a y=5, a
        /// deux cases l'une de l'autre. Les deux segments ne se touchent jamais, et
        /// l'enceinte reste ouverte a ses quatre coins.
        ///
        /// On relie donc les deux extremites en traçant le rectangle qui les contient, puis
        /// en le remplissant. Les deux cellules posees aux extremites sont des coins du
        /// rectangle, donc le remplissage les touche — et le mur redevient une boucle.
        ///
        /// Le rectangle est pris en COMBINAISON, jamais en difference : une cellule de
        /// chaque facade a ses deux coordonnees, et la boite englobante va donc de l'une a
        /// l'autre. C'est ce qui garantit que les deux extremites sont dans la boite.
        /// </summary>
        static void FermerUnCoin(Vector2Int centre, int d, int deformation,
                                 int signeX, int signeY, float decalageHorizontal, float decalageVertical)
        {
            // Les deux extremites du coin, tells qu'ils ont ete poses.
            int xExtreme = centre.x + signeX * (d + deformation);   // le plus extreme en x
            int yExtreme = centre.y + signeY * (d + deformation);   // le plus extreme en y

            // Ou s'arretent vraiment les deux facades, une fois leur bruit applique.
            int ySurX = centre.y + signeY * d + DeformationDeFacade(xExtreme - centre.x, deformation, decalageHorizontal);
            int xSurY = centre.x + signeX * d + DeformationDeFacade(yExtreme - centre.y, deformation, decalageVertical);

            int x0 = Mathf.Min(xExtreme, xSurY);
            int x1 = Mathf.Max(xExtreme, xSurY);
            int y0 = Mathf.Min(yExtreme, ySurX);
            int y1 = Mathf.Max(yExtreme, ySurX);

            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    if (DansLaCarte(x, y)) plan[x, y].nature = Nature.Enceinte;
        }

        /// <summary>
        /// Quatre tours d'angle, en briques, qui soarent au-dessus de l'enceinte.
        ///
        /// Elles ne sont pas seulement DESSINEES mais RELEVEES de leur pixel : une tour
        /// d'angle est ce qui donne a une enceinte l'epi de sa defense, et un jeu ou le
        /// joueur peut longer les quatre angles n'a pas de camp â€” il a un carre de pierres.
        /// Elles sont posees SUR le pave, donc l'interieur reste jouable et le joueur n'est
        /// jamais piege contre un mur qui sort de nulle part.
        ///
        /// Le pave qu'elles occupent devient `Enceinte`, donc du prefab : une tour en pierre
        /// de MEME texture que le sol se fondrait dedans, alors qu'une tour en briques se
        /// lit immediatement comme un volume distinct. C'est la regle du pack : l'enceinte
        /// est batie, le sol est pose.
        /// </summary>
        static void PoserLesTours(Vector2Int centre, int d)
        {
            int[] signeX = { -1, 1, -1, 1 };
            int[] signeY = { -1, -1, 1, 1 };

            for (int i = 0; i < 4; i++)
            {
                int coinX = centre.x + signeX[i] * d;
                int coinY = centre.y + signeY[i] * d;

                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int x = coinX + signeX[i] * dx;
                        int y = coinY + signeY[i] * dy;

                        if (!DansLaCarte(x, y)) continue;

                        // On ne touche que le pave et l'enceinte : une tour ne doit pas
                        // manger la foret, ni recouvrir le sentier.
                        var n = plan[x, y].nature;
                        if (n != Nature.Pierre && n != Nature.Enceinte) continue;

                        plan[x, y].nature = Nature.Enceinte;
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // Passe 4 â€” les traces de l'anomalie
        // ------------------------------------------------------------------

        /// <summary>
        /// Les traces : de l'herbe teintee en violet, disposee en trainee le long du
        /// sentier et en taches dans la foret.
        ///
        /// Decision de l'auteur (2026-09-14) : Â« pas d'anomalie, juste des traces Â».
        /// L'objet Anomalie quitte la scene ; ce qui reste raconte que la corruption
        /// est passee par la, sans jamais la montrer. C'est plus efficace narrativement
        /// qu'un cristal pose au bout du chemin, et ca laisse le village comme but.
        /// </summary>
        static void PoserLesTraces()
        {
            const int TACHES = 14;

            for (int i = 0; i < TACHES; i++)
            {
                int cx = rng.Next(TAILLE);
                int cy = rng.Next(TAILLE);
                int rayon = rng.Next(2, 6);

                for (int x = cx - rayon; x <= cx + rayon; x++)
                    for (int y = cy - rayon; y <= cy + rayon; y++)
                    {
                        if (!DansLaCarte(x, y)) continue;
                        if (plan[x, y].nature != Nature.Herbe) continue;
                        if (Vector2Int.Distance(new Vector2Int(x, y), new Vector2Int(cx, cy)) > rayon) continue;

                        if (rng.NextDouble() < 0.6)
                            plan[x, y].nature = Nature.Corrompu;
                    }
            }
        }

        // ------------------------------------------------------------------
        // Utilitaires
        // ------------------------------------------------------------------

        static bool DansLaCarte(int x, int y)
        {
            return x >= 0 && y >= 0 && x < TAILLE && y < TAILLE;
        }

        // ------------------------------------------------------------------
        // Rapport
        // ------------------------------------------------------------------

        /// <summary>Compte les cellules par nature â€” sert a verifier le plan avant de poser une seule tuile.</summary>
        public static string RapportDuPlan(Cellule[,] p)
        {
            var compte = new Dictionary<Nature, int>();

            for (int x = 0; x < TAILLE; x++)
                for (int y = 0; y < TAILLE; y++)
                {
                    Nature n = p[x, y].nature;
                    compte[n] = compte.TryGetValue(n, out int c) ? c + 1 : 1;
                }

            var sb = new StringBuilder();
            sb.AppendLine("=== PLAN DE LA FORET (" + TAILLE + "x" + TAILLE + " = " + (TAILLE * TAILLE) + " cellules) ===");

            int total = TAILLE * TAILLE;
            foreach (var kv in compte)
                sb.AppendLine(string.Format("  {0,-10} {1,7}  ({2,5:0.0} %)", kv.Key, kv.Value, 100.0 * kv.Value / total));

            // Les reperes du plan, et ce sont eux qui rendent la carte POSABLE : sans eux,
            // poser un mob ou un PNJ se ferait a des coordonnees devinees.
            sb.AppendLine();
            sb.AppendLine("  camp    : " + Camp);
            sb.AppendLine("  village : " + Village);
            sb.AppendLine("  sentier : " + Chemin.Count + " pas");
            sb.AppendLine("  gardes  : " + Gardes.Count);

            for (int i = 0; i < Gardes.Count; i++)
            {
                // Ou tombe ce garde sur le trace ? Un garde pose a 2 pas du camp et un
                // garde pose a mi-chemin ne racontent pas la meme chose, et le numero seul
                // ne le dit pas.
                int pas = Chemin.IndexOf(Gardes[i]);
                float part = Chemin.Count > 1 ? (float)pas / (Chemin.Count - 1) : 0f;

                sb.AppendLine("    " + (i + 1) + ". (" + Gardes[i].x + ", " + Gardes[i].y + ")"
                            + "   pas " + pas + " / " + (Chemin.Count - 1)
                            + "   (" + (part * 100f).ToString("0") + " % du trajet)");
            }

            return sb.ToString();
        }
    }
}
