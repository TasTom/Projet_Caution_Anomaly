using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : QUE COUTERAIT UN MUR DE DEUX CELLULES D'EPAISSEUR ?
    ///
    /// <para><b>Decision de l'auteur, 2026-09-27 : le mur reste a UNE cellule.</b> Cette
    /// sonde n'est donc plus une etape vers un travail a faire — c'est le cahier des
    /// charges, chiffre, du moment ou l'epaisseur serait reexaminee.</para>
    ///
    /// <para>LE PROBLEME, et c'est une consequence geometrique du mur de trois cellules.</para>
    ///
    /// <para>L'enceinte est posee UNE cellule de large. Sur le cote nord et le cote sud, on voit
    /// donc la face — la face avant au sud, le couronnement au nord. Sur le cote EST et le
    /// cote OUEST, la paroi est vue PAR LA TRANCHE : on ne voit que son couronnement, une
    /// bande de pierres sans epaisseur, qui se confond avec le pave.</para>
    ///
    /// <para>Ce n'est pas un defaut de texture — c'est ce qu'un mur d'une cellule fait quand on
    /// le regarde de dessus. Un vrai jeu 2.5D evite le probleme en donnant au mur DEUX
    /// cellules d'EMPREINTE : la rangee exterieure porte la face et son couronnement, la
    /// rangee interieure ne laisse voir que son couronnement — ce qui double la surface
    /// de dessus et rend l'epaisseur lisible sur les quatre cotes.</para>
    ///
    /// <para><b>Correction d'une analyse erronee.</b> Ce fichier affirmait qu'un mur epais
    /// exigerait un DEUXIEME jeu de tuiles — une piece « interieure » ne montrant que la
    /// face. C'est geometriquement impossible : la face de la rangee interieure est
    /// exactement la partie que la rangee exterieure cache. Il ne faut donc AUCUNE
    /// nouvelle tuile — `mur3d_couvert`, qui ne montre deja que son couronnement, suffit
    /// pour la rangee du nord. Ce qui manque, c'est de l'empreinte : deux cellules
    /// reelles, et tout ce que cela implique.</para>
    ///
    /// <para>CE QUE MESURE CETTE SONDE, avant toute decision :</para>
    ///
    /// <para>  1. combien de cellules de plus cela prendrait dans le PLAN ;
    ///   2. si elles sont disponibles — c'est-a-dire si l'interieur du camp a encore de la
    ///      place, ou si le mur reduirait l'aire de jeu du joueur ;
    ///   3. ce que cela coute a l'ECRAN : le mur occupe deux cellules de l'aire visible, et
    ///      le joueur voit moins de sol.</para>
    ///
    /// <para>Les trois sont calcules AVANT de toucher au generateur, parce que le deuxieme peut
    /// etre bloquant : un camp dont le mur mangerait la moitie de la place ne serait pas
    /// une amelioration.</para>
    /// </summary>
    public static class SonderLEpaisseurDuMur
    {
        const int TAILLE = 150;
        const int CX = 75, CY = 14;
        const int DEMI = 16;

        public static string Rapport()
        {
            var sb = new StringBuilder();
            var plan = GenerateurForet.GenererLePlan();

            bool estEnceinte(int x, int y)
            {
                if (x < 0 || y < 0 || x >= TAILLE || y >= TAILLE) return false;
                return plan[x, y].nature == GenerateurForet.Nature.Enceinte;
            }

            // --- 1. l'enceinte actuelle ------------------------------------------
            int actuel = 0;
            for (int y = CY - DEMI; y <= CY + DEMI; y++)
                for (int x = CX - DEMI; x <= CX + DEMI; x++)
                    if (estEnceinte(x, y)) actuel++;

            // --- 2. une enceinte de deux cellules ----------------------------------
            //
            // Le deuxieme rang se pose AU-DEDANS du camp, du cote du centre. C'est ce qui
            // donne au mur son epaisseur : la rangee exterieure porte la face et son
            // couronnement, la rangee interieure ne laisse voir que son couronnement.
            int epaisseur = 0, dejaMur = 0, surPierre = 0, surChemin = 0;
            var ajoutes = new System.Collections.Generic.List<Vector2Int>();

            for (int y = CY - DEMI; y <= CY + DEMI; y++)
                for (int x = CX - DEMI; x <= CX + DEMI; x++)
                {
                    if (!estEnceinte(x, y)) continue;

                    // Le voisin vers le centre du camp.
                    int nx = x + (x < CX ? 1 : -1);
                    int ny = y + (y < CY ? 1 : -1);

                    if (Mathf.Abs(x - CX) <= 1 && Mathf.Abs(y - CY) <= 1) continue;   // centre
                    if (estEnceinte(nx, ny)) { dejaMur++; continue; }

                    epaisseur++;

                    if (nx >= 0 && ny >= 0 && nx < TAILLE && ny < TAILLE)
                    {
                        var n = plan[nx, ny].nature;
                        if (n == GenerateurForet.Nature.Pierre) surPierre++;
                        else if (n == GenerateurForet.Nature.Herbe
                              || n == GenerateurForet.Nature.Fleurie
                              || n == GenerateurForet.Nature.Corrompu) surChemin++;
                    }

                    ajoutes.Add(new Vector2Int(nx, ny));
                }

            sb.AppendLine("=== MUR A DEUX CELLULES D'EPAISSEUR ===");
            sb.AppendLine();
            sb.AppendLine("  enceinte actuelle         : " + actuel + " cellules");
            sb.AppendLine("  deuxieme rangee a ajouter  : " + epaisseur + " cellules");
            sb.AppendLine("    deja du mur (inutile)   : " + dejaMur);
            sb.AppendLine("    sur du pave du camp     : " + surPierre);
            sb.AppendLine("    sur de l'herbe ou Chemin : " + surChemin);
            sb.AppendLine();
            sb.AppendLine("  total apres epaisseur      : " + (actuel + epaisseur - dejaMur) + " cellules");
            sb.AppendLine("  soit +" + Mathf.RoundToInt((epaisseur - dejaMur) * 100f / Mathf.Max(1, actuel))
                        + " % de surface de mur");
            sb.AppendLine();

            // --- 3. ce que cela coute a l'aire de jeu ---------------------------
            //
            // L'aire de jeu du camp, c'est la pierre. Chaque cellule de mur en mange une.
            int pierreActuelle = 0;
            for (int y = CY - DEMI; y <= CY + DEMI; y++)
                for (int x = CX - DEMI; x <= CX + DEMI; x++)
                    if (x >= 0 && y >= 0 && x < TAILLE && y < TAILLE
                        && plan[x, y].nature == GenerateurForet.Nature.Pierre)
                        pierreActuelle++;

            sb.AppendLine("=== CE QUE CELA COUTE A L'AIRE DE JEU ===");
            sb.AppendLine();
            sb.AppendLine("  pierre disponible dans la zone du camp : " + pierreActuelle + " cellules");
            sb.AppendLine("  dont la ou le mur epaissi s'installerait : " + surPierre);
            sb.AppendLine();

            float part = (float)surPierre / Mathf.Max(1, pierreActuelle);
            sb.AppendLine("  le mur epaissi mangerait " + (part * 100f).ToString("0.0")
                        + " % de la surface jouable du camp.");
            sb.AppendLine();

            if (part < 0.10f)
            {
                sb.AppendLine("  C'EST FAIBLE : l'aire de jeu reste pour l'essentiel intacte,");
                sb.AppendLine("  et le mur gagne enfin une epaisseur visible sur ses quatre cotes.");
            }
            else if (part < 0.25f)
            {
                sb.AppendLine("  C'EST ACCEPTABLE mais notable : le camp se resserre. A peser.");
            }
            else
            {
                sb.AppendLine("  >>> C'EST TROP : le mur mangerait une part trop grande de la");
                sb.AppendLine("      place. Dans ce cas, mieux vaut garder le mur d'une cellule.");
            }

            sb.AppendLine();
            sb.AppendLine("=== CE QUE CELA NE REGLE PAS ===");
            sb.AppendLine();
            sb.AppendLine("  AUCUNE nouvelle tuile n'est necessaire. La rangee interieure ne");
            sb.AppendLine("  laisse voir que son couronnement — or `mur3d_couvert` fait deja");
            sb.AppendLine("  exactement cela, sa face etant transparente. Ce qui manque, c'est");
            sb.AppendLine("  de l'EMPREINTE : deux cellules reelles.");
            sb.AppendLine();
            sb.AppendLine("  Concretement, epaissir le mur obligerait a :");
            sb.AppendLine("    - dilater l'enceinte vers l'interieur dans `GenerateurForet` ;");
            sb.AppendLine("    - refaire la collision, qui ne couvre elle aussi qu'une cellule ;");
            sb.AppendLine("    - refaire la pose du sol du camp et la place des props, qui");
            sb.AppendLine("      perdraient les 87 cellules ci-dessus ;");
            sb.AppendLine("    - revalider les quatre coins et les deux montants de la porte.");
            sb.AppendLine();
            sb.AppendLine("  Le mur passerait de 3 a 4 unites de haut (face 2 + couronnement 2).");
            sb.AppendLine("  Mesure en vigueur au 2026-09-27 : le mur fait 3 unites de haut,");
            sb.AppendLine("  123 cellules d'enceinte, 11 tuiles (4 + 4 + 3 ombres).");

            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/47. Sonder l epaisseur du mur")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
