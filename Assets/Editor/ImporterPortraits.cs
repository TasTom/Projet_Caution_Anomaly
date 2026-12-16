using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Configure l'import des portraits de PNJ.
    ///
    /// POURQUOI CE FICHIER, alors qu'un clic dans l'inspecteur suffirait.
    ///
    /// Parce que les reglages par defaut d'Unity DETRUISENT du pixel art, et que le
    /// resultat est jugeable seulement a l'oeil — donc jamais au moment ou l'erreur est
    /// commise. Un PNG importe par defaut est compresse en BC/DXT : les blocs de 4x4 pixels
    /// se voient, les aplats se tachent, et les bords nets se couvrent d'un bruit gris. Sur
    /// une illustration, personne ne le remarque ; sur un visage de 128 pixels, c'est
    /// flagrant.
    ///
    /// Trois reglages font le travail, et ils vont ensemble :
    ///
    ///   Compression = None      la compression est ce qui detruit les aplats et les bords
    ///   FilterMode  = Point     une interpolation lisse creerait un degrade entre les pixels
    ///   Mipmaps     = desactive inutiles ici, et ils coutent de la memoire sur une cible WebGL
    ///
    /// Aucun de ces trois n'est le defaut d'Unity. C'est leur combinaison qui est necessaire,
    /// et c'est pour ca qu'elle est ecrite ici plutot que laissee a la memoire de celui qui
    /// importera le prochain portrait.
    /// </summary>
    public static class ImporterPortraits
    {
        /// <summary>Dossier des portraits, relatif a la racine du projet.</summary>
        const string DOSSIER = "Assets/Characters/Portraits";

        /// <summary>
        /// Le PPU n'a AUCUNE importance pour un sprite d'interface : une `Image` se
        /// dimensionne en pixels via son RectTransform, pas en unites monde. On le fixe
        /// quand meme a la taille du portrait pour que l'import soit coherent avec le reste
        /// du projet, et surtout pour ne pas laisser la valeur par defaut (100) qui
        /// suggererait une signification qu'elle n'a pas ici.
        /// </summary>
        const float PPU = 128f;

        public static string Configurer()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("=== IMPORT DES PORTRAITS ===");

            string[] guid = AssetDatabase.FindAssets("t:Texture2D", new[] { DOSSIER });
            if (guid.Length == 0)
            {
                sb.AppendLine("ECHEC : aucun PNG dans " + DOSSIER);
                return sb.ToString();
            }

            int modifies = 0;

            foreach (string g in guid)
            {
                string chemin = AssetDatabase.GUIDToAssetPath(g);
                var importateur = AssetImporter.GetAtPath(chemin) as TextureImporter;
                if (importateur == null) continue;

                // Le type « Sprite » et non « Default » : c'est ce qui fait apparaitre le
                // sprite dans les champs `Image.sprite` et `SpriteRenderer.sprite`. Un PNG
                // laisse en « Default » n'est pas selectionnable dans l'inspecteur, et le
                // champ reste desesperement vide sans message d'erreur.
                importateur.textureType = TextureImporterType.Sprite;
                importateur.spriteImportMode = SpriteImportMode.Single;

                // Le pivot au CENTRE : un portrait se pose dans un cadre, et un pivot en bas
                // ferait decaler l'image vers le haut a l'ouverture de la boite de dialogue.
                var reglages = new TextureImporterSettings();
                importateur.ReadTextureSettings(reglages);
                reglages.spriteAlignment = (int)SpriteAlignment.Center;
                importateur.SetTextureSettings(reglages);

                importateur.spritePixelsPerUnit = PPU;

                // Les trois reglages qui protegent le pixel art.
                importateur.filterMode = FilterMode.Point;
                importateur.mipmapEnabled = false;
                importateur.textureCompression = TextureImporterCompression.Uncompressed;

                // Alpha non premultiplie : le detourage a laisse des bords nets sur du
                // transparent, et le premultipliage les eclaircirait en halo.
                importateur.alphaIsTransparency = true;

                importateur.SaveAndReimport();
                modifies++;

                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(chemin);
                sb.AppendLine("  " + System.IO.Path.GetFileName(chemin).PadRight(14)
                            + (sprite != null
                                ? sprite.rect.width + "x" + sprite.rect.height + " px"
                                : "IMPORT EN ECHEC"));
            }

            sb.AppendLine();
            sb.AppendLine("portraits configures : " + modifies);
            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/7. Importer les portraits")]
        public static void Menu()
        {
            Debug.Log(Configurer());
        }
    }
}
