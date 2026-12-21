using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Strate 3 d'expedition : Mirevaux (LORE.md §4, §8, §10.1, §10.2, §12D).
    /// Le hameau voisin recense et ferme par Perrine Vaux il y a quarante ans — relie depuis
    /// la victoire du Bornage, avec borne de rappel permanente vers le Village.
    ///
    /// - Parvis Nord (0, +24) : Borne de Rappel permanente vers le Village + Stele du Greffe
    ///   (debloque le mot « RECENSER » dans le Carnet du Veilleur).
    /// - Rue Effacee (+16 -> -6) : facades plates sans interieur, bancs vides, dallages violets
    ///   de Vaudreuse coupes au couteau, 4 Slimes + 4 Chomps d'archive + 4 Trous-en-forme-de-gens.
    /// - La Place Vide Sud (0, -21) : boss de controle de zone « La Place Vide » (LaPlaceVide.cs :
    ///   tenir le cercle central jusqu'a 100 % face a 3 vagues d'echos et de Trous).
    /// </summary>
    public static class ConstruireMirevaux
    {
        public const string SCENE_MIREVAUX = "Assets/Scenes/Mirevaux.unity";
        const string DOSSIER_VILLAGE = "Assets/Art/Village60";
        const string DOSSIER_PERSOS = "Assets/Art/Personnages52";
        const string DOSSIER_MIREVAUX = DOSSIER_PERSOS + "/Mirevaux";
        const float MONDE_LARG = 88f;
        const float MONDE_HAUT = 80f;

        [MenuItem("Caution Anomaly/86. Construire la 3e zone : Mirevaux 52°")]
        public static void MenuConstruire() => Debug.Log("[Mirevaux] " + Construire());

        public static string Construire()
        {
            GenererSplatMapMirevaux();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ImporterSpritesMirevaux();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int layerMur = LayerMask.NameToLayer("Mur");
            int layerPropsSolide = LayerMask.NameToLayer("Props_Solide");
            if (layerPropsSolide < 0) layerPropsSolide = layerMur;
            int layerMob = LayerMask.NameToLayer("Mob");

            // 1. Camera principale 52° + SuiviCamera + PostFX parchemin-violet
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 8.4375f;
            cam.allowMSAA = false;
            cam.allowHDR = false;
            cam.backgroundColor = new Color(0.08f, 0.07f, 0.12f, 1f);
            cam.transparencySortMode = TransparencySortMode.CustomAxis;
            cam.transparencySortAxis = Vector3.up;
            camGo.transform.position = new Vector3(0f, 21f, -10f);
            camGo.AddComponent<AudioListener>();

            var suivi = camGo.AddComponent<SuiviCamera>();
            suivi.tempsRattrapage = 0.16f;
            suivi.decalage = new Vector2(0f, 0.5f);
            suivi.garderDansLaCarte = true;
            suivi.coinMin = new Vector2(-42f, -38f);
            suivi.coinMax = new Vector2( 42f,  38f);

            var postFx = camGo.AddComponent<PostFX>();
            postFx.postFxShader = Shader.Find("CautionAnomaly/PostFX");
            postFx.aberration = 0f;
            postFx.scanlineIntensity = 0f;
            postFx.vignetteIntensity = 0.96f;
            postFx.vignetteSoftness = 0.62f;
            postFx.saturation = 1f;
            postFx.contrast = 1f;
            postFx.tintAmount = 0.14f;
            postFx.tintColor = new Color(0.84f, 0.78f, 0.96f, 1f);
            postFx.intensifyNearAnomaly = false;

            // 2. Hierarchie
            var racine = new GameObject("Mirevaux_Monde");
            var solGrp = Creer("Sol", racine.transform).transform;
            var decorsGrp = Creer("Facades_et_Archives", racine.transform).transform;
            var foretGrp = Creer("Bordure_Effacee", racine.transform).transform;
            var ennemisGrp = Creer("Ennemis", racine.transform).transform;
            var ambianceGrp = Creer("Ambiance", racine.transform).transform;
            var mursGrp = Creer("Limites_Monde", racine.transform).transform;

            CreerTerrainMirevaux(solGrp);
            var matHalo = AssetDatabase.LoadAssetAtPath<Material>(DOSSIER_VILLAGE + "/Mat_HaloAdditif.mat");
            var spBlanc = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_UI + "/ui_blanc.png");
            var spAo = AssetDatabase.LoadAssetAtPath<Sprite>(DOSSIER_VILLAGE + "/Ombre_Contact_AO.png");

            GameObject PoserProp(Transform parent, string nom, string spritePath, string ombrePath, Vector2 pos, float scale,
                bool flip, float rayonCol, int layerCol, Color? tint = null, Vector2 aoScale = default, Vector2 boxCol = default)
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

                if (boxCol.x > 0f)
                {
                    if (layerCol >= 0) go.layer = layerCol;
                    var col = go.AddComponent<BoxCollider2D>();
                    col.size = boxCol;
                    col.offset = new Vector2(0f, boxCol.y * 0.5f);
                }
                else if (rayonCol > 0f)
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
                amb.frequence = 1.6f + idx * 0.18f;
                amb.dephasage = idx * 0.6f;
            }

            // 3. Parvis Nord : Borne de rappel permanente + Stele du Greffe de Mirevaux
            var borneNord = PoserProp(decorsGrp, "Borne_Retour_Village",
                DOSSIER_PERSOS + "/ForetPourpre/borne_rappel_52.png",
                DOSSIER_PERSOS + "/Ombres/borne_rappel_52_shadow.png",
                new Vector2(0f, 25.4f), 1.0f, false, 0.65f, layerPropsSolide, null, new Vector2(2.2f, 1.0f));
            var trigNord = Creer("Trigger_Retour_Nord", borneNord.transform);
            trigNord.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            var colRet = trigNord.AddComponent<BoxCollider2D>();
            colRet.isTrigger = true;
            colRet.size = new Vector2(3.6f, 2.6f);
            var portailNord = trigNord.AddComponent<PortailScene>();
            portailNord.sceneDestination = "Village";
            portailNord.pointApparition = "Sud";
            portailNord.conserverProgression = true;
            portailNord.demanderToucheE = true;
            portailNord.libelleDestination = "RETOURNER AU BOURG";
            PoserHalo("Halo_Borne_Nord", new Vector2(0f, 26.4f), 3.0f, new Color(0.76f, 0.72f, 1.00f, 0.76f), 1);

            var stele = PoserProp(decorsGrp, "Stele_Greffe_Mirevaux",
                DOSSIER_MIREVAUX + "/stele_greffe_52.png",
                DOSSIER_MIREVAUX + "/stele_greffe_52_shadow.png",
                new Vector2(-4.2f, 23.0f), 1.0f, false, 0.44f, layerPropsSolide);
            var trigStele = stele.AddComponent<CircleCollider2D>();
            trigStele.isTrigger = true;
            trigStele.radius = 2.4f;
            var dialStele = stele.AddComponent<NpcDialogue>();
            dialStele.npcName = "GREFFE DE MIREVAUX";
            dialStele.interactionRadius = 2.4f;
            dialStele.talkKey = Key.E;
            dialStele.autoStart = false;
            dialStele.entreeCarnet = "mot_recenser";
            dialStele.lines = new[]
            {
                "REGISTRE DE MIREVAUX — CLOTURE CONSIGNEE PAR PERRINE VAUX.",
                "TRENTE-QUATRE NOMS ARCHIVES. ZERO HABITANT RESTANT.",
                "AU SUD S'ETEND LA PLACE VIDE. TIENS LE CERCLE SI TU VEUX QU'ELLE RESPIRE."
            };

            // 4. Rue Effacee : 8 facades plates sans interieur + props delaves
            (Vector2 p, bool flip)[] facadesPos =
            {
                (new Vector2(-8.2f, 15.8f), false), (new Vector2( 8.2f, 15.2f), true),
                (new Vector2(-8.4f,  6.4f), false), (new Vector2( 8.4f,  5.8f), true),
                (new Vector2(-9.2f, -3.2f), false), (new Vector2( 9.2f, -3.2f), true),
                // Cadre de theatre autour de La Place Vide
                (new Vector2(-11.8f, -15.8f), false), (new Vector2(11.8f, -15.8f), true),
                (new Vector2(-11.4f, -26.8f), false), (new Vector2(11.4f, -26.8f), true),
            };
            for (int i = 0; i < facadesPos.Length; i++)
            {
                PoserProp(decorsGrp, "Facade_Mirevaux_" + (i + 1),
                    DOSSIER_MIREVAUX + "/facade_plate_mirevaux_52.png",
                    DOSSIER_MIREVAUX + "/facade_plate_mirevaux_52_shadow.png",
                    facadesPos[i].p, 1.0f, facadesPos[i].flip, 0f, layerPropsSolide,
                    null, new Vector2(3.4f, 0.8f), new Vector2(3.5f, 0.85f));
            }

            // Quelques bancs delaves et un puits asseche dans la rue effacee
            Color teinteDelavee = new Color(0.76f, 0.72f, 0.84f, 1f);
            PoserProp(decorsGrp, "Banc_Efface_1", DOSSIER_VILLAGE + "/Props/banc_bois.png",
                DOSSIER_VILLAGE + "/Ombres/banc_bois_shadow.png", new Vector2(-4.4f, 11.2f), 0.9f, false, 0.45f, layerPropsSolide, teinteDelavee);
            PoserProp(decorsGrp, "Banc_Efface_2", DOSSIER_VILLAGE + "/Props/banc_bois.png",
                DOSSIER_VILLAGE + "/Ombres/banc_bois_shadow.png", new Vector2(4.4f, 1.2f), 0.9f, true, 0.45f, layerPropsSolide, teinteDelavee);
            PoserProp(decorsGrp, "Puits_Asseche", DOSSIER_VILLAGE + "/Props/puits_pierre.png",
                DOSSIER_VILLAGE + "/Ombres/puits_pierre_shadow.png", new Vector2(-5.2f, -8.8f), 0.9f, false, 0.65f, layerPropsSolide, teinteDelavee);

            // 4 piliers violets aux angles de La Place Vide
            Vector2[] piliersPlace =
            {
                new Vector2(-8.0f, -14.2f), new Vector2(8.0f, -14.2f),
                new Vector2(-8.0f, -27.8f), new Vector2(8.0f, -27.8f),
            };
            for (int i = 0; i < piliersPlace.Length; i++)
            {
                PoserProp(decorsGrp, "Pilier_PlaceVide_" + (i + 1),
                    DOSSIER_PERSOS + "/ForetPourpre/ruine_pilier_52.png",
                    DOSSIER_PERSOS + "/Ombres/ruine_pilier_52_shadow.png",
                    piliersPlace[i], 0.95f, i % 2 == 1, 0.55f, layerPropsSolide,
                    new Color(0.86f, 0.80f, 0.98f, 1f), new Vector2(1.9f, 0.9f));
                PoserHalo("Halo_Pilier_M_" + i, piliersPlace[i] + new Vector2(0f, 0.7f), 2.4f,
                    new Color(0.70f, 0.46f, 1.00f, 0.55f), 10 + i);
            }

            // 5. Centre de La Place Vide (0, -21) : grand cercle de veillee au sol + borne victoire
            var centreGo = Creer("Centre_Place_Vide", decorsGrp);
            centreGo.transform.position = new Vector3(0f, -21.0f, 0f);

            var sceauPivot = Creer("Sceau_PlaceVide_Pivot", centreGo.transform);
            // Aplati a 52 degres : rayon visuel ~5.4 u (sprite 256 px a 24 PPU = 10.66 u de diametre)
            sceauPivot.transform.localScale = new Vector3(1.02f, 0.66f, 1f);
            var sceauAnneau = Creer("Sceau_Anneau", sceauPivot.transform);
            var srSceau = sceauAnneau.AddComponent<SpriteRenderer>();
            srSceau.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(DOSSIER_MIREVAUX + "/sceau_place_vide_52.png");
            srSceau.sortingLayerName = "Ombre_Sol";
            srSceau.sortingOrder = 3;
            srSceau.color = new Color(0.68f, 0.44f, 0.96f, 0.72f);

            var borneVictoire = PoserProp(decorsGrp, "Portail_Victoire_Village",
                DOSSIER_PERSOS + "/ForetPourpre/borne_rappel_52.png",
                DOSSIER_PERSOS + "/Ombres/borne_rappel_52_shadow.png",
                new Vector2(0f, -21.0f), 1.05f, false, 0f, -1, null, new Vector2(2.2f, 1.0f));
            var colVic = borneVictoire.AddComponent<BoxCollider2D>();
            colVic.isTrigger = true;
            colVic.size = new Vector2(3.4f, 2.6f);
            colVic.offset = new Vector2(0f, 0.7f);
            var portailVic = borneVictoire.AddComponent<PortailScene>();
            portailVic.sceneDestination = "Village";
            portailVic.pointApparition = "Sud";
            portailVic.conserverProgression = true;
            portailVic.demanderToucheE = true;
            portailVic.libelleDestination = "RENTRER VICTORIEUX AU BOURG";
            borneVictoire.SetActive(false);

            // 6. Bordure d'arbres delaves en peripherie
            var rng = new System.Random(20261221);
            var arbres = new List<Vector2>();
            for (int i = 0; i < 8000 && arbres.Count < 310; i++)
            {
                var p = new Vector2((float)(rng.NextDouble() * 80.0 - 40.0), (float)(rng.NextDouble() * 72.0 - 36.0));
                if (EstSurZoneJouable(p, 2.5f)) continue;
                if (facadesPos.Any(f => (f.p - p).sqrMagnitude < 10.0f)) continue;
                if (arbres.Any(a => (a - p).sqrMagnitude < 3.7f)) continue;

                string ess = rng.Next(10) < 6 ? "arbre_sapin" : "arbre_chene";
                float sc = 0.86f + (float)rng.NextDouble() * 0.28f;
                Color tint = new Color(
                    0.58f + (float)rng.NextDouble() * 0.10f,
                    0.55f + (float)rng.NextDouble() * 0.08f,
                    0.68f + (float)rng.NextDouble() * 0.12f,
                    1f);
                PoserProp(foretGrp, "Arbre_Mirevaux_" + arbres.Count,
                    DOSSIER_VILLAGE + "/Nature/" + ess + ".png",
                    DOSSIER_VILLAGE + "/Ombres/" + ess + "_shadow.png",
                    p, sc, rng.Next(2) == 0, 0.44f, layerPropsSolide, tint, new Vector2(1.6f, 0.9f));
                arbres.Add(p);
            }

            // 7. Hero_52 + HUD_Jeu + EventSystem
            var pfHero = AssetDatabase.LoadAssetAtPath<GameObject>(ConstruirePrefabsEtUi.DOSSIER_PREFAB + "/Hero_52.prefab");
            var pfHud = AssetDatabase.LoadAssetAtPath<GameObject>(ConstruirePrefabsEtUi.DOSSIER_PREFAB + "/HUD_Jeu.prefab");
            var hero = (GameObject)PrefabUtility.InstantiatePrefab(pfHero);
            hero.transform.position = new Vector3(0f, 21.0f, 0f);
            suivi.cible = hero.transform;

            var hud = (GameObject)PrefabUtility.InstantiatePrefab(pfHud);
            ConstruirePrefabsEtUi.RelierHeroEtHud(hero, hud);
            ConstruirePrefabsEtUi.AssurerEventSystem();

            var msgDisplay = hud.GetComponent<MessageDisplay>();
            if (msgDisplay != null)
            {
                msgDisplay.introMessage = "MIREVAUX — LE HAMEAU EFFACE";
                msgDisplay.introDuration = 3.5f;
            }
            var goMgr = hud.GetComponent<GameOverManager>();
            if (goMgr != null) goMgr.repriseAutorisee = false;

            // 8. Ennemis de la Rue Effacee (tous a > 10 u du spawn (0, 21))
            var pfSlime = AssetDatabase.LoadAssetAtPath<GameObject>(ConstruirePrefabsEtUi.DOSSIER_PREFAB + "/Slime_52.prefab");
            var pfChomp = AssetDatabase.LoadAssetAtPath<GameObject>(ConstruirePrefabsEtUi.DOSSIER_PREFAB + "/Chomp_52.prefab");
            var spTrou = AssetDatabase.LoadAssetAtPath<Sprite>(DOSSIER_MIREVAUX + "/trou_silhouette_52.png");
            var spTrouOmbre = AssetDatabase.LoadAssetAtPath<Sprite>(DOSSIER_MIREVAUX + "/trou_silhouette_52_shadow.png");
            Color teinteArchive = new Color(0.84f, 0.78f, 0.94f, 1f);

            Vector2[] slimesPos =
            {
                new Vector2(-2.6f, 9.8f), new Vector2(2.8f, 6.4f),
                new Vector2(-3.2f, -2.0f), new Vector2(3.2f, -6.4f),
            };
            for (int i = 0; i < slimesPos.Length; i++)
            {
                var s = (GameObject)PrefabUtility.InstantiatePrefab(pfSlime, ennemisGrp);
                s.name = "Slime_Mirevaux_" + (i + 1);
                s.transform.position = new Vector3(slimesPos[i].x, slimesPos[i].y, 0f);
                var mh = s.GetComponent<MobHealth>();
                if (mh != null) { mh.maxHealth = 120f; mh.xpReward = 40; }
                var sr = s.GetComponent<SpriteRenderer>();
                if (sr != null) sr.color = teinteArchive;
                var ai = s.GetComponent<MobBasic>();
                if (ai != null) { ai.Target = hero; ai.teinteRepos = teinteArchive; }
            }

            Vector2[] chompsPos =
            {
                new Vector2(2.6f, 9.4f), new Vector2(-2.8f, 2.2f),
                new Vector2(2.8f, -2.6f), new Vector2(-2.6f, -9.2f),
            };
            for (int i = 0; i < chompsPos.Length; i++)
            {
                var c = (GameObject)PrefabUtility.InstantiatePrefab(pfChomp, ennemisGrp);
                c.name = "Chomp_Mirevaux_" + (i + 1);
                c.transform.position = new Vector3(chompsPos[i].x, chompsPos[i].y, 0f);
                var mh = c.GetComponent<MobHealth>();
                if (mh != null) { mh.maxHealth = 155f; mh.xpReward = 50; }
                var sr = c.GetComponent<SpriteRenderer>();
                if (sr != null) sr.color = teinteArchive;
                var ai = c.GetComponent<MobChomp>();
                if (ai != null) { ai.Target = hero; ai.teinteRepos = teinteArchive; }
            }

            // 4 Trous-en-forme-de-gens postes devant les facades effacees
            Vector2[] trousPos =
            {
                new Vector2(-4.8f, 13.8f), new Vector2(4.8f, 4.2f),
                new Vector2(-5.0f, -4.6f), new Vector2(5.0f, -9.8f),
            };
            for (int i = 0; i < trousPos.Length; i++)
            {
                var t = Creer("Trou_Silhouette_" + (i + 1), ennemisGrp);
                t.tag = "Mob";
                if (layerMob >= 0) t.layer = layerMob;
                t.transform.position = new Vector3(trousPos[i].x, trousPos[i].y, 0f);
                var sr = t.AddComponent<SpriteRenderer>();
                sr.sprite = spTrou;
                sr.sortingLayerName = "Props";
                sr.sortingOrder = 0;
                sr.spriteSortPoint = SpriteSortPoint.Pivot;
                if (spTrouOmbre != null)
                {
                    var sh = Creer("Ombre", t.transform);
                    var srSh = sh.AddComponent<SpriteRenderer>();
                    srSh.sprite = spTrouOmbre;
                    srSh.sortingLayerName = "Ombre_Sol";
                    srSh.sortingOrder = 1;
                    srSh.spriteSortPoint = SpriteSortPoint.Pivot;
                }
                var rb = t.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;
                var col = t.AddComponent<CircleCollider2D>();
                col.radius = 0.48f;
                col.offset = new Vector2(0f, 0.55f);
                var mh = t.AddComponent<MobHealth>();
                mh.maxHealth = 95f;
                mh.currentHealth = 95f;
                mh.xpReward = 45;
                t.AddComponent<TrouSilhouette>();
            }

            // 9. GameManager + LaPlaceVide + Musiques
            var gm = new GameObject("GameManager_Mirevaux");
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

            var pv = gm.AddComponent<LaPlaceVide>();
            pv.centrePlace = centreGo.transform;
            pv.rayonZone = 5.4f;
            pv.sceauSol = srSceau;
            pv.portailVictoire = borneVictoire;
            pv.prefabSlime = pfSlime;
            pv.prefabChomp = pfChomp;
            pv.spriteTrou = spTrou;
            pv.spriteOmbreTrou = spTrouOmbre;
            pv.ambientMusic = CreerPiste("Musique_Exploration", "Assets/Musique/Sun Tribe.ogg", true, true, 0.40f);
            pv.bossMusic = CreerPiste("Musique_Boss", "Assets/Musique/Boss Battle #3 V2.wav", true, false, 0.52f);
            pv.victoryMusic = CreerPiste("Musique_Victoire", "Assets/Musique/Victory.mp3", false, false, 0.55f);

            // 10. Murs peripheriques
            CreerMur(mursGrp, "Mur_Nord",  new Vector2(  0f,  29.5f), new Vector2(84f, 2f), layerMur);
            CreerMur(mursGrp, "Mur_Sud",   new Vector2(  0f, -32.5f), new Vector2(84f, 2f), layerMur);
            CreerMur(mursGrp, "Mur_Ouest", new Vector2(-36f,   0.0f), new Vector2(2f, 68f), layerMur);
            CreerMur(mursGrp, "Mur_Est",   new Vector2( 36f,   0.0f), new Vector2(2f, 68f), layerMur);

            EditorSceneManager.SaveScene(scene, SCENE_MIREVAUX);
            AssurerDansBuildSettings(SCENE_MIREVAUX);
            AssetDatabase.SaveAssets();
            return $"Mirevaux.unity creee et ajoutee au build ({arbres.Count} arbres, {facadesPos.Length} facades plates, 12 ennemis + La Place Vide).";
        }

        static void AssurerDansBuildSettings(string scenePath)
        {
            var list = EditorBuildSettings.scenes.ToList();
            var exist = list.FirstOrDefault(s => s.path == scenePath);
            if (exist == null)
            {
                list.Add(new EditorBuildSettingsScene(scenePath, true));
                EditorBuildSettings.scenes = list.ToArray();
            }
            else if (!exist.enabled)
            {
                exist.enabled = true;
                EditorBuildSettings.scenes = list.ToArray();
            }
        }

        static void ImporterSpritesMirevaux()
        {
            ConfigurerSprite(DOSSIER_MIREVAUX + "/facade_plate_mirevaux_52.png", new Vector2(0.5f, 0.04f), 64f, FilterMode.Point);
            ConfigurerSprite(DOSSIER_MIREVAUX + "/facade_plate_mirevaux_52_shadow.png", new Vector2(0.5f, 0.04f), 64f, FilterMode.Bilinear);
            ConfigurerSprite(DOSSIER_MIREVAUX + "/trou_silhouette_52.png", new Vector2(0.5f, 0.05f), 100f, FilterMode.Point);
            ConfigurerSprite(DOSSIER_MIREVAUX + "/trou_silhouette_52_shadow.png", new Vector2(0.5f, 0.05f), 100f, FilterMode.Bilinear);
            ConfigurerSprite(DOSSIER_MIREVAUX + "/stele_greffe_52.png", new Vector2(0.5f, 0.05f), 100f, FilterMode.Point);
            ConfigurerSprite(DOSSIER_MIREVAUX + "/stele_greffe_52_shadow.png", new Vector2(0.5f, 0.05f), 100f, FilterMode.Bilinear);
            ConfigurerSprite(DOSSIER_MIREVAUX + "/sceau_place_vide_52.png", new Vector2(0.5f, 0.5f), 24f, FilterMode.Point);
        }

        static void ConfigurerSprite(string chemin, Vector2 pivot, float ppu, FilterMode filtre)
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

        static float SmoothEdge(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static bool EstSurZoneJouable(Vector2 p, float marge)
        {
            // Parvis Nord
            if (Vector2.Distance(p, new Vector2(0f, 23.2f)) < 6.2f + marge) return true;
            // Rue Effacee droite bordee de facades
            if (Mathf.Abs(p.x) < 6.4f + marge && p.y >= -13f && p.y <= 24f) return true;
            // La Place Vide Sud (large parvis carre/octogonal)
            if (Vector2.Distance(p, new Vector2(0f, -21f)) < 11.4f + marge) return true;
            return false;
        }

        static void GenererSplatMapMirevaux()
        {
            Directory.CreateDirectory(DOSSIER_MIREVAUX);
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

                    float n = (Mathf.PerlinNoise((wx + 120f) * 0.16f, (wy + 120f) * 0.16f) - 0.5f) * 0.7f;
                    // Rue centrale rectiligne de Mirevaux
                    float rTerre = 1f - SmoothEdge(3.4f, 5.2f, Mathf.Abs(wx) + n * 0.55f);
                    if (wy > 26.5f || wy < -30f) rTerre = 0f;

                    // Decoupe nette de dallages violets de Vaudreuse (LORE.md §12D : geometrique !)
                    float gDalles = 0f;
                    // Parvis Nord du Greffe
                    if (Mathf.Abs(wx) < 4.5f && wy > 21.0f && wy < 26.2f) gDalles = 1f;
                    // Deux bandes geometriques de Vaudreuse qui percent a travers la rue effacee
                    if (Mathf.Abs(wx) < 4.8f && wy > 7.5f && wy < 12.2f) gDalles = 1f;
                    if (Mathf.Abs(wx) < 4.8f && wy > -5.5f && wy < -0.8f) gDalles = 1f;
                    // Grande Place Vide au Sud (carre franc 18x16 u)
                    float dxPlace = Mathf.Max(Mathf.Abs(wx) - 8.8f, Mathf.Abs(wy + 21f) - 7.8f);
                    gDalles = Mathf.Max(gDalles, 1f - SmoothEdge(-0.4f, 0.8f, dxPlace));

                    rTerre = Mathf.Max(rTerre, gDalles);
                    float bSousBois = EstSurZoneJouable(p, 0.8f) ? 0.25f : 0.92f;

                    px[y * w + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(rTerre) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(gDalles) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(bSousBois) * 255f),
                        0);
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            string path = DOSSIER_MIREVAUX + "/SplatMap_Mirevaux.png";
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

        static void CreerTerrainMirevaux(Transform parent)
        {
            var shader = Shader.Find("CautionAnomaly/VillageTerrain25D");
            if (shader == null) throw new InvalidOperationException("Shader CautionAnomaly/VillageTerrain25D introuvable.");

            string matPath = DOSSIER_MIREVAUX + "/Mat_MirevauxTerrain.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else mat.shader = shader;

            mat.SetTexture("_SplatTex", AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_MIREVAUX + "/SplatMap_Mirevaux.png"));
            mat.SetTexture("_HerbeTex", AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_VILLAGE + "/Sol/sol_herbe_lisse_512.png"));
            mat.SetTexture("_TerreTex", AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_VILLAGE + "/Sol/sol_terre_lisse_512.png"));
            mat.SetTexture("_PaveTex",  AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_VILLAGE + "/Sol/sol_dalles_irregulieres_512.png"));
            mat.SetVector("_WorldOrigin", new Vector4(-MONDE_LARG * 0.5f, -MONDE_HAUT * 0.5f, MONDE_LARG, MONDE_HAUT));
            mat.SetColor("_TeinteHerbe", new Color(0.48f, 0.46f, 0.54f, 1f));
            mat.SetColor("_TeinteTerre", new Color(0.76f, 0.72f, 0.68f, 1f));
            mat.SetColor("_TeinteDalles", new Color(0.64f, 0.52f, 0.82f, 1f));
            EditorUtility.SetDirty(mat);

            var go = Creer("Sol_Mirevaux", parent);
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
