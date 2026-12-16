using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Recense les tuiles de MUR du pack : ce qu'il faut pour batir une maison bloc par bloc.
    ///
    /// <para>Pourquoi : la demande « des maisons construites bloc par bloc » suppose
    /// des pieces qu'on assemble. Le projet en a 65 dans `TP Wall` — briques, angles,
    /// encadrement de porte, fenetre, cheminee — et personne ne les a recensees. On ne
    /// sait pas ce qu'on peut batir tant qu'on ne les a pas mesurees.</para>
    ///
    /// <para>Diagnostic pur : aucune ecriture, aucune pose.</para>
    /// </summary>
    public static class SonderLesTuilesDeMurDuPack
    {
        const string DOSSIER = "Assets/Assets Market/Pixel Art Top Down - Basic/Tile Palette/TP Wall";

        public static string Rapport()
        {
            var sb = new StringBuilder();
            var guids = AssetDatabase.FindAssets("t:TileBase", new[] { DOSSIER });

            var parTaille = new Dictionary<string, List<string>>();
            int sansSprite = 0, ok = 0;

            foreach (var g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var t = AssetDatabase.LoadAssetAtPath<TileBase>(path);
                string nom = System.IO.Path.GetFileNameWithoutExtension(path);
                if (!(t is Tile tile) || tile.sprite == null) { sansSprite++; continue; }
                ok++;
                string cle = $"{tile.sprite.rect.width}x{tile.sprite.rect.height}";
                if (!parTaille.ContainsKey(cle)) parTaille[cle] = new List<string>();
                parTaille[cle].Add(nom);
            }

            sb.AppendLine("=== LES TUILES DE MUR DU PACK ===");
            sb.AppendLine();
            sb.AppendLine($"  tuiles trouvees : {ok}   sans sprite : {sansSprite}");
            sb.AppendLine();
            sb.AppendLine("  --- par taille, en PIXELS (32 px = 1 cellule a PPU 32) ---");
            sb.AppendLine();

            var cles = new List<string>(parTaille.Keys);
            cles.Sort();
            foreach (var c in cles)
            {
                string[] dims = c.Split('x');
                float w = int.Parse(dims[0]) / 32f, h = int.Parse(dims[1]) / 32f;
                sb.AppendLine($"  {c,-10} = {w:0.0} x {h:0.0} cellules   ({parTaille[c].Count} piece(s))");
                var noms = new List<string>(parTaille[c]);
                noms.Sort();
                for (int i = 0; i < noms.Count && i < 6; i++)
                    sb.AppendLine($"        {noms[i]}");
                if (noms.Count > 6) sb.AppendLine($"        ... et {noms.Count - 6} autre(s)");
            }

            sb.AppendLine();
            sb.AppendLine("=== CE QUE CELA PERMET ===");
            sb.AppendLine();
            sb.AppendLine("  Une maison se bat par assemblages : murs, angles, encadrement de");
            sb.AppendLine("  porte, fenetre, cheminee. Le joueur peut la demonter piece par piece,");
            sb.AppendLine("  ce qui est la mecanique centrale de Moonlighter.");
            sb.AppendLine();
            sb.AppendLine("  C'est une difference de NATURE avec les trois facades generees :");
            sb.AppendLine("  celles-la sont des images de 5x4 cellules, indivisibles. Un bloc de");
            sb.AppendLine("  brique ne peut pas etre retire seul.");
            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/61. Sonder les tuiles de mur du pack")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
