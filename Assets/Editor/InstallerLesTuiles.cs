using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Prepare les tuiles generees pour le jeu : pave, mur, et plus tard le decor.
    ///
    /// POURQUOI UN OUTIL COMMUN. Les jeux de tuiles viennent tous de la meme chaine
    /// ComfyUI, donc ils se preparent de la meme facon. Les regler a la main, jeu par jeu,
    /// aurait garanti qu'on en oublie un â€” et une tuile mal reglee ne leve aucun drapeau :
    /// elle s'affiche, seulement moins bien.
    ///
    /// LES TROIS REGLAGES QUI DECIDENT DE TOUT, et ce que fait chaque defaut.
    ///
    ///   - Le FILTRE. En Bilineaire, une tuile de 32 px vue a 16 px est moyennee avec ses
    ///     voisines. Un pave devient flou, et surtout le contour d'une dalle deborde sur
    ///     les cases voisines : le dallage s'efface et un quadrillage fantome apparait. Un
    ///     sol de pixel art flou n'est pas un detail esthetique, c'est un changement de
    ///     style. Le seul filtre qui respecte le pixel art est POINT : chaque pixel de la
    ///     source occupe exactement un bloc a l'ecran.
    ///
    ///   - La COMPRESSION. En mode compresse, un pave de cinq teintes tres proches les
    ///     unes des autres s'ecrase, et les joints â€” qui ne sont qu'a 12 % sous la pierre â€”
    ///     disparaissent completement. Or c'est precisement ce qu'on a fabrique. La
    ///     compression est donc mise a NULLE, sans exception.
    ///
    ///   - Le PPU. Il doit valoir exactement la taille de la tuile en pixels, pour que la
    ///     tuile couvre exactement une cellule. 32 px a 32 PPU couvrent 1,00 unite, ce qui
    ///     est la cellule du Tilemap. Un PPU different decalerait le motif d'une fraction
    ///     de cellule, et les joints ne tomberaient plus ENTRE les cases mais au milieu.
    ///
    /// ET ON NE CROIT PAS LA REQUETE. Apres `SaveAndReimport`, l'importeur est RELU et
    /// ses valeurs comparees a celles demandees. Un reglement ignore laisserait un pave
    /// flou sans lever le moindre avertissement â€” c'est exactement le piege du chantier.
    /// </summary>
    public static class InstallerLesTuiles
    {
        /// <summary>Un jeu de tuiles a installer : un dossier, un prefixe, un libelle.</summary>
        public struct Jeu
        {
            public string dossier;
            public string prefixe;
            public string libelle;
            public int nombre;
        }

        /// <summary>
        /// Le numero d'une tuile, formate comme le generateur l'a ecrit.
        ///
        /// On le deduit du DOSSIER plutot que de le declarer dans la structure. Les pieces
        /// du mur compose s'appellent `piece_00` a `piece_15`, et chercher `piece_0` ne
        /// trouve que les DIZAINES : six pieces sur seize, et un mur dont la moitie des
        /// masques n'est pas posee. Un defaut qui ne se voit pas — les six pieces
        /// presentes sont parfaitement valides, et le jeu parait charge.
        ///
        /// Un champ de plus serait pose dans l'initialiseur de `JEUX`, et cet editeur le
        /// rejetait alors qu'il etait correctement declare. Un deduit n'a rien a
        /// declarer, donc rien a rejetter — et la regle est de toute facon plus juste : elle
        /// decoule du nom du dossier plutot que d'une convention ecrue a cote.
        /// </summary>
        static string Numero(int i, string dossier)
        {
            return dossier.Contains("MurCompose") ? i.ToString("00") : i.ToString();
        }

        static readonly Jeu[] JEUX =
        {
            new Jeu { dossier = "Assets/TileSheet/Pave", prefixe = "pave_", libelle = "PAVE du camp", nombre = 4 },
            new Jeu { dossier = "Assets/TileSheet/Mur",  prefixe = "mur_",  libelle = "MUR de l'enceinte", nombre = 4 },
            new Jeu { dossier = "Assets/TileSheet/MurCompose", prefixe = "piece_",
                      libelle = "MUR compose (16 pieces, bitmask)", nombre = 16 },
        };

        const int PPU = 32;
        const int TAILLE = 32;

        [MenuItem("Caution Anomaly/24. Installer les tuiles generees")]
        public static void Menu() { Debug.Log(Installer()); }

        public static string Installer()
        {
            var sb = new StringBuilder();
            int total = 0, attendues = 0;

            foreach (var jeu in JEUX)
            {
                sb.AppendLine("=== " + jeu.libelle + " ===");
                sb.AppendLine();

                int faites = 0;
                for (int i = 0; i < jeu.nombre; i++)
                {
                    // Le numero sur deux chiffres pour le jeu compose : les fichiers sont
                    // `piece_00` a `piece_15`, et chercher `piece_0` ne trouve que les
                    // dizaines â€” 6 pieces sur 16, et un mur dont les six premiers masques
                    // ne sont pas poses.
                    string nom = jeu.prefixe + Numero(i, jeu.dossier);
                    string cheminImage = $"{jeu.dossier}/{nom}.png";
                    string cheminTuile = $"{jeu.dossier}/{nom}.asset";
                    attendues++;

                    if (!File.Exists(cheminImage))
                    {
                        sb.AppendLine("  " + nom + " : IMAGE ABSENTE â€” " + cheminImage);
                        continue;
                    }

                    var importeur = AssetImporter.GetAtPath(cheminImage) as TextureImporter;
                    if (importeur == null)
                    {
                        sb.AppendLine("  " + nom + " : asset pas encore importe.");
                        continue;
                    }

                    importeur.textureType = TextureImporterType.Sprite;
                    importeur.spriteImportMode = SpriteImportMode.Single;
                    importeur.spritePixelsPerUnit = PPU;
                    importeur.filterMode = FilterMode.Point;
                    importeur.textureCompression = TextureImporterCompression.Uncompressed;
                    importeur.mipmapEnabled = false;   // un mipmap Melange les cases voisines
                    importeur.wrapMode = TextureWrapMode.Clamp;
                    importeur.alphaIsTransparency = true;

                    // `SaveAndReimport` ne retourne rien dans cette version d'Unity. Le
                    // simple fait de l'appeler suffit, et c'est la RELIRE qui prouve que
                    // les reglages ont ete pris.
                    importeur.SaveAndReimport();

                    // On relit ce qui est REELLEMENT enregistre.
                    var relu = AssetImporter.GetAtPath(cheminImage) as TextureImporter;
                    bool filtreOk = relu.filterMode == FilterMode.Point;
                    bool compOk = relu.textureCompression == TextureImporterCompression.Uncompressed;
                    bool ppuOk = Mathf.Approximately(relu.spritePixelsPerUnit, PPU);
                    bool mipOk = !relu.mipmapEnabled;

                    var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(cheminImage);
                    if (sprite == null)
                    {
                        sb.AppendLine("  " + nom + " : pas de sprite â€” verifier l'import.");
                        continue;
                    }

                    if (sprite.rect.width != TAILLE || sprite.rect.height != TAILLE)
                    {
                        sb.AppendLine($"  {nom} : ATTENTION â€” le sprite fait {sprite.rect.width} x "
                                    + $"{sprite.rect.height}, pas {TAILLE} x {TAILLE}. "
                                    + "La tuile ne couvrira pas une cellule.");
                    }

                    var tuile = AssetDatabase.LoadAssetAtPath<TileBase>(cheminTuile) as Tile;
                    if (tuile == null)
                    {
                        tuile = ScriptableObject.CreateInstance<Tile>();
                        AssetDatabase.CreateAsset(tuile, cheminTuile);
                    }

                    tuile.sprite = sprite;
                    // ColliderType.None : ce sont des pieces de SOL. Un Collider.Grid
                    // ajouterait une bordure de 1 px invisible autour de chaque case, et
                    // le sol deviendrait infranchissable au moindre contact.
                    tuile.colliderType = Tile.ColliderType.None;
                    EditorUtility.SetDirty(tuile);

                    faites++;
                    total++;

                    sb.AppendLine($"  {nom} : filtre={(filtreOk ? "Point" : "!!! " + relu.filterMode)}"
                                + $"  compression={(compOk ? "nulle" : "!!! " + relu.textureCompression)}"
                                + $"  mipmap={(mipOk ? "non" : "!!! actif")}"
                                + $"  ppu={(ppuOk ? relu.spritePixelsPerUnit.ToString() : "!!! " + relu.spritePixelsPerUnit)}"
                                + $"  sprite={sprite.rect.width}x{sprite.rect.height}");
                }

                sb.AppendLine("  pretes : " + faites + " / " + jeu.nombre);
                if (faites < jeu.nombre)
                    sb.AppendLine("  >>> INCOMPLET : PoseDesBords ne trouvera pas le jeu complet.");
                sb.AppendLine();
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            sb.AppendLine("total : " + total + " / " + attendues + " tuiles pretes.");
            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/25. Verifier les tuiles installees")]
        public static void Verifier()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== ETAT REEL DES TUILES GENEREES ===");
            sb.AppendLine();

            int anomalies = 0;

            foreach (var jeu in JEUX)
            {
                sb.AppendLine("  " + jeu.libelle + "  (" + jeu.dossier + ")");
                sb.AppendLine();

                for (int i = 0; i < jeu.nombre; i++)
                {
                    string nom = jeu.prefixe + Numero(i, jeu.dossier);
                    string cheminImage = $"{jeu.dossier}/{nom}.png";
                    string cheminTuile = $"{jeu.dossier}/{nom}.asset";

                    var importeur = AssetImporter.GetAtPath(cheminImage) as TextureImporter;
                    var tuile = AssetDatabase.LoadAssetAtPath<TileBase>(cheminTuile) as Tile;
                    var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(cheminImage);

                    if (importeur == null || tuile == null || sprite == null)
                    {
                        sb.AppendLine("    " + nom + " : INCOMPLET (image, tuile ou sprite manquant)");
                        anomalies++;
                        continue;
                    }

                    bool ok = importeur.filterMode == FilterMode.Point
                           && importeur.textureCompression == TextureImporterCompression.Uncompressed
                           && !importeur.mipmapEnabled
                           && Mathf.Approximately(importeur.spritePixelsPerUnit, PPU)
                           && sprite.rect.width == TAILLE
                           && Mathf.Approximately(sprite.rect.width / sprite.pixelsPerUnit, 1f);

                    if (!ok) anomalies++;

                    sb.AppendLine($"    {nom} : {(ok ? "OK" : "!!! ")}"
                                + $"  filtre={importeur.filterMode}"
                                + $"  comp={importeur.textureCompression}"
                                + $"  mip={importeur.mipmapEnabled}"
                                + $"  ppu={importeur.spritePixelsPerUnit}"
                                + $"  couverture={sprite.rect.width / sprite.pixelsPerUnit:0.000} unite"
                                + $"  collider={tuile.colliderType}");
                }
                sb.AppendLine();
            }

            sb.AppendLine(anomalies == 0
                ? "  AUCUNE ANOMALIE."
                : "  " + anomalies + " anomalie(s) â€” voir les lignes marquees !!!.");

            Debug.Log(sb.ToString());
        }
    }
}
