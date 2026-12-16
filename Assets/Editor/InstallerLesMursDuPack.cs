using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Installe les 61 pieces du pack comme TUILES exploitables.
    ///
    /// <para><b>POURQUOI UNE POSE PAR SCRIPT NE SUFFIT PAS.</b> Une Tilemap ne
    /// dessine que des `Tile`, et `Tile` est un ASSET — pas un sprite. Les 61 PNG
    /// de `MurPack` sont donc, tant qu'on ne fait rien, des images que rien ne peut
    /// poser. C'est exactement ce qui s'est passe : la premiere construction a
    /// annonce « 0 pieces » et « 0 maisons », sans erreur.</para>
    ///
    /// <para>Le meme probleme avait ete resolu pour le mur 2.5D par
    /// `InstallerLeMur3D`. On ne l'ecrit pas deux fois : cette classe lit les
    /// reglages d'un seul endroit, et les deux y Packard le pivot.</para>
    ///
    /// <para><b>LE PIVOT, et c'est ce qui distingue une piece d'une autre.</b> Une
    /// piece de mur doit poser son bas sur le bas de la cellule, comme le mur du
    /// camp. Une piece de couronnement, en revanche, est un bandeau qui se pose
    /// PAR-DESSUS : son bas ne doit pas toucher le sol. On regle donc le pivot
    /// centre pour tout le jeu — les pieces du pack sont des elements de facade,
    /// pas des batiments.</para>
    /// </summary>
    public static class InstallerLesMursDuPack
    {
        const string DOSSIER = "Assets/TileSheet/MurPack";
        const float PPU = 32f;

        public static string Installer()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== LES 61 PIECES DU PACK, INSTALLEES COMME TUILES ===");
            sb.AppendLine();

            var sources = AssetDatabase.FindAssets("t:Texture2D", new[] { DOSSIER });
            sb.AppendLine($"  images trouvees : {sources.Length}");
            sb.AppendLine();

            int ok = 0, ignores = 0;
            foreach (var g in sources)
            {
                string cheminImage = AssetDatabase.GUIDToAssetPath(g);
                string cheminTuile = cheminImage.Replace(".png", ".asset");

                if (InstallerUne(cheminImage, cheminTuile)) ok++;
                else ignores++;
            }

            sb.AppendLine();
            sb.AppendLine($"  tuiles installees : {ok} / {sources.Length}");
            if (ok == 0)
                sb.AppendLine("  >>> AUCUNE tuile : le village ne pourra pas se batir.");
            sb.AppendLine();
            sb.AppendLine("  Le PIVOT est au CENTRE, unlike au mur 2.5D du camp qui est");
            sb.AppendLine("  ancre en bas. Les pieces du pack sont des ELEMENTS DE FACADE :");
            sb.AppendLine("  un jambage se pose sur sa cellule, il ne se hisse pas au-dessus.");
            return sb.ToString();
        }

        static bool InstallerUne(string cheminImage, string cheminTuile)
        {
            var importeur = AssetImporter.GetAtPath(cheminImage) as TextureImporter;
            if (importeur == null) return false;

            importeur.textureType = TextureImporterType.Sprite;
            importeur.spriteImportMode = SpriteImportMode.Single;
            importeur.spritePixelsPerUnit = PPU;
            importeur.filterMode = FilterMode.Point;              // une brique floue n'est pas une brique
            importeur.textureCompression = TextureImporterCompression.Uncompressed;
            importeur.mipmapEnabled = false;
            importeur.wrapMode = TextureWrapMode.Clamp;
            importeur.alphaIsTransparency = true;
            ReglerLePivot(cheminImage);
            importeur.SaveAndReimport();

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(cheminImage);
            if (sprite == null) return false;

            // La tuile doit etre une `TuileTrieeParY`, comme toutes les autres du
            // projet : c'est elle qui porte l'ordre de tri par position. Sans elle,
            // l'ordre de dessin dependrait du decoupage en paquets — donc du hasard.
            var asset = AssetDatabase.LoadAssetAtPath<TuileTrieeParY>(cheminTuile);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<TuileTrieeParY>();
                asset.name = System.IO.Path.GetFileNameWithoutExtension(cheminImage);
                AssetDatabase.CreateAsset(asset, cheminTuile);
            }
            asset.sprite = sprite;
            EditorUtility.SetDirty(asset);
            return true;
        }

        /// <summary>
        /// Regle le pivot par l'API d'import, et non par l'inspecteur.
        ///
        /// <para>`spritePivot` est un reglage d'IMPORT : l'ecrire apres coup ne
        /// change rien au sprite deja charge. Il faut repasser par
        /// `SetTextureSettings`, qui ecrit tous les reglages d'un coup.</para>
        /// </summary>
        static void ReglerLePivot(string chemin)
        {
            var importeur = AssetImporter.GetAtPath(chemin) as TextureImporter;
            if (importeur == null) return;

            var settings = new TextureImporterSettings();
            importeur.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            importeur.SetTextureSettings(settings);
        }

        [MenuItem("Caution Anomaly/63. Installer les murs du pack")]
        public static void Menu() { Debug.Log(Installer()); }
    }
}
