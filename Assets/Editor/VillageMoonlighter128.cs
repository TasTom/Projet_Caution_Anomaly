using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Constructeur complet du Village façon Moonlighter en Pixel Art HD 128x128 (PPU 128).
    ///
    /// Remplace l'ancien kit de tuiles découpées qui produisait des coutures visibles et des
    /// maisons identiques. Ici :
    /// - 1 tuile de sol = 128x128 px (PPU 128, Point, sans compression, sans mipmaps) ;
    /// - 3 couches Tilemap natives (Prairie 2x2 seamless, Chemins terre auto-tilés 16 pièces,
    ///   Place pavée auto-tilée 16 pièces) + Palette Unity éditable ;
    /// - 6 archétypes de bâtiments uniques, 3 essences d'arbres, props HD et 6 PNJ proportionnés ;
    /// - Tri Y-sorting par pivot au pied + ombres de contact au sol + halos de lanternes animés ;
    /// - Validation physique (accessibilité de tous les seuils et PNJ) et captures automatiques.
    /// </summary>
    public static class VillageMoonlighter128
    {
        public const string DOSSIER_ART = "Assets/Art/Village128";
        public const string DOSSIER_TUILES = DOSSIER_ART + "/Tuiles";
        public const string RACINE = "Village_Construction";
        public const float PPU = 128f;
        public static readonly Vector2 CENTRE = new Vector2(75f, 144f);

        struct BatimentSpec
        {
            public string nom;
            public string sprite;
            public Vector2 pos;        // position relative au CENTRE (pied de la porte)
            public Vector2 colTaille;  // empreinte physique au sol (laisse passer derrière le toit)
            public float colOffsetY;
            public Vector2 ombreTaille;
            public BatimentSpec(string n, string s, float x, float y, float cw, float ch, float oy, float ow, float oh)
            {
                nom = n; sprite = s; pos = new Vector2(x, y);
                colTaille = new Vector2(cw, ch); colOffsetY = oy;
                ombreTaille = new Vector2(ow, oh);
            }
        }

        static readonly BatimentSpec[] BATIMENTS =
        {
            new BatimentSpec("Echoppe_des_voyageurs", "echoppe_marchand",  -13.5f,   5.5f, 6.0f, 1.9f, 0.95f, 7.4f, 1.7f),
            new BatimentSpec("Maison_du_Sage",        "maison_sage",         0.0f,  14.8f, 6.2f, 2.0f, 1.00f, 7.6f, 1.8f),
            new BatimentSpec("Herboristerie",         "herboristerie",      14.0f,   5.6f, 5.2f, 1.8f, 0.90f, 6.4f, 1.6f),
            new BatimentSpec("Forge_du_village",      "forge_atelier",      15.5f,  -4.0f, 5.2f, 1.8f, 0.90f, 6.4f, 1.6f),
            new BatimentSpec("Cottage_du_verger",     "cottage_terracotta", -16.0f, -3.5f, 4.2f, 1.6f, 0.80f, 5.4f, 1.4f),
            new BatimentSpec("Cottage_de_la_prairie", "cottage_ocre",       -12.0f,-13.0f, 4.2f, 1.6f, 0.80f, 5.4f, 1.4f),
            new BatimentSpec("Cottage_du_sentier",    "cottage_terracotta",  12.0f,-13.0f, 4.2f, 1.6f, 0.80f, 5.4f, 1.4f),
            new BatimentSpec("Cottage_des_erables",   "cottage_ocre",       -20.0f, 13.5f, 4.2f, 1.6f, 0.80f, 5.4f, 1.4f),
        };

        // =========================================================================
        // 1. IMPORTATION 128 PPU + CRÉATION DES TUILES & PALETTE
        // =========================================================================

        [MenuItem("Caution Anomaly/62. Importer les assets Village 128px")]
        public static void MenuImporter() { Debug.Log(Importer()); }

        public static string Importer()
        {
            GenererSpritesUtilitaires();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            int comptes = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { DOSSIER_ART }))
            {
                string chemin = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(chemin) as TextureImporter;
                if (imp == null) continue;

                bool estSol = chemin.Contains("/Sol/");
                bool estUtilitaire = chemin.EndsWith("ombre_douce.png")
                                  || chemin.EndsWith("halo_lanterne.png")
                                  || chemin.EndsWith("ombre_pied_mur.png");

                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = PPU;
                imp.filterMode = estUtilitaire ? FilterMode.Bilinear : FilterMode.Point;
                imp.mipmapEnabled = false;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.maxTextureSize = 2048;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;

                var settings = new TextureImporterSettings();
                imp.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = CalculerPivot(chemin);
                imp.SetTextureSettings(settings);

                imp.SaveAndReimport();
                comptes++;
            }

            CreerTuilesEtPalette();
            AssetDatabase.SaveAssets();
            return $"Import 128 PPU terminé : {comptes} textures configurées (Point, sans compression, PPU 128) + 3 tuiles natives et palette créées.";
        }

        static Vector2 CalculerPivot(string chemin)
        {
            if (chemin.Contains("/Sol/") || chemin.Contains("/Relief25D/")
                || chemin.EndsWith("ombre_douce.png") || chemin.EndsWith("halo_lanterne.png"))
                return new Vector2(0.5f, 0.5f);
            if (chemin.Contains("/Batiments/")) return new Vector2(0.5f, 0.04f);
            if (chemin.Contains("/Nature/"))
            {
                if (chemin.Contains("buisson") || chemin.Contains("massif")) return new Vector2(0.5f, 0.14f);
                return new Vector2(0.5f, 0.06f);
            }
            if (chemin.Contains("/PNJ/")) return new Vector2(0.5f, 0.05f);
            if (chemin.Contains("/Props/")) return new Vector2(0.5f, 0.08f);
            return new Vector2(0.5f, 0.1f);
        }

        static void GenererSpritesUtilitaires()
        {
            Directory.CreateDirectory(DOSSIER_ART);
            // Ombre ovale douce façon Moonlighter (bleu-violet sombre translucide, dessinée sur Ombre_Sol)
            string pathOmbre = Path.Combine(DOSSIER_ART, "ombre_douce.png");
            {
                int w = 128, h = 64;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x - (w - 1) * 0.5f) / (w * 0.46f);
                    float dy = (y - (h - 1) * 0.5f) / (h * 0.44f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - Mathf.SmoothStep(0.38f, 1.0f, d)) * 0.44f;
                    tex.SetPixel(x, y, new Color(0.15f, 0.11f, 0.24f, a));
                }
                tex.Apply();
                File.WriteAllBytes(pathOmbre, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }

            // Halo radial ambre chaud pour les lanternes
            string pathHalo = Path.Combine(DOSSIER_ART, "halo_lanterne.png");
            {
                int s = 128;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
                for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - (s - 1) * 0.5f) / (s * 0.5f);
                    float dy = (y - (s - 1) * 0.5f) / (s * 0.5f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), 1.9f) * 0.52f;
                    tex.SetPixel(x, y, new Color(1.0f, 0.80f, 0.36f, a));
                }
                tex.Apply();
                File.WriteAllBytes(pathHalo, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
        }

        static Sprite ChargerSprite(string relatif)
        {
            string p = DOSSIER_ART + "/" + relatif;
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(p);
            if (s == null) throw new InvalidOperationException("Sprite manquant : " + p);
            return s;
        }

        static void CreerTuilesEtPalette()
        {
            Directory.CreateDirectory(DOSSIER_TUILES);

            // 1. Tuile Prairie 2x2 seamless
            var prairie = ChargerOuCreer<TuilePrairieVillage>(DOSSIER_TUILES + "/Tuile_Prairie.asset");
            prairie.quarts = Enumerable.Range(0, 4).Select(i => ChargerSprite($"Sol/sol_herbe_{i}.png")).ToArray();
            EditorUtility.SetDirty(prairie);

            // 2. Auto-tuile Blob 47 pièces Chemin Terre + 4 quarts seamless
            var terre = ChargerOuCreer<TuileAutoVillage>(DOSSIER_TUILES + "/Tuile_Chemin_Terre.asset");
            terre.variantesBlob256 = ChargerTableBlob("Sol/bord_terre/bord_terre");
            terre.quartsCentre = Enumerable.Range(0, 4).Select(i => ChargerSprite($"Sol/sol_terre_{i}.png")).ToArray();
            EditorUtility.SetDirty(terre);

            // 3. Auto-tuile Blob 47 pièces Place Pavée + 4 quarts seamless
            var pave = ChargerOuCreer<TuileAutoVillage>(DOSSIER_TUILES + "/Tuile_Place_Pave.asset");
            pave.variantesBlob256 = ChargerTableBlob("Sol/bord_pave/bord_pave");
            pave.quartsCentre = Enumerable.Range(0, 4).Select(i => ChargerSprite($"Sol/sol_pave_{i}.png")).ToArray();
            EditorUtility.SetDirty(pave);

            // 4. Tuiles de Relief 2.5D (Falaises, Murets Pierre, Escaliers, Ombre de pied)
            string dossierReliefTuiles = DOSSIER_TUILES + "/Relief25D";
            Directory.CreateDirectory(dossierReliefTuiles);
            (string nom, string rel, Tile.ColliderType col)[] piecesRelief =
            {
                ("Falaise_Centre",      "Relief25D/Falaise/falaise_centre.png",          Tile.ColliderType.Grid),
                ("Falaise_Gauche",      "Relief25D/Falaise/falaise_gauche.png",          Tile.ColliderType.Grid),
                ("Falaise_Droite",      "Relief25D/Falaise/falaise_droite.png",          Tile.ColliderType.Grid),
                ("Falaise_Flanc_G",     "Relief25D/Falaise/falaise_flanc_gauche.png",    Tile.ColliderType.Grid),
                ("Falaise_Flanc_D",     "Relief25D/Falaise/falaise_flanc_droite.png",    Tile.ColliderType.Grid),
                ("Muret_Centre",        "Relief25D/MuretPierre/muret_centre.png",        Tile.ColliderType.Grid),
                ("Muret_Gauche",        "Relief25D/MuretPierre/muret_gauche.png",        Tile.ColliderType.Grid),
                ("Muret_Droite",        "Relief25D/MuretPierre/muret_droite.png",        Tile.ColliderType.Grid),
                ("Muret_Flanc_G",       "Relief25D/MuretPierre/muret_flanc_gauche.png",  Tile.ColliderType.Grid),
                ("Muret_Flanc_D",       "Relief25D/MuretPierre/muret_flanc_droite.png",  Tile.ColliderType.Grid),
                ("Escalier_Centre",     "Relief25D/Escalier/escalier_centre.png",        Tile.ColliderType.None),
                ("Escalier_Gauche",     "Relief25D/Escalier/escalier_gauche.png",        Tile.ColliderType.None),
                ("Escalier_Droite",     "Relief25D/Escalier/escalier_droite.png",        Tile.ColliderType.None),
                ("Ombre_Pied_Mur",      "Relief25D/ombre_pied_mur.png",                  Tile.ColliderType.None),
            };
            var tuilesReliefCreees = new List<Tile>();
            foreach (var pr in piecesRelief)
            {
                var t = ChargerOuCreer<Tile>(dossierReliefTuiles + "/" + pr.nom + ".asset");
                t.sprite = ChargerSprite(pr.rel);
                t.colliderType = pr.col;
                t.color = Color.white;
                t.transform = Matrix4x4.identity;
                t.flags = TileFlags.LockTransform;
                EditorUtility.SetDirty(t);
                tuilesReliefCreees.Add(t);
            }

            // 5. Palette Unity native dans DOSSIER_ART pour permettre la retouche directe au pinceau
            string palettePath = DOSSIER_ART + "/Palette_Village128.prefab";
            var paletteGo = AssetDatabase.LoadAssetAtPath<GameObject>(palettePath);
            if (paletteGo == null)
            {
                paletteGo = GridPaletteUtility.CreateNewPalette(DOSSIER_ART, "Palette_Village128",
                    GridLayout.CellLayout.Rectangle, GridPalette.CellSizing.Automatic, new Vector3(1f, 1f, 0f),
                    GridLayout.CellSwizzle.XYZ, TransparencySortMode.Default, Vector3.forward);
            }
            if (paletteGo != null)
            {
                var tm = paletteGo.GetComponentInChildren<Tilemap>();
                if (tm != null)
                {
                    tm.SetTile(new Vector3Int(0, 0, 0), prairie);
                    tm.SetTile(new Vector3Int(1, 0, 0), terre);
                    tm.SetTile(new Vector3Int(2, 0, 0), pave);
                    for (int i = 0; i < tuilesReliefCreees.Count; i++)
                        tm.SetTile(new Vector3Int(i, -1, 0), tuilesReliefCreees[i]);
                }
                EditorUtility.SetDirty(paletteGo);
            }
        }

        static Sprite[] ChargerTableBlob(string prefixeRelatif)
        {
            var table = new Sprite[256];
            for (int m = 0; m < 256; m++)
            {
                string chemin = $"{DOSSIER_ART}/{prefixeRelatif}_{m:000}.png";
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(chemin);
                if (sp != null) table[m] = sp;
            }
            return table;
        }

        static T ChargerOuCreer<T>(string chemin) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(chemin);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, chemin);
            }
            return asset;
        }

        // =========================================================================
        // 2. CONSTRUCTION DE LA SCÈNE VILLAGE.UNITY
        // =========================================================================

        [MenuItem("Caution Anomaly/63. Construire le Village Moonlighter 128px")]
        public static void MenuConstruire() { Debug.Log(Construire()); }

        static GameObject Creer(string nom, Transform parent)
        {
            var go = new GameObject(nom);
            SceneManager.MoveGameObjectToScene(go, parent.gameObject.scene);
            go.transform.SetParent(parent, false);
            return go;
        }

        static Tilemap CreerTilemap(Transform parent, string nom, string sortingLayer, int order)
        {
            var go = Creer(nom, parent);
            var map = go.AddComponent<Tilemap>();
            map.tileAnchor = new Vector3(0.5f, 0.5f, 0f);
            var rend = go.AddComponent<TilemapRenderer>();
            rend.sortingLayerName = sortingLayer;
            rend.sortingOrder = order;
            rend.mode = TilemapRenderer.Mode.Chunk;
            return map;
        }

        static float DistSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(1e-5f, d.sqrMagnitude));
            return Vector2.Distance(p, a + d * t);
        }

        /// <summary>Distance minimale au réseau organique des chemins de terre du village.</summary>
        static float DistanceChemin(Vector2 p)
        {
            // Axe principal sud -> escalier sud -> place -> escalier nord -> Maison du Sage
            Vector2[] axePrincipal =
            {
                new Vector2(0f, -26f),
                new Vector2(0f, -17f),
                new Vector2(0f, -7f),
                new Vector2(0f, 0f),
                new Vector2(0f, 10f),
                new Vector2(0f, 13.5f),
            };
            float d = 999f;
            for (int i = 1; i < axePrincipal.Length; i++)
                d = Mathf.Min(d, DistSegment(p, axePrincipal[i - 1], axePrincipal[i]));

            // Promenade ouest (sortie ouest de la place -> Échoppe -> Verger -> Cottage sud-ouest -> jonction sud)
            Vector2[] ouest =
            {
                new Vector2(-6f, 1f),
                new Vector2(-12.5f, 3.8f),
                new Vector2(-16.0f, -4.5f),
                new Vector2(-12.0f, -14.0f),
                new Vector2(-1f, -14.2f),
            };
            for (int i = 1; i < ouest.Length; i++)
                d = Mathf.Min(d, DistSegment(p, ouest[i - 1], ouest[i]));

            // Embranchement nord-ouest vers le cottage des érables
            d = Mathf.Min(d, DistSegment(p, new Vector2(-12.5f, 3.8f), new Vector2(-20.0f, 12.2f)));

            // Promenade est (sortie est de la place -> Herboristerie -> Forge -> Cottage sud-est -> jonction sud)
            Vector2[] est =
            {
                new Vector2(6f, 1f),
                new Vector2(12.5f, 4.2f),
                new Vector2(15.5f, -5.0f),
                new Vector2(12.0f, -14.0f),
                new Vector2(1f, -14.2f),
            };
            for (int i = 1; i < est.Length; i++)
                d = Mathf.Min(d, DistSegment(p, est[i - 1], est[i]));

            // Petits parvis devant chaque porte
            foreach (var b in BATIMENTS)
            {
                Vector2 seuil = b.pos + Vector2.down * 1.1f;
                d = Mathf.Min(d, Vector2.Distance(p, seuil) - 0.6f);
            }

            // Légère ondulation organique (amortie près des escaliers pour des accès rectilignes propres)
            float onde = (Mathf.PerlinNoise((p.x + 50f) * 0.14f, (p.y + 50f) * 0.14f) - 0.5f) * 0.55f;
            if (Mathf.Abs(p.x) < 4f && ((p.y > -9f && p.y < -4f) || (p.y > 7f && p.y < 13f))) onde = 0f;
            return d + onde;
        }

        /// <summary>Vrai si le point appartient à la place centrale pavée (terrasse +1) ou au parvis du Sage (terrasse +2).</summary>
        static bool EstSurLaPlace(Vector2 p)
        {
            int rx = Mathf.FloorToInt(p.x);
            int ry = Mathf.FloorToInt(p.y);
            // Place centrale surélevée (terrasse pierre +1) : cellules rx = -7..+7, ry = -5..+5 (aligné au pixel sur le muret ry = -6)
            bool placeCentrale = (rx >= -7 && rx <= 7 && ry >= -5 && ry <= 5);
            // Parvis pavé devant la Maison du Sage (terrasse falaise +2) : cellules rx = -4..+4, ry = +11..+15
            bool parvisSage = (rx >= -4 && rx <= 4 && ry >= 11 && ry <= 15);
            return placeCentrale || parvisSage;
        }

        /// <summary>Vrai si le point tombe sur une bande de falaise ou de muret 2.5D (pour ne pas y planter d'arbre).</summary>
        static bool EstSurRelief(Vector2 p, float marge)
        {
            // Muret sud & flancs de la place centrale
            if (p.x >= -8.5f - marge && p.x <= 8.5f + marge && p.y >= -7.5f - marge && p.y <= -4.5f + marge) return true;
            // Falaise sud du promontoire du Sage + flancs
            if (p.x >= -11.5f - marge && p.x <= 11.5f + marge && p.y >= 8.5f - marge && p.y <= 11.8f + marge) return true;
            if (Mathf.Abs(Mathf.Abs(p.x) - 10.5f) < 1.6f + marge && p.y >= 10f && p.y <= 23f) return true;
            // Falaises d'horizon nord-ouest & nord-est
            if (p.y >= 19.5f - marge && p.y <= 23.0f + marge && (p.x <= -14f + marge || p.x >= 14f - marge)) return true;
            return false;
        }

        static bool EstDansEmpriseBatiment(Vector2 p, float marge)
        {
            foreach (var b in BATIMENTS)
            {
                float demiW = b.colTaille.x * 0.5f + marge;
                if (p.x >= b.pos.x - demiW && p.x <= b.pos.x + demiW &&
                    p.y >= b.pos.y - marge * 0.8f && p.y <= b.pos.y + 4.4f + marge)
                    return true;
            }
            return false;
        }

        static GameObject PoserSprite(Transform parent, string nom, Sprite sprite, Vector2 relPos,
            string sortingLayer = "Props", int sortingOrder = 0, float echelle = 1f, bool flipX = false)
        {
            var go = Creer(nom, parent);
            go.transform.position = CENTRE + relPos;
            go.transform.localScale = new Vector3(flipX ? -echelle : echelle, echelle, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = sortingOrder;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
            return go;
        }

        static void PoserOmbre(Transform parent, Sprite ombre, Vector2 relPos, float largeur, float hauteur)
        {
            var go = Creer("Ombre", parent);
            go.transform.position = CENTRE + relPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ombre;
            // Ombre_Sol est juste au-dessus de Sol et juste en dessous de Props dans TagManager.
            sr.sortingLayerName = "Ombre_Sol";
            sr.sortingOrder = 0;
            go.transform.localScale = new Vector3(largeur / ombre.bounds.size.x, hauteur / ombre.bounds.size.y, 1f);
        }

        public static string Construire()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Village.unity" || EditorApplication.isPlaying)
                throw new InvalidOperationException("Ouvrir Assets/Scenes/Village.unity hors mode Play.");

            var tuilePrairie = AssetDatabase.LoadAssetAtPath<TuilePrairieVillage>(DOSSIER_TUILES + "/Tuile_Prairie.asset");
            var tuileTerre = AssetDatabase.LoadAssetAtPath<TuileAutoVillage>(DOSSIER_TUILES + "/Tuile_Chemin_Terre.asset");
            var tuilePave = AssetDatabase.LoadAssetAtPath<TuileAutoVillage>(DOSSIER_TUILES + "/Tuile_Place_Pave.asset");
            if (tuilePrairie == null || tuileTerre == null || tuilePave == null)
                throw new InvalidOperationException("Exécuter VillageMoonlighter128.Importer() avant Construire().");

            var grid = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Grid>(true)).FirstOrDefault();
            if (grid == null) throw new InvalidOperationException("Grid introuvable dans Village.unity.");
            var cameras = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).ToArray();
            if (cameras.Length != 1) throw new InvalidOperationException("Une caméra unique est requise dans Village.unity.");

            Undo.IncrementCurrentGroup();
            int groupe = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Village Moonlighter 128px");
            GameObject racine = null;

            try
            {
                // Nettoie l'ancienne construction
                foreach (Transform t in grid.transform.Cast<Transform>().ToArray())
                    if (t.name == RACINE || t.name == "Village_Cloture")
                        Undo.DestroyObjectImmediate(t.gameObject);

                racine = Creer(RACINE, grid.transform);
                var terrain = Creer("Terrain_128px", racine.transform).transform;
                var ombres = Creer("Ombres_Sol", racine.transform).transform;
                var batiments = Creer("Batiments", racine.transform).transform;
                var placeProps = Creer("Place_et_Mobilier", racine.transform).transform;
                var nature = Creer("Arbres_et_Jardins", racine.transform).transform;
                var habitants = Creer("Habitants", racine.transform).transform;
                var ambiance = Creer("Ambiance", racine.transform).transform;

                var spriteOmbre = ChargerSprite("ombre_douce.png");
                var spriteHalo = ChargerSprite("halo_lanterne.png");

                // -----------------------------------------------------------------
                // A. TERRAIN 128x128 (3 Tilemaps : Prairie -> Chemins -> Place)
                // -----------------------------------------------------------------
                var mapPrairie = CreerTilemap(terrain, "Sol_Prairie", "Sol", 0);
                var mapChemins = CreerTilemap(terrain, "Sol_Chemins_Terre", "Sol", 1);
                var mapPlace = CreerTilemap(terrain, "Sol_Place_Pavee", "Sol", 2);

                int minX = Mathf.RoundToInt(CENTRE.x) - 42;
                int maxX = Mathf.RoundToInt(CENTRE.x) + 42;
                int minY = Mathf.RoundToInt(CENTRE.y) - 32;
                int maxY = Mathf.RoundToInt(CENTRE.y) + 34;
                int gw = maxX - minX + 1;
                int gh = maxY - minY + 1;
                var grilleChemin = new bool[gw, gh];
                var grillePlace = new bool[gw, gh];

                for (int gy = 0; gy < gh; gy++)
                for (int gx = 0; gx < gw; gx++)
                {
                    int x = minX + gx, y = minY + gy;
                    mapPrairie.SetTile(new Vector3Int(x, y, 0), tuilePrairie);
                    Vector2 rel = new Vector2(x + 0.5f, y + 0.5f) - CENTRE;
                    grillePlace[gx, gy] = EstSurLaPlace(rel);
                    grilleChemin[gx, gy] = grillePlace[gx, gy] || DistanceChemin(rel) < 1.55f;
                }

                // Lissage morphologique en 2 passes : supprime toute dent isolée d'1 cellule sur les chemins
                for (int passe = 0; passe < 2; passe++)
                {
                    var next = (bool[,])grilleChemin.Clone();
                    for (int gy = 1; gy < gh - 1; gy++)
                    for (int gx = 1; gx < gw - 1; gx++)
                    {
                        if (grillePlace[gx, gy]) { next[gx, gy] = true; continue; }
                        int vois = (grilleChemin[gx + 1, gy] ? 1 : 0) + (grilleChemin[gx - 1, gy] ? 1 : 0)
                                 + (grilleChemin[gx, gy + 1] ? 1 : 0) + (grilleChemin[gx, gy - 1] ? 1 : 0);
                        if (grilleChemin[gx, gy] && vois <= 1) next[gx, gy] = false;
                        else if (!grilleChemin[gx, gy] && vois >= 3) next[gx, gy] = true;
                    }
                    grilleChemin = next;
                }

                for (int gy = 0; gy < gh; gy++)
                for (int gx = 0; gx < gw; gx++)
                {
                    var cell = new Vector3Int(minX + gx, minY + gy, 0);
                    if (grilleChemin[gx, gy]) mapChemins.SetTile(cell, tuileTerre);
                    if (grillePlace[gx, gy]) mapPlace.SetTile(cell, tuilePave);
                }
                mapChemins.RefreshAllTiles();
                mapPlace.RefreshAllTiles();

                // -----------------------------------------------------------------
                // A-bis. RELIEF 2.5D SUR GRILLE CARRÉE (TERRASSES, FALAISES, ESCALIERS)
                // -----------------------------------------------------------------
                PoserRelief25D(terrain);

                // -----------------------------------------------------------------
                // B. BÂTIMENTS (6 archétypes uniques, Y-sorting + empreinte collider)
                // -----------------------------------------------------------------
                int layerMur = LayerMask.NameToLayer("Mur");
                int layerPropsSolide = LayerMask.NameToLayer("Props_Solide");

                foreach (var b in BATIMENTS)
                {
                    var sp = ChargerSprite("Batiments/" + b.sprite + ".png");
                    var go = PoserSprite(batiments, b.nom, sp, b.pos);
                    go.layer = layerMur;
                    var col = go.AddComponent<BoxCollider2D>();
                    col.size = b.colTaille;
                    col.offset = new Vector2(0f, b.colOffsetY);
                    // Ombre directionnelle légèrement décalée bas-droite (soleil haut-gauche)
                    PoserOmbre(ombres, spriteOmbre, b.pos + new Vector2(0.32f, 0.22f), b.ombreTaille.x, b.ombreTaille.y);
                }

                // -----------------------------------------------------------------
                // C. PLACE CENTRALE & MOBILIER DU VILLAGE (128 PPU)
                // -----------------------------------------------------------------
                void PoserPropSolide(string nom, string fichier, Vector2 pos, Vector2 colSize, float colY,
                    Vector2 ombreSize, float echelle = 1f, bool flipX = false)
                {
                    var sp = ChargerSprite("Props/" + fichier + ".png");
                    var go = PoserSprite(placeProps, nom, sp, pos, "Props", 0, echelle, flipX);
                    go.layer = layerPropsSolide;
                    if (colSize.x > 0f && colSize.y > 0f)
                    {
                        var c = go.AddComponent<BoxCollider2D>();
                        c.size = colSize;
                        c.offset = new Vector2(0f, colY);
                    }
                    if (ombreSize.x > 0f)
                        PoserOmbre(ombres, spriteOmbre, pos + new Vector2(0.08f, 0.12f), ombreSize.x, ombreSize.y);
                }

                // Puits central — cœur vivant de la place
                PoserPropSolide("Puits_Central", "puits_central", new Vector2(-1.4f, 0.8f),
                    new Vector2(1.55f, 1.05f), 0.55f, new Vector2(2.3f, 0.95f));

                // Panneau de quêtes
                PoserPropSolide("Panneau_Quetes", "panneau_quetes", new Vector2(4.6f, 3.6f),
                    new Vector2(1.1f, 0.55f), 0.3f, new Vector2(1.45f, 0.55f));

                // Étal de marché côté ouest de la place
                PoserPropSolide("Etal_Marche", "etal_marche", new Vector2(-5.4f, 1.6f),
                    new Vector2(1.9f, 0.85f), 0.45f, new Vector2(2.3f, 0.8f));

                // Deux bancs conviviaux en bas de la place
                PoserPropSolide("Banc_Ouest", "banc_bois", new Vector2(-3.8f, -3.4f),
                    new Vector2(1.5f, 0.5f), 0.28f, new Vector2(1.8f, 0.55f));
                PoserPropSolide("Banc_Est", "banc_bois", new Vector2(3.8f, -3.4f),
                    new Vector2(1.5f, 0.5f), 0.28f, new Vector2(1.8f, 0.55f));

                // Lanternes de rue + halos chauds animés (encadrent place, 2 grands escaliers et arche sud)
                Vector2[] lanternes =
                {
                    new Vector2(-6.0f,  4.5f),
                    new Vector2( 6.0f,  4.5f),
                    new Vector2(-3.2f, -4.5f),
                    new Vector2( 3.2f, -4.5f),
                    new Vector2(-2.2f, 11.4f),
                    new Vector2( 2.2f, 11.4f),
                    new Vector2(-2.2f,  8.6f),
                    new Vector2( 2.2f,  8.6f),
                    new Vector2(-3.2f,-15.8f),
                    new Vector2( 3.2f,-15.8f),
                };
                for (int i = 0; i < lanternes.Length; i++)
                {
                    var lp = lanternes[i];
                    PoserPropSolide("Lanterne_" + (i + 1), "lanterne_rue", lp,
                        new Vector2(0.4f, 0.35f), 0.2f, new Vector2(0.8f, 0.38f));

                    var halo = PoserSprite(ambiance, "Halo_Lanterne_" + (i + 1), spriteHalo,
                        lp + new Vector2(0f, 1.35f), "Props", 20, 2.2f);
                    var anim = halo.AddComponent<AmbianceVillage>();
                    anim.mode = AmbianceVillage.Mode.HaloLanterne;
                    anim.amplitude = 0.08f;
                    anim.frequence = 1.5f + (i % 3) * 0.25f;
                    anim.dephasage = i * 1.1f;
                }

                // Charrette marchande près de l'Échoppe
                PoserPropSolide("Charrette_Marchande", "charrette_bois", new Vector2(-18.4f, 5.1f),
                    new Vector2(1.8f, 0.9f), 0.45f, new Vector2(2.3f, 0.85f));

                // Groupes de caisses/tonneaux près des boutiques
                PoserPropSolide("Tonneaux_Echoppe", "tonneaux_caisses", new Vector2(-9.5f, 5.5f),
                    new Vector2(1.1f, 0.65f), 0.32f, new Vector2(1.5f, 0.55f));
                PoserPropSolide("Tonneaux_Forge", "tonneaux_caisses", new Vector2(19.0f, -3.8f),
                    new Vector2(1.1f, 0.65f), 0.32f, new Vector2(1.5f, 0.55f), 0.95f, true);
                PoserPropSolide("Tas_Buches_Forge", "tas_buches", new Vector2(11.8f, -4.0f),
                    new Vector2(1.2f, 0.55f), 0.28f, new Vector2(1.5f, 0.5f));
                PoserPropSolide("Tas_Buches_Sage", "tas_buches", new Vector2(-4.8f, 15.0f),
                    new Vector2(1.2f, 0.55f), 0.28f, new Vector2(1.5f, 0.5f), 0.92f, true);

                // Petites clôtures de jardins devant les cottages
                Vector2[] clotures =
                {
                    new Vector2(-19.5f, -4.8f),
                    new Vector2(-15.2f, -14.2f),
                    new Vector2( 15.2f, -14.2f),
                    new Vector2( 10.4f,   5.8f),
                };
                for (int i = 0; i < clotures.Length; i++)
                    PoserPropSolide("Cloture_" + (i + 1), "cloture_bois", clotures[i],
                        new Vector2(1.85f, 0.38f), 0.22f, new Vector2(2.0f, 0.42f));

                // Arche d'entrée sud (accueillante, 2 colliders sur les piliers uniquement -> passage central 100% libre !)
                var spArche = ChargerSprite("Props/arche_entree.png");
                var arche = PoserSprite(placeProps, "Arche_Entree_Sud", spArche, new Vector2(0.0f, -17.5f));
                arche.layer = layerPropsSolide;
                var pilierG = arche.AddComponent<BoxCollider2D>();
                pilierG.size = new Vector2(0.65f, 0.7f);
                pilierG.offset = new Vector2(-1.65f, 0.35f);
                var pilierD = arche.AddComponent<BoxCollider2D>();
                pilierD.size = new Vector2(0.65f, 0.7f);
                pilierD.offset = new Vector2(1.65f, 0.35f);
                PoserOmbre(ombres, spriteOmbre, new Vector2(-1.65f, -17.3f), 1.1f, 0.55f);
                PoserOmbre(ombres, spriteOmbre, new Vector2( 1.65f, -17.3f), 1.1f, 0.55f);

                // -----------------------------------------------------------------
                // D. ARBRES, BOSQUETS & FLEURS (mix chênes / érables / fruitiers)
                // -----------------------------------------------------------------
                var spErable = ChargerSprite("Nature/arbre_erable.png");
                var spChene = ChargerSprite("Nature/arbre_chene.png");
                var spFruitier = ChargerSprite("Nature/arbre_fruitier.png");
                var spBuisson = ChargerSprite("Nature/buisson_fleuri.png");
                var spFleurs = ChargerSprite("Nature/massif_fleurs.png");

                var rng = new System.Random(20261217);
                var arbresPos = new List<Vector2>();

                void PoserArbre(string nom, Sprite sp, Vector2 pos, float echelle, bool flip)
                {
                    var go = PoserSprite(nature, nom, sp, pos, "Props", 0, echelle, flip);
                    go.layer = layerPropsSolide;
                    var c = go.AddComponent<CircleCollider2D>();
                    c.radius = 0.42f;
                    c.offset = new Vector2(0f, 0.35f);
                    PoserOmbre(ombres, spriteOmbre, pos + new Vector2(0.1f, 0.2f), 2.5f * echelle, 1.0f * echelle);
                    arbresPos.Add(pos);
                }

                // Arbres vedettes placés à la main (terrasse du Sage + abords de la place + entrée)
                (Vector2 p, Sprite s, float sc)[] arbresCles =
                {
                    (new Vector2( -6.8f,  15.6f), spErable,   1.06f),
                    (new Vector2(  6.8f,  15.6f), spErable,   1.04f),
                    (new Vector2( -6.6f,  12.4f), spFruitier, 0.92f),
                    (new Vector2(  6.6f,  12.4f), spChene,    0.96f),
                    (new Vector2(-20.5f,   2.2f), spFruitier, 1.00f),
                    (new Vector2(-20.2f,  -7.2f), spErable,   1.04f),
                    (new Vector2( -6.8f, -11.2f), spChene,    0.96f),
                    (new Vector2(  6.8f, -11.0f), spErable,   0.98f),
                    (new Vector2( 20.5f,   2.2f), spErable,   1.06f),
                    (new Vector2( 20.5f,  -9.2f), spChene,    1.02f),
                    (new Vector2( -7.4f, -17.4f), spErable,   1.02f),
                    (new Vector2(  7.4f, -17.4f), spChene,    1.04f),
                };
                for (int i = 0; i < arbresCles.Length; i++)
                    PoserArbre("Arbre_Place_" + (i + 1), arbresCles[i].s, arbresCles[i].p, arbresCles[i].sc, i % 2 == 1);

                // Ceinture forestière organique en bosquets (évite les falaises et murets 2.5D)
                Sprite[] essences = { spChene, spErable, spChene, spFruitier, spErable };
                for (int i = 0; i < 2600 && arbresPos.Count < 118; i++)
                {
                    float rx = (float)(rng.NextDouble() * 72.0 - 36.0);
                    float ry = (float)(rng.NextDouble() * 58.0 - 27.0);
                    var p = new Vector2(rx, ry);

                    if (EstSurLaPlace(p) || EstSurRelief(p, 1.4f) || DistanceChemin(p) < 3.1f || EstDansEmpriseBatiment(p, 2.5f)) continue;
                    if (Mathf.Abs(p.x) < 10f && p.y > -8f && p.y < 11f) continue;

                    float distCentre = p.magnitude;
                    float distMinSq = distCentre > 21f ? 9.5f : 14.5f;
                    if (arbresPos.Any(a => (a - p).sqrMagnitude < distMinSq)) continue;

                    var essence = essences[rng.Next(essences.Length)];
                    float sc = 0.90f + (float)rng.NextDouble() * 0.24f;
                    PoserArbre("Arbre_" + arbresPos.Count, essence, p, sc, rng.Next(2) == 0);
                    if (rng.Next(3) == 0)
                    {
                        var bp = p + new Vector2((rng.Next(2) == 0 ? -1.1f : 1.1f), -0.35f);
                        if (!EstSurLaPlace(bp) && !EstSurRelief(bp, 0.8f) && DistanceChemin(bp) > 2.0f)
                            PoserSprite(nature, "Buisson_Pied_" + arbresPos.Count, spBuisson, bp, "Props", 0, 0.85f, rng.Next(2) == 0);
                    }
                }

                // Buissons fleuris et parterres de fleurs en petits îlots naturels
                Vector2[] fleursCles =
                {
                    new Vector2(-16.2f,  5.6f), new Vector2( -5.2f, 13.8f), new Vector2(  5.2f, 13.8f),
                    new Vector2( 16.0f,  5.6f), new Vector2(-12.6f, -3.8f), new Vector2( -8.8f,-13.4f),
                    new Vector2(  8.8f,-13.4f), new Vector2( -5.4f, -7.2f), new Vector2(  5.4f, -7.2f),
                    new Vector2( -4.5f,-17.0f), new Vector2(  4.5f,-17.0f),
                };
                for (int i = 0; i < fleursCles.Length; i++)
                {
                    PoserSprite(nature, "Fleurs_Place_" + (i + 1), spFleurs, fleursCles[i], "Props", 0, 0.95f, i % 2 == 1);
                }

                for (int i = 0; i < 60; i++)
                {
                    var p = new Vector2((float)(rng.NextDouble() * 64.0 - 32.0), (float)(rng.NextDouble() * 50.0 - 23.0));
                    if (EstSurLaPlace(p) || EstSurRelief(p, 0.9f) || DistanceChemin(p) < 2.2f || EstDansEmpriseBatiment(p, 1.3f)) continue;
                    if (arbresPos.Any(a => (a - p).sqrMagnitude < 2.5f)) continue;
                    bool estBuisson = (i % 2 == 0);
                    PoserSprite(nature, (estBuisson ? "Buisson_" : "Fleurs_") + i,
                        estBuisson ? spBuisson : spFleurs, p, "Props", 0,
                        0.85f + (float)rng.NextDouble() * 0.30f, rng.Next(2) == 0);
                }

                // -----------------------------------------------------------------
                // E. HABITANTS / PNJ (128 PPU, respiration douce + ombre)
                // -----------------------------------------------------------------
                (string nom, string fichier, Vector2 pos)[] pnjs =
                {
                    ("PNJ_Marchande",  "pnj_marchande",  new Vector2(-12.2f,  3.9f)),
                    ("PNJ_Sage",       "pnj_sage",       new Vector2(  1.2f, 12.6f)),
                    ("PNJ_Herboriste", "pnj_herboriste", new Vector2( 13.5f,  4.0f)),
                    ("PNJ_Forgeron",   "pnj_forgeron",   new Vector2( 14.6f, -5.6f)),
                    ("PNJ_Enfant",     "pnj_enfant",     new Vector2(  2.6f, -1.6f)),
                    ("PNJ_Chien",      "pnj_chien",      new Vector2(  3.7f, -2.0f)),
                };
                for (int i = 0; i < pnjs.Length; i++)
                {
                    var pnj = pnjs[i];
                    var sp = ChargerSprite("PNJ/" + pnj.fichier + ".png");
                    var go = PoserSprite(habitants, pnj.nom, sp, pnj.pos);
                    PoserOmbre(ombres, spriteOmbre, pnj.pos + new Vector2(0f, 0.06f), 0.85f, 0.38f);
                    var anim = go.AddComponent<AmbianceVillage>();
                    anim.mode = AmbianceVillage.Mode.RespirationPnj;
                    anim.amplitude = 0.025f;
                    anim.frequence = 2.1f + i * 0.22f;
                    anim.dephasage = i * 0.9f;
                }

                // -----------------------------------------------------------------
                // F. PARTICULES DOUCES (FEUILLES DORÉES / POUSSIÈRES DE LUMIÈRE)
                // -----------------------------------------------------------------
                CreerParticulesAmbiance(ambiance);

                // -----------------------------------------------------------------
                // G. CAMÉRA & POST-FX PROPRES (NETTETÉ PIXEL ART 128 PPU)
                // -----------------------------------------------------------------
                var cam = cameras[0];
                Undo.RecordObjects(new Object[] { cam, cam.transform }, "Cadrer Village 128px");
                cam.orthographic = true;
                cam.orthographicSize = 11.25f; // ~22.5 tuiles en hauteur = cadrage confortable type Moonlighter
                cam.transform.position = new Vector3(CENTRE.x, CENTRE.y + 1.5f, -10f);
                cam.allowMSAA = false;
                cam.allowHDR = false;
                cam.backgroundColor = new Color(0.36f, 0.54f, 0.25f, 1f);
                cam.transparencySortMode = TransparencySortMode.CustomAxis;
                cam.transparencySortAxis = Vector3.up;

                var postFx = cam.GetComponent<PostFX>();
                if (postFx != null)
                {
                    Undo.RecordObject(postFx, "Nettoyer PostFX Village");
                    postFx.aberration = 0f;
                    postFx.scanlineIntensity = 0f;
                    postFx.tintAmount = 0f;
                    postFx.hueShift = 0f;
                    postFx.vignetteIntensity = 0.18f;
                    postFx.vignetteSoftness = 0.85f;
                    postFx.saturation = 1.04f;
                    postFx.contrast = 1.02f;
                    postFx.intensifyNearAnomaly = false;
                }

                Undo.RegisterCreatedObjectUndo(racine, "Village Moonlighter 128px");
                EditorSceneManager.MarkSceneDirty(scene);
                AssetDatabase.SaveAssets();
                Undo.FlushUndoRecordObjects();
                Undo.CollapseUndoOperations(groupe);
                return Verifier();
            }
            catch
            {
                Undo.RevertAllDownToGroup(groupe);
                if (racine != null) Object.DestroyImmediate(racine);
                throw;
            }
        }

        static void PoserRelief25D(Transform terrain)
        {
            string dir = DOSSIER_TUILES + "/Relief25D/";
            Tile Charger(string nom)
            {
                var t = AssetDatabase.LoadAssetAtPath<Tile>(dir + nom + ".asset");
                if (t == null) throw new InvalidOperationException("Tuile relief 2.5D manquante : " + dir + nom + ".asset");
                return t;
            }

            var fCentre = Charger("Falaise_Centre");
            var fGauche = Charger("Falaise_Gauche");
            var fDroite = Charger("Falaise_Droite");
            var fFlancG = Charger("Falaise_Flanc_G");
            var fFlancD = Charger("Falaise_Flanc_D");
            var mCentre = Charger("Muret_Centre");
            var mGauche = Charger("Muret_Gauche");
            var mDroite = Charger("Muret_Droite");
            var mFlancG = Charger("Muret_Flanc_G");
            var mFlancD = Charger("Muret_Flanc_D");
            var eCentre = Charger("Escalier_Centre");
            var eGauche = Charger("Escalier_Gauche");
            var eDroite = Charger("Escalier_Droite");
            var ombrePied = Charger("Ombre_Pied_Mur");

            var mapOmbres = CreerTilemap(terrain, "Relief_Ombres_Pied", "Ombre_Sol", 0);
            var mapEscaliers = CreerTilemap(terrain, "Relief_Escaliers", "Sol", 5);
            var mapMurs = CreerTilemap(terrain, "Relief_Murs_Solides", "Mur", 0);
            mapMurs.gameObject.layer = LayerMask.NameToLayer("Mur");
            mapMurs.gameObject.AddComponent<TilemapCollider2D>();

            int cx = Mathf.RoundToInt(CENTRE.x);
            int cy = Mathf.RoundToInt(CENTRE.y);

            void PoserMur(int rx, int ry, Tile t, bool avecOmbreSud = true)
            {
                mapMurs.SetTile(new Vector3Int(cx + rx, cy + ry, 0), t);
                if (avecOmbreSud)
                    mapOmbres.SetTile(new Vector3Int(cx + rx, cy + ry - 1, 0), ombrePied);
            }

            // 1. TERRASSE PLACE CENTRALE (Niveau +1) : muret sud aligné exactement sur rx = -8..+8 + grand escalier sud (5 tuiles)
            for (int x = -8; x <= 8; x++)
            {
                if (x >= -2 && x <= 2)
                {
                    Tile esc = (x == -2) ? eGauche : (x == 2) ? eDroite : eCentre;
                    mapEscaliers.SetTile(new Vector3Int(cx + x, cy - 6, 0), esc);
                }
                else
                {
                    Tile m = (x == -8 || x == 3) ? mGauche : (x == -3 || x == 8) ? mDroite : mCentre;
                    PoserMur(x, -6, m, true);
                }
            }
            // Parapets latéraux alignés exactement sur les pilastres d'angle (-8 et +8), ouvertures en y = 0..2
            for (int y = -5; y <= 5; y++)
            {
                if (y >= 0 && y <= 2) continue;
                PoserMur(-8, y, mFlancG, false);
                PoserMur( 8, y, mFlancD, false);
            }

            // 2. PROMONTOIRE NORD DU SAGE (Niveau +2) : falaise moussue + pilastres pierre + grand escalier nord (3 tuiles)
            for (int x = -10; x <= 10; x++)
            {
                if (x >= -1 && x <= 1)
                {
                    Tile esc = (x == -1) ? eGauche : (x == 1) ? eDroite : eCentre;
                    mapEscaliers.SetTile(new Vector3Int(cx + x, cy + 10, 0), esc);
                }
                else if (x == -2) PoserMur(x, 10, mDroite, true);
                else if (x ==  2) PoserMur(x, 10, mGauche, true);
                else
                {
                    Tile f = (x == -10) ? fGauche : (x == 10) ? fDroite : fCentre;
                    PoserMur(x, 10, f, true);
                }
            }
            for (int y = 11; y <= 21; y++)
            {
                PoserMur(-10, y, fFlancG, false);
                PoserMur( 10, y, fFlancD, false);
            }

            // 3. COLLINES D'HORIZON NORD-OUEST & NORD-EST (rejoignent proprement les flancs du promontoire à y = 21)
            for (int x = -38; x <= -11; x++)
                PoserMur(x, 21, x == -38 ? fGauche : fCentre, true);
            for (int x = 11; x <= 38; x++)
                PoserMur(x, 21, x == 38 ? fDroite : fCentre, true);
        }

        static void CreerParticulesAmbiance(Transform parent)
        {
            var go = Creer("Feuilles_et_Lucioles", parent);
            go.transform.position = new Vector3(CENTRE.x, CENTRE.y + 2f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.20f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.86f, 0.45f, 0.65f),
                new Color(0.95f, 0.55f, 0.22f, 0.55f));
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(44f, 34f, 0.1f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.45f, -0.15f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f); // meme mode que x et y : Unity exige les trois courbes dans le meme mode

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sortingLayerName = "Props";
            rend.sortingOrder = 40;
            var mat = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Particle.mat");
            if (mat != null) rend.sharedMaterial = mat;
        }

        // =========================================================================
        // 3. VALIDATION & CAPTURES
        // =========================================================================

        public static string Verifier()
        {
            var scene = SceneManager.GetActiveScene();
            var tous = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            var erreurs = new List<string>();
            Physics2D.SyncTransforms();

            if (tous.Any(t => t.name == "Village_Cloture" || t.name == "Enceinte"))
                erreurs.Add("Ancienne enceinte encore présente.");
            if (tous.Count(t => t.name == RACINE) != 1)
                erreurs.Add("Racine Village_Construction absente ou dupliquée.");

            int manquants = tous.Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
            if (manquants > 0) erreurs.Add("Scripts manquants : " + manquants);

            // Vérification parcours physique depuis l'entrée sud (passe sous l'arche!) jusqu'à chaque seuil
            int masque = LayerMask.GetMask("Mur", "Props_Solide");
            bool Libre(Vector2 rel) => !Physics2D.OverlapCircleAll(CENTRE + rel, 0.30f, masque).Any(c => !c.isTrigger);

            var vus = new HashSet<Vector2Int>();
            var file = new Queue<Vector2Int>();
            var depart = new Vector2Int(0, -22);
            if (!Libre(depart)) erreurs.Add("Point de départ sud bloqué.");
            vus.Add(depart);
            file.Enqueue(depart);
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

            while (file.Count > 0)
            {
                var c = file.Dequeue();
                foreach (var d in dirs)
                {
                    var n = c + d;
                    if (Mathf.Abs(n.x) > 36 || n.y < -26 || n.y > 26 || vus.Contains(n) || !Libre(n)) continue;
                    vus.Add(n);
                    file.Enqueue(n);
                }
            }

            foreach (var b in BATIMENTS)
            {
                if (!tous.Any(t => t.name == b.nom)) erreurs.Add("Bâtiment absent : " + b.nom);
                var seuil = Vector2Int.RoundToInt(b.pos + Vector2.down * 1.2f);
                if (!vus.Contains(seuil)) erreurs.Add($"Seuil inaccessible : {b.nom} ({seuil})");
            }

            if (erreurs.Count > 0) return "ÉCHEC VALIDATION :\n" + string.Join("\n", erreurs);
            return $"Validation OK : {BATIMENTS.Length} bâtiments uniques (128 PPU), arche ouverte, 0 muraille, 0 script manquant, tous les seuils accessibles ({vus.Count} cellules parcourables).";
        }

        public static string SauvegarderEtCapturer()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Village.unity" || EditorApplication.isPlaying)
                return "Ouvrir Assets/Scenes/Village.unity hors mode Play.";

            string rapport = Verifier();
            if (!rapport.StartsWith("Validation OK")) return rapport;

            EditorSceneManager.SaveScene(scene);
            CaptureVues.Capturer(new[]
            {
                new CaptureVues.Vue { nom = "village128_ensemble", cible = CENTRE + new Vector2(0f, 1.0f),  taille = 21f },
                new CaptureVues.Vue { nom = "village128_place",    cible = CENTRE + new Vector2(0f, 2.0f),  taille = 11.25f },
                new CaptureVues.Vue { nom = "village128_echoppe",  cible = CENTRE + new Vector2(-9.5f, 7.5f), taille = 5.5f },
                new CaptureVues.Vue { nom = "village128_nord",     cible = CENTRE + new Vector2(3.0f, 12.5f), taille = 7.5f },
                new CaptureVues.Vue { nom = "village128_entree",   cible = CENTRE + new Vector2(0f, -14.5f), taille = 7.5f },
            });
            return rapport;
        }

        /// <summary>Point d'entrée complet pour exécution Unity -batchmode (-executeMethod).</summary>
        public static void BatchConstruireEtCapturer()
        {
            Debug.Log("[Village128] === Début import + construction + capture ===");
            Debug.Log("[Village128] " + Importer());
            EditorSceneManager.OpenScene("Assets/Scenes/Village.unity", OpenSceneMode.Single);
            string rapport = Construire();
            Debug.Log("[Village128] " + rapport);
            if (!rapport.StartsWith("Validation OK"))
            {
                Debug.LogError("[Village128] Validation échouée : " + rapport);
                EditorApplication.Exit(1);
                return;
            }
            string cap = SauvegarderEtCapturer();
            Debug.Log("[Village128] " + cap);
            Debug.Log("[Village128] === Terminé avec succès ===");
        }
    }
}
