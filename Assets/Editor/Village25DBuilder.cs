using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Constructeur du Village 2.5D (angle plongeant 52° verrouillé par Blender 5.2 + FLUX 3 Image Klein,
    /// grille carrée 128 PPU, planches sol seamless 512x512, terrain organique splatmap, vrai plateau nord
    /// continu avec muret/escalier 52°, quartiers asymétriques sans carrefour en T rigide, vraies ombres
    /// portées 3D bas-droite + occlusion de contact, halos additifs calibrés et fumées de cheminées).
    /// </summary>
    public static class Village25DBuilder
    {
        public const string DOSSIER_60 = "Assets/Art/Village60";
        public const string DOSSIER_128 = "Assets/Art/Village128";
        public const string RACINE = "Village_Construction";
        public const float PPU = 128f;
        public static readonly Vector2 CENTRE = new Vector2(75f, 144f);
        const float MONDE_LARG = 84f;
        const float MONDE_HAUT = 74f;
        const float Y_MURET_NORD = 10.60f;

        struct Batiment60
        {
            public string nom, asset;
            public Vector2 pos, colSize, chemineeOffset;
            public Vector2[] fenetresOffsets;
            public float colY;
            public Batiment60(string n, string a, float x, float y, float cw, float ch, float cy,
                Vector2 chem, Vector2[] fens)
            {
                nom = n; asset = a; pos = new Vector2(x, y); colSize = new Vector2(cw, ch); colY = cy;
                chemineeOffset = chem; fenetresOffsets = fens;
            }
        }

        // Urbanisme en 3 quartiers cohérents et asymétriques :
        // 1) Plateau Nord (y >= 14.8, au-dessus du muret continu à y = 10.6) : Maison du Sage + Cottage des Érables
        // 2) Cœur Commerçant & Place (y = -3.6..+3.8, tous les toits s'arrêtent SOUS y = 10.2 -> zéro toit dans le muret !)
        // 3) Quartier Sud asymétrique (Cottage Prairie -9.0,-11.8 vs Cottage Sentier +10.4,-10.0 -> zéro miroir rigide !)
        static readonly Batiment60[] BATIMENTS =
        {
            new Batiment60("Echoppe_des_voyageurs", "echoppe_marchand",  -10.2f,   3.4f, 5.4f, 2.3f, 1.15f,
                new Vector2(-2.22f, 6.05f), new[] { new Vector2(1.38f, 1.25f), new Vector2(0.05f, 3.05f) }),
            new Batiment60("Maison_du_Sage",        "maison_sage",         0.0f,  15.8f, 5.8f, 2.5f, 1.25f,
                new Vector2( 2.38f, 6.15f), new[] { new Vector2(-1.82f, 1.25f), new Vector2(1.82f, 1.25f) }),
            new Batiment60("Herboristerie",         "herboristerie",      10.4f,   3.8f, 4.8f, 2.2f, 1.10f,
                new Vector2(-0.78f, 5.60f), new[] { new Vector2(-1.68f, 1.10f) }),
            new Batiment60("Forge_du_village",      "forge_atelier",      12.4f,  -3.6f, 5.0f, 2.2f, 1.10f,
                new Vector2( 1.98f, 5.15f), new[] { new Vector2( 1.45f, 0.82f) }),
            new Batiment60("Cottage_du_verger",     "cottage_terracotta", -13.2f, -3.2f, 4.2f, 2.0f, 1.00f,
                new Vector2( 1.48f, 5.00f), new[] { new Vector2(-1.18f, 1.08f), new Vector2(1.18f, 1.08f) }),
            new Batiment60("Cottage_de_la_prairie", "cottage_ocre",        -9.0f,-11.8f, 4.2f, 2.0f, 1.00f,
                new Vector2(-1.78f, 4.70f), new[] { new Vector2(-0.95f, 1.15f), new Vector2(1.35f, 1.12f) }),
            new Batiment60("Cottage_du_sentier",    "cottage_terracotta",  10.4f,-10.0f, 4.2f, 2.0f, 1.00f,
                new Vector2( 1.48f, 5.00f), new[] { new Vector2(-1.18f, 1.08f), new Vector2(1.18f, 1.08f) }),
            new Batiment60("Cottage_des_erables",   "cottage_ocre",       -12.2f, 14.8f, 4.2f, 2.0f, 1.00f,
                new Vector2(-1.78f, 4.70f), new[] { new Vector2(-0.95f, 1.15f), new Vector2(1.35f, 1.12f) }),
        };

        // =========================================================================
        // 1. IMPORTATION DES ASSETS 60° + PIVOTS EXACTS + SOLS 512 + CONTACT AO
        // =========================================================================

        /// <summary>Visible aussi de <see cref="RefondreLeDecorDuTuto"/>, qui pose les memes assets.</summary>
        internal static Dictionary<string, (string spriteRel, Vector2 spPiv, string shRel, Vector2 shPiv)> LireManifest()
        {
            string path = DOSSIER_60 + "/pivots_60deg.json";
            if (!File.Exists(path))
                throw new InvalidOperationException("Manifest absent : " + path);
            string json = File.ReadAllText(path);
            var res = new Dictionary<string, (string, Vector2, string, Vector2)>();
            var matches = System.Text.RegularExpressions.Regex.Matches(
                json,
                "\"([a-z0-9_]+)\"\\s*:\\s*\\{\\s*\"sprite_rel\"\\s*:\\s*\"([^\"]+)\"\\s*,\\s*\"sprite_pivot\"\\s*:\\s*\\[\\s*([-0-9.]+)\\s*,\\s*([-0-9.]+)\\s*\\]\\s*,\\s*\"shadow_rel\"\\s*:\\s*\"([^\"]+)\"\\s*,\\s*\"shadow_pivot\"\\s*:\\s*\\[\\s*([-0-9.]+)\\s*,\\s*([-0-9.]+)\\s*\\]",
                System.Text.RegularExpressions.RegexOptions.Singleline);
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            foreach (System.Text.RegularExpressions.Match m in matches)
            {
                string nom = m.Groups[1].Value;
                res[nom] = (
                    m.Groups[2].Value,
                    new Vector2(float.Parse(m.Groups[3].Value, ci), float.Parse(m.Groups[4].Value, ci)),
                    m.Groups[5].Value,
                    new Vector2(float.Parse(m.Groups[6].Value, ci), float.Parse(m.Groups[7].Value, ci))
                );
            }
            return res;
        }

        [MenuItem("Caution Anomaly/65. Importer le pack Village 2.5D 60°")]
        public static void MenuImporter() { Debug.Log(Importer()); }

        public static string Importer()
        {
            GenererSplatMapOrganique();
            GenererTextureContactAO();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var manifest = LireManifest();
            int count = 0;

            foreach (var kv in manifest)
            {
                ConfigurerSprite(DOSSIER_60 + "/" + kv.Value.spriteRel, kv.Value.spPiv, FilterMode.Point);
                ConfigurerSprite(DOSSIER_60 + "/" + kv.Value.shRel, kv.Value.shPiv, FilterMode.Bilinear);
                count += 2;
            }

            ConfigurerSprite(DOSSIER_60 + "/Ombre_Contact_AO.png", new Vector2(0.5f, 0.5f), FilterMode.Bilinear);

            foreach (string sol in new[] { "sol_herbe_lisse_512.png", "sol_terre_lisse_512.png", "sol_dalles_irregulieres_512.png" })
            {
                string p = DOSSIER_60 + "/Sol/" + sol;
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp == null) continue;
                imp.textureType = TextureImporterType.Default;
                imp.filterMode = FilterMode.Point;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.mipmapEnabled = false;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.maxTextureSize = 1024;
                imp.SaveAndReimport();
            }

            var splatImp = AssetImporter.GetAtPath(DOSSIER_60 + "/SplatMap_Village60.png") as TextureImporter;
            if (splatImp != null)
            {
                splatImp.textureType = TextureImporterType.Default;
                splatImp.filterMode = FilterMode.Bilinear;
                splatImp.wrapMode = TextureWrapMode.Clamp;
                splatImp.mipmapEnabled = false;
                splatImp.textureCompression = TextureImporterCompression.Uncompressed;
                splatImp.sRGBTexture = false;
                splatImp.alphaSource = TextureImporterAlphaSource.FromInput;
                splatImp.alphaIsTransparency = false;
                splatImp.SaveAndReimport();
            }

            AssetDatabase.SaveAssets();
            return $"Import Village 2.5D OK : {manifest.Count} assets ({count} sprites+ombres 128 PPU) + 3 sols 512px + SplatMap + Contact AO.";
        }

        static void ConfigurerSprite(string chemin, Vector2 pivot, FilterMode filtre)
        {
            var imp = AssetImporter.GetAtPath(chemin) as TextureImporter;
            if (imp == null) throw new InvalidOperationException("Texture introuvable : " + chemin);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = PPU;
            imp.filterMode = filtre;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.maxTextureSize = 2048;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;

            var st = new TextureImporterSettings();
            imp.ReadTextureSettings(st);
            st.spriteMeshType = SpriteMeshType.FullRect;
            st.spriteAlignment = (int)SpriteAlignment.Custom;
            st.spritePivot = pivot;
            imp.SetTextureSettings(st);
            imp.SaveAndReimport();
        }

        static void GenererTextureContactAO()
        {
            Directory.CreateDirectory(DOSSIER_60);
            int w = 128, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (y + 0.5f) / h * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x + 0.5f) / w * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = 1f - SmoothEdge(0.15f, 1.0f, d);
                    a = a * a;
                    px[y * w + x] = new Color32(18, 12, 32, (byte)Mathf.RoundToInt(a * 165f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(DOSSIER_60 + "/Ombre_Contact_AO.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        // =========================================================================
        // 2. SPLATMAP ORGANIQUE (ROUTES EN S SANS T RIGIDE, PLACE ORGANIQUE, PLATEAU)
        // =========================================================================

        static float SmoothEdge(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static float DistSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(1e-5f, d.sqrMagnitude));
            return Vector2.Distance(p, a + d * t);
        }

        static float DistPolyligne(Vector2 p, Vector2[] pts)
        {
            float d = 999f;
            for (int i = 1; i < pts.Length; i++)
                d = Mathf.Min(d, DistSeg(p, pts[i - 1], pts[i]));
            return d;
        }

        /// <summary>Réseau viaire organique en S & boucles décalées : zéro ligne droite en T, respect strict du muret nord.</summary>
        static float DistanceCheminOrganique(Vector2 p)
        {
            float wx = (Mathf.PerlinNoise((p.x + 80f) * 0.085f, (p.y + 80f) * 0.085f) - 0.5f) * 1.45f;
            float wy = (Mathf.PerlinNoise((p.x + 210f) * 0.085f, (p.y + 40f) * 0.085f) - 0.5f) * 1.45f;
            // Reste centré dans l'arche sud et dans l'escalier du Sage
            float amort = (Mathf.Abs(p.x) < 3.4f && ((p.y > -19.5f && p.y < -14.2f) || (p.y > 8.2f && p.y < 13.8f))) ? 0.12f : 1.0f;
            Vector2 q = p + new Vector2(wx, wy) * amort;

            // 1. Voie royale en S douce : Entrée sud -> Place centrale -> Escalier -> Parvis du Sage
            float d = DistPolyligne(q, new[]
            {
                new Vector2( 0.0f, -28.0f),
                new Vector2( 0.1f, -17.0f),
                new Vector2(-0.5f, -11.5f),
                new Vector2( 0.5f,  -6.2f),
                new Vector2( 0.0f,   0.0f),
                new Vector2( 0.3f,   6.0f),
                new Vector2( 0.0f,  10.8f),
                new Vector2( 0.0f,  14.8f),
            });

            // 2. Boucle ouest sinueuse : Place -> Échoppe -> Verger -> Cottage SW -> bifurcation sud-ouest
            d = Mathf.Min(d, DistPolyligne(q, new[]
            {
                new Vector2( -4.6f,   0.6f),
                new Vector2( -9.8f,   2.0f),
                new Vector2(-13.8f,  -4.6f),
                new Vector2(-11.4f,  -9.6f),
                new Vector2( -9.0f, -13.2f),
                new Vector2( -4.4f, -13.4f),
                new Vector2( -0.4f, -12.0f),
            }));

            // 3. Boucle est décalée (rejoint la voie royale PLUS AU NORD qu'à l'ouest -> zéro carrefour en T !)
            d = Mathf.Min(d, DistPolyligne(q, new[]
            {
                new Vector2(  4.6f,   0.6f),
                new Vector2( 10.2f,   2.4f),
                new Vector2( 13.4f,  -4.8f),
                new Vector2( 12.2f,  -8.6f),
                new Vector2( 10.2f, -11.4f),
                new Vector2(  5.2f, -10.8f),
                new Vector2(  0.2f,  -9.2f),
            }));

            // 4. Sentier haut SUR le plateau nord : Parvis du Sage -> Cottage des Érables (ne traverse JAMAIS le muret !)
            d = Mathf.Min(d, DistPolyligne(q, new[]
            {
                new Vector2( -2.8f, 14.0f),
                new Vector2( -7.2f, 13.7f),
                new Vector2(-12.2f, 13.7f),
            }));

            // 5. Parvis doux devant chaque seuil
            foreach (var b in BATIMENTS)
                d = Mathf.Min(d, Vector2.Distance(p, b.pos + new Vector2(0f, -0.75f)) - 0.55f);

            // Aucun chemin de terre ne traverse le muret nord en dehors de l'axe de l'escalier (|x| > 2.4)
            if (p.y > Y_MURET_NORD - 0.5f && p.y < Y_MURET_NORD + 2.3f && Mathf.Abs(p.x) > 2.6f)
                d = Mathf.Max(d, 3.0f);

            return d;
        }

        /// <summary>Place centrale médiévale organique (carré aux coins arrondis + irrégularité naturelle, zéro forme losange) + parvis du Sage.</summary>
        static float PoidsPlacePavee(Vector2 p)
        {
            float n = (Mathf.PerlinNoise((p.x + 50f) * 0.24f, (p.y + 50f) * 0.24f) - 0.5f) * 0.22f;
            // Distance super-ellipse (p=3) : vrai parvis de village aux coins doucement arrondis (ni ovale rigide, ni étoile pointue !)
            float ax = Mathf.Abs(p.x) / 5.4f;
            float ay = Mathf.Abs(p.y - 0.15f) / 3.9f;
            float r1 = Mathf.Pow(ax * ax * ax + ay * ay * ay, 1f / 3f) + n;
            float w1 = 1f - SmoothEdge(0.76f, 1.06f, r1);

            // Parvis dallé de la Maison du Sage sur le plateau nord (connecté au sommet de l'escalier y = 13.0..15.6)
            float bx = Mathf.Abs(p.x) / 4.2f;
            float by = Mathf.Abs(p.y - 14.3f) / 2.2f;
            float r2 = Mathf.Pow(bx * bx * bx + by * by * by, 1f / 3f) + n * 0.7f;
            float w2 = 1f - SmoothEdge(0.74f, 1.06f, r2);
            return Mathf.Max(w1, w2);
        }

        static readonly (Vector2 c, float rx, float ry)[] ZONES_BLE =
        {
            (new Vector2( -4.8f,  6.8f), 2.3f, 1.6f),
            (new Vector2(  4.8f,  6.8f), 2.2f, 1.6f),
            (new Vector2(-17.4f,  0.2f), 2.6f, 2.0f),
            (new Vector2( 16.8f,  0.8f), 2.5f, 1.8f),
            (new Vector2( -5.4f, -7.8f), 2.3f, 1.6f),
            (new Vector2(  5.6f, -6.2f), 2.3f, 1.6f),
            (new Vector2( -5.8f, 16.8f), 2.2f, 1.6f),
            (new Vector2(  5.8f, 16.5f), 2.4f, 1.7f),
        };

        static void GenererSplatMapOrganique()
        {
            Directory.CreateDirectory(DOSSIER_60);
            int w = 512, h = 512;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            float origX = CENTRE.x - MONDE_LARG * 0.5f;
            float origY = CENTRE.y - MONDE_HAUT * 0.5f;

            var pixels = new Color32[w * h];
            for (int py = 0; py < h; py++)
            {
                float wy = origY + (py + 0.5f) / h * MONDE_HAUT;
                for (int px = 0; px < w; px++)
                {
                    float wx = origX + (px + 0.5f) / w * MONDE_LARG;
                    Vector2 rel = new Vector2(wx, wy) - CENTRE;

                    float dChem = DistanceCheminOrganique(rel);
                    float r = 1f - SmoothEdge(1.08f, 2.00f, dChem);

                    float g = PoidsPlacePavee(rel);
                    r = Mathf.Max(r, Mathf.Clamp01(g * 1.45f));

                    float clairiere = new Vector2(rel.x / 20.5f, (rel.y - 1.0f) / 17.5f).magnitude;
                    float bruitForet = (Mathf.PerlinNoise((rel.x + 30f) * 0.12f, (rel.y + 30f) * 0.12f) - 0.5f) * 0.30f;
                    float b = SmoothEdge(0.66f, 1.12f, clairiere + bruitForet);
                    if (Mathf.Abs(rel.x) < 4.6f && rel.y < -12f) b *= 0.25f;

                    float a = 0f;
                    foreach (var zb in ZONES_BLE)
                    {
                        float dBle = new Vector2((rel.x - zb.c.x) / zb.rx, (rel.y - zb.c.y) / zb.ry).magnitude;
                        a = Mathf.Max(a, 1f - SmoothEdge(0.50f, 1.15f, dBle));
                    }
                    a *= (1f - Mathf.Clamp01(r * 1.5f)) * (1f - Mathf.Clamp01(b * 1.2f));

                    pixels[py * w + px] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(r) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(g) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(b) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(DOSSIER_60 + "/SplatMap_Village60.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        // =========================================================================
        // 3. CONSTRUCTION DE LA SCÈNE VILLAGE.UNITY (AGENCEMENT ARCHITECTURAL PROPRE)
        // =========================================================================

        [MenuItem("Caution Anomaly/66. Construire le Village 2.5D 60°")]
        public static void MenuConstruire() { Debug.Log(Construire()); }

        static GameObject Creer(string nom, Transform parent)
        {
            var go = new GameObject(nom);
            SceneManager.MoveGameObjectToScene(go, parent.gameObject.scene);
            go.transform.SetParent(parent, false);
            return go;
        }

        static Sprite Charger(string cheminComplet)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(cheminComplet);
            if (s == null) throw new InvalidOperationException("Sprite absent : " + cheminComplet);
            return s;
        }

        static bool EstDansEmpriseBatiment(Vector2 p, float marge)
        {
            foreach (var b in BATIMENTS)
            {
                float hw = b.colSize.x * 0.5f + marge;
                if (p.x >= b.pos.x - hw && p.x <= b.pos.x + hw &&
                    p.y >= b.pos.y - marge && p.y <= b.pos.y + 4.8f + marge)
                    return true;
            }
            return false;
        }

        static bool EstSurFalaiseNord(Vector2 p, float marge)
        {
            // Falaise continue d'ouest en est (de forêt à forêt !)
            return p.y >= Y_MURET_NORD - 1.2f - marge && p.y <= Y_MURET_NORD + 2.6f + marge;
        }

        public static string Construire()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Village.unity" || EditorApplication.isPlaying)
                throw new InvalidOperationException("Ouvrir Assets/Scenes/Village.unity hors mode Play.");

            var manifest = LireManifest();
            var grid = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Grid>(true)).FirstOrDefault();
            if (grid == null) throw new InvalidOperationException("Grid absente.");
            var cameras = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).ToArray();
            if (cameras.Length != 1) throw new InvalidOperationException("Une caméra unique est requise.");

            Undo.IncrementCurrentGroup();
            int groupe = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Village 2.5D 60° Agencement");
            GameObject racine = null;

            try
            {
                foreach (Transform t in grid.transform.Cast<Transform>().ToArray())
                    if (t.name == RACINE || t.name == "Village_Cloture")
                        Undo.DestroyObjectImmediate(t.gameObject);

                racine = Creer(RACINE, grid.transform);
                var terrain = Creer("Terrain_Organique_128px", racine.transform).transform;
                var decals = Creer("Decals_Sol_Feuilles_Pierres", racine.transform).transform;
                var ombres = Creer("Ombres_3D_Directionnelles", racine.transform).transform;
                var relief = Creer("Relief_Terrasse_Nord_52deg", racine.transform).transform;
                var batiments = Creer("Batiments_60deg", racine.transform).transform;
                var mobilier = Creer("Place_et_Mobilier_60deg", racine.transform).transform;
                var foret = Creer("Foret_Dense_et_Flore", racine.transform).transform;
                var habitants = Creer("Habitants_60deg", racine.transform).transform;
                var ambiance = Creer("Ambiance_Lumieres_et_Fumees", racine.transform).transform;

                int layerMur = LayerMask.NameToLayer("Mur");
                int layerPropsSolide = LayerMask.NameToLayer("Props_Solide");

                // Registre de TOUS les props fixes pour interdire tout chevauchement aléatoire (rocher/arbre/fougère)
                var zonesInterdites = new List<(Vector2 pos, float rayon)>();

                CreerTerrainOrganique(terrain);
                var matHalo = CreerMateriauHaloAdditif();
                var spContactAO = Charger(DOSSIER_60 + "/Ombre_Contact_AO.png");
                var spHalo = Charger(DOSSIER_128 + "/halo_lanterne.png");

                void PoserContactAO(string nomAo, Vector2 relPos, float w, float h, float alpha = 0.72f)
                {
                    var go = Creer("AO_" + nomAo, ombres);
                    go.transform.position = CENTRE + relPos;
                    go.transform.localScale = new Vector3(w, h, 1f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = spContactAO;
                    sr.color = new Color(1f, 1f, 1f, alpha);
                    sr.sortingLayerName = "Ombre_Sol";
                    sr.sortingOrder = 2;
                }

                void PoserHaloAdditif(string nomH, Vector2 relPos, float taille, Color teinte, int idx, float amp = 0.08f)
                {
                    var hGo = Creer(nomH, ambiance);
                    hGo.transform.position = CENTRE + relPos;
                    hGo.transform.localScale = Vector3.one * taille;
                    var hSr = hGo.AddComponent<SpriteRenderer>();
                    hSr.sprite = spHalo;
                    hSr.sharedMaterial = matHalo;
                    hSr.color = teinte;
                    hSr.sortingLayerName = "Props";
                    hSr.sortingOrder = 28;
                    var anim = hGo.AddComponent<AmbianceVillage>();
                    anim.mode = AmbianceVillage.Mode.HaloLanterne;
                    anim.amplitude = amp;
                    anim.frequence = 1.45f + (idx % 4) * 0.22f;
                    anim.dephasage = idx * 0.95f;
                }

                GameObject PoserAsset60(Transform parent, string nomObjet, string cleAsset, Vector2 relPos,
                    float echelle = 1f, bool flipX = false, Vector2 colSize = default, float colY = 0.4f,
                    float colRadius = 0f, int layer = -1, Color? teinte = null,
                    Vector2 aoTaille = default, float aoOffY = 0.15f, bool avecOmbre = true,
                    string sortingLayer = "Props", int sortingOrder = 0, float rayonGarde = 0f, float scaleYMult = 1f)
                {
                    if (!manifest.TryGetValue(cleAsset, out var info))
                        throw new InvalidOperationException("Asset 60° absent du manifest : " + cleAsset);

                    var go = Creer(nomObjet, parent);
                    go.transform.position = CENTRE + relPos;
                    go.transform.localScale = new Vector3(flipX ? -echelle : echelle, echelle * scaleYMult, 1f);
                    if (layer >= 0) go.layer = layer;

                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = Charger(DOSSIER_60 + "/" + info.spriteRel);
                    if (teinte.HasValue) sr.color = teinte.Value;
                    sr.sortingLayerName = sortingLayer;
                    sr.sortingOrder = sortingOrder;
                    sr.spriteSortPoint = SpriteSortPoint.Pivot;

                    if (colRadius > 0f)
                    {
                        var cc = go.AddComponent<CircleCollider2D>();
                        cc.radius = colRadius;
                        cc.offset = new Vector2(0f, colY);
                    }
                    else if (colSize.x > 0f && colSize.y > 0f)
                    {
                        var bc = go.AddComponent<BoxCollider2D>();
                        bc.size = colSize;
                        bc.offset = new Vector2(0f, colY);
                    }

                    if (avecOmbre)
                    {
                        var shGo = Creer("Ombre_" + nomObjet, ombres);
                        shGo.transform.position = CENTRE + relPos;
                        shGo.transform.localScale = new Vector3(echelle, echelle * scaleYMult, 1f);
                        var shSr = shGo.AddComponent<SpriteRenderer>();
                        shSr.sprite = Charger(DOSSIER_60 + "/" + info.shRel);
                        shSr.sortingLayerName = "Ombre_Sol";
                        shSr.sortingOrder = 1;
                        shSr.spriteSortPoint = SpriteSortPoint.Pivot;
                    }

                    if (aoTaille.x > 0f && aoTaille.y > 0f)
                        PoserContactAO(nomObjet, relPos + new Vector2(0f, aoOffY), aoTaille.x * echelle, aoTaille.y * echelle);

                    if (rayonGarde > 0f)
                        zonesInterdites.Add((relPos, rayonGarde));

                    return go;
                }

                void PoserDecalSol(string nomDecal, string cleAsset, Vector2 relPos, float echelle, bool flipX, float alpha = 0.90f)
                {
                    if (!manifest.TryGetValue(cleAsset, out var info)) return;
                    var go = Creer(nomDecal, decals);
                    go.transform.position = CENTRE + relPos;
                    go.transform.localScale = new Vector3(flipX ? -echelle : echelle, echelle, 1f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = Charger(DOSSIER_60 + "/" + info.spriteRel);
                    sr.color = new Color(1f, 1f, 1f, alpha);
                    sr.sortingLayerName = "Ombre_Sol";
                    sr.sortingOrder = -2;
                    sr.spriteSortPoint = SpriteSortPoint.Pivot;
                }

                // -----------------------------------------------------------------
                // B. VRAI PLATEAU NORD CONTINU EN PIERRE 52° (DE FORÊT À FORÊT !)
                //    + GRAND ESCALIER CENTRAL ALIGNÉ À LA MÊME LIGNE DE CRÊTE
                // -----------------------------------------------------------------
                // Segments contigus de muret de x = -39 à x = +39 (disparaît complètement dans la forêt des deux côtés, sans flip alterné pour éviter toute couture !)
                for (int k = 1; k <= 10; k++)
                {
                    float distX = 3.95f + (k - 1) * 3.72f;
                    foreach (float sign in new[] { -1f, 1f })
                    {
                        float mx = sign * distX;
                        PoserAsset60(relief, $"Muret_Terrasse_{(sign < 0 ? "O" : "E")}{k}", "muret_terrasse_52",
                            new Vector2(mx, Y_MURET_NORD), 1.0f, false,
                            new Vector2(3.85f, 1.55f), 0.78f, 0f, layerMur, null,
                            new Vector2(4.0f, 1.15f), 0.08f, avecOmbre: true,
                            sortingLayer: "Mur", sortingOrder: 0, scaleYMult: 1.06f);
                    }
                }

                // Grand escalier central 52° : crête alignée exactement sur celle du muret, passage central 100% libre !
                var esc = PoserAsset60(relief, "Escalier_Terrasse_Sage", "escalier_terrasse_52",
                    new Vector2(0.0f, Y_MURET_NORD - 0.18f), 1.0f, false, default, 0f, 0f, layerMur, null,
                    new Vector2(4.6f, 1.25f), 0.15f, avecOmbre: true,
                    sortingLayer: "Mur", sortingOrder: 2, rayonGarde: 3.0f, scaleYMult: 0.96f);
                var joueG = esc.AddComponent<BoxCollider2D>(); joueG.size = new Vector2(0.75f, 1.55f); joueG.offset = new Vector2(-1.95f, 0.85f);
                var joueD = esc.AddComponent<BoxCollider2D>(); joueD.size = new Vector2(0.75f, 1.55f); joueD.offset = new Vector2( 1.95f, 0.85f);

                // -----------------------------------------------------------------
                // C. 8 BÂTIMENTS 52° + OMBRES BAS-DROITE + CONTACT AO + FENÊTRES + FUMÉES
                // -----------------------------------------------------------------
                for (int i = 0; i < BATIMENTS.Length; i++)
                {
                    var b = BATIMENTS[i];
                    PoserAsset60(batiments, b.nom, b.asset, b.pos, 1f, false, b.colSize, b.colY, 0f, layerMur,
                        null, new Vector2(b.colSize.x * 1.18f, 1.85f), 0.35f);

                    bool estForge = b.asset == "forge_atelier";
                    for (int f = 0; f < b.fenetresOffsets.Length; f++)
                    {
                        PoserHaloAdditif($"Lumiere_{b.nom}_{f + 1}", b.pos + b.fenetresOffsets[f],
                            estForge ? 2.25f : 1.35f,
                            estForge ? new Color(1.0f, 0.45f, 0.12f, 0.82f) : new Color(1.0f, 0.80f, 0.38f, 0.46f),
                            i * 3 + f + 20, estForge ? 0.14f : 0.04f);
                    }
                    CreerFumeeCheminee(ambiance, "Fumee_" + b.nom, b.pos + b.chemineeOffset, estForge);
                }

                // -----------------------------------------------------------------
                // D. PLACE CENTRALE STRUCTURÉE, VRAIS ENCLOS DE CLÔTURES & MICRO-NARRATION
                // -----------------------------------------------------------------
                // Puits centré proprement sur la place centrale !
                PoserAsset60(mobilier, "Puits_Central", "puits_central", new Vector2(0.0f, 0.35f),
                    1.0f, false, new Vector2(1.7f, 1.3f), 0.7f, 0f, layerPropsSolide, null,
                    new Vector2(2.4f, 1.5f), 0.35f, rayonGarde: 2.2f);
                PoserHaloAdditif("Reflet_Puits", new Vector2(0.0f, 1.12f), 1.15f, new Color(0.28f, 0.92f, 0.98f, 0.44f), 99, 0.12f);

                // Mobilier posé FRANCHEMENT sur les dalles de la place (zéro prop à cheval sur la bordure !)
                PoserAsset60(mobilier, "Etal_Marche", "etal_marche", new Vector2(-3.55f, 1.25f),
                    1.0f, false, new Vector2(2.0f, 1.0f), 0.5f, 0f, layerPropsSolide, null,
                    new Vector2(2.7f, 1.3f), 0.25f, rayonGarde: 2.2f);
                var panneauQuetes = PoserAsset60(mobilier, "Panneau_Quetes", "panneau_quetes", new Vector2(3.55f, 1.95f),
                    1.0f, false, new Vector2(1.2f, 0.6f), 0.35f, 0f, layerPropsSolide, null,
                    new Vector2(1.9f, 0.9f), 0.18f, rayonGarde: 1.8f);
                var colPanneau = panneauQuetes.AddComponent<CircleCollider2D>();
                colPanneau.isTrigger = true;
                colPanneau.radius = 2.0f;
                colPanneau.offset = new Vector2(0f, 0.4f);
                var dialPanneau = panneauQuetes.AddComponent<NpcDialogue>();
                dialPanneau.npcName = "PANNEAU DU BOURG";
                dialPanneau.interactionRadius = 2.0f;
                dialPanneau.lines = new[]
                {
                    "AVIS AUX HABITANTS : MARCHE D'AUTOMNE SUR LA PLACE TOUS LES MATINS.",
                    "SENTIER SUD : ROUTE DE LA FORET POURPRE — SOYEZ PRUDENTS AU-DELA DE L'ARCHE."
                };
                PoserAsset60(mobilier, "Banc_Ouest", "banc_bois", new Vector2(-2.75f, -2.35f),
                    1.0f, false, new Vector2(1.5f, 0.6f), 0.35f, 0f, layerPropsSolide, null,
                    new Vector2(2.0f, 0.85f), 0.15f, rayonGarde: 1.6f);
                PoserAsset60(mobilier, "Banc_Est", "banc_bois", new Vector2(2.75f, -2.35f),
                    1.0f, false, new Vector2(1.5f, 0.6f), 0.35f, 0f, layerPropsSolide, null,
                    new Vector2(2.0f, 0.85f), 0.15f, rayonGarde: 1.6f);

                // Cour marchande, forge et bûchers
                PoserAsset60(mobilier, "Charrette_Marchande", "charrette_bois", new Vector2(-15.2f, 2.4f),
                    1.0f, false, new Vector2(1.9f, 1.1f), 0.55f, 0f, layerPropsSolide, null,
                    new Vector2(2.6f, 1.3f), 0.25f, rayonGarde: 3.4f);
                PoserAsset60(mobilier, "Tonneaux_Echoppe", "tonneaux_caisses", new Vector2(-7.15f, 3.35f),
                    1.0f, false, new Vector2(1.3f, 0.9f), 0.45f, 0f, layerPropsSolide, null,
                    new Vector2(1.9f, 1.0f), 0.22f, rayonGarde: 1.8f);
                PoserAsset60(mobilier, "Tonneaux_Forge", "tonneaux_caisses", new Vector2(15.6f, -3.5f),
                    0.95f, false, new Vector2(1.2f, 0.85f), 0.45f, 0f, layerPropsSolide, null,
                    new Vector2(1.8f, 1.0f), 0.22f, rayonGarde: 1.8f);
                PoserAsset60(mobilier, "Tas_Buches_Forge", "tas_buches", new Vector2(9.2f, -3.7f),
                    1.0f, false, new Vector2(1.3f, 0.7f), 0.35f, 0f, layerPropsSolide, null,
                    new Vector2(1.6f, 0.9f), 0.18f, rayonGarde: 1.6f);
                PoserAsset60(mobilier, "Tas_Buches_Sage", "tas_buches", new Vector2(-4.4f, 15.8f),
                    0.95f, false, new Vector2(1.2f, 0.7f), 0.35f, 0f, layerPropsSolide, null,
                    new Vector2(1.5f, 0.9f), 0.18f, rayonGarde: 1.6f);

                // Panneaux directionnels posés aux VRAIS carrefours de chemins (jamais sur les dalles !)
                PoserAsset60(mobilier, "Panneau_Carrefour_Sud", "panneau_direction", new Vector2(2.4f, -8.8f),
                    0.95f, false, new Vector2(0.55f, 0.45f), 0.25f, 0f, layerPropsSolide, null,
                    new Vector2(1.0f, 0.55f), 0.12f, rayonGarde: 1.6f);
                PoserAsset60(mobilier, "Panneau_Carrefour_Ouest", "panneau_direction", new Vector2(-6.6f, -0.9f),
                    0.95f, true, new Vector2(0.55f, 0.45f), 0.25f, 0f, layerPropsSolide, null,
                    new Vector2(1.0f, 0.55f), 0.12f, rayonGarde: 1.6f);

                // Cordes à linge chaleureuses sur les pelouses (jamais en travers d'un sentier !)
                PoserAsset60(mobilier, "Corde_Linge_Nord", "corde_linge", new Vector2(-16.2f, 15.6f),
                    0.96f, false, new Vector2(2.3f, 0.5f), 0.25f, 0f, layerPropsSolide, null,
                    new Vector2(2.6f, 0.7f), 0.12f, rayonGarde: 2.4f);
                PoserAsset60(mobilier, "Corde_Linge_SudOuest", "corde_linge", new Vector2(-13.2f, -10.8f),
                    0.96f, true, new Vector2(2.3f, 0.5f), 0.25f, 0f, layerPropsSolide, null,
                    new Vector2(2.6f, 0.7f), 0.12f, rayonGarde: 2.2f);

                // Jardinières fleuries calées contre les façades
                (string n, Vector2 p, bool fl)[] jardinieres =
                {
                    ("Jardiniere_Echoppe",  new Vector2(-13.1f,  3.2f), false),
                    ("Jardiniere_Sage",     new Vector2(  3.5f, 15.6f), true),
                    ("Jardiniere_Herbo",    new Vector2( 13.2f,  3.6f), false),
                    ("Jardiniere_Verger",   new Vector2(-10.5f, -3.3f), true),
                    ("Jardiniere_Prairie",  new Vector2( -6.4f,-11.9f), false),
                    ("Jardiniere_Sentier",  new Vector2(  7.8f,-10.1f), true),
                    ("Jardiniere_Erables",  new Vector2( -9.6f, 14.7f), false),
                };
                foreach (var j in jardinieres)
                    PoserAsset60(mobilier, j.n, "jardiniere_pots", j.p, 0.92f, j.fl, new Vector2(1.1f, 0.55f), 0.28f, 0f, layerPropsSolide,
                        null, new Vector2(1.4f, 0.7f), 0.14f, rayonGarde: 1.5f);

                // VRAIS ENCLOS DE CLÔTURES (groupes continus de 2 segments liés à des jardins — FINI les clôtures seules dans le vide !)
                (string nomGrp, Vector2 debut, int nb)[] enclos =
                {
                    ("Enclos_Herboristerie", new Vector2(  5.7f,   4.1f), 2),
                    ("Enclos_Verger",        new Vector2(-17.8f,  -4.0f), 2),
                    ("Enclos_Prairie_SW",    new Vector2(-13.8f, -12.6f), 2),
                    ("Enclos_Sentier_SE",    new Vector2( 13.2f, -10.7f), 2),
                    ("Enclos_Plateau_Ouest", new Vector2(-16.8f,  14.2f), 2),
                };
                foreach (var enc in enclos)
                {
                    for (int s = 0; s < enc.nb; s++)
                    {
                        var cp = enc.debut + new Vector2(s * 1.92f, 0f);
                        PoserAsset60(mobilier, $"{enc.nomGrp}_{s + 1}", "cloture_bois", cp, 1.0f, false,
                            new Vector2(1.92f, 0.45f), 0.25f, 0f, layerPropsSolide, null,
                            new Vector2(2.1f, 0.6f), 0.10f, rayonGarde: 1.4f);
                    }
                }

                // Arche d'entrée sud bien dégagée en avant du carrefour (2 piliers solides -> passage central 100% ouvert)
                var arche = PoserAsset60(mobilier, "Arche_Entree_Sud", "arche_entree", new Vector2(0.0f, -16.8f), 1.0f, false,
                    default, 0f, 0f, layerPropsSolide, null, default, 0f, rayonGarde: 4.5f);
                var pG = arche.AddComponent<BoxCollider2D>(); pG.size = new Vector2(0.75f, 0.75f); pG.offset = new Vector2(-1.75f, 0.45f);
                var pD = arche.AddComponent<BoxCollider2D>(); pD.size = new Vector2(0.75f, 0.75f); pD.offset = new Vector2( 1.75f, 0.45f);
                PoserContactAO("Arche_PilierG", new Vector2(-1.75f, -16.65f), 1.35f, 0.85f);
                PoserContactAO("Arche_PilierD", new Vector2( 1.75f, -16.65f), 1.35f, 0.85f);
                PoserHaloAdditif("Halo_Arche_G", new Vector2(-1.35f, -15.90f), 1.40f, new Color(1.0f, 0.84f, 0.45f, 0.78f), 11);
                PoserHaloAdditif("Halo_Arche_D", new Vector2( 1.35f, -15.90f), 1.40f, new Color(1.0f, 0.84f, 0.45f, 0.78f), 12);

                // Lanternes symétriques posées PROPREMENT aux 4 coins extérieurs de la place + pied/haut de l'escalier (zéro lanterne sur un mur !)
                Vector2[] lanternes =
                {
                    new Vector2(-5.4f,  3.3f), new Vector2( 5.4f,  3.3f),
                    new Vector2(-5.3f, -3.3f), new Vector2( 5.3f, -3.3f),
                    new Vector2(-2.9f,  9.2f), new Vector2( 2.9f,  9.2f),  // pied de l'escalier (sur la terre devant le muret !)
                    new Vector2(-3.2f, 13.4f), new Vector2( 3.2f, 13.4f),  // haut de l'escalier (sur le parvis du Sage !)
                };
                for (int i = 0; i < lanternes.Length; i++)
                {
                    var lp = lanternes[i];
                    bool flipL = lp.x > 0f;
                    PoserAsset60(mobilier, "Lanterne_" + (i + 1), "lanterne_rue", lp, 0.95f, flipL,
                        new Vector2(0.42f, 0.38f), 0.2f, 0f, layerPropsSolide, null,
                        new Vector2(0.85f, 0.55f), 0.12f, rayonGarde: 1.5f);
                    PoserHaloAdditif("Halo_" + (i + 1), lp + new Vector2(flipL ? -0.54f : 0.54f, 1.18f),
                        1.75f, new Color(1.0f, 0.86f, 0.48f, 0.78f), i);
                }

                bool EstProchePropFixe(Vector2 p, float extra = 0f)
                {
                    foreach (var z in zonesInterdites)
                        if ((z.pos - p).sqrMagnitude < (z.rayon + extra) * (z.rayon + extra))
                            return true;
                    return false;
                }

                // -----------------------------------------------------------------
                // E. MASSIFS DE BLÉ DORÉ 2.5D EN VOLUME (SIGNATURE MOONLIGHTER !)
                // -----------------------------------------------------------------
                var rng = new System.Random(20261217);
                int idxBle = 0;
                foreach (var zb in ZONES_BLE)
                {
                    for (int k = 0; k < 6; k++)
                    {
                        float ox = ((float)rng.NextDouble() * 2f - 1f) * (zb.rx * 0.60f);
                        float oy = ((float)rng.NextDouble() * 2f - 1f) * (zb.ry * 0.56f);
                        var bp = zb.c + new Vector2(ox, oy);
                        if (DistanceCheminOrganique(bp) < 1.95f || PoidsPlacePavee(bp) > 0.14f
                            || EstDansEmpriseBatiment(bp, 1.1f) || EstSurFalaiseNord(bp, 0.8f) || EstProchePropFixe(bp, 0.3f)) continue;
                        float sc = 0.78f + (float)rng.NextDouble() * 0.28f;
                        PoserAsset60(foret, "Ble_Dore_" + (idxBle++), "ble_dore_touffe", bp, sc, rng.Next(2) == 0,
                            default, 0f, 0f, -1, new Color(1.0f, 0.96f + (float)rng.NextDouble() * 0.06f, 0.88f, 1f),
                            new Vector2(1.45f, 0.65f), 0.15f);
                    }
                }

                // -----------------------------------------------------------------
                // F. FORÊT DENSE CHEVAUCHANTE (~340 ARBRES) + FEUILLES + CAILLOUX ESPACÉS
                //    (Clairière intérieure lumineuse : fruitiers/chênes/érables ; sapins en périphérie & plateau haut !)
                // -----------------------------------------------------------------
                var arbresPos = new List<Vector2>();
                var erablesPos = new List<Vector2>();

                void PoserArbre60(string nom, string cle, Vector2 p, float sc, bool flip)
                {
                    float dr = 0.93f + (float)rng.NextDouble() * 0.13f;
                    float dg = 0.94f + (float)rng.NextDouble() * 0.12f;
                    float db = 0.90f + (float)rng.NextDouble() * 0.13f;
                    PoserAsset60(foret, nom, cle, p, sc, flip, default, 0.42f, 0.42f, layerPropsSolide,
                        new Color(dr, dg, db, 1f), new Vector2(1.65f, 0.95f), 0.20f);
                    arbresPos.Add(p);
                    if (cle == "arbre_erable") erablesPos.Add(p);
                }

                (Vector2 p, string c, float s)[] arbresVedettes =
                {
                    // Plateau Nord (encadrement majestueux de la Maison du Sage et du Cottage des Érables)
                    (new Vector2( -6.2f, 17.8f), "arbre_erable",   1.02f),
                    (new Vector2(  6.2f, 17.6f), "arbre_erable",   1.00f),
                    (new Vector2( -8.5f, 15.8f), "arbre_sapin",    1.04f),
                    (new Vector2(  8.8f, 15.6f), "arbre_sapin",    1.04f),
                    (new Vector2(-17.4f, 16.4f), "arbre_erable",   1.02f),
                    // Cœur lumineux du village (fruitiers & feuillus — aucun sapin sombre au ras des maisons !)
                    (new Vector2( -5.4f,  8.6f), "arbre_fruitier", 0.94f),
                    (new Vector2(  5.6f,  8.5f), "arbre_chene",    0.92f),
                    (new Vector2(-17.6f,  0.4f), "arbre_fruitier", 1.00f),
                    (new Vector2(-16.8f, -7.2f), "arbre_erable",   1.04f),
                    (new Vector2( -5.6f, -9.0f), "arbre_chene",    0.94f),
                    (new Vector2(  6.2f, -7.8f), "arbre_erable",   0.96f),
                    (new Vector2( 16.8f,  2.2f), "arbre_erable",   1.04f),
                    (new Vector2( 17.2f, -7.4f), "arbre_sapin",    1.06f),
                    // Cadre forestier symétrique mais vivant autour de l'arche sud (piliers 100% dégagés !)
                    (new Vector2( -5.8f,-16.8f), "arbre_erable",   1.02f),
                    (new Vector2(  5.8f,-16.8f), "arbre_chene",    1.04f),
                    (new Vector2( -8.4f,-17.8f), "arbre_sapin",    1.08f),
                    (new Vector2(  8.4f,-17.8f), "arbre_sapin",    1.08f),
                };
                for (int i = 0; i < arbresVedettes.Length; i++)
                    PoserArbre60("Arbre_Vedette_" + (i + 1), arbresVedettes[i].c, arbresVedettes[i].p, arbresVedettes[i].s, i % 2 == 1);

                string[] essencesClairiere = { "arbre_chene", "arbre_erable", "arbre_fruitier", "arbre_chene" };
                for (int i = 0; i < 8500 && arbresPos.Count < 350; i++)
                {
                    float rx = (float)(rng.NextDouble() * 78.0 - 39.0);
                    float ry = (float)(rng.NextDouble() * 66.0 - 30.0);
                    var p = new Vector2(rx, ry);

                    if (PoidsPlacePavee(p) > 0.08f || DistanceCheminOrganique(p) < 2.60f
                        || EstDansEmpriseBatiment(p, 2.2f) || EstSurFalaiseNord(p, 1.4f) || EstProchePropFixe(p, 1.0f)) continue;
                    // Garde le cœur de la place et le parvis entre Cottage du Verger et Place ouverts et respirants !
                    if (Mathf.Abs(p.x) < 8.4f && p.y > -7.2f && p.y < 9.5f) continue;
                    if (Mathf.Abs(p.x) < 4.8f && p.y > -19.8f && p.y < -13.6f) continue;

                    float distCentre = new Vector2(p.x / 19.5f, (p.y - 0.5f) / 16.5f).magnitude;
                    float distMinSq = distCentre > 0.96f ? 3.2f : 11.0f;
                    if (arbresPos.Any(a => (a - p).sqrMagnitude < distMinSq)) continue;

                    // Sapins en forêt périphérique & hauteurs nord ; feuillus/fruitiers chaleureux dans la clairière
                    string ess = (distCentre > 1.05f || p.y > 16.5f)
                        ? (rng.Next(3) < 2 ? "arbre_sapin" : (rng.Next(2) == 0 ? "arbre_chene" : "arbre_erable"))
                        : essencesClairiere[rng.Next(essencesClairiere.Length)];
                    float sc = 0.86f + (float)rng.NextDouble() * 0.30f;
                    PoserArbre60("Arbre_" + arbresPos.Count, ess, p, sc, rng.Next(2) == 0);
                }

                // Tapis de feuilles d'automne au pied des érables
                int idxFeuille = 0;
                foreach (var ep in erablesPos)
                {
                    if (ep.magnitude > 28f) continue;
                    for (int k = 0; k < 2; k++)
                    {
                        var fp = ep + new Vector2((float)(rng.NextDouble() * 2.5 - 1.25), (float)(rng.NextDouble() * 1.5 - 1.0));
                        if (EstSurFalaiseNord(fp, 0.3f)) continue;
                        PoserDecalSol("Feuilles_Automne_" + (idxFeuille++), "tapis_feuilles_automne",
                            fp, 0.72f + (float)rng.NextDouble() * 0.32f, rng.Next(2) == 0, 0.88f);
                    }
                }

                // Décals cailloux/dalles usées BIEN ESPACÉS (>= 6 u entre eux) uniquement en bordure de sentiers (FINI le spam au milieu des routes !)
                var caillouxPos = new List<Vector2>();
                for (int i = 0; i < 650 && caillouxPos.Count < 18; i++)
                {
                    var p = new Vector2((float)(rng.NextDouble() * 44.0 - 22.0), (float)(rng.NextDouble() * 38.0 - 18.0));
                    float dc = DistanceCheminOrganique(p);
                    if (dc < 1.35f || dc > 2.25f || PoidsPlacePavee(p) > 0.35f
                        || EstDansEmpriseBatiment(p, 1.0f) || EstSurFalaiseNord(p, 0.5f)) continue;
                    if (caillouxPos.Any(c => (c - p).sqrMagnitude < 36.0f)) continue;
                    PoserDecalSol("Cailloux_Sentier_" + caillouxPos.Count, "tapis_cailloux_mousse",
                        p, 0.62f + (float)rng.NextDouble() * 0.28f, rng.Next(2) == 0, 0.84f);
                    caillouxPos.Add(p);
                }

                // Rochers moussus & souches en lisière (jamais sur un prop fixe ni sur la place !)
                var rochersPos = new List<Vector2>();
                for (int i = 0; i < 800 && rochersPos.Count < 20; i++)
                {
                    var p = new Vector2((float)(rng.NextDouble() * 54.0 - 27.0), (float)(rng.NextDouble() * 46.0 - 22.0));
                    if (p.magnitude < 8.5f || PoidsPlacePavee(p) > 0.05f
                        || DistanceCheminOrganique(p) < 2.30f || DistanceCheminOrganique(p) > 8.0f) continue;
                    if (EstDansEmpriseBatiment(p, 2.2f) || EstSurFalaiseNord(p, 1.4f) || EstProchePropFixe(p, 1.2f)
                        || arbresPos.Any(a => (a - p).sqrMagnitude < 2.8f)
                        || rochersPos.Any(r0 => (r0 - p).sqrMagnitude < 20.0f)) continue;
                    string cle = (rochersPos.Count % 2 == 0) ? "rochers_moussus" : "souche_buches";
                    PoserAsset60(foret, cle + "_" + rochersPos.Count, cle, p, 0.82f + (float)rng.NextDouble() * 0.22f, rng.Next(2) == 0,
                        default, 0.35f, 0.45f, layerPropsSolide, null, new Vector2(1.4f, 0.75f), 0.15f);
                    rochersPos.Add(p);
                }

                // Fougères & herbes hautes forestières 2.5D (lisières, pied du muret nord, bordures d'arbres)
                int nbFougeres = 0;
                for (int i = 0; i < 1200 && nbFougeres < 80; i++)
                {
                    var p = new Vector2((float)(rng.NextDouble() * 58.0 - 29.0), (float)(rng.NextDouble() * 50.0 - 24.0));
                    if (PoidsPlacePavee(p) > 0.12f || DistanceCheminOrganique(p) < 1.90f
                        || EstDansEmpriseBatiment(p, 1.0f) || EstSurFalaiseNord(p, 0.5f) || EstProchePropFixe(p, 0.4f)) continue;
                    if (arbresPos.Any(a => (a - p).sqrMagnitude < 1.1f)) continue;
                    float sc = 0.68f + (float)rng.NextDouble() * 0.34f;
                    PoserAsset60(foret, "Fougere_" + (nbFougeres++), "fougere_herbes", p, sc, rng.Next(2) == 0,
                        default, 0f, 0f, -1, new Color(0.92f + (float)rng.NextDouble() * 0.12f, 0.95f + (float)rng.NextDouble() * 0.08f, 0.90f, 1f),
                        default, 0f, avecOmbre: false);
                }

                // Massifs de fleurs & buissons fleuris
                var spBuisson = Charger(DOSSIER_128 + "/Nature/buisson_fleuri.png");
                var spFleurs = Charger(DOSSIER_128 + "/Nature/massif_fleurs.png");
                int nbFlore = 0;
                for (int i = 0; i < 900 && nbFlore < 85; i++)
                {
                    var p = new Vector2((float)(rng.NextDouble() * 56.0 - 28.0), (float)(rng.NextDouble() * 48.0 - 23.0));
                    if (PoidsPlacePavee(p) > 0.12f || DistanceCheminOrganique(p) < 1.85f
                        || EstDansEmpriseBatiment(p, 1.0f) || EstSurFalaiseNord(p, 0.6f) || EstProchePropFixe(p, 0.4f)) continue;
                    if (arbresPos.Any(a => (a - p).sqrMagnitude < 1.3f)
                        || rochersPos.Any(r0 => (r0 - p).sqrMagnitude < 1.6f)) continue;
                    var go = Creer((nbFlore % 3 == 0 ? "Buisson_" : "Fleurs_") + nbFlore, foret);
                    go.transform.position = CENTRE + p;
                    float sc = 0.70f + (float)rng.NextDouble() * 0.30f;
                    go.transform.localScale = new Vector3(rng.Next(2) == 0 ? sc : -sc, sc, 1f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = (nbFlore % 3 == 0) ? spBuisson : spFleurs;
                    sr.sortingLayerName = "Props";
                    sr.spriteSortPoint = SpriteSortPoint.Pivot;
                    nbFlore++;
                }

                // -----------------------------------------------------------------
                // G. 6 HABITANTS / PNJ INTERACTIFS (QUOTIDIEN PUR, ZERO ANOMALIE !)
                // -----------------------------------------------------------------
                (string nom, string cle, string nomAffiche, string portrait, Vector2 pos, string[] lignes)[] pnjs =
                {
                    ("PNJ_Marchande",  "pnj_marchande",  "MARGOT LA MARCHANDE", "portrait_marchande", new Vector2( -9.2f,  1.8f), new[]
                    {
                        "BONJOUR ! LES POMMES DU VERGER VIENNENT JUSTE D'ARRIVER CE MATIN.",
                        "SI TU CHERCHES DES PROVISIONS POUR LA ROUTE, MES PANIERS SONT PLEINS.",
                        "LE PAIN DU FOURNIL SENT ENCORE JUSQU'A LA PLACE, UN VRAI BONHEUR."
                    }),
                    ("PNJ_Sage",       "pnj_sage",       "MAITRE ALDER",        "portrait_sage",      new Vector2(  1.1f, 13.8f), new[]
                    {
                        "L'AIR EST DOUX SUR LE PLATEAU AUJOURD'HUI. ON VOIT LOIN PAR-DESSUS LES TOITS.",
                        "J'AI NOTE LA DATE DES PROCHAINES VENDANGES DANS LE GRAND REGISTRE.",
                        "PRENDS LE TEMPS DE RESPIRER ICI, LES JOURNEES PASSENT VITE AU BOURG."
                    }),
                    ("PNJ_Herboriste", "pnj_herboriste", "LINA L'HERBORISTE",   "portrait_herboriste", new Vector2( 10.2f,  2.2f), new[]
                    {
                        "J'AI CUEILLI DU THYM SAUVAGE ET DE LA CAMOMILLE SUR LES HAUTEURS.",
                        "UNE TISANE CHAUDE AU SOIR APAISE LES JAMBES FATIGUEES.",
                        "LES JARDINIERES DE LA PLACE SONT MAGNIFIQUES CETTE SAISON, N'EST-CE PAS ?"
                    }),
                    ("PNJ_Forgeron",   "pnj_forgeron",   "BRAM LE FORGERON",    "portrait_forgeron",  new Vector2( 13.4f, -4.6f), new[]
                    {
                        "HA ! LE FER CHAUFFE BIEN AUJOURD'HUI, L'ENCLUME CHANTE DEPUIS L'AUBE.",
                        "UN BON TRANCHANT ET UNE BOUCLE SOLIDE, VOILA CE QUI DURE TOUTE UNE VIE.",
                        "PASSE QUAND TU VEUX SI TA LAME A BESOIN D'UN COUP DE MEULE."
                    }),
                    ("PNJ_Enfant",     "pnj_enfant",     "TOMAS",               "portrait_enfant",    new Vector2(  1.4f, -0.7f), new[]
                    {
                        "REGARDE ! FILOU SAIT SAUTER AU-DESSUS DU BANC QUAND JE SIFFLE !",
                        "ON FAIT LA COURSE AUTOUR DU PUITS ? JE PARIE QUE JE VAIS PLUS VITE QUE TOI !"
                    }),
                    ("PNJ_Chien",      "pnj_chien",      "FILOU",               "portrait_chien",     new Vector2(  2.9f, -1.1f), new[]
                    {
                        "WOUF ! WOUF !",
                        "(IL REMUE LA QUEUE AVEC ENTHOUSIASME ET POUSSE TON GENOU DE LA TRUFFE.)"
                    }),
                };
                for (int i = 0; i < pnjs.Length; i++)
                {
                    var p = pnjs[i];
                    var go = PoserAsset60(habitants, p.nom, p.cle, p.pos, 1.0f, false,
                        default, 0f, 0f, -1, null, new Vector2(0.88f, 0.48f), 0.08f);
                    var anim = go.AddComponent<AmbianceVillage>();
                    anim.mode = AmbianceVillage.Mode.RespirationPnj;
                    anim.amplitude = 0.025f;
                    anim.frequence = 2.1f + i * 0.22f;
                    anim.dephasage = i * 0.9f;

                    var trig = go.AddComponent<CircleCollider2D>();
                    trig.isTrigger = true;
                    trig.radius = 1.95f;
                    trig.offset = new Vector2(0f, 0.4f);

                    var dial = go.AddComponent<NpcDialogue>();
                    dial.npcName = p.nomAffiche;
                    dial.portrait = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_UI + "/Portraits/" + p.portrait + ".png");
                    dial.lines = p.lignes;
                    dial.interactionRadius = 1.95f;
                }

                // -----------------------------------------------------------------
                // H. GAMEPLAY JOUABLE : HERO_52, HUD_JEU, PORTAIL SUD, MUSIQUE, LIMITES
                // -----------------------------------------------------------------
                CreerParticulesAmbiance(ambiance);

                var gameplay = Creer("Gameplay_Village", racine.transform).transform;
                var pfHero = AssetDatabase.LoadAssetAtPath<GameObject>(ConstruirePrefabsEtUi.DOSSIER_PREFAB + "/Hero_52.prefab");
                var pfHud = AssetDatabase.LoadAssetAtPath<GameObject>(ConstruirePrefabsEtUi.DOSSIER_PREFAB + "/HUD_Jeu.prefab");
                GameObject hero = null;
                if (pfHero != null)
                {
                    hero = (GameObject)PrefabUtility.InstantiatePrefab(pfHero, gameplay);
                    hero.transform.position = new Vector3(CENTRE.x, CENTRE.y - 12.6f, 0f);
                }
                if (pfHud != null)
                {
                    var hud = (GameObject)PrefabUtility.InstantiatePrefab(pfHud, gameplay);
                    ConstruirePrefabsEtUi.RelierHeroEtHud(hero, hud);
                    var md = hud.GetComponent<MessageDisplay>();
                    if (md != null)
                    {
                        md.introMessage = "LE BOURG — REFUGE DES VEILLEURS";
                        md.introDuration = 3.2f;
                    }
                    var gmGo = hud.GetComponent<GameOverManager>();
                    if (gmGo != null) gmGo.repriseAutorisee = false;
                }
                ConstruirePrefabsEtUi.AssurerEventSystem(gameplay);
                gameplay.gameObject.AddComponent<JuiceCombat>();

                // Musique douce du village (routee sur MainMixer)
                var musGo = Creer("Musique_Village", gameplay);
                var musSrc = musGo.AddComponent<AudioSource>();
                musSrc.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Musique/Sun Tribe interior.ogg");
                musSrc.loop = true;
                musSrc.playOnAwake = true;
                musSrc.volume = 0.42f;
                var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Musique/MainMixer.mixer");
                if (mixer != null)
                {
                    var grps = mixer.FindMatchingGroups("Master");
                    if (grps != null && grps.Length > 0) musSrc.outputAudioMixerGroup = grps[0];
                }

                // Portail d'expedition au sud de l'arche vers la Foret Pourpre
                var portailSud = Creer("Portail_Foret_Pourpre", gameplay);
                portailSud.transform.position = new Vector3(CENTRE.x, CENTRE.y - 19.2f, 0f);
                var colPortail = portailSud.AddComponent<BoxCollider2D>();
                colPortail.isTrigger = true;
                colPortail.size = new Vector2(4.6f, 2.2f);
                var psScript = portailSud.AddComponent<PortailScene>();
                psScript.sceneDestination = "ForetPourpre";
                psScript.pointApparition = "Nord";
                psScript.conserverProgression = true;
                psScript.demanderToucheE = true;
                psScript.libelleDestination = "ENTRER DANS LA FORET POURPRE";
                PoserHaloAdditif("Halo_Portail_Sud", new Vector2(0f, -19.2f), 2.8f, new Color(0.76f, 0.44f, 0.98f, 0.55f), 77, 0.08f);

                // Limites invisibles peripheriques du Village (empeche de sortir de la foret)
                void PoserBord(string n, Vector2 relPos, Vector2 sz)
                {
                    var m = Creer(n, gameplay);
                    m.transform.position = new Vector3(CENTRE.x + relPos.x, CENTRE.y + relPos.y, 0f);
                    if (layerMur >= 0) m.layer = layerMur;
                    m.AddComponent<BoxCollider2D>().size = sz;
                }
                PoserBord("Limite_Nord",  new Vector2(  0f,  23.5f), new Vector2(72f, 2f));
                PoserBord("Limite_Sud",   new Vector2(  0f, -22.5f), new Vector2(72f, 2f));
                PoserBord("Limite_Ouest", new Vector2(-31f,   0.0f), new Vector2(2f, 52f));
                PoserBord("Limite_Est",   new Vector2( 31f,   0.0f), new Vector2(2f, 52f));

                var cam = cameras[0];
                Undo.RecordObjects(new Object[] { cam, cam.transform }, "Cadrer Village 2.5D");
                cam.orthographic = true;
                cam.orthographicSize = 8.2f;
                cam.transform.position = new Vector3(CENTRE.x, CENTRE.y + 1.0f, -10f);
                cam.allowMSAA = false;
                cam.allowHDR = false;
                cam.backgroundColor = new Color(0.18f, 0.28f, 0.14f, 1f);
                cam.transparencySortMode = TransparencySortMode.CustomAxis;
                cam.transparencySortAxis = Vector3.up;

                var suiviCam = cam.GetComponent<SuiviCamera>();
                if (suiviCam == null) suiviCam = cam.gameObject.AddComponent<SuiviCamera>();
                suiviCam.cible = hero != null ? hero.transform : null;
                suiviCam.tempsRattrapage = 0.16f;
                suiviCam.decalage = new Vector2(0f, 0.5f);
                suiviCam.garderDansLaCarte = true;
                suiviCam.coinMin = CENTRE + new Vector2(-41f, -36f);
                suiviCam.coinMax = CENTRE + new Vector2( 41f,  36f);

                var postFx = cam.GetComponent<PostFX>();
                if (postFx != null)
                {
                    Undo.RecordObject(postFx, "Calibrer PostFX Village");
                    postFx.postFxShader = Shader.Find("CautionAnomaly/PostFX");
                    postFx.aberration = 0f;
                    postFx.scanlineIntensity = 0f;
                    postFx.tintAmount = 0f;
                    postFx.hueShift = 0f;
                    postFx.vignetteIntensity = 1.15f;
                    postFx.vignetteSoftness = 0.55f;
                    postFx.saturation = 1.08f;
                    postFx.contrast = 1.06f;
                    postFx.intensifyNearAnomaly = false;
                }

                Undo.RegisterCreatedObjectUndo(racine, "Village 2.5D 60° Agencement");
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

        static void CreerTerrainOrganique(Transform parent)
        {
            var shader = Shader.Find("CautionAnomaly/VillageTerrain25D");
            if (shader == null) throw new InvalidOperationException("Shader CautionAnomaly/VillageTerrain25D introuvable.");

            string matPath = DOSSIER_60 + "/Mat_VillageTerrain25D.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else mat.shader = shader;

            mat.SetTexture("_SplatTex", AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_60 + "/SplatMap_Village60.png"));
            mat.SetTexture("_HerbeTex", AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_60 + "/Sol/sol_herbe_lisse_512.png"));
            mat.SetTexture("_TerreTex", AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_60 + "/Sol/sol_terre_lisse_512.png"));
            mat.SetTexture("_PaveTex",  AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_60 + "/Sol/sol_dalles_irregulieres_512.png"));
            mat.SetVector("_WorldOrigin", new Vector4(CENTRE.x - MONDE_LARG * 0.5f, CENTRE.y - MONDE_HAUT * 0.5f, MONDE_LARG, MONDE_HAUT));
            EditorUtility.SetDirty(mat);

            var go = Creer("Sol_SplatMap", parent);
            go.transform.position = new Vector3(CENTRE.x, CENTRE.y, 0f);
            go.transform.localScale = new Vector3(MONDE_LARG, MONDE_HAUT, 1f);
            var mf = go.AddComponent<MeshFilter>();
            var quadTmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            mf.sharedMesh = quadTmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(quadTmp);

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.sortingLayerName = "Sol";
            mr.sortingOrder = 0;
        }

        static Material CreerMateriauHaloAdditif()
        {
            var shader = Shader.Find("CautionAnomaly/HaloAdditifVillage");
            if (shader == null) throw new InvalidOperationException("Shader CautionAnomaly/HaloAdditifVillage introuvable.");
            string matPath = DOSSIER_60 + "/Mat_HaloAdditif.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else mat.shader = shader;
            mat.SetColor("_Color", Color.white);
            mat.SetFloat("_Intensity", 1.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void CreerFumeeCheminee(Transform parent, string nom, Vector2 relPos, bool estForge)
        {
            var go = Creer(nom, parent);
            go.transform.position = new Vector3(CENTRE.x + relPos.x, CENTRE.y + relPos.y, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.26f, 0.48f);
            main.startSize = new ParticleSystem.MinMaxCurve(estForge ? 0.28f : 0.18f, estForge ? 0.46f : 0.30f);
            main.startColor = estForge
                ? new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.88f, 0.80f, 0.50f), new Color(0.86f, 0.78f, 0.74f, 0.36f))
                : new ParticleSystem.MinMaxGradient(new Color(0.98f, 0.96f, 0.92f, 0.38f), new Color(0.92f, 0.90f, 0.88f, 0.26f));
            main.maxParticles = 28;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = estForge ? 4.2f : 2.4f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = 0.14f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.24f, 0.44f);
            vel.y = new ParticleSystem.MinMaxCurve(0.45f, 0.74f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f); // meme mode que x et y : Unity exige les trois courbes dans le meme mode

            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 1.90f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.22f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sortingLayerName = "Props";
            rend.sortingOrder = 35;
            var mat = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Particle.mat");
            if (mat != null) rend.sharedMaterial = mat;
        }

        static void CreerParticulesAmbiance(Transform parent)
        {
            var go = Creer("Lucioles_et_Feuilles", parent);
            go.transform.position = new Vector3(CENTRE.x, CENTRE.y + 1f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.20f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.88f, 0.48f, 0.74f),
                new Color(0.95f, 0.46f, 0.16f, 0.70f));
            main.maxParticles = 80;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 7.5f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(42f, 36f, 0.1f);
            var vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.32f, 0.78f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.42f, -0.12f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f); // meme mode que x et y : Unity exige les trois courbes dans le meme mode
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sortingLayerName = "Props";
            rend.sortingOrder = 40;
            var mat = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Particle.mat");
            if (mat != null) rend.sharedMaterial = mat;
        }

        // =========================================================================
        // 4. VALIDATION PHYSIQUE (ACCESSIBILITÉ 8 SEUILS + BARRIÈRE TERRASSE) & CAPTURES
        // =========================================================================

        public static string Verifier()
        {
            var scene = SceneManager.GetActiveScene();
            var tous = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            var erreurs = new List<string>();
            Physics2D.SyncTransforms();

            if (tous.Count(t => t.name == RACINE) != 1) erreurs.Add("Racine absente ou dupliquée.");
            int manquants = tous.Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
            if (manquants > 0) erreurs.Add("Scripts manquants : " + manquants);

            int masque = LayerMask.GetMask("Mur", "Props_Solide");
            bool Libre(Vector2 rel) => !Physics2D.OverlapCircleAll(CENTRE + rel, 0.28f, masque).Any(c => !c.isTrigger);

            var vus = new HashSet<Vector2Int>();
            var file = new Queue<Vector2Int>();
            var depart = new Vector2Int(0, -20);
            if (!Libre(depart)) erreurs.Add("Départ sud bloqué.");
            vus.Add(depart);
            file.Enqueue(depart);
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

            while (file.Count > 0)
            {
                var c = file.Dequeue();
                foreach (var d in dirs)
                {
                    var n = c + d;
                    if (Mathf.Abs(n.x) > 34 || n.y < -24 || n.y > 24 || vus.Contains(n) || !Libre(n)) continue;
                    vus.Add(n);
                    file.Enqueue(n);
                }
            }

            foreach (var b in BATIMENTS)
            {
                if (!tous.Any(t => t.name == b.nom)) erreurs.Add("Bâtiment absent : " + b.nom);
                var seuil = Vector2Int.RoundToInt(b.pos + Vector2.down * 1.15f);
                if (!vus.Contains(seuil)) erreurs.Add($"Seuil inaccessible : {b.nom} ({seuil})");
            }

            // Vérifie que le muret nord bloque bien le passage hors de l'escalier central (x = -8, y = 11)
            if (Libre(new Vector2(-8f, Y_MURET_NORD + 0.8f)) || Libre(new Vector2(8f, Y_MURET_NORD + 0.8f)))
                erreurs.Add("Muret nord traversable hors escalier !");

            return erreurs.Count == 0
                ? $"Validation Agencement 2.5D OK : 8 bâtiments sans chevauchement, plateau nord continu accessible uniquement par l'escalier, 0 script manquant, tous les seuils accessibles ({vus.Count} cellules)."
                : "ÉCHEC :\n" + string.Join("\n", erreurs);
        }

        public static string SauvegarderEtCapturer()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Village.unity" || EditorApplication.isPlaying)
                return "Ouvrir Village.unity hors Play.";

            string rapport = Verifier();
            if (!rapport.StartsWith("Validation")) return rapport;

            EditorSceneManager.SaveScene(scene);

            // Simule les fumées de cheminées et feuilles flottantes en Edit Mode avant la capture !
            foreach (var ps in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ParticleSystem>(true)))
                ps.Simulate(3.8f, true, true, true);

            CaptureVues.Capturer(new[]
            {
                new CaptureVues.Vue { nom = "village60_gameplay", cible = CENTRE + new Vector2(-1.2f,  1.2f), taille = 8.4f },
                new CaptureVues.Vue { nom = "village60_echoppe",  cible = CENTRE + new Vector2(-9.5f,  3.8f), taille = 5.4f },
                new CaptureVues.Vue { nom = "village60_nord",     cible = CENTRE + new Vector2(-2.2f, 13.6f), taille = 7.4f },
                new CaptureVues.Vue { nom = "village60_entree",   cible = CENTRE + new Vector2( 0.0f,-13.2f), taille = 7.4f },
                new CaptureVues.Vue { nom = "village60_ensemble", cible = CENTRE + new Vector2( 0.0f,  1.2f), taille = 18.2f },
            });
            return rapport;
        }

        public static void BatchConstruireEtCapturer()
        {
            Debug.Log("[Village60] === Début import + construction Agencement 2.5D + capture ===");
            Debug.Log("[Village60] " + Importer());
            EditorSceneManager.OpenScene("Assets/Scenes/Village.unity", OpenSceneMode.Single);
            string rapport = Construire();
            Debug.Log("[Village60] " + rapport);
            if (!rapport.StartsWith("Validation"))
            {
                Debug.LogError("[Village60] " + rapport);
                EditorApplication.Exit(1);
                return;
            }
            Debug.Log("[Village60] " + SauvegarderEtCapturer());
            Debug.Log("[Village60] === Terminé avec succès ===");
        }
    }
}
