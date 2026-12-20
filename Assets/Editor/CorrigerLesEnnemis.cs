using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Remet d'aplomb les ennemis du Tuto (2026-12-20). Les nouveaux dessins avaient ete poses par
    /// HarmoniserTuto sur les anciens reglages : echelles 5 et 4 (les deux examinateurs couvraient un
    /// tiers de l'ecran), zones de contact et ombres calculees pour un dessin centre alors que les
    /// nouveaux ont le pied pour ancre, donc SOUS les pieds. Le slime avait en plus deux ancres
    /// differentes sur ses deux images (79 % et 56 % de la largeur) : il tressautait de cote.
    ///
    /// L'auteur a choisi la taille des boss de la Foret pour les examinateurs. Idempotent.
    /// </summary>
    public static class CorrigerLesEnnemis
    {
        private const string Persos = "Assets/Art/Personnages52/";

        [MenuItem("Caution Anomaly/82. Corriger les ennemis du Tuto (taille, contact, ombre)")]
        public static void Menu()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("Quitter le mode Play d'abord."); return; }
            CentrerLeSlime();
            EquilibrerChomp2();
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Tuto.unity");
            int n = 0;
            foreach (var mob in Object.FindObjectsByType<MobHealth>(FindObjectsInactive.Include))
            {
                Corriger(mob);
                n++;
            }
            CorrigerOmbreJoueur();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Ennemis] " + n + " ennemis du Tuto corriges (ombre du joueur incluse).");
        }

        private static void CorrigerOmbreJoueur()
        {
            var joueur = GameObject.FindGameObjectWithTag("Player");
            if (joueur == null) return;
            var srJoueur = joueur.GetComponent<SpriteRenderer>();

            // Desactive les anciennes ombres ovales flottees sous les pieds (heritees de l'ancien pack).
            foreach (var s in joueur.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (s == srJoueur || s.name == "Ombre" || s.name == "ContactAO") continue;
                string nomObj = s.name;
                string nomSprite = s.sprite != null ? s.sprite.name : "";
                if (nomObj.StartsWith("Shadow") || nomSprite.StartsWith("TX Shadow") || nomSprite.Contains("Shadow"))
                {
                    s.gameObject.SetActive(false);
                    EditorUtility.SetDirty(s.gameObject);
                }
            }

            var ombreSprite = AssetDatabase.LoadAssetAtPath<Sprite>(Persos + "Ombres/hero_bas_1_shadow.png");
            if (ombreSprite != null)
            {
                var porteur = joueur.transform.Find("Ombre");
                if (porteur == null)
                {
                    porteur = new GameObject("Ombre").transform;
                    porteur.SetParent(joueur.transform, false);
                }
                porteur.localPosition = Vector3.zero;
                porteur.localScale = Vector3.one;
                porteur.gameObject.layer = joueur.layer;
                var ombre = porteur.GetComponent<SpriteRenderer>();
                if (ombre == null) ombre = porteur.gameObject.AddComponent<SpriteRenderer>();
                ombre.sprite = ombreSprite;
                ombre.sortingLayerName = "Ombre_Sol";
                ombre.sortingOrder = 1;
                ombre.spriteSortPoint = SpriteSortPoint.Pivot;
                EditorUtility.SetDirty(ombre);
            }
            EditorUtility.SetDirty(joueur);
        }

        private static void CentrerLeSlime()
        {
            foreach (var nom in new[] { "slime_1", "slime_2" })
            {
                var imp = AssetImporter.GetAtPath(Persos + "Ennemis/" + nom + ".png") as TextureImporter;
                if (imp == null) continue;
                var r = new TextureImporterSettings();
                imp.ReadTextureSettings(r);
                if (Mathf.Abs(r.spritePivot.x - 0.5f) < 0.001f) continue;
                r.spriteAlignment = (int)SpriteAlignment.Custom;
                r.spritePivot = new Vector2(0.5f, r.spritePivot.y);
                imp.SetTextureSettings(r);
                imp.SaveAndReimport();
            }

            // La liste que relit le menu 70 doit dire la meme chose, sinon il remettrait le defaut.
            string chemin = Persos + "pivots_persos52.json";
            if (!File.Exists(chemin)) return;
            string avant = File.ReadAllText(chemin);
            string apres = Regex.Replace(avant,
                "(\"slime_[12]\"\\s*:\\s*\\{[^}]*?\"sprite_pivot\"\\s*:\\s*\\[\\s*)[-0-9.]+", "${1}0.5");
            if (apres != avant) File.WriteAllText(chemin, apres);
        }

        /// <summary>
        /// chomp_2.png fait 96x189 px alors que chomp_1.png fait 113x105 px : a 128 PPU, chaque
        /// image de marche etirait brutalement les Chomps du simple au double en hauteur. Passer
        /// chomp_2 a 192 PPU aligne sa taille monde sur chomp_1 dans toutes les scenes.
        /// </summary>
        private static void EquilibrerChomp2()
        {
            var imp = AssetImporter.GetAtPath(Persos + "Ennemis/chomp_2.png") as TextureImporter;
            if (imp == null) return;
            if (Mathf.Abs(imp.spritePixelsPerUnit - 192f) < 0.5f) return;
            imp.spritePixelsPerUnit = 192f;
            imp.SaveAndReimport();
        }

        private static void Corriger(MobHealth mob)
        {
            var sr = mob.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) return;
            string dessin = sr.sprite.name;
            bool examinateur = dessin.StartsWith("boss_");

            if (examinateur) mob.transform.localScale = Vector3.one;

            var cercle = mob.GetComponent<CircleCollider2D>();
            if (cercle != null)
            {
                if (examinateur)
                {
                    // Memes mesures que les boss de la Foret.
                    bool chomp = dessin.Contains("chomp");
                    cercle.offset = new Vector2(0f, chomp ? 0.51f : 0.47f);
                    cercle.radius = chomp ? 0.78f : 0.72f;
                }
                else cercle.offset = new Vector2(0f, sr.sprite.bounds.center.y);
                EditorUtility.SetDirty(cercle);
            }

            // Le polygone des pieds (murs et autres ennemis) etait dessine sous l'ancienne image.
            var pieds = mob.GetComponent<PolygonCollider2D>();
            if (pieds != null) { pieds.offset = new Vector2(0f, 0.46f); EditorUtility.SetDirty(pieds); }

            foreach (var vieille in mob.GetComponentsInChildren<SpriteRenderer>(true)
                         .Where(s => s != sr && s.sprite != null && s.sprite.name.StartsWith("TX Shadow")))
                vieille.gameObject.SetActive(false);

            var image = AssetDatabase.LoadAssetAtPath<Sprite>(Persos + "Ombres/" + dessin + "_shadow.png");
            if (image != null)
            {
                var porteur = mob.transform.Find("Ombre");
                if (porteur == null)
                {
                    porteur = new GameObject("Ombre").transform;
                    porteur.SetParent(mob.transform, false);
                }
                porteur.gameObject.layer = mob.gameObject.layer;
                var ombre = porteur.GetComponent<SpriteRenderer>();
                if (ombre == null) ombre = porteur.gameObject.AddComponent<SpriteRenderer>();
                ombre.sprite = image;
                ombre.sortingLayerName = "Ombre_Sol";
                ombre.sortingOrder = 1;
                EditorUtility.SetDirty(ombre);
            }

            EditorUtility.SetDirty(mob.transform);
        }
    }
}
