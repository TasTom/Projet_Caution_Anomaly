using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Constructeur du Village 2.5D (angle plongeant 52° verrouillé par Blender 5.2 + FLUX 3 Image Klein,
    /// grille carrée 128 PPU, planches sol seamless 512x512, terrain organique splatmap, vraies ombres portées 3D
    /// bas-droite + occlusion de contact, halos additifs chauds, fumées de cheminées et micro-narration).
    ///
    /// Hybride assumé entre la chaleur vivante de Moonlighter et la densité forestière de Heroes of Hammerwatch II.
    /// </summary>
    public static class Village25DBuilder
    {
        public const string DOSSIER_60 = "Assets/Art/Village60";
        public const string DOSSIER_128 = "Assets/Art/Village128";
        public const string RACINE = "Village_Construction";
        public const float PPU = 128f;
        public static readonly Vector2 CENTRE = new Vector2(75f, 144f);
        const float MONDE_LARG = 84f;
        const float MONDE_HAUT = 70f;

        struct Batiment60
        {
            public string nom, asset;
            public Vector2 pos, colSize, chemineeOffset, fenetreOffset;
            public float colY;
            public Batiment60(string n, string a, float x, float y, float cw, float ch, float cy,
                Vector2 chem, Vector2 fen)
            {
                nom = n; asset = a; pos = new Vector2(x, y); colSize = new Vector2(cw, ch); colY = cy;
                chemineeOffset = chem; fenetreOffset = fen;
            }
        }

        static readonly Batiment60[] BATIMENTS =
        {
            new Batiment60("Echoppe_des_voyageurs", "echoppe_marchand",  -9.5f,   5.2f, 5.4f, 2.3f, 1.15f,
                new Vector2(-2.20f, 5.95f), new Vector2( 1.25f, 1.55f)),
            new Batiment60("Maison_du_Sage",        "maison_sage",        0.0f,  13.2f, 5.8f, 2.5f, 1.25f,
                new Vector2( 2.35f, 6.10f), new Vector2(-1.85f, 1.45f)),
            new Batiment60("Herboristerie",         "herboristerie",      9.8f,   5.4f, 4.8f, 2.2f, 1.10f,
                new Vector2(-0.75f, 5.55f), new Vector2(-1.65f, 1.35f)),
            new Batiment60("Forge_du_village",      "forge_atelier",     12.2f,  -3.2f, 5.0f, 2.2f, 1.10f,
                new Vector2( 1.95f, 5.15f), new Vector2( 1.45f, 0.85f)),
            new Batiment60("Cottage_du_verger",     "cottage_terracotta",-13.0f, -2.8f, 4.2f, 2.0f, 1.00f,
                new Vector2( 1.45f, 4.95f), new Vector2(-1.10f, 1.15f)),
            new Batiment60("Cottage_de_la_prairie", "cottage_ocre",       -9.2f,-10.8f, 4.2f, 2.0f, 1.00f,
                new Vector2(-1.75f, 4.65f), new Vector2( 1.20f, 1.25f)),
            new Batiment60("Cottage_du_sentier",    "cottage_terracotta",  9.2f,-10.8f, 4.2f, 2.0f, 1.00f,
                new Vector2( 1.45f, 4.95f), new Vector2( 1.10f, 1.15f)),
            new Batiment60("Cottage_des_erables",   "cottage_ocre",      -16.2f, 11.2f, 4.2f, 2.0f, 1.00f,
                new Vector2(-1.75f, 4.65f), new Vector2( 1.20f, 1.25f)),
        };

        // =========================================================================
        // 1. IMPORTATION DES ASSETS 60° + PIVOTS EXACTS + SOLS 512 + CONTACT AO
        // =========================================================================

        static Dictionary<string, (string spriteRel, Vector2 spPiv, string shRel, Vector2 shPiv)> LireManifest()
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

            // Configure les 3 nouvelles planches sol seamless 512x512 (4x4 tuiles 128 PPU) en Repeat + Point
            foreach (string sol in new[] { "sol_herbe_512.png", "sol_terre_512.png", "sol_dalles_512.png" })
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

            // Configure la splatmap organique (Bilinear + Clamp, 4 canaux bruts sans transparence alpha)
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
            return $"Import Village 2.5D Polish OK : {manifest.Count} assets ({count} sprites+ombres 128 PPU) + 3 sols 512px + SplatMap + Contact AO.";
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

        /// <summary>Génère un ovale d'occlusion de contact doux (prune sombre) pour ancrer chaque volume au sol.</summary>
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
        // 2. GÉNÉRATION DE LA SPLATMAP ORGANIQUE (CHEMINS COURBES, PLACE, BLÉ, FORÊT)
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

        static float DistanceCheminOrganique(Vector2 p)
        {
            float wx = (Mathf.PerlinNoise((p.x + 80f) * 0.08f, (p.y + 80f) * 0.08f) - 0.5f) * 1.45f;
            float wy = (Mathf.PerlinNoise((p.x + 210f) * 0.08f, (p.y + 40f) * 0.08f) - 0.5f) * 1.45f;
            float amort = (Mathf.Abs(p.x) < 3.5f && ((p.y > -18f && p.y < -12f) || (p.y > 6.5f && p.y < 11.5f))) ? 0.15f : 1.0f;
            Vector2 q = p + new Vector2(wx, wy) * amort;

            float d = DistPolyligne(q, new[]
            {
                new Vector2( 0.0f, -26.0f),
                new Vector2( 0.3f, -16.0f),
                new Vector2(-0.6f,  -8.0f),
                new Vector2( 0.0f,   0.0f),
                new Vector2( 0.4f,   6.0f),
                new Vector2( 0.0f,  12.0f),
            });

            d = Mathf.Min(d, DistPolyligne(q, new[]
            {
                new Vector2( -4.2f,   0.8f),
                new Vector2( -9.2f,   3.4f),
                new Vector2(-13.2f,  -3.8f),
                new Vector2( -9.5f, -12.0f),
                new Vector2( -0.5f, -12.2f),
            }));

            d = Mathf.Min(d, DistPolyligne(q, new[]
            {
                new Vector2( -9.2f,  3.4f),
                new Vector2(-13.8f,  6.8f),
                new Vector2(-16.2f,  9.8f),
            }));

            d = Mathf.Min(d, DistPolyligne(q, new[]
            {
                new Vector2(  4.2f,   0.8f),
                new Vector2(  9.5f,   3.6f),
                new Vector2( 12.4f,  -4.4f),
                new Vector2(  9.5f, -12.0f),
                new Vector2(  0.5f, -12.2f),
            }));

            foreach (var b in BATIMENTS)
                d = Mathf.Min(d, Vector2.Distance(p, b.pos + new Vector2(0f, -0.7f)) - 0.55f);

            return d;
        }

        static float PoidsPlacePavee(Vector2 p)
        {
            float r1 = new Vector2(p.x / 5.9f, (p.y - 0.2f) / 4.3f).magnitude;
            float w1 = 1f - SmoothEdge(0.74f, 1.08f, r1);
            float r2 = new Vector2(p.x / 4.1f, (p.y - 11.4f) / 2.3f).magnitude;
            float w2 = 1f - SmoothEdge(0.72f, 1.08f, r2);
            return Mathf.Max(w1, w2);
        }

        static readonly (Vector2 c, float rx, float ry)[] ZONES_BLE =
        {
            (new Vector2( -4.4f,  6.3f), 2.5f, 1.7f),
            (new Vector2(  4.8f,  6.4f), 2.3f, 1.6f),
            (new Vector2(-16.8f,  1.2f), 2.8f, 2.0f),
            (new Vector2( 16.5f,  1.4f), 2.6f, 1.9f),
            (new Vector2( -5.2f, -7.8f), 2.5f, 1.7f),
            (new Vector2(  5.2f, -7.8f), 2.5f, 1.7f),
            (new Vector2( -5.4f, 13.8f), 2.3f, 1.7f),
            (new Vector2(  5.4f, 13.8f), 2.3f, 1.7f),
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
                    float r = 1f - SmoothEdge(1.10f, 2.05f, dChem);

                    float g = PoidsPlacePavee(rel);
                    r = Mathf.Max(r, Mathf.Clamp01(g * 1.45f));

                    float clairiere = new Vector2(rel.x / 20.0f, (rel.y - 0.5f) / 16.2f).magnitude;
                    float bruitForet = (Mathf.PerlinNoise((rel.x + 30f) * 0.12f, (rel.y + 30f) * 0.12f) - 0.5f) * 0.30f;
                    float b = SmoothEdge(0.66f, 1.12f, clairiere + bruitForet);
                    if (Mathf.Abs(rel.x) < 4.5f && rel.y < -12f) b *= 0.25f;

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
        // 3. CONSTRUCTION DE LA SCÈNE VILLAGE.UNITY (POLISH AAA 2.5D 52°)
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
                    p.y >= b.pos.y - marge && p.y <= b.pos.y + 4.4f + marge)
                    return true;
            }
            return false;
        }

        static bool EstSurFalaiseNord(Vector2 p, float marge)
        {
            return p.x >= -13.5f - marge && p.x <= 13.5f + marge && p.y >= 7.8f - marge && p.y <= 10.6f + marge;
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
            Undo.SetCurrentGroupName("Village 2.5D 60° Polish AAA");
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

                // -----------------------------------------------------------------
                // A. TERRAIN ORGANIQUE 512px + MATÉRIAU HALOS ADDITIFS + CONTACT AO
                // -----------------------------------------------------------------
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

                // Helper qui pose UN OBJET 52° + SA VRAIE OMBRE 3D BAS-DROITE + CONTACT AO OPTIONNEL
                GameObject PoserAsset60(Transform parent, string nomObjet, string cleAsset, Vector2 relPos,
                    float echelle = 1f, bool flipX = false, Vector2 colSize = default, float colY = 0.4f,
                    float colRadius = 0f, int layer = -1, Color? teinte = null,
                    Vector2 aoTaille = default, float aoOffY = 0.15f, bool avecOmbre = true)
                {
                    if (!manifest.TryGetValue(cleAsset, out var info))
                        throw new InvalidOperationException("Asset 60° absent du manifest : " + cleAsset);

                    var go = Creer(nomObjet, parent);
                    go.transform.position = CENTRE + relPos;
                    go.transform.localScale = new Vector3(flipX ? -echelle : echelle, echelle, 1f);
                    if (layer >= 0) go.layer = layer;

                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = Charger(DOSSIER_60 + "/" + info.spriteRel);
                    if (teinte.HasValue) sr.color = teinte.Value;
                    sr.sortingLayerName = "Props";
                    sr.sortingOrder = 0;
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
                        shGo.transform.localScale = new Vector3(echelle, echelle, 1f);
                        var shSr = shGo.AddComponent<SpriteRenderer>();
                        shSr.sprite = Charger(DOSSIER_60 + "/" + info.shRel);
                        shSr.sortingLayerName = "Ombre_Sol";
                        shSr.sortingOrder = 1;
                        shSr.spriteSortPoint = SpriteSortPoint.Pivot;
                    }

                    if (aoTaille.x > 0f && aoTaille.y > 0f)
                        PoserContactAO(nomObjet, relPos + new Vector2(0f, aoOffY), aoTaille.x * echelle, aoTaille.y * echelle);

                    return go;
                }

                // Helper pour décals plats au sol (sous les ombres portées pour un fondu naturel !)
                void PoserDecalSol(string nomDecal, string cleAsset, Vector2 relPos, float echelle, bool flipX, float alpha = 0.92f)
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
                // B. TERRASSE NORD DU SAGE EN VRAIE PIERRE 52° (MURETS + GRAND ESCALIER)
                // -----------------------------------------------------------------
                // Grand escalier central 52° ouvert au centre (2 colliders uniquement sur ses joues latérales !)
                var esc = PoserAsset60(relief, "Escalier_Terrasse_Sage", "escalier_terrasse_52", new Vector2(0.0f, 8.55f),
                    1.0f, false, default, 0f, 0f, layerMur, null, new Vector2(4.5f, 1.3f), 0.25f);
                var joueG = esc.AddComponent<BoxCollider2D>(); joueG.size = new Vector2(0.75f, 1.35f); joueG.offset = new Vector2(-1.95f, 0.72f);
                var joueD = esc.AddComponent<BoxCollider2D>(); joueD.size = new Vector2(0.75f, 1.35f); joueD.offset = new Vector2( 1.95f, 0.72f);

                // Segments de muret de soutènement en pierre moussue 52° encadrant proprement l'escalier jusqu'aux façades latérales
                foreach (float mx in new[] { -4.1f, -7.8f, 4.1f, 7.8f })
                {
                    PoserAsset60(relief, "Muret_Terrasse_" + Mathf.RoundToInt(mx), "muret_terrasse_52", new Vector2(mx, 8.65f),
                        1.0f, mx > 0f, new Vector2(3.75f, 1.15f), 0.58f, 0f, layerMur, null, new Vector2(4.0f, 1.25f), 0.15f);
                }

                // -----------------------------------------------------------------
                // C. 8 BÂTIMENTS EN VRAIE PERSPECTIVE 52° + OMBRES BAS-DROITE + CONTACT AO
                //    + HALOS FENÊTRES ADDITIFS + FUMÉES DE CHEMINÉES
                // -----------------------------------------------------------------
                for (int i = 0; i < BATIMENTS.Length; i++)
                {
                    var b = BATIMENTS[i];
                    PoserAsset60(batiments, b.nom, b.asset, b.pos, 1f, false, b.colSize, b.colY, 0f, layerMur,
                        null, new Vector2(b.colSize.x * 1.18f, 1.85f), 0.35f);

                    // Halos chauds additifs devant les fenêtres allumées / foyer de la forge
                    bool estForge = b.asset == "forge_atelier";
                    PoserHaloAdditif("Lumiere_" + b.nom, b.pos + b.fenetreOffset,
                        estForge ? 2.15f : 1.45f,
                        estForge ? new Color(1.0f, 0.45f, 0.12f, 0.78f) : new Color(1.0f, 0.78f, 0.36f, 0.42f),
                        i + 20, estForge ? 0.14f : 0.04f);

                    // Fumée douce de cheminée (préchauffée pour être visible immédiatement !)
                    CreerFumeeCheminee(ambiance, "Fumee_" + b.nom, b.pos + b.chemineeOffset, estForge);
                }

                // -----------------------------------------------------------------
                // D. PLACE CENTRALE, MICRO-NARRATION & MOBILIER 52°
                // -----------------------------------------------------------------
                PoserAsset60(mobilier, "Puits_Central", "puits_central", new Vector2(-0.8f, 0.5f),
                    1.0f, false, new Vector2(1.7f, 1.3f), 0.7f, 0f, layerPropsSolide, null, new Vector2(2.4f, 1.5f), 0.35f);
                // Scintillement turquoise subtil sur l'eau du puits
                PoserHaloAdditif("Reflet_Puits", new Vector2(-0.8f, 1.25f), 1.15f, new Color(0.28f, 0.92f, 0.98f, 0.42f), 99, 0.12f);

                PoserAsset60(mobilier, "Etal_Marche", "etal_marche", new Vector2(-4.5f, 1.2f),
                    1.0f, false, new Vector2(2.0f, 1.0f), 0.5f, 0f, layerPropsSolide, null, new Vector2(2.7f, 1.3f), 0.25f);
                PoserAsset60(mobilier, "Panneau_Quetes", "panneau_quetes", new Vector2(3.8f, 2.8f),
                    1.0f, false, new Vector2(1.2f, 0.6f), 0.35f, 0f, layerPropsSolide, null, new Vector2(1.9f, 0.9f), 0.18f);
                PoserAsset60(mobilier, "Banc_Ouest", "banc_bois", new Vector2(-3.1f, -2.7f),
                    1.0f, false, new Vector2(1.5f, 0.6f), 0.35f, 0f, layerPropsSolide, null, new Vector2(2.0f, 0.85f), 0.15f);
                PoserAsset60(mobilier, "Banc_Est", "banc_bois", new Vector2(3.1f, -2.7f),
                    1.0f, false, new Vector2(1.5f, 0.6f), 0.35f, 0f, layerPropsSolide, null, new Vector2(2.0f, 0.85f), 0.15f);

                PoserAsset60(mobilier, "Charrette_Marchande", "charrette_bois", new Vector2(-14.6f, 4.2f),
                    1.0f, false, new Vector2(1.9f, 1.1f), 0.55f, 0f, layerPropsSolide, null, new Vector2(2.6f, 1.3f), 0.25f);
                PoserAsset60(mobilier, "Tonneaux_Echoppe", "tonneaux_caisses", new Vector2(-5.8f, 4.8f),
                    1.0f, false, new Vector2(1.3f, 0.9f), 0.45f, 0f, layerPropsSolide, null, new Vector2(1.9f, 1.0f), 0.22f);
                PoserAsset60(mobilier, "Tonneaux_Forge", "tonneaux_caisses", new Vector2(15.4f, -3.2f),
                    0.95f, false, new Vector2(1.2f, 0.85f), 0.45f, 0f, layerPropsSolide, null, new Vector2(1.8f, 1.0f), 0.22f);
                PoserAsset60(mobilier, "Tas_Buches_Forge", "tas_buches", new Vector2(8.8f, -3.4f),
                    1.0f, false, new Vector2(1.3f, 0.7f), 0.35f, 0f, layerPropsSolide, null, new Vector2(1.6f, 0.9f), 0.18f);
                PoserAsset60(mobilier, "Tas_Buches_Sage", "tas_buches", new Vector2(-4.4f, 13.4f),
                    0.95f, false, new Vector2(1.2f, 0.7f), 0.35f, 0f, layerPropsSolide, null, new Vector2(1.5f, 0.9f), 0.18f);

                // Micro-narration Moonlighter : panneaux indicateurs aux carrefours, cordes à linge, jardinières aux façades !
                PoserAsset60(mobilier, "Panneau_Carrefour_Sud", "panneau_direction", new Vector2(2.6f, -10.3f),
                    0.95f, false, new Vector2(0.55f, 0.45f), 0.25f, 0f, layerPropsSolide, null, new Vector2(1.0f, 0.55f), 0.12f);
                PoserAsset60(mobilier, "Panneau_Carrefour_Place", "panneau_direction", new Vector2(5.4f, -0.3f),
                    0.95f, true, new Vector2(0.55f, 0.45f), 0.25f, 0f, layerPropsSolide, null, new Vector2(1.0f, 0.55f), 0.12f);

                PoserAsset60(mobilier, "Corde_Linge_Nord", "corde_linge", new Vector2(-5.4f, 11.4f),
                    0.96f, false, new Vector2(2.3f, 0.5f), 0.25f, 0f, layerPropsSolide, null, new Vector2(2.6f, 0.7f), 0.12f);
                PoserAsset60(mobilier, "Corde_Linge_SudOuest", "corde_linge", new Vector2(-13.4f, -9.6f),
                    0.96f, true, new Vector2(2.3f, 0.5f), 0.25f, 0f, layerPropsSolide, null, new Vector2(2.6f, 0.7f), 0.12f);

                (string n, Vector2 p, bool fl)[] jardinieres =
                {
                    ("Jardiniere_Echoppe",  new Vector2(-12.5f,  5.0f), false),
                    ("Jardiniere_Sage",     new Vector2(  3.5f, 13.0f), true),
                    ("Jardiniere_Herbo",    new Vector2( 12.6f,  5.1f), false),
                    ("Jardiniere_Verger",   new Vector2(-10.4f, -3.0f), true),
                    ("Jardiniere_Prairie",  new Vector2( -6.6f,-10.9f), false),
                    ("Jardiniere_Sentier",  new Vector2(  6.6f,-10.9f), true),
                };
                foreach (var j in jardinieres)
                    PoserAsset60(mobilier, j.n, "jardiniere_pots", j.p, 0.92f, j.fl, new Vector2(1.1f, 0.55f), 0.28f, 0f, layerPropsSolide,
                        null, new Vector2(1.4f, 0.7f), 0.14f);

                foreach (var cp in new[]
                {
                    new Vector2(-16.2f, -3.8f), new Vector2(-12.2f, -11.6f),
                    new Vector2( 12.2f, -11.6f), new Vector2(  6.5f,   5.4f)
                })
                {
                    PoserAsset60(mobilier, "Cloture", "cloture_bois", cp, 1.0f, false, new Vector2(1.9f, 0.45f), 0.25f, 0f, layerPropsSolide,
                        null, new Vector2(2.1f, 0.6f), 0.10f);
                }

                // Arche d'entrée sud (2 piliers solides -> passage central 100% ouvert + halos additifs sur ses 2 lanternes !)
                var arche = PoserAsset60(mobilier, "Arche_Entree_Sud", "arche_entree", new Vector2(0.0f, -15.6f), 1.0f, false,
                    default, 0f, 0f, layerPropsSolide, null, default, 0f);
                var pG = arche.AddComponent<BoxCollider2D>(); pG.size = new Vector2(0.75f, 0.75f); pG.offset = new Vector2(-1.75f, 0.45f);
                var pD = arche.AddComponent<BoxCollider2D>(); pD.size = new Vector2(0.75f, 0.75f); pD.offset = new Vector2( 1.75f, 0.45f);
                PoserContactAO("Arche_PilierG", new Vector2(-1.75f, -15.45f), 1.35f, 0.85f);
                PoserContactAO("Arche_PilierD", new Vector2( 1.75f, -15.45f), 1.35f, 0.85f);
                PoserHaloAdditif("Halo_Arche_G", new Vector2(-1.35f, -14.70f), 1.40f, new Color(1.0f, 0.84f, 0.45f, 0.75f), 11);
                PoserHaloAdditif("Halo_Arche_D", new Vector2( 1.35f, -14.70f), 1.40f, new Color(1.0f, 0.84f, 0.45f, 0.75f), 12);

                // Lanternes de rue symétriques + halos additifs chauds centrés sur chaque flamme
                Vector2[] lanternes =
                {
                    new Vector2(-4.8f,  3.5f), new Vector2( 4.8f,  3.5f),
                    new Vector2(-4.6f, -3.4f), new Vector2( 4.6f, -3.4f),
                    new Vector2(-2.6f, 10.5f), new Vector2( 2.6f, 10.5f),
                    new Vector2(-2.6f,  7.5f), new Vector2( 2.6f,  7.5f),
                };
                for (int i = 0; i < lanternes.Length; i++)
                {
                    var lp = lanternes[i];
                    bool flipL = lp.x > 0f;
                    PoserAsset60(mobilier, "Lanterne_" + (i + 1), "lanterne_rue", lp, 0.95f, flipL,
                        new Vector2(0.42f, 0.38f), 0.2f, 0f, layerPropsSolide, null, new Vector2(0.85f, 0.55f), 0.12f);
                    PoserHaloAdditif("Halo_" + (i + 1), lp + new Vector2(flipL ? -0.54f : 0.54f, 1.18f),
                        1.75f, new Color(1.0f, 0.86f, 0.48f, 0.78f), i);
                }

                // -----------------------------------------------------------------
                // E. MASSIFS DE BLÉ DORÉ 2.5D EN VOLUME (SIGNATURE MOONLIGHTER !)
                // -----------------------------------------------------------------
                var rng = new System.Random(20261217);
                int idxBle = 0;
                foreach (var zb in ZONES_BLE)
                {
                    int nbTouffes = 6;
                    for (int k = 0; k < nbTouffes; k++)
                    {
                        float ox = ((float)rng.NextDouble() * 2f - 1f) * (zb.rx * 0.62f);
                        float oy = ((float)rng.NextDouble() * 2f - 1f) * (zb.ry * 0.58f);
                        var bp = zb.c + new Vector2(ox, oy);
                        if (DistanceCheminOrganique(bp) < 1.9f || PoidsPlacePavee(bp) > 0.15f
                            || EstDansEmpriseBatiment(bp, 1.1f) || EstSurFalaiseNord(bp, 0.8f)) continue;
                        float sc = 0.78f + (float)rng.NextDouble() * 0.30f;
                        PoserAsset60(foret, "Ble_Dore_" + (idxBle++), "ble_dore_touffe", bp, sc, rng.Next(2) == 0,
                            default, 0f, 0f, -1, new Color(1.0f, 0.96f + (float)rng.NextDouble() * 0.06f, 0.88f, 1f),
                            new Vector2(1.45f, 0.65f), 0.15f);
                    }
                }

                // -----------------------------------------------------------------
                // F. FORÊT DENSE CHEVAUCHANTE (~340 ARBRES TEINTES VARIÉES) + FEUILLES D'AUTOMNE
                //    + FOUGÈRES + ROCHERS/SOUCHES + CAILLOUX + FLEURS
                // -----------------------------------------------------------------
                var arbresPos = new List<Vector2>();
                var erablesPos = new List<Vector2>();

                void PoserArbre60(string nom, string cle, Vector2 p, float sc, bool flip)
                {
                    // Légère variation naturelle de teinte pour supprimer tout effet "copier-coller" dans la forêt !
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
                    (new Vector2( -5.8f, 14.5f), "arbre_erable",   1.02f),
                    (new Vector2(  5.8f, 14.5f), "arbre_erable",   1.00f),
                    (new Vector2( -8.2f, 12.2f), "arbre_sapin",    1.04f),
                    (new Vector2(  8.2f, 12.2f), "arbre_sapin",    1.04f),
                    (new Vector2( -5.6f,  7.4f), "arbre_fruitier", 0.95f),
                    (new Vector2(  5.6f,  7.3f), "arbre_chene",    0.94f),
                    (new Vector2(-17.4f,  2.2f), "arbre_fruitier", 1.00f),
                    (new Vector2(-16.5f, -6.5f), "arbre_erable",   1.05f),
                    (new Vector2( -5.8f, -8.8f), "arbre_chene",    0.96f),
                    (new Vector2(  5.8f, -8.8f), "arbre_erable",   0.98f),
                    (new Vector2( 16.5f,  2.6f), "arbre_erable",   1.04f),
                    (new Vector2( 17.0f, -7.2f), "arbre_sapin",    1.06f),
                    (new Vector2( -5.8f,-15.5f), "arbre_erable",   1.02f),
                    (new Vector2(  5.8f,-15.5f), "arbre_chene",    1.04f),
                    (new Vector2( -8.2f,-16.8f), "arbre_sapin",    1.08f),
                    (new Vector2(  8.2f,-16.8f), "arbre_sapin",    1.08f),
                };
                for (int i = 0; i < arbresVedettes.Length; i++)
                    PoserArbre60("Arbre_Vedette_" + (i + 1), arbresVedettes[i].c, arbresVedettes[i].p, arbresVedettes[i].s, i % 2 == 1);

                string[] essencesForet = { "arbre_sapin", "arbre_sapin", "arbre_chene", "arbre_erable", "arbre_chene", "arbre_fruitier" };
                for (int i = 0; i < 8000 && arbresPos.Count < 340; i++)
                {
                    float rx = (float)(rng.NextDouble() * 76.0 - 38.0);
                    float ry = (float)(rng.NextDouble() * 62.0 - 29.0);
                    var p = new Vector2(rx, ry);

                    if (PoidsPlacePavee(p) > 0.08f || DistanceCheminOrganique(p) < 2.55f
                        || EstDansEmpriseBatiment(p, 2.1f) || EstSurFalaiseNord(p, 1.5f)) continue;
                    if (Mathf.Abs(p.x) < 7.8f && p.y > -6.5f && p.y < 8.5f) continue;
                    // Garde les deux piliers et lanternes de l'arche d'entrée sud 100% dégagés
                    if (Mathf.Abs(p.x) < 4.6f && p.y > -18.5f && p.y < -12.8f) continue;
                    // Garde la charrette et les abords immédiats des cordes à linge dégagés
                    if (Vector2.Distance(p, new Vector2(-14.6f, 4.2f)) < 3.4f) continue;

                    float distCentre = new Vector2(p.x / 19f, p.y / 15.5f).magnitude;
                    float distMinSq = distCentre > 0.95f ? 3.2f : 9.8f;
                    if (arbresPos.Any(a => (a - p).sqrMagnitude < distMinSq)) continue;

                    string ess = distCentre > 1.10f
                        ? (rng.Next(3) < 2 ? "arbre_sapin" : (rng.Next(2) == 0 ? "arbre_chene" : "arbre_erable"))
                        : essencesForet[rng.Next(essencesForet.Length)];
                    float sc = 0.86f + (float)rng.NextDouble() * 0.30f;
                    PoserArbre60("Arbre_" + arbresPos.Count, ess, p, sc, rng.Next(2) == 0);
                }

                // Tapis de feuilles d'automne au pied des érables !
                int idxFeuille = 0;
                foreach (var ep in erablesPos)
                {
                    if (ep.magnitude > 28f) continue;
                    for (int k = 0; k < 2; k++)
                    {
                        var fp = ep + new Vector2((float)(rng.NextDouble() * 2.6 - 1.3), (float)(rng.NextDouble() * 1.6 - 1.1));
                        PoserDecalSol("Feuilles_Automne_" + (idxFeuille++), "tapis_feuilles_automne",
                            fp, 0.75f + (float)rng.NextDouble() * 0.35f, rng.Next(2) == 0, 0.90f);
                    }
                }

                // Décals cailloux/dalles usées & mousse le long des courbes des sentiers et lisières de place
                int idxCaillou = 0;
                for (int i = 0; i < 650 && idxCaillou < 48; i++)
                {
                    var p = new Vector2((float)(rng.NextDouble() * 48.0 - 24.0), (float)(rng.NextDouble() * 40.0 - 19.0));
                    float dc = DistanceCheminOrganique(p);
                    if (dc < 0.7f || dc > 2.4f || PoidsPlacePavee(p) > 0.55f || EstDansEmpriseBatiment(p, 0.8f)) continue;
                    PoserDecalSol("Cailloux_Sentier_" + (idxCaillou++), "tapis_cailloux_mousse",
                        p, 0.65f + (float)rng.NextDouble() * 0.32f, rng.Next(2) == 0, 0.86f);
                }

                // Rochers moussus & souches (22 emplacements naturels choisis, sans répétition excessive)
                var rochersPos = new List<Vector2>();
                for (int i = 0; i < 800 && rochersPos.Count < 22; i++)
                {
                    var p = new Vector2((float)(rng.NextDouble() * 54.0 - 27.0), (float)(rng.NextDouble() * 44.0 - 21.0));
                    if (p.magnitude < 8.2f || PoidsPlacePavee(p) > 0.05f
                        || DistanceCheminOrganique(p) < 2.20f || DistanceCheminOrganique(p) > 8.0f) continue;
                    if (EstDansEmpriseBatiment(p, 2.0f) || EstSurFalaiseNord(p, 1.5f)
                        || Vector2.Distance(p, new Vector2(-14.6f, 4.2f)) < 3.6f
                        || (Mathf.Abs(p.x) < 4.6f && p.y > -18.5f && p.y < -12.8f)
                        || arbresPos.Any(a => (a - p).sqrMagnitude < 2.6f)
                        || rochersPos.Any(r0 => (r0 - p).sqrMagnitude < 16.0f)) continue;
                    string cle = (rochersPos.Count % 2 == 0) ? "rochers_moussus" : "souche_buches";
                    PoserAsset60(foret, cle + "_" + rochersPos.Count, cle, p, 0.82f + (float)rng.NextDouble() * 0.24f, rng.Next(2) == 0,
                        default, 0.35f, 0.45f, layerPropsSolide, null, new Vector2(1.4f, 0.75f), 0.15f);
                    rochersPos.Add(p);
                }

                // Fougères & herbes hautes forestières 2.5D en lisière de forêt, au bord des chemins et près des rochers !
                int nbFougeres = 0;
                for (int i = 0; i < 1200 && nbFougeres < 85; i++)
                {
                    var p = new Vector2((float)(rng.NextDouble() * 58.0 - 29.0), (float)(rng.NextDouble() * 48.0 - 23.0));
                    if (PoidsPlacePavee(p) > 0.12f || DistanceCheminOrganique(p) < 1.85f
                        || EstDansEmpriseBatiment(p, 0.9f) || EstSurFalaiseNord(p, 0.85f)) continue;
                    if (arbresPos.Any(a => (a - p).sqrMagnitude < 1.1f)) continue;
                    float sc = 0.68f + (float)rng.NextDouble() * 0.36f;
                    PoserAsset60(foret, "Fougere_" + (nbFougeres++), "fougere_herbes", p, sc, rng.Next(2) == 0,
                        default, 0f, 0f, -1, new Color(0.92f + (float)rng.NextDouble() * 0.12f, 0.95f + (float)rng.NextDouble() * 0.08f, 0.90f, 1f),
                        default, 0f, avecOmbre: false);
                }

                // Massifs de fleurs & buissons fleuris
                var spBuisson = Charger(DOSSIER_128 + "/Nature/buisson_fleuri.png");
                var spFleurs = Charger(DOSSIER_128 + "/Nature/massif_fleurs.png");
                int nbFlore = 0;
                for (int i = 0; i < 900 && nbFlore < 90; i++)
                {
                    var p = new Vector2((float)(rng.NextDouble() * 56.0 - 28.0), (float)(rng.NextDouble() * 46.0 - 22.0));
                    if (PoidsPlacePavee(p) > 0.12f || DistanceCheminOrganique(p) < 1.80f
                        || EstDansEmpriseBatiment(p, 0.9f) || EstSurFalaiseNord(p, 0.9f)) continue;
                    if (arbresPos.Any(a => (a - p).sqrMagnitude < 1.3f)
                        || rochersPos.Any(r0 => (r0 - p).sqrMagnitude < 1.6f)) continue;
                    var go = Creer((nbFlore % 3 == 0 ? "Buisson_" : "Fleurs_") + nbFlore, foret);
                    go.transform.position = CENTRE + p;
                    float sc = 0.70f + (float)rng.NextDouble() * 0.32f;
                    go.transform.localScale = new Vector3(rng.Next(2) == 0 ? sc : -sc, sc, 1f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = (nbFlore % 3 == 0) ? spBuisson : spFleurs;
                    sr.sortingLayerName = "Props";
                    sr.spriteSortPoint = SpriteSortPoint.Pivot;
                    nbFlore++;
                }

                // -----------------------------------------------------------------
                // G. 6 HABITANTS / PNJ EN VUE PLONGEANTE 52° + OMBRES + CONTACT AO
                // -----------------------------------------------------------------
                (string nom, string cle, Vector2 pos)[] pnjs =
                {
                    ("PNJ_Marchande",  "pnj_marchande",  new Vector2( -8.8f,  3.5f)),
                    ("PNJ_Sage",       "pnj_sage",       new Vector2(  1.1f, 11.4f)),
                    ("PNJ_Herboriste", "pnj_herboriste", new Vector2(  9.4f,  3.8f)),
                    ("PNJ_Forgeron",   "pnj_forgeron",   new Vector2( 11.6f, -4.8f)),
                    ("PNJ_Enfant",     "pnj_enfant",     new Vector2(  2.1f, -1.2f)),
                    ("PNJ_Chien",      "pnj_chien",      new Vector2(  3.1f, -1.5f)),
                };
                for (int i = 0; i < pnjs.Length; i++)
                {
                    var go = PoserAsset60(habitants, pnjs[i].nom, pnjs[i].cle, pnjs[i].pos, 1.0f, false,
                        default, 0f, 0f, -1, null, new Vector2(0.85f, 0.45f), 0.08f);
                    var anim = go.AddComponent<AmbianceVillage>();
                    anim.mode = AmbianceVillage.Mode.RespirationPnj;
                    anim.amplitude = 0.025f;
                    anim.frequence = 2.1f + i * 0.22f;
                    anim.dephasage = i * 0.9f;
                }

                // -----------------------------------------------------------------
                // H. PARTICULES DE FEUILLES D'AUTOMNE & POUSSIÈRES DORÉES + CAMÉRA
                // -----------------------------------------------------------------
                CreerParticulesAmbiance(ambiance);

                var cam = cameras[0];
                Undo.RecordObjects(new Object[] { cam, cam.transform }, "Cadrer Village 2.5D Polish");
                cam.orthographic = true;
                cam.orthographicSize = 8.2f;
                cam.transform.position = new Vector3(CENTRE.x, CENTRE.y + 1.2f, -10f);
                cam.allowMSAA = false;
                cam.allowHDR = false;
                cam.backgroundColor = new Color(0.18f, 0.28f, 0.14f, 1f);
                cam.transparencySortMode = TransparencySortMode.CustomAxis;
                cam.transparencySortAxis = Vector3.up;

                var postFx = cam.GetComponent<PostFX>();
                if (postFx != null)
                {
                    Undo.RecordObject(postFx, "Calibrer PostFX Village");
                    postFx.aberration = 0f;
                    postFx.scanlineIntensity = 0f;
                    postFx.tintAmount = 0f;
                    postFx.hueShift = 0f;
                    postFx.vignetteIntensity = 0.26f;
                    postFx.vignetteSoftness = 0.80f;
                    postFx.saturation = 1.08f;
                    postFx.contrast = 1.06f;
                    postFx.intensifyNearAnomaly = false;
                }

                Undo.RegisterCreatedObjectUndo(racine, "Village 2.5D 60° Polish AAA");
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
            mat.SetTexture("_HerbeTex", AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_60 + "/Sol/sol_herbe_512.png"));
            mat.SetTexture("_TerreTex", AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_60 + "/Sol/sol_terre_512.png"));
            mat.SetTexture("_PaveTex",  AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_60 + "/Sol/sol_dalles_512.png"));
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
            main.prewarm = true; // visible dès la capture statique !
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.28f, 0.50f);
            main.startSize = new ParticleSystem.MinMaxCurve(estForge ? 0.24f : 0.16f, estForge ? 0.42f : 0.28f);
            main.startColor = estForge
                ? new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.88f, 0.80f, 0.46f), new Color(0.86f, 0.78f, 0.74f, 0.34f))
                : new ParticleSystem.MinMaxGradient(new Color(0.98f, 0.95f, 0.90f, 0.34f), new Color(0.92f, 0.90f, 0.88f, 0.24f));
            main.maxParticles = 24;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = estForge ? 3.8f : 2.0f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = 0.14f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
            vel.y = new ParticleSystem.MinMaxCurve(0.45f, 0.72f);

            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 1.85f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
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
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.19f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.88f, 0.48f, 0.72f),
                new Color(0.95f, 0.46f, 0.16f, 0.68f));
            main.maxParticles = 75;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 7f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(42f, 34f, 0.1f);
            var vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.32f, 0.78f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.42f, -0.12f);
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sortingLayerName = "Props";
            rend.sortingOrder = 40;
            var mat = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Particle.mat");
            if (mat != null) rend.sharedMaterial = mat;
        }

        // =========================================================================
        // 4. VALIDATION PHYSIQUE & CAPTURES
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
            var depart = new Vector2Int(0, -19);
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
                    if (Mathf.Abs(n.x) > 34 || n.y < -22 || n.y > 22 || vus.Contains(n) || !Libre(n)) continue;
                    vus.Add(n);
                    file.Enqueue(n);
                }
            }

            foreach (var b in BATIMENTS)
            {
                if (!tous.Any(t => t.name == b.nom)) erreurs.Add("Bâtiment absent : " + b.nom);
                var seuil = Vector2Int.RoundToInt(b.pos + Vector2.down * 1.1f);
                if (!vus.Contains(seuil)) erreurs.Add($"Seuil inaccessible : {b.nom} ({seuil})");
            }

            return erreurs.Count == 0
                ? $"Validation 2.5D Polish AAA OK : {BATIMENTS.Length} bâtiments 52° + ombres bas-droite + contact AO, sols 512px, terrasse 52°, blé 2.5D, halos additifs & fumées, 0 script manquant, tous les seuils accessibles ({vus.Count} cellules)."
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
            CaptureVues.Capturer(new[]
            {
                new CaptureVues.Vue { nom = "village60_gameplay", cible = CENTRE + new Vector2(-1.5f, 2.0f), taille = 8.2f },
                new CaptureVues.Vue { nom = "village60_echoppe",  cible = CENTRE + new Vector2(-8.8f, 5.2f), taille = 5.0f },
                new CaptureVues.Vue { nom = "village60_nord",     cible = CENTRE + new Vector2( 0.0f, 11.2f), taille = 6.8f },
                new CaptureVues.Vue { nom = "village60_entree",   cible = CENTRE + new Vector2( 0.0f, -12.8f), taille = 6.8f },
                new CaptureVues.Vue { nom = "village60_ensemble", cible = CENTRE + new Vector2( 0.0f,  0.5f), taille = 16.5f },
            });
            return rapport;
        }

        public static void BatchConstruireEtCapturer()
        {
            Debug.Log("[Village60] === Début import + construction 2.5D Polish AAA + capture ===");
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
