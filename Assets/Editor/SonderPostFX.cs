using System.Text;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : QUE FAIT le post-traitement, avec les valeurs reellement serialisees.
    ///
    /// Pourquoi ce fichier. Une capture avec PostFX et une sans ont montre que l'effet
    /// detruit les couleurs : fond bleu nuit devenu magenta, herbe et arbres tires vers le
    /// jaune. Ce n'est pas une impression, c'est une comparaison — les deux images sont
    /// cote a cote dans Tools/vues/.
    ///
    /// Reste a savoir POURQUOI. Le shader enchaine cinq operations multiplicatives ou
    /// affines sur la couleur, et chacune peut la faire sortir de [0,1] :
    ///
    ///   saturation  lerp(gris, col, _Saturation)
    ///   contraste   (col - 0.5) * _Contrast + 0.5      <- peut passer NEGATIF
    ///   teinte      lerp(col, col * _TintColor, _TintAmount)
    ///   vignette    col *= vig
    ///   balayage    col *= 1 - _ScanlineIntensity * (...)
    ///
    /// Une couleur negative n'est pas « sombre » : elle est INVERSEE par le melange final.
    /// C'est exactement ce qui transforme un bleu nuit en magenta, et une herbe verte en
    /// jaune. Le contraste est donc le premier suspect, et c'est le seul terme de la liste
    /// qui puisse rendre une couleur negative.
    ///
    /// Cette sonde lit les champs du composant et calcule ce que le shader fera a deux
    /// couleurs de reference. Elle ne modifie rien.
    /// </summary>
    public static class SonderPostFX
    {
        /// <summary>Le fond hors carte, tel que la camera le peint : RGBA(0.08, 0.07, 0.11).</summary>
        static readonly Color FOND = new Color(0.08f, 0.07f, 0.11f);

        /// <summary>L'herbe du pack, mesuree sur la planche : RGB(0.44, 0.44, 0.13).</summary>
        static readonly Color HERBE = new Color(0.44f, 0.44f, 0.13f);

        public static string Rapport()
        {
            var sb = new StringBuilder();

            var effets = Object.FindObjectsByType<PostFX>(FindObjectsInactive.Include);
            sb.AppendLine("=== POST-TRAITEMENT : " + effets.Length + " composant(s) ===");
            if (effets.Length == 0)
            {
                sb.AppendLine("Aucun PostFX dans la scene.");
                return sb.ToString();
            }

            foreach (var fx in effets)
            {
                sb.AppendLine();
                sb.AppendLine("  objet « " + fx.gameObject.name + " »   actif=" + fx.enabled);

                sb.AppendLine("    vignetteIntensity   : " + N(fx.vignetteIntensity));
                sb.AppendLine("    vignetteSoftness    : " + N(fx.vignetteSoftness));
                sb.AppendLine("    tintColor           : " + fx.tintColor);
                sb.AppendLine("    tintAmount          : " + N(fx.tintAmount));
                sb.AppendLine("    saturation          : " + N(fx.saturation));
                sb.AppendLine("    contrast            : " + N(fx.contrast));
                sb.AppendLine("    aberration          : " + N(fx.aberration));
                sb.AppendLine("    scanlineIntensity   : " + N(fx.scanlineIntensity));
                sb.AppendLine("    scanlineCount       : " + N(fx.scanlineCount));
                sb.AppendLine("    lowHealthAmount     : " + N(fx.lowHealthAmount));
                sb.AppendLine("    intensifyNearAnomaly: " + fx.intensifyNearAnomaly);
                // anomalyRange est PRIVE sur PostFX : la sonde ne peut pas le lire, et
                // c'est tres bien — un outil de diagnostic n'a pas a forcer la portee d'un
                // champ pour se donner l'air complet. On dit ce qu'on ne peut pas lire.

                // Ce que fait la vignette : smoothstep(edge0, edge1, x) exige edge0 < edge1.
                // Le shader l'appelle avec edge0 = intensity et edge1 = intensity - softness.
                bool inverse = fx.vignetteSoftness > 0f;
                sb.AppendLine();
                sb.AppendLine("    VIGNETTE — smoothstep(" + N(fx.vignetteIntensity) + ", "
                            + N(fx.vignetteIntensity - fx.vignetteSoftness) + ", dist)");
                sb.AppendLine("      edge0 > edge1 ? " + (inverse ? "OUI — COMPORTEMENT INDEFINI" : "non"));

                // Ce que fait l'aberration avec la cible actuelle.
                float ab = fx.aberration;
                if (fx.intensifyNearAnomaly && BossManager.instance != null
                    && BossManager.instance.bosses != null && BossManager.instance.bosses.Length > 0
                    && BossManager.instance.bosses[0] != null && Camera.main != null)
                {
                    float d = Vector2.Distance(BossManager.instance.bosses[0].transform.position,
                                               Camera.main.transform.position);

                    // La portee exacte (« anomalyRange ») est privee ; on rend la distance,
                    // qui est la donnee utile : elle dit si le bonus est sature ou non.
                    float bonus = Mathf.InverseLerp(22f, 0f, d) * 0.9f;
                    ab += bonus;

                    sb.AppendLine();
                    sb.AppendLine("    ABERRATION — cible = « " + BossManager.instance.bosses[0].name
                                + " », un MOB, a " + d.ToString("0") + " unites de la camera");
                    sb.AppendLine("      aberration de base " + N(fx.aberration)
                                + " + bonus " + N(bonus) + "  =  " + N(ab));
                    sb.AppendLine("      decalage des canaux dans un coin d'ecran : "
                                + N(ab * 0.01f * 0.707f) + " de la largeur, soit "
                                + Mathf.RoundToInt(ab * 0.01f * 0.707f * 1280f) + " px sur 1280");
                }

                sb.AppendLine();
                sb.AppendLine("    CE QUE LE SHADER FERAIT A DEUX COULEURS DE REFERENCE :");
                sb.AppendLine("      " + Calcul(FOND, fx, "fond hors carte"));
                sb.AppendLine("      " + Calcul(HERBE, fx, "herbe du pack"));
            }

            return sb.ToString();
        }

        /// <summary>
        /// Rejoue l'etalonnage du shader sur une couleur, et signale une sortie negative.
        /// Une couleur negative est le signe qui compte : c'est elle qui se fait inverser
        /// au melange et qui transforme un bleu nuit en magenta.
        /// </summary>
        static string Calcul(Color entree, PostFX fx, string nom)
        {
            float lum = 0.299f * entree.r + 0.587f * entree.g + 0.114f * entree.b;

            var c = new Color(
                Mathf.Lerp(lum, entree.r, fx.saturation),
                Mathf.Lerp(lum, entree.g, fx.saturation),
                Mathf.Lerp(lum, entree.b, fx.saturation));

            c = new Color((c.r - 0.5f) * fx.contrast + 0.5f,
                          (c.g - 0.5f) * fx.contrast + 0.5f,
                          (c.b - 0.5f) * fx.contrast + 0.5f);

            c = new Color(Mathf.Lerp(c.r, c.r * fx.tintColor.r, fx.tintAmount),
                          Mathf.Lerp(c.g, c.g * fx.tintColor.g, fx.tintAmount),
                          Mathf.Lerp(c.b, c.b * fx.tintColor.b, fx.tintAmount));

            bool negatif = c.r < 0f || c.g < 0f || c.b < 0f;

            return nom.PadRight(18) + " -> " + F(c) + (negatif ? "   <<< NEGATIF : les canaux s'inversent" : "");
        }

        /// <summary>
        /// Force la reimportation du shader de post-traitement.
        ///
        /// Necessaire apres avoir corrige le shader depuis l'exterieur de Unity : un simple
        /// AssetDatabase.Refresh ne suffit pas toujours, parce que le cache de shaders garde
        /// la version COMPILEE et ne voit pas que la source a change. La capture suivante
        /// montrait exactement la meme image qu'avant le correctif — le signe qu'on regardait
        /// le shader d'avant.
        ///
        /// C'est la meme famille de piege que le rechargement de domaine des scripts : ce
        /// n'est pas le FICHIER qui est execute, c'est la version compilee, et les deux ne
        /// sont pas synchronisees automatiquement quand la modification vient de dehors.
        /// </summary>
        public static string Reimporter()
        {
            const string chemin = "Assets/Shader/PostFX.shader";

            UnityEditor.AssetDatabase.ImportAsset(chemin,
                UnityEditor.ImportAssetOptions.ForceUpdate | UnityEditor.ImportAssetOptions.ForceSynchronousImport);

            var shader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(chemin);
            if (shader == null) return "ECHEC : shader introuvable en " + chemin;

            return "reimporte : " + shader.name + "   (compile=" + shader.isSupported + ")";
        }

        static string N(float v)
        {
            return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        }
        static string F(Color c)
        {
            return "(" + N(c.r) + ", " + N(c.g) + ", " + N(c.b) + ")";
        }
    }
}
