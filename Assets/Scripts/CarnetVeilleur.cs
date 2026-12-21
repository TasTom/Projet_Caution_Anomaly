using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Le Carnet du Veilleur (LORE.md §7.4, §10.3, §12A) :
///  - premiere page deja ecrite d'une autre main, sous l'en-tete du Consignat ;
///  - entrees de bestiaire debloquees a mesure que le joueur reconnait les creatures (MobVaincu) ;
///  - lexique de Vaudreuse revele strictement par zone (Verne -> Pourpre -> Bornage).
///
/// S'initialise automatiquement au lancement (RuntimeInitializeOnLoadMethod), persiste via
/// PlayerPrefs (compatible WebGL) et s'ouvre a tout moment avec [J] (ou depuis le menu Pause).
/// Tous les textes affiches sont en majuscules sans accents (contrainte de police canon, LORE.md §11).
/// </summary>
public class CarnetVeilleur : MonoBehaviour
{
    public const string CLE_PREFS = "CautionAnomaly_Carnet_v1";

    public static CarnetVeilleur Instance { get; private set; }
    public static bool EstOuvert { get; private set; }

    private struct Entree
    {
        public string id, categorie, titre, corps;
    }

    private static readonly Entree[] CATALOGUE =
    {
        // Premiere page — toujours debloquee (ecrite d'une autre main, LORE.md §7.4)
        new Entree
        {
            id = "page_01", categorie = "NOTE",
            titre = "PREMIERE PAGE — EN-TETE DU CONSIGNAT",
            corps = "SCEAU EFFACE. D'UNE AUTRE MAIN :\n" +
                    "NE COMPTE PAS CE QUI VIT. REGARDE-LE SEULEMENT.\n" +
                    "CE QUE TU RECONNAIS SURVIT AU RAPPEL."
        },
        new Entree
        {
            id = "plaque_consignat", categorie = "NOTE",
            titre = "PLAQUE DU CONSIGNAT — ROSE DE LA VERNE",
            corps = "SITE VERNE-04. AFFLEUREMENT CATALOGUE.\n" +
                    "SPECIMENS D'EPREUVE : SLIME (8), CHOMP (12).\n" +
                    "STATUT : EN COURS DE CLOTURE. NE PAS EXCAVER."
        },

        // Bestiaire (LORE.md §10.1)
        new Entree
        {
            id = "mob_slime", categorie = "BETE",
            titre = "SLIME — FAUNE DU VAL",
            corps = "CREATURE ORDINAIRE DES LISIERE. ELLE POURSUIT DES QU'ON S'APPROCHE\n" +
                    "ET REPOUSSE AU CONTACT. LENTE, MAIS DANGEREUSE EN GROUPE."
        },
        new Entree
        {
            id = "mob_chomp", categorie = "BETE",
            titre = "CHOMP — CHARGEUR",
            corps = "PREDATEUR TRAPU. GUETTE A MOYENNE DISTANCE PUIS CHARGE EN LIGNE DROITE\n" +
                    "A MOINS DE CINQ PAS. ESQUIVER DE COTE PUIS FRAPPER PENDANT SA RECUPERATION."
        },
        new Entree
        {
            id = "mob_boss_slime", categorie = "BETE",
            titre = "SPECIMEN 08 — EXAMINATEUR SLIME",
            corps = "BETE D'EPREUVE NUMEROTEE PAR LE CONSIGNAT. MASSE LOURDE ET CORIACE.\n" +
                    "ELLE NE GARDE RIEN : ELLE MESURE LA TENUE DU CANDIDAT."
        },
        new Entree
        {
            id = "mob_boss_chomp", categorie = "BETE",
            titre = "SPECIMEN 12 — EXAMINATEUR CHOMP",
            corps = "BETE D'EPREUVE NUMEROTEE PAR LE CONSIGNAT. CHARGE RAPIDE ET VIOLENTE.\n" +
                    "NE JAMAIS RESTER FACE A LUI LORSQUE SON ELAN PART."
        },
        new Entree
        {
            id = "mob_convoi", categorie = "BETE",
            titre = "LE CONVOI — STRATE DU BORNAGE",
            corps = "PROCESSION FUNERAIRE QUI N'EST JAMAIS ARRIVEE, AGGLUTINEE ENTRE DEUX PLANS.\n" +
                    "SES COUPS FRAPPENT PLUS FORT QUAND LES TOMBES SUPERPOSEES VIBRENT."
        },
        new Entree
        {
            id = "mob_place_vide", categorie = "BETE",
            titre = "LA PLACE VIDE — MIREVAUX",
            corps = "LE CENTRE DU HAMEAU EFFACE, OCCUPE PAR LA FORME DE SES HABITANTS.\n" +
                    "ON NE LA TUE PAS : ON TIENT LE SOL JUSQU'A CE QUE LA VEILLEE REPRENNE."
        },

        // Lexique de Vaudreuse — divulgation stricte par zone (LORE.md §12A)
        new Entree
        {
            id = "mot_veillee", categorie = "MOT",
            titre = "VEILLEE (LA VERNE)",
            corps = "TENIR COMPAGNIE A UN LIEU POUR QU'IL NE S'EFFACE PAS.\n" +
                    "TANT QUE QUELQU'UN VEILLE, LA POCHE TIENT DEBOUT."
        },
        new Entree
        {
            id = "mot_borne", categorie = "MOT",
            titre = "BORNE & GUET (LA VERNE)",
            corps = "PIERRE D'APPUI QUI MARQUE LE SENTIER ET PERMET LE RAPPEL VERS LE HAMEAU."
        },
        new Entree
        {
            id = "mot_entredeux", categorie = "MOT",
            titre = "ENTRE-DEUX (LA POURPRE)",
            corps = "L'ANCIEN BOIS DE LA VERNE DONT LE NOM S'EST PERDU.\n" +
                    "LA PIERRE VIOLETTE Y REMONTE PAR DESSOUS LA TERRE."
        },
        new Entree
        {
            id = "mot_superposition", categorie = "MOT",
            titre = "SUPERPOSITION (LE BORNAGE)",
            corps = "UNE VEILLEE MORTE OU LES DALLES DE VAUDREUSE PERCENT A TRAVERS LE VAL.\n" +
                    "LES DEUX MONDES SE VOIENT SUR LE MEME SOL."
        },
        new Entree
        {
            id = "mot_recenser", categorie = "MOT",
            titre = "RECENSER (MIREVAUX)",
            corps = "FERMER UN LIEU EN L'ARCHIVANT. PERRINE VAUX A RECENSE MIREVAUX\n" +
                    "IL Y A QUARANTE ANS : LES FACADES TIENNENT ENCORE, MAIS IL N'Y A PLUS RIEN DERRIERE."
        },
    };

