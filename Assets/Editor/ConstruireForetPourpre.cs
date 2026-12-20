using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CautionAnomaly.Effets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Phase 5c : construit de zero la scene d'expedition jouable 52 degres 128 PPU
    /// Assets/Scenes/ForetPourpre.unity, reliee au Village par l'arche sud.
    ///
    /// Boucle roguelike complete :
    ///  - Camp Nord (0, +17) : arrivee du Heros + Borne de Rappel permanente vers le Village.
    ///  - Sentier boise corrompu (+12 -> -2) : clairieres de combat (5 Slime_52 + 4 Chomp_52),
    ///    ruines anciennes, rochers moussus, sapins crepusculaires et eclats d'anomalie.
    ///  - Sanctuaire Sud (0, -14) : arene circulaire dallée avec cristal d'Anomalie pulsant,
    ///    Boss_Slime_52 + Boss_Chomp_52 (BossManager + ArenaTrigger + musiques dynamiques) et
    ///    portail de retour victorieux vers le Village.
    /// </summary>
    public static class ConstruireForetPourpre
    {
        public const string SCENE_FORET = "Assets/Scenes/ForetPourpre.unity";
        const string DOSSIER_VILLAGE = "Assets/Art/Village60";
        const string DOSSIER_PERSOS = "Assets/Art/Personnages52";
        const float MONDE_LARG = 72f;
        const float MONDE_HAUT = 64f;

        [MenuItem("Caution Anomaly/77. Construire la scene Foret Pourpre 52°")]
        public static void MenuConstruire()
        {
            Debug.Log("[ForetPourpre] " + Construire());
        }

        public static void BatchConstruire()
        {
            Debug.Log("[ForetPourpre] === Construction ForetPourpre.unity ===");
            Debug.Log("[ForetPourpre] " + Construire());
        }

        public static string Construire()
        {
            GenererSplatMapForet();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            int layerMur = LayerMask.NameToLayer("Mur");
            int layerPropsSolide = LayerMask.NameToLayer("Props_Solide");
            if (layerPropsSolide < 0) layerPropsSolide = layerMur;

            // 1. Camera principale (52° CustomAxis Y-sorting + SuiviCamera + PostFX anomalie)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 8.4f;
            cam.allowMSAA = false;
            cam.allowHDR = false;
            cam.backgroundColor = new Color(0.11f, 0.12f, 0.16f, 1f);
            cam.transparencySortMode = TransparencySortMode.CustomAxis;
            cam.transparencySortAxis = Vector3.up;
            camGo.transform.position = new Vector3(0f, 16.5f, -10f);
            camGo.AddComponent<AudioListener>();

            var suivi = camGo.AddComponent<SuiviCamera>();
            suivi.tempsRattrapage = 0.16f;
            suivi.decalage = new Vector2(0f, 0.5f);
            suivi.garderDansLaCarte = true;
            suivi.coinMin = new Vector2(-35f, -31f);
            suivi.coinMax = new Vector2( 35f,  31f);

            var postFx = camGo.AddComponent<PostFX>();
            postFx.postFxShader = Shader.Find("CautionAnomaly/PostFX");
            // Zero : l'aberration cassait la grille du rendu pixel art (2026-12-20).
            postFx.aberration = 0f;
            postFx.scanlineIntensity = 0.02f;
            postFx.vignetteIntensity = 0.98f;
            postFx.vignetteSoftness = 0.62f;
            postFx.saturation = 1.06f;
            postFx.contrast = 1.06f;
            postFx.tintAmount = 0.16f;
            postFx.tintColor = new Color(0.84f, 0.74f, 1.00f, 1f);
            postFx.intensifyNearAnomaly = true;

            // 2. Racine monde & sous-groupes
            var racine = new GameObject("ForetPourpre_Monde");
            var solGrp = Creer("Sol", racine.transform).transform;
            var decorsGrp = Creer("Decors_et_Ruines", racine.transform).transform;
            var foretGrp = Creer("Foret_Corrompue", racine.transform).transform;
            var ennemisGrp = Creer("Ennemis", racine.transform).transform;
            var ambianceGrp = Creer("Ambiance", racine.transform).transform;
            var mursGrp = Creer("Limites_Monde", racine.transform).transform;

            CreerTerrainForet(solGrp);
            var matHalo = AssetDatabase.LoadAssetAtPath<Material>(DOSSIER_VILLAGE + "/Mat_HaloAdditif.mat");
            var spBlanc = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_UI + "/ui_blanc.png");
            var spAo = AssetDatabase.LoadAssetAtPath<Sprite>(DOSSIER_VILLAGE + "/Ombre_Contact_AO.png");

            GameObject PoserProp(Transform parent, string nom, string spritePath, string ombrePath, Vector2 pos, float scale,
                bool flip, float rayonCol, int layerCol, Color? tint = null, Vector2 aoScale = default)
            {
                var go = Creer(nom, parent);
                go.transform.position = new Vector3(pos.x, pos.y, 0f);
                go.transform.localScale = new Vector3(flip ? -scale : scale, scale, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
                sr.sortingLayerName = "Props";
                sr.sortingOrder = 0;
                sr.spriteSortPoint = SpriteSortPoint.Pivot;
                if (tint.HasValue) sr.color = tint.Value;

                if (rayonCol > 0f)
                {
                    if (layerCol >= 0) go.layer = layerCol;
                    var col = go.AddComponent<CircleCollider2D>();
                    col.radius = rayonCol;
                    col.offset = new Vector2(0f, rayonCol * 0.65f);
                }

                if (!string.IsNullOrEmpty(ombrePath))
                {
                    var shSp = AssetDatabase.LoadAssetAtPath<Sprite>(ombrePath);
                    if (shSp != null)
                    {
                        var shGo = Creer("Ombre", go.transform);
                        shGo.transform.localPosition = Vector3.zero;
                        shGo.transform.localScale = new Vector3(flip ? -1f : 1f, 1f, 1f);
                        var shSr = shGo.AddComponent<SpriteRenderer>();
                        shSr.sprite = shSp;
                        shSr.sortingLayerName = "Ombre_Sol";
                        shSr.sortingOrder = 1;
                        shSr.spriteSortPoint = SpriteSortPoint.Pivot;
                    }
                }

                if (aoScale.x > 0f && spAo != null)
                {
                    var ao = Creer("AO", go.transform);
                    ao.transform.localPosition = new Vector3(0f, 0.1f, 0f);
                    ao.transform.localScale = new Vector3(aoScale.x, aoScale.y, 1f);
                    var srAo = ao.AddComponent<SpriteRenderer>();
                    srAo.sprite = spAo;
                    srAo.sortingLayerName = "Ombre_Sol";
                    srAo.sortingOrder = 2;
                }
                return go;
            }

            void PoserHalo(string nom, Vector2 pos, float taille, Color couleur, int idx)
            {
                if (matHalo == null || spBlanc == null) return;
                var h = Creer(nom, ambianceGrp);
                h.transform.position = new Vector3(pos.x, pos.y, 0f);
                h.transform.localScale = new Vector3(taille, taille, 1f);
                var sr = h.AddComponent<SpriteRenderer>();
                sr.sprite = spBlanc;
                sr.sharedMaterial = matHalo;
                sr.color = couleur;
                sr.sortingLayerName = "Props";
                sr.sortingOrder = 18;
                var amb = h.AddComponent<AmbianceVillage>();
                amb.mode = AmbianceVillage.Mode.HaloLanterne;
                amb.amplitude = 0.08f;
                amb.frequence = 2.0f + idx * 0.25f;
                amb.dephasage = idx * 0.8f;
            }

            // 3. Borne de rappel permanente au Nord (retour libre vers le Village)
            var borneNord = PoserProp(decorsGrp, "Borne_Retour_Village",
                DOSSIER_PERSOS + "/ForetPourpre/borne_rappel_52.png",
                DOSSIER_PERSOS + "/Ombres/borne_rappel_52_shadow.png",
                new Vector2(0f, 19.6f), 1.0f, false, 0.65f, layerPropsSolide, null, new Vector2(2.2f, 1.0f));
            var triggerRetour = Creer("Trigger_Retour_Nord", borneNord.transform);
            triggerRetour.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            var colRet = triggerRetour.AddComponent<BoxCollider2D>();
            colRet.isTrigger = true;
            colRet.size = new Vector2(3.6f, 2.6f);
            var portailNord = triggerRetour.AddComponent<PortailScene>();
            portailNord.sceneDestination = "Village";
            portailNord.pointApparition = "Sud";
            portailNord.conserverProgression = true;
            portailNord.demanderToucheE = true;
            portailNord.libelleDestination = "RETOURNER AU BOURG";
            PoserHalo("Halo_Borne_Nord", new Vector2(0f, 20.6f), 2.8f, new Color(0.45f, 0.96f, 0.90f, 0.78f), 1);

            // Lanternes chaleureuses encadrant le camp d'arrivee nord
            PoserProp(decorsGrp, "Lanterne_Camp_G", DOSSIER_VILLAGE + "/Props/lanterne_rue.png", DOSSIER_VILLAGE + "/Ombres/lanterne_rue_shadow.png",
                new Vector2(-3.8f, 17.5f), 0.95f, false, 0.28f, layerPropsSolide);
            PoserHalo("Halo_Camp_G", new Vector2(-3.3f, 18.7f), 1.9f, new Color(1.0f, 0.84f, 0.44f, 0.80f), 2);
            PoserProp(decorsGrp, "Lanterne_Camp_D", DOSSIER_VILLAGE + "/Props/lanterne_rue.png", DOSSIER_VILLAGE + "/Ombres/lanterne_rue_shadow.png",
                new Vector2(3.8f, 17.5f), 0.95f, true, 0.28f, layerPropsSolide);
            PoserHalo("Halo_Camp_D", new Vector2(3.3f, 18.7f), 1.9f, new Color(1.0f, 0.84f, 0.44f, 0.80f), 3);

            // 4. Grand Cristal d'Anomalie pulsant au coeur du sanctuaire sud (0, -18.2)
            var cristal = PoserProp(decorsGrp, "Source_Anomalie_Cristal",
                DOSSIER_PERSOS + "/ForetPourpre/anomalie_cristal_52.png",
                DOSSIER_PERSOS + "/Ombres/anomalie_cristal_52_shadow.png",
                new Vector2(0f, -18.2f), 1.25f, false, 1.15f, layerPropsSolide, null, new Vector2(3.2f, 1.5f));
            var pulse = cristal.AddComponent<AnomalyPulse>();
            pulse.amplitudeEchelle = 0.06f;
            pulse.vitesse = 0.65f;
            pulse.rotation = 0f;
            pulse.faireTournerLesEnfants = false;
            postFx.cibleAnomalie = cristal.transform;
            PoserHalo("Halo_Anomalie_Coeur", new Vector2(0f, -16.8f), 5.6f, new Color(0.76f, 0.26f, 0.98f, 0.88f), 4);

            // Sorties de victoire (activees ensemble apres mort des 2 boss a cote du cristal) :
            // retour au Village OU descente vers la 2e strate (Le Bornage).
            var sortiesVictoire = Creer("Sorties_Victoire", decorsGrp);

            var borneVictoire = PoserProp(sortiesVictoire.transform, "Portail_Victoire_Village",
                DOSSIER_PERSOS + "/ForetPourpre/borne_rappel_52.png",
                DOSSIER_PERSOS + "/Ombres/borne_rappel_52_shadow.png",
                new Vector2(-4.4f, -16.6f), 1.0f, false, 0f, -1, null, new Vector2(2.2f, 1.0f));
            var colVic = borneVictoire.AddComponent<BoxCollider2D>();
            colVic.isTrigger = true;
            colVic.size = new Vector2(3.2f, 2.4f);
            colVic.offset = new Vector2(0f, 0.7f);
            var portailVic = borneVictoire.AddComponent<PortailScene>();
            portailVic.sceneDestination = "Village";
            portailVic.pointApparition = "Sud";
            portailVic.conserverProgression = true;
            portailVic.demanderToucheE = true;
            portailVic.libelleDestination = "RENTRER VICTORIEUX AU BOURG";

            var borneBornage = PoserProp(sortiesVictoire.transform, "Portail_Vers_Bornage",
                DOSSIER_PERSOS + "/ForetPourpre/borne_rappel_52.png",
                DOSSIER_PERSOS + "/Ombres/borne_rappel_52_shadow.png",
                new Vector2(4.4f, -16.6f), 1.0f, false, 0f, -1, new Color(0.84f, 0.78f, 1.00f, 1f), new Vector2(2.2f, 1.0f));
            var colBorn = borneBornage.AddComponent<BoxCollider2D>();
            colBorn.isTrigger = true;
            colBorn.size = new Vector2(3.2f, 2.4f);
            colBorn.offset = new Vector2(0f, 0.7f);
            var portailBorn = borneBornage.AddComponent<PortailScene>();
            portailBorn.sceneDestination = "LeBornage";
            portailBorn.pointApparition = "Nord";
            portailBorn.conserverProgression = true;
            portailBorn.demanderToucheE = true;
            portailBorn.libelleDestination = "DESCENDRE AU BORNAGE";

            sortiesVictoire.SetActive(false);

            // 5. Piliers de ruines anciennes jalonnant le sentier et l'arene sud
            Vector2[] ruinesPos =
            {
                new Vector2(-5.4f,  10.8f), new Vector2( 5.8f,  7.2f),
                new Vector2(-6.2f,   1.4f), new Vector2( 5.6f, -3.0f),
                new Vector2(-7.8f, -10.5f), new Vector2( 7.8f,-10.5f),
                new Vector2(-8.2f, -16.8f), new Vector2( 8.2f,-16.8f),
            };
            for (int i = 0; i < ruinesPos.Length; i++)
            {
                PoserProp(decorsGrp, "Ruine_Pilier_" + (i + 1),
                    DOSSIER_PERSOS + "/ForetPourpre/ruine_pilier_52.png",
                    DOSSIER_PERSOS + "/Ombres/ruine_pilier_52_shadow.png",
                    ruinesPos[i], 0.95f, i % 2 == 1, 0.55f, layerPropsSolide,
                    new Color(0.90f, 0.86f, 0.96f, 1f), new Vector2(1.9f, 0.9f));
                if (i >= 4)
                    PoserHalo("Halo_Ruine_" + i, ruinesPos[i] + new Vector2(0f, 0.6f), 2.1f, new Color(0.68f, 0.24f, 0.95f, 0.52f), 10 + i);
            }

            // Petits eclats de cristaux violets autour du sanctuaire
            Vector2[] eclatsPos = { new Vector2(-4.8f, -18.0f), new Vector2(4.8f, -18.5f), new Vector2(-9.6f, -13.6f), new Vector2(9.6f, -13.6f) };
            for (int i = 0; i < eclatsPos.Length; i++)
            {
                PoserProp(decorsGrp, "Cristal_Secondaire_" + (i + 1),
                    DOSSIER_PERSOS + "/ForetPourpre/anomalie_cristal_52.png",
                    DOSSIER_PERSOS + "/Ombres/anomalie_cristal_52_shadow.png",
                    eclatsPos[i], 0.58f, i % 2 == 1, 0.55f, layerPropsSolide);
            }

            // 6. Foret crepusculaire dense (sapins + erables rouges + chenes sombres + rochers + fougeres)
            var rng = new System.Random(20261218);
            var arbres = new List<Vector2>();
            for (int i = 0; i < 6500 && arbres.Count < 280; i++)
            {
                float rx = (float)(rng.NextDouble() * 64.0 - 32.0);
                float ry = (float)(rng.NextDouble() * 56.0 - 28.0);
                var p = new Vector2(rx, ry);

                if (EstSurZoneJouableForet(p, 2.2f)) continue;
                if (ruinesPos.Any(r => (r - p).sqrMagnitude < 4.8f)) continue;
                if (arbres.Any(a => (a - p).sqrMagnitude < 3.6f)) continue;

                string ess = rng.Next(10) < 6 ? "arbre_sapin" : (rng.Next(2) == 0 ? "arbre_erable" : "arbre_chene");
                float sc = 0.88f + (float)rng.NextDouble() * 0.30f;
                // Teinte crepusculaire violacee coherente avec la Foret Pourpre
                Color tint = new Color(
                    0.74f + (float)rng.NextDouble() * 0.12f,
                    0.68f + (float)rng.NextDouble() * 0.12f,
                    0.86f + (float)rng.NextDouble() * 0.12f,
                    1f);
                PoserProp(foretGrp, "Arbre_Foret_" + arbres.Count,
                    DOSSIER_VILLAGE + "/Nature/" + ess + ".png",
                    DOSSIER_VILLAGE + "/Ombres/" + ess + "_shadow.png",
                    p, sc, rng.Next(2) == 0, 0.44f, layerPropsSolide, tint, new Vector2(1.6f, 0.9f));
                arbres.Add(p);
            }

            // Rochers moussus & souches en bordure de clairiere
            int nbRochers = 0;
            for (int i = 0; i < 600 && nbRochers < 18; i++)
            {
                var p = new Vector2((float)(rng.NextDouble() * 44.0 - 22.0), (float)(rng.NextDouble() * 42.0 - 21.0));
                if (EstSurZoneJouableForet(p, 0.6f) || !EstSurZoneJouableForet(p, 4.2f)) continue;
                if (arbres.Any(a => (a - p).sqrMagnitude < 2.2f) || ruinesPos.Any(r => (r - p).sqrMagnitude < 3.5f)) continue;
                string cle = nbRochers % 2 == 0 ? "rochers_moussus" : "souche_buches";
                PoserProp(foretGrp, cle + "_" + nbRochers,
                    DOSSIER_VILLAGE + "/Nature/" + cle + ".png",
                    DOSSIER_VILLAGE + "/Ombres/" + cle + "_shadow.png",
                    p, 0.85f, rng.Next(2) == 0, 0.42f, layerPropsSolide, new Color(0.84f, 0.80f, 0.94f, 1f));
                nbRochers++;
            }

            // Fougeres 2.5D en lisiere
            int nbFoug = 0;
            for (int i = 0; i < 600 && nbFoug < 55; i++)
            {
                var p = new Vector2((float)(rng.NextDouble() * 46.0 - 23.0), (float)(rng.NextDouble() * 44.0 - 22.0));
                if (EstSurZoneJouableForet(p, 0.1f)) continue;
                if (arbres.Any(a => (a - p).sqrMagnitude < 1.2f)) continue;
                PoserProp(foretGrp, "Fougere_Foret_" + nbFoug,
                    DOSSIER_VILLAGE + "/Nature/fougere_herbes.png", null,
                    p, 0.78f, rng.Next(2) == 0, 0f, -1, new Color(0.76f, 0.72f, 0.90f, 1f));
                nbFoug++;
            }

            // 7. Hero_52 + HUD_Jeu + EventSystem + JuiceCombat
            var pfHero = AssetDatabase.LoadAssetAtPath<GameObject>(ConstruirePrefabsEtUi.DOSSIER_PREFAB + "/Hero_52.prefab");
            var pfHud = AssetDatabase.LoadAssetAtPath<GameObject>(ConstruirePrefabsEtUi.DOSSIER_PREFAB + "/HUD_Jeu.prefab");
            var hero = (GameObject)PrefabUtility.InstantiatePrefab(pfHero);
            hero.transform.position = new Vector3(0f, 16.0f, 0f);
            suivi.cible = hero.transform;

            var hud = (GameObject)PrefabUtility.InstantiatePrefab(pfHud);
            ConstruirePrefabsEtUi.RelierHeroEtHud(hero, hud);
            ConstruirePrefabsEtUi.AssurerEventSystem();

            var msgDisplay = hud.GetComponent<MessageDisplay>();
            if (msgDisplay != null)
            {
                msgDisplay.introMessage = "LA FORET POURPRE — SOURCE DE L'ANOMALIE";
                msgDisplay.introDuration = 3.5f;
            }
            var goMgr = hud.GetComponent<GameOverManager>();
            if (goMgr != null) goMgr.repriseAutorisee = false;

            // 8. Ennemis : 5 Slime_52 + 4 Chomp_52 sur le sentier + 2 Boss dans le Sanctuaire Sud
            var pfSlime = AssetDatabase.LoadAssetAtPath<GameObject>(ConstruirePrefabsEtUi.DOSSIER_PREFAB + "/Slime_52.prefab");
            var pfChomp = AssetDatabase.LoadAssetAtPath<GameObject>(ConstruirePrefabsEtUi.DOSSIER_PREFAB + "/Chomp_52.prefab");
            var pfBossSlime = AssetDatabase.LoadAssetAtPath<GameObject>(ConstruirePrefabsEtUi.DOSSIER_PREFAB + "/Boss_Slime_52.prefab");
            var pfBossChomp = AssetDatabase.LoadAssetAtPath<GameObject>(ConstruirePrefabsEtUi.DOSSIER_PREFAB + "/Boss_Chomp_52.prefab");

            // Les deux premiers slimes sont a plus de 9,9 unites de l'arrivee (0, 16) : le rayon de poursuite de
            // MobBasic est de 8. A (-2.4, 9.2) et (2.8, 7.6) le premier tombait a 7,2 — le joueur etait attaque et
            // repousse contre le mur nord des son arrivee, dans la clairiere censee etre sure (20 PV perdus en 3 s).
            Vector2[] slimesPos =
            {
                new Vector2(-3.4f,  6.2f), new Vector2( 3.2f,  6.6f),
                new Vector2(-3.2f,  2.4f), new Vector2( 2.6f, -1.2f),
                new Vector2(-1.4f, -4.6f),
            };
            for (int i = 0; i < slimesPos.Length; i++)
            {
                var s = (GameObject)PrefabUtility.InstantiatePrefab(pfSlime, ennemisGrp);
                s.name = "Slime_Foret_" + (i + 1);
                s.transform.position = new Vector3(slimesPos[i].x, slimesPos[i].y, 0f);
                var ai = s.GetComponent<MobBasic>();
                if (ai != null) ai.Target = hero;
            }

            Vector2[] chompsPos =
            {
                new Vector2( 2.2f,  4.8f), new Vector2(-2.6f, -0.4f),
                new Vector2( 3.2f, -4.2f), new Vector2( 0.2f,  1.2f),
            };
            for (int i = 0; i < chompsPos.Length; i++)
            {
                var c = (GameObject)PrefabUtility.InstantiatePrefab(pfChomp, ennemisGrp);
                c.name = "Chomp_Foret_" + (i + 1);
                c.transform.position = new Vector3(chompsPos[i].x, chompsPos[i].y, 0f);
                var ai = c.GetComponent<MobChomp>();
                if (ai != null) ai.Target = hero;
            }

            var bSlime = (GameObject)PrefabUtility.InstantiatePrefab(pfBossSlime, ennemisGrp);
            bSlime.name = "Boss_Roi_Slime";
            bSlime.transform.position = new Vector3(-3.6f, -14.2f, 0f);
            if (bSlime.GetComponent<MobBasic>() != null) bSlime.GetComponent<MobBasic>().Target = hero;

            var bChomp = (GameObject)PrefabUtility.InstantiatePrefab(pfBossChomp, ennemisGrp);
            bChomp.name = "Boss_Alpha_Chomp";
            bChomp.transform.position = new Vector3(3.6f, -14.2f, 0f);
            if (bChomp.GetComponent<MobChomp>() != null) bChomp.GetComponent<MobChomp>().Target = hero;

            // 9. GameManager : BossManager + 3 AudioSources sur MainMixer + JuiceCombat + ArenaTrigger
            var gm = new GameObject("GameManager_ForetPourpre");
            gm.AddComponent<JuiceCombat>();
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Musique/MainMixer.mixer");
            AudioMixerGroup masterGrp = mixer != null ? mixer.FindMatchingGroups("Master").FirstOrDefault() : null;

            AudioSource CreerPiste(string nom, string clipPath, bool loop, bool playOnAwake, float vol)
            {
                var go = Creer(nom, gm.transform);
                var a = go.AddComponent<AudioSource>();
                a.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
                a.loop = loop;
                a.playOnAwake = playOnAwake;
                a.volume = vol;
                if (masterGrp != null) a.outputAudioMixerGroup = masterGrp;
                return a;
            }

            var bm = gm.AddComponent<BossManager>();
            bm.bosses = new[] { bSlime.GetComponent<MobHealth>(), bChomp.GetComponent<MobHealth>() };
            bm.ambientMusic = CreerPiste("Musique_Exploration", "Assets/Musique/Sun Tribe.ogg", true, true, 0.45f);
            bm.bossMusic = CreerPiste("Musique_Boss", "Assets/Musique/Boss Battle #3 V2.wav", true, false, 0.52f);
            bm.victoryMusic = CreerPiste("Musique_Victoire", "Assets/Musique/Victory.mp3", false, false, 0.55f);
            bm.arenaMessage = "LES GARDIENS DE LA FORET POURPRE S'EVEILLENT !";
            bm.victoryMessage = "ANOMALIE DE LA FORET NEUTRALISEE !";
            bm.messageSortie = "LES BORNES VERS LE BOURG ET LE BORNAGE SONT OUVERTES";
            bm.portailVictoire = sortiesVictoire;

            var arenaGo = Creer("Trigger_Arene_Boss", gm.transform);
            arenaGo.transform.position = new Vector3(0f, -8.8f, 0f);
            var arenaCol = arenaGo.AddComponent<BoxCollider2D>();
            arenaCol.isTrigger = true;
            arenaCol.size = new Vector2(14f, 2.2f);
            arenaGo.AddComponent<ArenaTrigger>();

            // 10. Particules de spores violettes flottantes
            CreerParticulesSpores(ambianceGrp);

            // 11. Murs invisibles peripheriques (empeche le joueur de sortir du monde)
            CreerMur(mursGrp, "Mur_Nord",  new Vector2(  0f,  23.5f), new Vector2(68f, 2f), layerMur);
            CreerMur(mursGrp, "Mur_Sud",   new Vector2(  0f, -23.5f), new Vector2(68f, 2f), layerMur);
            CreerMur(mursGrp, "Mur_Ouest", new Vector2(-28f,   0.0f), new Vector2(2f, 52f), layerMur);
            CreerMur(mursGrp, "Mur_Est",   new Vector2( 28f,   0.0f), new Vector2(2f, 52f), layerMur);

            EditorSceneManager.SaveScene(scene, SCENE_FORET);
            AssetDatabase.SaveAssets();
            return $"ForetPourpre.unity creee et sauvegardee ({arbres.Count} arbres, 8 ruines, 9 mobs + 2 Boss + BossManager + Bornes de retour Village).";
        }

        static float SmoothEdge(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static float DistSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(1e-5f, d.sqrMagnitude));
            return Vector2.Distance(p, a + d * t);
        }

        static float DistanceSentierForet(Vector2 p)
        {
            Vector2[] pts =
            {
                new Vector2( 0.0f,  21.0f),
                new Vector2( 0.0f,  15.0f),
                new Vector2(-2.2f,   9.0f),
                new Vector2( 2.4f,   3.5f),
                new Vector2(-2.0f,  -2.5f),
                new Vector2( 0.0f,  -8.5f),
                new Vector2( 0.0f, -14.5f),
            };
            float d = 999f;
            for (int i = 1; i < pts.Length; i++) d = Mathf.Min(d, DistSeg(p, pts[i - 1], pts[i]));
            return d;
        }

        static bool EstSurZoneJouableForet(Vector2 p, float marge)
        {
            // Camp Nord (clairiere d'arrivee)
            if (Vector2.Distance(p, new Vector2(0f, 17.5f)) < 5.6f + marge) return true;
            // Sentier central + poches de combat
            if (DistanceSentierForet(p) < 3.6f + marge) return true;
            // Sanctuaire Sud (grande arene de boss circulaire)
            if (Vector2.Distance(p, new Vector2(0f, -14.2f)) < 8.6f + marge) return true;
            return false;
        }

        static void GenererSplatMapForet()
        {
            Directory.CreateDirectory(DOSSIER_PERSOS + "/ForetPourpre");
            int w = 512, h = 512;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];

            for (int y = 0; y < h; y++)
            {
                float wy = ((y + 0.5f) / h - 0.5f) * MONDE_HAUT;
                for (int x = 0; x < w; x++)
                {
                    float wx = ((x + 0.5f) / w - 0.5f) * MONDE_LARG;
                    var p = new Vector2(wx, wy);

                    // Canaux exacts de VillageTerrain25D.shader : R=Terre, G=Dalles, B=SousBois, A=PrairieDoree(0)
                    float n = (Mathf.PerlinNoise((wx + 50f) * 0.18f, (wy + 50f) * 0.18f) - 0.5f) * 0.9f;
                    float dSentier = DistanceSentierForet(p) + n * 0.65f;
                    float rTerre = 1f - SmoothEdge(2.0f, 3.8f, dSentier);

                    // Dallage ancien dans le Sanctuaire Sud et sous la Borne Nord
                    float dArene = Vector2.Distance(p, new Vector2(0f, -14.2f)) + n * 0.7f;
                    float dBorne = Vector2.Distance(p, new Vector2(0f, 19.2f)) + n * 0.4f;
                    float gDalles = Mathf.Max(1f - SmoothEdge(6.4f, 8.2f, dArene), 1f - SmoothEdge(2.2f, 3.4f, dBorne));

                    // Sous-bois moussu sombre en dehors des clairieres & sentiers
                    float horsClairiere = EstSurZoneJouableForet(p, 0.8f) ? 0.28f : 0.92f;
                    float bSousBois = Mathf.Clamp01(horsClairiere + n * 0.15f);

                    px[y * w + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(rTerre) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(gDalles) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(bSousBois) * 255f),
                        0);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            string path = DOSSIER_PERSOS + "/ForetPourpre/SplatMap_ForetPourpre.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.filterMode = FilterMode.Bilinear;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.mipmapEnabled = false;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.sRGBTexture = false;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.alphaIsTransparency = false;
                imp.SaveAndReimport();
            }
        }

        static void CreerTerrainForet(Transform parent)
        {
            var shader = Shader.Find("CautionAnomaly/VillageTerrain25D");
            if (shader == null) throw new InvalidOperationException("Shader CautionAnomaly/VillageTerrain25D introuvable.");

            string matPath = DOSSIER_PERSOS + "/ForetPourpre/Mat_ForetPourpreTerrain.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else mat.shader = shader;

            mat.SetTexture("_SplatTex", AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_PERSOS + "/ForetPourpre/SplatMap_ForetPourpre.png"));
            mat.SetTexture("_HerbeTex", AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_VILLAGE + "/Sol/sol_herbe_lisse_512.png"));
            mat.SetTexture("_TerreTex", AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_VILLAGE + "/Sol/sol_terre_lisse_512.png"));
            mat.SetTexture("_PaveTex",  AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_VILLAGE + "/Sol/sol_dalles_irregulieres_512.png"));
            mat.SetVector("_WorldOrigin", new Vector4(-MONDE_LARG * 0.5f, -MONDE_HAUT * 0.5f, MONDE_LARG, MONDE_HAUT));
            EditorUtility.SetDirty(mat);

            var go = Creer("Sol_ForetPourpre", parent);
            go.transform.position = Vector3.zero;
            go.transform.localScale = new Vector3(MONDE_LARG, MONDE_HAUT, 1f);
            var mf = go.AddComponent<MeshFilter>();
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            mf.sharedMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.sortingLayerName = "Sol";
            mr.sortingOrder = 0;
        }

        static void CreerParticulesSpores(Transform parent)
        {
            var go = Creer("Spores_Anomalie", parent);
            go.transform.position = new Vector3(0f, -4f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.52f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.19f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.84f, 0.42f, 1.00f, 0.78f),
                new Color(0.46f, 0.88f, 0.96f, 0.62f));
            main.maxParticles = 90;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 10f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(36f, 44f, 0.1f);
            var vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            vel.y = new ParticleSystem.MinMaxCurve(0.20f, 0.55f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f); // meme mode que x et y : Unity exige les trois courbes dans le meme mode
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sortingLayerName = "Props";
            rend.sortingOrder = 35;
            var mat = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Particle.mat");
            if (mat != null) rend.sharedMaterial = mat;
        }

        static void CreerMur(Transform parent, string nom, Vector2 pos, Vector2 size, int layer)
        {
            var go = Creer(nom, parent);
            go.transform.position = new Vector3(pos.x, pos.y, 0f);
            if (layer >= 0) go.layer = layer;
            var col = go.AddComponent<BoxCollider2D>();
            col.size = size;
        }

        static GameObject Creer(string nom, Transform parent)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            return go;
        }
    }
}
