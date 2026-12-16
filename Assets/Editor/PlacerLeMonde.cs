using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// PLACER LES OBJETS DE JEU DANS LA NOUVELLE CARTE.
    ///
    /// Historique du defaut, et pourquoi il fallait un fichier pour ca.
    ///
    /// La carte a ete entierement refaite : elle occupe les cellules (0,0) a (150,150) de
    /// l'origine du monde. Le joueur, les 24 mobs et les 7 PNJ, eux, avaient ete places pour
    /// l'ANCIEN monde — celui qui s'etendait autour de (409, 281) et qui a ete retire de la
    /// scene. Personne ne les a deplaces avec la carte.
    ///
    /// Mesure : joueur a (409 ; 281), 24 mobs sur 24 hors carte, 7 PNJ sur 7 hors carte.
    /// La scene n'etait donc pas « imparfaite » : elle etait INJOUABLE, et rien ne le
    /// signalait. La camera cadre le camp, le camp est beau, et le joueur est a 400 unites
    /// de la — hors champ, hors carte, dans le vide.
    ///
    /// Ce que ce fichier utilise, et c'est le point interessant : le generateur de foret
    /// calculait QUATRE POINTS DE GARDE depuis le debut — c'est meme sa raison d'etre, « generer
    /// le chemin pour passer par les gardes » — mais il les jetait apres usage. Ils sont
    /// desormais exposes par <see cref="GenerateurForet.Gardes"/>, et c'est sur eux que les
    /// mobs vont. Le sentier est contraint de traverser chacun : un mob pose dessus ne peut
    /// pas etre contourne.
    ///
    /// Decisions de l'auteur (2026-09-19) :
    ///   - le joueur demarre au CENTRE DU CAMP ;
    ///   - les mobs vont PAR GROUPE DE 6 sur les quatre points de garde ;
    ///   - les deux boss gardent le DERNIER point, celui qui ouvre sur le village ;
    ///   - les sept PNJ sont regroupes DANS LE CAMP.
    /// </summary>
    public static class PlacerLeMonde
    {
        /// <summary>
        /// Les ecarts le long du sentier, en pas, par rapport au point de garde. Ils sont
        /// PAIRS pour que deux mobs voisins ne tombent pas sur la meme cellule : le sentier
        /// fait cinq cellules de large, et six mobs empiles sur une seule ressembleraient a
        /// un tas plutot qu'a une garde.
        /// </summary>
        static readonly int[] ECARTS = { -6, -4, -2, 2, 4, 6 };

        /// <summary>
        /// Le decalage lateral, en cellules, applique en alternance. Le sentier fait cinq
        /// cellules de large, donc +-1,5 reste dans le chemin : les mobs se repartissent en
        /// quinconce au lieu de faire la queue sur la ligne centrale.
        /// </summary>
        static readonly float[] LATERAUX = { -1.5f, 1.5f, -1.5f, 1.5f, -1.5f, 1.5f };

        /// <summary>Rayon de l'anneau des villageois, en cellules. Voir <see cref="PlacerLesPnj"/>.</summary>
        const float RAYON_VILLAGEOIS = 9f;

        // ------------------------------------------------------------------
        // Point d'entree
        // ------------------------------------------------------------------

        public static string PlacerTout()
        {
            var sb = new StringBuilder();

            // Le plan doit etre genere : c'est lui qui porte les points de garde et le
            // trace du sentier. On le regenere — il est deterministe (graine fixe), donc
            // c'est exactement le meme plan que celui qui a ete pose.
            GenerateurForet.GenererLePlan();

            if (GenerateurForet.Gardes.Count == 0)
            {
                sb.AppendLine("ECHEC : le plan ne contient aucun point de garde.");
                return sb.ToString();
            }

            sb.AppendLine("=== PLACEMENT DANS LA CARTE ===");
            sb.AppendLine("  camp " + GenerateurForet.Camp + "   village " + GenerateurForet.Village
                        + "   sentier " + GenerateurForet.Chemin.Count + " pas");
            sb.AppendLine();

            sb.AppendLine(RecalerLesConteneurs());
            sb.AppendLine(PlacerLeJoueur());
            sb.AppendLine(PlacerLesPnj());
            sb.AppendLine(PlacerLesMobs());
            sb.AppendLine(PlacerLaCamera());
            sb.AppendLine(PlacerLeDeclencheurDArene());

            // On sauvegarde : un placement qu'on ne peut pas retrouver au prochain
            // chargement de la scene n'a pas eu lieu.
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
            sb.AppendLine();
            sb.AppendLine("scene sauvegardee.");

            return sb.ToString();
        }

        /// <summary>
        /// Remet les conteneurs de groupes a l'origine AVANT de placer leurs enfants.
        ///
        /// Les conteneurs « Mobs » et « PNJ » sont restes a (419 ; 288), la position de
        /// l'ancien monde. Si on se contentait de deplacer les enfants par leur position
        /// MONDIALE, chacun recevrait un decalage local de (-366 ; -246) — fonctionnel, mais
        /// illisible : ouvrir le conteneur dans l'inspecteur montrerait des coordonnees qui
        /// n'ont plus aucun rapport avec ce qu'on voit a l'ecran. On recale donc le parent
        /// d'abord, ce qui rend local et monde identiques, puis on place les enfants.
        /// </summary>
        static string RecalerLesConteneurs()
        {
            var sb = new StringBuilder();
            sb.AppendLine("conteneurs recales a l'origine :");

            foreach (string nom in new[] { "Mobs", "SlimeMob", "ChompMob", "Boss", "PNJ" })
            {
                var go = GameObject.Find(nom);
                if (go == null) continue;

                Vector3 avant = go.transform.position;
                if (avant == Vector3.zero) continue;

                go.transform.position = Vector3.zero;
                sb.AppendLine("  " + nom.PadRight(12) + " (" + F(avant.x) + ", " + F(avant.y) + ")  ->  (0, 0)");
            }

            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // Le joueur
        // ------------------------------------------------------------------

        /// <summary>
        /// Le joueur au CENTRE du camp. On vise le CENTRE DE LA CELLULE (x + 0,5) et non son
        /// coin : les prefabs du monde sont poses au centre de leur cellule, et un joueur
        /// pose sur un coin se retrouve visuellement decale d'un demi-carreau par rapport a
        /// tout ce qui l'entoure.
        /// </summary>
        static string PlacerLeJoueur()
        {
            var joueur = GameObject.Find("Player");
            if (joueur == null) return "ECHEC : « Player » introuvable.";

            Vector3 avant = joueur.transform.position;
            Vector3 cible = CentreDeCellule(GenerateurForet.Camp);

            joueur.transform.position = cible;

            return "joueur : (" + F(avant.x) + ", " + F(avant.y) + ")  ->  (" + F(cible.x) + ", " + F(cible.y)
                 + ")   centre du camp";
        }

        // ------------------------------------------------------------------
        // Les villageois
        // ------------------------------------------------------------------

        /// <summary>
        /// Les sept PNJ en ANNEAU dans le camp.
        ///
        /// Pourquoi un anneau et pas un semis au hasard : l'ecart entre deux villageois
        /// voisins se calcule, et il doit rester superieur a la somme de leurs rayons
        /// d'interaction. Sur un anneau de rayon 9 a sept points, deux voisins sont a
        /// 2 x 9 x sin(180/7) = 7,8 unites. Le plus grand rayon du groupe est celui du Sage
        /// (6,6) : 7,8 > 6,6, donc AUCUN chevauchement, meme avec lui.
        ///
        /// Ce n'est pas un detail cosmetique. <see cref="NpcDialogue.Talk"/> est appele par
        /// chaque PNJ dont le joueur est a portee ET qui voit la touche : deux zones qui se
        /// chevauchent, et c'est DEUX conversations qui s'ouvrent dans la meme frame, la
        /// derniere ecrasant la premiere. Le chevauchement n'est pas une gene, c'est un bug.
        /// </summary>
        static string PlacerLesPnj()
        {
            var groupe = GameObject.Find("PNJ");
            if (groupe == null) return "ECHEC : « PNJ » introuvable.";

            var pnj = new List<Transform>();
            foreach (Transform enfant in groupe.transform) pnj.Add(enfant);

            if (pnj.Count == 0) return "ECHEC : le groupe « PNJ » est vide.";

            Vector3 centre = CentreDeCellule(GenerateurForet.Camp);
            var occupes = PositionsDuCamp();

            var sb = new StringBuilder();
            int places = 0, deplaces = 0;

            for (int i = 0; i < pnj.Count; i++)
            {
                // On repart de l'angle droit et on avance tant que la place est prise par un
                // meuble : un villageois dans un puits serait un villageois introuvable.
                float angle = 360f / pnj.Count * i;
                Vector3 cible = centre;
                bool trouve = false;

                for (int essai = 0; essai < 24 && !trouve; essai++)
                {
                    float a = (angle + essai * 5f) * Mathf.Deg2Rad;
                    cible = centre + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * RAYON_VILLAGEOIS;

                    if (!EstOccupe(cible, 1.6f, occupes)) trouve = true;
                }

                Vector3 avant = pnj[i].position;
                pnj[i].position = cible;

                if (trouve) places++; else deplaces++;
                sb.AppendLine("  " + pnj[i].name.PadRight(16)
                            + " (" + F(avant.x) + ", " + F(avant.y) + ")  ->  (" + F(cible.x) + ", " + F(cible.y) + ")"
                            + (trouve ? "" : "   <<< AUCUNE PLACE LIBRE, pose au plus pres"));
            }

            sb.Insert(0, "villageois : " + places + " places sur " + pnj.Count + " au rayon " + F(RAYON_VILLAGEOIS)
                       + " (voisins a " + F(2f * RAYON_VILLAGEOIS * Mathf.Sin(Mathf.PI / pnj.Count))
                       + " unites, plus large que le rayon du Sage)\n");

            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // Les mobs
        // ------------------------------------------------------------------

        /// <summary>
        /// Six mobs par point de garde, les deux boss sur le dernier.
        ///
        /// La repartition par type n'est pas tiree au hasard : les slimes (MobBasic) sont les
        /// adversaires simples — ils poursuivent dans un rayon de 8 et s'arretent la — et les
        /// chomps (MobChomp) sont les agressifs, qui chargent sous 5 unites. On met donc les
        /// slimes en majorite au premier garde et les chomps en majorite aux suivants, ce qui
        /// donne une montee en difficulte au lieu d'un niveau plat.
        ///
        ///   8 slimes + 14 chomps + 2 boss = 24
        ///   garde 1 : 4 slimes + 2 chomps
        ///   garde 2 : 2 slimes + 4 chomps
        ///   garde 3 : 1 slime  + 5 chomps
        ///   garde 4 : 1 slime  + 3 chomps + 2 boss
        /// </summary>
        static string PlacerLesMobs()
        {
            var sb = new StringBuilder();

            var slimes = EnfantsDe("SlimeMob");
            var chomps = EnfantsDe("ChompMob");
            var boss = EnfantsDe("Boss");

            if (slimes.Count == 0 && chomps.Count == 0)
                return "ECHEC : aucun groupe de mobs trouve (SlimeMob / ChompMob).";

            sb.AppendLine("  trouves : " + slimes.Count + " slimes, " + chomps.Count + " chomps, "
                        + boss.Count + " boss");

            // La repartition, ecrite en clair plutot que calculee : une formule qui tombe
            // juste par accident est indebogable, alors qu'une table se relit et se corrige
            // a l'oeil. Chaque ligne dit combien de slimes et de chomps vont sur un garde.
            var plan = new[]
            {
                new { slimes = 4, chomps = 2 },   // garde 1
                new { slimes = 2, chomps = 4 },   // garde 2
                new { slimes = 1, chomps = 5 },   // garde 3
                new { slimes = 1, chomps = 3 },   // garde 4 (les deux boss s'y ajoutent)
            };

            // Deux compteurs, avances dans l'ordre : un mob ne peut pas etre place deux fois,
            // et un mob en trop reste la ou il est au lieu de disparaitre en silence.
            int prisSlime = 0, prisChomp = 0;
            var gardes = GenerateurForet.Gardes;

            for (int g = 0; g < gardes.Count && g < plan.Length; g++)
            {
                int poses = 0;

                // DEUX compteurs par garde, et c'est la correction d'un vrai bug : la
                // premiere version comparait un compteur GLOBAL (« combien de slimes sont
                // deja pris en tout ») a un quota PAR GARDE (« combien il en faut ici »).
                // Le test etait donc faux des le deuxieme garde — apres le premier,
                // prisSlime valait 4 et « 4 < 2 » ne pouvait plus jamais etre vrai. Le
                // rapport annoncait 9 mobs places sur 22, ce qui est exactement le genre de
                // chiffre qui doit alerter : un compte faux se verifie, il ne s'explique pas.
                int slimesIci = 0, chompsIci = 0;

                for (int j = 0; j < 6; j++)
                {
                    Transform mob = null;

                    // On alterne slime / chomp pour que les deux especes se melangent dans
                    // le groupe au lieu de former deux paquets distincts.
                    bool veuxUnSlime = j % 3 == 0;

                    if (veuxUnSlime && slimesIci < plan[g].slimes && prisSlime < slimes.Count)
                    { mob = slimes[prisSlime++]; slimesIci++; }
                    else if (chompsIci < plan[g].chomps && prisChomp < chomps.Count)
                    { mob = chomps[prisChomp++]; chompsIci++; }
                    else if (slimesIci < plan[g].slimes && prisSlime < slimes.Count)
                    { mob = slimes[prisSlime++]; slimesIci++; }

                    if (mob == null) continue;

                    mob.position = SurLeSentier(gardes[g], ECARTS[j], LATERAUX[j]);
                    poses++;
                }

                sb.AppendLine("  garde " + (g + 1) + " (" + gardes[g].x + ", " + gardes[g].y + ") : "
                            + poses + " mobs poses");

                // Les deux boss sur le DERNIER garde : c'est lui qui ouvre sur le village,
                // et le tutoriel se termine par un examen. Les poser au milieu du chemin en
                // ferait une rencontre comme les autres.
                if (g == gardes.Count - 1 || g == plan.Length - 1)
                {
                    for (int b = 0; b < boss.Count; b++)
                    {
                        // De part et d'autre du passage, pas empiles : deux boss au meme
                        // point se masqueraient l'un l'autre.
                        float lateral = b == 0 ? -3f : 3f;
                        boss[b].position = SurLeSentier(gardes[g], 0, lateral);
                        sb.AppendLine("      boss « " + boss[b].name + " » au dernier garde");
                    }
                }
            }

            sb.AppendLine("  consommes : " + prisSlime + " slimes, " + prisChomp + " chomps"
                        + (prisSlime < slimes.Count || prisChomp < chomps.Count
                           ? "   <<< IL EN RESTE : la repartition n'a pas tout pris" : ""));

            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // La camera et le declencheur d'arene
        // ------------------------------------------------------------------

        static string PlacerLaCamera()
        {
            var cam = Camera.main;
            if (cam == null) return "camera : ECHEC (Camera.main introuvable).";

            var joueur = GameObject.Find("Player");
            if (joueur == null) return "camera : ECHEC (Player introuvable).";

            Vector3 avant = cam.transform.position;
            Vector3 cible = joueur.transform.position;

            // On garde le decalage en Z : une camera orthographique a 0 sur le plan du decor
            // affiche le vide, et le reglage d'origine est -10.
            cible.z = avant.z;

            cam.transform.position = cible;

            return "camera : (" + F(avant.x) + ", " + F(avant.y) + ")  ->  (" + F(cible.x) + ", " + F(cible.y) + ")";
        }

        /// <summary>
        /// Le declencheur d'arene, au dernier point de garde.
        ///
        /// Il est deplace et non recree : c'est lui qui lance la musique de combat et qui
        /// conditionne la victoire (voir BossManager). Laisse a (470 ; 392), il n'aurait plus
        /// jamais rien declenche — et un declencheur qu'on ne peut pas atteindre ne se voit
        /// pas, il rend simplement la scene invaincable.
        /// </summary>
        static string PlacerLeDeclencheurDArene()
        {
            var declencheur = GameObject.Find("ArenaTrigger");
            if (declencheur == null) return "arene : aucun objet « ArenaTrigger » dans la scene.";

            Vector3 avant = declencheur.transform.position;
            Vector3 cible = CentreDeCellule(GenerateurForet.Gardes[GenerateurForet.Gardes.Count - 1]);
            cible.z = avant.z;

            declencheur.transform.position = cible;

            return "arene (« ArenaTrigger ») : (" + F(avant.x) + ", " + F(avant.y) + ")  ->  ("
                 + F(cible.x) + ", " + F(cible.y) + ")   dernier point de garde, avec les boss";
        }

        // ------------------------------------------------------------------
        // Outils
        // ------------------------------------------------------------------

        static Vector3 CentreDeCellule(Vector2Int cellule)
        {
            return new Vector3(cellule.x + 0.5f, cellule.y + 0.5f, 0f);
        }

        /// <summary>
        /// Un point du sentier, decale lateralement. Le decalage lateral est PERPENDICULAIRE
        /// au sens de marche, calcule sur les deux pas voisins : le sentier serpente, et un
        /// decalage fixe en X mettrait les mobs dans les arbres des que le chemin part vers
        /// l'est.
        /// </summary>
        static Vector3 SurLeSentier(Vector2Int garde, int ecart, float lateral)
        {
            List<Vector2Int> chemin = GenerateurForet.Chemin;
            if (chemin.Count == 0) return CentreDeCellule(garde);

            int i = chemin.IndexOf(garde);
            if (i < 0) i = chemin.Count / 2;

            int cible = Mathf.Clamp(i + ecart, 0, chemin.Count - 1);
            Vector2Int a = chemin[Mathf.Max(0, cible - 1)];
            Vector2Int b = chemin[Mathf.Min(chemin.Count - 1, cible + 1)];

            Vector2 dir = ((Vector2)(b - a));
            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.up;
            dir.Normalize();

            Vector2 perp = new Vector2(-dir.y, dir.x);
            Vector3 p = CentreDeCellule(chemin[cible]) + (Vector3)(perp * lateral);

            return p;
        }

        /// <summary>Les positions des elements du camp, pour ne pas poser un villageois dedans.</summary>
        static List<Vector3> PositionsDuCamp()
        {
            var liste = new List<Vector3>();

            var camp = GameObject.Find("Camp_Enceinte");
            if (camp == null) return liste;

            foreach (var t in camp.GetComponentsInChildren<Transform>(true))
                liste.Add(t.position);

            return liste;
        }

        static bool EstOccupe(Vector3 p, float rayon, List<Vector3> occupes)
        {
            foreach (var o in occupes)
                if ((o - p).sqrMagnitude < rayon * rayon) return true;
            return false;
        }

        static List<Transform> EnfantsDe(string nom)
        {
            var liste = new List<Transform>();
            var go = GameObject.Find(nom);
            if (go == null) return liste;

            foreach (Transform enfant in go.transform) liste.Add(enfant);
            return liste;
        }

        static string F(float v)
        {
            return v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        }

        [MenuItem("Caution Anomaly/14. Placer le monde dans la carte")]
        public static void Menu()
        {
            Debug.Log(PlacerTout());
        }
    }
}
