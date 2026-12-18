using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Phase 5b : harmonise chirurgicalement Assets/Scenes/Tuto.unity sans toucher au lore canon
    /// ni aux 7 PNJ du hameau de la Verne :
    ///  - renomme la racine monde "Canvas" en "Monde_Tuto" (supprime le doublon avec le Canvas HUD),
    ///  - assigne directement le shader PostFX (anti-stripping WebGL),
    ///  - ajoute JuiceCombat (hitstop, flash blanc, degats flottants, SFX),
    ///  - met a niveau les visuels Hero et Mobs vers le pack 52 degres 128 PPU,
    ///  - place Portail_Vers_Village relie a BossManager.portailVictoire (fondu noir + conservation XP/PV -> Village).
    /// </summary>
    public static class HarmoniserTuto
    {
        public const string SCENE_TUTO = "Assets/Scenes/Tuto.unity";

        [MenuItem("Caution Anomaly/76. Harmoniser Tuto.unity (52° + Portail Village)")]
        public static void MenuHarmoniser()
        {
            Debug.Log("[HarmoniserTuto] " + Appliquer());
        }

        public static void BatchHarmoniser()
        {
            Debug.Log("[HarmoniserTuto] === Harmonisation Tuto.unity ===");
            Debug.Log("[HarmoniserTuto] " + Appliquer());
        }

        public static string Appliquer()
        {
            EditorSceneManager.OpenScene(SCENE_TUTO, OpenSceneMode.Single);
            var scene = SceneManager.GetActiveScene();
            int modifs = 0;

            // 1. Renommer l'objet racine monde "Canvas" (celui qui contient la carte/Grid, pas le Canvas ScreenSpaceOverlay)
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "Canvas")
                {
                    var cv = root.GetComponent<Canvas>();
                    bool estMonde = (cv == null) || (cv.renderMode != RenderMode.ScreenSpaceOverlay) || (root.GetComponentInChildren<Grid>(true) != null);
                    if (estMonde)
                    {
                        root.name = "Monde_Tuto";
                        modifs++;
                    }
                }
            }

            // 2. Camera + PostFX direct shader ref
            var cam = Object.FindAnyObjectByType<Camera>();
            if (cam != null)
            {
                var pfx = cam.GetComponent<PostFX>();
                if (pfx != null)
                {
                    pfx.postFxShader = Shader.Find("CautionAnomaly/PostFX");
                    EditorUtility.SetDirty(pfx);
                    modifs++;
                }
            }

            // 3. JuiceCombat
            if (Object.FindAnyObjectByType<JuiceCombat>() == null)
            {
                var gm = GameObject.Find("GameManager");
                if (gm == null) gm = new GameObject("JuiceCombat_Manager");
                gm.AddComponent<JuiceCombat>();
                modifs++;
            }

            // 4. Mettre a niveau le visuel du Player vers Hero 52° 128 PPU
            var acHero = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ConstruirePrefabsEtUi.DOSSIER_ANIM + "/AC_Hero_52.controller");
            var spHero = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_PERSOS + "/Hero/hero_bas_1.png");
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null && acHero != null && spHero != null)
            {
                var anim = player.GetComponent<Animator>();
                if (anim != null) anim.runtimeAnimatorController = acHero;
                var sr = player.GetComponent<SpriteRenderer>();
                if (sr != null) sr.sprite = spHero;
                EditorUtility.SetDirty(player);
                modifs++;
            }

            // 5. Mettre a niveau tous les mobs (Slime, Chomp et Boss) vers le pack 52° 128 PPU
            var acSlime = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ConstruirePrefabsEtUi.DOSSIER_ANIM + "/AC_Slime_52.controller");
            var acBossSlime = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ConstruirePrefabsEtUi.DOSSIER_ANIM + "/AC_Boss_Slime_52.controller");
            var acChomp = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ConstruirePrefabsEtUi.DOSSIER_ANIM + "/AC_Chomp_52.controller");
            var acBossChomp = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ConstruirePrefabsEtUi.DOSSIER_ANIM + "/AC_Boss_Chomp_52.controller");
            var spSlime = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_PERSOS + "/Ennemis/slime_1.png");
            var spBossSlime = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_PERSOS + "/Ennemis/boss_slime.png");
            var spChomp = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_PERSOS + "/Ennemis/chomp_1.png");
            var spBossChomp = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_PERSOS + "/Ennemis/boss_chomp.png");

            int mobsUpgrades = 0;
            foreach (var mh in Object.FindObjectsByType<MobHealth>(FindObjectsInactive.Include))
            {
                bool estChomp = mh.GetComponent<MobChomp>() != null;
                bool estBoss = mh.maxHealth >= 250f || mh.name.ToLowerInvariant().Contains("boss");
                var anim = mh.GetComponent<Animator>();
                var sr = mh.GetComponent<SpriteRenderer>();
                if (estChomp)
                {
                    if (anim != null) anim.runtimeAnimatorController = estBoss ? acBossChomp : acChomp;
                    if (sr != null) sr.sprite = estBoss ? spBossChomp : spChomp;
                }
                else
                {
                    if (anim != null) anim.runtimeAnimatorController = estBoss ? acBossSlime : acSlime;
                    if (sr != null) sr.sprite = estBoss ? spBossSlime : spSlime;
                }
                EditorUtility.SetDirty(mh.gameObject);
                mobsUpgrades++;
            }

            // 6. Ajouter ou mettre a jour le portail de victoire vers Village.unity
            var bossMgr = Object.FindAnyObjectByType<BossManager>();
            if (bossMgr != null)
            {
                var ancien = GameObject.Find("Portail_Vers_Village");
                if (ancien != null) Object.DestroyImmediate(ancien);

                // Calcule le centre de l'arene boss (ou position du BossManager en repli)
                Vector3 posPortail = bossMgr.transform.position + new Vector3(0f, 5f, 0f);
                if (bossMgr.bosses != null && bossMgr.bosses.Length > 0)
                {
                    Vector3 somme = Vector3.zero;
                    int valides = 0;
                    foreach (var b in bossMgr.bosses)
                    {
                        if (b != null) { somme += b.transform.position; valides++; }
                    }
                    if (valides > 0)
                        posPortail = (somme / valides) + new Vector3(0f, 3.8f, 0f);
                }
                posPortail.z = 0f;

                var portail = new GameObject("Portail_Vers_Village");
                portail.transform.position = posPortail;

                var srP = portail.AddComponent<SpriteRenderer>();
                srP.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_PERSOS + "/ForetPourpre/borne_rappel_52.png");
                srP.sortingLayerName = "Props";
                srP.sortingOrder = 2;
                srP.spriteSortPoint = SpriteSortPoint.Pivot;

                var colP = portail.AddComponent<BoxCollider2D>();
                colP.isTrigger = true;
                colP.size = new Vector2(2.6f, 2.2f);
                colP.offset = new Vector2(0f, 0.8f);

                var scriptP = portail.AddComponent<PortailScene>();
                scriptP.sceneDestination = "Village";
                scriptP.pointApparition = "Sud";
                scriptP.conserverProgression = true;
                scriptP.demanderToucheE = true;
                scriptP.libelleDestination = "REJOINDRE LE BOURG";

                // Halo dore discret sur la borne de passage
                var matHalo = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Village60/Mat_HaloAdditif.mat");
                var spBlanc = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_UI + "/ui_blanc.png");
                if (matHalo != null && spBlanc != null)
                {
                    var halo = new GameObject("Halo_Portail");
                    halo.transform.SetParent(portail.transform, false);
                    halo.transform.localPosition = new Vector3(0f, 1.0f, 0f);
                    halo.transform.localScale = new Vector3(2.8f, 2.8f, 1f);
                    var srH = halo.AddComponent<SpriteRenderer>();
                    srH.sprite = spBlanc;
                    srH.sharedMaterial = matHalo;
                    srH.color = new Color(0.45f, 0.95f, 0.90f, 0.85f);
                    srH.sortingLayerName = "Props";
                    srH.sortingOrder = 5;
                }

                portail.SetActive(false); // S'active automatiquement a la victoire contre les boss !
                bossMgr.portailVictoire = portail;
                EditorUtility.SetDirty(bossMgr);
                modifs++;
            }

            // 7. Assurer EventSystem moderne (InputSystemUIInputModule)
            ConstruirePrefabsEtUi.AssurerEventSystem();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"Tuto.unity harmonise ({modifs} blocs majeurs, {mobsUpgrades} mobs mis a niveau 52°, Portail_Vers_Village cable).";
        }
    }
}
