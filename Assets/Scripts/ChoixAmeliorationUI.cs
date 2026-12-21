using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Ecran de choix tactique « Marque de Veillee » propose apres la victoire d'un boss
/// d'expedition (Foret Pourpre, Le Bornage). Tire 3 gestes distincts de Veilleur parmi 6
/// (LORE.md §12F : des techniques de tenue/combat, jamais d'absorption de l'anomalie).
///
/// Auto-construit en style Moonlighter (bois sombre, bordures or, raccourcis [1]/[2]/[3])
/// sans aucune dependance de prefab ou de modification YAML de scene.
/// </summary>
public class ChoixAmeliorationUI : MonoBehaviour
{
    public struct Marque
    {
        public string id, titre, effet, description;
        public Color accent;
    }

    private static readonly Marque[] CATALOGUE =
    {
        new Marque
        {
            id = "lame_reprise",
            titre = "LAME REPRISE",
            effet = "+8 DEGATS D'EPEE",
            description = "LE TRANCHANT ENTAILLE PLUS PROFOND A CHAQUE COUP DU COMBO.",
            accent = new Color(0.98f, 0.78f, 0.28f, 1f)
        },
        new Marque
        {
            id = "cadence_guet",
            titre = "CADENCE DU GUET",
            effet = "+18 % VITESSE D'ATTAQUE",
            description = "LES TROIS COUPS S'ENCHAINENT PLUS VITE SANS PERDRE LE RYTHME.",
            accent = new Color(0.96f, 0.60f, 0.28f, 1f)
        },
        new Marque
        {
            id = "pas_ombre",
            titre = "PAS D'OMBRE",
            effet = "-22 % RECHARGE D'ESQUIVE",
            description = "LA JAUGE D'ESQUIVE SE REMPLIT PLUS VITE ENTRE DEUX CHARGES.",
            accent = new Color(0.42f, 0.88f, 0.94f, 1f)
        },
        new Marque
        {
            id = "pointe_fente",
            titre = "POINTE DE FENTE",
            effet = "+35 % DEGATS DE FENTE",
            description = "FRAPPER JUSTE APRES UNE ESQUIVE DEVIENT DEVASTATEUR.",
            accent = new Color(0.56f, 0.96f, 1.00f, 1f)
        },
        new Marque
        {
            id = "allonge_sentier",
            titre = "ALLONGE DU SENTIER",
            effet = "+22 % PORTEE D'EPEE",
            description = "ELARGIT L'ARC DE TAILLE POUR TENIR LES GROUPES A DISTANCE.",
            accent = new Color(0.84f, 0.72f, 0.98f, 1f)
        },
        new Marque
        {
            id = "souffle_verne",
            titre = "SOUFFLE DE LA VERNE",
            effet = "+30 PV MAX ET SOIN COMPLET",
            description = "AFFERMIT LA TENUE DU VEILLEUR AVANT LA STRATE SUIVANTE.",
            accent = new Color(0.48f, 0.88f, 0.56f, 1f)
        },
    };

    public static ChoixAmeliorationUI Instance { get; private set; }
    public static bool EstOuvert { get; private set; }

    private GameObject racineCanvas;
    private readonly List<Marque> tirageActuel = new List<Marque>();
    private float echelleTempsPrecedente = 1f;

