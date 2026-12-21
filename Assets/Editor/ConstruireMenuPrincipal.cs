using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Phase 5a : refond entierement Assets/Scenes/Menu.unity dans la direction artistique
    /// Moonlighter x Caution Anomaly (fond pixel art HD 1280x720, boutons bois & or TMP,
    /// acces direct au Village, panneau Parametres persistant et AudioMixer).
    /// </summary>
    public static class ConstruireMenuPrincipal
    {
        public const string SCENE_MENU = "Assets/Scenes/Menu.unity";

        [MenuItem("Caution Anomaly/75. Refondre le Menu Principal")]
        public static void MenuRefondre()
        {
            Debug.Log("[MenuPrincipal] " + Construire());
        }

        public static void BatchConstruire()
        {
            Debug.Log("[MenuPrincipal] === Refonte Menu.unity ===");
            Debug.Log("[MenuPrincipal] " + Construire());
        }

        public static string Construire()
        {
            EditorSceneManager.OpenScene(SCENE_MENU, OpenSceneMode.Single);
            var scene = SceneManager.GetActiveScene();

            // Nettoie les anciens objets racine sauf la Main Camera
            Camera cam = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                var c = root.GetComponent<Camera>();
                if (c != null && cam == null)
                {
                    cam = c;
                    continue;
                }
                Object.DestroyImmediate(root);
            }

            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.backgroundColor = new Color(0.07f, 0.06f, 0.11f, 1f);
            cam.transform.position = new Vector3(0f, 0f, -10f);
            if (cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();

            // Charge les ressources UI generees en Phase 2 & 3
            var fontTitre = ConstruirePrefabsEtUi.ChargerPoliceTitre();
            var fontCorps = ConstruirePrefabsEtUi.ChargerPoliceCorps();
            var spFond = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_UI + "/menu_fond_village.png");
            var spPanneau = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_UI + "/ui_panneau_bois.png");
            var spBouton = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_UI + "/ui_bouton_or.png");
            var spCadre = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_UI + "/ui_barre_cadre.png");
            var spBlanc = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_UI + "/ui_blanc.png");
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Musique/MainMixer.mixer");
            var musique = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Musique/Music_Menu.mp3");

            // Musique du menu bouclee sur MainMixer
            var audioGo = new GameObject("Musique_Menu");
            var src = audioGo.AddComponent<AudioSource>();
            src.clip = musique;
            src.loop = true;
            src.playOnAwake = true;
            src.volume = 0.55f;
            if (mixer != null)
            {
                var groups = mixer.FindMatchingGroups("Master");
                if (groups != null && groups.Length > 0) src.outputAudioMixerGroup = groups[0];
            }

            // Canvas principal 1920x1080
            var canvasGo = new GameObject("Canvas_Menu");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // 1. Illustration plein ecran pixel art HD 1280x720 (EnvelopeParent -> zero bande noire)
            var bgImg = ConstruirePrefabsEtUi.CreerImage("Illustration_Fond", canvasGo.transform, spFond ?? spBlanc, Color.white, false);
            ConstruirePrefabsEtUi.Etirer(bgImg.rectTransform, 0f, 0f);
            bgImg.preserveAspect = false;
            var arf = bgImg.gameObject.AddComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            arf.aspectRatio = 16f / 9f;

            // Voile discret pour garantir un contraste WCAG AA sur le titre et les boutons
            var voile = ConstruirePrefabsEtUi.CreerImage("Voile_Contraste", canvasGo.transform, spBlanc, new Color(0.05f, 0.04f, 0.09f, 0.34f), false);
            ConstruirePrefabsEtUi.Etirer(voile.rectTransform, 0f, 0f);

            // 2. Cartouche Titre en haut-centre
            var blocTitre = new GameObject("Bloc_Titre");
            blocTitre.transform.SetParent(canvasGo.transform, false);
            var rtTitre = blocTitre.AddComponent<RectTransform>();
            ConstruirePrefabsEtUi.PosRect(rtTitre, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -92f), new Vector2(1100f, 190f));

            var ombreTitre = ConstruirePrefabsEtUi.CreerTmp("Titre_Ombre", blocTitre.transform, "CAUTION ANOMALY", fontTitre, 96f,
                new Color(0.07f, 0.04f, 0.12f, 0.88f), TextAlignmentOptions.Center);
            ConstruirePrefabsEtUi.PosRect(ombreTitre.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(5f, -10f), new Vector2(1100f, 118f));

            var titre = ConstruirePrefabsEtUi.CreerTmp("Titre_Principal", blocTitre.transform, "CAUTION ANOMALY", fontTitre, 96f,
                new Color(0.98f, 0.92f, 0.76f, 1f), TextAlignmentOptions.Center);
            ConstruirePrefabsEtUi.PosRect(titre.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -4f), new Vector2(1100f, 118f));

            var sousTitre = ConstruirePrefabsEtUi.CreerTmp("Sous_Titre", blocTitre.transform,
                "LES VEILLEURS DE LA VAUDREUSE", fontCorps, 26f, new Color(0.88f, 0.76f, 0.98f, 0.96f), TextAlignmentOptions.Center);
            sousTitre.characterSpacing = 8f;
            sousTitre.fontStyle = FontStyles.Bold;
            ConstruirePrefabsEtUi.PosRect(sousTitre.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(960f, 44f));

            // 3. Panneau central des boutons principaux (hierarchie CTA : Primaire > Secondaire > Quitter)
            var carteMenu = ConstruirePrefabsEtUi.CreerPanneau("Carte_Menu_Principal", canvasGo.transform, spPanneau, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -124f), new Vector2(468f, 404f));

            var btnJouer = ConstruirePrefabsEtUi.CreerBoutonMoonlighter("Btn_Jouer", carteMenu.transform, "NOUVELLE PARTIE",
                spBouton, fontTitre, new Vector2(0f, 130f), new Vector2(384f, 70f));
            var cbJouer = btnJouer.colors;
            cbJouer.normalColor = new Color(0.64f, 0.44f, 0.14f, 1f);
            cbJouer.highlightedColor = new Color(0.82f, 0.58f, 0.20f, 1f);
            cbJouer.pressedColor = new Color(0.46f, 0.31f, 0.10f, 1f);
            cbJouer.selectedColor = cbJouer.highlightedColor;
            btnJouer.colors = cbJouer;
            var txtJouer = btnJouer.GetComponentInChildren<TMP_Text>();
            if (txtJouer != null)
            {
                txtJouer.fontSize = 30f;
                txtJouer.color = new Color(1.00f, 0.97f, 0.88f, 1f);
                txtJouer.characterSpacing = 2.5f;
            }

            // Filet dore de separation sous le bouton principal
            var sep = ConstruirePrefabsEtUi.CreerImage("Separateur_CTA", carteMenu.transform, spBlanc,
                new Color(0.84f, 0.66f, 0.30f, 0.55f), false);
            ConstruirePrefabsEtUi.PosRect(sep.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 76f), new Vector2(340f, 2f));

            var btnVillage = ConstruirePrefabsEtUi.CreerBoutonMoonlighter("Btn_Village", carteMenu.transform, "EXPLORER LE BOURG",
                spBouton, fontTitre, new Vector2(0f, 26f), new Vector2(360f, 56f));
            var btnParams = ConstruirePrefabsEtUi.CreerBoutonMoonlighter("Btn_Parametres", carteMenu.transform, "PARAMETRES",
                spBouton, fontTitre, new Vector2(0f, -46f), new Vector2(360f, 56f));
            var btnQuitter = ConstruirePrefabsEtUi.CreerBoutonMoonlighter("Btn_Quitter", carteMenu.transform, "QUITTER",
                spBouton, fontTitre, new Vector2(0f, -122f), new Vector2(360f, 52f));

            foreach (var b in new[] { btnVillage, btnParams })
            {
                var t = b.GetComponentInChildren<TMP_Text>();
                if (t != null) t.fontSize = 24f;
            }
            var cbQuit = btnQuitter.colors;
            cbQuit.normalColor = new Color(0.16f, 0.12f, 0.10f, 0.95f);
            cbQuit.highlightedColor = new Color(0.28f, 0.18f, 0.14f, 1f);
            cbQuit.pressedColor = new Color(0.11f, 0.08f, 0.07f, 1f);
            btnQuitter.colors = cbQuit;
            var txtQuit = btnQuitter.GetComponentInChildren<TMP_Text>();
            if (txtQuit != null)
            {
                txtQuit.fontSize = 22f;
                txtQuit.color = new Color(0.84f, 0.78f, 0.68f, 0.94f);
            }

            // 4. Fenetre Parametres (masquee par defaut)
            var fenParams = ConstruirePrefabsEtUi.CreerPanneau("Fenetre_Parametres", canvasGo.transform, spPanneau, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -108f), new Vector2(560f, 420f));

            var titreP = ConstruirePrefabsEtUi.CreerTmp("Titre_Parametres", fenParams.transform, "PARAMETRES", fontTitre, 40f,
                new Color(0.84f, 0.66f, 0.30f, 1f), TextAlignmentOptions.Center);
            ConstruirePrefabsEtUi.PosRect(titreP.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -28f), new Vector2(460f, 52f));

            var lblVol = ConstruirePrefabsEtUi.CreerTmp("Lbl_Volume", fenParams.transform, "VOLUME AUDIO", fontCorps, 22f,
                new Color(0.98f, 0.94f, 0.85f, 1f), TextAlignmentOptions.Left);
            ConstruirePrefabsEtUi.PosRect(lblVol.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(54f, -108f), new Vector2(240f, 32f));

            var volSlider = ConstruirePrefabsEtUi.CreerSliderInteractif("Slider_Volume", fenParams.transform, spCadre, spBlanc,
                new Vector2(0f, 52f), new Vector2(452f, 28f));

            var toggleFs = ConstruirePrefabsEtUi.CreerToggleInteractif("Toggle_PleinEcran", fenParams.transform, "MODE PLEIN ECRAN",
                spCadre, spBlanc, fontCorps, new Vector2(0f, -18f), new Vector2(340f, 42f));

            var btnFermerP = ConstruirePrefabsEtUi.CreerBoutonMoonlighter("Btn_Fermer_Params", fenParams.transform, "RETOUR",
                spBouton, fontTitre, new Vector2(0f, -132f), new Vector2(280f, 58f));
            fenParams.SetActive(false);

            // Pied de page epure dans un cartouche discret avec rappel [J] CARNET (1 ligne nette)
            var fondFooter = ConstruirePrefabsEtUi.CreerPanneau("Fond_Footer", canvasGo.transform, spPanneau,
                new Color(1f, 1f, 1f, 0.84f),
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-42f, 24f), new Vector2(860f, 40f));
            var footer = ConstruirePrefabsEtUi.CreerTmp("Version_Footer", fondFooter.transform,
                "<color=#F0C860>ZQSD</color> BOUGER   |   <color=#F0C860>CLIC</color> EPEE   |   <color=#F0C860>ESPACE</color> ESQUIVE   |   <color=#F0C860>E</color> INTERAGIR   |   <color=#F0C860>J</color> CARNET",
                fontCorps, 15.5f, new Color(0.96f, 0.92f, 0.84f, 0.96f), TextAlignmentOptions.Center);
            footer.fontStyle = FontStyles.Bold;
            footer.textWrappingMode = TextWrappingModes.NoWrap;
            ConstruirePrefabsEtUi.Etirer(footer.rectTransform, 14f, 4f);

            // Scripts MainMenu + SettingsMenu
            var mainMenu = canvasGo.AddComponent<MainMenu>();
            mainMenu.levelToLoad = "Tuto";
            mainMenu.villageSceneName = "Village";
            mainMenu.settingsWindow = fenParams;

            var settingsMenu = fenParams.AddComponent<SettingsMenu>();
            settingsMenu.audioMixer = mixer;
            settingsMenu.volumeSlider = volSlider;
            settingsMenu.fullScreenToggle = toggleFs;

            UnityEventTools.AddPersistentListener(btnJouer.onClick, mainMenu.StartGame);
            UnityEventTools.AddPersistentListener(btnVillage.onClick, mainMenu.StartVillage);
            UnityEventTools.AddPersistentListener(btnParams.onClick, mainMenu.SettingsButton);
            UnityEventTools.AddBoolPersistentListener(btnParams.onClick, carteMenu.SetActive, false);
            UnityEventTools.AddPersistentListener(btnQuitter.onClick, mainMenu.QuitGame);

            UnityEventTools.AddPersistentListener(btnFermerP.onClick, mainMenu.CloseSettingsWindow);
            UnityEventTools.AddBoolPersistentListener(btnFermerP.onClick, carteMenu.SetActive, true);
            UnityEventTools.AddPersistentListener(volSlider.onValueChanged, settingsMenu.SetVolume);
            UnityEventTools.AddPersistentListener(toggleFs.onValueChanged, settingsMenu.SetFullScreen);

            ConstruirePrefabsEtUi.AssurerEventSystem();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return "Menu.unity refondu et sauvegarde (illustration HD 1280x720 + UI Moonlighter + acces Village + Parametres).";
        }
    }
}