    private static readonly HashSet<string> debloques = new HashSet<string> { "page_01" };
    private static bool charge;

    private GameObject racineCanvas;
    private GameObject panneau;
    private TMP_Text texteListe;
    private TMP_Text texteCompteur;
    private ScrollRect scrollZone;
    private string filtreActif = "TOUT";
    private bool misEnPauseParCarnet;
    private float echelleTempsAvant = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialiser()
    {
        if (Instance != null) return;
        ChargerDepuisPrefs();
        var go = new GameObject("CarnetVeilleur_Global");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<CarnetVeilleur>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        ChargerDepuisPrefs();
    }

    private void OnEnable()
    {
        MobHealth.MobVaincu += SurMobVaincu;
        SceneManager.sceneLoaded += SurSceneChargee;
    }

    private void OnDisable()
    {
        MobHealth.MobVaincu -= SurMobVaincu;
        SceneManager.sceneLoaded -= SurSceneChargee;
    }

    private void Start()
    {
        EnregistrerZone(SceneManager.GetActiveScene().name, silencieux: true);
    }

    private void SurSceneChargee(Scene scene, LoadSceneMode mode)
    {
        Fermer();
        EnregistrerZone(scene.name, silencieux: scene.name == "Menu");
    }

    private static void EnregistrerZone(string nomScene, bool silencieux)
    {
        if (nomScene == "Tuto" || nomScene == "Village")
        {
            Debloquer("mot_veillee", silencieux);
            Debloquer("mot_borne", silencieux);
        }
        else if (nomScene == "ForetPourpre")
        {
            Debloquer("mot_entredeux", silencieux);
        }
        else if (nomScene == "LeBornage")
        {
            Debloquer("mot_superposition", silencieux);
        }
        else if (nomScene == "Mirevaux")
        {
            Debloquer("mot_recenser", silencieux);
        }
    }

