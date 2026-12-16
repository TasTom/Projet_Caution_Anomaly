using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Dump le plan de l'enceinte en texte, pour le comparer au rendu.
    ///
    /// POURQUOI CE DUMP PLUTOT QU'UNE MESURE DIRECTE SUR LA CAPTURE.
    ///
    /// Le mur de l'enceinte ZIGZAGUE : sa deformation de Perlin le decale de deux cellules,
    /// et une colonne verticale unique sur la capture traverse donc le mur par intermittence
    /// — elle prend tantot la crete, tantot la face, tantot le pave derriere. Mesurer une
    /// colonne donne un profil en dents de scie qui ne dit rien, et c'est precisement ce que
    /// les trois dernieres mesures ont produit.
    ///
    /// Ce dump sort la FORME, cellule par cellule, avec la variante posee. On peut alors
    /// calculer ce que le rendu devrait montrer, et le comparer a la capture sans deviner
    /// ou se trouve le mur.
    ///
    /// Le format : une ligne par y decroissant, une colonne par x.
    ///
    ///     '#'  mur, variante EXPOSEE   (face visible)
    ///     '='  mur, variante COUVERTE  (face transparente)
    ///     ' '  pas de mur
    /// </summary>
    public static class DumperLEnceinte
    {
        const int CX = 75, CY = 14;
        const int DEMI = 14;
        const int TAILLE = 150;

        public static string Rapport()
        {
            var sb = new StringBuilder();

            var go = GameObject.Find("Camp_Mur");
            var tm = go != null ? go.GetComponent<Tilemap>() : null;

            sb.AppendLine("=== ENCEINTE : FORME ET VARIANTE ===");
            sb.AppendLine("  '#' face visible    '=' crete seule    ' ' pas de mur");
            sb.AppendLine();

            int total = 0, exposes = 0, couverts = 0;

            for (int y = CY + DEMI; y >= CY - DEMI; y--)
            {
                var ligne = new StringBuilder("  ");
                for (int x = CX - DEMI; x <= CX + DEMI; x++)
                {
                    if (tm == null) { ligne.Append('?'); continue; }

                    var t = tm.GetTile(new Vector3Int(x, y, 0));
                    if (t == null) { ligne.Append(' '); continue; }

                    total++;
                    if (t.name.Contains("couvert")) { ligne.Append('='); couverts++; }
                    else { ligne.Append('#'); exposes++; }
                }
                sb.AppendLine(ligne.ToString());
            }

            sb.AppendLine();
            sb.AppendLine("  total " + total + "   face visible " + exposes
                        + "   crete seule " + couverts);
            sb.AppendLine();

            // --- la lecture, colonne par colonne ---------------------------------
            //
            // Ce qui compte pour juger le rendu : dans une COLONNE, combien de cellules
            // portent une face, et combien de cretes s'empilent au-dessus d'elles.
            sb.AppendLine("=== LECTURE PAR COLONNE VERTICALE ===");
            sb.AppendLine();
            sb.AppendLine("  Une colonne ou la face est en BAS et les cretes AU-DESSUS est");
            sb.AppendLine("  correcte. Une colonne qui alterne face / crete / face / crete");
            sb.AppendLine("  signale que le masque n'a pas pris.");
            sb.AppendLine();

            int colonnesCorrectes = 0, colonnesAlternees = 0;

            for (int x = CX - DEMI; x <= CX + DEMI; x++)
            {
                var suite = new StringBuilder();
                int cellules = 0, alternances = 0;
                char precedent = ' ';

                for (int y = CY - DEMI; y <= CY + DEMI; y++)
                {
                    if (tm == null) break;
                    var t = tm.GetTile(new Vector3Int(x, y, 0));
                    if (t == null) continue;

                    char v = t.name.Contains("couvert") ? '=' : '#';
                    suite.Append(v);
                    cellules++;

                    // Une alternance = deux cellules adjacentes de variantes differentes.
                    // Sur une colonne correcte, il y en a AU PLUS UNE, entre la face du bas
                    // et la premiere crete.
                    if (precedent != ' ' && v != precedent) alternances++;
                    precedent = v;
                }

                if (cellules < 2) continue;

                if (alternances <= 1) colonnesCorrectes++;
                else
                {
                    colonnesAlternees++;
                    if (colonnesAlternees <= 6)
                        sb.AppendLine("  x=" + x + " : " + suite + "   " + alternances + " alternance(s)");
                }
            }

            sb.AppendLine();
            sb.AppendLine("  colonnes correctes  : " + colonnesCorrectes);
            sb.AppendLine("  colonnes alternees  : " + colonnesAlternees);
            sb.AppendLine();

            if (colonnesAlternees == 0)
                sb.AppendLine("  -> le masque produit bien une face par colonne, en bas.");
            else
                sb.AppendLine("  -> DES COLONNES ALTERNENT. Le masque ne fait pas son travail,");
            if (colonnesAlternees > 0)
                sb.AppendLine("     ou la variante couverte ne se distingue pas de l'exposee.");

            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/44. Dumper l enceinte")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
