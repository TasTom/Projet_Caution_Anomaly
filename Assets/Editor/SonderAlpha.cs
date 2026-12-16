using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Question precise, posee une fois : les 50 pieces de pierre sont-elles PLEINES ?
    ///
    /// Tout ce que fait l'habillage du sol depend de la reponse. Si une piece a des pixels
    /// transparents, elle laisse voir la couche inferieure — c'est-a-dire l'herbe — et
    /// c'est ainsi qu'on dessine une bordure : la pierre s'arrete, l'herbe passe dessous.
    /// Si elles sont toutes pleines, il n'y a aucune bordure possible par les tuiles, et il
    /// faut poser les bords autrement.
    ///
    /// L'alpha est la seule mesure qui tranche, parce que le paquet ne decoupe pas ses
    /// formes au trait : les pixels transparents sont exactement ce qui n'est PAS la forme.
    /// </summary>
    public static class SonderAlpha
    {
        const string DOSSIER = "Assets/Assets Market/Pixel Art Top Down - Basic/Tile Palette/TP Stone Ground";

        /// <summary>Pour chaque piece : la forme, ligne par ligne, en clair.</summary>
        public static string Rapport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== Forme reelle des 50 pieces de pierre (alpha) ===");
            sb.AppendLine("  '#' = opaque (la forme)   '.' = transparent (le vide)");
            sb.AppendLine();

            foreach (var g in AssetDatabase.FindAssets("t:TileBase", new[] { DOSSIER }))
            {
                string chemin = AssetDatabase.GUIDToAssetPath(g);
                string nom = System.IO.Path.GetFileNameWithoutExtension(chemin);
                var t = AssetDatabase.LoadAssetAtPath<Tile>(chemin);
                if (t == null || t.sprite == null) continue;

                LectureTuiles.Ouvrir(t.sprite.texture);

                Vector2Int taille = LectureTuiles.Taille(t);
                int opaques = 0;

                var lignes = new StringBuilder[taille.y];
                for (int py = taille.y - 1; py >= 0; py--)
                {
                    var l = new StringBuilder();
                    for (int px = 0; px < taille.x; px++)
                    {
                        Color? c = LectureTuiles.Couleur(t, px, py);
                        bool plein = c.HasValue && c.Value.a > 0.5f;
                        if (plein) opaques++;
                        l.Append(plein ? '#' : '.');
                    }
                    lignes[py] = l;
                }

                int total = taille.x * taille.y;
                sb.AppendLine(nom.PadRight(30) + " opaques " + opaques + "/" + total
                            + "  (" + (100f * opaques / total).ToString("0") + " %)");
                for (int py = taille.y - 1; py >= 0; py--) sb.AppendLine("    " + lignes[py]);
            }

            LectureTuiles.FermerTout();
            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/7. Sonder l'alpha des tuiles")]
        public static void Menu()
        {
            Debug.Log(Rapport());
        }
    }
}
