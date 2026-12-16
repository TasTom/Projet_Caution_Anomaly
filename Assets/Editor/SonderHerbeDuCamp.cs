using System.Text;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : OU SONT EXACTEMENT LES CELLULES D'HERBE DU CAMP ?
    ///
    /// On a etabli que le plan en contient 102 dans la zone du camp, la ou il devrait
    /// n'y avoir que du pave. On sait aussi que le camp est pose en DERNIER passe, donc
    /// qu'il ecrase le sentier — ce qui devrait le laisser intact.
    ///
    /// La question qui reste, et c'est la seule utile : ces 102 cellules sont-elles
    /// REPARTIES ou CONTIGUES ? La forme dit de quelle passe elles viennent, et une forme
    /// vaut mieux qu'une hypothese.
    ///
    /// Une colonne continue qui traverse tout le camp vient d'un balayage vertical — le
    /// sentier, pose colonne par colonne. Des cellules isolees viennent d'une tache — les
    /// traces de l'anomalie. Et des cellules en bordure viennent de l'enceinte decalee.
    ///
    /// La sonde dessine le plan avec ses natures, ce qui est la seule maniere de voir la
    /// FORME. Compter « 102 cellules d'herbe » ne dit rien ; voir qu'elles forment trois
    /// colonnes verticales dit « c'est le sentier ».
    /// </summary>
    public static class SonderHerbeDuCamp
    {
        public static string Rapport()
        {
            var sb = new StringBuilder();
            var plan = GenerateurForet.GenererLePlan();

            const int CX = 75, CY = 14, DEMI = 13;

            sb.AppendLine("=== OU EST L'HERBE DANS LE CAMP ? ===");
            sb.AppendLine("  'P' pave    'E' enceinte    'h' herbe    '.' autre");
            sb.AppendLine();

            for (int y = CY + DEMI; y >= CY - DEMI; y--)
            {
                var ligne = new StringBuilder("  ");
                for (int x = CX - DEMI; x <= CX + DEMI; x++)
                {
                    var n = plan[x, y].nature;
                    ligne.Append(n == GenerateurForet.Nature.Pierre ? 'P'
                                : n == GenerateurForet.Nature.Enceinte ? 'E'
                                : n == GenerateurForet.Nature.Herbe ? 'h'
                                : '.');
                }
                sb.AppendLine(ligne.ToString());
            }

            // Les coordonnees exactes, pour ne pas avoir a les deviner sur le dessin.
            sb.AppendLine();
            sb.AppendLine("  coordonnees des cellules d'herbe dans le camp :");

            int compte = 0;
            for (int y = CY - DEMI; y <= CY + DEMI; y++)
            {
                var ligne = new StringBuilder("    ");
                bool vide = true;

                for (int x = CX - DEMI; x <= CX + DEMI; x++)
                {
                    if (plan[x, y].nature != GenerateurForet.Nature.Herbe) continue;
                    ligne.Append(x + ",");
                    vide = false;
                    compte++;
                }

                if (!vide) sb.AppendLine("y=" + y + " : " + ligne.ToString());
            }

            sb.AppendLine("  total : " + compte);
            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/18. Sonder l'herbe du camp")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
