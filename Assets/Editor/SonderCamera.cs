using System.Text;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : QUE VOIT LA CAMERA, ET EST-CE QUE CA SUIT ?
    ///
    /// Deux questions en une, et la seconde est la plus grave.
    ///
    /// 1. LE CADRAGE. `orthographicSize` est la demi-hauteur visible EN UNITES MONDE.
    ///    Une cellule de tilemap vaut 1 unite (memes coordonnees que le monde), donc la
    ///    hauteur visible en cellules vaut exactement 2 x orthographicSize. La largeur suit
    ///    le rapport d'ecran : largeur = hauteur x aspect.
    ///
    ///    Ce qui compte n'est pas le nombre de tuiles mais ce qu'il implique pour le JEU :
    ///    un mob qui aggro hors champ frappe un joueur qui ne pouvait pas le voir. D'ou
    ///    l'affichage compare des rayons de detection des mobs — un cadrage se choisit
    ///    contre ces nombres, pas contre une impression.
    ///
    /// 2. LE SUIVI. La camera doit rester centree sur le joueur. Cette sonde le mesure au
    ///    lieu de le supposer : elle donne la distance entre la camera et le joueur, et
    ///    elle dit si un composant de suivi est present sur la camera.
    ///
    /// Le pixel perfect est verifie aussi, parce qu'il commande le cadrage : en pixel art,
    /// une taille orthographique qui n'est pas un multiple entier de 1/(2 x PPU) fait
    /// scintiller les sprites au moindre deplacement (le « shimmering »). C'est la raison
    /// pour laquelle les valeurs ci-dessous tombent sur des fractions precises.
    /// </summary>
    public static class SonderCamera
    {
        public static string Rapport()
        {
            var sb = new StringBuilder();

            Camera cam = Camera.main;
            if (cam == null)
            {
                sb.AppendLine("ECHEC : aucune camera taguee MainCamera dans la scene active.");
                return sb.ToString();
            }

            sb.AppendLine("=== CAMERA ===");
            sb.AppendLine("  objet        : « " + cam.gameObject.name + " »");
            sb.AppendLine("  chemin       : " + Chemin(cam.transform));
            sb.AppendLine("  position     : " + V(cam.transform.position));
            sb.AppendLine("  ortho        : " + cam.orthographic + "   taille " + N(cam.orthographicSize));
            sb.AppendLine("  rect viewport: " + cam.rect);
            sb.AppendLine("  ecran        : " + cam.pixelWidth + " x " + cam.pixelHeight
                        + "   aspect " + N(cam.aspect));
            sb.AppendLine("  sortingMode  : " + cam.transparencySortMode + "  axe "
                        + cam.transparencySortAxis);

            // Ce qui est reellement visible, en unites monde donc en cellules.
            float hauteur = cam.orthographicSize * 2f;
            float largeur = hauteur * cam.aspect;
            sb.AppendLine();
            sb.AppendLine("=== CE QUI EST VISIBLE ===");
            sb.AppendLine("  hauteur : " + N(hauteur) + " u   (" + N(hauteur) + " cellules)");
            sb.AppendLine("  largeur : " + N(largeur) + " u   (" + N(largeur) + " cellules)");
            sb.AppendLine("  autour du centre : +-" + N(hauteur / 2f) + " u en vertical, +-"
                        + N(largeur / 2f) + " u en horizontal");

            sb.AppendLine();
            sb.AppendLine(PixelPerfect(cam));

            sb.AppendLine();
            sb.AppendLine(Suivi(cam));

            sb.AppendLine();
            sb.AppendLine(Composants(cam));

            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // Pixel perfect
        // ------------------------------------------------------------------

        /// <summary>
        /// Verifie que la taille orthographique tombe juste par rapport au PPU du joueur.
        ///
        /// Le calcul, et il est simple a retenir : pour que 1 pixel de sprite occupe N
        /// pixels a l'ecran, il faut orthographicSize = (hauteurEcran / 2) / (PPU x N).
        /// Toute autre valeur oblige le moteur a echantillonner les sprites entre deux
        /// pixels, ce qui produit des lignes qui sautent d'une frame a l'autre des que la
        /// camera bouge — le scintillement caracteristique du pixel art mal cadre.
        /// </summary>
        static string PixelPerfect(Camera cam)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== PIXEL PERFECT ===");

            // Le PPU du joueur est la reference du projet : c'est le sprite que l'oeil suit.
            var joueur = GameObject.Find("Player");
            float ppu = 0f;

            if (joueur != null)
            {
                foreach (var r in joueur.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (r.sprite == null) continue;
                    ppu = r.sprite.pixelsPerUnit;
                    sb.AppendLine("  sprite du joueur : « " + r.sprite.name + " »  "
                                + r.sprite.texture.width + "x" + r.sprite.texture.height
                                + " px   PPU " + N(ppu));
                    break;
                }
            }

            if (ppu <= 0f)
            {
                sb.AppendLine("  PPU du joueur introuvable — verification impossible.");
                return sb.ToString();
            }

            // Pour chaque zoom entier, la taille orthographique qui le realise.
            sb.AppendLine();
            sb.AppendLine("  zoom    orthoSize attendu   (ecran " + cam.pixelHeight + " px de haut)");

            float hauteur = cam.orthographicSize;
            int zoomLePlusProche = 0;
            float ecartLePlusFaible = float.MaxValue;

            for (int zoom = 1; zoom <= 6; zoom++)
            {
                float attendu = (cam.pixelHeight / 2f) / (ppu * zoom);
                float ecart = Mathf.Abs(attendu - hauteur);

                if (ecart < ecartLePlusFaible) { ecartLePlusFaible = ecart; zoomLePlusProche = zoom; }

                bool actuel = ecart < 0.0001f;
                sb.AppendLine("   x" + zoom + "     " + N(attendu)
                            + (actuel ? "   <== VALEUR ACTUELLE" : ""));
            }

            sb.AppendLine();
            if (ecartLePlusFaible < 0.0001f)
                sb.AppendLine("  VERDICT : la camera est PIXEL PERFECT (zoom x" + zoomLePlusProche
                            + " a " + cam.pixelHeight + " px).");
            else
                sb.AppendLine("  VERDICT : la valeur actuelle ne tombe sur aucun zoom entier."
                            + "   Le plus proche est x" + zoomLePlusProche
                            + " (ecart " + N(ecartLePlusFaible) + ") — scintillement probable.");

            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // Le suivi du joueur
        // ------------------------------------------------------------------

        /// <summary>
        /// La camera suit-elle le joueur ? On mesure l'ecart, on ne le suppose pas.
        ///
        /// Hors Play, l'ecart est normal : rien ne bouge encore. C'est en Play que la
        /// mesure a du sens — et c'est pour ca que ce rapport est fait pour etre lu deux
        /// fois, une avant et une pendant.
        /// </summary>
        static string Suivi(Camera cam)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== SUIVI DU JOUEUR ===");

            var joueur = GameObject.Find("Player");
            if (joueur == null)
            {
                sb.AppendLine("  objet « Player » introuvable dans la scene active.");
                return sb.ToString();
            }

            Vector2 pc = cam.transform.position;
            Vector2 pj = joueur.transform.position;
            float distance = Vector2.Distance(pc, pj);

            sb.AppendLine("  joueur a      : " + V(joueur.transform.position));
            sb.AppendLine("  camera a      : " + V(cam.transform.position));
            sb.AppendLine("  ECART         : " + N(distance) + " u");
            sb.AppendLine("  hors champ a  : " + N(Mathf.Max(0f, distance - cam.orthographicSize))
                        + " u du bord vertical");

            // Un composant de suivi est-il present ? On le cherche par son nom de type pour
            // ne dependre d'aucun namespace de pack tiers.
            foreach (var c in cam.GetComponents<MonoBehaviour>())
            {
                if (c == null) continue;
                string nom = c.GetType().Name;
                if (nom.IndexOf("Follow") < 0 && nom.IndexOf("Camera") < 0) continue;

                sb.AppendLine();
                sb.AppendLine("  composant de suivi : " + c.GetType().FullName);

                // Les champs utiles, lus par reflexion : target et lerpSpeed existent dans
                // le CameraFollow du pack, mais une autre implementation peut les nommer
                // autrement — d'ou la lecture tolerante qui n'echoue jamais.
                Champ(c, "target", sb);
                Champ(c, "lerpSpeed", sb);
                Champ(c, "smoothTime", sb);
                Champ(c, "offset", sb);
                Champ(c, "minX", sb);
                Champ(c, "maxX", sb);
            }

            return sb.ToString();
        }

        static void Champ(MonoBehaviour composant, string nom, StringBuilder sb)
        {
            var t = composant.GetType();
            var f = t.GetField(nom, System.Reflection.BindingFlags.Public
                                   | System.Reflection.BindingFlags.Instance);
            if (f == null) return;

            object valeur = f.GetValue(composant);
            string texte = valeur == null ? "AUCUNE (null)" : valeur.ToString();

            // Un Transform affiche son chemin : « Player » tout court ne dit pas si c'est
            // le bon objet quand la scene en contient plusieurs du meme nom.
            var tr = valeur as Transform;
            if (tr != null) texte = "« " + tr.name + " »  chemin " + Chemin(tr) + "  position " + V(tr.position);

            sb.AppendLine("    " + nom.PadRight(12) + " : " + texte);
        }

        // ------------------------------------------------------------------
        // Les composants de la camera, par leur nom
        // ------------------------------------------------------------------

        /// <summary>
        /// Liste les composants de la camera. On passe par le NOM DE TYPE et non par un
        /// `GetComponent&lt;PixelPerfectCamera&gt;` : ce composant vit dans deux packages
        /// differents selon que le projet est en URP ou non (com.unity.2d.pixel-perfect ou
        /// UnityEngine.Rendering.Universal). Nommer le type creerait une dependance a un
        /// package que le projet n'a peut-etre pas, et le fichier ne compilerait plus.
        /// </summary>
        static string Composants(Camera cam)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== COMPOSANTS DE LA CAMERA ===");

            foreach (var c in cam.GetComponents<Component>())
            {
                if (c == null) { sb.AppendLine("  (composant manquant — script supprime)"); continue; }

                string nomType = c.GetType().Name;
                sb.AppendLine("  " + c.GetType().FullName);

                // Les champs publics, par reflexion. C'est la seule facon d'atteindre les
                // reglages du PixelPerfectCamera sans nommer son type : `assetsPPU`,
                // `refResolutionX/Y` et consorts SONT le cadrage du jeu. La valeur
                // serialisee de `orthographicSize` (16) n'est qu'une valeur de repos — le
                // composant la reeccrit a chaque frame, et c'est pour ca qu'une mesure faite
                // hors Play ne dit rien du cadrage reel.
                AfficherLesChamps(c, sb, false);

                // Le PixelPerfectCamera declare ses reglages en PRIVE ([SerializeField]
                // sans propriete). Chercher ses champs en public ne rend donc rien du tout,
                // et c'est un piege en soi : un affichage vide se lit « pas de reglage »,
                // alors que le reglage existe et gouverne tout le cadrage.
                // On cible par NOM DE TYPE, pas par namespace : le composant vit dans
                // UnityEngine.U2D, au milieu des types du moteur — un filtre par namespace
                // l'exclurait avec tout le reste.
                if (nomType.IndexOf("PixelPerfect") >= 0)
                {
                    sb.AppendLine("      --- champs prives (les reglages du cadrage) ---");
                    AfficherLesChamps(c, sb, true);
                }
            }

            sb.AppendLine();
            sb.AppendLine("  render pipeline : "
                        + (UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline == null
                            ? "Built-in"
                            : UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline.name));

            return sb.ToString();
        }

        /// <summary>
        /// Affiche les champs d'un composant. `prives` decide si l'on descend chercher les
        /// champs non publics et les proprietes, ce qui est necessaire pour les composants
        /// du moteur qui ne publient rien.
        /// </summary>
        static void AfficherLesChamps(Component c, StringBuilder sb, bool prives)
        {
            const System.Reflection.BindingFlags PUBLIC =
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;

            const System.Reflection.BindingFlags TOUT =
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic
                | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly;

            var flags = prives ? TOUT : PUBLIC;

            foreach (var champ in c.GetType().GetFields(flags))
            {
                // En mode prive on ecarte le bruit du moteur (m_ObjectHideFlags, m_GameObject
                // et consorts) qui n'a rien a voir avec le cadrage.
                if (prives && champ.Name.StartsWith("m_") &&
                    champ.Name != "m_AssetsPPU" && champ.Name != "m_RefResolutionX" &&
                    champ.Name != "m_RefResolutionY" && champ.Name != "m_UpscaleRT" &&
                    champ.Name != "m_PixelSnapping" && champ.Name != "m_CropFrameX" &&
                    champ.Name != "m_CropFrameY" && champ.Name != "m_StretchFill")
                    continue;

                object v = null;
                try { v = champ.GetValue(c); } catch { continue; }
                sb.AppendLine("      " + champ.Name.PadRight(22) + " = "
                            + (v == null ? "null" : v.ToString()));
            }
        }

        // ------------------------------------------------------------------
        // Le cadrage vu depuis les bords de la carte
        // ------------------------------------------------------------------

        /// <summary>
        /// LA mesure qui decide du cadrage : quelle place les personnages occupent-ils a
        /// l'ecran ?
        ///
        /// Elle manquait, et son absence a failli faire trancher sur une impression. Un
        /// nombre de tuiles visibles ne dit rien en soi : « 30 x 17 tuiles » ne se juge
        /// qu'une fois rapporte a la taille du personnage. C'est ce rapport qui distingue un
        /// jeu lisible d'un jeu ou l'on ne suit pas son propre pion.
        ///
        /// Reperes du genre : Dead Cells tient son personnage autour de 1/8 a 1/12 de la
        /// hauteur d'ecran. En dessous, le personnage devient un point ; au-dessus, on perd
        /// la lecture du terrain et le jeu se transforme en duel rapproche.
        ///
        /// On mesure les BOUNDS et non les positions : c'est la seule valeur qui decrit les
        /// pixels reellement dessines, echelle du transform comprise. Un sprite de 160 px a
        /// PPU 32 vaut 5 unites a l'echelle 1 — et beaucoup moins si le transform est
        /// reduit, ce qui est justement le cas ici. Lire `pixelsPerUnit` seul donnerait un
        /// chiffre faux de cet ordre de grandeur.
        /// </summary>
        public static string Tailles()
        {
            var sb = new StringBuilder();

            Camera cam = Camera.main;
            if (cam == null) return "ECHEC : aucune MainCamera.";

            float hauteur = TailleEffective(cam) * 2f;
            float largeur = hauteur * cam.aspect;

            sb.AppendLine("=== PLACE DES PERSONNAGES A L'ECRAN ===");
            sb.AppendLine("  ortho serialise    : " + N(cam.orthographicSize)
                        + "   (valeur de repos, ecrasee par le PixelPerfectCamera)");
            sb.AppendLine("  ortho EFFECTIF     : " + N(TailleEffective(cam))
                        + "   <- ce que le joueur voit reellement");
            sb.AppendLine("  ecran de jeu reell : " + N(largeur) + " u x " + N(hauteur) + " u");
            sb.AppendLine();

            Mesurer(sb, "Player", hauteur, "JOUEUR");
            MesurerLesMobs(sb, hauteur);
            MesurerEnfant(sb, "PNJ", hauteur, 1, "PNJ");
            MesurerEnfant(sb, "Foret_Arbres", hauteur, 1, "ARBRE (repere de decor)");

            return sb.ToString();
        }

        /// <summary>
        /// La taille orthographique REELLE, celle que le PixelPerfectCamera impose.
        ///
        /// C'est le piege central de tout ce fichier. `Camera.orthographicSize` vaut 16 dans
        /// la scene SERIALISEE, et 8,4375 des qu'on passe en Play : le composant la reeccrit
        /// a chaque frame a partir de la resolution de reference.
        ///
        /// Une mesure prise hors Play sans ce calcul est donc fausse d'un facteur deux —
        /// et un facteur deux sur un cadrage, ce n'est pas une imprecision, c'est une autre
        /// decision de jeu. Le joueur passe de 1/11 a 1/21 de la hauteur d'ecran.
        ///
        /// La formule appliquee est celle du composant lui-meme : en mode « upscale render
        /// texture », la camera couvre exactement la resolution de reference, soit
        /// (refResolutionY / 2) / assetsPPU unites de demi-hauteur. On la recalcule ici
        /// plutot que de la lire, parce qu'un composant qui n'expose rien ne se lit pas.
        /// </summary>
        static float TailleEffective(Camera cam)
        {
            foreach (var c in cam.GetComponents<Component>())
            {
                if (c == null) continue;
                var t = c.GetType();
                if (t.Name.IndexOf("PixelPerfect") < 0) continue;

                var fPpu = t.GetField("m_AssetsPPU", System.Reflection.BindingFlags.NonPublic
                                                  | System.Reflection.BindingFlags.Instance);
                var fResY = t.GetField("m_RefResolutionY", System.Reflection.BindingFlags.NonPublic
                                                          | System.Reflection.BindingFlags.Instance);
                var fUp = t.GetField("m_UpscaleRT", System.Reflection.BindingFlags.NonPublic
                                                   | System.Reflection.BindingFlags.Instance);
                if (fPpu == null || fResY == null) continue;

                int ppu = (int)fPpu.GetValue(c);
                int resY = (int)fResY.GetValue(c);
                bool upscale = fUp != null && (bool)fUp.GetValue(c);

                if (ppu <= 0 || resY <= 0) continue;

                // Avec l'upscale de render texture, la vue couvre toute la resolution de
                // reference. Sans lui, le composant conserve l'aspect de l'ecran et c'est la
                // hauteur de l'ecran qui commande — le calcul differe, donc on le dit.
                if (upscale) return (resY / 2f) / ppu;

                return (cam.pixelHeight / 2f) / (ppu * Mathf.Max(1f,
                    Mathf.Floor(cam.pixelHeight / (float)resY)));
            }

            return cam.orthographicSize;
        }

        /// <summary>
        /// La taille orthographique effective, accessible depuis les autres outils editeur.
        ///
        /// Elle est publique parce que TOUTE capture destinee a juger le cadrage doit
        /// l'utiliser. Une capture prise avec l'`orthographicSize` serialise (16) montre une
        /// vue deux fois plus large que le jeu : elle est parfaitement inutile pour juger un
        /// cadrage, et pire, elle donne une impression fausse qu'on prend ensuite pour un
        /// defaut de rendu. C'est le piege dans lequel ce fichier est ne.
        /// </summary>
        public static float TailleEffectivePublique()
        {
            return Camera.main != null ? TailleEffective(Camera.main) : 8.4375f;
        }

        /// <summary>
        /// Les mobs, cibles par leur COMPOSANT et non par leur place dans la hierarchie.
        ///
        /// La premiere version prenait les enfants de « Mobs », et le premier d'entre eux
        /// est un CONTENEUR — le bounds recursif englobait donc plusieurs betes dispersees,
        /// d'ou un « slime » de 35 x 78 unites, soit deux fois et demie la hauteur d'ecran.
        /// Un chiffre absurde se signale, il ne se publie pas : il voulait dire que la
        /// methode etait fausse, pas que les mobs etaient enormes.
        /// </summary>
        static void MesurerLesMobs(StringBuilder sb, float hauteurEcran)
        {
            var sante = Object.FindObjectsByType<MobHealth>(FindObjectsInactive.Include);
            if (sante == null || sante.Length == 0)
            { sb.AppendLine("  MOB                          : aucun MobHealth trouve"); return; }

            for (int i = 0; i < Mathf.Min(2, sante.Length); i++)
                MesurerObjet(sb, sante[i].transform, hauteurEcran, "MOB « " + sante[i].gameObject.name + " »");
        }

        static void Mesurer(StringBuilder sb, string nom, float hauteurEcran, string etiquette)
        {
            var go = GameObject.Find(nom);
            if (go == null) { sb.AppendLine("  " + etiquette.PadRight(26) + " : introuvable"); return; }
            MesurerObjet(sb, go.transform, hauteurEcran, etiquette);
        }

        static void MesurerEnfant(StringBuilder sb, string racine, float hauteurEcran,
                                  int combien, string etiquette)
        {
            var go = GameObject.Find(racine);
            if (go == null) { sb.AppendLine("  " + etiquette.PadRight(26) + " : introuvable"); return; }

            int vus = 0;
            foreach (Transform enfant in go.transform)
            {
                MesurerObjet(sb, enfant, hauteurEcran, etiquette + " « " + enfant.name + " »");
                if (++vus >= combien) break;
            }

            if (vus == 0) sb.AppendLine("  " + etiquette.PadRight(26) + " : aucun enfant");
        }

        static void MesurerObjet(StringBuilder sb, Transform t, float hauteurEcran, string etiquette)
        {
            bool premier = true;
            Bounds union = default(Bounds);

            foreach (var r in t.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (r == null || r.sprite == null) continue;
                if (premier) { union = r.bounds; premier = false; }
                else union.Encapsulate(r.bounds);
            }

            if (premier) { sb.AppendLine("  " + etiquette.PadRight(26) + " : aucun sprite"); return; }

            float partEcran = 100f * union.size.y / hauteurEcran;

            sb.AppendLine("  " + etiquette.PadRight(26)
                        + " " + N(union.size.x) + " x " + N(union.size.y) + " u"
                        + "   = " + N(partEcran) + " % de la hauteur d'ecran");

            if (partEcran > 0.5f)
                sb.AppendLine("      -> soit 1/" + N(100f / partEcran) + " de l'ecran");
        }

        // ------------------------------------------------------------------
        // Mise en forme
        // ------------------------------------------------------------------

        /// <summary>
        /// Le cadrage laisse-t-il voir HORS de la carte ?
        ///
        /// Aucun clamp n'est prevu par le `CameraFollow` du pack : il vise le joueur, point.
        /// Quand le joueur s'approche d'un bord, la camera continue de le centrer et la
        /// moitie de l'ecran regarde donc le vide, hors du sol. Sur une carte de 150x150
        /// cellules, cela represente jusqu'a 8 unites de noir sur un bord vertical.
        ///
        /// On mesure la marge aux quatre bords plutot que de la calculer de tete : la
        /// position reelle de la camera ne se deduit pas de `orthographicSize` quand un
        /// `PixelPerfectCamera` la reeccrit a chaque frame, et c'est exactement le piege
        /// dans lequel une estimation « a la main » tombe.
        /// </summary>
        public static string Bords()
        {
            var sb = new StringBuilder();

            Camera cam = Camera.main;
            if (cam == null) return "ECHEC : aucune MainCamera.";

            int taille = GenerateurForet.TAILLE;
            float hauteur = cam.orthographicSize * 2f;
            float largeur = hauteur * cam.aspect;

            sb.AppendLine("=== MARGES AUX BORDS DE LA CARTE ===");
            sb.AppendLine("  carte        : 0 a " + taille + " en x et y");
            sb.AppendLine("  vue reelle   : " + N(hauteur) + " u de haut x " + N(largeur) + " u de large");
            sb.AppendLine("  demi-vue     : " + N(hauteur / 2f) + " u vertical, " + N(largeur / 2f) + " u horizontal");
            sb.AppendLine();
            sb.AppendLine("  Si la camera est centree sur le joueur, elle montre du vide des que le");
            sb.AppendLine("  joueur est a moins de " + N(hauteur / 2f) + " u d'un bord haut/bas, ou "
                        + N(largeur / 2f) + " u d'un bord gauche/droite.");
            sb.AppendLine();

            // Ou en est le joueur MAINTENANT, et quelle marge il reste ?
            var joueur = GameObject.Find("Player");
            if (joueur != null)
            {
                Vector3 p = joueur.transform.position;
                sb.AppendLine("  joueur a (" + N(p.x) + " ; " + N(p.y) + ")");
                sb.AppendLine("    marge avant le bord bas   : " + N(p.y) + " u   (vide si < " + N(hauteur / 2f) + ")");
                sb.AppendLine("    marge avant le bord haut  : " + N(taille - p.y) + " u");
                sb.AppendLine("    marge avant le bord gauche: " + N(p.x) + " u   (vide si < " + N(largeur / 2f) + ")");
                sb.AppendLine("    marge avant le bord droit : " + N(taille - p.x) + " u");
            }

            return sb.ToString();
        }

        /// <summary>
        /// Place le joueur a une position donnee, pour mesurer le cadrage ailleurs qu'au
        /// camp. Passe par le `Rigidbody2D` quand il existe : ecrire `transform.position`
        /// seul laisse la physique croire que le corps est encore a l'ancienne place, et le
        /// corps y revient a la frame suivante — la « teleportation » ne tient pas.
        /// </summary>
        public static string PlacerLeJoueur(float x, float y)
        {
            var joueur = GameObject.Find("Player");
            if (joueur == null) return "ECHEC : objet « Player » introuvable.";

            var rb = joueur.GetComponent<Rigidbody2D>();
            if (rb != null) rb.position = new Vector2(x, y);
            else joueur.transform.position = new Vector3(x, y, joueur.transform.position.z);

            return "joueur place a (" + N(x) + " ; " + N(y) + ")";
        }

        // ------------------------------------------------------------------
        // Mise en forme
        // ------------------------------------------------------------------

        /// <summary>
        /// Jusqu'ou le joueur peut-il aller ? La question decide si un clamp de camera est
        /// utile ou non, et elle se repond par un parcours, pas par une intuition.
        ///
        /// On part du camp et on propage sur les cellules NON-Mur (4-voisinage), puis on
        /// rend les bornes atteintes. Comparees a la demi-vue (8,44 u en vertical, 15 u en
        /// horizontal), elles disent si la camera peut jamais montrer du vide :
        ///
        ///   - bornes a plus de 8,44 u de tous les bords  -> le clamp ne servirait JAMAIS ;
        ///   - bornes qui s'en approchent                 -> sans clamp, on voit le vide.
        ///
        /// Le parcours suppose une chose qu'il faut nommer, parce qu'elle est FAUSSE
        /// aujourd'hui : que les cellules Mur bloquent. Le generateur y pose un arbre une
        /// cellule sur deux, et le collider de cet arbre ne couvre que ~5 % de la cellule
        /// (0,27 x 0,19 u mesure dans le prefab du pack). Le masque de collision de la foret
        /// est donc troue ; ce parcours donne la borne THEORIQUE du plan, pas la borne
        /// reellement atteignable en jeu. C'est dit ici pour que le chiffre ne soit pas
        /// pris pour une garantie de jouabilite.
        /// </summary>
        public static string ZoneAccessible()
        {
            var sb = new StringBuilder();

            GenerateurForet.Cellule[,] plan = GenerateurForet.GenererLePlan();
            int taille = GenerateurForet.TAILLE;

            var vus = new bool[taille, taille];
            var pile = new System.Collections.Generic.Stack<Vector2Int>();

            // Depart : le centre du camp, qui est marchable par construction.
            var depart = new Vector2Int(GenerateurForet.CAMP_X, GenerateurForet.CAMP_Y);
            pile.Push(depart);
            vus[depart.x, depart.y] = true;

            int atteintes = 0;
            int minX = taille, maxX = 0, minY = taille, maxY = 0;

            while (pile.Count > 0)
            {
                var c = pile.Pop();
                atteintes++;

                if (c.x < minX) minX = c.x;
                if (c.x > maxX) maxX = c.x;
                if (c.y < minY) minY = c.y;
                if (c.y > maxY) maxY = c.y;

                Pousser(c.x + 1, c.y);
                Pousser(c.x - 1, c.y);
                Pousser(c.x, c.y + 1);
                Pousser(c.x, c.y - 1);
            }

            void Pousser(int x, int y)
            {
                if (x < 0 || y < 0 || x >= taille || y >= taille) return;
                if (vus[x, y]) return;
                if (plan[x, y].nature == GenerateurForet.Nature.Mur) return;
                vus[x, y] = true;
                pile.Push(new Vector2Int(x, y));
            }

            float demiHauteur = TailleEffectivePublique();
            float demiLargeur = demiHauteur * (Camera.main != null ? Camera.main.aspect : 16f / 9f);

            sb.AppendLine("=== ZONE ACCESSIBLE DEPUIS LE CAMP ===");
            sb.AppendLine("  cellules atteintes : " + atteintes + " / " + (taille * taille)
                        + "   (" + (100f * atteintes / (taille * taille)).ToString("0.0",
                            System.Globalization.CultureInfo.InvariantCulture) + " % de la carte)");
            sb.AppendLine("  bornes x : " + minX + " .. " + maxX);
            sb.AppendLine("  bornes y : " + minY + " .. " + maxY);
            sb.AppendLine();
            sb.AppendLine("  demi-vue du jeu : " + N(demiLargeur) + " u en horizontal, "
                        + N(demiHauteur) + " u en vertical");
            sb.AppendLine();

            Marge(sb, "bas", minY, demiHauteur);
            Marge(sb, "haut", taille - maxY, demiHauteur);
            Marge(sb, "gauche", minX, demiLargeur);
            Marge(sb, "droite", taille - maxX, demiLargeur);

            return sb.ToString();
        }

        static void Marge(StringBuilder sb, string cote, int margeCellules, float demiVue)
        {
            bool deborde = margeCellules < demiVue;
            sb.AppendLine("  bord " + cote.PadRight(8) + " : " + margeCellules + " cellules de marge"
                        + (deborde
                            ? "   <== LA CAMERA MONTRE DU VIDE sur " + N(demiVue - margeCellules) + " u"
                            : "   (la camera reste dans la carte)"));
        }

        static string Chemin(Transform t)
        {
            var sb = new StringBuilder(t.name);
            Transform parent = t.parent;
            while (parent != null) { sb.Insert(0, parent.name + "/"); parent = parent.parent; }
            return sb.ToString();
        }

        static string V(Vector3 v)
        {
            return "(" + N(v.x) + " ; " + N(v.y) + " ; " + N(v.z) + ")";
        }

        static string N(float f)
        {
            return f.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
