using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : LES ARBRES SONT-ILS A L'ENDROIT ?
    ///
    /// Historique de la question, et c'est lui qui justifie ce fichier.
    ///
    /// Une capture du massif a montre des arbres « a l'envers ». Le reflexe serait de lire
    /// la rotation serialisee des objets, de constater qu'elle vaut 90/180/270, et de
    /// conclure « rotation fautive ». Ce serait confondre la cause et le symptome, et rater
    /// la seule mesure qui compte.
    ///
    /// Une rotation de 180 degres n'est pas un defaut en soi : sur un objet centre, elle est
    /// invisible. Elle ne devient un defaut qu'a cause d'une propriete GEOMETRIQUE du
    /// prefab, et c'est cette propriete qu'il faut nommer.
    ///
    /// Mesure sur « PF Props Tree T1.prefab » (lue dans le YAML, pas supposee) :
    ///
    ///     PF Props Tree T1        position (0, 0)          BoxCollider2D offset (0.0095, 0.1205)
    ///     |- Upper   canopee      position (-0.048, 1.9677) SpriteRenderer
    ///     |- Lower   tronc        position (-0.048, 0)      SpriteRenderer
    ///     |- Shadow  ombre        position ( 0.124, 0.027)  SpriteRenderer
    ///
    /// Le pivot du prefab est donc au PIED de l'arbre, et la canopee est a +1,97 unites en
    /// Y local. Les trois enfants sont des TRANSFORMS SEPARES, pas des pixels d'un seul
    /// sprite : les tourner autour de la racine deplace chacun d'eux sur un cercle de
    /// rayon ~2 unites.
    ///
    /// D'ou trois consequences, toutes mesurees et non supposees :
    ///
    ///   1. a 180 degres, la canopee passe SOUS le pied -> l'arbre est renverse ;
    ///   2. a 90/270 degres, l'arbre est couche et l'ombre part sur le cote ;
    ///   3. le BoxCollider2D (offset 0.0095, 0.1205) tourne AUSSI, donc la zone de
    ///      collision cesse de correspondre a l'empreinte du tronc — le joueur bute sur
    ///      du vide a cote du tronc et traverse sous l'arbre.
    ///
    /// Ce que la sonde mesure n'est donc pas la rotation, c'est le SYMPTOME : pour chaque
    /// arbre, l'ecart vertical entre l'origine du GameObject (le pied) et le sommet des
    /// pixels reellement dessines. Un arbre a l'endroit a son sommet a environ +2 unites
    /// au-dessus du pied ; un arbre renverse a son sommet SOUS le pied.
    ///
    /// « Il y a des arbres a l'envers » est une impression de capture. Ce fichier en fait
    /// un compte, et c'est le compte qui permet de dire si la correction a pris.
    /// </summary>
    public static class SonderOrientation
    {
        /// <summary>Racine des arbres poses (voir PoserLaForet).</summary>
        const string RACINE_FORET = "Foret_Arbres";

        /// <summary>Racine du camp — meme question, pour verifier qu'elle n'a pas le defaut.</summary>
        const string RACINE_CAMP = "Camp_Enceinte";

        /// <summary>
        /// Sous cette hauteur de canopee, l'arbre est renverse. La canopee d'un arbre du
        /// pack monte a ~1,97 u ; zero voudrait dire « canopee au niveau du pied », et une
        /// valeur negative « canopee sous le pied ». Le seuil de 0,5 laisse passer les
        /// buissons bas et les variations d'echelle, il n'arrete que le vrai renversement.
        /// </summary>
        const float SEUIL_RENVERSE = 0.5f;

        public static string Rapport()
        {
            var sb = new StringBuilder();

            var foret = GameObject.Find(RACINE_FORET);
            if (foret == null)
            {
                sb.AppendLine("ECHEC : racine « " + RACINE_FORET + " » introuvable dans la scene.");
                sb.AppendLine("        Lancer d'abord PoserLaForet.PoserTout().");
                return sb.ToString();
            }

            sb.AppendLine("=== FORET : " + foret.transform.childCount + " objets sous « " + RACINE_FORET + " » ===");
            sb.AppendLine();

            // La repartition des rotations, par quart de tour. C'est la mesure qui dit si le
            // generateur tourne les arbres — independamment de ce que ca produit.
            int[] quarts = new int[4];

            int arbres = 0, buissons = 0, renverses = 0;
            float sommeSommet = 0f;
            int mesures = 0;

            // Les cas fautifs, detailles. On n'affiche pas 1 500 lignes : on affiche la
            // liste des renverses tant qu'elle tient, et un compte au-dela.
            var renversesDetail = new List<string>();
            var deboutDetail = new List<string>();

            foreach (Transform enfant in foret.transform)
            {
                int quart = QuartDeTour(enfant.localEulerAngles.z);
                quarts[quart]++;

                bool estArbre = enfant.name.StartsWith("PF Props Tree");
                if (!estArbre) { buissons++; continue; }
                arbres++;

                Bounds? boite = BoiteDessinee(enfant);
                if (!boite.HasValue) continue;

                float sommet = boite.Value.max.y - enfant.position.y;
                float pied = boite.Value.min.y - enfant.position.y;

                sommeSommet += sommet;
                mesures++;

                string ligne = "  " + enfant.name.PadRight(17)
                             + " rotZ " + Mathf.RoundToInt(enfant.localEulerAngles.z).ToString().PadLeft(3)
                             + "   sommet " + F(sommet)
                             + "   bas " + F(pied)
                             + "   " + enfant.position.ToString();

                if (sommet < SEUIL_RENVERSE)
                {
                    renverses++;
                    if (renversesDetail.Count < 10) renversesDetail.Add(ligne);
                }
                else if (deboutDetail.Count < 3)
                {
                    deboutDetail.Add(ligne);
                }
            }

            sb.AppendLine("ARBRES  : " + arbres);
            sb.AppendLine("BUISSONS: " + buissons);
            sb.AppendLine();

            sb.AppendLine("--- REPARTITION DES ROTATIONS (quart de tour) ---");
            string[] noms = { "  0 deg", " 90 deg", "180 deg", "270 deg" };
            for (int i = 0; i < 4; i++)
                sb.AppendLine("  " + noms[i] + " : " + quarts[i].ToString().PadLeft(5)
                            + Pourcent(quarts[i], arbres + buissons));
            sb.AppendLine();

            sb.AppendLine("--- GEOMETRIE (ecart vertical entre le pied et les pixels dessines) ---");
            sb.AppendLine("  arbre a l'endroit : sommet ~ +2,00 u   |   arbre renverse : sommet sous le pied");
            sb.AppendLine("  sommet moyen : " + F(mesures == 0 ? 0f : sommeSommet / mesures)
                        + "     seuil de renversement : " + F(SEUIL_RENVERSE));
            sb.AppendLine("  ARBRES RENVERSES : " + renverses + " / " + arbres
                        + Pourcent(renverses, arbres));
            sb.AppendLine();

            sb.AppendLine("--- TEMOINS (arbres a l'endroit, 3 premiers) ---");
            foreach (string l in deboutDetail) sb.AppendLine(l);
            sb.AppendLine();

            sb.AppendLine("--- RENVERSES (10 premiers) ---");
            if (renversesDetail.Count == 0) sb.AppendLine("  aucun");
            foreach (string l in renversesDetail) sb.AppendLine(l);

            sb.AppendLine();
            sb.AppendLine(Camp());

            return sb.ToString();
        }

        /// <summary>
        /// Le camp, a titre de temoin. « PoserLeCamp » ne tourne PAS ses pieces (commentaire
        /// explicite dans PoserLaForet : une enceinte dont chaque bloc change d'orientation
        /// se lit comme un mur qui s'effondre). Cette section verifie que c'est bien le cas
        /// plutot que de le croire. Si elle remontait des rotations ici, la correction du
        /// generateur d'arbres ne suffirait pas.
        /// </summary>
        static string Camp()
        {
            var sb = new StringBuilder();

            var camp = GameObject.Find(RACINE_CAMP);
            if (camp == null) { sb.AppendLine("=== CAMP : racine « " + RACINE_CAMP + " » introuvable ==="); return sb.ToString(); }

            int total = 0, tournes = 0, renverses = 0;

            foreach (Transform enfant in camp.transform)
            {
                total++;
                if (QuartDeTour(enfant.localEulerAngles.z) != 0) tournes++;

                Bounds? boite = BoiteDessinee(enfant);
                if (!boite.HasValue) continue;

                float sommet = boite.Value.max.y - enfant.position.y;
                if (sommet < SEUIL_RENVERSE && enfant.name.StartsWith("PF Props Tree")) renverses++;
            }

            sb.AppendLine("=== CAMP : " + total + " objets sous « " + RACINE_CAMP + " » ===");
            sb.AppendLine("  pieces tournees : " + tournes + Pourcent(tournes, total) + "   (attendu : 0)");
            if (renverses > 0) sb.AppendLine("  ATTENTION : " + renverses + " arbre(s) renverse(s) dans le camp.");
            return sb.ToString();
        }

        /// <summary>
        /// Ce qui se trouve reellement autour d'un point : nom, position, echelle, rotation,
        /// couches de tri et liste des sprites, pour chaque objet a portee.
        ///
        /// Pourquoi cette sonde, et pourquoi ici. Apres la correction des rotations, la
        /// capture de verification montrait une silhouette pale et verticale au milieu des
        /// arbres — un tronc sans canopee, ou autre chose. La tentation est d'expliquer :
        /// « c'est surement un buisson », « c'est surement une souche du pack ». Ce serait
        /// refaire l'erreur qui a deja coute deux sessions a ce projet : une capture dit
        /// « il y a une forme bizarre ici », elle ne dit pas CE QUE C'EST.
        ///
        /// Cette methode descend donc d'un cran et rend la seule chose qui tranche : la
        /// liste des objets presents, avec leurs composants. Le nom du prefab nomme
        /// l'espece, la liste des sprites dit si la canopee est manquante ou si l'objet
        /// n'en a jamais eu.
        /// </summary>
        public static string AutourDe(float cx, float cy, float rayon)
        {
            var sb = new StringBuilder();
            var centre = new Vector2(cx, cy);

            sb.AppendLine("=== OBJETS A MOINS DE " + F(rayon) + " u DE (" + F(cx) + " ; " + F(cy) + ") ===");

            var racines = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            int trouves = 0;

            foreach (var racine in racines)
            {
                // On ne descend pas dans la racine du decor : elle porte 7 000 objets et
                // aucun arbre. Les objets qui nous interessent sont a la racine de scene.
                foreach (Transform enfant in racine.transform)
                {
                    if (Vector2.Distance(enfant.position, centre) > rayon) continue;

                    trouves++;
                    sb.AppendLine();
                    sb.AppendLine("  « " + enfant.name + " »   racine=" + racine.name);
                    sb.AppendLine("    position " + enfant.position + "   echelle " + enfant.localScale
                                + "   rotZ " + F(enfant.localEulerAngles.z));

                    foreach (var r in enfant.GetComponentsInChildren<SpriteRenderer>(true))
                        sb.AppendLine("    sprite « " + r.gameObject.name + " »  "
                                    + (r.sprite == null ? "AUCUN" : r.sprite.name)
                                    + "   couche " + r.sortingLayerName + " ordre " + r.sortingOrder
                                    + "   flipX " + r.flipX
                                    + "   actif " + r.gameObject.activeInHierarchy);
                }
            }

            sb.AppendLine();
            sb.AppendLine("objets trouves : " + trouves);
            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // Outils de mesure
        // ------------------------------------------------------------------

        /// <summary>
        /// Le poids de la scene, racine par racine : nombre de GameObjects et de sprites.
        ///
        /// Pourquoi cette question est de premier ordre ici : la cible de build est WebGL,
        /// ou chaque GameObject coute en memoire et en temps de chargement. La foret est le
        /// poste principal, et de loin.
        ///
        /// Le compte se fait sur les descendants RECURSIFS. S'arreter aux enfants directs
        /// donnerait 5 723, un chiffre qui ne veut rien dire pour un budget memoire : un
        /// arbre est une racine et trois enfants, et ce sont les quatre qui coutent. C'est
        /// cette confusion qui avait fait annoncer « +950 objets » pour un passage de
        /// densite qui en ajoute en realite pres de 10 000.
        /// </summary>
        public static string Poids()
        {
            var sb = new StringBuilder();

            var racines = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            int totalObjets = 0, totalSprites = 0;

            sb.AppendLine("=== POIDS DE LA SCENE « "
                        + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " » ===");
            sb.AppendLine();

            // On trie par poids decroissant : c'est le poste le plus lourd qu'on veut voir
            // en premier, pas le premier par ordre alphabetique.
            var lignes = new List<string[]>();

            foreach (var racine in racines)
            {
                int objets = racine.GetComponentsInChildren<Transform>(true).Length;
                int sprites = racine.GetComponentsInChildren<SpriteRenderer>(true).Length;

                totalObjets += objets;
                totalSprites += sprites;

                lignes.Add(new[] { racine.name, objets.ToString(), sprites.ToString() });
            }

            lignes.Sort((a, b) => int.Parse(b[1]).CompareTo(int.Parse(a[1])));

            foreach (var l in lignes)
                sb.AppendLine("  " + l[0].PadRight(26) + " objets " + l[1].PadLeft(7)
                            + "   sprites " + l[2].PadLeft(7));

            sb.AppendLine();
            sb.AppendLine("  TOTAL objets  : " + totalObjets);
            sb.AppendLine("  TOTAL sprites : " + totalSprites);
            return sb.ToString();
        }

        /// <summary>
        /// La boite dessinee : l'union des boites monde de tous les SpriteRenderer de
        /// l'objet, enfants compris. C'est la seule mesure qui decrit ce que l'oeil voit —
        /// les positions locales des enfants ne disent rien tant qu'on ne les additionne pas.
        ///
        /// On passe par les BOUNDS du renderer et non par la position du transform : le
        /// bounds tient compte du scale, du pivot du sprite et des enfants actifs, donc il
        /// decrit reellement les pixels. C'est ce qui permet a la mesure de rester vraie
        /// meme si quelqu'un change le prefab, l'echelle ou les offsets.
        /// </summary>
        static Bounds? BoiteDessinee(Transform objet)
        {
            var rendus = objet.GetComponentsInChildren<SpriteRenderer>(true);
            if (rendus.Length == 0) return null;

            bool premier = true;
            Bounds union = default(Bounds);

            foreach (var r in rendus)
            {
                if (r == null || r.sprite == null) continue;
                if (premier) { union = r.bounds; premier = false; }
                else union.Encapsulate(r.bounds);
            }

            return premier ? (Bounds?)null : union;
        }

        /// <summary>
        /// Le quart de tour d'un angle. On passe par Mathf.Repeat parce qu'un angle
        /// serialise vaut 359,99999 aussi souvent que 0 : comparer a zero en dur laisserait
        /// passer un arbre non tourne pour un arbre tourne.
        /// </summary>
        static int QuartDeTour(float z)
        {
            return (Mathf.RoundToInt(Mathf.Repeat(z, 360f)) / 90) % 4;
        }

        static string Pourcent(int n, int total)
        {
            if (total <= 0) return "";
            return "   (" + (100f * n / total).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " %)";
        }

        static string F(float v)
        {
            return v.ToString("+0.00;-0.00; 0.00", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
