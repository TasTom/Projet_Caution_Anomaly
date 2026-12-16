using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : A QUELLE FORME EST L'ENCEINTE DU CAMP ?
    ///
    /// Le plan la trace comme un anneau de cellules `Enceinte` sur le pourtour d'un carre
    /// 22x22. Ce que cette sonde dessine, c'est l'anneau REELLEMENT pose — parce que la
    /// difference entre les deux est tout l'objet du chantier.
    ///
    /// `SonderPaveDuCamp` a montre que le pavage du camp forme un SABLIER : 7 cellules de
    /// large au nord, 17 au centre, 257 cellules d'herbe cameinees entre les dalles. Un pavé
    /// qui s'étrangle n'est plus un rectangle, et CLAUDE.md §6 note que la lisibilité du
    /// plan repose sur des rectangles. Le camp est le premier lieu que le joueur voit : il
    /// doit se lire d'un coup d'œil.
    ///
    /// L'enceinte, elle, est deja posee en PREFABS — piliers aux extremites, briques entre
    /// (voir `PoserLaForet.PoserLeCamp`). Cette sonde compte donc ce qui est pose, et non ce
    /// que le plan prévoit, parce que les deux peuvent diverger.
    /// </summary>
    public static class SonderEnceinte
    {
        public static string Rapport()
        {
            var sb = new StringBuilder();

            var plan = GenerateurForet.GenererLePlan();

            sb.AppendLine("=== ENCEINTE : CE QUE LE PLAN PREVOIT ===");
            sb.AppendLine();

            int centreX = 75, centreY = 14;
            int d = GenerateurForet.DEMI_CAMP;

            for (int y = centreY + d + 1; y >= centreY - d - 1; y--)
            {
                var ligne = new StringBuilder("  ");
                for (int x = centreX - d - 1; x <= centreX + d + 1; x++)
                {
                    if (x < 0 || y < 0 || x >= 150 || y >= 150) { ligne.Append(' '); continue; }

                    var n = plan[x, y].nature;
                    ligne.Append(n == GenerateurForet.Nature.Enceinte ? '#'
                                : n == GenerateurForet.Nature.Pierre ? '.'
                                : n == GenerateurForet.Nature.Mur ? 'T' : ' ');
                }
                sb.AppendLine(ligne.ToString());
            }

            int cellulesEnceinte = 0;
            for (int x = 0; x < 150; x++)
                for (int y = 0; y < 150; y++)
                    if (plan[x, y].nature == GenerateurForet.Nature.Enceinte) cellulesEnceinte++;

            sb.AppendLine();
            sb.AppendLine("  legende : '#' enceinte   '.' pave du camp   'T' foret   espace libre");
            sb.AppendLine("  cellules d'enceinte dans le plan : " + cellulesEnceinte);
            sb.AppendLine("  demi-largeur du camp : " + d + "   soit " + (d * 2 + 1) + " de cote");

            sb.AppendLine();
            sb.AppendLine("=== ENCEINTE : CE QUI EST REELLEMENT POSE ===");
            sb.AppendLine();

            var camp = GameObject.Find("Camp_Enceinte");
            if (camp == null) { sb.AppendLine("  « Camp_Enceinte » introuvable."); return sb.ToString(); }

            var parNom = new System.Collections.Generic.SortedDictionary<string, int>();
            foreach (Transform enfant in camp.transform)
            {
                string nom = enfant.name;
                if (!parNom.ContainsKey(nom)) parNom[nom] = 0;
                parNom[nom]++;
            }

            int total = 0;
            foreach (var kv in parNom) total += kv.Value;

            sb.AppendLine("  objets sous Camp_Enceinte : " + total);
            sb.AppendLine();
            sb.AppendLine("  " + "prefabs".PadRight(34) + "occurrences");

            foreach (var kv in parNom)
                sb.AppendLine("  " + kv.Key.PadRight(34) + kv.Value);

            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/17. Sonder l'enceinte du camp")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