    private static void SurMobVaincu(MobHealth mob)
    {
        if (mob == null) return;
        string n = mob.name.ToLowerInvariant();
        if (n.Contains("convoi"))
        {
            Debloquer("mob_convoi");
        }
        else if (mob.maxHealth >= 250f)
        {
            if (mob.GetComponent<MobChomp>() != null || n.Contains("chomp")) Debloquer("mob_boss_chomp");
            else Debloquer("mob_boss_slime");
        }
        else if (mob.GetComponent<MobChomp>() != null || n.Contains("chomp"))
        {
            Debloquer("mob_chomp");
        }
        else
        {
            Debloquer("mob_slime");
        }
    }

    /// <summary>Debloque une entree (bestiaire, mot du lexique ou note) et affiche un discret avis.</summary>
    public static bool Debloquer(string id, bool silencieux = false)
    {
        ChargerDepuisPrefs();
        if (string.IsNullOrEmpty(id) || !debloques.Add(id)) return false;
        SauvegarderDansPrefs();

        if (!silencieux)
        {
            foreach (var e in CATALOGUE)
            {
                if (e.id == id)
                {
                    MessageDisplay.Show("CARNET — " + e.titre + " ([J])", 2.8f);
                    break;
                }
            }
        }
        if (Instance != null && EstOuvert) Instance.RafraichirContenu();
        return true;
    }

    public static bool EstDebloque(string id)
    {
        ChargerDepuisPrefs();
        return debloques.Contains(id);
    }

    public static int NombreDebloques
    {
        get { ChargerDepuisPrefs(); return debloques.Count; }
    }

    public static int NombreTotal => CATALOGUE.Length;

    private static void ChargerDepuisPrefs()
    {
        if (charge) return;
        charge = true;
        debloques.Add("page_01");
        string brut = PlayerPrefs.GetString(CLE_PREFS, "");
        if (string.IsNullOrEmpty(brut)) return;
        foreach (string id in brut.Split(','))
            if (!string.IsNullOrWhiteSpace(id)) debloques.Add(id.Trim());
    }

    private static void SauvegarderDansPrefs()
    {
        PlayerPrefs.SetString(CLE_PREFS, string.Join(",", debloques));
        PlayerPrefs.Save();
    }

    private void Update()
    {
        string scene = SceneManager.GetActiveScene().name;
        if (scene == "Menu") return;
        if (DialogueUI.IsOpen || ChoixAmeliorationUI.EstOuvert) return;
        if (GameOverManager.instance != null && GameOverManager.instance.EcranDeMortAffiche) return;

        if (TouchesClavier.Enfoncee(UnityEngine.InputSystem.Key.J))
        {
            Basculer();
        }
        else if (EstOuvert && TouchesClavier.Enfoncee(UnityEngine.InputSystem.Key.Escape))
        {
            Fermer();
        }
    }

    public static void Basculer()
    {
        if (Instance == null) Initialiser();
        if (EstOuvert) Instance.Fermer();
        else Instance.Ouvrir();
    }

    public void Ouvrir()
    {
        AssurerInterface();
        EstOuvert = true;
        panneau.SetActive(true);
        if (!PauseMenu.gameIsPaused)
        {
            echelleTempsAvant = Time.timeScale;
            Time.timeScale = 0f;
            misEnPauseParCarnet = true;
            PauseMenu.gameIsPaused = true;
        }
        RafraichirContenu();
        SfxProceduraux.JouerClicUi();
    }

