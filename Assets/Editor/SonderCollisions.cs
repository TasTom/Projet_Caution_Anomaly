using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : QUI BLOQUE QUOI, ET SUR QUELLE COUCHE.
    ///
    /// Le projet a une particularite qui rend cette sonde indispensable : la matrice de
    /// collision de `Physics2DSettings.asset` est **entierement a 1**. Autrement dit, tout
    /// entre en collision avec tout, et le tri ne se fait QUE par les `ExcludeLayers` poses
    /// collider par collider (CLAUDE.md §3).
    ///
    /// Consequence : « pourquoi le joueur traverse-t-il ceci ? » ne se repond pas en lisant
    /// la matrice — elle autorise tout. Cela se repond en lisant, pour chaque collider
    /// concerne, trois choses que cette sonde affiche cote a cote :
    ///
    ///   - son LAYER physique (le seul qui compte pour la physique ; les couches de TRI,
    ///     comme « Mur » ou « Props », sont un sujet entierement different) ;
    ///   - son `excludeLayers`, qui est le vrai filtre du projet ;
    ///   - son `enabled`, un collider desactive etant rigoureusement equivalent a un
    ///     collider absent — c'est le cas des buissons depuis le 2026-09-25.
    ///
    /// Confondre layer de TRI et layer PHYSIQUE est l'erreur naturelle ici : les deux
    /// s'appellent « Mur » dans les discussions, et seul l'un des deux decide des collisions.
    /// </summary>
    public static class SonderCollisions
    {
        public static string Rapport()
        {
            var sb = new StringBuilder();

            sb.AppendLine("=== COLLIDERS DU JOUEUR ===");
            var joueur = GameObject.FindGameObjectWithTag("Player");
            if (joueur == null) sb.AppendLine("  « Player » introuvable (tag).");
            else
            {
                sb.AppendLine("  objet « " + joueur.name + " »  layer " + Decrire(joueur.layer));
                foreach (var c in joueur.GetComponentsInChildren<Collider2D>(true))
                    DecrireCollider(sb, c, "    ");
            }

            sb.AppendLine();
            sb.AppendLine("=== COLLIDERS DE LA FORET (echantillon) ===");
            var foret = GameObject.Find("Foret_Arbres");
            if (foret == null) sb.AppendLine("  « Foret_Arbres » introuvable.");
            else
            {
                // Repartition par layer : c'est la question qui compte, et un total ne la
                // donne pas — 1 900 colliders sur un layer et 3 sur un autre se lisent
                // pareil dans un total.
                var parLayer = new Dictionary<int, int>();
                var parEtat = new Dictionary<string, int>();
                int total = 0;

                foreach (var c in foret.GetComponentsInChildren<Collider2D>(true))
                {
                    total++;
                    if (!parLayer.ContainsKey(c.gameObject.layer)) parLayer[c.gameObject.layer] = 0;
                    parLayer[c.gameObject.layer]++;

                    string cle = c.GetType().Name + (c.enabled ? " ACTIF" : " desactive");
                    if (!parEtat.ContainsKey(cle)) parEtat[cle] = 0;
                    parEtat[cle]++;
                }

                sb.AppendLine("  total : " + total);
                sb.AppendLine();
                sb.AppendLine("  par layer physique :");
                foreach (var kv in parLayer)
                    sb.AppendLine("    layer " + kv.Key + " (" + Decrire(kv.Key) + ") : " + kv.Value);
                sb.AppendLine();
                sb.AppendLine("  par type et etat :");
                foreach (var kv in parEtat)
                    sb.AppendLine("    " + kv.Key.PadRight(28) + " : " + kv.Value);

                // Un exemple detaille : la taille du collider est ce qui decide si la foret
                // bloque ou non, et elle ne se devine pas depuis un compte.
                sb.AppendLine();
                sb.AppendLine("  exemple :");
                int vus = 0;
                foreach (Transform enfant in foret.transform)
                {
                    var c = enfant.GetComponent<Collider2D>();
                    if (c == null) continue;
                    sb.AppendLine("    « " + enfant.name + " »");
                    DecrireCollider(sb, c, "      ");
                    if (++vus >= 3) break;
                }
            }

            sb.AppendLine();
            sb.AppendLine("=== COLLIDERS DU CAMP (temoin) ===");
            var camp = GameObject.Find("Camp_Enceinte");
            if (camp != null)
            {
                var parLayer = new Dictionary<int, int>();
                foreach (var c in camp.GetComponentsInChildren<Collider2D>(true))
                {
                    if (!parLayer.ContainsKey(c.gameObject.layer)) parLayer[c.gameObject.layer] = 0;
                    parLayer[c.gameObject.layer]++;
                }
                foreach (var kv in parLayer)
                    sb.AppendLine("  layer " + kv.Key + " (" + Decrire(kv.Key) + ") : " + kv.Value);
            }
            else sb.AppendLine("  « Camp_Enceinte » introuvable.");

            return sb.ToString();
        }

        /// <summary>
        /// L'etat de la collision de la foret, et l'etat REEL du composite.
        ///
        /// Pourquoi cette sonde separee, et pourquoi elle insiste sur la geometrie : la
        /// premiere pose a rendu « 7010 cellules » puis « 0 contour », ce qui ressemble a un
        /// echec. Ca n'en est peut-etre pas un.
        ///
        /// `TilemapCollider2D` ne construit pas sa geometrie a l'instant ou on ecrit une
        /// tuile : il la met en file et la reconstruit en fin de frame. Or un `eval` du CLI
        /// s'execute ENTRE deux frames — aucune frame ne passe pendant l'appel. Le composite
        /// interroge donc des formes qui n'existent pas encore, et rend zero.
        ///
        /// La regle : apres une ecriture, on RELIT — et si la relecture est vide, on se
        /// demande d'abord si on a laisse le temps passer, avant de conclure que le code ne
        /// marche pas.
        /// </summary>
        public static string CollisionForet()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== COLLISION DE LA FORET ===");

            GameObject cible = null;
            foreach (var racine in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (var tm in racine.GetComponentsInChildren<Tilemap>(true))
                    if (tm.name == "Foret_Collision") { cible = tm.gameObject; break; }
                if (cible != null) break;
            }

            if (cible == null)
            {
                sb.AppendLine("  « Foret_Collision » introuvable. Lancer PoserLaForet.ReposerLesArbres().");
                return sb.ToString();
            }

            sb.AppendLine("  objet   : " + cible.name + "   layer " + Decrire(cible.layer)
                        + "   actif " + cible.activeInHierarchy);

            Transform parent = cible.transform.parent;
            sb.AppendLine("  parent  : " + (parent == null ? "(racine de scene)" : parent.name)
                        + "   position " + cible.transform.position);

            var tilemap = cible.GetComponent<Tilemap>();
            if (tilemap != null)
                sb.AppendLine("  tuiles  : " + tilemap.GetUsedTilesCount());

            var rendu = cible.GetComponent<TilemapRenderer>();
            sb.AppendLine("  rendu   : " + (rendu == null ? "ABSENT" : (rendu.enabled ? "actif" : "desactive")));

            var corps = cible.GetComponent<Rigidbody2D>();
            sb.AppendLine("  corps   : " + (corps == null ? "ABSENT (le composite ne peut pas fonctionner)"
                                                        : corps.bodyType.ToString()));

            var collision = cible.GetComponent<TilemapCollider2D>();
            sb.AppendLine("  TilemapCollider2D : " + (collision == null ? "ABSENT"
                        : (collision.enabled ? "actif" : "desactive")
                          + "   usedByComposite " + collision.usedByComposite));

            var composite = cible.GetComponent<CompositeCollider2D>();
            if (composite == null) { sb.AppendLine("  CompositeCollider2D : ABSENT"); return sb.ToString(); }

            sb.AppendLine("  CompositeCollider2D : " + (composite.enabled ? "actif" : "desactive")
                        + "   type " + composite.geometryType);

            // La relecture qui compte : on force la reconstruction PUIS on lit.
            int avant = composite.pathCount;
            composite.GenerateGeometry();
            int apres = composite.pathCount;

            sb.AppendLine("  contours : " + avant + " avant regeneration, " + apres + " apres");
            sb.AppendLine("  bornes   : " + composite.bounds.min + "  ->  " + composite.bounds.max
                        + "   (taille " + N(composite.bounds.size.x) + " x " + N(composite.bounds.size.y) + " u)");

            if (apres == 0)
            {
                sb.AppendLine();
                sb.AppendLine("  DIAGNOSTIC : aucune geometrie. Verifier dans l'ordre :");
                sb.AppendLine("    1. le corps est-il Static ?              -> " + (corps != null));
                sb.AppendLine("    2. la tilemap porte-t-elle des tuiles ?  -> "
                            + (tilemap != null ? tilemap.GetUsedTilesCount().ToString() : "non"));
                sb.AppendLine("    3. usedByComposite est-il a vrai ?       -> "
                            + (collision != null && collision.usedByComposite));
                sb.AppendLine("    4. une frame est-elle passee depuis l'ecriture ?");
                sb.AppendLine("       (un eval du CLI s'execute ENTRE deux frames : relancer cet");
                sb.AppendLine("        appel une seconde fois avant de conclure a un echec)");
            }

            return sb.ToString();
        }

        /// <summary>
        /// LE test d'etancheite : chaque cellule que le plan declare infranchissable est-elle
        /// reellement couverte par un collider, et chaque cellule marchable est-elle
        /// reellement libre ?
        ///
        /// Pourquoi les DEUX moities, et pourquoi c'est le seul test qui vaille.
        ///
        /// Verifier que les cellules `Mur` sont couvertes ne suffit pas : un collider pose
        /// sur la carte ENTIERE passerait ce test avec 100 % de reussite, et le jeu serait
        /// injouable — le joueur serait scelle dans le camp. Il faut donc aussi verifier que
        /// les cellules d'herbe sont LIBRES, et c'est la seconde moitie qui donne son sens a
        /// la premiere.
        ///
        /// C'est la meme lecon que le banc de l'Input System : « le clic sur le HUD
        /// n'attaque pas » ne prouvait rien sans « le clic dans le monde attaque ». Un test
        /// qui ne peut pas echouer ne prouve rien.
        ///
        /// Le test se fait a l'ECHANTILLONNAGE (pas sur les 22 500 cellules) pour rester
        /// rapide, mais il est deterministe : on avance d'un pas fixe, donc deux executions
        /// testent exactement les memes cellules.
        ///
        /// A LANCER EN MODE PLAY. Hors Play, la geometrie du composite n'existe pas — Unity
        /// ne simule pas la physique en editeur — et le test rendrait 0 % partout, ce qui
        /// ressemblerait a un echec total du code.
        /// </summary>
        public static string TesterLEtanchete()
        {
            var sb = new StringBuilder();

            GenerateurForet.Cellule[,] plan = GenerateurForet.GenererLePlan();
            int taille = GenerateurForet.TAILLE;

            // Le masque du layer 20 seul : on ne veut pas compter le joueur, les mobs ou le
            // camp comme « couverture ». C'est precisement le layer du decor solide de la
            // foret qu'on interroge.
            int masque = 1 << 20;

            int murTestes = 0, murCouverts = 0;
            int herbeTestes = 0, herbeCouverts = 0;
            var trous = new List<string>();
            var bouchons = new List<string>();

            // Pas de 7 : un diviseur premier de TAILLE ? Non, 150 n'est pas premier, mais un
            // pas impair parcourt les deux parites de x et y, ce qui evite de ne tester que
            // les cellules d'une seule parite.
            const int PAS = 7;

            for (int x = 0; x < taille; x += PAS)
                for (int y = 0; y < taille; y += PAS)
                {
                    bool estMur = plan[x, y].nature == GenerateurForet.Nature.Mur;

                    // Centre de la cellule, en coordonnees monde — meme convention que la
                    // pose des arbres (x + 0.5).
                    var point = new Vector2(x + 0.5f, y + 0.5f);
                    bool couvert = Physics2D.OverlapPoint(point, masque) != null;

                    if (estMur)
                    {
                        murTestes++;
                        if (couvert) murCouverts++;
                        else if (trous.Count < 8) trous.Add("(" + x + " ; " + y + ")");
                    }
                    else
                    {
                        herbeTestes++;
                        if (couvert)
                        {
                            herbeCouverts++;
                            if (bouchons.Count < 8) bouchons.Add("(" + x + " ; " + y + ")");
                        }
                    }
                }

            sb.AppendLine("=== ETANCHEITE DU MASQUE (echantillon, pas " + PAS + ") ===");
            sb.AppendLine();
            sb.AppendLine("  CELLULES MUR   : " + murCouverts + " / " + murTestes + " couvertes"
                        + Pourcent(murCouverts, murTestes) + "   (attendu : 100 %)");
            sb.AppendLine("  CELLULES HERBE : " + herbeCouverts + " / " + herbeTestes + " couvertes"
                        + Pourcent(herbeCouverts, herbeTestes) + "   (attendu : 0 %)");
            sb.AppendLine();

            if (trous.Count > 0)
            {
                sb.AppendLine("  TROUS dans le masque (le joueur peut passer) :");
                foreach (string t in trous) sb.AppendLine("    " + t);
                sb.AppendLine("    ... et " + (murTestes - murCouverts - trous.Count) + " autre(s)");
            }
            else if (murTestes > 0)
            {
                sb.AppendLine("  Aucun trou : le masque est etanche sur l'echantillon.");
            }

            if (bouchons.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("  BOUCHONS (cellules marchables bloquees — le joueur y serait coince) :");
                foreach (string b in bouchons) sb.AppendLine("    " + b);
                sb.AppendLine("    ... et " + (herbeTestes - herbeCouverts - bouchons.Count) + " autre(s)");
            }
            else if (herbeTestes > 0)
            {
                sb.AppendLine("  Aucun bouchon : les cellules marchables sont libres.");
            }

            return sb.ToString();
        }

        static string Pourcent(int n, int total)
        {
            if (total <= 0) return "";
            return "   (" + (100f * n / total).ToString("0.0",
                System.Globalization.CultureInfo.InvariantCulture) + " %)";
        }

        static void DecrireCollider(StringBuilder sb, Collider2D c, string indent)
        {
            sb.AppendLine(indent + c.GetType().Name
                        + "  layer " + Decrire(c.gameObject.layer)
                        + "  " + (c.enabled ? "ACTIF" : "DESACTIVE")
                        + "  offset " + c.offset
                        + "  taille " + Taille(c));
            sb.AppendLine(indent + "  excludeLayers " + (int)c.excludeLayers.value
                        + "   forceReceiveLayers " + (int)c.forceReceiveLayers.value);
        }

        /// <summary>
        /// La taille monde d'un collider. On passe par `bounds` pour les formes qui n'ont
        /// pas de « size » (CircleCollider2D, PolygonCollider2D) : un type par cas serait
        /// une liste a maintenir, alors que les bornes marchent pour tous.
        /// </summary>
        static string Taille(Collider2D c)
        {
            Vector3 t = c.bounds.size;
            return "(" + N(t.x) + " x " + N(t.y) + " u)";
        }

        static string Decrire(int layer)
        {
            string nom = LayerMask.LayerToName(layer);
            if (string.IsNullOrEmpty(nom)) nom = "(sans nom)";
            return layer + " " + nom;
        }

        static string N(float f)
        {
            return f.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
