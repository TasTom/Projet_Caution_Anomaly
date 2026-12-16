using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : COMMENT POSER UN SPRITE PLUS HAUT QUE SA CELLULE ?
    ///
    /// LE PIPE. Le mur 2.5D fait 32 x 96 px sur une cellule de 32 px, et sa face doit
    /// s'élever de deux cellules au-dessus du sol. C'est realise par l'ANCRAGE de la tuile.
    ///
    /// Or les assets ecrits par le projet — `pave_0`, et toutes les tuiles du pack —
    /// ne contiennent NI `m_Size` NI `m_TileAnchor`. Unity 6 les a retires du format, et
    /// un `FindProperty` sur ces noms renvoie null sans message. C'est pourquoi la premiere
    /// version de `InstallerLeMur3D` ecrivait une ancre fantome : elle ne levait aucune
    /// erreur, elle n'ecrivait rien, et l'asset restait vide.
    ///
    /// Cette sonde interroge l'asset par laVOIE OFFICIELLE — la propriete publique
    /// `Tile.tileAnchor` et `Tile.flags` — et affiche ce qu'Unity 6 accepte reellement.
    /// C'est la seule maniere de savoir si l'encrage est possible, sans deviner a partir d'un
    /// nom de champ qui n'existe plus.
    /// </summary>
    public static class SonderLEncrage
    {
        public static string Rapport()
        {
            var sb = new StringBuilder();

            var tuile = AssetDatabase.LoadAssetAtPath<TileBase>(
                "Assets/TileSheet/Mur3D/mur3d_0.asset") as Tile;

            sb.AppendLine("=== ENCRAGE : CE QUE UNITY 6 PERMET ===");
            sb.AppendLine();

            if (tuile == null)
            {
                sb.AppendLine("  tuile mur3d_0 introuvable.");
                return sb.ToString();
            }

            sb.AppendLine("  asset   : mur3d_0");
            sb.AppendLine("  sprite  : " + (tuile.sprite == null
                ? "AUCUN  << le sprite n'est pas lie"
                : tuile.sprite.name + "  " + tuile.sprite.rect.width + "x" + tuile.sprite.rect.height));
            sb.AppendLine("  collider: " + tuile.colliderType);
            sb.AppendLine("  flags   : " + tuile.flags);
            sb.AppendLine();

            // Les proprietes PUBLIQUES de Tile. C'est la liste reelle, pas celle qu'on
            // suppose d'apres la documentation d'une version anterieure.
            var type = typeof(Tile);
            sb.AppendLine("  PROPRIETES PUBLIQUES de UnityEngine.Tilemaps.Tile :");
            foreach (var p in type.GetProperties())
            {
                if (!p.CanRead) continue;
                object v;
                try { v = p.GetValue(tuile); }
                catch { v = "(illisible)"; }
                sb.AppendLine("      " + p.Name.PadRight(18) + " = " + v);
            }
            sb.AppendLine();

            // Ce que vaut l'espaceVertical du sprite : c'est la seule voie qui permette
            // reellement de faire deborder une tuile au-dessus de sa cellule.
            if (tuile.sprite != null)
            {
                var sprite = tuile.sprite;
                sb.AppendLine("  GEOMETRIE DU SPRITE :");
                sb.AppendLine("      bounds (unites locales) : " + sprite.bounds);
                sb.AppendLine("      centre                  : " + sprite.pivot);
                sb.AppendLine("      taille en cellules     : "
                            + (sprite.rect.width / sprite.pixelsPerUnit) + " x "
                            + (sprite.rect.height / sprite.pixelsPerUnit));
                sb.AppendLine();

                sb.AppendLine("  L'ANCRE, et ce qu'il faut en faire :");
                sb.AppendLine("      tile.tileAnchor compte en cellules depuis le coin");
                sb.AppendLine("      bas-gauche de la cellule. Pour un sprite de 3 cellules");
                sb.AppendLine("      a pivot central, il faut y = 1,5 pour que le bas du");
                sb.AppendLine("      sprite repose sur le sol.");
                sb.AppendLine();
                sb.AppendLine("      Si `tileAnchor` n'apparait pas dans la liste ci-dessus,");
                sb.AppendLine("      Unity 6 ne l'expose plus sur le ScriptableObject : il faut");
                sb.AppendLine("      alors passer par un GameObject et un SpriteRenderer, pose a");
                sb.AppendLine("      mi-chemin de la cellule — c'est la solution de repli.");
            }

            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/38. Sonder l encrage des tuiles")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
