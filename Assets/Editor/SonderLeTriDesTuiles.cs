using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : QUE CONTIENT VRAIMENT `TileData`, ET COMMENT TRIER UNE TUILE ?
    ///
    /// POURQUOI CETTE QUESTION PLUTOT QU'UNE SOLUTION SUPPOSEE.
    ///
    /// Le mur de 2,5D fait 3 cellules de haut, et deux murs qui se suivent vers le nord se
    /// chevauchent sur deux cellules. C'est le mur du SUD qui doit passer devant — l'ordre
    /// du peintre : on dessine le fond, puis ce qui est plus pres.
    ///
    /// Un Tilemap ordinaire ne le garantit pas : en mode `Chunk`, il dessine ses tuiles par
    /// paquets, dans leur ordre dans le paquet, et rien n'oblige un paquet a etre trie par
    /// Y. Le defaut dependrait donc de la taille du paquet — il apparaitrait sur certaines
    /// cellules et pas d'autres, ce qui est le pire des cas.
    ///
    /// La premiere tentative a ecrit `tileData.sortingOrder`. CE CHAMP N'EXISTE PAS : la
    /// compilation l'a dit, et c'est la seule bonne facon de l'apprendre. Cette sonde
    /// remplace la supposition par une liste : elle affiche les membres REELS de `TileData`
    /// et de `TilemapRenderer`, par reflexion, sur la version d'Unity installee.
    ///
    /// C'est la meme methode qui a montre que `Tile.tileAnchor` avait disparu, et que le
    /// pivot devait passer par l'importateur. Deviner un nom d'API coute une compilation et
    /// une correction ; le lire coute une sonde.
    /// </summary>
    public static class SonderLeTriDesTuiles
    {
        public static string Rapport()
        {
            var sb = new StringBuilder();

            sb.AppendLine("=== MEMBRES REELS DE TileData ===");
            sb.AppendLine();

            foreach (var champ in typeof(TileData).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object valeur = null;
                try { valeur = champ.GetValue(default(TileData)); }
                catch { valeur = "(non initialise)"; }

                sb.AppendLine("  " + champ.FieldType.Name.PadRight(14) + " " + champ.Name);
                sb.AppendLine("      valeur par defaut : " + valeur);
            }

            sb.AppendLine();
            sb.AppendLine("  -> Un champ de tri s'y trouve-t-il ? Si la liste n'en montre");
            sb.AppendLine("     aucun, le tri ne peut PAS venir de la tuile, et il faut");
            sb.AppendLine("     passer par `transform` — qui est bien present — ou par un");
            sb.AppendLine("     autre mecanisme.");
            sb.AppendLine();

            // --- le rendu, et ses modes ------------------------------------------
            sb.AppendLine("=== MEMBRES DE TilemapRenderer ===");
            sb.AppendLine();
            foreach (var p in typeof(TilemapRenderer).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!p.CanWrite) continue;
                sb.AppendLine("  " + p.PropertyType.Name.PadRight(16) + " " + p.Name);
            }

            sb.AppendLine();
            sb.AppendLine("  Les valeurs de `Mode` :");
            foreach (var v in System.Enum.GetNames(typeof(TilemapRenderer.Mode)))
                sb.AppendLine("      " + v);
            sb.AppendLine();

            // --- l'etat du calque de mur -----------------------------------------
            var go = GameObject.Find("Camp_Mur");
            if (go == null)
            {
                sb.AppendLine("=== « Camp_Mur » n'existe pas encore. ===");
                return sb.ToString();
            }

            var tm = go.GetComponent<Tilemap>();
            var rendu = go.GetComponent<TilemapRenderer>();

            sb.AppendLine("=== ETAT DU CALQUE DE MUR ===");
            sb.AppendLine("  ancre        : " + tm.tileAnchor);
            sb.AppendLine("  mode         : " + (rendu != null ? rendu.mode.ToString() : "AUCUN"));
            sb.AppendLine("  calque de tri: " + (rendu != null ? rendu.sortingLayerName : "-"));
            sb.AppendLine("  ordre        : " + (rendu != null ? rendu.sortingOrder.ToString() : "-"));
            sb.AppendLine();

            // Les tuiles posees : sont-elles du bon type ?
            var b = tm.cellBounds;
            int total = 0, triees = 0;
            for (int y = b.min.y; y <= b.max.y; y++)
                for (int x = b.min.x; x <= b.max.x; x++)
                {
                    var t = tm.GetTile(new Vector3Int(x, y, 0));
                    if (t == null) continue;
                    total++;
                    if (t is TuileTrieeParY) triees++;
                }

            sb.AppendLine("  cellules posees : " + total);
            sb.AppendLine("  dont TuileTrieeParY : " + triees);
            sb.AppendLine(triees == total
                ? "  -> toutes les cellules portent le tri par position."
                : "  -> ATTENTION : " + (total - triees) + " cellule(s) n'ont AUCUN tri,");
            if (triees != total)
                sb.AppendLine("     et leur ordre dependra du decoupage en paquets.");

            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/42. Sonder le tri des tuiles")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
