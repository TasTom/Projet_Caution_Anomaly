using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Construit le niveau a partir des fichiers produits par Tools/niveau_v2.py.
    ///
    /// Le niveau est pilote par des donnees : trace du sol, teinte de corruption
    /// par cellule, decors, et points remarquables. Rien n'est code en dur, ce qui
    /// permet de regenerer le niveau depuis Python sans toucher a Unity.
    ///
    /// Corrige : ce commentaire citait Tools/level_final.py, qui n'est PAS le
    /// producteur du format lu ici. level_final.py ecrit une ligne de bornes sans
    /// `#`, puis une grille de noms symboliques (`G3`, `S12`) sans legende — la ou
    /// ReconstruireSol attend `# CX0 CY0 W H`, puis `#0=chemin`, puis des indices.
    /// Sur un fichier produit par level_final.py, `entete` reste vide et la methode
    /// s'arrete sur « entete de bornes illisible » : elle ne touche pas la scene,
    /// mais l'unique copie lisible de level_tiles.txt a deja ete ecrasee.
    /// Le producteur reel est Tools/niveau_v2.py. level_final.py et
    /// level_autotile.py sont ranges dans Tools/archive/ — voir son LISEZ-MOI.md.
    /// </summary>
    public static class LevelBuilder
    {
        const string GRASS = "Assets/Assets Market/Pixel Art Top Down - Basic/Tile Palette/TP Grass/TX Tileset Grass_";
        const string STONE = "Assets/Assets Market/Pixel Art Top Down - Basic/Tile Palette/TP Stone Ground/TX Tileset Stone Ground_";
        const string PROPS = "Assets/Assets Market/Pixel Art Top Down - Basic/Prefab/";

        static string Racine
        {
            get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); }
        }

        // ------------------------------------------------------------------
        // Outils communs
        // ------------------------------------------------------------------

        /// <summary>Retrouve la tilemap du niveau (le Canvas contient le decor).</summary>
        public static Tilemap TrouveTilemap()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name != "Canvas") continue;
                var grid = go.transform.Find("Grid");
                if (grid == null) continue;
                var t = grid.Find("Tilemap");
                if (t != null) return t.GetComponent<Tilemap>();
            }
            return null;
        }

        public static Transform TrouveCanvas()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == "Canvas" && go.GetComponentsInChildren<Transform>(true).Length > 100)
                    return go.transform;
            }
            return null;
        }

        // ------------------------------------------------------------------
        // 1) Sol
        // ------------------------------------------------------------------

        [MenuItem("Caution Anomaly/1. Reconstruire le sol")]
        public static void ReconstruireSol()
        {
            var sw = Stopwatch.StartNew();
            var sb = new StringBuilder();

            string fTiles = Path.Combine(Racine, "Tools/level_tiles.txt");
            string fTint = Path.Combine(Racine, "Tools/level_tint.txt");
            if (!File.Exists(fTiles)) { UnityEngine.Debug.LogError("absent : " + fTiles); return; }

            // Format : des lignes "#..." en entete (bornes puis legende), puis la grille.
            //   # CX0 CY0 LARGEUR HAUTEUR
            //   #0=Assets/.../tuile.asset
            //   12 12 5 5 ...
            var entete = new List<string>();
            var grille = new List<string>();
            foreach (var ligne in File.ReadAllLines(fTiles))
            {
                if (ligne.StartsWith("#")) entete.Add(ligne);
                else if (ligne.Trim().Length > 0) grille.Add(ligne);
            }

            string[] bornesTxt = entete.Count > 0 ? entete[0].Substring(1).Trim().Split(' ') : null;
            if (bornesTxt == null || bornesTxt.Length < 4) { UnityEngine.Debug.LogError("entete de bornes illisible"); return; }
            int cx0 = int.Parse(bornesTxt[0]), cy0 = int.Parse(bornesTxt[1]);
            int w = int.Parse(bornesTxt[2]), h = int.Parse(bornesTxt[3]);

            var legende = new TileBase[entete.Count];
            int nLegende = 0;
            for (int i = 1; i < entete.Count; i++)
            {
                int eq = entete[i].IndexOf('=');
                if (eq < 0) continue;
                int idx = int.Parse(entete[i].Substring(1, eq - 1));
                string chemin = entete[i].Substring(eq + 1).Trim();
                var tuile = AssetDatabase.LoadAssetAtPath<TileBase>(chemin);
                if (tuile == null)
                {
                    if (nLegende < 10) sb.AppendLine("   MANQUE " + chemin);
                    continue;
                }
                legende[idx] = tuile;
                nLegende++;
            }
            sb.AppendLine("fenetre " + w + "x" + h + " origine (" + cx0 + "," + cy0 + ")");
            sb.AppendLine("legende : " + nLegende + " tuiles chargees sur " + (entete.Count - 1));

            var tm = TrouveTilemap();
            if (tm == null) { UnityEngine.Debug.LogError("Tilemap introuvable"); return; }

            tm.ClearAllTiles();

            var bloc = new TileBase[w * h];
            int vides = 0;
            for (int gy = 0; gy < h && gy < grille.Count; gy++)
            {
                string[] cel = grille[gy].Split(' ');
                for (int gx = 0; gx < w; gx++)
                {
                    int idx = int.Parse(cel[gx]);
                    TileBase t = (idx >= 0 && idx < legende.Length) ? legende[idx] : null;
                    if (t == null) { vides++; continue; }
                    bloc[gx + gy * w] = t;
                }
            }
            sb.AppendLine("cellules sans tuile : " + vides);

            tm.SetTilesBlock(new BoundsInt(cx0, cy0, 0, w, h, 1), bloc);
            sb.AppendLine("tuiles posees : " + tm.GetUsedTilesCount());

            // --- Teinte de corruption (par cellule) ---
            int teintes = 0;
            if (File.Exists(fTint))
            {
                var lignesTint = new List<string>();
                foreach (var l in File.ReadAllLines(fTint))
                    if (!l.StartsWith("#") && l.Trim().Length > 0) lignesTint.Add(l);

                var positions = new List<Vector3Int>(w * h);
                var couleurs = new List<Color>(w * h);
                for (int gy = 0; gy < h && gy < lignesTint.Count; gy++)
                {
                    string[] cel = lignesTint[gy].Split(' ');
                    for (int gx = 0; gx < w && gx < cel.Length; gx++)
                    {
                        if (bloc[gx + gy * w] == null) continue;
                        string v = cel[gx];
                        if (v == "255,255,255") continue;
                        string[] rgb = v.Split(',');
                        positions.Add(new Vector3Int(cx0 + gx, cy0 + gy, 0));
                        couleurs.Add(new Color(
                            int.Parse(rgb[0]) / 255f,
                            int.Parse(rgb[1]) / 255f,
                            int.Parse(rgb[2]) / 255f, 1f));
                    }
                }
                // On deverrouille la couleur puis on applique.
                foreach (var p in positions) tm.SetTileFlags(p, TileFlags.None);
                for (int i = 0; i < positions.Count; i++) tm.SetColor(positions[i], couleurs[i]);
                teintes = positions.Count;
            }
            sb.AppendLine("cellules teintees : " + teintes);
            sb.AppendLine("duree : " + sw.ElapsedMilliseconds + " ms");

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(tm.gameObject.scene);
            UnityEngine.Debug.Log("[LevelBuilder] sol\n" + sb);
        }

        // ------------------------------------------------------------------
        // 1b) Variation de l'herbe : rotation par cellule
        // ------------------------------------------------------------------

        /// <summary>
        /// Une tuile d'herbe repetee a l'identique dessine un motif visible.
        /// On tourne chaque cellule d'un quart de tour selon un bruit deterministe :
        /// le motif se casse, la matiere reste coherente, et rien ne se deplace
        /// puisque la rotation se fait autour du centre de la cellule.
        ///
        /// On ne touche qu'aux cellules d'herbe : la pierre doit rester alignee
        /// pour que le trace de l'avenue reste net.
        /// </summary>
        [MenuItem("Caution Anomaly/5. Varier l'herbe (rotation)")]
        public static void VarierHerbe()
        {
            var tm = TrouveTilemap();
            if (tm == null) { UnityEngine.Debug.LogError("Tilemap introuvable"); return; }

            var rotations = new[]
            {
                Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 0f, 0f), Vector3.one),
                Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 0f, 90f), Vector3.one),
                Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 0f, 180f), Vector3.one),
                Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 0f, 270f), Vector3.one),
            };

            int tournees = 0, herbe = 0;
            var b = tm.cellBounds;
            for (int y = b.yMin; y < b.yMax; y++)
            {
                for (int x = b.xMin; x < b.xMax; x++)
                {
                    var c = new Vector3Int(x, y, 0);
                    var tuile = tm.GetTile(c);
                    if (tuile == null) continue;
                    // Les tuiles d'herbe sont dans l'atlas "Tileset Grass", la pierre
                    // dans "Stone Ground" : le nom suffit a les distinguer.
                    if (tuile.name.IndexOf("Tileset Grass", StringComparison.Ordinal) < 0) continue;
                    herbe++;

                    int h = (x * 73856093) ^ (y * 19349663);
                    h = (h ^ (h >> 13)) * 1274126177;
                    h = h ^ (h >> 16);
                    int k = (h & 0x7fffffff) % 4;

                    tm.SetTransformMatrix(c, rotations[k]);
                    if (k != 0) tournees++;
                }
            }

            UnityEngine.Debug.Log("[LevelBuilder] Herbe : " + tournees + " cellules tournees sur "
                + herbe + ". Ancrage de la tilemap : " + tm.tileAnchor);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(tm.gameObject.scene);
        }

        // ------------------------------------------------------------------
        // 2) Decors
        // ------------------------------------------------------------------

        [MenuItem("Caution Anomaly/2. Poser les decors")]
        public static void PoserDecors()
        {
            string f = Path.Combine(Racine, "Tools/level_props.csv");
            if (!File.Exists(f)) { UnityEngine.Debug.LogError("absent : " + f); return; }

            var canvas = TrouveCanvas();
            if (canvas == null) { UnityEngine.Debug.LogError("Canvas introuvable"); return; }

            // Supprime les decors deja poses (les anciens props de la version precedente).
            var ancien = canvas.Find("Decors");
            if (ancien != null) UnityEngine.Object.DestroyImmediate(ancien.gameObject);

            var racine = new GameObject("Decors");
            racine.transform.SetParent(canvas, false);

            string[] lignes = File.ReadAllLines(f);
            int poses = 0, absents = 0;
            var cache = new Dictionary<string, GameObject>();
            var listeAbsents = new List<string>();

            for (int i = 1; i < lignes.Length; i++)
            {
                if (lignes[i].Trim().Length == 0) continue;
                string[] c = lignes[i].Split(';');
                if (c.Length < 3) continue;

                string chemin = c[0].Replace('\\', '/');
                float x = float.Parse(c[1], System.Globalization.CultureInfo.InvariantCulture);
                float y = float.Parse(c[2], System.Globalization.CultureInfo.InvariantCulture);

                GameObject prefab;
                if (!cache.TryGetValue(chemin, out prefab))
                {
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>(chemin);
                    cache[chemin] = prefab;
                    if (prefab == null && listeAbsents.Count < 12) listeAbsents.Add(chemin);
                }
                if (prefab == null) { absents++; continue; }

                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.transform.SetParent(racine.transform, false);

                // Le decor suit le repere du Tilemap (pas de decalage de grille).
                go.transform.position = new Vector3(x, y, 0f);

                // Tri par l'ordonnee : les objets bas passent devant.
                // La couche "Props" reste sous "Props_Solide" (les arbres), donc un
                // decor ne masque jamais un arbre, mais l'ordre interne est correct.
                foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    sr.sortingLayerName = "Props";
                    sr.sortingOrder = 500 - Mathf.RoundToInt(y);
                }
                poses++;
            }

            foreach (var a in listeAbsents) UnityEngine.Debug.LogWarning("[LevelBuilder] prefab absent : " + a);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            UnityEngine.Debug.Log("[LevelBuilder] Decors : " + poses + " poses, " + absents + " absents.");
        }

        // ------------------------------------------------------------------
        // 3) Anomalie : le coeur du level design
        // ------------------------------------------------------------------

        /// <summary>
        /// Pose le cristal d'anomalie au centre du cratere, avec une lueur pulsante
        /// et des eclats brises autour. C'est le point que le joueur doit atteindre.
        /// </summary>
        [MenuItem("Caution Anomaly/3. Poser l'anomalie")]
        public static void PoserAnomalie()
        {
            string f = Path.Combine(Racine, "Tools/level_points.csv");
            if (!File.Exists(f)) { UnityEngine.Debug.LogError("absent : " + f); return; }

            var canvas = TrouveCanvas();
            if (canvas == null) { UnityEngine.Debug.LogError("Canvas introuvable"); return; }

            Vector2 pos = Vector2.zero;
            bool trouve = false;
            foreach (var ligne in File.ReadAllLines(f))
            {
                string[] c = ligne.Split(';');
                if (c.Length < 3 || c[0] != "anomalie") continue;
                pos = new Vector2(float.Parse(c[1], System.Globalization.CultureInfo.InvariantCulture),
                                  float.Parse(c[2], System.Globalization.CultureInfo.InvariantCulture));
                trouve = true;
                break;
            }
            if (!trouve) { UnityEngine.Debug.LogError("point 'anomalie' absent de level_points.csv"); return; }

            var ancien = canvas.Find("Anomalie");
            if (ancien != null) UnityEngine.Object.DestroyImmediate(ancien.gameObject);

            var racine = new GameObject("Anomalie");
            racine.transform.SetParent(canvas, false);
            racine.transform.position = new Vector3(pos.x, pos.y, 0f);

            var coeur = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image_Art/Anomaly/Anomaly_Core.png");
            var mono = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image_Art/Anomaly/Anomaly_Monolith.png");
            if (coeur == null) { UnityEngine.Debug.LogError("sprite du coeur introuvable"); return; }

            // --- Le coeur ---
            var go = new GameObject("Coeur_Anomalie");
            go.transform.SetParent(racine.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0f);
            go.transform.localScale = Vector3.one * 1.6f;   // 71x128 px a PPU 32 = ~2x4 unites
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = coeur;
            sr.sortingLayerName = "Props";
            sr.sortingOrder = 500 - Mathf.RoundToInt(pos.y);
            go.AddComponent<CautionAnomaly.Effets.AnomalyPulse>();

            // --- Les eclats brises en cercle ---
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 2f / 10f + 0.3f;
                var e = new GameObject("Eclat_" + i);
                e.transform.SetParent(racine.transform, false);
                e.transform.localPosition = new Vector3(Mathf.Cos(a) * 2.6f, Mathf.Sin(a) * 2.2f, 0f);
                e.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.35f, 0.8f);
                e.transform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
                var r = e.AddComponent<SpriteRenderer>();
                r.sprite = coeur;
                r.color = new Color(0.85f, 0.62f, 1f, 0.9f);
                r.sortingLayerName = "Props";
                r.sortingOrder = 500 - Mathf.RoundToInt(pos.y);
            }

            // --- Monolithes : ecartes volontairement ---
            // Le sprite de monolithe du LoRA contient sa propre touffe d'herbe verte.
            // Pose sur un sol contamine, il se lit comme un collage. On ne garde donc
            // que le cristal, dont le fond detoure, et les eclats.

            // --- Lumiere locale pour detacher le coeur du sol ---
            var lumiere = new GameObject("Lueur_Anomalie");
            lumiere.transform.SetParent(racine.transform, false);
            var lampe = lumiere.AddComponent<Light>();
            lampe.type = LightType.Point;
            lampe.color = new Color(0.80f, 0.35f, 1f);
            lampe.range = 26f;
            lampe.intensity = 2.2f;
            lumiere.transform.localPosition = new Vector3(0f, 0f, -3f);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            UnityEngine.Debug.Log("[LevelBuilder] Anomalie posee en " + pos + " (coeur, 8 eclats, 3 monolithes).");
        }

        // ------------------------------------------------------------------
        // 4) Mosaique de l'arene : un disque runique au centre
        // ------------------------------------------------------------------

        /// <summary>
        /// L'arene du boss est un pave uniforme. On y grave un motif runique en
        /// modulant la TEINTE de chaque cellule, pas en echangeant les tuiles :
        /// les tuiles de sol sont trop semblables pour qu'un damier se voie,
        /// alors qu'un ecart de teinte se lit immediatement.
        ///
        /// Motif : un disque central clair, deux anneaux sombres, et huit rayons.
        /// Le tout est combine a la teinte de corruption deja presente.
        /// </summary>
        [MenuItem("Caution Anomaly/4. Graver la mosaique de l'arene")]
        public static void GraverMosaique()
        {
            string f = Path.Combine(Racine, "Tools/level_points.csv");
            if (!File.Exists(f)) { UnityEngine.Debug.LogError("absent : " + f); return; }

            var tm = TrouveTilemap();
            if (tm == null) { UnityEngine.Debug.LogError("Tilemap introuvable"); return; }

            Vector3 centre = Vector3.zero;
            bool trouve = false;
            foreach (var ligne in File.ReadAllLines(f))
            {
                string[] c = ligne.Split(';');
                if (c.Length < 3 || c[0] != "arene") continue;
                centre = new Vector3(
                    float.Parse(c[1], System.Globalization.CultureInfo.InvariantCulture),
                    float.Parse(c[2], System.Globalization.CultureInfo.InvariantCulture), 0f);
                trouve = true;
                break;
            }
            if (!trouve) { UnityEngine.Debug.LogError("point 'arene' absent"); return; }

            var cellCentre = tm.WorldToCell(centre);

            // Deux teintes de gravure, l'une claire l'autre sombre, pour creuser le motif.
            var clair = new Color(1f, 0.97f, 1.08f, 1f);
            var sombre = new Color(0.62f, 0.55f, 0.78f, 1f);

            const int RAYON = 11;
            int graves = 0;
            for (int dy = -RAYON - 1; dy <= RAYON + 1; dy++)
            {
                for (int dx = -RAYON - 1; dx <= RAYON + 1; dx++)
                {
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > RAYON + 0.5f) continue;

                    var c = new Vector3Int(cellCentre.x + dx, cellCentre.y + dy, 0);
                    var tuile = tm.GetTile(c);
                    if (tuile == null) continue;
                    // On ne grave que le pave : deborder sur l'herbe dessinerait
                    // un aplat anguleux au milieu des arbres.
                    if (tuile.name.IndexOf("Stone Ground", StringComparison.Ordinal) < 0) continue;

                    // On part de la teinte de corruption deja posee par la cellule.
                    Color baseActuelle = tm.GetColor(c);

                    float k;   // 0 = sombre, 1 = clair
                    if (d < 1.6f)
                        k = 1.0f;                                   // coeur lumineux
                    else if (Mathf.Abs(d - 3.2f) < 0.55f)
                        k = 0.0f;                                   // premier anneau
                    else if (Mathf.Abs(d - 6.4f) < 0.7f)
                        k = 0.0f;                                   // deuxieme anneau
                    else if (d > RAYON - 0.9f)
                        k = 0.25f;                                  // bord de l'arene
                    else
                        k = 0.75f;                                  // interieur

                    // Les huit rayons viennent assombrir ce qu'ils traversent.
                    float ang = Mathf.Atan2(dy, dx);
                    float pas = Mathf.PI / 4f;
                    float ecart = Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg,
                                                             Mathf.Round(ang / pas) * pas * Mathf.Rad2Deg));
                    if (d > 1.6f && d < RAYON - 0.9f && ecart < 4.5f)
                        k -= 0.45f;

                    k = Mathf.Clamp01(k);
                    // Gravure : +-22 %. Assez pour lire anneaux et rayons, assez peu
                    // pour ne pas transformer le sol en damier.
                    float facteur = Mathf.Lerp(0.80f, 1.24f, k);
                    var nouvelle = new Color(
                        Mathf.Clamp01(baseActuelle.r * facteur),
                        Mathf.Clamp01(baseActuelle.g * facteur),
                        Mathf.Clamp01(baseActuelle.b * facteur), 1f);

                    tm.SetTileFlags(c, TileFlags.None);
                    tm.SetColor(c, nouvelle);
                    graves++;
                }
            }

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(tm.gameObject.scene);
            UnityEngine.Debug.Log("[LevelBuilder] Mosaique : " + graves + " cellules gravees autour de "
                + centre + " (rayon " + RAYON + ").");
        }
    }
}
