using System.Text;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : QUELLE FREQUENCE DE DEFORMATION DONNE UN MUR LISIBLE ?
    ///
    /// POURQUOI CETTE MESURE, et pas un reglage au jugé.
    ///
    /// Le mur de 3 cellules se lit mal, et la cause est geometrique : l'enceinte se deforme
    /// trop FINEMENT. Mesure sur le dump de la forme — le bord ouest saute d'une cellule
    /// tous les 2,5 rangs, soit 12 marches sur 30 rangs.
    ///
    /// Or chaque marche cree une cellule EXPOSEE au sud, donc une face. Une face sur deux
    /// cellules et une marche tous les 2,5 rangs, cela fait une face presque partout :
    /// 61 cellules sur 133, soit 46 %, la ou une enceinte a cotes longs n'en montrerait
    /// qu'un tiers environ.
    ///
    /// D'ou l'alternance clair / sombre observee, et d'ou l'impression de blocs epars
    /// plutot que de mur.
    ///
    /// CE QUE MESURE CETTE SONDE. La fonction de deformation est DETERMINISTE : elle ne
    /// depend que du bruit de Perlin d'Unity et de la frequence. On peut donc l'evaluer
    /// pour plusieurs frequences et compter les marches de chacune, SANS toucher a la
    /// scene. C'est la seule facon de savoir ce qu'une frequence donnera avant de
    /// l'appliquer — et de choisir sur des nombres plutot que sur une impression.
    /// </summary>
    public static class SonderLaFrequenceDuMur
    {
        // Le bruit de facade, tel qu'il est ecrit dans GenerateurForet.
        static int Deformation(int parametre, int maximum, float decalage, float frequence)
        {
            float bruit = Mathf.PerlinNoise(parametre * frequence + decalage, decalage);
            return Mathf.RoundToInt(Mathf.Clamp((bruit - 0.5f) * 2.6f, -1f, 1f) * maximum);
        }

        public static string Rapport()
        {
            var sb = new StringBuilder();

            sb.AppendLine("=== MARCHES DE LA FACADE, SELON LA FREQUENCE ===");
            sb.AppendLine();
            sb.AppendLine("  fréquence   longueur d'onde   marches sur 23 rangs   longueur des paliers");
            sb.AppendLine();

            // La facade ouest fait 23 cellules (DEMI_CAMP 11 + 2 de deformation).
            const int RANGS = 23;
            const int MAXIMUM = 2;

            float[] essais = { 0.19f, 0.15f, 0.12f, 0.09f, 0.07f, 0.05f, 0.035f };

            foreach (float f in essais)
            {
                int precedent = Deformation(-11, MAXIMUM, 0.37f, f);
                int marches = 0;
                int dernierDepart = 0;
                int sommePaliers = 0;

                for (int i = -10; i <= 11; i++)
                {
                    int v = Deformation(i, MAXIMUM, 0.37f, f);
                    if (v != precedent)
                    {
                        marches++;
                        sommePaliers += (i + 11) - dernierDepart;
                        dernierDepart = i + 11;
                    }
                    precedent = v;
                }

                float onde = 1f / f;
                float palier = marches > 0 ? (float)sommePaliers / marches : RANGS;

                sb.AppendLine("    " + f.ToString("0.000").PadRight(10)
                            + onde.ToString("0.0").PadLeft(6) + " cellules"
                            + marches.ToString().PadLeft(14)
                            + palier.ToString("0.0").PadLeft(20) + " cellules");
            }

            sb.AppendLine();
            sb.AppendLine("  Aujourd'hui : 0,19 -> une longueur d'onde de 5,3 cellules, soit des");
            sb.AppendLine("  paliers de 2 a 3 cellules. Sur un mur de 3 cellules de haut, cela veut");
            sb.AppendLine("  dire une marche pour une face : impossible de lire une ligne continue.");
            sb.AppendLine();
            sb.AppendLine("  Les valeurs visees : des paliers de 5 cellules et plus, ce qui laisse");
            sb.AppendLine("  voir plusieurs cretes entre deux marches. L'enceinte reste IRREGULIERE");
            sb.AppendLine("  — c'est voulu, un mur droit ne se lit pas comme bati — mais ses");
            sb.AppendLine("  irregularites deviennent des ANGLES plutot que des dents de scie.");

            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/45. Sonder la frequence du mur")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