    public void Fermer()
    {
        EstOuvert = false;
        if (panneau != null) panneau.SetActive(false);
        if (misEnPauseParCarnet)
        {
            misEnPauseParCarnet = false;
            PauseMenu.gameIsPaused = false;
            Time.timeScale = echelleTempsAvant > 0f ? echelleTempsAvant : 1f;
        }
    }

    private void AssurerInterface()
    {
        if (racineCanvas != null) return;

        racineCanvas = new GameObject("Canvas_CarnetVeilleur");
        DontDestroyOnLoad(racineCanvas);
        var canvas = racineCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5000;
        var scaler = racineCanvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        racineCanvas.AddComponent<GraphicRaycaster>();

        // Voile sombre plein ecran
        panneau = new GameObject("Fond_Carnet", typeof(RectTransform), typeof(Image));
        panneau.transform.SetParent(racineCanvas.transform, false);
        var rtFond = (RectTransform)panneau.transform;
        rtFond.anchorMin = Vector2.zero; rtFond.anchorMax = Vector2.one;
        rtFond.offsetMin = Vector2.zero; rtFond.offsetMax = Vector2.zero;
        panneau.GetComponent<Image>().color = new Color(0.06f, 0.04f, 0.09f, 0.80f);

        // Cadre principal parchemin / bois sombre
        var cadre = CreerBoite("Cadre_Carnet", panneau.transform, new Vector2(1260f, 820f),
            new Color(0.14f, 0.10f, 0.09f, 0.98f));
        var bord = cadre.AddComponent<Outline>();
        bord.effectColor = new Color(0.84f, 0.66f, 0.30f, 1f);
        bord.effectDistance = new Vector2(3f, -3f);

        // En-tete
        var titre = CreerTexte("Titre", cadre.transform, "CARNET DU VEILLEUR — CONSIGNAT", 36f,
            new Color(0.96f, 0.82f, 0.42f, 1f), TextAlignmentOptions.Left);
        Placer(titre.rectTransform, new Vector2(0f, 1f), new Vector2(44f, -36f), new Vector2(780f, 48f));

        texteCompteur = CreerTexte("Compteur", cadre.transform, "", 24f,
            new Color(0.86f, 0.80f, 0.72f, 1f), TextAlignmentOptions.Right);
        Placer(texteCompteur.rectTransform, new Vector2(1f, 1f), new Vector2(-44f, -42f), new Vector2(340f, 36f));

        // Onglets filtres
        CreerBouton("Onglet_Tout", cadre.transform, "TOUT", new Vector2(44f, -102f), new Vector2(140f, 44f), () => { filtreActif = "TOUT"; RafraichirContenu(); });
        CreerBouton("Onglet_Bete", cadre.transform, "BESTIAIRE", new Vector2(198f, -102f), new Vector2(190f, 44f), () => { filtreActif = "BETE"; RafraichirContenu(); });
        CreerBouton("Onglet_Mot", cadre.transform, "LEXIQUE", new Vector2(402f, -102f), new Vector2(180f, 44f), () => { filtreActif = "MOT"; RafraichirContenu(); });
        CreerBouton("Onglet_Note", cadre.transform, "NOTES", new Vector2(596f, -102f), new Vector2(160f, 44f), () => { filtreActif = "NOTE"; RafraichirContenu(); });
        CreerBouton("Bouton_Fermer", cadre.transform, "FERMER [J]", new Vector2(1016f, -102f), new Vector2(200f, 44f), Fermer);

        // Zone de contenu defilable (ScrollRect + RectMask2D : aucun debordement possible)
        var zone = CreerBoite("Zone_Texte", cadre.transform, new Vector2(1172f, 616f),
            new Color(0.10f, 0.07f, 0.08f, 0.96f));
        Placer((RectTransform)zone.transform, new Vector2(0.5f, 0f), new Vector2(0f, 32f), new Vector2(1172f, 616f));

        var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        viewport.transform.SetParent(zone.transform, false);
        var rtView = (RectTransform)viewport.transform;
        rtView.anchorMin = Vector2.zero; rtView.anchorMax = Vector2.one;
        rtView.offsetMin = new Vector2(24f, 18f); rtView.offsetMax = new Vector2(-24f, -18f);

        var contenu = new GameObject("Contenu", typeof(RectTransform));
        contenu.transform.SetParent(viewport.transform, false);
        var rtContenu = (RectTransform)contenu.transform;
        rtContenu.anchorMin = new Vector2(0f, 1f);
        rtContenu.anchorMax = new Vector2(1f, 1f);
        rtContenu.pivot = new Vector2(0.5f, 1f);
        rtContenu.anchoredPosition = Vector2.zero;
        rtContenu.sizeDelta = new Vector2(0f, 600f);

        texteListe = contenu.AddComponent<TextMeshProUGUI>();
        texteListe.fontSize = 21f;
        texteListe.color = new Color(0.96f, 0.92f, 0.84f, 1f);
        texteListe.alignment = TextAlignmentOptions.TopLeft;
        texteListe.textWrappingMode = TextWrappingModes.Normal;
        texteListe.raycastTarget = false;

        var fitter = contenu.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scrollZone = zone.AddComponent<ScrollRect>();
        scrollZone.viewport = rtView;
        scrollZone.content = rtContenu;
        scrollZone.horizontal = false;
        scrollZone.vertical = true;
        scrollZone.movementType = ScrollRect.MovementType.Clamped;
        scrollZone.scrollSensitivity = 42f;

        panneau.SetActive(false);
    }

