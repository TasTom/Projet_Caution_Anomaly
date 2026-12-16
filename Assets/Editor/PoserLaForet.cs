using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// La passe qui ECRIT : elle prend le plan de GenerateurForet, demande a PoseDesBords
    /// quelle tuile va sur chaque cellule, et pose le tout dans la scene active.
    ///
    /// C'est le troisieme et dernier fichier du generateur, et c'est celui qui separe
    /// vraiment les trois metiers :
    ///
    ///   GenerateurForet  decide CE QU'EST une cellule      (le plan)
    ///   PoseDesBords     decide QUELLE TUILE la represente (les bords)
    ///   PoserLaForet     ECRIT dans la scene                (ce fichier)
    ///
    /// Historique de la decision — a lire avant de modifier.
    ///
    /// L'ancien pipeline Python ecrivait Tools/level_tiles.txt, relu par LevelBuilder.
    /// Ce chemin est abandonne (CLAUDE.md §5). La difference n'est pas la source des
    /// donnees, c'est le MOMENT du choix de la tuile : le Python choisissait un indice
    /// avant de savoir ce qu'il y avait autour, donc il ne pouvait pas distinguer une
    /// tuile de remplissage d'une tuile de bord. Ici le plan est entierement fige AVANT
    /// qu'une seule tuile soit choisie — c'est ce qui rend les bords possibles.
    ///
    /// Deux points d'entree, volontairement :
    ///   - PoserTout()        : appelable par le CLI.
    ///   - le MenuItem        : cliquable dans Unity, pour le cas ou le CLI est refuse.
    /// Les deux appellent exactement le meme code. Le second n'est pas un repli degrade,
    /// c'est le meme travail par une autre porte.
    /// </summary>
    public static class PoserLaForet
    {
        /// <summary>Nom de la Tilemap du sol, sous la racine du monde.</summary>
        const string NOM_TILEMAP_SOL = "Tilemap";

        /// <summary>
        /// Racine des prefabs du pack. Attention : les prefabs sont dans des SOUS-DOSSIERS
        /// (Plant/, Props/, Player/) et pas a plat — un chemin construit par concatenation
        /// ne les trouve pas. La premiere version de ce fichier concatenait
        /// DOSSIER_PROPS + nom + ".prefab" et renvoyait 0 prefab sur 29, sans erreur :
        /// LoadAssetAtPath rend simplement null quand le chemin n'existe pas. D'ou
        /// ChargerPrefabs, qui cherche par NOM sous cette racine.
        /// </summary>
        const string RACINE_PROPS = "Assets/Assets Market/Pixel Art Top Down - Basic/Prefab";

        /// <summary>
        /// Nom du parent qui recevra les arbres. Un seul objet, cree au besoin, pour que
        /// la hierarchie reste lisible : 1 500 arbres a la racine d'une scene qui en compte
        /// deja 7 763 la rendraient illisible au premier coup d'oeil.
        /// </summary>
        const string NOM_RACINE_ARBRES = "Foret_Arbres";

        /// <summary>Nom du parent qui recevra le camp. Meme raison que pour les arbres.</summary>
        const string NOM_RACINE_CAMP = "Camp_Enceinte";

        // IL N'Y A PLUS DE DENSITE FIXE, et l'ancienne constante a ete SUPPRIMEE plutot que
        // laissee inutilisee.
        //
        // Elle valait 2 : une cellule sur deux, partout, avec le meme reglage pour toute la
        // carte. Le champ existait donc, se reglait — et ne gouvernait plus rien, puisque la
        // densite est desormais donnee par `DensiteLocale`, qui varie dans l'espace.
        //
        // C'est exactement le motif que ce projet a deja paye deux fois (`hitCooldown`,
        // `dodgeDistance` : des reglages affiches qui ne reglaient rien, supprimes plutot que
        // branches). Un reglage qui ne fait rien vaut moins que rien : il laisse croire qu'on
        // peut agir dessus.

        /// <summary>
        /// Densite des buissons de lisiere : une cellule sur N.
        /// </summary>
        const int DENSITE_BUISSONS = 3;

        // ------------------------------------------------------------------
        // Variation : grappes, clairieres
        // ------------------------------------------------------------------

        /// <summary>
        /// Echelle du bruit de densite, en cellules. 1/0,08 = 12 cellules par grappe.
        ///
        /// Un mot sur le choix : une grappe doit etre PLUS GRANDE QUE LE JOUEUR et plus
        /// petite que l'ecran. Le joueur fait 1,5 cellule ; l'ecran en montre 30 sur 17.
        /// A 12 cellules, une grappe occupe le tiers de la largeur visible — assez pour se
        /// lire comme un massif, pas assez pour devenir un aplat. Plus fin, on ne verrait
        /// qu'un semis irregulier ; plus large, une foret qui change de densite une fois
        /// par ecran.
        /// </summary>
        const float ECHELLE_GRAPPES = 0.08f;

        /// <summary>Amplification du bruit. Voir DensiteLocale : sans elle, rien ne varie.</summary>
        const float AMPLITUDE_GRAPPES = 2.4f;

        /// <summary>Nombre de clairieres visees. Le balayage en trouve moins si la place manque.</summary>
        const int CLAIRIERES = 16;

        /// <summary>Rayon d'une clairiere, en cellules. Tire dans cet intervalle.</summary>
        const int RAYON_CLAIRIERE_MIN = 3;
        const int RAYON_CLAIRIERE_MAX = 6;

        /// <summary>
        /// Les seuls prefabs de la foret. Le pack n'en livre que trois silhouettes
        /// d'arbre — d'ou les transformations appliquees a chaque instance (voir
        /// TransformationsArbre), sans quoi des milliers d'arbres identiques se lisent
        /// comme un motif, pas comme une foret.
        /// </summary>
        static readonly string[] ARBRES = { "PF Props Tree T1", "PF Props Tree T2", "PF Props Tree T3" };

        /// <summary>
        /// Les buissons. Ils ne se posent plus DANS la foret mais en LISIERE (voir
        /// EstLisiere) : depuis le 2026-09-25 ils sont decoratifs et ne bloquent pas la
        /// circulation, donc les poser sur une cellule que le plan declare Mur creuserait
        /// un trou dans le masque de collision.
        /// </summary>
        static readonly string[] BUISSONS = { "PF Props Bush T1", "PF Props Bush T2", "PF Props Bush T3",
                                              "PF Props Bush T4", "PF Props Bush T5", "PF Props Bush T6" };

        // ------------------------------------------------------------------
        // Point d'entree CLI
        // ------------------------------------------------------------------

        /// <summary>
        /// Genere le plan, choisit les tuiles, ecrit dans la scene. Renvoie un rapport
        /// lisible — c'est ce que le CLI affiche, et c'est ce qui sert a verifier.
        /// </summary>
        public static string PoserTout()
        {
            var chrono = Stopwatch.StartNew();
            var sb = new StringBuilder();

            // 1) Le plan. C'est ici que le WFC a fait son travail : apres cet appel,
            //    plus rien n'est aleatoire sauf le choix des variantes de remplissage.
            GenerateurForet.Cellule[,] plan = GenerateurForet.GenererLePlan();
            sb.AppendLine(GenerateurForet.RapportDuPlan(plan));

            // 2) Les tables de tuiles. On verifie AVANT de toucher a la scene : poser
            //    une carte avec des tables vides la remplirait de trous, et il faudrait
            //    tout reprendre. Un compte faux se verifie, il ne s'explique pas.
            sb.AppendLine(PoseDesBords.RapportDesTables());
            if (!TablesUtilisables(sb)) return sb.ToString();

            // 3) La tilemap cible.
            Tilemap sol = TrouverTilemap(NOM_TILEMAP_SOL);
            if (sol == null) { sb.AppendLine("ECHEC : Tilemap du sol introuvable."); return sb.ToString(); }

            int taille = GenerateurForet.TAILLE;

            // 4) Le choix des tuiles, cellule par cellule. La graine est fixe pour que
            //    deux executions posent exactement la meme carte : sans cela, chaque
            //    appel donnerait une variante differente et la comparaison serait impossible.
            var rng = new System.Random(GenerateurForet.GRAINE);
            var solBloc = new TileBase[taille * taille];

            int posables = 0;
            int sansTuile = 0;

            for (int x = 0; x < taille; x++)
                for (int y = 0; y < taille; y++)
                {
                    GenerateurForet.Nature nature = plan[x, y].nature;
                    if (nature == GenerateurForet.Nature.Vide) continue;

                    // Le sol : toute cellule recoit sa tuile, mur compris. Le sol sous
                    // les arbres existe — c'est ce qu'on voit dans les trouees, et c'est
                    // aussi ce qui evite un trou noir sous chaque arbre.
                    TileBase t = PoseDesBords.ChoisirTuile(x, y, plan, rng);
                    if (t == null) { sansTuile++; continue; }
                    solBloc[x + y * taille] = t;
                    posables++;
                }

            sb.AppendLine("cellules posees : " + posables);
            sb.AppendLine("cellules sans tuile : " + sansTuile + "   (doit valoir 0 hors carte)");

            // 5) L'ecriture. Un seul appel pour tout le sol : SetTilesBlock est fait pour
            //    ca, et 22 500 SetTile individuels declencheraient autant de rafraichissements.
            sol.ClearAllTiles();
            sol.SetTilesBlock(new BoundsInt(0, 0, 0, taille, taille, 1), solBloc);

            sb.AppendLine("tuiles de sol utilisees : " + sol.GetUsedTilesCount());

            // 6) Les arbres. Ce sont des PREFABS, pas des tuiles — decision de l'auteur.
            //    Un TileBase[] ne peut pas les porter : SetTilesBlock n'ecrit que des
            //    tuiles, et un prefab est un GameObject avec son propre collider. D'ou
            //    une passe separee, apres le sol, avec sa propre graine.
            sb.AppendLine(PoserLesArbres(plan, new System.Random(GenerateurForet.GRAINE + 1)));

            sb.AppendLine(PoserLaCollision(plan));

            // 7) Le camp. Meme mecanique que les arbres — des prefabs — mais un autre jeu
            //    de pieces et une autre discipline : ici rien n'est tire au hasard sur la
            //    forme. Une enceinte doit se lire comme BATIE, donc les piliers vont aux
            //    angles et aux extremites, les briques remplissent entre. Une enceinte
            //    aleatoire ne se lit pas comme une construction.
            sb.AppendLine(PoserLeCamp(plan, new System.Random(GenerateurForet.GRAINE + 2)));

            // 8) LE DECOR NATUREL, apres les arbres et avant le camp.
            //
            // L'ordre compte : il se seme sur l'HERBE, donc apres que le plan a ete fige et
            // que les clairieres ont ete calculees — `DernieresClairieres` est rempli par
            // `CalculerLesClairieres`, appele plus haut. Le semer avant reviendrait a
            // proteger des clairieres qui n'existent pas encore.
            sb.AppendLine(SemerLeDecorNaturel.Semer());

            // 9) LES DEUX CALQUES QUI DEPENDENT DU PLAN, et pourquoi ils sont appeles ICI.
            //
            // `Camp_Mur` et `Camp_Ombre` sont des Tilemaps separes de la grille. Rien dans
            // leur code ne sait qu'ils doivent etre refaits quand le plan change — sauf
            // cette ligne. Sans elle, regenerer la foret laisse en place les murs et les
            // ombres de la generation precedente : une enceinte qui ne correspond plus au
            // plan, invisible, et qui se decale d'une regeneration a l'autre.
            //
            // C'est une dependance d'ORDRE, pas une dependance de code : chaque poseur est
            // autonome, mais ils doivent tourner APRES le plan. Les appeler depuis ici la
            // rend impossible a oublier, la ou un enchainement manuel de menus l'etait.
            sb.AppendLine(PoserLeMurDuCamp.Poser());
            sb.AppendLine(PoserLOmbreDuCamp.Poser());

            // 10) LES PROPS DU CAMP, qui dependent eux aussi du plan.
            sb.AppendLine(PoserLesPropsDuCamp.Poser());

            sb.AppendLine("duree : " + chrono.ElapsedMilliseconds + " ms");

            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // Les arbres — prefabs, pas tuiles
        // ------------------------------------------------------------------

        /// <summary>
        /// Densite locale de la foret, de 0 (trouee) a 1 (massif plein).
        ///
        /// POURQUOI UN BRUIT ET NON UN MODULO, et c'est le fond du probleme de la foret.
        ///
        /// Le semis precedent decidait par `Hachage(x, y) % 2` : chaque cellule avait la
        /// MEME probabilite, independamment de ses voisines. C'est un semis uniforme, et
        /// l'oeil le reconnait immediatement — un tapis regulierement troue se lit comme un
        /// motif, pas comme une foret. Une vraie foret a des massifs et des trouees ; sa
        /// densite VARIE dans l'espace.
        ///
        /// `Mathf.PerlinNoise` donne exactement ca : une valeur continue, ou deux cellules
        /// voisines se ressemblent. On l'utilise donc comme PROBABILITE, pas comme seuil.
        ///
        /// DEUX PRECAUTIONS, et sans elles le bruit ne sert a rien :
        ///
        ///   - L'AMPLIFICATION. Perlin renvoie presque toujours entre 0,35 et 0,65 : ses
        ///     extremes sont rares par construction. Telle quelle, cette plage donne une
        ///     densite qui varie de 35 % a 65 % — soit un semis legerement irregulier, pas
        ///     des grappes. On recentre sur 0,5 et on multiplie par 2,4 pour couvrir
        ///     vraiment 0..1.
        ///
        ///   - LE DECALAGE. Perlin vaut 0,5 exactement a l'origine, et vaut la meme chose
        ///     pour tous les multiples de 256 : sans decalage, la carte aurait une trame
        ///     reguliere tous les 256 pas. L'offset derive de la graine pour que deux
        ///     graines differentes donnent deux forets differentes.
        /// </summary>
        static float DensiteLocale(int x, int y)
        {
            float decalageX = (GenerateurForet.GRAINE % 9973) * 0.37f;
            float decalageY = (GenerateurForet.GRAINE % 7919) * 0.41f;

            float bruit = Mathf.PerlinNoise(x * ECHELLE_GRAPPES + decalageX,
                                            y * ECHELLE_GRAPPES + decalageY);

            return Mathf.Clamp01((bruit - 0.5f) * AMPLITUDE_GRAPPES + 0.55f);
        }

        /// <summary>
        /// Marque les cellules qui appartiennent a une clairiere.
        ///
        /// CE QU'UNE CLAIRIERE EST ICI, et ce qu'elle n'est PAS — la distinction compte.
        ///
        /// C'est une OUVERTURE DANS LE COUVERT : les arbres y manquent, on voit le sol et
        /// on voit a travers. Ce n'est PAS un passage praticable, et c'est volontaire.
        ///
        /// Le plan garde ses cellules `Mur`, donc `Foret_Collision` continue d'y poser un
        /// mur plein : la clairiere reste inaccessible. La foret du niveau est un MUR, pas
        /// un lieu ; y percer des poches marchables creerait des culs-de-sac derives du
        /// sentier, et le joueur les prendrait pour des chemins. Une ouverture qu'on voit
        /// sans pouvoir l'atteindre, ca se lit comme une foret dense ; une ouverture qu'on
        /// peut prendre et qui ne mene nulle part, ca se lit comme un bug.
        ///
        /// Autrement dit : cette fonction ne touche QUE le semis des arbres. Le plan et la
        /// collision ne sont pas concernes — c'est ce qui rend la modification purement
        /// visuelle, et donc sans risque de jouabilite.
        ///
        /// Le placement est DETERMINISTE : on parcourt une grille grossiere de candidats,
        /// on en retient un sur cinq par hachage, et on refuse ceux qui sont trop pres du
        /// sentier ou d'une autre clairiere. Deux executions donnent les memes clairieres,
        /// ce qui est la condition pour pouvoir comparer deux rendus.
        /// </summary>
        static bool[,] CalculerLesClairieres(GenerateurForet.Cellule[,] plan)
        {
            int taille = GenerateurForet.TAILLE;
            var masque = new bool[taille, taille];

            var centres = new List<Vector2Int>();

            // Un pas de 7 cellules : les clairieres sont ESPACEES. Un balayage fin en
            // trouverait partout et la foret deviendrait un gruyere au lieu d'un massif
            // troue de quelques ouvertures.
            const int PAS = 7;

            for (int x = RAYON_CLAIRIERE_MAX + 3; x < taille - RAYON_CLAIRIERE_MAX - 3; x += PAS)
            {
                if (centres.Count >= CLAIRIERES) break;

                for (int y = RAYON_CLAIRIERE_MAX + 3; y < taille - RAYON_CLAIRIERE_MAX - 3; y += PAS)
                {
                    if (centres.Count >= CLAIRIERES) break;

                    // Un candidat sur cinq : sans ce filtre, le balayage produirait une
                    // clairiere tous les 7 pas dans les deux directions, soit une grille.
                    if (Hachage(x, y + 31337) % 5 != 0) continue;

                    int rayon = RAYON_CLAIRIERE_MIN
                              + Hachage(x + 17, y + 29) % (RAYON_CLAIRIERE_MAX - RAYON_CLAIRIERE_MIN + 1);

                    if (!ClairierePossible(plan, centres, x, y, rayon)) continue;

                    for (int dx = -rayon; dx <= rayon; dx++)
                        for (int dy = -rayon; dy <= rayon; dy++)
                        {
                            // Un disque, pas un carre : une clairiere carree se lit comme
                            // une coupe, pas comme une ouverture.
                            if (dx * dx + dy * dy > rayon * rayon) continue;

                            int cx = x + dx, cy = y + dy;
                            if (cx < 0 || cy < 0 || cx >= taille || cy >= taille) continue;

                            // On ne marque que les cellules de FORET : une clairiere dans
                            // l'herbe ne serait pas une ouverture, ce serait un vide.
                            if (plan[cx, cy].nature != GenerateurForet.Nature.Mur) continue;

                            masque[cx, cy] = true;
                        }

                    centres.Add(new Vector2Int(x, y));
                }
            }

            // On expose le resultat par un champ statique plutot que par un `out` : les
            // appelants veulent le RAPPORT de ce qui a ete fait, pas seulement le masque.
            DernieresClairieres = centres;
            return masque;
        }

        /// <summary>
        /// Les centres des clairieres du dernier calcul.
        ///
        /// PUBLIC, et pas seulement pour le rapport : c'est la SEULE source qui dise ou sont
        /// les clairieres. Elles ne sont pas des objets de la scene — c'est un masque
        /// calcule, garde en memoire le temps d'une generation. Un autre outil qui veut les
        /// connaitre doit donc les lire ICI.
        ///
        /// `SemerLeDecorNaturel` s'en sert pour ne rien semer dans les zones de combat. La
        /// premiere version cherchait des objets nommes « Clairiere_ » dans la scene : ils
        /// n'existent pas, la liste revenait vide, et le decor se semait partout — dans les
        /// clairieres comprises. Une sonde silencieuse qui ne trouve rien rend le defaut
        /// invisible, ce qui est pire qu'une erreur.
        /// </summary>
        public static List<Vector2Int> DernieresClairieres = new List<Vector2Int>();

        /// <summary>
        /// Une clairiere peut-elle tenir ici ?
        ///
        /// Deux refus, et le premier n'est pas negociable :
        ///
        ///   - LE SENTIER. On exige `rayon + 3` cellules de degage autour du trace en
        ///     pierre. Une trouee juste a cote du chemin serait confondue avec lui : le
        ///     joueur verrait deux ouvertures voisines et prendrait la mauvaise. La marge
        ///     de 3 est la meme distance que celle qui separe deux consignes (CLAUDE.md §6),
        ///     ce qui n'est pas une coincidence : c'est la distance a laquelle deux Reperes
        ///     cessent de se confondre.
        ///
        ///   - LES AUTRES CLAIRIERES. Deux ouvertures qui se touchent n'en font qu'une
        ///     seule, grande et difforme. On exige que les disques soient separes.
        /// </summary>
        static bool ClairierePossible(GenerateurForet.Cellule[,] plan,
                                      List<Vector2Int> dejaPosees,
                                      int cx, int cy, int rayon)
        {
            int taille = GenerateurForet.TAILLE;
            int marge = rayon + 3;

            for (int x = cx - marge; x <= cx + marge; x++)
                for (int y = cy - marge; y <= cy + marge; y++)
                {
                    if (x < 0 || y < 0 || x >= taille || y >= taille) return false;

                    var nature = plan[x, y].nature;
                    if (nature == GenerateurForet.Nature.Pierre) return false;
                    if (nature == GenerateurForet.Nature.Enceinte) return false;
                }

            foreach (var c in dejaPosees)
            {
                int dx = c.x - cx, dy = c.y - cy;
                int distance = dx * dx + dy * dy;
                int minimum = (rayon + 4) * (rayon + 4);
                if (distance < minimum) return false;
            }

            return true;
        }

        /// <summary>
        /// Pose les arbres sur les cellules MUR du plan.
        ///
        /// Pourquoi une cellule sur DENSITE_ARBRES et pas une par cellule : le plan de
        /// GenerateurForet decrit un MASQUE de collision, pas un decor. Une cellule « Mur »
        /// veut dire « on ne passe pas », ce qui est deja garanti par les arbres poses —
        /// mais poser un arbre sur chacune donnerait un aplat vert sans trouee, et 10 000
        /// GameObjects dans une scene qui en compte deja 7 763, pour une cible WebGL.
        ///
        /// Pourquoi un filtre par position : le tirage « une cellule sur trois » est
        /// applique a la POSITION, pas a un compteur. Un compteur donnerait des rayures
        /// regulieres (trois colonnes sur quatre) parce que la boucle est en x puis y.
        /// Le modulo d'un hachage de (x, y) donne un semis irregulier, reproductible, et
        /// sans etat a trainer entre deux appels.
        /// </summary>
        static string PoserLesArbres(GenerateurForet.Cellule[,] plan, System.Random rng)
        {
            var sb = new StringBuilder();

            GameObject racine = TrouverOuCreerRacine(NOM_RACINE_ARBRES);

            // On repart d'une couche propre : sans cela, deux appels empileraient deux
            // forets l'une sur l'autre et le compte ne voudrait plus rien dire.
            for (int i = racine.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(racine.transform.GetChild(i).gameObject);

            var prefabsArbres = ChargerPrefabs(ARBRES);
            var prefabsBuissons = ChargerPrefabs(BUISSONS);

            sb.AppendLine("prefabs d'arbre trouves : " + prefabsArbres.Count + " / " + ARBRES.Length);
            sb.AppendLine("prefabs de buisson trouves : " + prefabsBuissons.Count + " / " + BUISSONS.Length);

            if (prefabsArbres.Count == 0)
            {
                sb.AppendLine("ECHEC : aucun prefab d'arbre — la foret ne serait pas posee.");
                sb.AppendLine("        Verifier la racine : " + RACINE_PROPS);
                return sb.ToString();
            }

            int taille = GenerateurForet.TAILLE;
            int arbres = 0, buissons = 0, dansUneClairiere = 0;

            // Les clairieres sont calculees AVANT la boucle : c'est un masque, pas un
            // tirage par cellule. Une clairiere doit etre un LIEU, donc connue d'avance —
            // decider au fil de la boucle donnerait des trous epars, pas des ouvertures.
            bool[,] clairiere = CalculerLesClairieres(plan);

            for (int x = 0; x < taille; x++)
                for (int y = 0; y < taille; y++)
                {
                    GenerateurForet.Nature nature = plan[x, y].nature;

                    // Deux semis distincts, et c'est la decision de l'auteur du 2026-09-25
                    // qui les separe. Avant, un seul tirage decidait « arbre ou buisson »
                    // sur les cellules Mur — or les buissons etaient poses au hasard parmi
                    // six prefabs dont CINQ n'ont aucun collider (mesure a la source :
                    // PF Props Bush T1..T5 = 0 collider, T6 = 1). Deux buissons visuellement
                    // identiques bloquaient donc l'un et pas l'autre, sur des cellules que
                    // le plan declare infranchissables.
                    //
                    // Choix de l'auteur : les buissons sont DECORATIFS. Ils sortent donc du
                    // masque de collision — ils ne se posent plus sur les cellules Mur, mais
                    // en lisiere, ou le sol est deja marchable.
                    bool estArbre = nature == GenerateurForet.Nature.Mur;
                    bool estBuisson = !estArbre && EstLisiere(x, y, plan);

                    if (!estArbre && !estBuisson) continue;

                    if (estArbre)
                    {
                        // LA CLAIRIERE passe avant la densite : c'est une ouverture franche,
                        // pas une zone ou l'on sème moins. Un arbre au milieu d'une clairiere
                        // la remplirait de nouveau et l'ouverture disparaitrait.
                        if (clairiere[x, y]) { dansUneClairiere++; continue; }

                        // DENSITE PAR GRAPPES. Le semis precedent testait
                        // `Hachage(x, y) % DENSITE_ARBRES`, ce qui donnait a chaque cellule
                        // la meme probabilite — un tapis regulier, que l'oeil reconnait tout
                        // de suite comme un motif. Ici c'est le VOISINAGE qui decide : deux
                        // cellules proches ont une densite proche, d'ou des massifs et des
                        // trouees.
                        float densite = DensiteLocale(x, y);
                        if (Hachage(x, y) % 1000 >= densite * 1000f) continue;
                    }
                    else
                    {
                        if (prefabsBuissons.Count == 0) continue;
                        if (Hachage(x, y + 7919) % DENSITE_BUISSONS != 0) continue;
                    }

                    var source = estBuisson ? VarianteAuHasard(prefabsBuissons, rng)
                                            : VarianteAuHasard(prefabsArbres, rng);

                    var objet = (GameObject)PrefabUtility.InstantiatePrefab(source, racine.transform);
                    if (objet == null) continue;

                    // Le prefab est pose au CENTRE de sa cellule. La tilemap a une cellule
                    // par unite (LevelBuilder pose a cx + 0.5), donc l'alignement est le
                    // meme — un decalage d'une demi-unite se verrait sur tout le pourtour.
                    objet.transform.position = new Vector3(x + 0.5f, y + 0.5f, 0f);

                    // Sans cette ligne, l'arbre est pose SOUS le sol et ne se voit pas du
                    // tout. Voir COUCHE_TRI_FORET : c'est le defaut qui a fait croire
                    // pendant tout le chantier que la foret ne se dessinait pas.
                    ForcerLaCoucheDeTri(objet, COUCHE_TRI_FORET);

                    if (estBuisson) { DesactiverLesColliders(objet); buissons++; }
                    else arbres++;

                    TransformationsArbre(objet, rng);
                }

            sb.AppendLine("arbres poses : " + arbres);
            sb.AppendLine("buissons poses : " + buissons + "   (en lisiere, decoratifs)");
            sb.AppendLine("clairieres : " + DernieresClairieres.Count
                        + "   cellules ouvertes : " + dansUneClairiere);

            // La densite REELLE, mesuree sur les cellules de foret — c'est le seul chiffre
            // qui dit si le bruit a servi a quelque chose. Une densite moyenne proche de
            // l'ancien 1/2 signifierait que le semis n'a pas vraiment change.
            int mur = 0, murAvecArbre = 0;
            for (int x = 0; x < taille; x++)
                for (int y = 0; y < taille; y++)
                {
                    if (plan[x, y].nature != GenerateurForet.Nature.Mur) continue;
                    if (clairiere[x, y]) continue;
                    mur++;
                }

            murAvecArbre = arbres;
            float taux = mur > 0 ? 100f * murAvecArbre / mur : 0f;
            sb.AppendLine("cellules de foret hors clairiere : " + mur
                        + "   arbres : " + murAvecArbre
                        + "   densite moyenne : " + taux.ToString("0.0",
                            System.Globalization.CultureInfo.InvariantCulture) + " %");
            return sb.ToString();
        }

        /// <summary>
        /// Vrai si la cellule est de l'herbe qui TOUCHE un mur — une lisiere de foret.
        ///
        /// Pourquoi la lisiere plutot que n'importe quelle cellule d'herbe : c'est la ou une
        /// foret s'effiloche. Un buisson au milieu de la plaine se lit comme un oubli ; un
        /// buisson au bord d'un massif se lit comme une transition. C'est le VOISINAGE qui
        /// decide, jamais le hasard — meme regle que le pilier a chaque extremite du camp.
        ///
        /// Ni le pave (Nature.Pierre) ni quoi que ce soit d'autre : le pave porte le sentier,
        /// qui est la voie de circulation du niveau. Y planter un decor, meme traversable,
        /// c'est poser un objet sur une route.
        /// </summary>
        static bool EstLisiere(int x, int y, GenerateurForet.Cellule[,] plan)
        {
            int taille = GenerateurForet.TAILLE;
            if (x < 0 || y < 0 || x >= taille || y >= taille) return false;

            GenerateurForet.Nature nature = plan[x, y].nature;
            if (nature != GenerateurForet.Nature.Herbe && nature != GenerateurForet.Nature.Fleurie)
                return false;

            return EstMur(x - 1, y, plan) || EstMur(x + 1, y, plan)
                || EstMur(x, y - 1, plan) || EstMur(x, y + 1, plan);
        }

        static bool EstMur(int x, int y, GenerateurForet.Cellule[,] plan)
        {
            int taille = GenerateurForet.TAILLE;
            if (x < 0 || y < 0 || x >= taille || y >= taille) return false;
            return plan[x, y].nature == GenerateurForet.Nature.Mur;
        }

        // ------------------------------------------------------------------
        // La collision de la foret — un seul collider pour 7 000 cellules
        // ------------------------------------------------------------------

        /// <summary>Nom de la Tilemap qui porte la collision de la foret.</summary>
        const string NOM_TILEMAP_COLLISION = "Foret_Collision";

        /// <summary>Dossier des deux assets de collision (un sprite et une tuile).</summary>
        const string DOSSIER_COLLISION = "Assets/TileSheet/Collision";
        const string CHEMIN_SPRITE_COLLISION = DOSSIER_COLLISION + "/cellule_collision.png";
        const string CHEMIN_TUILE_COLLISION = DOSSIER_COLLISION + "/cellule_collision.asset";

        /// <summary>
        /// Le layer PHYSIQUE du decor solide. 20, celui que le pack utilise deja pour ses
        /// arbres et pour l'enceinte du camp.
        ///
        /// Ce n'est pas un choix esthetique, c'est la seule valeur qui MARCHE, et elle a ete
        /// mesuree. La capsule du joueur porte `excludeLayers = 961`, soit les layers
        /// 0, 6, 7, 8 et 9 — autrement dit Default, Sol, « Mur », Props et Props_Solide. Une
        /// collision posee sur la couche « Mur » (7) serait donc **exactement ignoree** par
        /// le joueur, alors que son nom promet le contraire.
        ///
        /// C'est le piege le plus vicieux de ce projet : les couches de TRI ont les memes noms
        /// que les couches PHYSIQUES, et « Mur » designe les deux. Seul l'indice physique
        /// decide des collisions, et ici il vaut 20.
        /// </summary>
        const int LAYER_DECOR_SOLIDE = 20;

        /// <summary>
        /// Pose la collision de la foret : une Tilemap invisible dont chaque cellule `Mur`
        /// porte un collider de cellule pleine.
        ///
        /// LE DEFAUT QU'ELLE CORRIGE, mesure le 2026-09-25.
        ///
        /// La foret ne bloquait rien. Le plan declare 7 010 cellules infranchissables ;
        /// `DENSITE_ARBRES` n'en meuble qu'une sur deux, et le collider d'un arbre du pack
        /// vaut 0,283 x 0,158 u sur une cellule de 1 x 1. Il restait donc, entre deux troncs,
        /// un passage d'environ 0,7 u — largement de quoi laisser passer la capsule du joueur
        /// (0,593 u de large). Verifie en jeu : teleporte a (75, 2), le joueur est descendu a
        /// **y = -0,24**, donc HORS de la carte, en traversant 31 % de foret qui etaient censes
        /// l'en arreter.
        ///
        /// POURQUOI UNE TILEMAP ET UN COMPOSITE, et pas un collider par cellule.
        ///
        /// 7 010 `BoxCollider2D` individuels seraient 7 010 composants a evaluer, a serialiser
        /// et a charger — sur une cible WebGL, c'est le genre de detail qui se paie au
        /// chargement. Une `TilemapCollider2D` avec `usedByComposite` fusionne le tout en UN
        /// seul collider, que la physique traite comme une seule forme.
        ///
        /// POURQUOI LE SPRITE ET LA TUILE SONT DES ASSETS ET NON DES OBJETS EN MEMOIRE.
        ///
        /// Une tuile doit etre un asset pour que la Tilemap la serialise : une tuile creee a
        /// la volee n'a pas d'identifiant stable, et la scene sauvegardee la perdrait. Le
        /// sprite qui l'accompagne ne s'affiche JAMAIS (le rendu de la tilemap est desactive),
        /// il existe uniquement parce que `TilemapCollider2D` construit sa geometrie a partir
        /// du sprite de la tuile. Un sprite de 32 x 32 px a 32 PPU couvre exactement une
        /// cellule de 1 x 1 u, ce qui est la seule propriete qu'on lui demande.
        /// </summary>
        static string PoserLaCollision(GenerateurForet.Cellule[,] plan)
        {
            var sb = new StringBuilder();

            Sprite sprite = CreerOuChargerLeSpriteDeCollision();
            if (sprite == null) { sb.AppendLine("ECHEC : sprite de collision indisponible."); return sb.ToString(); }

            TileBase tuile = CreerOuChargerLaTuileDeCollision(sprite);
            if (tuile == null) { sb.AppendLine("ECHEC : tuile de collision indisponible."); return sb.ToString(); }

            // La Tilemap est posee comme SOEUR de la Tilemap du sol, au meme endroit. On ne
            // recalcule pas l'alignement : les cellules du plan decrivent deja le monde
            // (x + 0.5, y + 0.5), et reprendre le transform du sol garantit qu'une tuile de
            // collision tombe pile sous la tuile de sol correspondante — y compris si la
            // grille du monde se deplace un jour.
            Tilemap sol = TrouverTilemap(NOM_TILEMAP_SOL);
            if (sol == null)
            {
                sb.AppendLine("ECHEC : Tilemap du sol introuvable — la collision ne serait pas alignee.");
                return sb.ToString();
            }

            GameObject existante = null;
            foreach (var racine in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (var tm in racine.GetComponentsInChildren<Tilemap>(true))
                    if (tm.name == NOM_TILEMAP_COLLISION) { existante = tm.gameObject; break; }
                if (existante != null) break;
            }

            if (existante != null && existante.transform.parent == sol.transform.parent)
            {
                // On reutilise l'objet existant : le detruire et le recreer ferait perdre
                // les references eventuelles et salirait l'historique d'annulation.
            }
            else if (existante != null)
            {
                Object.DestroyImmediate(existante);
                existante = null;
            }

            if (existante == null)
            {
                existante = new GameObject(NOM_TILEMAP_COLLISION);
                Undo.RegisterCreatedObjectUndo(existante, "Creer " + NOM_TILEMAP_COLLISION);
                existante.transform.SetParent(sol.transform.parent, false);
                existante.transform.position = sol.transform.position;
                existante.layer = LAYER_DECOR_SOLIDE;

                var tilemap = existante.AddComponent<Tilemap>();

                // Le rendu est desactive et non retire : un `TilemapRenderer` absent ferait
                // poser la question a chaque relecture, alors qu'un rendu desactive dit
                // clairement « cette tilemap n'existe que pour la physique ».
                var rendu = existante.AddComponent<TilemapRenderer>();
                rendu.enabled = false;

                var corps = existante.AddComponent<Rigidbody2D>();
                corps.bodyType = RigidbodyType2D.Static;

                var collision = existante.AddComponent<TilemapCollider2D>();

                // `Polygons` et non `Outlines` : le masque de la foret est un APLAT, pas un
                // contour. En mode contours, Unity ne garderait que les bords et la foret
                // serait creuse — le joueur pourrait entrer dans le massif au lieu de le
                // longer.
                var composite = existante.AddComponent<CompositeCollider2D>();
                composite.geometryType = CompositeCollider2D.GeometryType.Polygons;

                // `usedByComposite` se pose APRES l'existence du composite : Unity refuse la
                // valeur si le composite n'est pas encore la, et le reglage se perd en
                // silence — la TilemapCollider2D genererait alors ses propres colliders, ce
                // qui redonnerait 7 010 formes au lieu d'une.
                collision.usedByComposite = true;
            }

            var cible = existante.GetComponent<Tilemap>();
            cible.ClearAllTiles();

            int taille = GenerateurForet.TAILLE;
            var bloc = new TileBase[taille * taille];
            int posees = 0;

            for (int x = 0; x < taille; x++)
                for (int y = 0; y < taille; y++)
                {
                    if (plan[x, y].nature != GenerateurForet.Nature.Mur) continue;
                    bloc[x + y * taille] = tuile;
                    posees++;
                }

            cible.SetTilesBlock(new BoundsInt(0, 0, 0, taille, taille, 1), bloc);

            // Force Unity a reconstruire la geometrie du composite dans la foulee. Sans cet
            // appel, le collider reste vide jusqu'au prochain rafraichissement, et une
            // verification faite juste apres aurait l'air de montrer un echec.
            var compositeFinal = existante.GetComponent<CompositeCollider2D>();
            if (compositeFinal != null) compositeFinal.GenerateGeometry();

            sb.AppendLine("collision de la foret : " + posees + " cellules, layer " + LAYER_DECOR_SOLIDE);
            sb.AppendLine("  forme composite : "
                        + (compositeFinal != null ? compositeFinal.pathCount + " contour(s)" : "ABSENTE"));

            return sb.ToString();
        }

        /// <summary>
        /// Cree le sprite de collision s'il n'existe pas, sinon le recharge.
        ///
        /// Un carre blanc opaque de 32 x 32 px a 32 PPU : il couvre exactement 1 x 1 u, donc
        /// exactement une cellule. Il n'est jamais dessine — le `TilemapRenderer` de la
        /// tuile est desactive — mais sa TAILLE compte, parce que `TilemapCollider2D` en
        /// derive la geometrie de chaque cellule.
        /// </summary>
        static Sprite CreerOuChargerLeSpriteDeCollision()
        {
            var existant = AssetDatabase.LoadAssetAtPath<Sprite>(CHEMIN_SPRITE_COLLISION);
            if (existant != null) return existant;

            if (!AssetDatabase.IsValidFolder(DOSSIER_COLLISION))
            {
                if (!AssetDatabase.IsValidFolder("Assets/TileSheet"))
                    AssetDatabase.CreateFolder("Assets", "TileSheet");
                AssetDatabase.CreateFolder("Assets/TileSheet", "Collision");
            }

            var texture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            var pixels = new Color32[32 * 32];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
            texture.SetPixels32(pixels);
            texture.Apply();

            System.IO.File.WriteAllBytes(CHEMIN_SPRITE_COLLISION, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(CHEMIN_SPRITE_COLLISION, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(CHEMIN_SPRITE_COLLISION) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 32f;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(CHEMIN_SPRITE_COLLISION);
        }

        /// <summary>La tuile de collision, creee une fois puis rechargee.</summary>
        static TileBase CreerOuChargerLaTuileDeCollision(Sprite sprite)
        {
            var existante = AssetDatabase.LoadAssetAtPath<Tile>(CHEMIN_TUILE_COLLISION);
            if (existante != null)
            {
                // Le sprite peut avoir ete recree ; on le revalide pour que la tuile ne
                // reste pas liee a un asset disparu (reference cassee, tuee en silence).
                if (existante.sprite != sprite) { existante.sprite = sprite; EditorUtility.SetDirty(existante); }
                return existante;
            }

            var tuile = ScriptableObject.CreateInstance<Tile>();
            tuile.sprite = sprite;

            // `Grid` et non `Sprite` : on veut un collider de CELLULE ENTIERE, calque sur la
            // grille, et non une forme qui epouse le dessin du sprite. C'est ce qui rend le
            // masque etanche — deux cellules voisines se touchent exactement, sans le moindre
            // interstice par lequel une capsule pourrait se faufiler.
            tuile.colliderType = Tile.ColliderType.Grid;

            AssetDatabase.CreateAsset(tuile, CHEMIN_TUILE_COLLISION);
            return tuile;
        }

        /// <summary>
        /// Desactive les colliders d'un objet decoratif.
        ///
        /// Pourquoi on ne se contente pas de retirer « PF Props Bush T6 » de la liste des
        /// buissons alors que c'est le seul des six a porter un collider : parce qu'un
        /// invariant doit tenir pour tous les prefabs, y compris ceux qu'on ajoutera plus
        /// tard. S'en remettre a une liste de noms ferait retomber le defaut au premier
        /// buisson ajoute — et il retomberait en silence, sur une cellule d'herbe que le
        /// joueur est cense traverser.
        ///
        /// On DESACTIVE au lieu de detruire : le composant reste visible dans l'inspecteur,
        /// donc l'intention « ce buisson ne bloque pas, et c'est voulu » se lit a l'oeil.
        /// Un collider supprime ne se distingue pas d'un collider oublie.
        /// </summary>
        static void DesactiverLesColliders(GameObject objet)
        {
            foreach (var collider in objet.GetComponentsInChildren<Collider2D>(true))
                collider.enabled = false;
        }

        // ------------------------------------------------------------------
        // Le camp — prefabs du pack
        // ------------------------------------------------------------------

        /// <summary>Piliers. Ils marquent les angles et les extremites de l'enceinte.</summary>
        static readonly string[] PILIERS = { "PF Props Pillar", "PF Props Rune Pillar X2", "PF Props Rune Pillar X3" };

        /// <summary>Le remplissage de l'enceinte, entre les piliers.</summary>
        static readonly string[] BRIQUES = { "PF Props Brick T1", "PF Props Brick T2", "PF Props Brick T3" };

        /// <summary>Le mobilier du camp. Pose a l'interieur, jamais sur l'enceinte.</summary>
        static readonly string[] MOBILIER =
        {
            "PF Props Well", "PF Props Chest", "PF Props Barrel", "PF Props Crate",
            "PF Props Crate Small", "PF Props Pot A", "PF Props Pot B", "PF Props Pot C",
            // Le pack ne livre que trois orientations de banc (E, S, W) — pas de N.
            // Verifie par FindAssets, pas suppose.
            "PF Props Stone Bench E", "PF Props Stone Bench S", "PF Props Stone Bench W",
            "PF Props Stone Lantern", "PF Props Altar", "PF Props Statue"
        };

        /// <summary>La porte du camp : le seul passage vers le village.</summary>
        const string PORTE = "PF Props Wooden Gate";

        /// <summary>
        /// Bati l'enceinte et meuble le camp.
        ///
        /// La regle de construction, et c'est elle qui fait la difference entre un camp et
        /// un tas de cailloux : un pilier tous les trois elements, et un pilier a chaque
        /// extremite de cote. Le reste est rempli de briques, tirees parmi trois variantes.
        /// Sans cette regle, l'enceinte serait un chapelet de blocs identiques — un mur,
        /// pas une construction.
        /// </summary>
        static string PoserLeCamp(GenerateurForet.Cellule[,] plan, System.Random rng)
        {
            var sb = new StringBuilder();

            GameObject racine = TrouverOuCreerRacine(NOM_RACINE_CAMP);
            for (int i = racine.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(racine.transform.GetChild(i).gameObject);

            var piliers = ChargerPrefabs(PILIERS);
            var briques = ChargerPrefabs(BRIQUES);
            var mobilier = ChargerPrefabs(MOBILIER);
            var porte = ChargerPrefabs(new[] { PORTE });

            sb.AppendLine("prefabs de camp : piliers=" + piliers.Count + " briques=" + briques.Count
                        + " mobilier=" + mobilier.Count + " porte=" + porte.Count);

            if (briques.Count == 0)
            {
                sb.AppendLine("ECHEC : aucune brique — l'enceinte ne serait pas batie.");
                return sb.ToString();
            }

            int taille = GenerateurForet.TAILLE;
            int murs = 0, meubles = 0;

            // L'enceinte : le PAREMENT est pose en TUILES, sur la couche de sol, par
            // `PoseDesBords` — une tuile d'une unite exacte qui couvre sa cellule. Les
            // BRIQUES ne sont donc plus posees ici.
            //
            // Elles l'etaient, et c'est ce qui donnait le chapelet de blocs. Les deux
            // premieres font 0,56 x 0,50 unite pour une cellule de 1,00 (mesure par
            // `SonderLesPrefabsDuCamp`) : la moitie de la case, donc 0,44 unite d'herbe
            // visible entre chacune. Elles passaient en PLUS du mur en tuiles, qu'elles
            // recouvraient — un decor pose sur un mur continu, ce qui n'est ni une
            // construction ni un decor.
            //
            // Ce qu'on pose ici, ce sont les PILIERS — et seulement aux ANGLES FRANCS. Eux
            // restent des prefabs, et c'est delibere : un pilier d'angle porte plus haut que
            // le parement, et c'est ce relief qui fait qu'un camp se lit comme BATI.
            //
            // LE TEST D'ANGLE, et le premier etait faux sur 98 % de l'enceinte.
            //
            // Il testait « un voisin sort de l'enceinte ». Sur un ANNEAU, ce test est vrai
            // PARTOUT : une cellule de course droite a toujours deux voisins qui sortent —
            // l'un vers l'exterieur du camp, l'autre vers l'interieur. Le OU rendait donc le
            // test vrai sur 105 des 107 cellules. Le parement en tuiles etait bien pose,
            // puis masque sous un pilier ou une stele presque partout : ce qu'on voyait du
            // mur n'etait pas le mur, c'etait des assets de pilier. C'est ce que l'auteur
            // a signale, et la mesure (`SonderLeMurDuCamp`) l'a confirme.
            //
            // Un angle, c'est une cellule dont les deux voisins d'enceinte sont
            // PERPENDICULAIRES — un a gauche, un en haut, par exemple. Sur la forme reelle
            // de l'enceinte, tracee par cette sonde, cela ne donne que les quatre coins :
            //
            //      ooo                     ooo
            //      ooo..i             i.i  ooo
            //        i   ii          i   i ooo
            //      io      i              io
            //       i                      .
            //       i                     .
            //       i                     i          <- le cote gauche est une suite
            //        i                     i             de cellules a UN voisin
            //        i                     i
            //       i                     i             ('i'), ce qui est NORMAL sur
            //       .                     i             une boucle, pas un defaut
            //    ...  ...  ...  ...
            //      ooo                     ooo
            //
            // Sur une boucle, chaque cellule a deux voisins DANS le tour, et deux dehors.
            // Tester « au moins trois voisins d'enceinte » selectionne les embranchements
            // et les coins sans attraper les cotes. Un seuil de DEUX attribut un pilier a
            // tout l'anneau, ce qui est precisement le defaut qu'on corrige.
            for (int x = 0; x < taille; x++)
                for (int y = 0; y < taille; y++)
                {
                    if (plan[x, y].nature != GenerateurForet.Nature.Enceinte) continue;

                    int voisins = 0;
                    if (EstEnceinte(x - 1, y, plan)) voisins++;
                    if (EstEnceinte(x + 1, y, plan)) voisins++;
                    if (EstEnceinte(x, y - 1, plan)) voisins++;
                    if (EstEnceinte(x, y + 1, plan)) voisins++;

                    // AUCUN PREFAB SUR LES CELLULES D'ENCEINTE, et c'est une correction.
                    //
                    // Les piliers y etaient poses — un a chaque angle — du temps ou le mur
                    // ETAIT fait de ces prefabs. Depuis, l'enceinte est un MUR DE TUILES de
                    // 3 cellules de haut, dessine sur le calque de tri « Mur » (rang 2).
                    //
                    // Or les piliers sont sur la couche « Props » (rang 3), donc AU-DESSUS.
                    // Ils ne decorrent plus le mur : ils le RECOUVRENT. Mesure sur la
                    // capture : des blocs sombres poses sur le parement clair, a chaque
                    // angle, exactement la ou un pilier se trouvait.
                    //
                    // C'etait le defaut que l'auteur a signale — « attention aux tuiles qui
                    // se superposent et recouvrent les autres » — et il ne se voyait pas
                    // dans le code : les deux elements etaient corrects, c'est leur
                    // EMPILEMENT qui ne l'etait plus une fois le mur change de nature.
                    //
                    // La regle qui en sort : un decor pose SUR une cellule appartient au
                    // meme calque de tri que ce qu'il decore, ou en dessous. Un decor
                    // au-dessus est un decor qui cache.
                    if (voisins >= 3)
                        murs++;
                }

            // La porte : au centre du cote nord de l'enceinte, la ou le plan a laisse
            // l'ouverture. C'est la seule cellule d'enceinte absente du plan, donc on la
            // retrouve en cherchant le trou — pas en recalculant la geometrie du camp,
            // qui est l'affaire de GenerateurForet et pas d'ici.
            Vector2Int? ouverture = TrouverOuvertureNord(plan);
            if (ouverture.HasValue && porte.Count > 0)
            {
                PoserPrefab(porte[0], ouverture.Value.x, ouverture.Value.y, racine.transform, rng, false);
                sb.AppendLine("porte posee en " + ouverture.Value.x + "," + ouverture.Value.y);
            }
            else if (!ouverture.HasValue)
            {
                sb.AppendLine("note : aucune ouverture trouvee au nord de l'enceinte.");
            }

            // Le mobilier : a l'interieur du camp, sur des cellules de pierre, en laissant
            // le passage libre. On tire une cellule au hasard et on pose — mais on saute
            // celles qui touchent l'enceinte ou l'ouverture, sinon le puits bouche la porte.
            Vector2Int centre = new Vector2Int(GenerateurForet.CAMP_X, GenerateurForet.CAMP_Y);   // meme camp que GenerateurForet
            int essais = 0;

            while (meubles < MEUBLES_MAX && essais < MEUBLES_MAX * 20 && mobilier.Count > 0)
            {
                essais++;
                int x = centre.x - GenerateurForet.DEMI_CAMP + 2 + rng.Next(GenerateurForet.DEMI_CAMP * 2 - 3);
                int y = centre.y - GenerateurForet.DEMI_CAMP + 2 + rng.Next(GenerateurForet.DEMI_CAMP * 2 - 3);

                if (!DansLaCarte(x, y, taille)) continue;
                if (plan[x, y].nature != GenerateurForet.Nature.Pierre) continue;
                if (TropPresDunMur(x, y, plan)) continue;

                PoserPrefab(VarianteAuHasard(mobilier, rng), x, y, racine.transform, rng, true);
                meubles++;
            }

            sb.AppendLine("elements d'enceinte : " + murs);
            sb.AppendLine("meubles poses : " + meubles);
            return sb.ToString();
        }

        /// <summary>
        /// Nombre maximum de meubles dans le camp. Le camp fait 23x23 cellules ; au-dela
        /// d'une vingtaine d'objets, il cesse de se lire comme un camp pour devenir un
        /// entrepot, et chaque objet est un GameObject de plus dans une cible WebGL.
        /// </summary>
        const int MEUBLES_MAX = 18;

        /// <summary>Vrai si la cellule porte l'enceinte (mur du camp, prefab ou non).</summary>
        static bool EstEnceinte(int x, int y, GenerateurForet.Cellule[,] plan)
        {
            int taille = GenerateurForet.TAILLE;
            if (x < 0 || y < 0 || x >= taille || y >= taille) return false;
            return plan[x, y].nature == GenerateurForet.Nature.Enceinte;
        }

        static bool DansLaCarte(int x, int y, int taille)
        {
            return x >= 0 && y >= 0 && x < taille && y < taille;
        }

        /// <summary>Vrai si une cellule voisine porte l'enceinte — on ne meuble pas le long du mur.</summary>
        static bool TropPresDunMur(int x, int y, GenerateurForet.Cellule[,] plan)
        {
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (EstEnceinte(x + dx, y + dy, plan)) return true;
            return false;
        }

        /// <summary>
        /// Retrouve l'ouverture du cote nord : la cellule de l'enceinte qui MANQUE, sur la
        /// ligne y = centre + DEMI_CAMP. C'est la ou le plan a laisse le passage.
        /// On cherche le trou plutot que de recalculer le camp : la geometrie du camp est
        /// l'affaire de GenerateurForet, et la recopier ici la ferait diverger a la
        /// premiere modification — c'est exactement ce qui est arrive a MobBasic/MobChomp.
        /// </summary>
        static Vector2Int? TrouverOuvertureNord(GenerateurForet.Cellule[,] plan)
        {
            int taille = GenerateurForet.TAILLE;

            // LES ANCRES VIENNENT DU PLAN, PLUS DE `TAILLE / 2`.
            //
            // C'etait `taille / 2`, donc la porte suivait la carte : elle est passee de
            // 75 a 85 quand `TAILLE` est passe de 150 a 170, et elle s'est retrouvee
            // a dix cellules du centre du camp. Le camp lui-meme n'a pas bouge — ses
            // ancres sont devenues des constantes, les Derivedes.
            //
            // C'est la meme duplication que `CX = 75` recopie dans trois fichiers, et
            // elle vient de se payer une fois de plus. Une ancre qui depend de la
            // TAILLE de la carte n'anchor pas le camp : elle anchor le milieu du
            // tableau, ce qui n'est un lieu que par hasard.
            int centreX = GenerateurForet.CAMP_X;
            int ligneY = GenerateurForet.CAMP_Y + GenerateurForet.DEMI_CAMP;

            if (ligneY >= taille) return null;

            // On balaie la ligne depuis le centre vers la droite, puis vers la gauche :
            // la porte est forcement la ou il n'y a pas d'enceinte, au milieu du cote.
            for (int d = 0; d <= GenerateurForet.DEMI_CAMP; d++)
            {
                if (centreX + d < taille && plan[centreX + d, ligneY].nature != GenerateurForet.Nature.Enceinte)
                    return new Vector2Int(centreX + d, ligneY);

                if (centreX - d >= 0 && plan[centreX - d, ligneY].nature != GenerateurForet.Nature.Enceinte)
                    return new Vector2Int(centreX - d, ligneY);
            }

            return null;
        }

        /// <summary>Instancie un prefab du pack au centre d'une cellule.</summary>
        static void PoserPrefab(GameObject prefab, int x, int y, Transform parent,
                                System.Random rng, bool varierLEchelle)
        {
            var objet = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (objet == null) return;

            objet.transform.position = new Vector3(x + 0.5f, y + 0.5f, 0f);
            ForcerLaCoucheDeTri(objet, COUCHE_TRI_CAMP);

            // Le mobilier varie, l'enceinte non : une enceinte dont chaque bloc change de
            // taille se lit comme un mur qui s'effondre. C'est la meme raison qui fait
            // qu'on ne tourne pas les blocs d'enceinte.
            if (varierLEchelle)
            {
                float e = 0.9f + (float)rng.NextDouble() * 0.2f;
                objet.transform.localScale = new Vector3(e, e, 1f);
            }
        }

        // ------------------------------------------------------------------
        // La couche de tri — le defaut qui a rendu la foret invisible pendant tout le chantier
        // ------------------------------------------------------------------

        /// <summary>
        /// Couche de tri des arbres et des buissons.
        ///
        /// Historique, et c'est le defaut le plus couteux du chantier — pas parce qu'il etait
        /// dur a corriger, mais parce qu'il etait INVISIBLE a la lecture du code.
        ///
        /// Les prefabs du pack declarent une couche de tri par son NOM, et ce nom n'existe
        /// pas dans ce projet : Unity retombe alors sur « Default », dont la valeur de tri
        /// est 0. Or le sol est pose sur la couche « Sol », valeur 1. La comparaison se fait
        /// sur la VALEUR, pas sur l'ordre d'ou on lit le code : le sol passait donc DEVANT
        /// les arbres, et la foret entiere — 2 357 arbres, 6 623 sprites — etait dessinee
        /// sous le gazon. Presente, active, correctement eclairee, et rigoureusement
        /// invisible.
        ///
        /// Ce qu'il faut en retenir : « les arbres ne s'affichent pas » a fait chercher
        /// pendant des heures une cause de RENDU — teinte, shader, materiau, post-traitement,
        /// compression — alors que la cause etait un ORDRE. Un objet peut etre parfaitement
        /// dessine et ne pas se voir : il suffit qu'il soit dessine trop tot.
        ///
        /// « Mur » et non « Props_Solide » : c'est la couche des choses qu'on ne traverse
        /// pas, et la foret EST un masque de collision (Nature.Mur). Valeur 2, donc devant
        /// le sol (1) et derriere les mobs (6) et le joueur (8) — un arbre doit passer
        /// derriere le joueur, pas devant.
        /// </summary>
        const string COUCHE_TRI_FORET = "Mur";

        /// <summary>
        /// Couche de tri du camp. « Props » (valeur 3) : devant le sol et devant les arbres,
        /// derriere le joueur — une enceinte se traverse du regard, pas du corps.
        /// </summary>
        const string COUCHE_TRI_CAMP = "Props";

        /// <summary>
        /// Force la couche de tri des sprites d'un prefab qu'on vient de poser.
        ///
        /// On la force au lieu de la lire : les prefabs du pack portent un nom de couche
        /// invente par l'auteur du pack, et le chercher pour verifier qu'il existe serait
        /// ajouter une verification a chaque objet pour un resultat connu d'avance. Ici on
        /// decide, et le pourquoi est ecrit juste au-dessus.
        ///
        /// Le parcours est RECURSIF : les prefabs du pack sont des assemblages (Upper,
        /// Lower, Shadow — trois SpriteRenderers par arbre, voir SonderArbres). N'en
        /// corriger qu'un laisserait les deux autres sous le sol, et l'arbre se dessinerait
        /// par morceaux.
        /// </summary>
        static void ForcerLaCoucheDeTri(GameObject objet, string couche)
        {
            foreach (var rendu in objet.GetComponentsInChildren<SpriteRenderer>(true))
                rendu.sortingLayerName = couche;
        }

        /// <summary>
        /// Casse la repetition des trois silhouettes du pack. Sans cela, la foret se lit
        /// comme un papier peint : trois arbres repetes a l'identique sur 1 909 cellules.
        ///
        /// CE QUI EST FAIT ICI, ET CE QUI N'Y EST PLUS — a lire avant d'ajouter une rotation.
        ///
        /// La version precedente tirait un quart de tour au hasard :
        ///
        ///     objet.transform.localRotation = Quaternion.Euler(0f, 0f, 90f * rng.Next(4));
        ///
        /// C'etait faux, et la mesure l'a tranche (SonderOrientation.Rapport) : sur
        /// 1 909 arbres, 450 etaient carrement renverses — canopee SOUS le pied, jusqu'a
        /// 4,7 unites plus bas, soit cinq cellules de decalage. La cause n'est pas une
        /// question de gout, c'est une propriete GEOMETRIQUE du prefab, lue dans le YAML :
        ///
        ///     PF Props Tree T1        pivot au PIED           BoxCollider2D offset (0,0095 ; 0,1205)
        ///     |- Upper   canopee      offset (-0,048 ; +1,9677)
        ///     |- Lower   tronc        offset (-0,048 ;  0     )
        ///     |- Shadow  ombre        offset (+0,124 ; +0,027 )
        ///
        /// Les trois enfants sont des TRANSFORMS SEPARES, pas les pixels d'un sprite unique.
        /// Les tourner autour de la racine les deplace sur un cercle de rayon ~2 unites au
        /// lieu de les faire pivoter sur place. D'ou quatre degats, dont trois visibles :
        ///
        ///   1. a 180 deg, la canopee passe sous le pied — l'arbre est renverse ;
        ///   2. a 90/270 deg, l'arbre est couche et l'ombre part sur le cote ;
        ///   3. l'ombre du pack est DIRECTIONNELLE (decalage +0,124 en X). Quatre
        ///      orientations donnent quatre directions d'ombrage : la lumiere vient de
        ///      partout a la fois, et la foret perd toute lecture de volume ;
        ///   4. le `BoxCollider2D` de la racine tourne AUSSI. La zone de collision cesse de
        ///      couvrir le tronc : le joueur bute sur du vide a cote de l'arbre et
        ///      traverse sous la canopee. C'est le seul degat qui ne se voit pas a l'oeil,
        ///      et il aurait survecu a une correction purement esthetique.
        ///
        /// La lecon depasse ce fichier : « on est en 2D, une rotation ne coute rien » est
        /// faux des qu'un objet porte des enfants decales. Une rotation Z fait tourner
        /// l'objet DANS LE PLAN DU MONDE, pas dans le plan de l'ecran — et sur un decor vu
        /// de dessus, les deux n'ont rien a voir. Un arbre tourne de 180 deg n'est pas un
        /// arbre vu d'un autre cote : c'est un arbre dont la canopee pousse vers le bas.
        ///
        /// Varier reste necessaire — trois silhouettes repetees sur 1 909 cellules se
        /// lisent comme un papier peint. On varie donc par le MIROIR et par l'ECHELLE
        /// seuls, qui sont les deux transformations sans consequence geometrique.
        /// </summary>
        static void TransformationsArbre(GameObject objet, System.Random rng)
        {
            // On force l'orientation a l'identite au lieu de ne rien faire : re-poser les
            // arbres sur une scene deja contaminee doit REPARER les rotations existantes,
            // pas seulement s'abstenir d'en creer de nouvelles. Sans cette ligne, les
            // 1 359 arbres deja couches ou renverses le resteraient jusqu'a ce qu'on
            // reconstruise la scene a la main.
            objet.transform.localRotation = Quaternion.identity;

            float echelle = 0.85f + (float)rng.NextDouble() * 0.30f;   // 0,85 -> 1,15
            objet.transform.localScale = new Vector3(echelle, echelle, 1f);

            // Le miroir horizontal est la transformation la plus rentable : elle double le
            // nombre de silhouettes percues sans toucher a l'echelle ni a l'ancrage.
            //
            // On passe par SpriteRenderer.flipX et NON par un scale negatif sur le
            // transform. A l'ecran le resultat est le meme, mais le transform garde une
            // echelle positive : le collider n'est jamais retourne, et les offsets des
            // enfants ne changent pas de signe. Un scale negatif dans une scene 2D est une
            // source classique de colliders inverses et de culling fantaisiste, pour un
            // gain nul — c'est exactement le genre de raccourci qui se paie six mois plus
            // tard, quand plus personne ne se souvient qu'un arbre sur deux est miroir.
            if (rng.Next(2) == 0)
                foreach (var rendu in objet.GetComponentsInChildren<SpriteRenderer>(true))
                    rendu.flipX = true;

            Teinter(objet, rng);
        }

        /// <summary>
        /// Donne a chaque arbre sa propre nuance de vert.
        ///
        /// Pourquoi ce levier, et pourquoi maintenant. Une fois la rotation supprimee — elle
        /// etait fausse, mais c'etait le levier de variete le plus fort du generateur — la
        /// foret ne se distinguait plus que par trois silhouettes, un miroir et une echelle.
        /// C'est peu pour des milliers d'arbres, et ca se voit : une canopee du pack est un
        /// aplat de vert repete a l'identique, qui se lit comme un papier peint.
        ///
        /// La teinte est le levier le plus rentable qui reste, et il est GRATUIT : la couleur
        /// d'un SpriteRenderer est un attribut de sommet, pas un materiau distinct. Des
        /// milliers d'arbres teintes gardent donc la meme texture et restent batables — ce
        /// qui n'est pas un detail sur une cible WebGL. C'est precisement ce qui interdisait
        /// de resoudre la variete par un materiau par arbre.
        ///
        /// Les valeurs sont volontairement discretes : +-8 % de luminosite et +-4 % de
        /// derive chaude/froide. Au-dela on ne lit plus une foret, on lit des arbres
        /// malades — et le pack a sa propre palette, qu'il ne s'agit pas de repeindre.
        /// </summary>
        static void Teinter(GameObject objet, System.Random rng)
        {
            float luminosite = 0.92f + (float)rng.NextDouble() * 0.16f;   // 0,92 -> 1,08
            float derive = ((float)rng.NextDouble() - 0.5f) * 0.08f;      // -0,04 -> +0,04

            // Le vert sert de reference : on ecarte le rouge et le bleu en sens inverse
            // autour de lui. Une derive positive tire vers le jaune, une negative vers le
            // bleu-vert. Le bleu bouge moins que le rouge parce que l'oeil y est moins
            // sensible, et qu'un feuillage qui bleuit se lit tout de suite comme une erreur.
            var teinte = new Color(luminosite * (1f + derive),
                                   luminosite,
                                   luminosite * (1f - derive * 0.6f),
                                   1f);

            foreach (var rendu in objet.GetComponentsInChildren<SpriteRenderer>(true))
            {
                // L'ombre n'est PAS teintee : c'est un aplat neutre, et lui donner une derive
                // verte ferait verdir le sol sous chaque arbre. On la laisse exactement telle
                // que le prefab la donne, plutot que de lui imposer un blanc qui ecraserait
                // une eventuelle intention du pack.
                if (rendu.gameObject.name == "Shadow") continue;

                rendu.color = teinte;
            }
        }

        /// <summary>
        /// Un semis reproductible a partir des coordonnees. Renvoie un entier positif.
        /// Ce n'est pas un hachage cryptographique — il n'a qu'un devoir : que deux
        /// cellules voisines ne tombent pas sur la meme valeur, et que deux executions
        /// donnent la meme carte.
        /// </summary>
        static int Hachage(int x, int y)
        {
            unchecked
            {
                int h = x * 73856093 ^ y * 19349663 ^ GenerateurForet.GRAINE;
                return h & 0x7FFFFFFF;
            }
        }

        // ------------------------------------------------------------------
        // Resolution des prefabs
        // ------------------------------------------------------------------

        /// <summary>
        /// Charge les prefabs d'une liste de noms, en ignorant ceux qui manquent.
        /// On ne s'arrete pas au premier absent : le pack peut renommer un buisson sans
        /// que la foret doive s'arreter pour autant. Le compte est rendu dans le rapport,
        /// et seul le cas « zero arbre » arrete la pose.
        /// </summary>
        static List<GameObject> ChargerPrefabs(string[] noms)
        {
            var trouves = new List<GameObject>();

            foreach (string nom in noms)
            {
                // Recherche par NOM et non par chemin : les 75 prefabs du pack sont
                // repartis dans Plant/, Props/ et Player/, et un chemin devine serait
                // faux au premier renommage du pack.
                foreach (string guid in AssetDatabase.FindAssets(nom + " t:Prefab", new[] { RACINE_PROPS }))
                {
                    string chemin = AssetDatabase.GUIDToAssetPath(guid);

                    // FindAssets fait une recherche par MOTS, pas par nom exact : chercher
                    // « PF Props Bush T1 » remonte aussi T1x2, T1x3... On ne garde donc que
                    // le fichier dont le nom, sans extension, est exactement celui demande.
                    if (System.IO.Path.GetFileNameWithoutExtension(chemin) != nom) continue;

                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(chemin);
                    if (prefab != null) { trouves.Add(prefab); break; }
                }
            }

            return trouves;
        }

        /// <summary>Un element au hasard dans une liste non vide.</summary>
        static GameObject VarianteAuHasard(List<GameObject> liste, System.Random rng)
        {
            return liste[rng.Next(liste.Count)];
        }

        /// <summary>
        /// Retrouve un objet par son nom a la racine de la scene, ou le cree.
        /// On cherche a la RACINE seulement : un objet de ce nom planque sous la racine
        /// du monde (qui s'appelle « Canvas », CLAUDE.md §4) serait introuvable ici, et
        /// c'est voulu — les arbres doivent etre un frere lisible, pas un descendant de
        /// plus dans une hierarchie de 7 763 objets.
        /// </summary>
        static GameObject TrouverOuCreerRacine(string nom)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

            foreach (var racine in scene.GetRootGameObjects())
                if (racine.name == nom) return racine;

            var cree = new GameObject(nom);
            Undo.RegisterCreatedObjectUndo(cree, "Creer " + nom);
            return cree;
        }

        // ------------------------------------------------------------------
        // Point d'entree Unity
        // ------------------------------------------------------------------

        [MenuItem("Caution Anomaly/5. Poser la foret (plan + bords)")]
        public static void MenuPoserLaForet()
        {
            UnityEngine.Debug.Log(PoserTout());
        }

        /// <summary>
        /// Re-pose UNIQUEMENT les arbres, sur le plan regenere.
        ///
        /// Pourquoi ce point d'entree existe, alors que PoserTout fait deja le travail.
        /// Regler l'habillage d'une foret — densite, variantes, miroirs, echelle — demande
        /// plusieurs essais successifs, et chacun obligeait jusqu'ici a re-poser la carte
        /// entiere : 22 500 tuiles de sol reecrites, l'enceinte et le mobilier du camp
        /// detruits et re-crees, pour ne changer que des arbres. C'est long, et surtout
        /// c'est un risque gratuit : chaque `ClearAllTiles` sur le sol est une occasion de
        /// perdre un ajustement fait a la main.
        ///
        /// Le plan est REGENERE et non mis en cache. Ce n'est pas une approximation : la
        /// graine de GenerateurForet est fixe, et PoserLesArbres part d'un `System.Random`
        /// derive de cette meme graine. Deux appels donnent donc rigoureusement les memes
        /// cellules d'arbres et les memes buissons. Regenerer coute une seconde et evite
        /// d'introduire un etat a maintenir — c'est le meme choix que partout ailleurs dans
        /// ce generateur : rien n'est conserve entre deux appels, tout se recalcule.
        /// </summary>
        public static string ReposerLesArbres()
        {
            var chrono = Stopwatch.StartNew();
            var sb = new StringBuilder();

            sb.AppendLine("=== RE-POSE DES ARBRES SEULS (le sol et le camp ne sont pas touches) ===");

            GenerateurForet.Cellule[,] plan = GenerateurForet.GenererLePlan();
            sb.AppendLine("plan regenere : " + GenerateurForet.RapportDuPlan(plan).Trim());

            sb.AppendLine(PoserLesArbres(plan, new System.Random(GenerateurForet.GRAINE + 1)));

            // La collision de la foret : elle se pose a partir du MEME plan, jamais d'un
            // recomptage des arbres poses. C'est ce qui garantit que le masque physique
            // correspond au plan et non au decor — un arbre qu'on oublierait de poser ne
            // creerait pas de trou dans le mur, et c'est voulu : le mur, c'est le plan.
            sb.AppendLine(PoserLaCollision(plan));

            sb.AppendLine("duree : " + chrono.ElapsedMilliseconds + " ms");

            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/6. Reposer les arbres seuls")]
        public static void MenuReposerLesArbres()
        {
            UnityEngine.Debug.Log(ReposerLesArbres());
        }

        // ------------------------------------------------------------------
        // Verification des tables
        // ------------------------------------------------------------------

        /// <summary>
        /// Verifie qu'aucune table n'est vide. C'est le garde-fou contre le defaut qui a
        /// deja coute un rendu entier : ChargerUnderscore renvoyait 0 piece pour les deux
        /// tables de bord, et rien ne s'arretait — la carte se posait simplement sans
        /// bordures, ce qui se lit comme « le generateur fait mal les bords » alors que
        /// le generateur n'y est pour rien.
        /// </summary>
        static bool TablesUtilisables(StringBuilder sb)
        {
            string r = PoseDesBords.RapportDesTables();

            bool herbeVide = r.Contains("herbe pleine   : 0");
            bool bordVide = r.Contains("bord d'herbe   : 0");
            bool pierreVide = r.Contains("pierre         : 0");

            if (herbeVide || pierreVide)
            {
                sb.AppendLine("ECHEC : une table de REMPLISSAGE est vide — la carte serait trouee.");
                sb.AppendLine("        Rien n'a ete pose. Verifier le dossier de palette.");
                return false;
            }

            if (bordVide)
            {
                sb.AppendLine("AVERTISSEMENT : la table de BORDS est vide.");
                sb.AppendLine("        La carte sera posee, mais sans bordures de chemin.");
                sb.AppendLine("        C'est le defaut connu de ChargerUnderscore — a verifier avant de juger le rendu.");
            }

            return true;
        }

        // ------------------------------------------------------------------
        // Resolution des couches
        // ------------------------------------------------------------------

        /// <summary>
        /// Retrouve une Tilemap par son nom, sous la racine du monde.
        ///
        /// On ne passe PAS par LevelBuilder.TrouveTilemap() : celle-ci cherche « Canvas »
        /// puis « Grid/Tilemap » en dur. Or la scene a DEUX racines nommees « Canvas » aux
        /// roles opposes (CLAUDE.md §4) — la racine du monde et le vrai HUD. La version de
        /// LevelBuilder les distingue par un seuil de 100 descendants, ce qui est une
        /// heuristic ; ici on cherche par NOM de Tilemap, ce qui est une certitude.
        /// </summary>
        static Tilemap TrouverTilemap(string nom)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

            // On balaie toutes les racines : la tilemap peut etre sous la racine du monde
            // ou ailleurs, ce n'est pas au chercheur d'en decider.
            foreach (var racine in scene.GetRootGameObjects())
            {
                foreach (var tm in racine.GetComponentsInChildren<Tilemap>(true))
                    if (tm.name == nom) return tm;
            }

            return null;
        }

        // ------------------------------------------------------------------
        // Diagnostic
        // ------------------------------------------------------------------

        /// <summary>
        /// Rapport sur l'etat des couches de la scene active. Ne modifie rien — sert a
        /// savoir ce qui existe avant de poser, ce qui evite de creer une couche en double.
        /// </summary>
        public static string RapportDesCouches()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== COUCHES DE LA SCENE ACTIVE ===");

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            sb.AppendLine("scene : " + scene.name);

            foreach (var racine in scene.GetRootGameObjects())
            {
                foreach (var tm in racine.GetComponentsInChildren<Tilemap>(true))
                {
                    var collider = tm.GetComponent<TilemapCollider2D>();
                    var composite = tm.GetComponent<CompositeCollider2D>();
                    sb.AppendLine(string.Format("  {0,-28} racine={1,-16} tuiles={2,-6} collider={3} composite={4}",
                        tm.name,
                        racine.name,
                        tm.GetUsedTilesCount(),
                        collider != null ? "oui" : "non",
                        composite != null ? "oui" : "non"));
                }
            }

            return sb.ToString();
        }
    }
}
