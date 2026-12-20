using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Refond le DECOR du Tuto dans le style du Village (sol splatmap, arbres et mobilier 52°),
    /// sur toute la carte et sans murailles — decision de l'auteur du 2026-12-19.
    ///
    /// Cet outil habille un plan, il ne le decide pas : le plan est ecrit par
    /// <see cref="ConstruireLaCarteDuTuto"/>. Il lit le sol pave (chemin), `Foret_Collision`
    /// (ce qui bloque) et `Camp_Mur` (clotures). Ces deux dernieres tilemaps et le sol sont
    /// masquees : leurs donnees restent la source du plan, relue a chaque execution.
    /// </summary>
    public static class RefondreLeDecorDuTuto
    {
        const string SCENE = "Assets/Scenes/Tuto.unity";
        const string RACINE = "Decor_Tuto";
        const string D60 = Village25DBuilder.DOSSIER_60;
        const string CHEMIN_SPLAT = D60 + "/SplatMap_Tuto.png";
        const string CHEMIN_MAT = D60 + "/Mat_TutoTerrain.mat";
        const int TAILLE = 170;
        const int RES = 1024;

        // Emprise du camp, lue sur les cellules de Camp_Mur.
        const int CAMP_X0 = 62, CAMP_X1 = 89, CAMP_Y1 = 28;
        static readonly Vector2 COEUR_CAMP = new Vector2(75.4f, 14.5f);
        const string ART_52 = "Assets/Art/Personnages52";
        const string TOMBES = "Assets/TileSheet/Props/props/PF Props Gravestone ";
        const int PROFONDEUR_FORET = 30;   // au-dela, la camera ne voit jamais rien

        static Dictionary<string, (string spriteRel, Vector2 spPiv, string shRel, Vector2 shPiv)> manifest;
        static Scene scene;

        [MenuItem("Caution Anomaly/78. Refondre le decor du Tuto (52°)")]
        public static void Menu() => Debug.Log("[DecorTuto] " + Appliquer());

        public static string Appliquer()
        {
            scene = SceneManager.GetActiveScene();
            if (scene.path != SCENE || EditorApplication.isPlaying)
                throw new InvalidOperationException("Ouvrir Tuto.unity hors mode Play.");
            manifest = Village25DBuilder.LireManifest();

            var tilemaps = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Tilemap>(true)).ToArray();
            var sol = tilemaps.First(t => t.name == "Tilemap");
            var collision = tilemaps.First(t => t.name == "Foret_Collision");
            var mur = tilemaps.First(t => t.name == "Camp_Mur");

            var bilan = new List<string>();
            bilan.Add(RemplacerLesArbres());

            var pave = new bool[TAILLE, TAILLE];
            var bloque = new bool[TAILLE, TAILLE];
            var murs = new bool[TAILLE, TAILLE];
            for (int x = 0; x < TAILLE; x++)
            for (int y = 0; y < TAILLE; y++)
            {
                var c = new Vector3Int(x, y, 0);
                var t = sol.GetTile(c);
                pave[x, y] = t != null && t.name.ToLowerInvariant().Contains("pave");
                bloque[x, y] = collision.HasTile(c);
                murs[x, y] = mur.HasTile(c);
            }
            // Les arbres qui bloquaient hors de la tilemap doivent rester visibles : un mur
            // invisible serait un defaut.
            foreach (var bc in CollisionsArbres())
            {
                var c = collision.WorldToCell(bc);
                if (c.x >= 0 && c.x < TAILLE && c.y >= 0 && c.y < TAILLE) bloque[c.x, c.y] = true;
            }

            var ancien = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RACINE);
            if (ancien != null) Object.DestroyImmediate(ancien);
            var racine = new GameObject(RACINE);
            SceneManager.MoveGameObjectToScene(racine, scene);

            Vector2 origine = sol.CellToWorld(Vector3Int.zero);
            PoserLeSol(racine.transform, origine, pave, bloque);
            foreach (var tm in tilemaps.Where(t => t.name == "Tilemap" || t.name == "Camp_Ombre" || t.name == "Camp_Mur"))
            {
                var r = tm.GetComponent<TilemapRenderer>();
                r.enabled = false;
                EditorUtility.SetDirty(r);
            }

            bilan.Add(PlanterLaForet(racine.transform, origine, bloque, murs));
            bilan.Add(CloreLeCamp(racine.transform, origine, murs));
            bilan.Add(HabillerLeCamp(racine.transform));
            bilan.Add(SemerLaPrairie(racine.transform, origine, pave, bloque));
            bilan.Add(PoserLesReperes(racine.transform, origine, bloque, collision.gameObject.layer));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return "OK. " + string.Join(" ", bilan);
        }

        // ---------------------------------------------------------------- collisions des arbres

        const string PREFIXE_COLLISION = "Collisions_Arbres";

        /// <summary>
        /// Remplace les milliers d'arbres de l'ancien pack par leurs seuls colliders, groupes par
        /// couche. Une instance de prefab ne permet pas de retirer ses enfants : on recopie donc la
        /// geometrie au lieu de depouiller les arbres.
        /// </summary>
        static string RemplacerLesArbres()
        {
            var foret = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Foret_Arbres");
            if (foret == null) return "Arbres deja remplaces.";
            var porteurs = new Dictionary<int, GameObject>();
            int n = 0;
            foreach (var bc in foret.GetComponentsInChildren<BoxCollider2D>())
            {
                // Les buissons portent un collider DESACTIVE : le recopier creerait des obstacles neufs.
                if (!bc.enabled) continue;
                if (!porteurs.TryGetValue(bc.gameObject.layer, out var p))
                {
                    p = new GameObject(PREFIXE_COLLISION + "_" + bc.gameObject.layer) { layer = bc.gameObject.layer };
                    SceneManager.MoveGameObjectToScene(p, scene);
                    porteurs[bc.gameObject.layer] = p;
                }
                var copie = p.AddComponent<BoxCollider2D>();
                Vector3 echelle = bc.transform.lossyScale;
                copie.offset = bc.transform.TransformPoint(bc.offset);
                copie.size = new Vector2(bc.size.x * Mathf.Abs(echelle.x), bc.size.y * Mathf.Abs(echelle.y));
                copie.isTrigger = bc.isTrigger;
                copie.excludeLayers = bc.excludeLayers;
                n++;
            }
            Object.DestroyImmediate(foret);
            return n + " collisions d'arbres conservees.";
        }

        static IEnumerable<Vector3> CollisionsArbres()
        {
            return scene.GetRootGameObjects().Where(g => g.name.StartsWith(PREFIXE_COLLISION))
                .SelectMany(g => g.GetComponents<BoxCollider2D>()).Select(bc => (Vector3)bc.offset);
        }

        // ---------------------------------------------------------------- sol

        static float Lisse(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / Mathf.Max(1e-5f, b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Part de cellules bloquees dans le carre 5 x 5 autour de chaque cellule.</summary>
        static float[,] DensiteDeForet(bool[,] bloque)
        {
            var d = new float[TAILLE, TAILLE];
            for (int cx = 0; cx < TAILLE; cx++)
            for (int cy = 0; cy < TAILLE; cy++)
            {
                int plein = 0;
                for (int x = cx - 2; x <= cx + 2; x++)
                for (int y = cy - 2; y <= cy + 2; y++)
                    if (x < 0 || y < 0 || x >= TAILLE || y >= TAILLE || bloque[x, y]) plein++;
                d[cx, cy] = plein / 25f;
            }
            return d;
        }

        static float Densite(float[,] d, int x, int y) =>
            d[Mathf.Clamp(x, 0, TAILLE - 1), Mathf.Clamp(y, 0, TAILLE - 1)];

        /// <summary>Le chemin peint deborde de ses cellules pavees : on garde une cellule de marge.</summary>
        static bool PresDUnPave(bool[,] pave, int cx, int cy)
        {
            for (int x = cx - 1; x <= cx + 1; x++)
            for (int y = cy - 1; y <= cy + 1; y++)
                if (x >= 0 && y >= 0 && x < TAILLE && y < TAILLE && pave[x, y]) return true;
            return false;
        }

        static float DistSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(1e-5f, d.sqrMagnitude));
            return Vector2.Distance(p, a + d * t);
        }

        static float Superellipse(Vector2 p, Vector2 c, float rx, float ry)
        {
            float ax = Mathf.Abs(p.x - c.x) / rx, ay = Mathf.Abs(p.y - c.y) / ry;
            return Mathf.Pow(ax * ax * ax + ay * ay * ay, 1f / 3f);
        }

        static bool DansLeCamp(float x, float y) => x >= CAMP_X0 && x <= CAMP_X1 + 1 && y <= CAMP_Y1 + 1;

        static void PoserLeSol(Transform parent, Vector2 origine, bool[,] pave, bool[,] bloque)
        {
            // Un seul sentier, legerement courbe, de la place vers la porte nord. Un sentier par
            // habitant dessinait une etoile : une figure de geometrie se voit.
            var sentiers = new List<(Vector2 a, Vector2 b)>
            {
                (COEUR_CAMP, new Vector2(74.2f, 21f)),
                (new Vector2(74.2f, 21f), new Vector2(75.6f, 30f)),
            };

            var densite = DensiteDeForet(bloque);
            var tex = new Texture2D(RES, RES, TextureFormat.RGBA32, false, true);
            var px = new Color32[RES * RES];
            for (int j = 0; j < RES; j++)
            for (int i = 0; i < RES; i++)
            {
                Vector2 p = new Vector2((i + 0.5f) / RES * TAILLE, (j + 0.5f) / RES * TAILLE);
                Vector2 q = p + new Vector2(
                    Mathf.PerlinNoise(p.x * 0.11f + 3f, p.y * 0.11f) - 0.5f,
                    Mathf.PerlinNoise(p.x * 0.11f, p.y * 0.11f + 7f) - 0.5f) * 1.9f;

                // R : terre. Le chemin vers l'arene suit les cellules pavees hors du camp.
                float d = 99f;
                int cx = Mathf.FloorToInt(q.x), cy = Mathf.FloorToInt(q.y);
                for (int x = cx - 3; x <= cx + 3; x++)
                for (int y = cy - 3; y <= cy + 3; y++)
                    if (x >= 0 && y >= 0 && x < TAILLE && y < TAILLE && pave[x, y] && !DansLeCamp(x, y))
                        d = Mathf.Min(d, Vector2.Distance(q, new Vector2(x + 0.5f, y + 0.5f)));
                float r = 1f - Lisse(0.45f, 1.45f, d);
                if (p.y < 34f)
                {
                    float ds = 99f;
                    foreach (var s in sentiers) ds = Mathf.Min(ds, DistSegment(q, s.a, s.b));
                    r = Mathf.Max(r, 1f - Lisse(0.55f, 1.55f, ds));
                }

            // G : grandes dalles, au coeur du camp, dans la halte, les ruines et l'arene.
                float n = (Mathf.PerlinNoise(p.x * 0.24f + 50f, p.y * 0.24f + 50f) - 0.5f) * 0.45f;
                float g = Mathf.Max(
                    1f - Lisse(0.76f, 1.06f, Superellipse(p, COEUR_CAMP, 5.6f, 4.2f) + n),
                    1f - Lisse(0.76f, 1.06f, Superellipse(p, ConstruireLaCarteDuTuto.ARENE.centre, 11f, 8.5f) + n));
                g = Mathf.Max(g, 1f - Lisse(0.6f, 1.1f, Superellipse(p, ConstruireLaCarteDuTuto.RUINES.centre, 5.5f, 4.2f) + n * 2f));
                g = Mathf.Max(g, 1f - Lisse(0.6f, 1.05f, Superellipse(p, ConstruireLaCarteDuTuto.HALTE.centre, 3.8f, 3.0f) + n * 1.5f));
                g = Mathf.Max(g, 1f - Lisse(0.6f, 1.1f, Superellipse(p, ConstruireLaCarteDuTuto.POCHE_NORD_OUEST.centre, 3.6f, 3.0f) + n * 1.8f));
                r = Mathf.Max(r, Mathf.Clamp01(g * 1.45f));

                // B : sous-bois, la ou la collision est dense. La densite est lue ENTRE les
                // cellules, au point deja deforme par le bruit : prise sur la cellule entiere,
                // elle dessinait des marches rectangulaires le long de la foret.
                float u = q.x - 0.5f, v = q.y - 0.5f;
                int bx = Mathf.FloorToInt(u), by = Mathf.FloorToInt(v);
                float dense = Mathf.Lerp(
                    Mathf.Lerp(Densite(densite, bx, by), Densite(densite, bx + 1, by), u - bx),
                    Mathf.Lerp(Densite(densite, bx, by + 1), Densite(densite, bx + 1, by + 1), u - bx),
                    v - by);
                float b = Lisse(0.15f, 0.75f, dense) * (1f - r);

                // A (herbe doree) reste a zero : dans le shader c'est le sol SOUS les massifs de
                // ble du village. Le Tuto n'a pas de ble, il en restait des plaques jaunes.
                px[j * RES + i] = new Color32((byte)(Mathf.Clamp01(r) * 255f), (byte)(Mathf.Clamp01(g) * 255f),
                    (byte)(Mathf.Clamp01(b) * 255f), 0);
            }
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(CHEMIN_SPLAT, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(CHEMIN_SPLAT, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(CHEMIN_SPLAT);
            imp.textureType = TextureImporterType.Default;
            imp.filterMode = FilterMode.Bilinear;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.sRGBTexture = false;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = false;
            imp.SaveAndReimport();

            var shader = Shader.Find("CautionAnomaly/VillageTerrain25D");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(CHEMIN_MAT);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, CHEMIN_MAT);
            }
            mat.shader = shader;
            mat.SetTexture("_SplatTex", AssetDatabase.LoadAssetAtPath<Texture2D>(CHEMIN_SPLAT));
            mat.SetTexture("_HerbeTex", AssetDatabase.LoadAssetAtPath<Texture2D>(D60 + "/Sol/sol_herbe_lisse_512.png"));
            mat.SetTexture("_TerreTex", AssetDatabase.LoadAssetAtPath<Texture2D>(D60 + "/Sol/sol_terre_lisse_512.png"));
            mat.SetTexture("_PaveTex", AssetDatabase.LoadAssetAtPath<Texture2D>(D60 + "/Sol/sol_dalles_irregulieres_512.png"));
            mat.SetVector("_WorldOrigin", new Vector4(origine.x, origine.y, TAILLE, TAILLE));
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();

            var go = Creer("Sol_SplatMap", parent, origine + new Vector2(TAILLE, TAILLE) * 0.5f);
            go.transform.localScale = new Vector3(TAILLE, TAILLE, 1f);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.AddComponent<MeshFilter>().sharedMesh = quad.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(quad);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.sortingLayerName = "Sol";
        }

        // ---------------------------------------------------------------- objets

        static GameObject Creer(string nom, Transform parent, Vector2 pos)
        {
            var go = new GameObject(nom);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go;
        }

        static Transform Groupe(string nom, Transform parent) => Creer(nom, parent, Vector2.zero).transform;

        /// <summary>Un sprite 52° et son ombre portee, sans collider : le visuel seul.</summary>
        static void Poser(Transform parent, string cle, Vector2 pos, float echelle, bool flip = false,
            float teinte = 1f, bool ombre = true, string couche = "Props", int ordre = 0)
        {
            var info = manifest[cle];
            PoserImage(parent, cle, D60 + "/" + info.spriteRel, ombre ? D60 + "/" + info.shRel : null,
                pos, echelle, flip, teinte, couche, ordre);
        }

        static GameObject PoserImage(Transform parent, string nom, string image, string ombre, Vector2 pos, float echelle,
            bool flip = false, float teinte = 1f, string couche = "Props", int ordre = 0)
        {
            var go = Creer(nom, parent, pos);
            go.transform.localScale = new Vector3(flip ? -echelle : echelle, echelle, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(image);
            if (sr.sprite == null) throw new InvalidOperationException("Sprite introuvable : " + image);
            sr.color = new Color(teinte, teinte, teinte, 1f);
            sr.sortingLayerName = couche;
            sr.sortingOrder = ordre;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
            var portee = ombre == null ? null : AssetDatabase.LoadAssetAtPath<Sprite>(ombre);
            if (portee == null) return go;
            var sh = Creer("Ombre", go.transform, pos);
            sh.transform.localScale = Vector3.one;
            var srh = sh.AddComponent<SpriteRenderer>();
            srh.sprite = portee;
            srh.sortingLayerName = "Ombre_Sol";
            srh.sortingOrder = 1;
            srh.spriteSortPoint = SpriteSortPoint.Pivot;
            return go;
        }

        static void Halo(Transform parent, Vector2 pos, float taille, Color teinte)
        {
            var go = Creer("Halo", parent, pos);
            go.transform.localScale = Vector3.one * taille;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Village25DBuilder.DOSSIER_128 + "/halo_lanterne.png");
            sr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(D60 + "/Mat_HaloAdditif.mat");
            sr.color = teinte;
            sr.sortingLayerName = "Props";
            sr.sortingOrder = 28;
            var anim = go.AddComponent<AmbianceVillage>();
            anim.mode = AmbianceVillage.Mode.HaloLanterne;
            anim.amplitude = 0.08f;
            anim.frequence = 1.6f;
        }

        /// <summary>
        /// Habille la foret en deux temps : une lisiere basse (rochers, petits fruitiers) sur la
        /// premiere cellule bloquee, qui dessine nettement ou l'on peut marcher, puis les grands
        /// arbres derriere. Au sud d'un passage les arbres restent petits, pour ne pas cacher le joueur.
        /// </summary>
        static string PlanterLaForet(Transform parent, Vector2 origine, bool[,] bloque, bool[,] murs)
        {
            var groupe = Groupe("Foret", parent);
            var rng = new System.Random(20261219);
            var pnjs = PositionsPnj();
            var distance = DistanceAuPraticable(bloque, murs);
            var cellules = new List<Vector2Int>();
            for (int x = 0; x < TAILLE; x++)
            for (int y = 0; y < TAILLE; y++)
                if (bloque[x, y] && !murs[x, y] && distance[x, y] <= PROFONDEUR_FORET) cellules.Add(new Vector2Int(x, y));
            cellules = cellules.OrderBy(_ => rng.Next()).ToList();

            var couvert = new bool[TAILLE, TAILLE];
            int arbres = 0, lisiere = 0;
            foreach (var passe in new[] { true, false })
            foreach (var c in cellules)
            {
                bool bord = distance[c.x, c.y] == 1;
                if (bord != passe || couvert[c.x, c.y]) continue;

                Vector2 pos = origine + new Vector2(c.x + 0.5f, c.y + 0.15f)
                              + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.3f;
                float alea = (float)rng.NextDouble();
                bool flip = rng.Next(2) == 0;
                float teinte = 0.9f + (float)rng.NextDouble() * 0.1f;
                if (bord || TropPresDUnPnj(pos, pnjs, 3.2f))
                {
                    string cle = TropPresDUnPnj(pos, pnjs, 3.2f)
                        ? "rochers_moussus"
                        : (alea < 0.5f ? "rochers_moussus" : alea < 0.62f ? "souche_buches" : "arbre_fruitier");
                    float ech = cle == "arbre_fruitier" ? 0.5f : 0.62f;
                    Poser(groupe, cle, pos, ech + (float)rng.NextDouble() * 0.12f, flip, teinte);
                    lisiere++;
                }
                else
                {
                    bool cache = false;
                    for (int dy = 1; dy <= 4; dy++)
                        if (c.y + dy < TAILLE && !bloque[c.x, c.y + dy] && !murs[c.x, c.y + dy]) cache = true;
                    string cle = alea < 0.45f ? "arbre_sapin" : alea < 0.72f ? "arbre_chene"
                        : alea < 0.90f ? "arbre_erable" : "arbre_fruitier";
                    float ech = (cle == "arbre_chene" ? 0.72f : 0.82f) + (float)rng.NextDouble() * 0.14f;
                    Poser(groupe, cle, pos, cache ? ech * 0.62f : ech, flip, teinte);
                    arbres++;
                }

                for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    int x = c.x + dx, y = c.y + dy;
                    if (x >= 0 && y >= 0 && x < TAILLE && y < TAILLE) couvert[x, y] = true;
                }
            }
            return $"{arbres} arbres, {lisiere} elements de lisiere.";
        }

        static int[,] DistanceAuPraticable(bool[,] bloque, bool[,] murs)
        {
            var d = new int[TAILLE, TAILLE];
            var file = new Queue<Vector2Int>();
            for (int x = 0; x < TAILLE; x++)
            for (int y = 0; y < TAILLE; y++)
            {
                if (!bloque[x, y] && !murs[x, y]) file.Enqueue(new Vector2Int(x, y));
                else d[x, y] = int.MaxValue;
            }
            while (file.Count > 0)
            {
                var c = file.Dequeue();
                for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    int x = c.x + dx, y = c.y + dy;
                    if (x < 0 || y < 0 || x >= TAILLE || y >= TAILLE || d[x, y] <= d[c.x, c.y] + 1) continue;
                    d[x, y] = d[c.x, c.y] + 1;
                    file.Enqueue(new Vector2Int(x, y));
                }
            }
            return d;
        }

        /// <summary>
        /// Les reperes qui rendent la carte lisible : lanternes le long des passages, tombes et
        /// piliers aux ruines (les consignes en parlent), cristal au fond de l'arene.
        /// </summary>
        static string PoserLesReperes(Transform parent, Vector2 origine, bool[,] bloque, int coucheMur)
        {
            var groupe = Groupe("Reperes", parent);
            var chemin = ConstruireLaCarteDuTuto.CHEMIN;
            var ruines = ConstruireLaCarteDuTuto.RUINES;
            var arene = ConstruireLaCarteDuTuto.ARENE;

            // Lanternes : en bordure, en alternant les cotes (hors camp et hors arene).
            int lanternes = 0, cote = 1;
            float parcouru = 0f;
            for (int i = 1; i < chemin.Count; i++)
            {
                parcouru += Vector2.Distance(chemin[i - 1], chemin[i]);
                if (parcouru < 16f) continue;
                if (DansLeCamp(chemin[i].x, chemin[i].y) || Vector2.Distance(chemin[i], arene.centre) < 16f) continue;
                Vector2 direction = (chemin[i] - chemin[i - 1]).normalized;
                Vector2 normale = new Vector2(-direction.y, direction.x) * cote;
                for (float k = 2.5f; k < 13f; k += 0.5f)
                {
                    Vector2 p = chemin[i] + normale * k;
                    int x = (int)p.x, y = (int)p.y;
                    if (x < 0 || y < 0 || x >= TAILLE || y >= TAILLE || !bloque[x, y]) continue;
                    Vector2 pied = origine + chemin[i] + normale * (k - 0.7f);
                    Poser(groupe, "lanterne_rue", pied, 1f, ordre: 1);
                    Halo(groupe, pied + new Vector2(0.3f, 1.2f), 2.2f, new Color(1f, 0.78f, 0.36f, 0.6f));
                    lanternes++;
                    parcouru = 0f;
                    cote = -cote;
                    break;
                }
            }

            // Halte intermediaire : banc, lanterne chaude et tas de buches pour marquer la respiration.
            var halte = ConstruireLaCarteDuTuto.HALTE;
            Poser(groupe, "banc_bois", origine + halte.centre + new Vector2(-3.2f, 2.2f), 0.9f);
            Poser(groupe, "tas_buches", origine + halte.centre + new Vector2(3.6f, 2.4f), 0.85f);
            Vector2 lantHalte = origine + halte.centre + new Vector2(0.2f, 3.6f);
            Poser(groupe, "lanterne_rue", lantHalte, 1f, ordre: 1);
            Halo(groupe, lantHalte + new Vector2(0.3f, 1.2f), 2.8f, new Color(1f, 0.78f, 0.36f, 0.7f));

            // Poche optionnelle Ouest : vieux campement forestier (tonneaux, souche, lanterne).
            var pocheO = ConstruireLaCarteDuTuto.POCHE_OUEST;
            Poser(groupe, "tonneaux_caisses", origine + pocheO.centre + new Vector2(-4.2f, 3.5f), 0.7f);
            Vector2 lantPoche = origine + pocheO.centre + new Vector2(4.0f, 3.2f);
            Poser(groupe, "lanterne_rue", lantPoche, 1f, ordre: 1);
            Halo(groupe, lantPoche + new Vector2(0.3f, 1.2f), 2.3f, new Color(1f, 0.78f, 0.36f, 0.6f));

            var violet = new Color(0.68f, 0.24f, 0.95f, 0.55f);
            var pocheNO = ConstruireLaCarteDuTuto.POCHE_NORD_OUEST;
            var piliers = new List<Vector2>
            {
                pocheNO.centre + new Vector2(-4.8f, 3.2f), pocheNO.centre + new Vector2(4.6f, 2.8f),
                ruines.centre + new Vector2(-6.5f, 4.2f), ruines.centre + new Vector2(2.5f, 6.5f),
                ruines.centre + new Vector2(-3.5f, -5.2f), ruines.centre + new Vector2(6.5f, -4.0f),
                arene.centre + new Vector2(-11.5f, 4.5f), arene.centre + new Vector2(11.5f, 4.5f),
                arene.centre + new Vector2(-9.5f, -4.5f), arene.centre + new Vector2(9.5f, -4.5f),
            };
            foreach (var p in piliers)
            {
                var go = PoserImage(groupe, "Pilier_Ruine", ART_52 + "/ForetPourpre/ruine_pilier_52.png",
                    ART_52 + "/Ombres/ruine_pilier_52_shadow.png", origine + p, 0.85f);
                Obstacle(go, new Vector2(1.1f, 0.6f), coucheMur);
                Halo(groupe, origine + p + new Vector2(0f, 0.6f), 2.3f, violet);
            }

            var tombes = new[]
            {
                (new Vector2(-4f, 1f), "A"), (new Vector2(-5f, -1f), "B"), (new Vector2(-2.8f, 3.2f), "C"),
                (new Vector2(4.2f, 2.4f), "B"), (new Vector2(5.2f, -0.6f), "A"), (new Vector2(3.4f, 4f), "C"),
            };
            foreach (var (decalage, sorte) in tombes)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TOMBES + sorte + ".prefab");
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                go.transform.SetParent(groupe, false);
                go.transform.position = origine + ruines.centre + decalage;
                foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>())
                {
                    sr.sortingLayerName = "Props";
                    sr.spriteSortPoint = SpriteSortPoint.Pivot;
                }
            }

            Vector2 source = origine + arene.centre + new Vector2(0f, 9.5f);
            var cristal = PoserImage(groupe, "Source_Anomalie", ART_52 + "/ForetPourpre/anomalie_cristal_52.png",
                ART_52 + "/Ombres/anomalie_cristal_52_shadow.png", source, 1f);
            Obstacle(cristal, new Vector2(1.8f, 0.9f), coucheMur);
            Halo(groupe, source + new Vector2(0f, 1.2f), 6f, new Color(0.76f, 0.26f, 0.98f, 0.85f));

            return $"{lanternes} lanternes, {piliers.Count} piliers, {tombes.Length} tombes.";
        }

        static List<Vector2> PositionsPnj()
        {
            return Object.FindObjectsByType<NpcDialogue>(FindObjectsInactive.Exclude)
                .Select(n => (Vector2)n.transform.position).ToList();
        }

        static bool TropPresDUnPnj(Vector2 pos, List<Vector2> pnjs, float rayon = 2.6f)
        {
            float r2 = rayon * rayon;
            foreach (var p in pnjs)
                if ((p - pos).sqrMagnitude < r2) return true;
            return false;
        }

        static void Obstacle(GameObject go, Vector2 taille, int couche)
        {
            go.layer = couche;
            var boite = go.AddComponent<BoxCollider2D>();
            boite.size = taille;
            boite.offset = new Vector2(0f, taille.y * 0.5f);
        }

        /// <summary>Les murailles deviennent des clotures au nord et au sud, une haie sur les cotes.</summary>
        static string CloreLeCamp(Transform parent, Vector2 origine, bool[,] murs)
        {
            var groupe = Groupe("Cloture_Camp", parent);
            var rng = new System.Random(77);
            var pnjs = PositionsPnj();
            var fait = new bool[TAILLE, TAILLE];
            int clotures = 0, haies = 0;
            for (int y = 0; y < TAILLE; y++)
            for (int x = 0; x < TAILLE; x++)
            {
                if (!murs[x, y] || fait[x, y]) continue;
                bool bandeHorizontale = y <= 4 || y >= CAMP_Y1 - 5;
                bool horizontal = (x + 1 < TAILLE && murs[x + 1, y]) || (x > 0 && murs[x - 1, y]);
                Vector2 bas = origine + new Vector2(x + 0.5f, y + 0.2f);
                if (bandeHorizontale && horizontal)
                {
                    bool deux = x + 1 < TAILLE && murs[x + 1, y];
                    Poser(groupe, "cloture_bois", bas + new Vector2(deux ? 0.5f : 0f, 0f), deux ? 0.95f : 0.55f);
                    fait[x, y] = true;
                    if (deux) fait[x + 1, y] = true;
                    clotures++;
                }
                else
                {
                    // Essences, tailles et alignement melanges : une rangee reguliere se lisait
                    // comme une cloture d'arbres. Pres d'un PNJ (ex. le Sage), on pose un rocher bas
                    // pour que sa silhouette reste entierement degagee.
                    Vector2 pos = bas + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.8f;
                    int sorte = rng.Next(10);
                    string cle = TropPresDUnPnj(pos, pnjs, 3.2f)
                        ? "rochers_moussus"
                        : (sorte < 3 ? "arbre_sapin" : sorte < 5 ? "arbre_chene" : sorte < 6 ? "arbre_erable"
                            : sorte < 8 ? "rochers_moussus" : "arbre_fruitier");
                    float ech = cle == "rochers_moussus" ? 0.55f : cle == "arbre_chene" ? 0.48f : 0.55f;
                    Poser(groupe, cle, pos,
                        ech + (float)rng.NextDouble() * 0.2f, rng.Next(2) == 0, 0.9f + (float)rng.NextDouble() * 0.1f);
                    fait[x, y] = true;
                    haies++;
                }
            }
            return $"{clotures} clotures, {haies} elements de haie.";
        }

        /// <summary>Le mobilier de pierre de l'ancien pack est masque et double par son equivalent 52°.</summary>
        static string HabillerLeCamp(Transform parent)
        {
            var groupe = Groupe("Mobilier_Camp", parent);
            var enceinte = scene.GetRootGameObjects().First(g => g.name == "Camp_Enceinte");
            int n = 0;
            foreach (Transform t in enceinte.transform)
            {
                foreach (var r in t.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    r.enabled = false;
                    EditorUtility.SetDirty(r);
                }
                var col = t.GetComponentInChildren<Collider2D>();
                Vector2 bas = col != null ? new Vector2(col.bounds.center.x, col.bounds.min.y) : (Vector2)t.position;
                string nom = t.name;
                if (nom.Contains("Gate"))
                {
                    // L'ancien portail etait une porte FERMEE : son collider barrait l'arche, ouverte
                    // a l'oeil, et le joueur butait dessous. Seuls les deux poteaux doivent bloquer.
                    // La position vient du transform : les bornes d'un collider desactive sont nulles.
                    bas = t.position;
                    foreach (var c in t.GetComponentsInChildren<Collider2D>(true))
                    {
                        c.enabled = false;
                        EditorUtility.SetDirty(c);
                    }
                    Poser(groupe, "arche_entree", bas, 1f, ordre: 2);
                    foreach (var x in new[] { -1.7f, 1.7f })
                    {
                        var poteau = Creer("Poteau_Arche", groupe, bas + new Vector2(x, 0f));
                        Obstacle(poteau, new Vector2(0.8f, 0.4f), scene.GetRootGameObjects()
                            .SelectMany(g => g.GetComponentsInChildren<Tilemap>(true))
                            .First(tm => tm.name == "Foret_Collision").gameObject.layer);
                    }
                }
                else if (nom.Contains("Well")) Poser(groupe, "puits_central", bas, 0.8f);
                else if (nom.Contains("Bench")) Poser(groupe, "banc_bois", bas, 0.9f);
                else if (nom.Contains("Lantern"))
                {
                    Poser(groupe, "lanterne_rue", bas, 1f);
                    Halo(groupe, bas + new Vector2(0.3f, 1.2f), 2.2f, new Color(1f, 0.78f, 0.36f, 0.6f));
                }
                else if (nom.Contains("Altar")) Poser(groupe, "tas_buches", bas, 1f);
                else if (nom.Contains("Pot")) Poser(groupe, "jardiniere_pots", bas, 0.8f);
                else Poser(groupe, "tonneaux_caisses", bas, 0.65f);
                n++;
            }
            var props = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Camp_Props");
            var feu = props != null ? props.transform.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("feu_camp")) : null;
            if (feu != null)
                Halo(groupe, (Vector2)feu.position + new Vector2(0f, 0.5f), 4.2f, new Color(1f, 0.5f, 0.16f, 0.7f));
            return n + " meubles du camp rhabilles.";
        }

        /// <summary>
        /// Feuilles et cailloux epars dans l'herbe libre, loin des chemins et des dalles. Ni
        /// « fougere_herbes » ni « ble_dore_touffe » : le premier est un bac de jardin a muret, le
        /// second un carre de culture — en pleine foret, c'etaient des formes geometriques.
        /// </summary>
        static string SemerLaPrairie(Transform parent, Vector2 origine, bool[,] pave, bool[,] bloque)
        {
            var ancien = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Foret_Decor");
            if (ancien != null) Object.DestroyImmediate(ancien);

            var groupe = Groupe("Prairie", parent);
            var rng = new System.Random(4242);
            int n = 0;
            for (int bx = 1; bx < TAILLE - 4; bx += 4)
            for (int by = 1; by < TAILLE - 4; by += 4)
            {
                int x = bx + rng.Next(4), y = by + rng.Next(4);
                if (bloque[x, y] || DansLeCamp(x, y) || PresDUnPave(pave, x, y)) continue;
                var ici = new Vector2(x + 0.5f, y + 0.3f);
                if (Superellipse(ici, ConstruireLaCarteDuTuto.ARENE.centre, 10f, 8f) < 1.25f
                    || Superellipse(ici, ConstruireLaCarteDuTuto.RUINES.centre, 4.5f, 3.5f) < 1.5f) continue;
                float alea = (float)rng.NextDouble();
                if (alea > 0.3f) continue;
                Vector2 pos = origine + ici;
                string cle = alea < 0.18f ? "tapis_feuilles_automne" : "tapis_cailloux_mousse";
                // Tout est a plat sous les pieds : ces elements n'ont pas de collision.
                Poser(groupe, cle, pos, 0.55f + (float)rng.NextDouble() * 0.2f, rng.Next(2) == 0,
                    ombre: false, couche: "Ombre_Sol", ordre: -2);
                n++;
            }
            return n + " touffes et decals.";
        }
    }
}
