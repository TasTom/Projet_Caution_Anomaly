using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : le Tilemap accepte-t-il un ancre reglable, et quels calques de tri existe-t-il ?
    ///
    /// POURQUOI CETTE QUESTION, et pas une supposition.
    ///
    /// Le mur fait 3 cellules de haut, et son sprite a son PIVOT EN BAS. Unity dessine une
    /// tuile en posant le pivot de son sprite sur l'ANCRE de la cellule. Or l'ancre par
    /// defaut d'un Tilemap est le CENTRE de la cellule : le pied du mur se retrouverait
    /// donc a mi-hauteur de sa case, et les trois cellules du mur seraient decalees d'une
    /// demi-case vers le haut.
    ///
    /// `Tile.tileAnchor` n'existe plus dans Unity 6 — verifie en listant les proprietes
    /// reelles. Mais `Tilemap.tileAnchor` est une AUTRE propriete, au niveau du Tilemap
    /// entier, et elle s'applique a toutes ses tuiles. C'est exactement l'outil qu'il faut
    /// pour un calque dedie au mur : on la met a (0.5, 0), et le pied de chaque mur tombe
    /// sur le bas de sa cellule.
    ///
    /// Reste a savoir si elle est INSCRIPTIBLE. Une propriete en lecture seule ne leverait
    /// aucune erreur a la compilation, et l'ancre resterait au centre — un demi-decalage
    /// invisible sur une capture de la tuile seule, et bien visible en jeu.
    ///
    /// La sonde ecrit donc la valeur, la RELIT, et compare. C'est le seul controle qui
    /// tranche, et il a deja servi : c'est lui qui a montre que `Tile.tileAnchor` etait un
    /// no-op silencieux.
    /// </summary>
    public static class SonderLAncreDuTilemap
    {
        public static string Rapport()
        {
            var sb = new StringBuilder();

            sb.AppendLine("=== CALQUES DE TRI DU PROJET ===");
            sb.AppendLine();
            foreach (var calque in SortingLayer.layers)
                sb.AppendLine("  " + calque.id.ToString().PadLeft(12) + "   " + calque.name);
            sb.AppendLine();

            // Est-ce que « Mur » existe, et est-il AU-DESSUS de « Sol » ?
            int rangSol = -1, rangMur = -1;
            for (int i = 0; i < SortingLayer.layers.Length; i++)
            {
                if (SortingLayer.layers[i].name == "Sol") rangSol = i;
                if (SortingLayer.layers[i].name == "Mur") rangMur = i;
            }
            sb.AppendLine("  « Sol » rang " + rangSol + "   « Mur » rang " + rangMur);
            sb.AppendLine(rangMur > rangSol
                ? "  -> OK : Mur est au-dessus de Sol, le mur masquera le sol."
                : "  -> PROBLEME : le sol masquerait le mur.");
            sb.AppendLine();

            // --- l'ancre, sur un Tilemap de test ---------------------------------
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            Tilemap existe = null;
            foreach (var racine in scene.GetRootGameObjects())
                foreach (var tm in racine.GetComponentsInChildren<Tilemap>(true))
                    if (tm.name == "Camp_Mur") existe = tm;

            sb.AppendLine("=== L'ANCRE DU TILEMAP EST-ELLE INSCRIPTIBLE ? ===");
            sb.AppendLine();

            if (existe == null)
            {
                sb.AppendLine("  « Camp_Mur » n'existe pas encore. Impossible de tester");
                sb.AppendLine("  sans creer un Tilemap — lancer d'abord le menu 39.");
                return sb.ToString();
            }

            Vector3 avant = existe.tileAnchor;
            existe.tileAnchor = new Vector3(0.5f, 0f, 0f);
            Vector3 apres = existe.tileAnchor;

            sb.AppendLine("  avant  : " + avant);
            sb.AppendLine("  ecrit  : (0.5, 0.0, 0.0)");
            sb.AppendLine("  relu   : " + apres);
            sb.AppendLine();

            if (Mathf.Approximately(apres.y, 0f))
            {
                sb.AppendLine("  -> L'ANCRE EST INSCRIPTIBLE. Le pied du mur tombera sur le");
                sb.AppendLine("     bas de sa cellule, et les trois cellules du mur");
                sb.AppendLine("     occuperont exactement y, y+1 et y+2.");
            }
            else
            {
                sb.AppendLine("  -> L'ANCRE EST EN LECTURE SEULE. Elle reste a " + apres.y + ".");
                sb.AppendLine("     Il faut alors deplacer les sprites d'une demi-cellule a la");
                sb.AppendLine("     main, en les dessinant avec une marge en bas.");
            }
            sb.AppendLine();

            // --- ce qui est pose -------------------------------------------------
            int cellules = 0;
            var b = existe.cellBounds;
            for (int y = b.min.y; y <= b.max.y; y++)
                for (int x = b.min.x; x <= b.max.x; x++)
                    if (existe.GetTile(new Vector3Int(x, y, 0)) != null) cellules++;

            var rendu = existe.GetComponent<TilemapRenderer>();
            sb.AppendLine("=== CE QUI EST POSE SUR « Camp_Mur » ===");
            sb.AppendLine("  cellules      : " + cellules);
            sb.AppendLine("  calque de tri : " + (rendu != null ? rendu.sortingLayerName : "AUCUN RENDU"));
            sb.AppendLine("  ordre de tri  : " + (rendu != null ? rendu.sortingOrder : 0));
            sb.AppendLine("  ancre actuelle: " + existe.tileAnchor);

            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/40. Sonder l ancre du Tilemap")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
