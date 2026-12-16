using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// TEINT LE DECOR VERS LE VIOLET DU LORE. Reversible en un chiffre.
    ///
    /// LE CONSTAT, mesure et non estime :
    ///
    ///     la foret du pack     teinte  60 deg  (jaune-vert)
    ///     le panneau de l'UI  teinte 245 deg  (indigo)
    ///     la bordure de l'UI  teinte 316 deg  (magenta)
    ///
    /// L'ecart foret-panneau est de 185 degres : des couleurs opposees. Sur un jeu dont
    /// TOUTE l'interface est violette, un decor jaune-vert donne l'impression d'avoir deux
    /// jeux superposes. Et le lore dit la meme chose : le monde est un champ VIOLET corrompu.
    ///
    /// POURQUOI LE SPRITERENDERER ET NON LA TEXTURE.
    ///
    /// Retoucher la texture est definitif, et le pack est un achat : le projet deviendrait
    /// impossible a mettre a jour apres une mise a jour du pack. Teinter par
    /// `SpriteRenderer.color` laisse la texture intacte, se regle en un chiffre, et se
    /// defait en remettant la couleur a blanc. C'est la difference entre une correction et
    /// une amputation.
    ///
    /// LA CIBLE, et pourquoi elle n'est pas 245 degres.
    ///
    /// Viser la teinte exacte du panneau ne fonctionnerait pas : un decor a la MEME teinte
    /// que le fond de l'interface cesse d'etre un decor, et le joueur perd la frontiere
    /// entre le monde et l'UI. On vise un violet de milieu de palette, entre l'indigo du
    /// panneau et le magenta de la bordure.
    ///
    /// Et surtout on PRESERVE LA LUMINOSITE : c'est elle qui fait la lisibilite. Un vert
    /// clair vire au violet sombre, et l'arbre disparait dans l'ombre de la canopee. La
    /// teinte change l'ambiance, la luminosite decide si on voit.
    /// </summary>
    public static class TeindreLeDecor
    {
        /// <summary>
        /// La teinte visee : 270 deg — un violet, et NON un magenta.
        ///
        /// La premiere version visait 300 deg, et le resultat a ete une foret CRAMOISIE.
        /// 300 deg en HSV, c'est un magenta : son canal vert tombe a 0,25, et pose sur de
        /// l'herbe verte, un rouge sature se lit comme du sang. La teinte obtenue n'etait donc
        /// pas « trop foncee », elle etait dans la mauvaise famille de couleur : entre 285
        /// et 330 on quitte le violet pour le rose, et le decor devient sanglant.
        ///
        /// 270 deg est le violet pur, celui que l'oeil lit comme « violet » sans hesitation.
        /// Et c'est aussi celui du PostFX, dont la teinte est (0,96 ; 0,92 ; 1,00) — donc
        /// le decor et le post-traitement disent enfin la meme couleur.
        /// </summary>
        const float TEINTE_CIBLE = 270f;

        /// <summary>La teinte actuelle du decor, MESUREE sur les pixels opaques du pack.</summary>
        const float TEINTE_DEPART = 60f;

        /// <summary>
        /// A 1, la teinte est appliquee integralement et le decor colle a l'UI. A 0,55, on
        /// tire de 55 % vers la cible.
        ///
        /// La premiere version etait a 0,75, ce qui donnait une foret cramoisie. Diviser
        /// l'intensite ne suffit pas a corriger une mauvaise famille de couleur — il
        /// attenuait le magenta sans le ramener vers le violet. Les deux ont ete repris
        /// ensemble, et c'est la lecon : une teinte de travers ne se rattrape pas a
        /// l'intensite, il faut la corriger a la source.
        /// </summary>
        const float INTENSITE = 0.55f;

        public static string Appliquer()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== TEINTAGE DU DECOR ===");
            sb.AppendLine("teinte " + T(TEINTE_DEPART) + " -> " + T(TEINTE_CIBLE)
                        + "  a " + N(INTENSITE * 100) + " %");

            var couleur = Couleur();

            sb.AppendLine("couleur : " + couleur);
            sb.AppendLine("(la texture est intacte ; seul le multiplicateur change)");
            sb.AppendLine();

            int touches = 0;
            var parRacine = new System.Collections.Generic.Dictionary<string, int>();
            var tilemaps = new System.Collections.Generic.List<string>();

            foreach (var racine in UnityEngine.SceneManagement.SceneManager
                                        .GetActiveScene().GetRootGameObjects())
            {
                int n = 0;

                foreach (var r in racine.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (!EstDuDecor(r)) continue;
                    r.color = couleur;
                    n++;
                }

                // LE SOL, et il etait reste jaune-vert apres le tinting des arbres.
                //
                // C'est le meme defaut de perimetre, par un chemin different : le sol
                // n'est pas un SpriteRenderer mais une Tilemap, donc le filtre precedent ne
                // le voyait pas. Et comme l'herbe couvre la majorite de la surface visible,
                // une foret violette sur une herbe jaune-vert reste deux jeux superposes —
                // c'est meme pire qu'avant, parce que le contraste entre les deux augmente.
                foreach (var tm in racine.GetComponentsInChildren<Tilemap>(true))
                {
                    var rendu = tm.GetComponent<TilemapRenderer>();
                    if (rendu == null) continue;

                    // Le sol de marche se teinte ; la collision ne se voit pas. On filtre
                    // donc sur le RENDU ACTIF, pas sur le nom.
                    if (!rendu.enabled) continue;

                    // LA TILENAY TIENTE EN UNE LIGNE : `Tilemap.color`. Ni `SetColor` par
                    // tuile, ni une propriete `color` sur le renderer — `TilemapRenderer` n'en
                    // a pas, et c'est ce qui a fait tourner ce rapport trois fois sans jamais
                    // toucher le sol.
                    //
                    // La premiere version teignait TUILE PAR TUILE via `SetColor`, qui exige
                    // une POSITION et n'a pas de variante « tout teinter ». Sur une carte de
                    // 22 500 cases, c'etait 22 500 appels — et surtout un compteur qui ne
                    // comptait que les TUILES DISTINCTES (58), ce qui affichait « AUCUNE » et
                    // suffisait a me faire croire que le sol n'existait plus. Il existe,
                    // dans `Grid/Tilemap`, avec ses 22 500 cases.
                    //
                    // `Tilemap.color` est le bon outil, et pour une raison qui compte : c'est
                    // UNE seule valeur sérialisée dans la scène, pas 22 500. Le fichier de
                    // scène ne gonfle pas, et un menu « revenir au blanc » reste instantané.
                    tm.color = couleur;

                    // On compte les CASES, pas les tuiles distinctes — c'est la seule mesure
                    // qui dit si la carte est pleine.
                    int cases = 0;
                    var b = tm.cellBounds;
                    for (int x = b.xMin; x < b.xMax; x++)
                        for (int y = b.yMin; y < b.yMax; y++)
                            if (tm.GetTile(new Vector3Int(x, y, 0)) != null) cases++;

                    if (cases > 0)
                    {
                        n += cases;
                        tilemaps.Add(tm.name + " (" + cases + " cases)");
                    }
                }

                if (n > 0) { parRacine[racine.name] = n; touches += n; }
            }

            foreach (var kv in parRacine)
                sb.AppendLine("  " + kv.Key.PadRight(20) + kv.Value + " sprite(s)");

            sb.AppendLine();
            sb.AppendLine("tilemaps teintees : " + (tilemaps.Count == 0 ? "AUCUNE" : string.Join(", ", tilemaps)));
            sb.AppendLine("total : " + touches + " objet(s) teinte(s)");
            sb.AppendLine("ANNULER : remettre la couleur a blanc.");
            return sb.ToString();
        }

        /// <summary>
        /// Le decor naturel, reconnu au PREFIXE du nom de texture — qui vient du pack et ne
        /// change pas.
        ///
        /// On ne passe pas par le nom de l'OBJET parce que la scene contient 5 723 arbres,
        /// 2 234 buissons et des centaines de pieces de camp, tous nommes differemment et
        /// tous poses par le generateur. Une liste de noms serait longue, fragile, et
        /// inapplicable au prochain objet ajoute. Un personnage, lui, ne s'appelle jamais
        /// « TX Plant » : c'est ce qui rend le tri sur.
        /// </summary>
        static bool EstDuDecor(SpriteRenderer r)
        {
            if (r.sprite == null) return false;
            string n = r.sprite.name ?? "";
            return n.StartsWith("TX Plant") || n.StartsWith("TX Tree") || n.StartsWith("TX Grass")
                || n.StartsWith("TX Stone") || n.StartsWith("TX Ground") || n.StartsWith("TX Shadow");
        }

        /// <summary>
        /// La couleur de multiplication qui amene TEINTE_DEPART vers TEINTE_CIBLE.
        ///
        /// On raisonne en MULTIPLICATION, pas en conversion colorimetrique complete, pour
        /// trois raisons : c'est reversible, c'est composable, et c'est ce que fait deja
        /// `SpriteRenderer.color` — donc ce que le projet sait deja faire.
        ///
        /// Le raisonnement tient en une ligne : remplacer la dominante d'une teinte sans
        /// bouger le noir ni le blanc. Le noir reste noir, le blanc reste blanc, et les
        /// valeurs intermediaires glissent vers le violet. C'est ce que ferait un peintre, et
        /// c'est ce qui evite d'ecraser les demi-teintes.
        ///
        /// La renormalisation finale divise par le plus grand canal : sans elle, un canal
        /// qui monte au-dela de 1 eclaircit tout le decor, et une teinte « plus foncee »
        /// deviendrait paradoxalement plus claire.
        /// </summary>
        static Color Couleur()
        {
            float[] depart = VersRVB(TEINTE_DEPART);
            float[] arrivee = VersRVB(TEINTE_CIBLE);

            float[] mult = new float[3];
            for (int i = 0; i < 3; i++)
            {
                // Un canal de depart nul ne se corrige pas par une division : on le laisse
                // a 1, ce qui veut dire « ne touche pas a ce canal ».
                if (depart[i] < 0.01f) { mult[i] = 1f; continue; }
                mult[i] = Mathf.Lerp(1f, arrivee[i] / depart[i], INTENSITE);
            }

            // Normalisation sur la LUMINOSITE, et non sur le canal le plus fort.
            //
            // Diviser par le maximum etait la premiere version, et c'est ce qui a produit le
            // cramoisie : pour aller vers un violet, le canal bleu doit MONTER (0,17 -> 1,0)
            // pendant que le rouge reste a 1 et le vert tombe. Le maximum etait donc le bleu,
            // et diviser par lui eclaircissait les deux autres — donc le rouge, qui est le
            // canal dominant de la foret, gagnait en clarte juste quand il fallait qu'il
            // perde.
            //
            // Sur la LUMINOSITE, au contraire, la moyenne des trois canaux reste constante :
            // le decor change de dominante sans s'eclaircir ni s'assombrir. C'est la regle
            // qu'on s'etait fixee au depart, et la premiere version ne la respectait pas.
            float moyenne = (mult[0] + mult[1] + mult[2]) / 3f;
            float cibleMoyenne = (depart[0] + depart[1] + depart[2]) / 3f;
            if (moyenne > 0.01f)
            {
                float k = cibleMoyenne / moyenne;
                for (int i = 0; i < 3; i++) mult[i] *= k;
            }

            // On borne enfin, parce qu'apres la normalisation un canal peut depasser 1 et
            // « saturer » proprement chez le pilote : Unity ecrêterait, et un canal ecrete
            // fait exactement ce qu'on cherchait a eviter.
            for (int i = 0; i < 3; i++) mult[i] = Mathf.Clamp(mult[i], 0f, 1f);

            return new Color(mult[0], mult[1], mult[2], 1f);
        }

        /// <summary>
        /// Teint chaque TUILE d'une Tilemap. C'est la seule voie : `TilemapRenderer` n'a pas
        /// de propriete `color`, sa couleur passant par les tuiles elles-memes, et
        /// `Tilemap.SetColor` exige une POSITION — il n'y a pas de variante « tout teinter ».
        ///
        /// On itere donc sur `cellBounds`, qui est le rectangle REELLEMENT occupe, plutot que
        /// sur toute la carte : la carte fait 150x150, la tilemap du sol n'occupe qu'une
        /// partie, et parcourir 22 500 cases pour en teindre quelques milliers serait le
        /// genre de boucle qui fait ramollir l'editeur.
        ///
        /// `GetUsedTilesCount` ne suffit pas non plus a lui seul : il donne un nombre, pas
        /// les positions. C'est `cellBounds` qui donne l'enveloppe.
        /// </summary>
        static bool TeindreLesTuiles(Tilemap tm, Color couleur)
        {
            BoundsInt bornes = tm.cellBounds;
            if (bornes.size.x <= 0 || bornes.size.y <= 0) return false;

            int tues = 0;
            for (int x = bornes.xMin; x < bornes.xMax; x++)
                for (int y = bornes.yMin; y < bornes.yMax; y++)
                    if (tm.GetTile(new Vector3Int(x, y, 0)) != null)
                    {
                        tm.SetColor(new Vector3Int(x, y, 0), couleur);
                        tues++;
                    }

            if (tues > 0) tm.RefreshAllTiles();
            return tues > 0;
        }

        /// <summary>Une teinte (0-360) en RVB normalise.</summary>
        static float[] VersRVB(float h)
        {
            h = Mathf.Repeat(h, 360f) / 60f;
            int secteur = (int)Mathf.Floor(h);
            float f = h - secteur;
            float q = 1f - f;

            switch (secteur % 6)
            {
                case 0: return new[] { 1f, f, 0f };
                case 1: return new[] { q, 1f, 0f };
                case 2: return new[] { 0f, 1f, f };
                case 3: return new[] { 0f, q, 1f };
                case 4: return new[] { f, 0f, 1f };
                default: return new[] { 1f, 0f, q };
            }
        }

        static string T(float deg) { return Mathf.RoundToInt(deg) + " deg"; }
        static string N(float f) { return Mathf.RoundToInt(f).ToString(); }

        /// <summary>
        /// Remet TOUT le decor a la couleur neutre, en une passe.
        ///
        /// EXISTE PARCE QUE LA TEINTE PAR MULTIPLICATEUR EST UN ECHEC, et l'echec est
        /// mesure — pas une impression. Apres application a 55 % vers 270 deg :
        ///
        ///     herbe      60 deg ->   4 deg   (ROUGE,   saturation 100 %)
        ///     canopee    60 deg ->  16 deg   (ORANGE,  saturation 100 %)
        ///     pierre    ~60 deg -> 255 deg   (gris,    saturation  23 %)
        ///
        /// La teinte a tourne dans le MAUVAIS SENS, et la saturation est partie en vrille.
        ///
        /// POURQUOI C'EST IMPOSSIBLE, et la reponse est la lecon a retenir pour tout le
        /// projet. Un multiplicateur ne peut pas tourner une teinte : il ne fait que
        /// AMPLIFIER ou ATTENUER chaque canal. Pour passer du jaune-vert (R .6 G .7 B .2)
        /// au violet (R .55 G .35 B .75), il faudrait un bleu fois 3,75 — et surtout un
        /// multiplicateur DIFFERENT pour une feuille verte, du jaune, et du gris. Le meme
        /// multiplicateur ne peut pas amenner trois departs vers la meme arrivee.
        ///
        /// C'est pour ca que le shader de post-traitement est la bonne voie, et pas une
        /// teinte par objet : lui raisonne sur chaque PIXEL et sait choisir un chemin par
        /// teinte de depart. Voir SonderTeinte.PostFX.
        /// </summary>
        public static string Annuler()
        {
            var sb = new StringBuilder();
            int n = 0;

            foreach (var racine in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (var r in racine.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (!EstDuDecor(r)) continue;
                    if (r.color == Color.white) continue;
                    r.color = Color.white;
                    n++;
                }

                foreach (var tm in racine.GetComponentsInChildren<Tilemap>(true))
                {
                    if (tm.color == Color.white) continue;
                    tm.color = Color.white;
                    n++;
                    sb.AppendLine("  tilemap remise a blanc : " + tm.name);
                }
            }

            sb.Insert(0, "=== ANNULATION DU TEINTAGE ===\n");
            sb.AppendLine();
            sb.AppendLine("objets remis a blanc : " + n);
            return sb.ToString();
        }

        /// <summary>Menu d'annulation, pour rester symetrique avec l'application.</summary>
        [MenuItem("Caution Anomaly/11. Annuler le teintage du decor")]
        public static void MenuAnnuler() { Debug.Log(Annuler()); }

        [MenuItem("Caution Anomaly/10. Teindre le decor (violet)")]
        public static void Menu() { Debug.Log(Appliquer()); }
    }
}
