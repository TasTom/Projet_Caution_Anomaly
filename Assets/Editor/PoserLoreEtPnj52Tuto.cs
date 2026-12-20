using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Pack Tuto & Lore (2026-12-20) :
    ///  1. Aligne les 7 PNJ du camp du Tuto sur le style 52 degres 128 PPU du Village
    ///     (pnj_sage, pnj_enfant, pnj_chien + les 4 sprites dedies pnj_vieille, pnj_mineur,
    ///     pnj_femme, pnj_capuche et leurs ombres portees).
    ///  2. Pose la Plaque officielle du Consignat pres de la Rose au fond de l'arene du Tuto
    ///     (LORE.md §6 & §13), lisible au [E] et enregistree dans le Carnet du Veilleur.
    ///
    /// Idempotent : relancable sans dupliquer d'objet ni decaler les rayons d'interaction.
    /// </summary>
    public static class PoserLoreEtPnj52Tuto
    {
        private const string SCENE_TUTO = "Assets/Scenes/Tuto.unity";
        private const string D60 = Village25DBuilder.DOSSIER_60;
        private const string NOM_PLAQUE = "Plaque_Consignat";

        private static readonly (string objet, string cle, float echelle)[] CORRESPONDANCES =
        {
            ("NPC_sage",    "pnj_sage",    1.14f),
            ("NPC_vieille", "pnj_vieille", 1.12f),
            ("NPC_mineur",  "pnj_mineur",  1.14f),
            ("NPC_capuche", "pnj_capuche", 1.14f),
            ("NPC_enfant",  "pnj_enfant",  1.02f),
            ("NPC_femme",   "pnj_femme",   1.12f),
            ("NPC_chien",   "pnj_chien",   0.98f),
        };

        [MenuItem("Caution Anomaly/84. Poser les 7 PNJ 52° et la Plaque du Consignat (Tuto)")]
        public static void Menu() => Debug.Log("[LoreTuto] " + Appliquer());

        public static string Appliquer()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Quitter le mode Play d'abord.");

            // Importe les nouveaux sprites et ombres avec les pivots exacts de pivots_60deg.json.
            Village25DBuilder.Importer();
            var manifest = Village25DBuilder.LireManifest();

            var scene = EditorSceneManager.OpenScene(SCENE_TUTO, OpenSceneMode.Single);
            int pnjMisAJour = AlignerLesSeptPnj(scene, manifest);
            string plaque = PoserPlaqueConsignat(scene, manifest);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"{pnjMisAJour}/7 PNJ du Tuto passes en 52° ; {plaque}";
        }

        private static int AlignerLesSeptPnj(Scene scene,
            Dictionary<string, (string spriteRel, Vector2 spPiv, string shRel, Vector2 shPiv)> manifest)
        {
            var tous = scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();

            int n = 0;
            foreach (var (nomObjet, cle, echelle) in CORRESPONDANCES)
            {
                if (!manifest.TryGetValue(cle, out var info)) continue;
                var t = tous.FirstOrDefault(x => x.name == nomObjet);
                if (t == null) continue;

                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(D60 + "/" + info.spriteRel);
                var ombreSprite = AssetDatabase.LoadAssetAtPath<Sprite>(D60 + "/" + info.shRel);
                if (sprite == null) continue;

                var sr = t.GetComponent<SpriteRenderer>();
                if (sr == null) sr = t.GetComponentInChildren<SpriteRenderer>(true);
                if (sr == null) continue;

                // Desactive les anciennes ombres du pack legacy (TX Shadow / Shadow).
                foreach (var enfant in t.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (enfant == sr || enfant.name == "Ombre") continue;
                    string sNom = enfant.sprite != null ? enfant.sprite.name : "";
                    if (enfant.name.StartsWith("Shadow") || sNom.StartsWith("TX Shadow"))
                    {
                        enfant.gameObject.SetActive(false);
                        EditorUtility.SetDirty(enfant.gameObject);
                    }
                }

                sr.sprite = sprite;
                sr.sortingLayerName = "Props";
                sr.sortingOrder = 0;
                sr.spriteSortPoint = SpriteSortPoint.Pivot;
                sr.color = Color.white;
                EditorUtility.SetDirty(sr);

                // Echelle canonique 128 PPU (identique au Village)
                t.localScale = new Vector3(echelle, echelle, 1f);
                // Degage le Chien de la caisse en bois du camp (Camp_Props) qu'il chevauchait.
                if (nomObjet == "NPC_chien")
                    t.position = new Vector3(79.1f, 8.7f, t.position.z);
                EditorUtility.SetDirty(t);

                // Verifie que le rayon d'interaction du CircleCollider2D reste coherent en unites monde.
                var npc = t.GetComponent<NpcDialogue>();
                var cercle = t.GetComponent<CircleCollider2D>();
                if (npc != null && cercle != null && cercle.isTrigger && npc.interactionRadius > 0f)
                {
                    cercle.radius = npc.interactionRadius / Mathf.Max(0.1f, echelle);
                    EditorUtility.SetDirty(cercle);
                }

                // Met a jour / cree l'ombre portee 52° sous les pieds.
                if (ombreSprite != null)
                {
                    var porteur = t.Find("Ombre");
                    if (porteur == null)
                    {
                        porteur = new GameObject("Ombre").transform;
                        porteur.SetParent(t, false);
                    }
                    porteur.localPosition = Vector3.zero;
                    porteur.localScale = Vector3.one;
                    porteur.gameObject.layer = t.gameObject.layer;
                    var srO = porteur.GetComponent<SpriteRenderer>();
                    if (srO == null) srO = porteur.gameObject.AddComponent<SpriteRenderer>();
                    srO.sprite = ombreSprite;
                    srO.sortingLayerName = "Ombre_Sol";
                    srO.sortingOrder = 1;
                    srO.spriteSortPoint = SpriteSortPoint.Pivot;
                    EditorUtility.SetDirty(srO);
                }

                // Aligne aussi les portraits HD quand le portrait du Village existe (Sage, Enfant, Chien).
                if (npc != null)
                {
                    string clePortrait = cle.Replace("pnj_", "portrait_");
                    var portraitHd = AssetDatabase.LoadAssetAtPath<Sprite>(
                        ConstruirePrefabsEtUi.DOSSIER_UI + "/Portraits/" + clePortrait + ".png");
                    if (portraitHd != null)
                    {
                        npc.portrait = portraitHd;
                        EditorUtility.SetDirty(npc);
                    }
                }

                n++;
            }
            return n;
        }

        private static string PoserPlaqueConsignat(Scene scene,
            Dictionary<string, (string spriteRel, Vector2 spPiv, string shRel, Vector2 shPiv)> manifest)
        {
            if (!manifest.TryGetValue("plaque_consignat", out var info))
                return "plaque_consignat absente du manifest.";

            var ancien = scene.GetRootGameObjects().FirstOrDefault(g => g.name == NOM_PLAQUE);
            if (ancien != null) Object.DestroyImmediate(ancien);

            var tilemap = scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<Tilemap>(true))
                .First(t => t.name == "Foret_Collision");
            Vector2 origine = tilemap.CellToWorld(Vector3Int.zero);

            // Posee a gauche de la Rose (cristal en ARENE.centre + (0, 9.5)), bien degagee du portail.
            Vector2 pos = origine + ConstruireLaCarteDuTuto.ARENE.centre + new Vector2(-4.2f, 7.2f);

            var go = new GameObject(NOM_PLAQUE);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = new Vector3(pos.x, pos.y, 0f);
            go.transform.localScale = new Vector3(0.95f, 0.95f, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(D60 + "/" + info.spriteRel);
            sr.sortingLayerName = "Props";
            sr.sortingOrder = 1;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;

            var ombreSprite = AssetDatabase.LoadAssetAtPath<Sprite>(D60 + "/" + info.shRel);
            if (ombreSprite != null)
            {
                var sh = new GameObject("Ombre");
                sh.transform.SetParent(go.transform, false);
                var srO = sh.AddComponent<SpriteRenderer>();
                srO.sprite = ombreSprite;
                srO.sortingLayerName = "Ombre_Sol";
                srO.sortingOrder = 1;
                srO.spriteSortPoint = SpriteSortPoint.Pivot;
            }

            // Socle solide sur un enfant couche Mur (pour ne pas melanger trigger et collision solide)
            var socle = new GameObject("Socle_Collision") { layer = tilemap.gameObject.layer };
            socle.transform.SetParent(go.transform, false);
            var box = socle.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.72f, 0.36f);
            box.offset = new Vector2(0f, 0.18f);

            // Trigger d'interaction [E] + texte administratif sec du Consignat (LORE.md §6 & §12B)
            var trigger = go.AddComponent<CircleCollider2D>();
            trigger.isTrigger = true;
            trigger.radius = 2.4f;

            var dial = go.AddComponent<NpcDialogue>();
            dial.npcName = "PLAQUE DU CONSIGNAT";
            dial.interactionRadius = 2.4f;
            dial.talkKey = Key.E;
            dial.autoStart = false;
            dial.entreeCarnet = "plaque_consignat";
            dial.lines = new[]
            {
                "CONSIGNAT — RELEVE DE SURFACE VERNE-04.",
                "AFFLEUREMENT CATALOGUE. SPECIMENS D'EPREUVE : SLIME (8), CHOMP (12).",
                "NE PAS EXCAVER. NE PAS NOMMER HORS REGISTRE."
            };

            EditorUtility.SetDirty(go);
            return $"Plaque du Consignat posee en ({pos.x:F1}, {pos.y:F1}).";
        }
    }
}
