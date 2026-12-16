using System.Text;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Importe les sprites de PNJ et les pose sur les sept personnages de la scene.
    ///
    /// POURQUOI UN OUTIL PLUTOT QUE SEPT COMMANDES.
    ///
    /// Parce que le sprite n'est qu'une partie du travail, et que les six autres sont
    /// les memes a chaque fois : reglages d'import, remplacement du sprite, correction de
    /// l'echelle, et verification. Laissés a la main, ils seraient refaits sept fois, avec
    /// sept occasions de differer — et le projet a deja paying pour cette divergence
    /// (MobBasic / MobChomp, BossManager / MusicBoss).
    ///
    /// L'ECHELLE EST LE POINT DELICAT, et c'est une mesure, pas un reglages a l'oeil.
    ///
    /// Les nouveaux sprites font 32x32 pixels. Les anciens faisaient 16x16, affiches a
    /// la MEME taille monde (1,5 u) parce que leur PPU etait deux fois plus grand, ou
    /// leur transform deux fois plus petit. Un sprite remplace garde par defaut l'echelle
    /// du transform, donc arrive deux fois trop grand — et un personnage deux fois trop
    /// grand se voit immediatement, sans qu'on sache pourquoi.
    ///
    /// La correction est donc appliquee systematiquement : on mesure la taille affichee
    /// AVANT et APRES, et on ramene a la taille de reference. Le meme principe que pour
    /// les portraits : la cible est 1,5 u, mesuree sur le joueur et sur les mobs, qui
    /// sont les deux seules references fiables du projet.
    /// </summary>
    public static class PoserLesSpritesPnj
    {
        const string DOSSIER_SPRITES = "Assets/Characters/NPC/Sprites";
        const string DOSSIER_ANCIENS = "Assets/Characters/NPC/npc";

        /// <summary>
        /// Taille monde de reference d'un personnage, mesuree sur le joueur et les mobs.
        /// Tout personnage du jeu fait 1,5 u de large — c'est une convention du pack, et
        /// s'en ecarter ferait.read inconsistent d'un personnage a l'autre.
        /// </summary>
        const float TAILLE_REFERENCE = 1.5f;

        /// <summary>
        /// Les sept PNJ, couples a leur sprite.
        ///
        /// La correspondance est ECRITE, et c'est la seule facon de la faire sans se tromper :
        /// l'objet s'appelle « NPC_sage » et le sprite « sage.png ». Concatener l'un a
        /// l'autre — la methode naturelle, et celle que j'ai ecrite en premier — donne
        /// « NPC_sage.png », qui n'existe pas. Le resultat n'est pas une erreur franche :
        /// l'import reussit, et c'est la POSE qui ne trouve rien. Un echec qui parle d'autre
        /// chose que sa cause.
        ///
        /// Ecrit comme un tableau de paires, la correspondance est visible d'un coup d'oeil
        /// et ajouter un PNJ devient une ligne au lieu d'une chaine a construire.
        /// </summary>
        static readonly string[] PNJ =
        {
            "NPC_sage", "NPC_vieille", "NPC_mineur", "NPC_capuche",
            "NPC_enfant", "NPC_femme", "NPC_chien"
        };

        /// <summary>Le sprite de chaque PNJ. Meme index que PNJ.</summary>
        static readonly string[] SPRITES =
        {
            "sage", "vieille", "mineur", "capuche",
            "enfant", "femme", "chien"
        };

        public static string Poser()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== POSE DES SPRITES DE PNJ ===");

            ConfigurerLesImports(sb);

            // On ecrit d'abord ce qu'on va changer : si l'import echoue, on n'a pas
            // encore casse la scene.
            var sprites = new System.Collections.Generic.Dictionary<string, Sprite>();
            for (int i = 0; i < PNJ.Length; i++)
            {
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(DOSSIER_SPRITES + "/" + SPRITES[i] + ".png");
                if (s != null) sprites[PNJ[i]] = s;
                else sb.AppendLine("  sprite manquant : " + SPRITES[i] + ".png  (pour " + PNJ[i] + ")");
            }

            if (sprites.Count == 0)
            {
                sb.AppendLine("ECHEC : aucun sprite importe.");
                return sb.ToString();
            }

            sb.AppendLine();
            sb.AppendLine("--- POSE ---");

            foreach (string nom in PNJ)
            {
                Sprite sprite;
                if (!sprites.TryGetValue(nom, out sprite)) continue;

                var go = Trouver(nom);
                if (go == null) { sb.AppendLine("  " + nom.PadRight(14) + " INTROUVABLE"); continue; }

                var rendus = go.GetComponentsInChildren<SpriteRenderer>(true);
                if (rendus.Length == 0) { sb.AppendLine("  " + nom.PadRight(14) + " sans SpriteRenderer"); continue; }

                float avant = go.transform.localScale.x;
                float largeurAvant = Largeur(go);

                foreach (var r in rendus) r.sprite = sprite;

                // On ramene la TAILLE AFFICHEE a la reference, pas l'echelle du transform.
                // Les deux ne sont pas la meme chose : un sprite plus grand sur un transform
                // plus petit rend la meme chose, et c'est ce que le joueur voit qui compte.
                float largeurApres = Largeur(go);
                if (largeurApres > 0.01f)
                    go.transform.localScale *= TAILLE_REFERENCE / largeurApres;

                float largeurFinale = Largeur(go);
                float echelle = go.transform.localScale.x;

                Undo.RecordObject(go.transform, "Changer le sprite de " + nom);
                EditorUtility.SetDirty(go);

                sb.AppendLine("  " + nom.PadRight(14)
                            + " sprite " + (sprite.rect.width + "x" + sprite.rect.height).PadRight(8)
                            + " echelle " + F(avant) + " -> " + F(echelle)
                            + "   taille " + F(largeurAvant) + " -> " + F(largeurFinale) + " u"
                            + (Mathf.Approximately(largeurFinale, TAILLE_REFERENCE) ? "" : "   <== hors cible"));
            }

            return sb.ToString();
        }

        // ------------------------------------------------------------------

        /// <summary>
        /// Les reglages d'import des sprites, qui sont CRITIQUES et tous contre-defaut.
        ///
        /// Sans eux, Unity compresse en BC/DXT : les blocs de 4x4 pixels apparaissent, les
        /// aplats se tachent, et les contours noirs — qui sont le signe de lecture
        /// principal de ce style — se couvrent d'un bruit gris. Sur une illustration de
        /// 128 px on ne le remarque pas ; sur un sprite de 32 px vu en permanence, c'est
        /// le premier detail qui trahit un asset mal importe.
        /// </summary>
        static void ConfigurerLesImports(StringBuilder sb)
        {
            sb.AppendLine("--- IMPORT ---");

            string[] guid = AssetDatabase.FindAssets("t:Texture2D", new[] { DOSSIER_SPRITES });

            foreach (string g in guid)
            {
                string chemin = AssetDatabase.GUIDToAssetPath(g);
                var importateur = AssetImporter.GetAtPath(chemin) as TextureImporter;
                if (importateur == null) continue;

                importateur.textureType = TextureImporterType.Sprite;
                importateur.spriteImportMode = SpriteImportMode.Single;

                var reglages = new TextureImporterSettings();
                importateur.ReadTextureSettings(reglages);
                // Pivot en bas a gauche : un sprite de personnage doit avoir les PIEDS sur
                // la cellule. Avec un pivot centre, poser l'objet sur une case alignerait
                // sa TETE, et le personnage flottrait une demi-case au-dessus du sol.
                reglages.spriteAlignment = (int)SpriteAlignment.BottomCenter;
                importateur.SetTextureSettings(reglages);

                importateur.spritePixelsPerUnit = 32f;
                importateur.filterMode = FilterMode.Point;
                importateur.mipmapEnabled = false;
                importateur.textureCompression = TextureImporterCompression.Uncompressed;
                importateur.alphaIsTransparency = true;

                importateur.SaveAndReimport();

                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(chemin);
                sb.AppendLine("  " + System.IO.Path.GetFileName(chemin).PadRight(14)
                            + (sprite != null ? sprite.rect.width + "x" + sprite.rect.height + " px" : "ECHEC"));
            }
        }

        static GameObject Trouver(string nom)
        {
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include,
                                                                    FindObjectsSortMode.None))
                if (go.name == nom) return go;
            return null;
        }

        /// <summary>La largeur affichee en unites monde, mesuree par les bounds des rendus.</summary>
        static float Largeur(GameObject go)
        {
            var rendus = go.GetComponentsInChildren<SpriteRenderer>(true);
            if (rendus.Length == 0) return 0f;

            bool premier = true;
            Bounds union = default(Bounds);
            foreach (var r in rendus)
            {
                if (premier) { union = r.bounds; premier = false; }
                else union.Encapsulate(r.bounds);
            }

            return union.size.x;
        }

        static string F(float v)
        {
            return v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }

        [MenuItem("Caution Anomaly/9. Poser les sprites des PNJ")]
        public static void Menu()
        {
            Debug.Log(Poser());
        }
    }
}
