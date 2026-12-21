using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Cainos.PixelArtTopDown_Basic;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Phase 3 : importe le pack Personnages52 + Portraits + UI, genere les textures 9-slice
    /// style Moonlighter, cree les AnimatorControllers 52 degres et sauvegarde les prefabs
    /// canoniques (Hero_52, Slime_52, Chomp_52, Boss_Slime_52, Boss_Chomp_52, HUD_Jeu).
    /// </summary>
    public static class ConstruirePrefabsEtUi
    {
        public const string DOSSIER_PERSOS = "Assets/Art/Personnages52";
        public const string DOSSIER_UI = "Assets/Art/UI";
        public const string DOSSIER_ANIM = "Assets/Animation/Persos52";
        public const string DOSSIER_PREFAB = "Assets/Prefab";
        public const float PPU = 128f;

        // Palette UI Moonlighter x Caution Anomaly
        static readonly Color COL_BOIS_FOND = new Color(0.11f, 0.08f, 0.07f, 0.94f);
        static readonly Color COL_BOIS_CLAIR = new Color(0.19f, 0.14f, 0.11f, 0.96f);
        static readonly Color COL_OR_BORD = new Color(0.84f, 0.66f, 0.30f, 1f);
        static readonly Color COL_IVOIRE = new Color(0.98f, 0.94f, 0.85f, 1f);
        static readonly Color COL_MIEL = new Color(0.88f, 0.76f, 0.48f, 1f);
        static readonly Color COL_VIE_FOND = new Color(0.24f, 0.08f, 0.10f, 1f);
        static readonly Color COL_XP_FOND = new Color(0.16f, 0.12f, 0.08f, 1f);
        static readonly Color COL_XP_FILL = new Color(0.90f, 0.70f, 0.24f, 1f);
        static readonly Color COL_BOUTON_NORMAL = new Color(0.22f, 0.16f, 0.12f, 1f);
        static readonly Color COL_BOUTON_SURVOL = new Color(0.34f, 0.24f, 0.16f, 1f);
        static readonly Color COL_BOUTON_PRESSE = new Color(0.15f, 0.10f, 0.08f, 1f);

        [MenuItem("Caution Anomaly/70. Construire Prefabs 52° et HUD Moonlighter")]
        public static void MenuConstruireTout()
        {
            Debug.Log("[Prefabs52] " + ConstruireTout());
        }

        public static void BatchConstruireTout()
        {
            Debug.Log("[Prefabs52] === Debut construction Phase 3 ===");
            string res = ConstruireTout();
            Debug.Log("[Prefabs52] " + res);
            Debug.Log("[Prefabs52] === Phase 3 terminee ===");
        }

        public static string ConstruireTout()
        {
            Directory.CreateDirectory(DOSSIER_UI);
            Directory.CreateDirectory(DOSSIER_ANIM);
            Directory.CreateDirectory(DOSSIER_PREFAB);

            GenererTexturesUiMoonlighter();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var manifest = ImporterAssetsPersosEtUi();

            var acHero = ConstruireAnimatorHero();
            var acSlime = ConstruireAnimatorMob("Slime_52", "Ennemis/slime_1.png", "Ennemis/slime_2.png");
            var acBossSlime = ConstruireAnimatorMob("Boss_Slime_52", "Ennemis/boss_slime.png", "Ennemis/boss_slime.png");
            var acChomp = ConstruireAnimatorMob("Chomp_52", "Ennemis/chomp_1.png", "Ennemis/chomp_2.png");
            var acBossChomp = ConstruireAnimatorMob("Boss_Chomp_52", "Ennemis/boss_chomp.png", "Ennemis/boss_chomp.png");

            ConstruirePrefabHero(acHero);
            ConstruirePrefabMob("Slime_52", "Ennemis/slime_1.png", "Ombres/slime_1_shadow.png", acSlime,
                estChomp: false, estBoss: false, pv: 75f, xp: 25, vitesse: 3, degats: 10f, rayon: 0.34f, barreY: 1.05f);
            ConstruirePrefabMob("Chomp_52", "Ennemis/chomp_1.png", "Ombres/chomp_1_shadow.png", acChomp,
                estChomp: true, estBoss: false, pv: 105f, xp: 35, vitesse: 4, degats: 14f, rayon: 0.40f, barreY: 1.18f);
            ConstruirePrefabMob("Boss_Slime_52", "Ennemis/boss_slime.png", "Ombres/boss_slime_shadow.png", acBossSlime,
                estChomp: false, estBoss: true, pv: 360f, xp: 140, vitesse: 3, degats: 18f, rayon: 0.72f, barreY: 2.10f);
            ConstruirePrefabMob("Boss_Chomp_52", "Ennemis/boss_chomp.png", "Ombres/boss_chomp_shadow.png", acBossChomp,
                estChomp: true, estBoss: true, pv: 420f, xp: 160, vitesse: 4, degats: 22f, rayon: 0.78f, barreY: 2.25f);

            ConstruirePrefabHud();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            return $"OK : {manifest.Count} sprites 52°, 5 AnimatorControllers, 6 prefabs (Hero_52, Slime_52, Chomp_52, Boss_Slime_52, Boss_Chomp_52, HUD_Jeu).";
        }

        // =========================================================================
        // 1. IMPORTATION DES SPRITES 52°, PORTRAITS ET MENU
        // =========================================================================

        static Dictionary<string, (string spriteRel, Vector2 spPiv, string shRel, Vector2 shPiv)> LireManifestPersos()
        {
            string path = DOSSIER_PERSOS + "/pivots_persos52.json";
            if (!File.Exists(path))
                throw new InvalidOperationException("Manifest absent : " + path);
            string json = File.ReadAllText(path);
            var res = new Dictionary<string, (string, Vector2, string, Vector2)>();
            var matches = Regex.Matches(
                json,
                "\"([a-z0-9_]+)\"\\s*:\\s*\\{\\s*\"sprite_rel\"\\s*:\\s*\"([^\"]+)\"\\s*,\\s*\"sprite_pivot\"\\s*:\\s*\\[\\s*([-0-9.]+)\\s*,\\s*([-0-9.]+)\\s*\\]\\s*,\\s*\"shadow_rel\"\\s*:\\s*\"([^\"]+)\"\\s*,\\s*\"shadow_pivot\"\\s*:\\s*\\[\\s*([-0-9.]+)\\s*,\\s*([-0-9.]+)\\s*\\]",
                RegexOptions.Singleline);
            var ci = CultureInfo.InvariantCulture;
            foreach (Match m in matches)
            {
                res[m.Groups[1].Value] = (
                    m.Groups[2].Value,
                    new Vector2(float.Parse(m.Groups[3].Value, ci), float.Parse(m.Groups[4].Value, ci)),
                    m.Groups[5].Value,
                    new Vector2(float.Parse(m.Groups[6].Value, ci), float.Parse(m.Groups[7].Value, ci))
                );
            }
            return res;
        }

        public static Dictionary<string, (string spriteRel, Vector2 spPiv, string shRel, Vector2 shPiv)> ImporterAssetsPersosEtUi()
        {
            var manifest = LireManifestPersos();
            var ombresVues = new HashSet<string>();

            foreach (var kv in manifest)
            {
                ConfigurerSprite(DOSSIER_PERSOS + "/" + kv.Value.spriteRel, kv.Value.spPiv, FilterMode.Point, PPU);
                string shPath = DOSSIER_PERSOS + "/" + kv.Value.shRel;
                if (ombresVues.Add(shPath) && File.Exists(shPath))
                    ConfigurerSprite(shPath, kv.Value.shPiv, FilterMode.Bilinear, PPU);
            }

            // Portraits HD (256x256)
            string dossierPortraits = DOSSIER_UI + "/Portraits";
            if (Directory.Exists(dossierPortraits))
            {
                foreach (string f in Directory.GetFiles(dossierPortraits, "portrait_*.png"))
                {
                    string assetPath = f.Replace("\\", "/");
                    ConfigurerSprite(assetPath, new Vector2(0.5f, 0.5f), FilterMode.Point, PPU);
                }
            }

            // Fond Menu Principal 1280x720
            string menuBg = DOSSIER_UI + "/menu_fond_village.png";
            if (File.Exists(menuBg))
                ConfigurerSprite(menuBg, new Vector2(0.5f, 0.5f), FilterMode.Point, 100f);

            // Textures UI 9-slice & arc de coup d'epee
            ConfigurerSprite9Slice(DOSSIER_UI + "/ui_panneau_bois.png", new Vector4(10, 10, 10, 10));
            ConfigurerSprite9Slice(DOSSIER_UI + "/ui_bouton_or.png", new Vector4(8, 8, 8, 8));
            ConfigurerSprite9Slice(DOSSIER_UI + "/ui_barre_cadre.png", new Vector4(4, 4, 4, 4));
            ConfigurerSprite(DOSSIER_UI + "/ui_slash_arc.png", new Vector2(0.5f, 0.5f), FilterMode.Point, PPU);
            ConfigurerSprite(DOSSIER_UI + "/ui_blanc.png", new Vector2(0.5f, 0.5f), FilterMode.Point, 100f);

            return manifest;
        }

        static void ConfigurerSprite(string chemin, Vector2 pivot, FilterMode filtre, float ppu)
        {
            var imp = AssetImporter.GetAtPath(chemin) as TextureImporter;
            if (imp == null) return;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu;
            imp.filterMode = filtre;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.maxTextureSize = 2048;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;

            var st = new TextureImporterSettings();
            imp.ReadTextureSettings(st);
            st.spriteMeshType = SpriteMeshType.FullRect;
            st.spriteAlignment = (int)SpriteAlignment.Custom;
            st.spritePivot = pivot;
            imp.SetTextureSettings(st);
            imp.SaveAndReimport();
        }

        static void ConfigurerSprite9Slice(string chemin, Vector4 border)
        {
            var imp = AssetImporter.GetAtPath(chemin) as TextureImporter;
            if (imp == null) return;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 100f;
            imp.spriteBorder = border;
            imp.filterMode = FilterMode.Point;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.alphaIsTransparency = true;
            imp.SaveAndReimport();
        }

        // =========================================================================
        // 2. TEXTURES UI 9-SLICE ARTISANALES STYLE MOONLIGHTER + SLASH EPEE
        // =========================================================================

        static void GenererTexturesUiMoonlighter()
        {
            // Panneau bois sombre + double liseré or antique + coins ciselés (32x32, 9-slice 10px)
            EcrireCadre9Slice(DOSSIER_UI + "/ui_panneau_bois.png", 32,
                fond: new Color32(28, 20, 18, 240),
                bordExt: new Color32(16, 11, 10, 255),
                bordOr: new Color32(214, 168, 76, 255),
                bordOrOmbre: new Color32(138, 100, 40, 255),
                refletHaut: new Color32(50, 36, 30, 245));

            // Bouton bois chaud + bord or (28x28, 9-slice 8px)
            EcrireCadre9Slice(DOSSIER_UI + "/ui_bouton_or.png", 28,
                fond: new Color32(238, 224, 200, 255), // Blanc/creme pour tint propre via Button.colors !
                bordExt: new Color32(42, 28, 22, 255),
                bordOr: new Color32(232, 188, 96, 255),
                bordOrOmbre: new Color32(158, 118, 52, 255),
                refletHaut: new Color32(252, 244, 224, 255));

            // Cadre fin de barre HP/XP (16x16, 9-slice 4px)
            EcrireCadre9Slice(DOSSIER_UI + "/ui_barre_cadre.png", 16,
                fond: new Color32(255, 255, 255, 255),
                bordExt: new Color32(20, 14, 12, 255),
                bordOr: new Color32(198, 152, 68, 255),
                bordOrOmbre: new Color32(110, 80, 34, 255),
                refletHaut: new Color32(255, 255, 255, 255));

            // Carreau blanc 4x4 (pour fills de sliders sans dependre d'un sprite built-in fragile)
            var tBlanc = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var bl = new Color32[16];
            for (int i = 0; i < bl.Length; i++) bl[i] = new Color32(255, 255, 255, 255);
            tBlanc.SetPixels32(bl);
            tBlanc.Apply();
            File.WriteAllBytes(DOSSIER_UI + "/ui_blanc.png", tBlanc.EncodeToPNG());
            Object.DestroyImmediate(tBlanc);

            // Croissant lumineux d'attaque epee 128x128 (or-ivoire net pixel-art)
            int sz = 128;
            var tSlash = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            var spx = new Color32[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float ny = (y + 0.5f) / sz * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x + 0.5f) / sz * 2f - 1f;
                    // Croissant orienté vers +X (droite) : rayon extérieur 0.90, trou décalé vers -X
                    float rOut = Mathf.Sqrt(nx * nx + ny * ny);
                    float rIn = Mathf.Sqrt((nx + 0.28f) * (nx + 0.28f) + ny * ny);
                    float ang = Mathf.Atan2(ny, nx); // -pi..pi
                    bool dansArc = rOut <= 0.92f && rIn >= 0.66f && Mathf.Abs(ang) < 1.38f;
                    if (!dansArc)
                    {
                        spx[y * sz + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }
                    float tAng = 1f - Mathf.Clamp01(Mathf.Abs(ang) / 1.38f);
                    float tRad = Mathf.Clamp01((rOut - 0.62f) / 0.30f);
                    float intensite = Mathf.Clamp01(tAng * 1.3f) * (0.45f + 0.55f * tRad);
                    byte r = (byte)Mathf.RoundToInt(Mathf.Lerp(248f, 255f, tRad));
                    byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(196f, 248f, tRad));
                    byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(96f, 220f, tRad));
                    byte a = (byte)Mathf.RoundToInt(intensite * 235f);
                    spx[y * sz + x] = new Color32(r, g, b, a);
                }
            }
            tSlash.SetPixels32(spx);
            tSlash.Apply();
            File.WriteAllBytes(DOSSIER_UI + "/ui_slash_arc.png", tSlash.EncodeToPNG());
            Object.DestroyImmediate(tSlash);
        }

        static void EcrireCadre9Slice(string chemin, int s, Color32 fond, Color32 bordExt, Color32 bordOr, Color32 bordOrOmbre, Color32 refletHaut)
        {
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    int dx = Mathf.Min(x, s - 1 - x);
                    int dy = Mathf.Min(y, s - 1 - y);
                    int d = Mathf.Min(dx, dy);

                    // Coins arrondis pixel art (1 px coupe)
                    if (dx == 0 && dy == 0)
                    {
                        px[y * s + x] = new Color32(0, 0, 0, 0);
                    }
                    else if (d == 0 || (dx == 1 && dy == 1))
                    {
                        px[y * s + x] = bordExt;
                    }
                    else if (d == 1 || d == 2)
                    {
                        bool estHautGauche = (y >= s - 3) || (x <= 2);
                        px[y * s + x] = estHautGauche ? bordOr : bordOrOmbre;
                    }
                    else if (d == 3)
                    {
                        px[y * s + x] = bordExt;
                    }
                    else
                    {
                        px[y * s + x] = (y == s - 5) ? refletHaut : fond;
                    }
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(chemin, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        // =========================================================================
        // 3. ANIMATION CLIPS & ANIMATOR CONTROLLERS 52°
        // =========================================================================

        static Sprite ChargerSprite(string chemin)
        {
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(chemin);
            if (sp == null) throw new InvalidOperationException("Sprite introuvable : " + chemin);
            return sp;
        }

        static AnimationClip CreerClipSprites(string cheminAsset, Sprite[] frames, float fps, bool boucle)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(cheminAsset) != null)
                AssetDatabase.DeleteAsset(cheminAsset);

            var clip = new AnimationClip { frameRate = fps };
            var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
            var keys = new ObjectReferenceKeyframe[frames.Length + (boucle ? 1 : 0)];
            for (int i = 0; i < frames.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = frames[i] };
            }
            if (boucle)
            {
                keys[frames.Length] = new ObjectReferenceKeyframe { time = frames.Length / fps, value = frames[0] };
            }
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = boucle;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            AssetDatabase.CreateAsset(clip, cheminAsset);
            return clip;
        }

        static AnimationClip CreerClipMortMob(string cheminAsset, Sprite frame)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(cheminAsset) != null)
                AssetDatabase.DeleteAsset(cheminAsset);

            var clip = new AnimationClip { frameRate = 12f };
            var spBind = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
            AnimationUtility.SetObjectReferenceCurve(clip, spBind, new[]
            {
                new ObjectReferenceKeyframe { time = 0f, value = frame }
            });
            clip.SetCurve("", typeof(SpriteRenderer), "m_Color.a", AnimationCurve.Linear(0f, 0.85f, 0.25f, 0.22f));
            clip.SetCurve("", typeof(Transform), "localScale.y", AnimationCurve.Linear(0f, 1f, 0.25f, 0.45f));

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.CreateAsset(clip, cheminAsset);
            return clip;
        }

        static AnimatorController ConstruireAnimatorHero()
        {
            string ctrlPath = DOSSIER_ANIM + "/AC_Hero_52.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
                AssetDatabase.DeleteAsset(ctrlPath);

            var spBas1 = ChargerSprite(DOSSIER_PERSOS + "/Hero/hero_bas_1.png");
            var spBas2 = ChargerSprite(DOSSIER_PERSOS + "/Hero/hero_bas_2.png");
            var spHaut1 = ChargerSprite(DOSSIER_PERSOS + "/Hero/hero_haut_1.png");
            var spHaut2 = ChargerSprite(DOSSIER_PERSOS + "/Hero/hero_haut_2.png");
            var spDroite1 = ChargerSprite(DOSSIER_PERSOS + "/Hero/hero_droite_1.png");
            var spDroite2 = ChargerSprite(DOSSIER_PERSOS + "/Hero/hero_droite_2.png");
            var spGauche1 = ChargerSprite(DOSSIER_PERSOS + "/Hero/hero_gauche_1.png");
            var spGauche2 = ChargerSprite(DOSSIER_PERSOS + "/Hero/hero_gauche_2.png");
            var spAtk = ChargerSprite(DOSSIER_PERSOS + "/Hero/hero_attaque.png");
            var spDodge = ChargerSprite(DOSSIER_PERSOS + "/Hero/hero_esquive.png");
            var spMort = ChargerSprite(DOSSIER_PERSOS + "/Hero/hero_mort.png");

            var cIdleBas = CreerClipSprites(DOSSIER_ANIM + "/hero_idle_bas.anim", new[] { spBas1 }, 4f, true);
            var cIdleHaut = CreerClipSprites(DOSSIER_ANIM + "/hero_idle_haut.anim", new[] { spHaut1 }, 4f, true);
            var cIdleDroite = CreerClipSprites(DOSSIER_ANIM + "/hero_idle_droite.anim", new[] { spDroite1 }, 4f, true);
            var cIdleGauche = CreerClipSprites(DOSSIER_ANIM + "/hero_idle_gauche.anim", new[] { spGauche1 }, 4f, true);

            var cWalkBas = CreerClipSprites(DOSSIER_ANIM + "/hero_walk_bas.anim", new[] { spBas1, spBas2 }, 6f, true);
            var cWalkHaut = CreerClipSprites(DOSSIER_ANIM + "/hero_walk_haut.anim", new[] { spHaut1, spHaut2 }, 6f, true);
            var cWalkDroite = CreerClipSprites(DOSSIER_ANIM + "/hero_walk_droite.anim", new[] { spDroite1, spDroite2 }, 6f, true);
            var cWalkGauche = CreerClipSprites(DOSSIER_ANIM + "/hero_walk_gauche.anim", new[] { spGauche1, spGauche2 }, 6f, true);

            var cAtk = CreerClipSprites(DOSSIER_ANIM + "/hero_attack.anim", new[] { spAtk }, 8f, false);
            var cDodge = CreerClipSprites(DOSSIER_ANIM + "/hero_dodge.anim", new[] { spDodge }, 8f, true);
            var cMort = CreerClipSprites(DOSSIER_ANIM + "/hero_die.anim", new[] { spMort }, 4f, false);

            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Horizontal", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Vertical", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsAttack", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsDodge", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Die", AnimatorControllerParameterType.Bool);

            var sm = ctrl.layers[0].stateMachine;

            // BlendTree Idle 4 directions
            var btIdle = new BlendTree
            {
                name = "IdleTree",
                blendType = BlendTreeType.SimpleDirectional2D,
                blendParameter = "Horizontal",
                blendParameterY = "Vertical"
            };
            AssetDatabase.AddObjectToAsset(btIdle, ctrl);
            btIdle.AddChild(cIdleBas, new Vector2(0f, -1f));
            btIdle.AddChild(cIdleHaut, new Vector2(0f, 1f));
            btIdle.AddChild(cIdleDroite, new Vector2(1f, 0f));
            btIdle.AddChild(cIdleGauche, new Vector2(-1f, 0f));
            var stIdle = sm.AddState("Idle");
            stIdle.motion = btIdle;
            sm.defaultState = stIdle;

            // BlendTree Walk 4 directions
            var btWalk = new BlendTree
            {
                name = "WalkTree",
                blendType = BlendTreeType.SimpleDirectional2D,
                blendParameter = "Horizontal",
                blendParameterY = "Vertical"
            };
            AssetDatabase.AddObjectToAsset(btWalk, ctrl);
            btWalk.AddChild(cWalkBas, new Vector2(0f, -1f));
            btWalk.AddChild(cWalkHaut, new Vector2(0f, 1f));
            btWalk.AddChild(cWalkDroite, new Vector2(1f, 0f));
            btWalk.AddChild(cWalkGauche, new Vector2(-1f, 0f));
            var stWalk = sm.AddState("Walk");
            stWalk.motion = btWalk;

            var stAtk = sm.AddState("Attack"); stAtk.motion = cAtk;
            var stDodge = sm.AddState("Dodge"); stDodge.motion = cDodge;
            var stDie = sm.AddState("Die"); stDie.motion = cMort;

            // Transitions instantanees (pixel art net sans crossfade)
            var tIdleWalk = stIdle.AddTransition(stWalk);
            tIdleWalk.hasExitTime = false; tIdleWalk.duration = 0f;
            tIdleWalk.AddCondition(AnimatorConditionMode.If, 0, "IsMoving");

            var tWalkIdle = stWalk.AddTransition(stIdle);
            tWalkIdle.hasExitTime = false; tWalkIdle.duration = 0f;
            tWalkIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "IsMoving");

            var tAnyAtk = sm.AddAnyStateTransition(stAtk);
            tAnyAtk.hasExitTime = false; tAnyAtk.duration = 0f; tAnyAtk.canTransitionToSelf = false;
            tAnyAtk.AddCondition(AnimatorConditionMode.If, 0, "IsAttack");
            tAnyAtk.AddCondition(AnimatorConditionMode.IfNot, 0, "Die");
            var tAtkIdle = stAtk.AddTransition(stIdle);
            tAtkIdle.hasExitTime = false; tAtkIdle.duration = 0f;
            tAtkIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "IsAttack");

            var tAnyDodge = sm.AddAnyStateTransition(stDodge);
            tAnyDodge.hasExitTime = false; tAnyDodge.duration = 0f; tAnyDodge.canTransitionToSelf = false;
            tAnyDodge.AddCondition(AnimatorConditionMode.If, 0, "IsDodge");
            tAnyDodge.AddCondition(AnimatorConditionMode.IfNot, 0, "Die");
            var tDodgeIdle = stDodge.AddTransition(stIdle);
            tDodgeIdle.hasExitTime = false; tDodgeIdle.duration = 0f;
            tDodgeIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "IsDodge");

            var tAnyDie = sm.AddAnyStateTransition(stDie);
            tAnyDie.hasExitTime = false; tAnyDie.duration = 0f; tAnyDie.canTransitionToSelf = false;
            tAnyDie.AddCondition(AnimatorConditionMode.If, 0, "Die");
            var tDieIdle = stDie.AddTransition(stIdle);
            tDieIdle.hasExitTime = false; tDieIdle.duration = 0f;
            tDieIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "Die");

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static AnimatorController ConstruireAnimatorMob(string nom, string rel1, string rel2)
        {
            string ctrlPath = DOSSIER_ANIM + "/AC_" + nom + ".controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
                AssetDatabase.DeleteAsset(ctrlPath);

            var sp1 = ChargerSprite(DOSSIER_PERSOS + "/" + rel1);
            var sp2 = ChargerSprite(DOSSIER_PERSOS + "/" + rel2);

            var cIdle = CreerClipSprites(DOSSIER_ANIM + "/" + nom + "_idle.anim", new[] { sp1 }, 4f, true);
            var cMove = CreerClipSprites(DOSSIER_ANIM + "/" + nom + "_move.anim", new[] { sp1, sp2 }, 5f, true);
            var cDead = CreerClipMortMob(DOSSIER_ANIM + "/" + nom + "_dead.anim", sp1);

            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Horizontal", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Vertical", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsDead", AnimatorControllerParameterType.Bool);

            var sm = ctrl.layers[0].stateMachine;
            var stIdle = sm.AddState("Idle"); stIdle.motion = cIdle; sm.defaultState = stIdle;
            var stMove = sm.AddState("Move"); stMove.motion = cMove;
            var stDead = sm.AddState("Dead"); stDead.motion = cDead;

            var tIM = stIdle.AddTransition(stMove);
            tIM.hasExitTime = false; tIM.duration = 0f;
            tIM.AddCondition(AnimatorConditionMode.If, 0, "IsMoving");

            var tMI = stMove.AddTransition(stIdle);
            tMI.hasExitTime = false; tMI.duration = 0f;
            tMI.AddCondition(AnimatorConditionMode.IfNot, 0, "IsMoving");

            var tAD = sm.AddAnyStateTransition(stDead);
            tAD.hasExitTime = false; tAD.duration = 0f; tAD.canTransitionToSelf = false;
            tAD.AddCondition(AnimatorConditionMode.If, 0, "IsDead");

            var tDI = stDead.AddTransition(stIdle);
            tDI.hasExitTime = false; tDI.duration = 0f;
            tDI.AddCondition(AnimatorConditionMode.IfNot, 0, "IsDead");

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        // =========================================================================
        // 4. PREFABS HERO_52 ET ENNEMIS 52° (SORTING LAYER "Props" POUR Y-SORT !)
        // =========================================================================

        static void ConstruirePrefabHero(AnimatorController acHero)
        {
            var root = new GameObject("Hero_52");
            root.tag = "Player";
            int layerPlayer = LayerMask.NameToLayer("Player");
            if (layerPlayer >= 0) root.layer = layerPlayer;

            var sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = ChargerSprite(DOSSIER_PERSOS + "/Hero/hero_bas_1.png");
            // CRITIQUE : SortingLayer "Props" (order 0, Pivot aux pieds) pour passer DERRIERE les toits et arbres du Village !
            sr.sortingLayerName = "Props";
            sr.sortingOrder = 0;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;

            var anim = root.AddComponent<Animator>();
            anim.runtimeAnimatorController = acHero;

            var rb = root.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            var col = root.AddComponent<CapsuleCollider2D>();
            col.direction = CapsuleDirection2D.Horizontal;
            col.size = new Vector2(0.56f, 0.34f);
            col.offset = new Vector2(0f, 0.14f);

            // Ombre 3D Blender bas-droite + contact AO aux pieds
            var ombreGo = new GameObject("Ombre");
            ombreGo.transform.SetParent(root.transform, false);
            var srOmbre = ombreGo.AddComponent<SpriteRenderer>();
            srOmbre.sprite = ChargerSprite(DOSSIER_PERSOS + "/Ombres/hero_bas_1_shadow.png");
            srOmbre.sortingLayerName = "Ombre_Sol";
            srOmbre.sortingOrder = 1;
            srOmbre.spriteSortPoint = SpriteSortPoint.Pivot;

            var spAo = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Village60/Ombre_Contact_AO.png");
            if (spAo != null)
            {
                var aoGo = new GameObject("ContactAO");
                aoGo.transform.SetParent(root.transform, false);
                aoGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
                aoGo.transform.localScale = new Vector3(0.76f, 0.42f, 1f);
                var srAo = aoGo.AddComponent<SpriteRenderer>();
                srAo.sprite = spAo;
                srAo.sortingLayerName = "Ombre_Sol";
                srAo.sortingOrder = 2;
            }

            // Zone d'attaque orientee vers la souris + arc lumineux de taille
            var atkGo = new GameObject("attackArea");
            atkGo.transform.SetParent(root.transform, false);
            atkGo.transform.localPosition = new Vector3(0f, 0.36f, 0f);
            var atkCol = atkGo.AddComponent<BoxCollider2D>();
            atkCol.isTrigger = true;
            atkCol.offset = new Vector2(0.78f, 0f);
            atkCol.size = new Vector2(1.18f, 0.96f);
            var atkArea = atkGo.AddComponent<AttackArea>();
            atkArea.damage = 25f;

            var slashGo = new GameObject("SlashVisual");
            slashGo.transform.SetParent(atkGo.transform, false);
            slashGo.transform.localPosition = new Vector3(0.78f, 0f, 0f);
            slashGo.transform.localScale = new Vector3(1.15f, 1.15f, 1f);
            var srSlash = slashGo.AddComponent<SpriteRenderer>();
            srSlash.sprite = ChargerSprite(DOSSIER_UI + "/ui_slash_arc.png");
            srSlash.sortingLayerName = "Props";
            srSlash.sortingOrder = 8;
            atkGo.SetActive(false);

            // Scripts gameplay joueur
            var move = root.AddComponent<PlayerMovement>();
            move.speed = 5.4f;
            move.initialSpeed = 5.4f;
            move.rb = rb;
            move.animator = anim;
            move.dodgeDuration = 0.34f;
            move.dodgeCooldown = 0.72f;
            move.bounceCooldown = 0.85f;
            move.bounceDuration = 0.25f;

            var orient = root.AddComponent<OrientationSouris>();
            orient.animator = anim;

            var pAtk = root.AddComponent<PlayerAttack>();
            pAtk.initialTimeAttack = 0.38f;
            pAtk.attackDamage = 25f;
            pAtk.attackArea = atkGo;
            pAtk.animator = anim;
            pAtk.orientationSouris = orient;

            var hp = root.AddComponent<PlayerHealth>();
            hp.maxHealth = 100f;
            hp.currentHealth = 100f;
            hp.PlayerMovementAnimator = anim;
            hp.hitImmunityDuration = 0.76f;

            var lvl = root.AddComponent<PlayerLevel>();
            lvl.startLevel = 1;
            lvl.baseXpToLevel = 100;
            lvl.xpGrowthPerLevel = 50;
            lvl.healthPerLevel = 20f;
            lvl.damagePerLevel = 6f;
            lvl.healOnLevelUp = true;

            PrefabUtility.SaveAsPrefabAsset(root, DOSSIER_PREFAB + "/Hero_52.prefab");
            Object.DestroyImmediate(root);
        }

        static void ConstruirePrefabMob(string nom, string spriteRel, string ombreRel, AnimatorController ac,
            bool estChomp, bool estBoss, float pv, int xp, int vitesse, float degats, float rayon, float barreY)
        {
            var root = new GameObject(nom);
            root.tag = "Mob";
            int layerMob = LayerMask.NameToLayer("Mob");
            if (layerMob >= 0) root.layer = layerMob;

            var sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = ChargerSprite(DOSSIER_PERSOS + "/" + spriteRel);
            sr.sortingLayerName = "Props";
            sr.sortingOrder = 0;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;

            var anim = root.AddComponent<Animator>();
            anim.runtimeAnimatorController = ac;

            var rb = root.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.linearDamping = 4f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            var col = root.AddComponent<CircleCollider2D>();
            col.radius = rayon;
            col.offset = new Vector2(0f, rayon * 0.65f);

            // Ombre 3D bas-droite
            var ombreGo = new GameObject("Ombre");
            ombreGo.transform.SetParent(root.transform, false);
            var srOmbre = ombreGo.AddComponent<SpriteRenderer>();
            srOmbre.sprite = ChargerSprite(DOSSIER_PERSOS + "/" + ombreRel);
            srOmbre.sortingLayerName = "Ombre_Sol";
            srOmbre.sortingOrder = 1;
            srOmbre.spriteSortPoint = SpriteSortPoint.Pivot;

            // Barre de vie WorldSpace (SANS GraphicRaycaster pour ne jamais bloquer les clics d'attaque !)
            var mobBar = CreerBarreVieMobWorldSpace(root.transform, barreY, estBoss);

            var mh = root.AddComponent<MobHealth>();
            mh.maxHealth = pv;
            mh.currentHealth = pv;
            mh.xpReward = xp;
            mh.mobBar = mobBar;
            mh.mobAnimator = anim;
            mh.hitImmunityDuration = 0.26f;

            if (estChomp)
            {
                var ai = root.AddComponent<MobChomp>();
                ai.speed = vitesse;
                ai.initialSpeed = vitesse;
                ai.animator = anim;
                ai.rb = rb;
                ai.bounceCooldown = 1.6f;
                ai.bounceDuration = 0.35f;
                ai.chargeDuration = estBoss ? 1.15f : 0.90f;
                ai.damageCollision = degats;
            }
            else
            {
                var ai = root.AddComponent<MobBasic>();
                ai.speed = vitesse;
                ai.initialSpeed = vitesse;
                ai.animator = anim;
                ai.rb = rb;
                ai.bounceCooldown = 1.5f;
                ai.bounceDuration = 0.35f;
                ai.damageCollision = degats;
            }

            PrefabUtility.SaveAsPrefabAsset(root, DOSSIER_PREFAB + "/" + nom + ".prefab");
            Object.DestroyImmediate(root);
        }

        static MobBar CreerBarreVieMobWorldSpace(Transform parent, float yOffset, bool estBoss)
        {
            var canvasGo = new GameObject("MobBarCanvas");
            canvasGo.transform.SetParent(parent, false);
            canvasGo.transform.localPosition = new Vector3(0f, yOffset, 0f);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingLayerName = "Props";
            canvas.sortingOrder = 25;

            var rt = canvasGo.GetComponent<RectTransform>();
            float larg = estBoss ? 1.85f : 1.05f;
            float haut = estBoss ? 0.22f : 0.14f;
            rt.sizeDelta = new Vector2(larg * 100f, haut * 100f);
            rt.localScale = Vector3.one * 0.01f;

            var spBlanc = ChargerSprite(DOSSIER_UI + "/ui_blanc.png");
            var spCadre = ChargerSprite(DOSSIER_UI + "/ui_barre_cadre.png");

            // Fond sombre
            var bgGo = new GameObject("Fond");
            bgGo.transform.SetParent(canvasGo.transform, false);
            var bgRt = bgGo.AddComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.sprite = spCadre; bgImg.type = Image.Type.Sliced;
            bgImg.color = estBoss ? new Color(0.20f, 0.08f, 0.26f, 0.95f) : new Color(0.14f, 0.08f, 0.08f, 0.92f);
            bgImg.raycastTarget = false;

            // Zone de remplissage
            var fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(canvasGo.transform, false);
            var faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = Vector2.zero; faRt.anchorMax = Vector2.one;
            faRt.offsetMin = new Vector2(3f, 3f); faRt.offsetMax = new Vector2(-3f, -3f);

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(fillArea.transform, false);
            var fillRt = fillGo.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero; fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero; fillRt.offsetMax = Vector2.zero;
            var fillImg = fillGo.AddComponent<Image>();
            fillImg.sprite = spBlanc;
            fillImg.color = estBoss ? new Color(0.76f, 0.26f, 0.94f, 1f) : new Color(0.88f, 0.24f, 0.28f, 1f);
            fillImg.raycastTarget = false;

            var slider = canvasGo.AddComponent<Slider>();
            slider.interactable = false;
            slider.transition = Selectable.Transition.None;
            slider.fillRect = fillRt;
            slider.minValue = 0f;
            slider.maxValue = 100f;
            slider.value = 100f;

            var grad = new Gradient();
            grad.SetKeys(
                estBoss
                    ? new[] { new GradientColorKey(new Color(0.95f, 0.28f, 0.42f), 0f), new GradientColorKey(new Color(0.74f, 0.24f, 0.94f), 1f) }
                    : new[] { new GradientColorKey(new Color(0.92f, 0.22f, 0.20f), 0f), new GradientColorKey(new Color(0.94f, 0.56f, 0.20f), 0.5f), new GradientColorKey(new Color(0.84f, 0.24f, 0.30f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }
            );

            var mb = canvasGo.AddComponent<MobBar>();
            mb.slider = slider;
            mb.Fill = fillImg;
            mb.gradient = grad;
            return mb;
        }

        // =========================================================================
        // 5. PREFAB HUD_JEU (uGUI + TMP STYLE MOONLIGHTER, ZONE SURE 90%)
        // =========================================================================

        public static TMP_FontAsset ChargerPoliceTitre()
        {
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Assets Market/TextMesh Pro/Examples & Extras/Resources/Fonts & Materials/Oswald Bold SDF.asset")
                ?? ChargerPoliceCorps();
        }

        public static TMP_FontAsset ChargerPoliceCorps()
        {
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Assets Market/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset")
                ?? TMP_Settings.defaultFontAsset;
        }

        static void ConstruirePrefabHud()
        {
            var fontTitre = ChargerPoliceTitre();
            var fontCorps = ChargerPoliceCorps();
            var spPanneau = ChargerSprite(DOSSIER_UI + "/ui_panneau_bois.png");
            var spBouton = ChargerSprite(DOSSIER_UI + "/ui_bouton_or.png");
            var spBarreCadre = ChargerSprite(DOSSIER_UI + "/ui_barre_cadre.png");
            var spBlanc = ChargerSprite(DOSSIER_UI + "/ui_blanc.png");
            var spHeroPortrait = AssetDatabase.LoadAssetAtPath<Sprite>(DOSSIER_UI + "/Portraits/portrait_hero.png");
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Musique/MainMixer.mixer");

            var root = new GameObject("HUD_Jeu");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;

            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            root.AddComponent<GraphicRaycaster>();

            // -----------------------------------------------------------------
            // A. WIDGET STATUT JOUEUR HAUT-GAUCHE (zone sure 52px des bords)
            // -----------------------------------------------------------------
            var blocStatut = CreerPanneau("Bloc_Statut_Joueur", root.transform, spPanneau, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(52f, -44f), new Vector2(456f, 132f));

            // Medaillon Portrait Heros
            var cadrePort = CreerPanneau("Medaillon_Hero", blocStatut.transform, spPanneau, Color.white,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(14f, 0f), new Vector2(96f, 96f));
            var imgHero = CreerImage("Portrait_Hero", cadrePort.transform, spHeroPortrait ?? spBlanc, Color.white, false);
            var imgHeroRt = imgHero.rectTransform;
            imgHeroRt.anchorMin = Vector2.zero; imgHeroRt.anchorMax = Vector2.one;
            imgHeroRt.offsetMin = new Vector2(6f, 6f); imgHeroRt.offsetMax = new Vector2(-6f, -6f);
            imgHero.preserveAspect = true;

            // Ligne 1 : Badge Niveau + texte PV
            var txtLvl = CreerTmp("Texte_Niveau", blocStatut.transform, "NV. 1", fontTitre, 24f, COL_OR_BORD, TextAlignmentOptions.Left);
            PosRect(txtLvl.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(118f, -10f), new Vector2(110f, 28f));

            var txtPv = CreerTmp("PointDeVie", blocStatut.transform, "100 / 100", fontCorps, 21f, COL_IVOIRE, TextAlignmentOptions.Right);
            txtPv.fontStyle = FontStyles.Bold;
            PosRect(txtPv.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -12f), new Vector2(180f, 26f));

            // Ligne 2 : Barre de Vie rubis (Slider + PlayerBar)
            var (hpSlider, hpFill) = CreerBarreJauge("Barre_Vie", blocStatut.transform, spBarreCadre, spBlanc,
                COL_VIE_FOND, new Color(0.86f, 0.22f, 0.26f, 1f),
                new Vector2(118f, -42f), new Vector2(320f, 24f));

            var gradVie = new Gradient();
            gradVie.SetKeys(
                new[] {
                    new GradientColorKey(new Color(0.88f, 0.16f, 0.18f), 0f),
                    new GradientColorKey(new Color(0.92f, 0.54f, 0.18f), 0.45f),
                    new GradientColorKey(new Color(0.84f, 0.22f, 0.28f), 1f)
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }
            );
            var playerBar = hpSlider.gameObject.AddComponent<PlayerBar>();
            playerBar.slider = hpSlider;
            playerBar.Fill = hpFill;
            playerBar.gradient = gradVie;
            playerBar.PointDeVie = txtPv.gameObject;
            playerBar.pdvTextTMP = txtPv;

            // Ligne 3 : Etiquette XP + Barre d'Experience or sur piste lisible
            var lblXp = CreerTmp("Label_XP", blocStatut.transform, "XP", fontTitre, 15f, COL_MIEL, TextAlignmentOptions.Left);
            PosRect(lblXp.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(118f, -72f), new Vector2(66f, 18f));

            var (xpSlider, _) = CreerBarreJauge("Barre_XP", blocStatut.transform, spBarreCadre, spBlanc,
                new Color(0.18f, 0.15f, 0.22f, 1f), COL_XP_FILL,
                new Vector2(190f, -74f), new Vector2(248f, 15f), cadreTeinte: new Color(0.96f, 0.86f, 0.64f, 1f));
            xpSlider.value = 0f;

            // Ligne 4 : Indicateur de cooldown d'esquive (HudEsquive)
            var lblEsq = CreerTmp("Label_Esquive", blocStatut.transform, "ESQUIVE", fontTitre, 15f, new Color(0.82f, 0.95f, 0.98f, 1f), TextAlignmentOptions.Left);
            PosRect(lblEsq.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(118f, -97f), new Vector2(68f, 18f));

            var (_, esqFill) = CreerBarreJauge("Jauge_Esquive", blocStatut.transform, spBarreCadre, spBlanc,
                new Color(0.12f, 0.16f, 0.22f, 1f), new Color(0.42f, 0.88f, 0.94f, 1f),
                new Vector2(190f, -99f), new Vector2(248f, 15f), cadreTeinte: new Color(0.76f, 0.92f, 0.98f, 1f), ajouterSlider: false);
            var hudEsq = esqFill.transform.parent.parent.gameObject.AddComponent<HudEsquive>();
            hudEsq.fillRect = esqFill.rectTransform;
            hudEsq.fillImage = esqFill;
            hudEsq.labelTMP = lblEsq;

            // -----------------------------------------------------------------
            // B. RAPPEL DISCRET DES TOUCHES EN BAS A GAUCHE (non bloquant)
            // -----------------------------------------------------------------
            var rappelTouches = CreerPanneau("Rappel_Touches", root.transform, spPanneau, new Color(1f, 1f, 1f, 0.78f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(52f, 32f), new Vector2(720f, 38f));
            var txtTouches = CreerTmp("Texte_Touches", rappelTouches.transform,
                "ZQSD : Bouger   |   Clic : Epee   |   Espace : Esquive   |   E : Interagir   |   Echap : Pause",
                fontCorps, 15f, COL_MIEL, TextAlignmentOptions.Center);
            Etirer(txtTouches.rectTransform, 10f, 4f);

            // -----------------------------------------------------------------
            // C. BANDEAU MESSAGE CENTRAL (MessageDisplay avec CanvasGroup)
            // -----------------------------------------------------------------
            var bandeauMsg = CreerPanneau("Bandeau_Message", root.transform, spPanneau, Color.white,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -64f), new Vector2(760f, 64f));
            var cgMsg = bandeauMsg.AddComponent<CanvasGroup>();
            cgMsg.alpha = 0f;
            cgMsg.blocksRaycasts = false;
            cgMsg.interactable = false;
            var txtMsg = CreerTmp("Texte_Message", bandeauMsg.transform, "", fontTitre, 26f, COL_IVOIRE, TextAlignmentOptions.Center);
            Etirer(txtMsg.rectTransform, 24f, 8f);

            var msgDisplay = root.AddComponent<MessageDisplay>();
            msgDisplay.messageTextTMP = txtMsg;
            msgDisplay.fondGroupe = cgMsg;
            msgDisplay.fadeDuration = 0.45f;

            // -----------------------------------------------------------------
            // D. INVITE D'INTERACTION FLOTTANTE + BOITE DE DIALOGUE MOONLIGHTER
            // -----------------------------------------------------------------
            var inviteRoot = CreerPanneau("Invite_Interaction", root.transform, spPanneau, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 88f), new Vector2(360f, 48f));
            var txtInvite = CreerTmp("Texte_Invite", inviteRoot.transform, "[E] PARLER", fontTitre, 22f, COL_OR_BORD, TextAlignmentOptions.Center);
            Etirer(txtInvite.rectTransform, 16f, 6f);
            inviteRoot.SetActive(false);

            var boiteDial = CreerPanneau("Boite_Dialogue", root.transform, spPanneau, Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 52f), new Vector2(1160f, 236f));

            // Cadre portrait a gauche
            var cadrePortDial = CreerPanneau("Cadre_Portrait", boiteDial.transform, spPanneau, Color.white,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(22f, 0f), new Vector2(190f, 190f));
            var imgPortDial = CreerImage("Image_Portrait", cadrePortDial.transform, spBlanc, Color.white, false);
            Etirer(imgPortDial.rectTransform, 8f, 8f);
            imgPortDial.preserveAspect = true;

            // Nom du personnage + texte + aide [E]
            var txtNomDial = CreerTmp("Nom_PNJ", boiteDial.transform, "HABITANT", fontTitre, 30f, COL_OR_BORD, TextAlignmentOptions.Left);
            PosRect(txtNomDial.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(236f, -20f), new Vector2(-264f, 40f));

            var txtCorpsDial = CreerTmp("Texte_Dialogue", boiteDial.transform, "", fontCorps, 26f, COL_IVOIRE, TextAlignmentOptions.TopLeft);
            txtCorpsDial.textWrappingMode = TextWrappingModes.Normal;
            txtCorpsDial.lineSpacing = 8f;
            var corpsRt = txtCorpsDial.rectTransform;
            corpsRt.anchorMin = new Vector2(0f, 0f); corpsRt.anchorMax = new Vector2(1f, 1f);
            corpsRt.offsetMin = new Vector2(236f, 48f); corpsRt.offsetMax = new Vector2(-34f, -66f);

            var txtAideDial = CreerTmp("Aide_Dialogue", boiteDial.transform, "[E] SUIVANT", fontTitre, 20f, COL_MIEL, TextAlignmentOptions.Right);
            PosRect(txtAideDial.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 18f), new Vector2(240f, 30f));
            boiteDial.SetActive(false);

            var dialUi = root.AddComponent<DialogueUI>();
            dialUi.panel = boiteDial;
            dialUi.nameTextTMP = txtNomDial;
            dialUi.bodyTextTMP = txtCorpsDial;
            dialUi.hintTextTMP = txtAideDial;
            dialUi.portraitImage = imgPortDial;
            dialUi.portraitFrame = cadrePortDial;
            dialUi.promptRoot = inviteRoot;
            dialUi.promptTextTMP = txtInvite;
            dialUi.charactersPerSecond = 48f;

            // -----------------------------------------------------------------
            // E. MENU PAUSE + PANNEAU PARAMETRES
            // -----------------------------------------------------------------
            var pauseOverlay = CreerVoileOverlay("Menu_Pause", root.transform, spBlanc, new Color(0.05f, 0.04f, 0.07f, 0.74f));
            var pauseCard = CreerPanneau("Carte_Pause", pauseOverlay.transform, spPanneau, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(480f, 440f));

            var titrePause = CreerTmp("Titre_Pause", pauseCard.transform, "PAUSE", fontTitre, 46f, COL_OR_BORD, TextAlignmentOptions.Center);
            PosRect(titrePause.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(400f, 58f));

            var btnReprendre = CreerBoutonMoonlighter("Btn_Reprendre", pauseCard.transform, "REPRENDRE", spBouton, fontTitre, new Vector2(0f, 44f), new Vector2(340f, 62f));
            var btnParams = CreerBoutonMoonlighter("Btn_Parametres", pauseCard.transform, "PARAMETRES", spBouton, fontTitre, new Vector2(0f, -36f), new Vector2(340f, 62f));
            var btnMenuPause = CreerBoutonMoonlighter("Btn_MenuPrincipal", pauseCard.transform, "MENU PRINCIPAL", spBouton, fontTitre, new Vector2(0f, -116f), new Vector2(340f, 62f));

            // Panneau parametres integre dans la pause
            var paramsCard = CreerPanneau("Carte_Parametres", pauseOverlay.transform, spPanneau, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(540f, 440f));
            var titreParams = CreerTmp("Titre_Parametres", paramsCard.transform, "PARAMETRES", fontTitre, 40f, COL_OR_BORD, TextAlignmentOptions.Center);
            PosRect(titreParams.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(440f, 52f));

            var lblVol = CreerTmp("Lbl_Volume", paramsCard.transform, "VOLUME AUDIO", fontCorps, 22f, COL_IVOIRE, TextAlignmentOptions.Left);
            PosRect(lblVol.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -118f), new Vector2(200f, 32f));
            var volSlider = CreerSliderInteractif("Slider_Volume", paramsCard.transform, spBarreCadre, spBlanc, new Vector2(0f, 48f), new Vector2(440f, 28f));

            var toggleFs = CreerToggleInteractif("Toggle_PleinEcran", paramsCard.transform, "PLEIN ECRAN", spBarreCadre, spBlanc, fontCorps, new Vector2(0f, -26f), new Vector2(320f, 42f));
            var btnRetourParams = CreerBoutonMoonlighter("Btn_Retour", paramsCard.transform, "RETOUR", spBouton, fontTitre, new Vector2(0f, -138f), new Vector2(280f, 58f));
            paramsCard.SetActive(false);

            var settingsMenu = pauseOverlay.AddComponent<SettingsMenu>();
            settingsMenu.audioMixer = mixer;
            settingsMenu.volumeSlider = volSlider;
            settingsMenu.fullScreenToggle = toggleFs;

            UnityEventTools.AddPersistentListener(volSlider.onValueChanged, settingsMenu.SetVolume);
            UnityEventTools.AddPersistentListener(toggleFs.onValueChanged, settingsMenu.SetFullScreen);

            // Bascule Pause <-> Parametres via SetActive
            UnityEventTools.AddBoolPersistentListener(btnParams.onClick, pauseCard.SetActive, false);
            UnityEventTools.AddBoolPersistentListener(btnParams.onClick, paramsCard.SetActive, true);
            UnityEventTools.AddBoolPersistentListener(btnRetourParams.onClick, paramsCard.SetActive, false);
            UnityEventTools.AddBoolPersistentListener(btnRetourParams.onClick, pauseCard.SetActive, true);

            pauseOverlay.SetActive(false);

            var pauseMenu = root.AddComponent<PauseMenu>();
            pauseMenu.pauseMenuUI = pauseOverlay;
            UnityEventTools.AddPersistentListener(btnReprendre.onClick, pauseMenu.Resume);
            UnityEventTools.AddPersistentListener(btnMenuPause.onClick, pauseMenu.LoadMainMenu);

            // -----------------------------------------------------------------
            // F. ECRAN GAME OVER
            // -----------------------------------------------------------------
            var goOverlay = CreerVoileOverlay("Ecran_GameOver", root.transform, spBlanc, new Color(0.12f, 0.03f, 0.05f, 0.80f));
            var goCard = CreerPanneau("Carte_GameOver", goOverlay.transform, spPanneau, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(520f, 490f));

            var titreGo = CreerTmp("Titre_GameOver", goCard.transform, "VOUS ETES TOMBE", fontTitre, 44f, new Color(0.95f, 0.36f, 0.36f, 1f), TextAlignmentOptions.Center);
            PosRect(titreGo.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(460f, 56f));

            var btnGoReprise = CreerBoutonMoonlighter("Btn_Go_Reprise", goCard.transform, "REPRENDRE ICI", spBouton, fontTitre, new Vector2(0f, 82f), new Vector2(360f, 60f));
            var btnGoRelancer = CreerBoutonMoonlighter("Btn_Go_Relancer", goCard.transform, "RECOMMENCER", spBouton, fontTitre, new Vector2(0f, 6f), new Vector2(360f, 60f));
            var btnGoMenu = CreerBoutonMoonlighter("Btn_Go_Menu", goCard.transform, "MENU PRINCIPAL", spBouton, fontTitre, new Vector2(0f, -70f), new Vector2(360f, 60f));
            var btnGoQuitter = CreerBoutonMoonlighter("Btn_Go_Quitter", goCard.transform, "QUITTER", spBouton, fontTitre, new Vector2(0f, -146f), new Vector2(360f, 60f));
            goOverlay.SetActive(false);

            var goMgr = root.AddComponent<GameOverManager>();
            goMgr.gameOverUI = goOverlay;
            goMgr.boutonReprise = btnGoReprise.gameObject;
            goMgr.repriseAutorisee = false;
            goMgr.hideOnDeath = new[] { blocStatut, rappelTouches, inviteRoot };

            UnityEventTools.AddPersistentListener(btnGoReprise.onClick, goMgr.ResumeButton);
            UnityEventTools.AddPersistentListener(btnGoRelancer.onClick, goMgr.RetryButton);
            UnityEventTools.AddPersistentListener(btnGoMenu.onClick, goMgr.MainMenuButton);
            UnityEventTools.AddPersistentListener(btnGoQuitter.onClick, goMgr.QuitButton);

            RefaireLInterface.DessinerLesTouches((RectTransform)rappelTouches.transform);

            PrefabUtility.SaveAsPrefabAsset(root, DOSSIER_PREFAB + "/HUD_Jeu.prefab");
            Object.DestroyImmediate(root);
        }

        // =========================================================================
        // 6. HELPERS UI PARTAGES (UTILISABLES PAR LE MENU PRINCIPAL AUSSI)
        // =========================================================================

        public static GameObject CreerPanneau(string nom, Transform parent, Sprite sp, Color tint,
            Vector2 aMin, Vector2 aMax, Vector2 piv, Vector2 pos, Vector2 taille)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            PosRect(rt, aMin, aMax, piv, pos, taille);
            var img = go.AddComponent<Image>();
            img.sprite = sp;
            img.type = Image.Type.Sliced;
            img.color = tint;
            img.raycastTarget = false;
            return go;
        }

        public static GameObject CreerVoileOverlay(string nom, Transform parent, Sprite spBlanc, Color couleur)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.sprite = spBlanc;
            img.color = couleur;
            img.raycastTarget = true; // Bloque les clics vers le jeu quand le voile modal est ouvert !
            return go;
        }

        public static Image CreerImage(string nom, Transform parent, Sprite sp, Color couleur, bool raycast)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var img = go.AddComponent<Image>();
            img.sprite = sp;
            img.color = couleur;
            img.raycastTarget = raycast;
            return img;
        }

        public static TextMeshProUGUI CreerTmp(string nom, Transform parent, string texte, TMP_FontAsset police,
            float taille, Color couleur, TextAlignmentOptions align)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = texte;
            if (police != null) t.font = police;
            t.fontSize = taille;
            t.color = couleur;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        public static Button CreerBoutonMoonlighter(string nom, Transform parent, string libelle, Sprite spBtn,
            TMP_FontAsset police, Vector2 pos, Vector2 taille)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            PosRect(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, taille);

            var img = go.AddComponent<Image>();
            img.sprite = spBtn;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.raycastTarget = true;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var cb = btn.colors;
            cb.normalColor = COL_BOUTON_NORMAL;
            cb.highlightedColor = COL_BOUTON_SURVOL;
            cb.pressedColor = COL_BOUTON_PRESSE;
            cb.selectedColor = COL_BOUTON_SURVOL;
            cb.colorMultiplier = 1f;
            btn.colors = cb;

            var txt = CreerTmp("Texte", go.transform, libelle, police, 26f, COL_IVOIRE, TextAlignmentOptions.Center);
            Etirer(txt.rectTransform, 14f, 6f);
            return btn;
        }

        static (Slider slider, Image fillImg) CreerBarreJauge(string nom, Transform parent, Sprite spCadre, Sprite spBlanc,
            Color colFond, Color colFill, Vector2 pos, Vector2 taille, Color? cadreTeinte = null, bool ajouterSlider = true)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            PosRect(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, taille);

            var bgImg = go.AddComponent<Image>();
            bgImg.sprite = spCadre; bgImg.type = Image.Type.Sliced;
            bgImg.color = cadreTeinte ?? Color.white;
            bgImg.raycastTarget = false;

            // Piste interieure sombre distincte du cadre dore : la bordure reste lisible meme a 0%.
            var piste = CreerImage("Piste_Fond", go.transform, spBlanc, colFond, false);
            Etirer(piste.rectTransform, 3f, 3f);

            var fa = new GameObject("FillArea");
            fa.transform.SetParent(go.transform, false);
            var faRt = fa.AddComponent<RectTransform>();
            Etirer(faRt, 4f, 4f);

            var fill = CreerImage("Fill", fa.transform, spBlanc, colFill, false);
            Etirer(fill.rectTransform, 0f, 0f);

            Slider slider = null;
            if (ajouterSlider)
            {
                slider = go.AddComponent<Slider>();
                slider.interactable = false;
                slider.transition = Selectable.Transition.None;
                slider.fillRect = fill.rectTransform;
                slider.minValue = 0f; slider.maxValue = 100f; slider.value = 100f;
            }
            return (slider, fill);
        }

        public static Slider CreerSliderInteractif(string nom, Transform parent, Sprite spCadre, Sprite spBlanc, Vector2 pos, Vector2 taille)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            PosRect(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, taille);

            var bgImg = go.AddComponent<Image>();
            bgImg.sprite = spCadre; bgImg.type = Image.Type.Sliced; bgImg.color = COL_BOIS_CLAIR; bgImg.raycastTarget = true;

            var fa = new GameObject("FillArea"); fa.transform.SetParent(go.transform, false);
            Etirer(fa.AddComponent<RectTransform>(), 6f, 6f);
            var fill = CreerImage("Fill", fa.transform, spBlanc, COL_OR_BORD, false);
            Etirer(fill.rectTransform, 0f, 0f);

            var ha = new GameObject("HandleArea"); ha.transform.SetParent(go.transform, false);
            Etirer(ha.AddComponent<RectTransform>(), 12f, 0f);
            var handle = CreerImage("Handle", ha.transform, spBlanc, COL_IVOIRE, true);
            handle.rectTransform.sizeDelta = new Vector2(22f, 36f);

            var slider = go.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = 0.0001f;
            slider.maxValue = 1f;
            slider.value = 0.8f;
            return slider;
        }

        public static Toggle CreerToggleInteractif(string nom, Transform parent, string libelle, Sprite spCadre, Sprite spBlanc,
            TMP_FontAsset police, Vector2 pos, Vector2 taille)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            PosRect(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, taille);

            var box = CreerImage("Fond_Case", go.transform, spCadre, COL_BOIS_CLAIR, true);
            box.type = Image.Type.Sliced;
            PosRect(box.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(36f, 36f));

            var check = CreerImage("Coche", box.transform, spBlanc, COL_OR_BORD, false);
            Etirer(check.rectTransform, 8f, 8f);

            var lbl = CreerTmp("Label", go.transform, libelle, police, 22f, COL_IVOIRE, TextAlignmentOptions.Left);
            PosRect(lbl.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(52f, 0f), new Vector2(-56f, 36f));

            var toggle = go.AddComponent<Toggle>();
            toggle.targetGraphic = box;
            toggle.graphic = check;
            toggle.isOn = false;
            return toggle;
        }

        public static void PosRect(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 piv, Vector2 pos, Vector2 taille)
        {
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = piv;
            rt.anchoredPosition = pos;
            rt.sizeDelta = taille;
        }

        public static void Etirer(RectTransform rt, float margeX, float margeY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(margeX, margeY);
            rt.offsetMax = new Vector2(-margeX, -margeY);
        }

        /// <summary>Relie automatiquement Hero_52 et HUD_Jeu dans une scene (barre de vie, XP, niveau).</summary>
        public static void RelierHeroEtHud(GameObject hero, GameObject hud)
        {
            if (hero == null || hud == null) return;
            var hp = hero.GetComponent<PlayerHealth>();
            var lvl = hero.GetComponent<PlayerLevel>();
            var bar = hud.GetComponentInChildren<PlayerBar>(true);
            if (hp != null && bar != null)
            {
                hp.healthBar = bar;
                bar.playerHealth = hp;
            }
            if (lvl != null)
            {
                var tXp = hud.transform.Find("Bloc_Statut_Joueur/Barre_XP");
                if (tXp != null) lvl.xpBar = tXp.GetComponent<Slider>();
                var tNv = hud.transform.Find("Bloc_Statut_Joueur/Texte_Niveau");
                if (tNv != null) lvl.levelTextTMP = tNv.GetComponent<TMP_Text>();
            }
        }

        /// <summary>Garantit un unique EventSystem equipe du module InputSystemUIInputModule dans la scene active.</summary>
        public static GameObject AssurerEventSystem(Transform parent = null)
        {
            var existants = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include);
            GameObject esGo;
            if (existants.Length > 0)
            {
                esGo = existants[0].gameObject;
                for (int i = 1; i < existants.Length; i++)
                    Object.DestroyImmediate(existants[i].gameObject);
            }
            else
            {
                esGo = new GameObject("EventSystem");
                if (parent != null) esGo.transform.SetParent(parent, false);
                esGo.AddComponent<EventSystem>();
            }

            var legacy = esGo.GetComponent<StandaloneInputModule>();
            if (legacy != null) Object.DestroyImmediate(legacy);
            if (esGo.GetComponent<InputSystemUIInputModule>() == null)
                esGo.AddComponent<InputSystemUIInputModule>();
            return esGo;
        }
    }
}
