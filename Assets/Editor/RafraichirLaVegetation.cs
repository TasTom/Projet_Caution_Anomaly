using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Nettoie le petit decor de la scene ouverte (2026-12-20, « peaufiner au max ») :
    /// « fougere_herbes » est en fait une jardiniere a muret posee en pleine prairie, les 118 tas de
    /// cailloux identiques du Tuto se lisent comme un motif, des massifs de fleurs chevauchent les
    /// chemins, et le chiot du camp est aussi grand qu'un adulte.
    ///
    /// Rien n'est detruit : les objets sont rhabilles ou desactives. Appele par le menu 81 ; relancer
    /// celui-ci apres tout generateur qui refait un decor. Idempotent.
    /// </summary>
    public static class RafraichirLaVegetation
    {
        private const string Nature = "Assets/Art/Village60/Nature/";
        private const string Traite = " (trie)";

        public static string Appliquer()
        {
            var touffes = new[] { "touffe_herbes", "touffe_haute", "touffe_fleurie" }.Select(Importer).ToArray();
            if (touffes.Any(t => t == null)) return "ECHEC : touffes absentes, lancer python Tools/touffes.py";

            var tous = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude)
                .Where(s => s.sprite != null).ToArray();
            var ombres = tous.Where(s => s.sprite.name.EndsWith("_shadow")).ToList();
            int jardinieres = 0, cailloux = 0, massifs = 0;

            foreach (var sr in tous.Where(s => s.sprite.name == "fougere_herbes"))
            {
                EteindreOmbre(ombres, sr, "fougere_herbes_shadow");
                Rhabiller(sr, touffes[Tirage(sr.transform.position, 1) < 0.55f ? 0 : (Tirage(sr.transform.position, 2) < 0.6f ? 1 : 2)]);
                jardinieres++;
            }

            // Seulement dans le Tuto, ou ils sont une centaine et sans collision.
            var rochers = tous.Where(s => s.sprite.name == "rochers_moussus" && !s.name.EndsWith(Traite)
                                          && s.GetComponent<Collider2D>() == null).ToArray();
            if (rochers.Length > 40)
            {
                foreach (var sr in rochers)
                {
                    float t = Tirage(sr.transform.position, 3);
                    if (t < 0.28f) { sr.name += Traite; continue; }
                    EteindreOmbre(ombres, sr, "rochers_moussus_shadow");
                    if (t < 0.75f) Rhabiller(sr, touffes[Tirage(sr.transform.position, 4) < 0.5f ? 0 : 1]);
                    else sr.gameObject.SetActive(false);
                    cailloux++;
                }
            }

            massifs = DegagerLesChemins(tous, ombres);

            foreach (var sr in tous.Where(s => s.sprite.name == "chien"))
            {
                sr.transform.localScale = new Vector3(1.05f, 1.05f, 1f);
                EditorUtility.SetDirty(sr.transform);
            }

            // En dernier : il detruit les plantes qu'il avait posees la fois precedente.
            CasserLeMuret(touffes, tous);

            return jardinieres + " jardinieres remplacees, " + cailloux + " tas de cailloux varies, "
                   + massifs + " massifs retires des chemins";
        }

        /// <summary>
        /// Le muret de terrasse coupait tout le Village d'un trait. A la demande de l'auteur, il n'en
        /// reste que des pans decales autour de l'escalier ; les trouees se couvrent de verdure.
        /// </summary>
        private static void CasserLeMuret(Sprite[] touffes, SpriteRenderer[] tous)
        {
            var relief = GameObject.Find("Relief_Terrasse_Nord_52deg");
            if (relief == null) return;

            var gardes = new Dictionary<string, float>
            {
                { "O1", 0f }, { "O3", -0.55f }, { "O6", 0.8f }, { "O9", -0.4f },
                { "E1", 0f }, { "E4", 0.7f }, { "E5", 0.55f }, { "E8", -0.6f }
            };
            var pans = relief.transform.Cast<Transform>().Where(t => t.name.StartsWith("Muret_Terrasse_")).ToArray();
            var ao = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)
                .Where(t => t.name.StartsWith("AO_Muret_Terrasse_")).ToDictionary(t => t.name.Substring(3), t => t);
            // Chaque pan a aussi son ombre portee : laissee en place, elle redessinait le trait continu.
            var portees = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)
                .Where(t => t.name.StartsWith("Ombre_Muret_Terrasse_")).ToDictionary(t => t.name.Substring(6), t => t);
            var trous = new List<float>();
            foreach (var pan in pans)
            {
                string cle = pan.name.Substring("Muret_Terrasse_".Length);
                bool garde = gardes.TryGetValue(cle, out float ecart);
                if (ao.TryGetValue(pan.name, out var ombre))
                {
                    ombre.gameObject.SetActive(garde);
                    if (garde) ombre.position = new Vector3(pan.position.x, 154.68f + ecart, 0f);
                    EditorUtility.SetDirty(ombre.gameObject);
                }
                if (portees.TryGetValue(pan.name, out var portee))
                {
                    portee.gameObject.SetActive(garde);
                    if (garde) portee.position = new Vector3(pan.position.x, 154.6f + ecart, portee.position.z);
                    EditorUtility.SetDirty(portee.gameObject);
                }
                pan.gameObject.SetActive(garde);
                if (garde) pan.position = new Vector3(pan.position.x, 154.6f + ecart, pan.position.z);
                else trous.Add(pan.position.x);
                EditorUtility.SetDirty(pan.gameObject);
            }

            var ancien = relief.transform.Find("Trouees");
            if (ancien != null) Object.DestroyImmediate(ancien.gameObject);
            var parent = new GameObject("Trouees").transform;
            parent.SetParent(relief.transform, false);

            var cailloux = tous.Where(s => s != null && s.sprite != null && s.sprite.name == "rochers_moussus")
                .Select(s => s.sprite).FirstOrDefault();
            foreach (float x in trous)
                for (int i = 0; i < 3; i++)
                {
                    var graine = new Vector3(x, 154.6f + i, 0f);
                    float t = Tirage(graine, 6);
                    var image = t < 0.2f && cailloux != null ? cailloux : touffes[t < 0.55f ? 0 : (t < 0.78f ? 1 : 2)];
                    var sr = new GameObject(image.name).AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(parent, false);
                    sr.transform.position = new Vector3(x - 1.6f + 3.2f * Tirage(graine, 7), 154.1f + 2.2f * Tirage(graine, 8), 0f);
                    sr.sprite = image;
                    sr.flipX = Tirage(graine, 9) < 0.5f;
                    sr.sortingLayerName = "Props";
                    sr.spriteSortPoint = SpriteSortPoint.Pivot;
                }
        }

        private static Sprite Importer(string nom)
        {
            string chemin = Nature + nom + ".png";
            var imp = AssetImporter.GetAtPath(chemin) as TextureImporter;
            if (imp == null) return null;
            var r = new TextureImporterSettings();
            imp.ReadTextureSettings(r);
            r.textureType = TextureImporterType.Sprite;
            r.spriteMode = (int)SpriteImportMode.Single;
            r.spritePixelsPerUnit = 16f;
            r.spriteAlignment = (int)SpriteAlignment.Custom;
            r.spritePivot = new Vector2(0.5f, 0.12f);
            r.filterMode = FilterMode.Point;
            r.mipmapEnabled = false;
            r.alphaIsTransparency = true;
            imp.SetTextureSettings(r);
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(chemin);
        }

        /// <summary>Tirage stable d'apres la position : relancer l'outil donne le meme decor.</summary>
        private static float Tirage(Vector3 p, int sel)
        {
            float v = Mathf.Sin(p.x * 12.9898f + p.y * 78.233f + sel * 37.719f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        private static void Rhabiller(SpriteRenderer sr, Sprite touffe)
        {
            float bas = sr.bounds.min.y;
            var t = sr.transform;
            foreach (Transform enfant in t) enfant.gameObject.SetActive(false);
            sr.sprite = touffe;
            sr.color = Color.white;
            sr.flipX = Tirage(t.position, 5) < 0.5f;
            var parent = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(1f / Mathf.Abs(parent.x), 1f / Mathf.Abs(parent.y), 1f);
            t.position = new Vector3(t.position.x, bas + 0.15f, t.position.z);
            sr.name = touffe.name;
            EditorUtility.SetDirty(sr);
        }

        private static void EteindreOmbre(List<SpriteRenderer> ombres, SpriteRenderer de, string sprite)
        {
            var proche = ombres.Where(o => o != null && o.gameObject.activeSelf && o.sprite.name == sprite)
                .OrderBy(o => (o.transform.position - de.transform.position).sqrMagnitude).FirstOrDefault();
            if (proche != null && Vector2.Distance(proche.transform.position, de.transform.position) < 1.5f)
                proche.gameObject.SetActive(false);
        }

        /// <summary>Un massif rond pose sur la place ou sur un chemin se lit comme une tache.</summary>
        private static int DegagerLesChemins(SpriteRenderer[] tous, List<SpriteRenderer> ombres)
        {
            var sol = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude)
                .FirstOrDefault(m => m.sharedMaterial != null && m.sharedMaterial.HasProperty("_SplatTex"));
            if (sol == null) return 0;
            var splat = sol.sharedMaterial.GetTexture("_SplatTex");
            var origine = sol.sharedMaterial.GetVector("_WorldOrigin");
            var lu = new Texture2D(2, 2);
            lu.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(splat)));

            int n = 0;
            foreach (var sr in tous.Where(s => s.sprite.name == "massif_fleurs"))
            {
                var c = sr.bounds.center;
                bool genant = false;
                foreach (var d in new[] { Vector2.zero, Vector2.left * 0.5f, Vector2.right * 0.5f, Vector2.down * 0.4f })
                {
                    var pixel = lu.GetPixelBilinear((c.x + d.x - origine.x) / origine.z, (c.y + d.y - origine.y) / origine.w);
                    genant |= pixel.r > 0.3f || pixel.g > 0.3f;
                }
                if (!genant) continue;
                EteindreOmbre(ombres, sr, "massif_fleurs_shadow");
                sr.gameObject.SetActive(false);
                n++;
            }
            Object.DestroyImmediate(lu);
            return n;
        }
    }
}
