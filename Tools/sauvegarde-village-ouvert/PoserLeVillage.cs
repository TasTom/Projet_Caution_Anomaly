using System;
using System.Collections.Generic;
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
    /// Un plan unique pour le sol, les limites et la circulation. Le rayon du contour
    /// et la distance au centre sont distincts : leur confusion créait des diagonales de vide.
    /// </summary>
    public static class PoserLeVillage
    {
        const int VX = GenerateurForet.VILLAGE_X, VY = GenerateurForet.VILLAGE_Y;
        const int TAILLE = GenerateurForet.TAILLE, DEMI = 30, GRAINE = 20482;
        const float Ecrasement = 0.72f;
        const string RACINE = "Village_Construction";
        const string PREFABS = "Assets/Assets Market/Pixel Art Top Down - Basic/Prefab";
        static readonly Vector2Int[] Voisins = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
        static readonly Vector2Int[] Jardins = {
            new Vector2Int(-18, 12), new Vector2Int(-18, -13),
            new Vector2Int(22, 12), new Vector2Int(22, -13)
        };

        public static float RayonEn(int x, int y)
        {
            float dx = x - VX, dy = (y - VY) / Ecrasement;
            float distance = Mathf.Sqrt(dx * dx + dy * dy);
            if (distance < 0.001f) return DEMI;
            float ux = dx / distance, uy = dy / distance, echelle = DEMI * 0.35f;
            float p = Mathf.PerlinNoise(ux * echelle + 11.3f, uy * echelle + 4.7f) - 0.5f;
            float p2 = Mathf.PerlinNoise(ux * echelle * 2.7f + 3.1f, uy * echelle * 2.7f + 8.9f) - 0.5f;
            return DEMI + (p * 0.75f + p2 * 0.25f) * 5f
                + Mathf.Cos(Mathf.Atan2(uy, ux) - 0.6f) * 3f;
        }

        public static bool Contient(int x, int y, float marge = 0f)
        {
            if (x < 1 || y < 1 || x >= TAILLE - 1 || y >= TAILLE - 1) return false;
            float dx = x - VX, dy = (y - VY) / Ecrasement;
            return Mathf.Sqrt(dx * dx + dy * dy) <= RayonEn(x, y) - marge;
        }

        static bool Rue(int x, int y)
        {
            int dx = x - VX, dy = y - VY;
            return Mathf.Abs(dx) <= 2 || Mathf.Abs(dy) <= 1
                || Mathf.Abs(dy - 10) <= 1 || Mathf.Abs(dy + 10) <= 1
                || (Mathf.Abs(dx) <= 7 && Mathf.Abs(dy) <= 5);
        }

        static List<RectInt> Parcelles()
        {
            var rng = new System.Random(GRAINE);
            var resultat = new List<RectInt>();
            // Des façades alignées sur les rues, avec des largeurs et retraits variés.
            // Le tirage libre gaspillait les parcelles en les coinçant entre deux rues.
            int[] rangees = { -17, -7, 3, 12 };
            int[] colonnes = { -24, -16, -8, 4, 12, 20 };
            foreach (int ligne in rangees)
            foreach (int colonne in colonnes)
            {
                var rect = new RectInt(VX + colonne, VY + ligne, rng.Next(5, 8), BatirUneMaison.HAUTEUR);
                var reserve = new RectInt(rect.x - 1, rect.y - 1, rect.width + 2, rect.height + 2);
                bool libre = true;
                foreach (var c in reserve.allPositionsWithin)
                    if (!Contient(c.x, c.y, 1f)) { libre = false; break; }
                foreach (var c in rect.allPositionsWithin)
                    if (Rue(c.x, c.y)) { libre = false; break; }
                if (!libre || resultat.Any(r => reserve.Overlaps(r))) continue;
                resultat.Add(rect);
            }
            return resultat;
        }

        static GameObject Creer(string nom, Transform parent)
        {
            var go = new GameObject(nom);
            SceneManager.MoveGameObjectToScene(go, parent.gameObject.scene);
            go.transform.SetParent(parent, false);
            return go;
        }

        static Tilemap Calque(string nom, Transform parent, string tri, int ordre, bool individuel = false)
        {
            var go = Creer(nom, parent);
            var tm = go.AddComponent<Tilemap>();
            tm.tileAnchor = new Vector3(0.5f, 0.5f, 0f);
            var rendu = go.AddComponent<TilemapRenderer>();
            rendu.sortingLayerName = tri;
            rendu.sortingOrder = ordre;
            rendu.mode = individuel ? TilemapRenderer.Mode.Individual : TilemapRenderer.Mode.Chunk;
            return tm;
        }

        static void Obstacle(Transform parent, string nom, float x, float y, float largeur, float hauteur)
        {
            var go = Creer(nom, parent);
            go.layer = LayerMask.NameToLayer("Mur");
            go.transform.localPosition = new Vector3(x + largeur / 2, y + hauteur / 2, 0);
            go.AddComponent<BoxCollider2D>().size = new Vector2(largeur, hauteur);
        }

        public static string Poser()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Village.unity" || EditorApplication.isPlaying)
                return "Reconstruction refusée : ouvrir Village hors mode Play.";
            // Valider les dépendances avant de toucher à l'ancien village.
            BatirUneMaison.ChargerLesPieces();
            PoseDesBords.PreparerLesTables();
            var mur = AssetDatabase.LoadAssetAtPath<TileBase>("Assets/TileSheet/Mur3D/mur3d_0.asset");
            if (mur == null) throw new InvalidOperationException("Tuile d'enceinte absente.");
            var parcelles = Parcelles();
            if (parcelles.Count < 10) throw new InvalidOperationException("Plan trop peu dense : " + parcelles.Count);
            var prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { PREFABS })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(p => p != null)
                .GroupBy(p => p.name).ToDictionary(g => g.Key, g => g.First());
            var grille = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Grid>(true)).FirstOrDefault();
            if (grille == null || grille.transform.position != Vector3.zero || grille.transform.lossyScale != Vector3.one)
                throw new InvalidOperationException("Une grille à l'origine, échelle 1, est requise.");
            Undo.IncrementCurrentGroup();
            int groupe = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Reconstruire le village");
            GameObject nouvelleRacine = null;
            try
            {
                // Seules les sorties du générateur sont remplacées. La caméra est conservée.
                string[] anciens = { RACINE, "Tilemap", "Village_Cloture", "Village_Maisons", "Village_Decor" };
                foreach (Transform enfant in grille.transform.Cast<Transform>().ToArray())
                    if (anciens.Contains(enfant.name)) Undo.DestroyObjectImmediate(enfant.gameObject);
                var racine = Creer(RACINE, grille.transform).transform;
                nouvelleRacine = racine.gameObject;
                var sol = Calque("Tilemap", racine, "Sol", 0);
                var murs = Calque("Village_Maisons", racine, "Props", 0, true);
                var cloture = Calque("Village_Cloture", racine, "Mur", 0, true);
                cloture.tileAnchor = new Vector3(0.5f, 0f, 0f);
                var collisions = Creer("Collisions", racine).transform;
                var decor = Creer("Village_Decor", racine).transform;
                var rng = new System.Random(GRAINE);
                var plan = new GenerateurForet.Cellule[TAILLE, TAILLE];
                for (int y = 0; y < TAILLE; y++)
                    for (int x = 0; x < TAILLE; x++)
                        plan[x, y].nature = Contient(x, y) || (Mathf.Abs(x - VX) <= 2 && y < VY && y >= VY - 32)
                            ? GenerateurForet.Nature.Pierre : GenerateurForet.Nature.Herbe;
                // Les jardins occupent les poches sans bâtiment ; ils ne coupent aucune rue.
                foreach (var jardin in Jardins)
                {
                    if (!JardinComplet(jardin, parcelles)) continue;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            int x = VX + jardin.x + dx, y = VY + jardin.y + dy;
                            plan[x, y].nature = GenerateurForet.Nature.Herbe;
                        }
                }
                for (int y = VY - 34; y <= VY + 34; y++)
                    for (int x = VX - 60; x <= VX + 60; x++)
                    {
                        if (x < 1 || y < 1 || x >= TAILLE - 1 || y >= TAILLE - 1) continue;
                        var c = new Vector3Int(x, y, 0);
                        var tuile = PoseDesBords.ChoisirTuile(x, y, plan, rng);
                        if (tuile == null) throw new InvalidOperationException("Sol manquant en " + c);
                        sol.SetTile(c, tuile);
                        if (Contient(x, y) && Rue(x, y))
                        { sol.SetTileFlags(c, TileFlags.None); sol.SetColor(c, new Color(1f, 0.96f, 0.86f)); }
                        if (Contient(x, y) || !Voisins.Any(v => Contient(x + v.x, y + v.y))) continue;
                        if (Mathf.Abs(x - VX) <= 2 && y < VY) continue;
                        cloture.SetTile(c, mur);
                        Obstacle(collisions, "Enceinte", x, y, 1, 1);
                    }
                foreach (var r in parcelles)
                {
                    if (BatirUneMaison.Poser(murs, r.x, r.y, r.width, rng, sol) == 0)
                        throw new InvalidOperationException("Chevauchement de maison.");
                    int porte = r.width / 2 - 1;
                    var maison = Creer("Maison_" + r.x + "_" + r.y, collisions).transform;
                    Obstacle(maison, "Nord", r.x, r.y + r.height - 2, r.width, 2);
                    Obstacle(maison, "Ouest", r.x, r.y, 1, r.height - 2);
                    Obstacle(maison, "Est", r.xMax - 1, r.y, 1, r.height - 2);
                    Obstacle(maison, "Facade_gauche", r.x, r.y, porte, 1);
                    Obstacle(maison, "Facade_droite", r.x + porte + 2, r.y, r.width - porte - 2, 1);
                }
                Amenager(decor, prefabs, parcelles);
                // Enregistrer la hiérarchie terminée évite de restaurer des tilemaps
                // vides lors de Rétablir, après des appels successifs à SetTile.
                Undo.RegisterCreatedObjectUndo(racine.gameObject, "Construire le village");
                var camera = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).FirstOrDefault();
                if (camera == null)
                {
                    var go = Creer("Main Camera", grille.transform); go.tag = "MainCamera";
                    camera = go.AddComponent<Camera>(); go.AddComponent<AudioListener>();
                    Undo.RegisterCreatedObjectUndo(go, "Créer la caméra");
                }
                Undo.RecordObjects(new Object[] { camera, camera.transform }, "Cadrer le village");
                camera.orthographic = true; camera.orthographicSize = 25f;
                camera.transform.position = new Vector3(VX, VY, -10);
                camera.transform.rotation = Quaternion.identity;
                camera.allowMSAA = false; camera.allowHDR = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color32(30, 37, 30, 255);
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.FlushUndoRecordObjects();
                Undo.CollapseUndoOperations(groupe);
                return Verifier();
            }
            catch
            {
                Undo.RevertAllDownToGroup(groupe);
                if (nouvelleRacine != null) Object.DestroyImmediate(nouvelleRacine);
                throw;
            }
        }

        static bool LibrePourJardin(int x, int y, List<RectInt> parcelles)
        {
            return Contient(x, y, 3f) && !Rue(x, y) && !parcelles.Any(r =>
                new RectInt(r.x - 1, r.y - 2, r.width + 2, r.height + 3).Contains(new Vector2Int(x, y)));
        }

        static bool JardinComplet(Vector2Int jardin, List<RectInt> parcelles)
        {
            // Une plate-bande est posée entière ou pas du tout, jamais en fragments.
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -2; dx <= 2; dx++)
                    if (!LibrePourJardin(VX + jardin.x + dx, VY + jardin.y + dy, parcelles)) return false;
            return true;
        }

        static void Amenager(Transform parent, Dictionary<string, GameObject> prefabs, List<RectInt> parcelles)
        {
            void Poser(string nom, float x, float y)
            {
                if (!prefabs.TryGetValue(nom, out var prefab)) return;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.transform.localPosition = new Vector3(x, y, 0);
                foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>())
                    // Les ombres gardent leur propre calque de rendu.
                    if (sr.gameObject.name.IndexOf("Shadow", StringComparison.OrdinalIgnoreCase) < 0)
                        sr.sortingLayerName = "Props";
            }
            Poser("PF Props Well", VX - 4, VY + 3);
            Poser("PF Props Stone Bench S", VX - 5, VY - 3);
            Poser("PF Props Stone Bench S", VX + 5, VY - 3);
            Poser("PF Props Stone Lantern", VX - 7, VY + 4);
            Poser("PF Props Stone Lantern", VX + 7, VY + 4);
            foreach (var r in parcelles)
            {
                Poser("PF Props Barrel", r.x + 0.5f, r.y - 0.6f);
                Poser("PF Props Pot A", r.xMax - 0.5f, r.y - 0.6f);
                Poser("PF Props Crate Small", r.x + 1.5f, r.y + 2f);
            }
            foreach (var jardin in Jardins)
            {
                int x = VX + jardin.x, y = VY + jardin.y;
                if (!JardinComplet(jardin, parcelles)) continue;
                Poser("PF Props Tree T2", x + 0.5f, y + 0.5f);
                if (LibrePourJardin(x - 2, y - 1, parcelles)) Poser("PF Props Bush T2", x - 1.5f, y - 0.5f);
                if (LibrePourJardin(x + 2, y - 1, parcelles)) Poser("PF Flower", x + 2.5f, y - 0.5f);
            }
            var rng = new System.Random(GRAINE + 1);
            var arbres = new List<Vector2>();
            for (int i = 0; i < 1500 && arbres.Count < 90; i++)
            {
                int x = rng.Next(VX - 42, VX + 43), y = rng.Next(VY - 29, VY + 30);
                if (Contient(x, y, -6f) || (Mathf.Abs(x - VX) <= 5 && y < VY)) continue;
                var point = new Vector2(x + 0.5f, y + 0.5f);
                if (arbres.Any(p => (p - point).sqrMagnitude < 12)) continue;
                arbres.Add(point);
                Poser("PF Props Tree T" + rng.Next(1, 4), point.x, point.y);
            }
        }

        /// <summary>Vérifie le sol réel et les entrées par un parcours depuis le sud.</summary>
        public static string Verifier()
        {
            var scene = SceneManager.GetActiveScene();
            var racine = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(t => t.name == RACINE);
            if (racine == null) return "Village non reconstruit.";
            var sol = racine.Find("Tilemap").GetComponent<Tilemap>();
            var murs = racine.Find("Village_Maisons").GetComponent<Tilemap>();
            var erreurs = new List<string>(); int pave = 0;
            for (int y = VY - 32; y <= VY + 32; y++)
                for (int x = VX - 36; x <= VX + 36; x++)
                    if (Contient(x, y))
                    { pave++; if (!sol.HasTile(new Vector3Int(x, y, 0))) erreurs.Add("Trou " + x + "," + y); }
            var depart = new Vector2Int(VX, VY - 20);
            Physics2D.SyncTransforms();
            int obstacles = LayerMask.GetMask("Mur", "Props_Solide", "Props");
            var vus = new HashSet<Vector2Int> { depart };
            var file = new Queue<Vector2Int>(); file.Enqueue(depart);
            while (file.Count > 0)
            {
                var c = file.Dequeue();
                foreach (var v in Voisins)
                {
                    var n = c + v;
                    if (!Contient(n.x, n.y) || vus.Contains(n) || !sol.HasTile(new Vector3Int(n.x, n.y, 0))
                        || murs.HasTile(new Vector3Int(n.x, n.y, 0))) continue;
                    if (Physics2D.OverlapCircleAll(new Vector2(n.x + 0.5f, n.y + 0.5f), 0.25f, obstacles)
                        .Any(collider => !collider.isTrigger)) continue;
                    vus.Add(n);
                    file.Enqueue(n);
                }
            }
            var parcelles = Parcelles();
            foreach (var r in parcelles)
                if (!vus.Contains(new Vector2Int(r.x + r.width / 2, r.y + 1))) erreurs.Add("Maison inaccessible " + r);
            int manquants = racine.GetComponentsInChildren<Transform>(true)
                .Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
            if (manquants > 0) erreurs.Add(manquants + " scripts manquants");
            return $"Village : {parcelles.Count} maisons, {pave} cellules intérieures, {vus.Count} cellules accessibles. "
                + (erreurs.Count == 0 ? "Validation OK : sol continu, entrées accessibles avec collisions (rayon 0,25), aucun script manquant."
                    : erreurs.Count + " erreurs : " + string.Join("\n", erreurs.Take(12)));
        }

        public static string RapportDeForme()
        { return $"Contour irrégulier, rayon moyen {DEMI}, écrasement {Ecrasement}, {Parcelles().Count} parcelles."; }

        public static string SauvegarderEtCapturer()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Village.unity") return "Mauvaise scène.";
            string rapport = Verifier();
            if (!rapport.Contains("Validation OK")) return rapport;
            EditorSceneManager.SaveScene(scene);
            CaptureVues.Capturer(new[] {
                new CaptureVues.Vue { nom = "village_apres_ensemble", cible = new Vector2(VX, VY), taille = 25f },
                new CaptureVues.Vue { nom = "village_apres_place", cible = new Vector2(VX, VY), taille = 11.25f }
            });
            return rapport;
        }
        [MenuItem("Caution Anomaly/60. Poser le village")]
        public static void Menu() { Debug.Log(Poser()); }
        [MenuItem("Caution Anomaly/61. Verifier le village")]
        public static void MenuVerifier() { Debug.Log(Verifier()); }
    }
}