    private void RafraichirContenu()
    {
        if (texteListe == null) return;
        texteCompteur.text = $"RECONNU : {debloques.Count} / {CATALOGUE.Length}";

        var sb = new System.Text.StringBuilder();
        foreach (var e in CATALOGUE)
        {
            if (filtreActif != "TOUT" && e.categorie != filtreActif) continue;
            if (debloques.Contains(e.id))
            {
                sb.AppendLine($"<color=#F5CE5C>[{e.categorie}] {e.titre}</color>");
                sb.AppendLine(e.corps);
                sb.AppendLine();
            }
            else
            {
                sb.AppendLine($"<color=#7A6F7E>[{e.categorie}] ??? — NON RECONNU</color>");
                sb.AppendLine();
            }
        }
        texteListe.text = sb.ToString().TrimEnd();
        Canvas.ForceUpdateCanvases();
        if (scrollZone != null) scrollZone.verticalNormalizedPosition = 1f;
    }

    private static GameObject CreerBoite(string nom, Transform parent, Vector2 taille, Color couleur)
    {
        var go = new GameObject(nom, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = taille;
        go.GetComponent<Image>().color = couleur;
        return go;
    }

    private static TMP_Text CreerTexte(string nom, Transform parent, string contenu, float taille, Color couleur, TextAlignmentOptions align)
    {
        var go = new GameObject(nom, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = contenu;
        tmp.fontSize = taille;
        tmp.color = couleur;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void CreerBouton(string nom, Transform parent, string libelle, Vector2 pos, Vector2 taille, Action onClick)
    {
        var go = CreerBoite(nom, parent, taille, new Color(0.26f, 0.18f, 0.13f, 1f));
        Placer((RectTransform)go.transform, new Vector2(0f, 1f), pos, taille);
        var btn = go.AddComponent<Button>();
        btn.onClick.AddListener(() => onClick?.Invoke());
        var txt = CreerTexte("Label", go.transform, libelle, 20f, new Color(0.98f, 0.93f, 0.82f, 1f), TextAlignmentOptions.Center);
        txt.rectTransform.anchorMin = Vector2.zero; txt.rectTransform.anchorMax = Vector2.one;
        txt.rectTransform.offsetMin = Vector2.zero; txt.rectTransform.offsetMax = Vector2.zero;
    }

    private static void Placer(RectTransform rt, Vector2 ancre, Vector2 pos, Vector2 taille)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = ancre;
        rt.anchoredPosition = pos;
        rt.sizeDelta = taille;
    }
}
