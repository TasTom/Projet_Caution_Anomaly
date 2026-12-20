using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Fabrique la palette fixe du rendu pixel art et pose <see cref="RenduPixelArt"/> sur la
    /// camera du Tuto. La palette est lue dans le jeu lui-meme (huit points de la carte), une
    /// fois pour toutes : recalculee a chaque image, elle ferait clignoter les couleurs.
    /// Relancable ; a relancer si le decor ou les personnages changent de teintes.
    /// </summary>
    public static class InstallerLeRenduPixelArt
    {
        const string CHEMIN_PALETTE = "Assets/Art/Rendu/Palette_PixelArt.png";
        // 48 couleurs choisies par l'auteur, plus 16 reservees aux teintes rares : sans elles
        // le toit bleu du puits virait au turquoise et le dallage prenait des plaques roses.
        const int COULEURS = 48, RARES = 16, TIRAGES = 6;

        static readonly Vector2[] POINTS =
        {
            new Vector2(75.5f, 15f), new Vector2(75f, 33f), new Vector2(70f, 47f), new Vector2(84f, 73f),
            new Vector2(68f, 101f), new Vector2(80f, 119f), new Vector2(76f, 138f), new Vector2(76f, 148f),
        };

        [MenuItem("Caution Anomaly/80. Ancien rendu a palette reduite (Tuto)")]
        public static void Menu() => Debug.Log("[PixelArt] " + Installer());

        public static string Installer()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Tuto.unity" || EditorApplication.isPlaying)
                throw new InvalidOperationException("Ouvrir Tuto.unity hors mode Play.");

            var cam = Camera.main;
            var teintes = Relever(cam);
            var centres = Regrouper(teintes);
            // Le blanc des coups portes et le trait de contour doivent exister quoi qu'il arrive.
            centres.Add(new Vector3(1f, 1f, 1f));
            centres.Add(new Vector3(30f, 18f, 34f) / 255f);
            var palette = EcrireLaTable(centres);

            var rendu = cam.GetComponent<RenduPixelArt>();
            if (rendu == null) rendu = cam.gameObject.AddComponent<RenduPixelArt>();
            rendu.shaderCompose = Shader.Find("CautionAnomaly/RenduPixelArt");
            rendu.shaderMasque = Shader.Find("CautionAnomaly/MasquePersonnage");
            rendu.palette = palette;
            var postFx = cam.GetComponent<PostFX>();
            var composants = cam.GetComponents<Component>().ToList();
            while (postFx != null && composants.IndexOf(rendu) > composants.IndexOf(postFx))
            {
                if (!ComponentUtility.MoveComponentUp(rendu)) break;
                composants = cam.GetComponents<Component>().ToList();
            }
            EditorUtility.SetDirty(rendu);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"{teintes.Count} teintes relevees, {centres.Count} couleurs. Composants : "
                   + string.Join(", ", cam.GetComponents<Component>().Select(c => c.GetType().Name));
        }

        /// <summary>Rend la carte en huit points et compte les teintes, reduites comme en jeu.</summary>
        static Dictionary<Color32, int> Relever(Camera modele)
        {
            var compte = new Dictionary<Color32, int>();
            var porteur = new GameObject("CameraPalette");
            var cam = porteur.AddComponent<Camera>();
            var rt = new RenderTexture(480, 300, 24) { antiAliasing = 1 };
            var moitie = new Texture2D(480, 300, TextureFormat.RGB24, false);
            var grand = new RenderTexture(960, 600, 24) { antiAliasing = 1 };
            var actif = RenderTexture.active;
            try
            {
                cam.CopyFrom(modele);
                cam.ResetWorldToCameraMatrix();   // en jeu, la vue du modele est recalee a la main
                cam.ResetProjectionMatrix();
                cam.orthographicSize = 9.375f;
                foreach (var p in POINTS)
                {
                    porteur.transform.position = new Vector3(p.x, p.y, modele.transform.position.z);
                    cam.targetTexture = grand;
                    cam.Render();
                    Graphics.Blit(grand, rt);
                    RenderTexture.active = rt;
                    moitie.ReadPixels(new Rect(0, 0, 480, 300), 0, 0);
                    foreach (var c in moitie.GetPixels32())
                    {
                        compte.TryGetValue(c, out int n);
                        compte[c] = n + 1;
                    }
                }
            }
            finally
            {
                RenderTexture.active = actif;
                cam.targetTexture = null;
                Object.DestroyImmediate(porteur);
                Object.DestroyImmediate(moitie);
                rt.Release();
                grand.Release();
            }
            return compte;
        }

        /// <summary>
        /// K-moyennes sur les teintes rangees par cases de 8 niveaux, puis les couleurs les
        /// plus mal servies sont ajoutees. Le poids est le nombre de pixels tres ecrase : au
        /// poids reel l'herbe prendrait toute la palette ; a poids egal, le bruit des degrades
        /// la prendrait, et les monstres violets ou les toits bleus n'auraient rien.
        ///
        /// Le resultat depend du tirage de depart (un mauvais tirage coupe le dallage en deux
        /// tons) : on en fait plusieurs et on garde le plus fidele a l'image, pixel pour pixel.
        /// </summary>
        static List<Vector3> Regrouper(Dictionary<Color32, int> teintes)
        {
            var cases = new SortedDictionary<int, (Vector3 somme, int n)>();
            foreach (var t in teintes)
            {
                int cle = (t.Key.r >> 3) << 10 | (t.Key.g >> 3) << 5 | t.Key.b >> 3;
                cases.TryGetValue(cle, out var s);
                cases[cle] = (s.somme + new Vector3(t.Key.r, t.Key.g, t.Key.b) / 255f * t.Value, s.n + t.Value);
            }
            var points = cases.Values
                .Select(v => (c: v.somme / v.n, lab: Oklab(v.somme / v.n), n: v.n, p: Mathf.Pow(v.n, 0.5f)))
                .ToArray();

            List<Vector3> retenue = null;
            double meilleure = double.MaxValue;
            for (int tirageNo = 0; tirageNo < TIRAGES; tirageNo++)
            {
                var rng = new System.Random(tirageNo);
                var centres = new List<Vector3> { points[rng.Next(points.Length)].lab };
                var proche = new float[points.Length];
                for (int i = 0; i < proche.Length; i++) proche[i] = float.MaxValue;

                // Depart « k-means++ » : chaque nouveau centre est tire loin des precedents.
                while (centres.Count < COULEURS)
                {
                    double total = 0;
                    for (int i = 0; i < points.Length; i++)
                    {
                        proche[i] = Mathf.Min(proche[i], (points[i].lab - centres[centres.Count - 1]).sqrMagnitude);
                        total += proche[i] * points[i].p;
                    }
                    double tirage = rng.NextDouble() * total;
                    int choisi = 0;
                    while (choisi < points.Length - 1 && (tirage -= proche[choisi] * points[choisi].p) > 0) choisi++;
                    centres.Add(points[choisi].lab);
                }

                var couleurs = new Vector3[COULEURS];
                for (int tour = 0; tour < 16; tour++)
                {
                    var somme = new Vector3[COULEURS];
                    var teinte = new Vector3[COULEURS];
                    var poids = new float[COULEURS];
                    foreach (var point in points)
                    {
                        int k = Plus_Proche(centres, point.lab);
                        somme[k] += point.lab * point.p;
                        teinte[k] += point.c * point.p;
                        poids[k] += point.p;
                    }
                    for (int k = 0; k < COULEURS; k++)
                        if (poids[k] > 0f) { centres[k] = somme[k] / poids[k]; couleurs[k] = teinte[k] / poids[k]; }
                }

                // La couleur finale de chaque groupe suit les pixels reels : une dalle claire ne doit
                // pas etre tiree vers le rose par la lueur d'un feu rangee avec elle.
                var exacte = new Vector3[COULEURS];
                var pixels = new float[COULEURS];
                foreach (var point in points)
                {
                    int k = Plus_Proche(centres, point.lab);
                    exacte[k] += point.c * point.n;
                    pixels[k] += point.n;
                }
                for (int k = 0; k < COULEURS; k++)
                    if (pixels[k] > 0f) couleurs[k] = exacte[k] / pixels[k];

                var palette = couleurs.ToList();
                centres = palette.Select(Oklab).ToList();
                for (int i = 0; i < RARES; i++)
                {
                    var pire = points[0];
                    float max = -1f;
                    foreach (var point in points)
                    {
                        float manque = (point.lab - centres[Plus_Proche(centres, point.lab)]).sqrMagnitude
                                       * Mathf.Pow(point.p, 0.3f);
                        if (manque > max) { max = manque; pire = point; }
                    }
                    palette.Add(pire.c);
                    centres.Add(pire.lab);
                }

                double erreur = 0;
                foreach (var point in points)
                    erreur += (point.lab - centres[Plus_Proche(centres, point.lab)]).magnitude * point.n;
                if (erreur < meilleure) { meilleure = erreur; retenue = palette; }
            }
            return retenue;
        }

        /// <summary>
        /// Oklab : une distance y suit ce que l'oeil voit. En RVB, des gris voisins du dallage
        /// ou des cheveux tombaient sur une case rosee. Les deux axes de couleur sont grossis
        /// pour tenir la teinte avant la luminosite.
        /// </summary>
        static Vector3 Oklab(Vector3 c)
        {
            float r = Mathf.GammaToLinearSpace(c.x), g = Mathf.GammaToLinearSpace(c.y), b = Mathf.GammaToLinearSpace(c.z);
            float l = Mathf.Pow(0.4122214708f * r + 0.5363325363f * g + 0.0514459929f * b, 1f / 3f);
            float m = Mathf.Pow(0.2119034199f * r + 0.6806995451f * g + 0.1073969566f * b, 1f / 3f);
            float s = Mathf.Pow(0.0883024619f * r + 0.2817188376f * g + 0.6299787005f * b, 1f / 3f);
            return new Vector3(0.2104542553f * l + 0.7936177850f * m - 0.0040720468f * s,
                1.5f * (1.9779984951f * l - 2.4285922050f * m + 0.4505937099f * s),
                1.5f * (0.0259040371f * l + 0.7827717662f * m - 0.8086757660f * s));
        }

        static int Plus_Proche(List<Vector3> centres, Vector3 lab)
        {
            int meilleur = 0;
            float min = float.MaxValue;
            for (int k = 0; k < centres.Count; k++)
            {
                float e = (lab - centres[k]).sqrMagnitude;
                if (e < min) { min = e; meilleur = k; }
            }
            return meilleur;
        }

        static Texture2D EcrireLaTable(List<Vector3> centres)
        {
            var tex = new Texture2D(1024, 32, TextureFormat.RGBA32, false);
            var px = new Color32[1024 * 32];
            var reperes = centres.Select(Oklab).ToList();
            for (int b = 0; b < 32; b++)
            for (int g = 0; g < 32; g++)
            for (int r = 0; r < 32; r++)
            {
                Vector3 c = centres[Plus_Proche(reperes, Oklab(new Vector3(r, g, b) / 31f))];
                px[g * 1024 + b * 32 + r] = new Color(c.x, c.y, c.z, 1f);
            }
            tex.SetPixels32(px);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(CHEMIN_PALETTE));
            File.WriteAllBytes(CHEMIN_PALETTE, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(CHEMIN_PALETTE, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(CHEMIN_PALETTE);
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = true;
            imp.mipmapEnabled = false;
            imp.filterMode = FilterMode.Point;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(CHEMIN_PALETTE);
        }
    }
}
