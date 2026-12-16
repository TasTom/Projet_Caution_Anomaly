using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : les props ont-ils la BONNE TAILLE, et se tiennent-ils entre eux ?
    ///
    /// POURQUOI MESURER, ET PAS REGARDER.
    ///
    /// Tous les sprites font 32 x 32 px sur le disque — donc tous mesurent 1,00 unite, et la
    /// taille du FICHIER ne dit rien. Ce qui compte est le taille du CONTOUR OPAQUE, et elle
    /// varie de 0,44 a 1,00 unite. Un sprite de 32 px dont la forme n'occupe que 14 px de
    /// large parait deux fois plus etroit que les autres, sans qu'aucun fichier ne le montre.
    ///
    /// LE REPERE, et il est unique : le joueur. Son sprite fait 32 px, a l'echelle 1,5, ce
    /// qui fait 48 px a l'ecran, soit 1,50 unite. Tout se juge la-dessus.
    ///
    ///     joueur        1,50 unite
    ///     gros prop     1,00 unite  -> il atteint les hanches du joueur
    ///     petit prop    0,50 unite  -> il lui arrive a la cheville
    ///
    /// CE QUE LA SONDE CONTROLE, et c'est la coherence — le mot compte :
    ///
    ///   1. la TAILLE ABSOLUE : un prop doit avoir la taille que son role dans la scene
    ///      lui impose. Une tente de 0,56 unite n'est pas une tente, c'est un tapis.
    ///   2. la COHERENCE : deux props du meme usage doivent faire la meme hauteur. Un banc
    ///      plus grand qu'une caisse ne se voit pas sur une capture isolee — ca se voit
    ///      quand ils sont cotes a cotes dans le camp.
    ///   3. l'ECHELLE REELLEMENT APPLIQUEE en scene. Les sprites sont tous en 1,00 unite sur
    ///      le disque, mais le Transform peut les porter a 1,5. Deux props poses avec des
    ///      echelles differentes se verront, et rien dans les fichiers ne le dira.
    /// </summary>
    public static class SonderLaTailleDesProps
    {
        /// <summary>Un prop mesure, tel qu'il est en scene.</summary>
        struct Mesure
        {
            public string nom;
            public float largeur;
            public float hauteur;
            public float echelle;
            public int occurrences;
        }

        public static string Rapport()
        {
            var sb = new StringBuilder();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

            sb.AppendLine("=== TAILLE ET COHERENCE DES PROPS ===");
            sb.AppendLine();
            sb.AppendLine("  repere : joueur 1,50 unite (32 px a l'echelle 1,5)");
            sb.AppendLine("           1 cellule du camp = 1,00 unite");
            sb.AppendLine();

            var mesures = new Dictionary<string, Mesure>();

            foreach (var racine in scene.GetRootGameObjects())
                foreach (var r in racine.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (r.sprite == null) continue;
                    if (r.sortingLayerName != "Props") continue;

                    // Le decor du camp seulement : les arbres ont leur propre echelle.
                    var p = r.transform.position;
                    int cx = Mathf.RoundToInt(p.x);
                    int cy = Mathf.RoundToInt(p.y);
                    if (Mathf.Abs(cx - 75) > 14 || Mathf.Abs(cy - 14) > 14) continue;

                    float e = Mathf.Abs(r.transform.lossyScale.y);
                    float h = r.sprite.bounds.size.y * e;
                    float l = r.sprite.bounds.size.x * e;
                    string nom = r.sprite.name;

                    if (!mesures.TryGetValue(nom, out var m))
                    {
                        m = new Mesure
                        {
                            nom = nom, largeur = l, hauteur = h,
                            echelle = e, occurrences = 0
                        };
                    }

                    // On garde la PLUS GRANDE hauteur vue : si le meme sprite est pose a
                    // deux echelles, c'est la plus grande qui determine comment il parait.
                    if (h > m.hauteur) { m.hauteur = h; m.largeur = l; m.echelle = e; }
                    m.occurrences++;
                    mesures[nom] = m;
                }

            if (mesures.Count == 0)
            {
                sb.AppendLine("  aucun prop sur « Props » dans la zone du camp.");
                return sb.ToString();
            }

            var tri = new List<Mesure>(mesures.Values);
            tri.Sort((a, b) => b.hauteur.CompareTo(a.hauteur));

            sb.AppendLine("  nom            largeur  hauteur  echelle  pose");
            sb.AppendLine("  " + new string('-', 56));

            foreach (var m in tri)
            {
                string flag = Mathf.Abs(m.echelle - 1.5f) > 0.01f ? "  << echauge" : "";
                sb.AppendLine(string.Format("  {0,-13} {1,6:F2} {2,7:F2} {3,8:F2} {4,5}{5}",
                                          m.nom, m.largeur, m.hauteur, m.echelle,
                                          m.occurrences, flag));
            }
            sb.AppendLine();

            sb.AppendLine("=== COHERENCE PAR USAGE ===");
            sb.AppendLine();
            sb.AppendLine("  La hauteur attendue dit ce que le joueur doit pouvoir faire.");
            sb.AppendLine("  Deux props du meme role doivent se ressembler : c'est de cela");
            sb.AppendLine("  que le decor se lit, pas de la beaute de chaque objet.");
            sb.AppendLine();

            Groupes(mesures, sb);
            return sb.ToString();
        }

        /// <summary>
        /// Le decor, groupe par role, avec la hauteur que chaque role doit avoir.
        ///
        /// Ces valeurs decrivent une HIERARCHIE de tailles, et cette hierarchie est ce que
        /// le joueur lit en entrant dans le camp : ce qu'il enjambe, ce qu'il longe, ce qui
        /// domine. Les deux extremas sont les plus importants — le plus petit, qu'il traverse
        /// sans y faire attention, et le plus grand, qui annonce le lieu de loin.
        ///
        /// Ce sont des references de DESIGN, pas des mesures : elles disent ce que le decor
        /// doit permettre. Les corriger serait un equilibrage, pas une reparation.
        /// </summary>
        static void Groupes(Dictionary<string, Mesure> mesures, StringBuilder sb)
        {
            var groupes = new (string nom, float attendu, string role)[]
            {
                ("fleurs",    0.30f, "decor pur, a enjamber"),
                ("pierre",    0.35f, "a enjamber, lisière"),
                ("buche",     0.50f, "a enjamber"),
                ("banc",      0.55f, "hauteur d'assise"),
                ("enclume",   0.80f, "on travaille dessus"),
                ("caisse",    0.85f, "mobilier, on longe"),
                ("sacs",      0.85f, "mobilier, on longe"),
                ("tonneaux",  0.95f, "mobilier, on longe"),
                ("ratelier",  1.20f, "debout, depasse le joueur"),
                ("tente",     1.60f, "haute, domine le camp"),
                ("banniere",  1.80f, "la plus haute, visible de loin"),
            };

            int alertes = 0;

            foreach (var g in groupes)
            {
                // LE NOM DU SPRITE PORTE UN SUFFIXE. Les sprites generes s'appellent
                // `buche_0`, `tente_0`, et les props du pack `TX Props Crate`. La table des
                // roles parle de `buche` et de `tente` : sans.prefixe, la table ne
                // matchait AUCUN prop et concluait « absent du camp » pour tout — y compris
                // des props qui y etaient. Un diagnostic qui se trompe de sens sur
                // onze lignes n'est pas un diagnostic.
                string cle = null;
                foreach (var k in mesures.Keys)
                    if (k == g.nom || k.StartsWith(g.nom + "_")) { cle = k; break; }

                if (cle == null)
                {
                    sb.AppendLine(string.Format("  {0,-12} ABSENT DU CAMP", g.nom));
                    continue;
                }

                var m = mesures[cle];

                float ecart = Mathf.Abs(m.hauteur - g.attendu) / g.attendu;
                string verdict = ecart < 0.15f ? "OK"
                               : ecart < 0.35f ? "acceptable"
                                                : "A CORRIGER";
                if (ecart >= 0.35f) alertes++;

                sb.AppendLine(string.Format("  {0,-12} {1,5:F2} u   attendu {2,5:F2} u"
                                            + "   ecart {3,4:P0}   {4,-12} {5}",
                                            g.nom, m.hauteur, g.attendu, ecart, verdict, g.role));            }

            sb.AppendLine();
            if (alertes == 0)
            {
                sb.AppendLine("  Aucun ecart majeur : la hierarchie des tailles tient.");
            }
            else
            {
                sb.AppendLine("  " + alertes + " prop(s) ont une taille qui change ce que le decor");
                sb.AppendLine("  dit au joueur. Un decor incoherent se lit comme un assemblage.");
            }
        }

        [MenuItem("Caution Anomaly/46. Sonder la taille des props")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