    /// <summary>Ouvre le panneau avec 3 Marques de Veillee tirees au sort.</summary>
    public static void ProposerTirage(int nombre = 3)
    {
        if (EstOuvert) return;
        if (Instance == null)
        {
            var go = new GameObject("ChoixAmeliorationUI");
            Instance = go.AddComponent<ChoixAmeliorationUI>();
        }
        Instance.Ouvrir(Mathf.Clamp(nombre, 1, CATALOGUE.Length));
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            if (EstOuvert)
            {
                EstOuvert = false;
                Time.timeScale = 1f;
            }
            Instance = null;
        }
    }

    private void Update()
    {
        if (!EstOuvert) return;
        var clavier = Keyboard.current;
        if (clavier == null) return;

        if (clavier.digit1Key.wasPressedThisFrame || clavier.numpad1Key.wasPressedThisFrame) Choisir(0);
        else if (clavier.digit2Key.wasPressedThisFrame || clavier.numpad2Key.wasPressedThisFrame) Choisir(1);
        else if (clavier.digit3Key.wasPressedThisFrame || clavier.numpad3Key.wasPressedThisFrame) Choisir(2);
    }

    private void Ouvrir(int nombre)
    {
        tirageActuel.Clear();
        var pool = new List<Marque>(CATALOGUE);
        for (int i = 0; i < nombre && pool.Count > 0; i++)
        {
            int idx = Random.Range(0, pool.Count);
            tirageActuel.Add(pool[idx]);
            pool.RemoveAt(idx);
        }

        echelleTempsPrecedente = Time.timeScale > 0.01f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        EstOuvert = true;
        DialogueUI.ForceClose();
        ConstruireInterface();
        SfxProceduraux.JouerClicUi();
    }

    /// <summary>Selectionne la carte d'index donne (0..2), applique le bonus et referme le panneau.</summary>
    public void Choisir(int index)
    {
        if (!EstOuvert || index < 0 || index >= tirageActuel.Count) return;
        var m = tirageActuel[index];
        EtatRunJoueur.AjouterAmelioration(m.id, m.titre);
        SfxProceduraux.JouerMonteeNiveau();

        EstOuvert = false;
        Time.timeScale = echelleTempsPrecedente;
        if (racineCanvas != null) Destroy(racineCanvas);
        racineCanvas = null;

        MessageDisplay.Show("MARQUE ACQUISE — " + m.titre + " (" + m.effet + ")", 3.2f);
    }

    private void ConstruireInterface()
    {
        if (racineCanvas != null) Destroy(racineCanvas);

        racineCanvas = new GameObject("Canvas_ChoixAmelioration");
        var canvas = racineCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5100;

        var scaler = racineCanvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        racineCanvas.AddComponent<GraphicRaycaster>();

        TMP_FontAsset fontTitre = TrouverPolice("Oswald") ?? TMP_Settings.defaultFontAsset;
        TMP_FontAsset fontCorps = TrouverPolice("LiberationSans") ?? fontTitre;

        // Voile modal sombre
        var voile = CreerFond("Voile", racineCanvas.transform, new Color(0.04f, 0.03f, 0.08f, 0.82f), true);
        Etirer(voile.rectTransform, 0f, 0f);

        // Titre et sous-titre
        var titre = CreerTexte("Titre", racineCanvas.transform, "MARQUE DE VEILLEE", fontTitre, 52f,
            new Color(0.98f, 0.86f, 0.44f, 1f), TextAlignmentOptions.Center);
        Poser(titre.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 290f), new Vector2(960f, 68f));

        var sousTitre = CreerTexte("SousTitre", racineCanvas.transform,
            "CHOISIS UN GESTE POUR LA SUITE DE L'EXPEDITION  —  CLIC OU TOUCHES [1] [2] [3]",
            fontCorps, 21f, new Color(0.90f, 0.86f, 0.96f, 0.92f), TextAlignmentOptions.Center);
        sousTitre.fontStyle = FontStyles.Bold;
        Poser(sousTitre.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 232f), new Vector2(1100f, 36f));

        // 3 cartes cote a cote
        float largeurCarte = 430f;
        float hauteurCarte = 370f;
        float ecart = 42f;
        float departX = -((tirageActuel.Count - 1) * (largeurCarte + ecart)) * 0.5f;

        for (int i = 0; i < tirageActuel.Count; i++)
        {
            int idx = i;
            Marque m = tirageActuel[i];
            float cx = departX + i * (largeurCarte + ecart);

            // Bordure doree externe
            var bord = CreerFond("Carte_" + (i + 1), racineCanvas.transform, new Color(0.84f, 0.66f, 0.30f, 1f), true);
            Poser(bord.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(cx, -24f), new Vector2(largeurCarte, hauteurCarte));

            var btn = bord.gameObject.AddComponent<Button>();
            btn.targetGraphic = bord;
            var cb = btn.colors;
            cb.normalColor = new Color(0.84f, 0.66f, 0.30f, 1f);
            cb.highlightedColor = new Color(1.00f, 0.90f, 0.52f, 1f);
            cb.pressedColor = new Color(0.64f, 0.48f, 0.20f, 1f);
            cb.selectedColor = cb.highlightedColor;
            btn.colors = cb;
            btn.onClick.AddListener(() => Choisir(idx));

            // Fond bois sombre interieur
            var fond = CreerFond("Fond", bord.transform, new Color(0.11f, 0.08f, 0.09f, 0.98f), false);
            Etirer(fond.rectTransform, 5f, 5f);

            // Bandeau accent en haut de carte
            var bandeau = CreerFond("Accent", fond.transform, m.accent, false);
            Poser(bandeau.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(largeurCarte - 18f, 8f));

            // Badge touche [1] / [2] / [3]
            var badge = CreerTexte("Badge", fond.transform, "[" + (i + 1) + "]", fontTitre, 22f,
                m.accent, TextAlignmentOptions.Center);
            Poser(badge.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(120f, 32f));

            // Nom du geste
            var tNom = CreerTexte("Nom", fond.transform, m.titre, fontTitre, 34f,
                new Color(0.98f, 0.94f, 0.85f, 1f), TextAlignmentOptions.Center);
            Poser(tNom.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(380f, 48f));

            // Effet chiffre mis en avant
            var tEffet = CreerTexte("Effet", fond.transform, m.effet, fontTitre, 25f, m.accent, TextAlignmentOptions.Center);
            Poser(tEffet.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 28f), new Vector2(380f, 40f));

            // Filet fin au centre de la carte (10 px au-dessus de la description)
            var filet = CreerFond("Filet", fond.transform, new Color(0.84f, 0.66f, 0.30f, 0.45f), false);
            Poser(filet.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(310f, 2f));

            // Description courte ancree sous le filet (aucun chevauchement meme sur 3 lignes)
            var tDesc = CreerTexte("Description", fond.transform, m.description, fontCorps, 18.5f,
                new Color(0.88f, 0.84f, 0.78f, 0.94f), TextAlignmentOptions.Top);
            tDesc.textWrappingMode = TextWrappingModes.Normal;
            Poser(tDesc.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -58f), new Vector2(360f, 92f));

            // Pied de carte CTA
            var tCta = CreerTexte("Cta", fond.transform, "CHOISIR", fontTitre, 22f,
                new Color(0.98f, 0.84f, 0.40f, 1f), TextAlignmentOptions.Center);
            Poser(tCta.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(220f, 34f));
        }
    }

    private static TMP_FontAsset TrouverPolice(string motif)
    {
        foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
        {
            if (f != null && f.name.IndexOf(motif, System.StringComparison.OrdinalIgnoreCase) >= 0)
                return f;
        }
        return null;
    }

    private static Image CreerFond(string nom, Transform parent, Color couleur, bool raycast)
    {
        var go = new GameObject(nom, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = couleur;
        img.raycastTarget = raycast;
        return img;
    }

    private static TextMeshProUGUI CreerTexte(string nom, Transform parent, string contenu, TMP_FontAsset police,
        float taille, Color couleur, TextAlignmentOptions align)
    {
        var go = new GameObject(nom, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        if (police != null) tmp.font = police;
        tmp.text = contenu;
        tmp.fontSize = taille;
        tmp.color = couleur;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void Poser(RectTransform rt, Vector2 ancre, Vector2 pos, Vector2 taille)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = ancre;
        rt.anchoredPosition = pos;
        rt.sizeDelta = taille;
    }

    private static void Etirer(RectTransform rt, float mx, float my)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(mx, my);
        rt.offsetMax = new Vector2(-mx, -my);
    }
}
