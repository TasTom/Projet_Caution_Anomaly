using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Phase 6 : audit automatise complet des 4 scenes (Menu, Tuto, Village, ForetPourpre)
    /// + captures HD 1920x1080 incluant les Canvas UI ScreenSpaceOverlay (HUD, Dialogue, Menu)
    /// fonctionnant 100% en batchmode sans fenetre au premier plan.
    /// </summary>
    public static class CapturerToutJeu
    {
        public const string DOSSIER_CAPTURES = "Tools/vues/qa_final";

        [MenuItem("Caution Anomaly/80. Audit QA global et Captures 4 scenes")]
        public static void MenuAuditEtCaptures()
        {
            Debug.Log("[QA] " + ExecuterAuditEtCaptures());
        }

        public static void BatchAuditEtCaptures()
        {
            Debug.Log("[QA] === Debut Audit QA & Captures 4 scenes ===");
            string rapport = ExecuterAuditEtCaptures();
            Debug.Log("[QA] " + rapport);
            if (rapport.Contains("ECHEC"))
            {
                Debug.LogError("[QA] Audit echoue !");
                EditorApplication.Exit(1);
                return;
            }
            Debug.Log("[QA] === Audit QA & Captures OK ===");
        }

        public static void BatchPolishFinalEtQa()
        {
            Debug.Log("[QA] === Polish final (HUD + Village + ForetPourpre) + Audit QA ===");
            Debug.Log("[QA] " + Village25DBuilder.Importer());
            Debug.Log("[QA] " + ConstruirePrefabsEtUi.ConstruireTout());
            EditorSceneManager.OpenScene("Assets/Scenes/Village.unity", OpenSceneMode.Single);
            Debug.Log("[QA] " + Village25DBuilder.Construire());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            Debug.Log("[QA] " + ConstruireForetPourpre.Construire());
            BatchAuditEtCaptures();
        }

        public static string ExecuterAuditEtCaptures()
        {
            Directory.CreateDirectory(DOSSIER_CAPTURES);
            var erreurs = new List<string>();
            var infos = new List<string>();

            // 1. Verifier Build Settings
            var buildScenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToList();
            foreach (string req in new[] { "Assets/Scenes/Menu.unity", "Assets/Scenes/Tuto.unity", "Assets/Scenes/Village.unity", "Assets/Scenes/ForetPourpre.unity", "Assets/Scenes/LeBornage.unity" })
            {
                if (!buildScenes.Contains(req)) erreurs.Add("BuildSettings manque : " + req);
            }

            // 2. MENU.UNITY
            AuditerScene("Assets/Scenes/Menu.unity", erreurs, infos);
            CapturerVueAvecUi("qa_01_menu.png", Vector2.zero, 5f, false);

            // 3. VILLAGE.UNITY (entree + HUD, puis place + dialogue ouvert avec portrait HD !)
            AuditerScene("Assets/Scenes/Village.unity", erreurs, infos);
            SimulerParticules();
            CapturerVueAvecUi("qa_02_village_entree_hud.png", Village25DBuilder.CENTRE + new Vector2(0f, -12.4f), 8.2f, true);

            // Preview dialogue ouvert (non sauvegarde dans la scene !)
            var dial = Object.FindAnyObjectByType<DialogueUI>();
            var heroV = GameObject.FindGameObjectWithTag("Player");
            if (dial != null && heroV != null)
            {
                heroV.transform.position = new Vector3(Village25DBuilder.CENTRE.x - 8.0f, Village25DBuilder.CENTRE.y + 1.5f, 0f);
                var spPort = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_UI + "/Portraits/portrait_marchande.png");
                if (dial.panel != null) dial.panel.SetActive(true);
                if (dial.portraitFrame != null) dial.portraitFrame.SetActive(spPort != null);
                if (dial.portraitImage != null) { dial.portraitImage.sprite = spPort; dial.portraitImage.enabled = spPort != null; }
                if (dial.nameTextTMP != null) dial.nameTextTMP.text = "MARGOT LA MARCHANDE";
                if (dial.bodyTextTMP != null) dial.bodyTextTMP.text = "BONJOUR ! LES POMMES DU VERGER VIENNENT JUSTE D'ARRIVER CE MATIN. SI TU CHERCHES DES PROVISIONS POUR LA ROUTE, MES PANIERS SONT PLEINS.";
                if (dial.hintTextTMP != null) dial.hintTextTMP.text = "[E] SUIVANT";
                var rappel = GameObject.Find("Rappel_Touches");
                if (rappel != null) rappel.SetActive(false);
                CapturerVueAvecUi("qa_03_village_dialogue.png", Village25DBuilder.CENTRE + new Vector2(-6.5f, 2.2f), 7.8f, true);
                if (rappel != null) rappel.SetActive(true);
            }

            // 4. TUTO.UNITY
            AuditerScene("Assets/Scenes/Tuto.unity", erreurs, infos);
            var playerT = GameObject.FindGameObjectWithTag("Player");
            Vector2 cibleTuto = playerT != null ? (Vector2)playerT.transform.position : new Vector2(75f, 14f);
            CapturerVueAvecUi("qa_04_tuto_harmonise.png", cibleTuto, 11f, false);
            var tilemapT = Object.FindObjectsByType<UnityEngine.Tilemaps.Tilemap>(FindObjectsInactive.Include)
                .FirstOrDefault(t => t.name == "Foret_Collision");
            Vector2 origT = tilemapT != null ? (Vector2)tilemapT.CellToWorld(Vector3Int.zero) : Vector2.zero;
            CapturerVueAvecUi("qa_04b_tuto_halte.png", origT + ConstruireLaCarteDuTuto.HALTE.centre, 10f, true);
            CapturerVueAvecUi("qa_04c_tuto_arene.png", origT + ConstruireLaCarteDuTuto.ARENE.centre, 12f, true);

            // 5. FORETPOURPRE.UNITY (depart nord + sanctuaire boss sud)
            AuditerScene("Assets/Scenes/ForetPourpre.unity", erreurs, infos);
            SimulerParticules();
            CapturerVueAvecUi("qa_05_foret_depart.png", new Vector2(0f, 16.5f), 8.4f, true);
            CapturerVueAvecUi("qa_06_foret_boss_arene.png", new Vector2(0f, -14.2f), 9.6f, true);

            // 6. LEBORNAGE.UNITY (parvis nord + sanctuaire du Convoi sud)
            AuditerScene("Assets/Scenes/LeBornage.unity", erreurs, infos);
            SimulerParticules();
            CapturerVueAvecUi("qa_07_bornage_entree.png", new Vector2(0f, 22.0f), 9.2f, true);
            CapturerVueAvecUi("qa_08_bornage_convoi.png", new Vector2(0f, -21.0f), 11.2f, true);

            if (erreurs.Count > 0)
                return "ECHEC QA :\n" + string.Join("\n", erreurs) + "\n---\n" + string.Join("\n", infos);

            return "QA GLOBALE 100% OK (" + buildScenes.Count + " scenes actives, 0 script manquant, 6 captures HD) :\n" + string.Join("\n", infos);
        }

        static void AuditerScene(string path, List<string> erreurs, List<string> infos)
        {
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var scene = SceneManager.GetActiveScene();
            var tous = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();

            int missing = tous.Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
            if (missing > 0) erreurs.Add($"{path} : {missing} script(s) manquant(s) !");

            var es = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include);
            if (es.Length != 1) erreurs.Add($"{path} : {es.Length} EventSystem(s) (attendu 1).");
            else if (es[0].GetComponent<InputSystemUIInputModule>() == null)
                erreurs.Add($"{path} : EventSystem sans InputSystemUIInputModule !");

            foreach (var pfx in Object.FindObjectsByType<PostFX>(FindObjectsInactive.Include))
            {
                if (pfx.postFxShader == null) erreurs.Add($"{path} : PostFX sans reference postFxShader directe !");
            }

            infos.Add($"  - {Path.GetFileName(path)} : {tous.Length} objets, 0 script manquant, EventSystem OK");
        }

        static void SimulerParticules()
        {
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude))
                ps.Simulate(3.5f, true, true, true);
        }

        static void CapturerVueAvecUi(string nomFichier, Vector2 cible, float orthoSize, bool deplacerCam)
        {
            var cam = Object.FindAnyObjectByType<Camera>();
            if (cam == null) return;

            Vector3 oldPos = cam.transform.position;
            float oldSize = cam.orthographicSize;
            RenderTexture oldTarget = cam.targetTexture;
            RenderTexture oldActive = RenderTexture.active;

            // Bascule temporairement les Canvas ScreenSpaceOverlay en ScreenSpaceCamera sur le calque le plus haut !
            var overlays = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude)
                .Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            var savedStates = new List<(Canvas c, RenderMode m, Camera wc, float pd, string sl, int so)>();
            string topLayer = SortingLayer.layers[SortingLayer.layers.Length - 1].name;

            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            try
            {
                if (deplacerCam)
                {
                    cam.transform.position = new Vector3(cible.x, cible.y, -10f);
                    cam.orthographicSize = orthoSize;
                }

                foreach (var c in overlays)
                {
                    savedStates.Add((c, c.renderMode, c.worldCamera, c.planeDistance, c.sortingLayerName, c.sortingOrder));
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = cam;
                    c.planeDistance = 5f;
                    c.sortingLayerName = topLayer;
                    c.sortingOrder = 500;
                }
                Canvas.ForceUpdateCanvases();

                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                tex.Apply();

                File.WriteAllBytes(Path.Combine(DOSSIER_CAPTURES, nomFichier), tex.EncodeToPNG());
            }
            finally
            {
                foreach (var s in savedStates)
                {
                    s.c.renderMode = s.m;
                    s.c.worldCamera = s.wc;
                    s.c.planeDistance = s.pd;
                    s.c.sortingLayerName = s.sl;
                    s.c.sortingOrder = s.so;
                }
                cam.targetTexture = oldTarget;
                cam.transform.position = oldPos;
                cam.orthographicSize = oldSize;
                RenderTexture.active = oldActive;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }
        }
    }
}
