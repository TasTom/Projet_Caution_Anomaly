using System.Text;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : que repose VRAIMENT `PoserLaForet` sur l'enceinte du camp ?
    ///
    /// LE BUG, et il vient de la derniere correction.
    ///
    /// Le test d'extremite est ecrit depuis le point de vue du Voisinage :
    ///
    ///     estExtremite = !EstEnceinte(x-1,y) || !EstEnceinte(x+1,y)
    ///                  || !EstEnceinte(x,y-1) || !EstEnceinte(x,y+1)
    ///
    /// Il dit « un element dont les deux voisins alignes sont aussi des murs est un
    /// remplissage ; sinon c'est une extremite ». Mais sur un ANNEAU, ce test est vrai
    /// pour la TOTALITE des cellules, pas pour quelques-unes.
    ///
    /// Pourquoi. Prenons une cellule du mur sur un course horizontale : ses voisins
    /// gauche et droite sont bien de l'enceinte, mais ses voisins haut et bas ne le sont
    /// pas — le haut pointe vers l'exterieur du camp, le bas vers l'interieur. Il suffit
    /// donc qu'UN voisin sorte de l'enceinte pour que `estExtremite` vaille vrai, et il y
    /// en a toujours deux. Le OU rend le test vrai partout.
    ///
    /// Consequence mesuree : 105 piliers poses sur 107 cellules d'enceinte. Le parement en
    /// tuiles est donc pose — 107 tuiles, couverture 100 % — puis MASQUE sous un pilier ou
    /// une stele presque partout. Ce qu'on voit du « mur » n'est pas le mur : ce sont des
    /// assets de pilier et de stele. C'est exactement ce que l'auteur signale.
    ///
    /// CE QUE LA SONDE DIT, et qu'on ne devine pas : elle recompute le plan de la meme
    /// facon que le generateur et compte, pour chaque cellule d'enceinte, ce que la
    /// regle actuelle choisirait. On compare aussi avec la regle CORRECTE — un angle est
    /// une cellule dont les deux voisins d'enceinte sont PERPENDICULAIRES, et non opposes.
    /// </summary>
    public static class SonderLeMurDuCamp
    {
        const int TAILLE = 150;
        const int CX = 75, CY = 14;
        const int DEMI = 14;   // un peu plus large que DEMI_CAMP, pour englober l'enceinte

        static GenerateurForet.Cellule[,] _plan;

        public static string Rapport()
        {
            var sb = new StringBuilder();

            // On regenere le plan par la meme porte que le generateur — c'est la seule
            // facon d'avoir exactement les memes cellules. La sonde ne touche pas a la
            // scene : elle ne fait que lire le plan et compter.
            _plan = GenerateurForet.GenererLePlan();

            bool estCeinte(int x, int y)
            {
                if (x < 0 || y < 0 || x >= TAILLE || y >= TAILLE) return false;
                return _plan[x, y].nature == GenerateurForet.Nature.Enceinte;
            }

            int total = 0, parRegleActuelle = 0, angles = 0, lignes = 0, isoles = 0;

            for (int y = CY - DEMI; y <= CY + DEMI; y++)
                for (int x = CX - DEMI; x <= CX + DEMI; x++)
                {
                    if (!estCeinte(x, y)) continue;
                    total++;

                    // --- la regle actuelle ---------------------------------------------
                    bool estExtremite = !estCeinte(x - 1, y) || !estCeinte(x + 1, y)
                                     || !estCeinte(x, y - 1) || !estCeinte(x, y + 1);
                    bool tousLesTrois = (x + y) % 3 == 0;
                    if (estExtremite || tousLesTrois) parRegleActuelle++;

                    // --- la regle correcte : un angle a deux voisins PERPENDICULAIRES ----
                    bool g = estCeinte(x - 1, y);
                    bool d = estCeinte(x + 1, y);
                    bool b = estCeinte(x, y - 1);
                    bool h = estCeinte(x, y + 1);
                    int voisins = (g ? 1 : 0) + (d ? 1 : 0) + (b ? 1 : 0) + (h ? 1 : 0);

                    // deux voisins opposes = une course droite, pas un angle
                    if ((g && d && !b && !h) || (b && h && !g && !d)) lignes++;
                    else if (voisins >= 3) angles++;      // un embranchement, rare mais possible
                    else if (voisins <= 1) isoles++;
                    else angles++;                        // deux voisins perpendiculaires
                }

            sb.AppendLine("=== MUR DE L'ENCEINTE : CE QUE CHAQUE REGLE POSE ===");
            sb.AppendLine();
            sb.AppendLine("  cellules d'enceinte dans le plan : " + total);
            sb.AppendLine();
            sb.AppendLine("  REGLE ACTUELLE  — « un voisin sort de l'enceinte »");
            sb.AppendLine("      pose un pilier sur : " + parRegleActuelle + " cellules"
                        + "   (" + (parRegleActuelle * 100 / Mathf.Max(1, total)) + " %)");
            if (parRegleActuelle > total / 2)
            {
                sb.AppendLine();
                sb.AppendLine("      >>> LE PAREMENT EST MASQUE. Le test est vrai sur tout un");
                sb.AppendLine("          anneau, parce qu'une cellule de course droite a TOUJOURS");
                sb.AppendLine("          deux voisins qui sortent de l'enceinte (l'exterieur et");
                sb.AppendLine("          l'interieur). Ce qu'on voit n'est donc pas le mur en tuiles,");
                sb.AppendLine("          mais des piliers et des steles poses dessus.");
            }
            sb.AppendLine();
            sb.AppendLine("  REGLE CORRECTE — angle = deux voisins d'enceinte PERPENDICULAIRES");
            sb.AppendLine("      angles a traiter   : " + angles);
            sb.AppendLine("      courses droites    : " + lignes);
            sb.AppendLine("      isolees            : " + isoles);
            sb.AppendLine();
            sb.AppendLine("      soit " + (angles * 100 / Mathf.Max(1, total))
                        + " % de l'enceinte, la ou la regle actuelle en traite "
                        + (parRegleActuelle * 100 / Mathf.Max(1, total)) + " %.");
            sb.AppendLine();

            // La FORME, dessinee. Compter ne suffit pas : il faut voir si l'enceinte est
            // un anneau regulier, ou si la deformation de Perlin l'a hachée. Le cas est
            // different — un anneau a 4 angles, une hachure en a partout — et la regle a
            // poser les piliers ne peut pas etre la meme.
            sb.AppendLine("=== LA FORME REELLE DE L'ENCEINTE ===");
            sb.AppendLine("  '#' enceinte    'o' angle   '.' parcours droit    ' ' vide");
            sb.AppendLine();

            int[][] decalages = { new[] { -1, 0 }, new[] { 1, 0 }, new[] { 0, -1 }, new[] { 0, 1 } };

            for (int y = CY + DEMI; y >= CY - DEMI; y--)
            {
                var ligne = new StringBuilder("  ");
                for (int x = CX - DEMI; x <= CX + DEMI; x++)
                {
                    if (!estCeinte(x, y)) { ligne.Append(' '); continue; }

                    bool[] v = new bool[4];
                    for (int d = 0; d < 4; d++)
                        v[d] = estCeinte(x + decalages[d][0], y + decalages[d][1]);

                    int n = (v[0] ? 1 : 0) + (v[1] ? 1 : 0) + (v[2] ? 1 : 0) + (v[3] ? 1 : 0);
                    bool opposee = (v[0] && v[1] && !v[2] && !v[3]) || (v[2] && v[3] && !v[0] && !v[1]);

                    ligne.Append(opposee ? '.' : (n <= 1 ? 'i' : 'o'));
                }
                sb.AppendLine(ligne.ToString());
            }

            sb.AppendLine();
            sb.AppendLine("  'i' = isolee (0 ou 1 seul voisin). Sur un anneau REGULIER il n'y en");
            sb.AppendLine("  a pas une seule : chaque cellule a 2 voisins, et ils sont opposes");
            sb.AppendLine("  sauf aux 4 coins. Beaucoup de 'i' et de '.' → l'enceinte est");
            sb.AppendLine("  HACHÉE, pas un tour. C'est la deformation de Perlin, d'amplitude 2.");
            sb.AppendLine();
            sb.AppendLine("  Conséquence pour la pose : sur une enceinte hachée, un pilier sur");
            sb.AppendLine("  chaque 'angle' poserait encore beaucoup trop de monde. La regle a");
            sb.AppendLine("  retenir est alors : un pilier uniquement la ou l'enceinte TOURNE");
            sb.AppendLine("  vraiment — c'est-a-dire la ou il y a 3 voisins ou plus, ou la ou la");
            sb.AppendLine("  cellule n'a qu'un voisin (une pointe).");
            sb.AppendLine();
            sb.AppendLine("  Le reste recoit le PAREMENT EN TUILE, et rien d'autre : c'est ce qui");
            sb.AppendLine("  rend le mur continu et visible.");

            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/31. Sonder le mur du camp")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
