using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CautionAnomaly.Effets;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Strate 2 d'expedition : Le Bornage (LORE.md §10.1, §10.2, §12D).
    /// Reliee depuis la victoire de la Foret Pourpre, avec borne de rappel permanente vers le Village.
    ///
    /// - Parvis Nord (0, +24) : arrivee, Borne de Rappel permanente vers le Village, Stele du Bornage
    ///   (debloque le mot « SUPERPOSITION » dans le Carnet du Veilleur).
    /// - Allee des Tombes & Double Parvis des Veillees (+16 -> -8) : tombes anciennes, piliers de
    ///   Vaudreuse et dallages violets superposes, 6 Slime spectraux (105 PV) + 8 Chomp spectraux (135 PV).
    /// - Sanctuaire du Convoi Sud (0, -21) : grand parvis dalle, Boss « Le Convoi » (duo synchronise
    ///   Le_Convoi_Tete 560 PV + Le_Convoi_Suite 480 PV), BossManager + ArenaTrigger + Borne de retour.
    /// </summary>
    public static class ConstruireLeBornage
    {
        public const string SCENE_BORNAGE = "Assets/Scenes/LeBornage.unity";
        const string DOSSIER_VILLAGE = "Assets/Art/Village60";
        const string DOSSIER_PERSOS = "Assets/Art/Personnages52";
        const string DOSSIER_BORNAGE = DOSSIER_PERSOS + "/LeBornage";
        const string TOMBES = "Assets/TileSheet/Props/props/PF Props Gravestone ";
        const float MONDE_LARG = 84f;
        const float MONDE_HAUT = 76f;

        [MenuItem("Caution Anomaly/85. Construire la 2e zone : Le Bornage 52°")]
        public static void MenuConstruire() => Debug.Log("[LeBornage] " + Construire());

        public static string Construire()
        {
            GenererSplatMapBornage();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int layerMur = LayerMask.NameToLayer("Mur");
            int layerPropsSolide = LayerMask.NameToLayer("Props_Solide");
            if (layerPropsSolide < 0) layerPropsSolide = layerMur;

            // 1. Camera principale (52° CustomAxis Y-sorting + SuiviCamera + PostFX argent-violet)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 8.4375f;
            cam.allowMSAA = false;
            cam.allowHDR = false;
            cam.backgroundColor = new Color(0.09f, 0.09f, 0.14f, 1f);
            cam.transparencySortMode = TransparencySortMode.CustomAxis;
            cam.transparencySortAxis = Vector3.up;
            camGo.transform.position = new Vector3(0f, 21f, -10f);
            camGo.AddComponent<AudioListener>();

            var suivi = camGo.AddComponent<SuiviCamera>();
            suivi.tempsRattrapage = 0.16f;
            suivi.decalage = new Vector2(0f, 0.5f);
            suivi.garderDansLaCarte = true;
            suivi.coinMin = new Vector2(-40f, -36f);
            suivi.coinMax = new Vector2( 40f,  36f);

            var postFx = camGo.AddComponent<PostFX>();
            postFx.postFxShader = Shader.Find("CautionAnomaly/PostFX");
            postFx.aberration = 0f; // coupee pour garder la grille pixel art nette (2f9c6ae)
            postFx.scanlineIntensity = 0f;
            postFx.vignetteIntensity = 0.96f;
            postFx.vignetteSoftness = 0.62f;
            postFx.saturation = 1f;
            postFx.contrast = 1f;
            postFx.tintAmount = 0.14f;
            postFx.tintColor = new Color(0.80f, 0.78f, 1.00f, 1f);
            postFx.intensifyNearAnomaly = false;

            // 2. Hierarchie monde
            var racine = new GameObject("LeBornage_Monde");
            var solGrp = Creer("Sol", racine.transform).transform;
            var decorsGrp = Creer("Tombes_et_Ruines", racine.transform).transform;
            var foretGrp = Creer("Foret_Bordure", racine.transform).transform;
            var ennemisGrp = Creer("Ennemis", racine.transform).transform;
            var ambianceGrp = Creer("Ambiance", racine.transform).transform;
            var mursGrp = Creer("Limites_Monde", racine.transform).transform;

            CreerTerrainBornage(solGrp);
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
                amb.frequence = 1.7f + idx * 0.2f;
                amb.dephasage = idx * 0.7f;
            }

            void PoserTombe(Vector2 pos, string sorte)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TOMBES + sorte + ".prefab");
                if (prefab == null) return;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                go.transform.SetParent(decorsGrp, false);
                go.transform.position = new Vector3(pos.x, pos.y, 0f);
                foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>())
                {
                    sr.sortingLayerName = "Props";
                    sr.spriteSortPoint = SpriteSortPoint.Pivot;
                    sr.color = new Color(0.86f, 0.84f, 0.96f, 1f);
                }
            }

            // 3. Parvis Nord : Borne de rappel permanente vers le Village + Stele du Bornage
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
            PoserHalo("Halo_Borne_Nord", new Vector2(0f, 26.4f), 3.0f, new Color(0.62f, 0.82f, 1.00f, 0.78f), 1);

            // Stele du Bornage (plaque du Consignat + lore superposition)
            var stele = PoserProp(decorsGrp, "Stele_Du_Bornage",
                DOSSIER_VILLAGE + "/Props/plaque_consignat.png",
                DOSSIER_VILLAGE + "/Ombres/plaque_consignat_shadow.png",
                new Vector2(-4.2f, 23.0f), 0.95f, false, 0.42f, layerPropsSolide);
            var trigStele = stele.AddComponent<CircleCollider2D>();
            trigStele.isTrigger = true;
            trigStele.radius = 2.4f;
            var dialStele = stele.AddComponent<NpcDialogue>();
            dialStele.npcName = "BORNE DU BORNAGE";
            dialStele.interactionRadius = 2.4f;
            dialStele.talkKey = Key.E;
            dialStele.autoStart = false;
            dialStele.entreeCarnet = "mot_superposition";
            dialStele.lines = new[]
            {
                "LE BORNAGE — VEILLEE INTERROMPUE.",
                "ICI LES DALLES DE VAUDREUSE PERCENT SOUS LES TOMBES DU VAL.",
                "LES DEUX PLANS SE SUPERPOSENT. TIENS TON TERRAIN DEVANT LE CONVOI."
            };

            // Lanternes froides a l'entree
            foreach (float lx in new[] { -4.4f, 4.4f })
            {
                PoserProp(decorsGrp, lx < 0 ? "Lanterne_G" : "Lanterne_D",
                    DOSSIER_VILLAGE + "/Props/lanterne_rue.png", DOSSIER_VILLAGE + "/Ombres/lanterne_rue_shadow.png",
                    new Vector2(lx, 20.5f), 0.95f, lx > 0, 0.28f, layerPropsSolide, new Color(0.86f, 0.86f, 0.98f, 1f));
                PoserHalo("Halo_Lant_" + (lx < 0 ? "G" : "D"), new Vector2(lx * 0.92f, 21.7f), 2.1f,
                    new Color(0.76f, 0.74f, 1.00f, 0.75f), lx < 0 ? 2 : 3);
            }

            // 4. Tombes anciennes & piliers de ruines le long de l'allee et des deux parvis
            (Vector2 p, string s)[] tombesPos =
            {
                (new Vector2(-6.2f, 15.2f), "A"), (new Vector2(6.0f, 14.5f), "B"),
                (new Vector2(-7.8f, 9.6f), "C"),  (new Vector2(7.6f, 8.2f), "A"),
                (new Vector2(-15.5f, 1.0f), "B"), (new Vector2(-14.2f, -6.5f), "C"),
                (new Vector2(15.5f, 1.0f), "A"),  (new Vector2(14.2f, -6.5f), "B"),
                (new Vector2(-5.5f, -7.2f), "C"), (new Vector2(5.5f, -7.2f), "A"),
                (new Vector2(-10.2f, -18.5f), "B"), (new Vector2(10.2f, -18.5f), "C"),
                (new Vector2(-8.8f, -25.2f), "A"),  (new Vector2(8.8f, -25.2f), "B"),
            };
            foreach (var (p, s) in tombesPos) PoserTombe(p, s);

            Vector2[] piliersPos =
            {
                new Vector2(-6.6f, 12.2f), new Vector2(6.6f, 11.4f),
                new Vector2(-13.8f, -2.5f), new Vector2(13.8f, -2.5f),
                new Vector2(-8.2f, -13.5f), new Vector2(8.2f, -13.5f),
                new Vector2(-10.5f, -22.5f), new Vector2(10.5f, -22.5f),
            };
            for (int i = 0; i < piliersPos.Length; i++)
            {
                PoserProp(decorsGrp, "Pilier_Bornage_" + (i + 1),
                    DOSSIER_PERSOS + "/ForetPourpre/ruine_pilier_52.png",
                    DOSSIER_PERSOS + "/Ombres/ruine_pilier_52_shadow.png",
                    piliersPos[i], 0.95f, i % 2 == 1, 0.55f, layerPropsSolide,
                    new Color(0.84f, 0.82f, 0.98f, 1f), new Vector2(1.9f, 0.9f));
                PoserHalo("Halo_Pilier_" + i, piliersPos[i] + new Vector2(0f, 0.6f), 2.2f,
                    new Color(0.68f, 0.42f, 0.98f, 0.50f), 10 + i);
            }

            // Monolithe central du Sanctuaire Sud (0, -26.5) + Portail de victoire vers le Village
            var cristal = PoserProp(decorsGrp, "Monolithe_Bornage",
                DOSSIER_PERSOS + "/ForetPourpre/anomalie_cristal_52.png",
                DOSSIER_PERSOS + "/Ombres/anomalie_cristal_52_shadow.png",
                new Vector2(0f, -26.2f), 1.3f, false, 1.15f, layerPropsSolide,
                new Color(0.86f, 0.80f, 1.00f, 1f), new Vector2(3.4f, 1.6f));
            var pulse = cristal.AddComponent<AnomalyPulse>();
            pulse.amplitudeEchelle = 0.05f;
            pulse.vitesse = 0.55f;
            pulse.rotation = 0f;
            pulse.faireTournerLesEnfants = false;
            postFx.cibleAnomalie = cristal.transform;
            PoserHalo("Halo_Monolithe", new Vector2(0f, -24.8f), 6.0f, new Color(0.68f, 0.44f, 1.00f, 0.82f), 4);

            // Sorties de victoire (desactivees jusqu'a la chute du Convoi) :
            // retour victorieux au Village OU descente vers la 3e strate (Mirevaux).
            var sortiesVictoire = Creer("Sorties_Victoire", decorsGrp);

            var borneVictoire = PoserProp(sortiesVictoire.transform, "Portail_Victoire_Village",
                DOSSIER_PERSOS + "/ForetPourpre/borne_rappel_52.png",
                DOSSIER_PERSOS + "/Ombres/borne_rappel_52_shadow.png",
                new Vector2(-4.4f, -21.8f), 1.0f, false, 0f, -1, null, new Vector2(2.2f, 1.0f));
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

            var borneMirevaux = PoserProp(sortiesVictoire.transform, "Portail_Vers_Mirevaux",
                DOSSIER_PERSOS + "/ForetPourpre/borne_rappel_52.png",
                DOSSIER_PERSOS + "/Ombres/borne_rappel_52_shadow.png",
                new Vector2(4.4f, -21.8f), 1.0f, true, 0f, -1, new Color(0.84f, 0.72f, 1.00f, 1f), new Vector2(2.2f, 1.0f));
            var colMir = borneMirevaux.AddComponent<BoxCollider2D>();
            colMir.isTrigger = true;
            colMir.size = new Vector2(3.4f, 2.6f);
            colMir.offset = new Vector2(0f, 0.7f);
            var portailMir = borneMirevaux.AddComponent<PortailScene>();
            portailMir.sceneDestination = "Mirevaux";
            portailMir.pointApparition = "Nord";
            portailMir.conserverProgression = true;
            portailMir.demanderToucheE = true;
            portailMir.libelleDestination = "ENTRER DANS MIREVAUX";

            sortiesVictoire.SetActive(false);

            // 5. Foret brumeuse dense en peripherie (teintes argent-ardoise-violet)
            var rng = new System.Random(20261220);
            var arbres = new List<Vector2>();
            for (int i = 0; i < 8000 && arbres.Count < 340; i++)
            {
                var p = new Vector2((float)(rng.NextDouble() * 76.0 - 38.0), (float)(rng.NextDouble() * 68.0 - 34.0));
                if (EstSurZoneJouable(p, 2.3f)) continue;
                if (piliersPos.Any(r => (r - p).sqrMagnitude < 5.0f)) continue;
                if (arbres.Any(a => (a - p).sqrMagnitude < 3.6f)) continue;

                string ess = rng.Next(10) < 7 ? "arbre_sapin" : "arbre_chene";
                float sc = 0.88f + (float)rng.NextDouble() * 0.30f;
                Color tint = new Color(
                    0.66f + (float)rng.NextDouble() * 0.10f,
                    0.68f + (float)rng.NextDouble() * 0.10f,
                    0.84f + (float)rng.NextDouble() * 0.12f,
                    1f);
                PoserProp(foretGrp, "Arbre_Bornage_" + arbres.Count,
                    DOSSIER_VILLAGE + "/Nature/" + ess + ".png",
                    DOSSIER_VILLAGE + "/Ombres/" + ess + "_shadow.png",
                    p, sc, rng.Next(2) == 0, 0.44f, layerPropsSolide, tint, new Vector2(1.6f, 0.9f));
                arbres.Add(p);
            }

            // Rochers moussus en lisiere
            int nbRochers = 0;
            for (int i = 0; i < 700 && nbRochers < 24; i++)
            {
                var p = new Vector2((float)(rng.NextDouble() * 54.0 - 27.0), (float)(rng.NextDouble() * 56.0 - 28.0));
                if (EstSurZoneJouable(p, 0.8f) || !EstSurZoneJouable(p, 4.4f)) continue;
                if (arbres.Any(a => (a - p).sqrMagnitude < 2.2f)) continue;
                PoserProp(foretGrp, "Rocher_Bornage_" + nbRochers,
                    DOSSIER_VILLAGE + "/Nature/rochers_moussus.png",
                    DOSSIER_VILLAGE + "/Ombres/rochers_moussus_shadow.png",
                    p, 0.85f, rng.Next(2) == 0, 0.42f, layerPropsSolide, new Color(0.76f, 0.78f, 0.94f, 1f));
                nbRochers++;
            }

            // 6. Hero_52 + HUD_Jeu + EventSystem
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
                msgDisplay.introMessage = "LE BORNAGE — LES TOMBES ANCIENNES";
                msgDisplay.introDuration = 3.5f;
            }
            var goMgr = hud.GetComponent<GameOverManager>();
            if (goMgr != null) goMgr.repriseAutorisee = false;

            // 7. Ennemis de la 2e strate (tous a > 10 u du spawn (0, 21))
            var pfSlime = AssetDatabase.LoadAssetAtPath<GameObject>(ConstruirePrefabsEtUi.DOSSIER_PREFAB + "/Slime_52.prefab");
            var pfChomp = AssetDatabase.LoadAssetAtPath<GameObject>(ConstruirePrefabsEtUi.DOSSIER_PREFAB + "/Chomp_52.prefab");
            var pfBossSlime = AssetDatabase.LoadAssetAtPath<GameObject>(ConstruirePrefabsEtUi.DOSSIER_PREFAB + "/Boss_Slime_52.prefab");
            var pfBossChomp = AssetDatabase.LoadAssetAtPath<GameObject>(ConstruirePrefabsEtUi.DOSSIER_PREFAB + "/Boss_Chomp_52.prefab");

            Color teinteSpectre = new Color(0.84f, 0.80f, 1.00f, 1f);

            Vector2[] slimesPos =
            {
                new Vector2(-3.2f, 10.2f), new Vector2(3.4f, 7.2f),
                new Vector2(-10.5f, -1.2f), new Vector2(10.5f, -1.2f),
                new Vector2(-3.8f, -6.2f), new Vector2(3.8f, -6.2f),
            };
            for (int i = 0; i < slimesPos.Length; i++)
            {
                var s = (GameObject)PrefabUtility.InstantiatePrefab(pfSlime, ennemisGrp);
                s.name = "Slime_Bornage_" + (i + 1);
                s.transform.position = new Vector3(slimesPos[i].x, slimesPos[i].y, 0f);
                var mh = s.GetComponent<MobHealth>();
                if (mh != null) { mh.maxHealth = 105f; mh.xpReward = 35; }
                var sr = s.GetComponent<SpriteRenderer>();
                if (sr != null) sr.color = teinteSpectre;
                var ai = s.GetComponent<MobBasic>();
                if (ai != null) ai.Target = hero;
            }

            Vector2[] chompsPos =
            {
                new Vector2(2.8f, 10.0f), new Vector2(-3.2f, 4.4f),
                new Vector2(-11.2f, -4.4f), new Vector2(-7.2f, -2.0f),
                new Vector2(11.2f, -4.4f), new Vector2(7.2f, -2.0f),
                new Vector2(-2.2f, -9.2f), new Vector2(2.2f, -9.2f),
            };
            for (int i = 0; i < chompsPos.Length; i++)
            {
                var c = (GameObject)PrefabUtility.InstantiatePrefab(pfChomp, ennemisGrp);
                c.name = "Chomp_Bornage_" + (i + 1);
                c.transform.position = new Vector3(chompsPos[i].x, chompsPos[i].y, 0f);
                var mh = c.GetComponent<MobHealth>();
                if (mh != null) { mh.maxHealth = 135f; mh.xpReward = 45; }
                var sr = c.GetComponent<SpriteRenderer>();
                if (sr != null) sr.color = teinteSpectre;
                var ai = c.GetComponent<MobChomp>();
                if (ai != null) ai.Target = hero;
            }

            // Boss de fin de strate : LE CONVOI (duo synchronise aux sprites spectraux dedies + lien EffetConvoi)
            ImporterSpritesConvoi();
            var acConvoiSuite = ConstruireAnimatorConvoi("Le_Convoi_Suite",
                DOSSIER_BORNAGE + "/convoi_suite_52.png", DOSSIER_BORNAGE + "/convoi_suite_52_2.png");
            var acConvoiTete = ConstruireAnimatorConvoi("Le_Convoi_Tete",
                DOSSIER_BORNAGE + "/convoi_tete_52.png", DOSSIER_BORNAGE + "/convoi_tete_52_2.png");
            var spSceau = AssetDatabase.LoadAssetAtPath<Sprite>(DOSSIER_BORNAGE + "/sceau_convoi_52.png");

            (Transform sceau, SpriteRenderer halo) HabillerBossConvoi(GameObject boss, float echelleSceau, float tailleHalo, float yHalo)
            {
                Transform sceauRot = null;
                if (spSceau != null)
                {
                    // Parent aplati a 52 degres pour que la rotation locale Z de l'enfant reste en ellipse au sol.
                    var piv = Creer("Sceau_Pivot", boss.transform);
                    piv.transform.localPosition = new Vector3(0f, 0.12f, 0f);
                    piv.transform.localScale = new Vector3(echelleSceau, echelleSceau * 0.58f, 1f);
                    var anneau = Creer("Sceau_Anneau", piv.transform);
                    var srS = anneau.AddComponent<SpriteRenderer>();
                    srS.sprite = spSceau;
                    srS.sortingLayerName = "Ombre_Sol";
                    srS.sortingOrder = 3;
                    srS.color = new Color(0.44f, 0.94f, 1.00f, 0.68f);
                    sceauRot = anneau.transform;
                }

                SpriteRenderer srHalo = null;
                if (matHalo != null && spBlanc != null)
                {
                    var h = Creer("Halo_Convoi", boss.transform);
                    h.transform.localPosition = new Vector3(0f, yHalo, 0f);
                    h.transform.localScale = new Vector3(tailleHalo, tailleHalo, 1f);
                    srHalo = h.AddComponent<SpriteRenderer>();
                    srHalo.sprite = spBlanc;
                    srHalo.sharedMaterial = matHalo;
                    srHalo.color = new Color(0.52f, 0.90f, 1.00f, 0.56f);
                    srHalo.sortingLayerName = "Props";
                    srHalo.sortingOrder = 14;
                }
                return (sceauRot, srHalo);
            }

            var convoiSuite = (GameObject)PrefabUtility.InstantiatePrefab(pfBossSlime, ennemisGrp);
            convoiSuite.name = "Le_Convoi_Suite";
            convoiSuite.transform.position = new Vector3(-4.2f, -20.5f, 0f);
            var mhSuite = convoiSuite.GetComponent<MobHealth>();
            if (mhSuite != null) { mhSuite.maxHealth = 480f; mhSuite.xpReward = 180; }
            var srSuite = convoiSuite.GetComponent<SpriteRenderer>();
            if (srSuite != null)
            {
                srSuite.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(DOSSIER_BORNAGE + "/convoi_suite_52.png");
                srSuite.color = Color.white;
            }
            var animSuite = convoiSuite.GetComponent<Animator>();
            if (animSuite != null && acConvoiSuite != null) animSuite.runtimeAnimatorController = acConvoiSuite;
            if (convoiSuite.GetComponent<MobBasic>() != null) convoiSuite.GetComponent<MobBasic>().Target = hero;
            var (sceauSuite, haloSuite) = HabillerBossConvoi(convoiSuite, 1.55f, 3.2f, 0.85f);

            var convoiTete = (GameObject)PrefabUtility.InstantiatePrefab(pfBossChomp, ennemisGrp);
            convoiTete.name = "Le_Convoi_Tete";
            convoiTete.transform.position = new Vector3(4.2f, -20.5f, 0f);
            var mhTete = convoiTete.GetComponent<MobHealth>();
            if (mhTete != null) { mhTete.maxHealth = 560f; mhTete.xpReward = 200; }
            var srTete = convoiTete.GetComponent<SpriteRenderer>();
            if (srTete != null)
            {
                srTete.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(DOSSIER_BORNAGE + "/convoi_tete_52.png");
                srTete.color = Color.white;
            }
            var animTete = convoiTete.GetComponent<Animator>();
            if (animTete != null && acConvoiTete != null) animTete.runtimeAnimatorController = acConvoiTete;
            if (convoiTete.GetComponent<MobChomp>() != null) convoiTete.GetComponent<MobChomp>().Target = hero;
            var (sceauTete, haloTete) = HabillerBossConvoi(convoiTete, 1.48f, 3.4f, 0.95f);

            // 8. GameManager + BossManager + EffetConvoi + Musiques + ArenaTrigger
            var gm = new GameObject("GameManager_LeBornage");
            gm.AddComponent<JuiceCombat>();
            var effetConvoi = gm.AddComponent<EffetConvoi>();
            effetConvoi.tete = mhTete;
            effetConvoi.suite = mhSuite;
            effetConvoi.sceauTete = sceauTete;
            effetConvoi.sceauSuite = sceauSuite;
            effetConvoi.haloTete = haloTete;
            effetConvoi.haloSuite = haloSuite;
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
            bm.bosses = new[] { mhSuite, mhTete };
            bm.ambientMusic = CreerPiste("Musique_Exploration", "Assets/Musique/Sun Tribe.ogg", true, true, 0.42f);
            bm.bossMusic = CreerPiste("Musique_Boss", "Assets/Musique/Boss Battle #3 V2.wav", true, false, 0.52f);
            bm.victoryMusic = CreerPiste("Musique_Victoire", "Assets/Musique/Victory.mp3", false, false, 0.55f);
            bm.arenaMessage = "LE CONVOI — LES DEUX PLANS SE SUPERPOSENT";
            bm.victoryMessage = "VEILLEE DU BORNAGE TENUE";
            bm.messageSortie = "LES BORNES VERS LE BOURG ET MIREVAUX SONT OUVERTES";
            bm.portailVictoire = sortiesVictoire;

            var arenaGo = Creer("Trigger_Arene_Convoi", gm.transform);
            arenaGo.transform.position = new Vector3(0f, -12.2f, 0f);
            var arenaCol = arenaGo.AddComponent<BoxCollider2D>();
            arenaCol.isTrigger = true;
            arenaCol.size = new Vector2(15f, 2.4f);
            arenaGo.AddComponent<ArenaTrigger>();

            // 9. Murs peripheriques
            CreerMur(mursGrp, "Mur_Nord",  new Vector2(  0f,  29.5f), new Vector2(80f, 2f), layerMur);
            CreerMur(mursGrp, "Mur_Sud",   new Vector2(  0f, -31.5f), new Vector2(80f, 2f), layerMur);
            CreerMur(mursGrp, "Mur_Ouest", new Vector2(-34f,   0.0f), new Vector2(2f, 66f), layerMur);
            CreerMur(mursGrp, "Mur_Est",   new Vector2( 34f,   0.0f), new Vector2(2f, 66f), layerMur);

            EditorSceneManager.SaveScene(scene, SCENE_BORNAGE);
            AssurerDansBuildSettings(SCENE_BORNAGE);
            AssetDatabase.SaveAssets();
            return $"LeBornage.unity creee et ajoutee au build ({arbres.Count} arbres, {tombesPos.Length} tombes, 14 ennemis + Le Convoi).";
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

        static float DistanceSentier(Vector2 p)
        {
            (Vector2 a, Vector2 b)[] segs =
            {
                (new Vector2(0f, 26f), new Vector2(0f, 16f)),
                (new Vector2(0f, 16f), new Vector2(-2.2f, 9f)),
                (new Vector2(-2.2f, 9f), new Vector2(2.2f, 3f)),
                (new Vector2(2.2f, 3f), new Vector2(0f, -3f)),
                // Embranchements Est et Ouest vers les deux Parvis des Veillees
                (new Vector2(0f, -3f), new Vector2(-10.5f, -3f)),
                (new Vector2(0f, -3f), new Vector2(10.5f, -3f)),
                (new Vector2(0f, -3f), new Vector2(0f, -14f)),
                (new Vector2(0f, -14f), new Vector2(0f, -21f)),
            };
            float d = 999f;
            foreach (var (a, b) in segs) d = Mathf.Min(d, DistSeg(p, a, b));
            return d;
        }

        static bool EstSurZoneJouable(Vector2 p, float marge)
        {
            if (Vector2.Distance(p, new Vector2(0f, 23f)) < 6.0f + marge) return true;
            if (DistanceSentier(p) < 3.6f + marge) return true;
            if (Vector2.Distance(p, new Vector2(-10.5f, -3f)) < 6.0f + marge) return true;
            if (Vector2.Distance(p, new Vector2(10.5f, -3f)) < 6.0f + marge) return true;
            if (Vector2.Distance(p, new Vector2(0f, -21f)) < 10.2f + marge) return true;
            return false;
        }

        static void GenererSplatMapBornage()
        {
            Directory.CreateDirectory(DOSSIER_BORNAGE);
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

                    float n = (Mathf.PerlinNoise((wx + 80f) * 0.17f, (wy + 80f) * 0.17f) - 0.5f) * 0.9f;
                    float rTerre = 1f - SmoothEdge(2.0f, 3.8f, DistanceSentier(p) + n * 0.65f);

                    // Dallage ancien superpose (LORE.md §12D) sur le parvis nord, les deux parvis
                    // lateraux, le sanctuaire sud et des plaques qui affleurent sous le sentier.
                    float gDalles = 0f;
                    gDalles = Mathf.Max(gDalles, 1f - SmoothEdge(3.0f, 4.4f, Vector2.Distance(p, new Vector2(0f, 24.4f)) + n * 0.5f));
                    gDalles = Mathf.Max(gDalles, 1f - SmoothEdge(4.2f, 5.8f, Vector2.Distance(p, new Vector2(-10.5f, -3f)) + n * 0.6f));
                    gDalles = Mathf.Max(gDalles, 1f - SmoothEdge(4.2f, 5.8f, Vector2.Distance(p, new Vector2(10.5f, -3f)) + n * 0.6f));
                    gDalles = Mathf.Max(gDalles, 1f - SmoothEdge(7.8f, 9.8f, Vector2.Distance(p, new Vector2(0f, -21f)) + n * 0.7f));
                    rTerre = Mathf.Max(rTerre, Mathf.Clamp01(gDalles * 1.25f));

                    float horsClairiere = EstSurZoneJouable(p, 0.8f) ? 0.34f : 0.94f;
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
            string path = DOSSIER_BORNAGE + "/SplatMap_LeBornage.png";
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

        static void CreerTerrainBornage(Transform parent)
        {
            var shader = Shader.Find("CautionAnomaly/VillageTerrain25D");
            if (shader == null) throw new InvalidOperationException("Shader CautionAnomaly/VillageTerrain25D introuvable.");

            string matPath = DOSSIER_BORNAGE + "/Mat_LeBornageTerrain.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else mat.shader = shader;

            mat.SetTexture("_SplatTex", AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_BORNAGE + "/SplatMap_LeBornage.png"));
            mat.SetTexture("_HerbeTex", AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_VILLAGE + "/Sol/sol_herbe_lisse_512.png"));
            mat.SetTexture("_TerreTex", AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_VILLAGE + "/Sol/sol_terre_lisse_512.png"));
            mat.SetTexture("_PaveTex",  AssetDatabase.LoadAssetAtPath<Texture2D>(DOSSIER_VILLAGE + "/Sol/sol_dalles_irregulieres_512.png"));
            mat.SetVector("_WorldOrigin", new Vector4(-MONDE_LARG * 0.5f, -MONDE_HAUT * 0.5f, MONDE_LARG, MONDE_HAUT));
            mat.SetColor("_TeinteHerbe", new Color(0.50f, 0.57f, 0.68f, 1f));
            mat.SetColor("_TeinteTerre", new Color(0.70f, 0.73f, 0.84f, 1f));
            mat.SetColor("_TeinteDalles", new Color(0.75f, 0.73f, 0.94f, 1f));
            EditorUtility.SetDirty(mat);

            var go = Creer("Sol_LeBornage", parent);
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

        static void ImporterSpritesConvoi()
        {
            ConfigurerSpriteConvoi(DOSSIER_BORNAGE + "/convoi_suite_52.png", new Vector2(0.5053f, 0.0236f), 128f);
            ConfigurerSpriteConvoi(DOSSIER_BORNAGE + "/convoi_suite_52_2.png", new Vector2(0.5053f, 0.0236f), 128f);
            ConfigurerSpriteConvoi(DOSSIER_BORNAGE + "/convoi_tete_52.png", new Vector2(0.4875f, 0.0207f), 128f);
            ConfigurerSpriteConvoi(DOSSIER_BORNAGE + "/convoi_tete_52_2.png", new Vector2(0.4875f, 0.0207f), 128f);
            ConfigurerSpriteConvoi(DOSSIER_BORNAGE + "/sceau_convoi_52.png", new Vector2(0.5f, 0.5f), 64f);
        }

        static void ConfigurerSpriteConvoi(string chemin, Vector2 pivot, float ppu)
        {
            var imp = AssetImporter.GetAtPath(chemin) as TextureImporter;
            if (imp == null) return;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu;
            imp.filterMode = FilterMode.Point;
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

        static AnimatorController ConstruireAnimatorConvoi(string nom, string path1, string path2)
        {
            var sp1 = AssetDatabase.LoadAssetAtPath<Sprite>(path1);
            var sp2 = AssetDatabase.LoadAssetAtPath<Sprite>(path2) ?? sp1;
            if (sp1 == null) return null;

            string dir = ConstruirePrefabsEtUi.DOSSIER_ANIM;
            Directory.CreateDirectory(dir);
            string ctrlPath = dir + "/AC_" + nom + ".controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
                AssetDatabase.DeleteAsset(ctrlPath);

            AnimationClip CreerClip(string assetPath, Sprite[] frames, float fps)
            {
                if (AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath) != null)
                    AssetDatabase.DeleteAsset(assetPath);
                var clip = new AnimationClip { frameRate = fps };
                var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
                var keys = new ObjectReferenceKeyframe[frames.Length + 1];
                for (int i = 0; i < frames.Length; i++)
                    keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = frames[i] };
                keys[frames.Length] = new ObjectReferenceKeyframe { time = frames.Length / fps, value = frames[0] };
                AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
                var s = AnimationUtility.GetAnimationClipSettings(clip);
                s.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, s);
                AssetDatabase.CreateAsset(clip, assetPath);
                return clip;
            }

            AnimationClip CreerMort(string assetPath, Sprite frame)
            {
                if (AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath) != null)
                    AssetDatabase.DeleteAsset(assetPath);
                var clip = new AnimationClip { frameRate = 12f };
                var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
                AnimationUtility.SetObjectReferenceCurve(clip, binding, new[] { new ObjectReferenceKeyframe { time = 0f, value = frame } });
                clip.SetCurve("", typeof(SpriteRenderer), "m_Color.a", AnimationCurve.Linear(0f, 0.85f, 0.25f, 0.18f));
                clip.SetCurve("", typeof(Transform), "localScale.y", AnimationCurve.Linear(0f, 1f, 0.25f, 0.45f));
                var s = AnimationUtility.GetAnimationClipSettings(clip);
                s.loopTime = false;
                AnimationUtility.SetAnimationClipSettings(clip, s);
                AssetDatabase.CreateAsset(clip, assetPath);
                return clip;
            }

            var cIdle = CreerClip(dir + "/" + nom + "_idle.anim", new[] { sp1, sp2 }, 2.6f);
            var cMove = CreerClip(dir + "/" + nom + "_move.anim", new[] { sp1, sp2 }, 4.5f);
            var cDead = CreerMort(dir + "/" + nom + "_dead.anim", sp1);

            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Horizontal", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Vertical", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsDead", AnimatorControllerParameterType.Bool);

            var sm = ctrl.layers[0].stateMachine;
            var stIdle = sm.AddState("Idle"); stIdle.motion = cIdle; sm.defaultState = stIdle;
            var stMove = sm.AddState("Move"); stMove.motion = cMove;
            var stDead = sm.AddState("Dead"); stDead.motion = cDead;

            var tIM = stIdle.AddTransition(stMove); tIM.hasExitTime = false; tIM.duration = 0f;
            tIM.AddCondition(AnimatorConditionMode.If, 0, "IsMoving");
            var tMI = stMove.AddTransition(stIdle); tMI.hasExitTime = false; tMI.duration = 0f;
            tMI.AddCondition(AnimatorConditionMode.IfNot, 0, "IsMoving");
            var tAD = sm.AddAnyStateTransition(stDead); tAD.hasExitTime = false; tAD.duration = 0f; tAD.canTransitionToSelf = false;
            tAD.AddCondition(AnimatorConditionMode.If, 0, "IsDead");
            var tDI = stDead.AddTransition(stIdle); tDI.hasExitTime = false; tDI.duration = 0f;
            tDI.AddCondition(AnimatorConditionMode.IfNot, 0, "IsDead");

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static GameObject Creer(string nom, Transform parent)
        {
            var go = new GameObject(nom);
            go.transform.SetParent(parent, false);
            return go;
        }
    }
}
