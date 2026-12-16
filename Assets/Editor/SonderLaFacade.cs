using System.Text;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : la sequence des coordonnees de facade est-elle continue ?
    ///
    /// POURQUOI LA SONDE PRECEDENTE NE VOYAIT RIEN. `SonderLaBandeDuMur` compte des
    /// aretes, et le lissage de `DeformationDeFacade` n'en a pas cree. Cela pouvait
    /// signifier deux choses tres differentes : soit le lissage ne fait rien, soit les
    /// aretes ont une AUTRE cause. Deviner entre les deux, c'est perdre une heure.
    ///
    /// On mesure donc la chose meme qu'on a changee : la SUITE des coordonnees. On
    /// affiche y(x) pour chaque x de la facade nord, colonne par colonne, avec l'ecart
    /// d'une colonne a l'autre. Une facade continue a un ecart de 0 ou 1 partout ; un
    /// saut de 2 ou plus la casse.
    ///
    /// C'est la sortie la plus directe possible : pas d'interpretation, pas de seuil. On
    /// voit la fonction.
    /// </summary>
    public static class SonderLaFacade
    {
        const int DEMI = 11;
        const int DEFORMATION = 2;
        const int CX = 75;

        public static string Rapport()
        {
            var sb = new StringBuilder();

            sb.AppendLine("=== FACADE NORD : y(x) colonne par colonne ===");
            sb.AppendLine();
            sb.AppendLine("  d = " + DEMI + "   DEFORMATION = " + DEFORMATION);
            sb.AppendLine("  base y = " + (14 + DEMI));
            sb.AppendLine();

            int[] bases = { 0, 1, 2, 3 };
            float[] decalages = { 0.19f, 0.71f, 0.37f, 0.53f };
            string[] noms = { "nord-haut", "sud-bas", "ouest-gauche", "est-droite" };

            for (int f = 0; f < 4; f++)
            {
                sb.AppendLine("  --- " + noms[f] + " (decalage " + decalages[f] + ") ---");

                var ligne = new StringBuilder("    x    :");
                var valeurs = new StringBuilder("    y    :");
                var ecarts = new StringBuilder("    ecart:");

                int precedente = int.MinValue;
                int maxEcart = 0;
                int nSauts = 0;

                for (int i = -DEMI - DEFORMATION; i <= DEMI + DEFORMATION; i++)
                {
                    int v = Mathf.RoundToInt(Mathf.Clamp(
                        (Mathf.PerlinNoise(i * 0.19f + decalages[f], decalages[f]) - 0.5f) * 2.6f,
                        -1f, 1f) * DEFORMATION);

                    ligne.Append(i.ToString().PadLeft(5));
                    valeurs.Append((14 + DEMI + v).ToString().PadLeft(5));

                    int e = 0;
                    if (precedente != int.MinValue)
                    {
                        e = Mathf.Abs(v - precedente);
                        if (e > 1) nSauts++;
                        maxEcart = Mathf.Max(maxEcart, e);
                    }
                    ecarts.Append((precedente == int.MinValue ? "-" : e.ToString()).PadLeft(5));
                    precedente = v;
                }

                sb.AppendLine(ligne.ToString());
                sb.AppendLine(valeurs.ToString());
                sb.AppendLine(ecarts.ToString());
                sb.AppendLine("    -> saut max : " + maxEcart
                            + "   nombre de sauts > 1 : " + nSauts);
                sb.AppendLine();
            }

            sb.AppendLine("=== CE QUE CELA DIT ===");
            sb.AppendLine();
            sb.AppendLine("  Si le saut max vaut 1 partout, les facades sont continues et");
            sb.AppendLine("  l'enceinte devrait etre une boucle. Si le saut max vaut 2, il y a");
            sb.AppendLine("  encore des trous — et le lissage de DeformationDeFacade est soit");
            sb.AppendLine("  absent, soit cale sur la mauvaise comparaison.");
            sb.AppendLine();
            sb.AppendLine("  ATTENTION : ces lignes montrent le bruit BRUT, sans le lissage");
            sb.AppendLine("  applique dans le code. C'est voulu : on veut voir l'ecart brut,");
            sb.AppendLine("  puisque c'est lui que le lissage doit supprimer.");

            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/33. Sonder la facade")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
