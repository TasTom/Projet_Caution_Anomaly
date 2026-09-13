using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Rend un Canvas en image PNG pour verifier visuellement le menu sans lancer le jeu.
    /// Utilise un camera temporaire et une RenderTexture, puis restaure tout.
    /// Cet outil sert au developpement UI uniquement (dossier Editor, exclu des builds).
    /// </summary>
    public static class UiPreviewRenderer
    {
        private const string OutputDir = "Tools/preview";

        /// <summary>
        /// Rend le Canvas indique en PNG et renvoie le chemin du fichier.
        /// </summary>
        /// <param name="canvasName">Nom du Canvas a rendre.</param>
        /// <param name="width">Largeur de l'image.</param>
        /// <param name="height">Hauteur de l'image.</param>
        public static string Render(string canvasName, int width = 1920, int height = 1080)
        {
            return Render(canvasName, null, width, height, false);
        }

        /// <summary>
        /// Rend le Canvas indique en PNG.
        /// </summary>
        /// <param name="canvasName">Nom du Canvas a rendre.</param>
        /// <param name="outName">Nom du fichier de sortie (sans extension). Null = nom du canvas.</param>
        /// <param name="width">Largeur de l'image.</param>
        /// <param name="height">Hauteur de l'image.</param>
        /// <param name="withWorld">
        /// True : place la camera de preview au meme point de vue que la camera du jeu
        /// pour voir le decor derriere le HUD. False : fond uni.
        /// </param>
        public static string Render(string canvasName, string outName, int width, int height, bool withWorld)
        {
            Canvas canvas = FindCanvas(canvasName);
            if (canvas == null)
            {
                return "Canvas introuvable : " + canvasName;
            }

            GameObject canvasGo = canvas.gameObject;
            string fileLabel = string.IsNullOrEmpty(outName) ? canvasName : outName;

            // --- Sauvegarde de l'etat ---
            // On ne touche PAS au sorting layer : cela a deja contamine le fichier de scene.
            RenderMode oldMode = canvas.renderMode;
            Camera oldCamera = canvas.worldCamera;
            float oldPlaneDistance = canvas.planeDistance;

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 1,
                filterMode = FilterMode.Point
            };
            rt.Create();

            Camera main = withWorld ? FindMainCamera() : null;

            // Camera du decor (rendue en premier, elle efface la RenderTexture).
            GameObject worldGo = null;
            Camera worldCam = null;
            if (main != null)
            {
                worldGo = new GameObject("__UiPreviewWorldCam");
                worldCam = worldGo.AddComponent<Camera>();
                worldCam.CopyFrom(main);
                worldCam.targetTexture = rt;
                // Ne PAS retirer le layer UI du decor : les barres de vie des mobs sont des
                // Canvas en World Space posees sur ce layer et doivent rester visibles.
                worldCam.depth = 0f;
                worldCam.enabled = false;
            }

            // Camera de l'interface, rendue par-dessus sans effacer.
            // Deux cameras suffisent : l'ordre de rendu est donne par depth, donc les
            // sorting layers du projet n'ont plus aucune influence.
            var uiGo = new GameObject("__UiPreviewUiCam");
            var uiCam = uiGo.AddComponent<Camera>();
            uiCam.orthographic = true;
            uiCam.orthographicSize = height / 2f;
            uiCam.clearFlags = main != null ? CameraClearFlags.Nothing : CameraClearFlags.SolidColor;
            uiCam.backgroundColor = main != null
                ? main.backgroundColor
                : new Color(0.05f, 0.05f, 0.07f, 1f);
            uiCam.cullingMask = 1 << canvasGo.layer;
            uiCam.targetTexture = rt;
            uiCam.depth = 1f;
            uiCam.transform.position = new Vector3(0f, 0f, -100f);
            uiCam.enabled = false;

            string file = null;
            Texture2D readback = null;

            try
            {
                // --- Configuration pour le rendu hors ecran ---
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = uiCam;
                canvas.planeDistance = 1f;

                Canvas.ForceUpdateCanvases();

                if (worldCam != null) worldCam.Render();

                // Deux passes : la premiere reconstruit les batchs du canvas apres le
                // changement de mode, la seconde produit l'image reelle.
                uiCam.Render();
                uiCam.Render();

                // --- Lecture des pixels ---
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                readback = new Texture2D(width, height, TextureFormat.RGBA32, false);
                readback.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                readback.Apply();
                RenderTexture.active = prev;

                // --- Ecriture du PNG ---
                string absDir = Path.Combine(Directory.GetCurrentDirectory(), OutputDir);
                Directory.CreateDirectory(absDir);
                file = Path.Combine(absDir, fileLabel + ".png");
                File.WriteAllBytes(file, readback.EncodeToPNG());
            }
            finally
            {
                // --- Restauration ---
                canvas.renderMode = oldMode;
                canvas.worldCamera = oldCamera;
                canvas.planeDistance = oldPlaneDistance;

                if (readback != null) Object.DestroyImmediate(readback);
                if (worldCam != null)
                {
                    worldCam.targetTexture = null;
                    Object.DestroyImmediate(worldGo);
                }
                uiCam.targetTexture = null;
                Object.DestroyImmediate(uiGo);
                rt.Release();
                Object.DestroyImmediate(rt);
                Canvas.ForceUpdateCanvases();
            }

            return file;
        }

        /// <summary>
        /// Trouve un Canvas par nom dans la scene ACTIVE.
        /// Plusieurs scenes peuvent etre chargees en meme temps et contenir un objet du
        /// meme nom : sans filtre sur la scene, on peut rendre le mauvais canvas.
        /// Plusieurs objets peuvent aussi porter le meme nom dans la scene : on prefere
        /// alors un Canvas en ScreenSpaceOverlay (l'interface), sinon le premier trouve.
        /// </summary>
        public static Canvas FindCanvas(string name)
        {
            var active = SceneManager.GetActiveScene();
            var matches = new List<Canvas>();
            foreach (var canvas in Object.FindObjectsOfType<Canvas>(true))
            {
                if (canvas.gameObject.scene != active) continue;
                if (canvas.name == name) matches.Add(canvas);
            }

            if (matches.Count == 0) return null;
            if (matches.Count == 1) return matches[0];

            foreach (var c in matches)
            {
                if (c.renderMode == RenderMode.ScreenSpaceOverlay) return c;
            }
            return matches[0];
        }

        /// <summary>
        /// Renvoie la camera principale de la scene ACTIVE (celle qui a le tag MainCamera).
        /// </summary>
        public static Camera FindMainCamera()
        {
            var active = SceneManager.GetActiveScene();
            Camera first = null;

            foreach (var cam in Object.FindObjectsOfType<Camera>(true))
            {
                if (cam.gameObject.scene != active) continue;
                if (cam.CompareTag("MainCamera")) return cam;
                if (first == null) first = cam;
            }

            return first;
        }
    }
}
