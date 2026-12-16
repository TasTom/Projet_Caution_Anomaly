using System.Text;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Met le mur en regard de ce que le joueur voit reellement.
    ///
    /// <para>La question « 3 unites de haut, est-ce bien ? » ne se repond pas dans
    /// l'absolu. Elle se repond en comparant la hauteur du mur a trois reperes qui,
    /// eux, ne sont pas des gostes : ce que la camera cadre, la taille du joueur, et
    /// la part de sol que le mur avale.</para>
    ///
    /// <para>Diagnostic pur : aucune ecriture, aucune pose.</para>
    /// </summary>
    public static class SonderLaHauteurDuMur
    {
        public static string Rapport()
        {
            var sb = new StringBuilder();
            var cam = Camera.main;
            if (cam == null) return "Camera.main introuvable.";

            float vue = cam.orthographicSize * 2f;
            float largeur = vue * cam.aspect;

            // --- 1. le joueur ----------------------------------------------------
            float joueurH = 0f, joueurL = 0f;
            var pl = GameObject.Find("Player");
            if (pl != null)
            {
                var sr = pl.GetComponentInChildren<SpriteRenderer>();
                if (sr != null) { joueurH = sr.bounds.size.y; joueurL = sr.bounds.size.x; }
            }

            // --- 2. le sol que le mur avale -------------------------------------
            var plan = GenerateurForet.GenererLePlan();
            const int TAILLE = 150, CX = 75, CY = 14, DEMI = 16;
            bool estEnceinte(int x, int y)
            {
                if (x < 0 || y < 0 || x >= TAILLE || y >= TAILLE) return false;
                return plan[x, y].nature == GenerateurForet.Nature.Enceinte;
            }
            bool estPierre(int x, int y)
            {
                if (x < 0 || y < 0 || x >= TAILLE || y >= TAILLE) return false;
                return plan[x, y].nature == GenerateurForet.Nature.Pierre;
            }

            int pierre = 0, masque = 0;
            for (int y = CY - DEMI; y <= CY + DEMI; y++)
                for (int x = CX - DEMI; x <= CX + DEMI; x++)
                {
                    if (!estPierre(x, y)) continue;
                    pierre++;
                    for (int d = 0; d <= 2; d++)
                        if (estEnceinte(x, y - d)) { masque++; break; }
                }

            // --- 3. le rapport ----------------------------------------------------
            const float MUR = 3f;
            sb.AppendLine("=== LA HAUTEUR DU MUR, MESUREE ===");
            sb.AppendLine();
            sb.AppendLine($"  hauteur du mur            : {MUR:0.0} unites   (face 2 + couronnement 1)");
            sb.AppendLine($"  hauteur du joueur         : {joueurH:0.00} unites");
            sb.AppendLine($"  le mur fait               : {MUR / Mathf.Max(0.01f, joueurH):0.0} x le joueur");
            sb.AppendLine();
            sb.AppendLine($"  camera : hauteur vue      : {vue:0.0} unites");
            sb.AppendLine($"           largeur vue       : {largeur:0.0} unites");
            sb.AppendLine($"  le mur occupe             : {MUR / vue * 100f:0.0} % de la hauteur de l'ecran");
            sb.AppendLine($"  le mur occupe             : {MUR / largeur * 100f:0.0} % de la largeur de l'ecran");
            sb.AppendLine();
            sb.AppendLine("=== LE SOL QUE LE MUR AVALE ===");
            sb.AppendLine();
            sb.AppendLine($"  sol du camp               : {pierre} cellules");
            sb.AppendLine($"  masquees par le mur       : {masque} cellules");
            sb.AppendLine($"  part jouable restante     : {pierre - masque} cellules"
                        + $"   ({(pierre - masque) * 100f / Mathf.Max(1, pierre):0.0} %)");
            sb.AppendLine();
            sb.AppendLine("  Le mur occupe 3 cellules de hauteur en PROJECTION : sa cellule");
            sb.AppendLine("  de sol, plus deux rangees au nord. Il cache donc le sol de ces");
            sb.AppendLine("  deux rangees la ou il passe. C'est la consequence normale d'un");
            sb.AppendLine("  batiment qu'on voit de haut, pas un defaut.");
            return sb.ToString();
        }
    }
}
