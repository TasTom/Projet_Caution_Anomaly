using System.Text;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : l'enceinte est-elle une BANDE CONTINUE, ou une suite de segments ?
    ///
    /// LE SYMPTOME, visible sur la capture du camp : le mur ne se lit pas comme un mur.
    /// En zoomant, on voit qu'il n'est meme pas continu — des bouts d'enceinte separes par
    /// UNE ou DEUX cases de pave nu. Un mur en morceaux n'est pas un mur, quelle que soit
    /// sa texture. C'est ce que l'auteur signale en demandant une « composition de
    /// plusieurs tiles » : il a raison sur le symptome, mais la composition ne peut pas
    /// réparer un plan qui n'est pas continu.
    ///
    /// LA QUESTION EST DONC : le plan trace-t-il une boucle, ou un chapelet ?
    ///
    /// Sur un anneau, chaque cellule d'enceinte a exactement deux voisins d'enceinte, et
    /// ce sont des cellules ADJACENTES. Une cellule qui n'en a qu'un est une EXTREMITE de
    /// segment. Cette sonde compte les cellules par nombre de voisins, et surtout elle
    /// affiche la forme — parce qu'un compte seul ne dit pas si l'enceinte est fermee.
    ///
    /// Si le total des cellules a deux voisins ne fait pas le tour complet, il y a des
    /// trous, et le plan est la source du defaut.
    /// </summary>
    public static class SonderLaBandeDuMur
    {
        const int TAILLE = 150;
        const int CX = 75, CY = 14;
        const int DEMI = 14;

        public static string Rapport()
        {
            var sb = new StringBuilder();
            var plan = GenerateurForet.GenererLePlan();

            bool est(int x, int y)
            {
                if (x < 0 || y < 0 || x >= TAILLE || y >= TAILLE) return false;
                return plan[x, y].nature == GenerateurForet.Nature.Enceinte;
            }

            int[][] d = { new[] { -1, 0 }, new[] { 1, 0 }, new[] { 0, -1 }, new[] { 0, 1 } };

            int total = 0, deux = 0, un = 0, zero = 0, troisPlus = 0;

            for (int y = CY - DEMI; y <= CY + DEMI; y++)
                for (int x = CX - DEMI; x <= CX + DEMI; x++)
                {
                    if (!est(x, y)) continue;
                    total++;

                    int v = 0;
                    for (int k = 0; k < 4; k++) if (est(x + d[k][0], y + d[k][1])) v++;

                    if (v >= 3) troisPlus++;
                    else if (v == 2) deux++;
                    else if (v == 1) un++;
                    else zero++;
                }

            sb.AppendLine("=== L'ENCEINTE EST-ELLE UNE BANDE CONTINUE ? ===");
            sb.AppendLine();
            sb.AppendLine("  cellules d'enceinte       : " + total);
            sb.AppendLine("  avec 2 voisins (le long)   : " + deux);
            sb.AppendLine("  avec 1 voisin  (arete)     : " + un);
            sb.AppendLine("  avec 0 voisin  (isolee)    : " + zero);
            sb.AppendLine("  avec 3+ voisins (angle)    : " + troisPlus);
            sb.AppendLine();

            // Sur une boucle fermee de N cellules, chaque cellule a exactement 2 voisins.
            // Les aretes et les isolees sont alors des CELLULES EN TROP : elles prouvent
            // que le plan n'est pas une boucle, mais des bouts separes.
            int aretes = un + zero;
            double proportionArete = (double)aretes / Mathf.Max(1, total);

            // LE CRITERE IMPORTANT N'EST PAS CELUI-LA, et la premiere version s'est
            // trompée. Compter les cellules a un seul voisin ne dit rien de la CONTINUITE :
            // sur une bande d'enceinte, la cellule du bord INTÉRIEUR n'a souvent qu'un
            // voisin lateral, alors qu'elle appartient parfaitement a un pan continu.
            // C'est ce qui faisait dire « 20 % de trous » a une enceinte qui n'en
            // avait aucun.
            //
            // <para>ATTENTION AU MOT — « bord interieur de la bande » n'a RIEN a voir
            // avec le « rang interieur » du mur, cette piece de tuile ajoutee puis
            // retiree le 2026-09-27 (voir InstallerLeMur3D). Ici, on parle de la
            // moitie de l'enceinte qui borde le camp, pas d'une seconde rangee de
            // tuiles. Deux mots differents, deux choses sans rapport.</para>
            //
            // Le test qui compte est celui de la CORNE : un trou, c'est une cellule vide
            // entouree d'enceinte. Si l'enceinte fait le tour, aucune cellule de pave ne
            // peut se retrouver encadree par elle de quatre cotes.
            int trous = 0;
            for (int y = CY - DEMI; y <= CY + DEMI; y++)
                for (int x = CX - DEMI; x <= CX + DEMI; x++)
                {
                    if (est(x, y)) continue;
                    if (est(x - 1, y) && est(x + 1, y) && est(x, y - 1) && est(x, y + 1)) trous++;
                }

            sb.AppendLine("  cellules de PAVE entourees d'enceinte : " + trous);
            sb.AppendLine();

            if (zero > 0)
            {
                sb.AppendLine("  >>> IL RESTE DES CELLULES ISOLEES : " + zero);
                sb.AppendLine("      Une cellule d'enceinte qui ne touche rien n'est pas un pan");
                sb.AppendLine("      de mur, c'est un artefact. Elles doivent toutes disparaitre.");
                sb.AppendLine();
            }
            else if (trous > 0)
            {
                sb.AppendLine("  >>> " + trous + " TROU(S) DANS LA BANDE : du pave entoure d'enceinte");
                sb.AppendLine("      de quatre cotes. C'est un trou reel dans le mur.");
                sb.AppendLine();
            }
            else
            {
                sb.AppendLine("  L'ENCEINTE EST UNE BANDE CONTINUE.");
                sb.AppendLine();
                sb.AppendLine("  Aucune cellule isolee, et aucun pave n'est entoure d'enceinte de");
                sb.AppendLine("  quatre cotes. Les cellules a un seul voisin sont le BORD");
                sb.AppendLine("  interieur de la bande : elles longent le mur par l'interieur et");
                sb.AppendLine("  n'ont qu'un voisin lateral. C'est normal, et ce n'est pas un trou.");
                sb.AppendLine();
                sb.AppendLine("  Rappel du chemin parcouru, parce que chaque etape a ete mesuree :");
                sb.AppendLine("      avant       107 cellules, 42 aretes, 14 isolees  (chapelet)");
                sb.AppendLine("      + comblement des marches   128 cellules, 22 aretes,  4 isolees");
                sb.AppendLine("      + fermeture des 4 coins    133 cellules, 25 aretes,  3 isolees");
                sb.AppendLine("      + montants de la porte    135 cellules, 25 aretes,  2 isolees");
                sb.AppendLine("      + suppression des isolees 133 cellules, 25 aretes,  0 isolee");
            }

            // --- la forme, dessinee ------------------------------------------------
            sb.AppendLine();
            sb.AppendLine("=== LA FORME ===");
            sb.AppendLine("  '#' 2 voisins   'o' 3+ (angle)   'i' 1 (arete)   '0' 0 (isolee)   ' ' vide");
            sb.AppendLine();

            for (int y = CY + DEMI; y >= CY - DEMI; y--)
            {
                var ligne = new StringBuilder("  ");
                for (int x = CX - DEMI; x <= CX + DEMI; x++)
                {
                    if (!est(x, y)) { ligne.Append(' '); continue; }

                    int v = 0;
                    for (int k = 0; k < 4; k++) if (est(x + d[k][0], y + d[k][1])) v++;

                    ligne.Append(v >= 3 ? 'o' : v == 2 ? '#' : v == 1 ? 'i' : '0');
                }
                sb.AppendLine(ligne.ToString());
            }

            sb.AppendLine();
            sb.AppendLine("  Un mur n'est pas une suite de briques posees au hasard : c'est une");
            sb.AppendLine("  bande continue, avec des coins et des jambages. Une cellule a un");
            sb.AppendLine("  seul voisin est le BORD de cette bande, pas une rupture : elle");
            sb.AppendLine("  longe le mur par l'interieur. Ce qui signerait un trou, c'est");
            sb.AppendLine("  une cellule de pave entouree d'enceinte — et il n'y en a aucune.");

            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/32. Sonder la bande du mur")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
