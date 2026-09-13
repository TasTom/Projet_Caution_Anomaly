using System.IO;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Capture des vues du niveau, a la maniere d'un appareil photo de developpement.
    /// On repositionne la camera, on rend dans une RenderTexture et on ecrit un PNG.
    ///
    /// On n'utilise PAS ScreenCapture : il renvoie une image grise quand la fenetre
    /// Unity n'est pas au premier plan.
    /// </summary>
    public static class CaptureVues
    {
        public struct Vue
        {
            public string nom;
            public Vector2 cible;
            public float taille;   // demi-hauteur en unites
        }

        static readonly Vue[] VUES =
        {
            new Vue { nom = "01_camp",      cible = new Vector2(409f, 285f),  taille = 13f },
            new Vue { nom = "02_avenue",    cible = new Vector2(421f, 315f),  taille = 13f },
            new Vue { nom = "03_ruines",    cible = new Vector2(441f, 350f),  taille = 13f },
            new Vue { nom = "04_arene",     cible = new Vector2(470f, 392f),  taille = 15f },
            new Vue { nom = "05_anomalie",  cible = new Vector2(479f, 403f),  taille = 13f },
            new Vue { nom = "06_cratere",   cible = new Vector2(479f, 403f),  taille = 26f },
        };

        [MenuItem("Caution Anomaly/Capturer des vues")]
        public static void Capturer()
        {
            string dossier = Path.GetFullPath(Path.Combine(Application.dataPath, "../Tools/vues"));
            Directory.CreateDirectory(dossier);

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            Camera cam = null;
            foreach (var go in scene.GetRootGameObjects())
                foreach (var c in go.GetComponentsInChildren<Camera>(true))
                    if (cam == null || c.depth > cam.depth) { }
            // camera principale de la scene
            cam = Camera.main;
            if (cam == null)
            {
                foreach (var g in scene.GetRootGameObjects())
                    foreach (var c in g.GetComponentsInChildren<Camera>(true))
                        if (cam == null) cam = c;
            }
            if (cam == null) { Debug.LogError("[CaptureVues] aucune camera"); return; }

            // On met la camera de cote le temps des captures.
            var anciennePos = cam.transform.position;
            var ancienOrtho = cam.orthographic;
            var ancienneTaille = cam.orthographicSize;
            var ancienneCible = cam.targetTexture;
            var ancienFond = cam.clearFlags;
            var ancienneCouleur = cam.backgroundColor;

            var ancienGo = cam.gameObject.activeSelf;

            const int L = 1280, Hc = 720;
            var rt = new RenderTexture(L, Hc, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 1;

            cam.targetTexture = rt;
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.07f, 0.11f);

            foreach (var v in VUES)
            {
                cam.transform.position = new Vector3(v.cible.x, v.cible.y, -10f);
                cam.orthographicSize = v.taille;
                cam.Render();

                RenderTexture.active = rt;
                var tex = new Texture2D(L, Hc, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, L, Hc), 0, 0);
                tex.Apply();
                RenderTexture.active = null;

                byte[] png = tex.EncodeToPNG();
                File.WriteAllBytes(Path.Combine(dossier, v.nom + ".png"), png);
                Object.DestroyImmediate(tex);
                Debug.Log("[CaptureVues] " + v.nom + " -> " + Path.Combine(dossier, v.nom + ".png"));
            }

            cam.targetTexture = ancienneCible;
            cam.orthographic = ancienOrtho;
            cam.orthographicSize = ancienneTaille;
            cam.transform.position = anciennePos;
            cam.clearFlags = ancienFond;
            cam.backgroundColor = ancienneCouleur;
            cam.gameObject.SetActive(ancienGo);

            rt.Release();
            Object.DestroyImmediate(rt);
            Debug.Log("[CaptureVues] termine : " + dossier);
        }
    }
}
