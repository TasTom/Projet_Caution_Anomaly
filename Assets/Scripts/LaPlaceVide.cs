using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Boss de la Strate 3 Mirevaux (LORE.md §10.1) — LA PLACE VIDE :
///  « Occupation. Ne se bat pas : se remplit. Le joueur doit tenir une surface, pas vider une barre de vie. »
///
/// Deroulement :
///  1. Le joueur entre sur la Place Vide -> debut de la veillee, musique de boss, jauge de Tenue (0..100 %).
///  2. Rester dans le cercle de veillee fait monter la Tenue (+6,8 %/s) ; en sortir la fait reculer (-3,2 %/s).
///  3. Trois vagues d'echos surgissent a 0 %, 35 % et 70 % (Slimes, Chomps et Trous-en-forme-de-gens qui
///     poussent hors du cercle).
///  4. A 100 % : tous les echos restants se dissipent, la Place est tenue, entree Carnet debloquee,
///     portail de victoire ouvert et tirage d'une Marque de Veillee (ChoixAmeliorationUI).
/// </summary>
public class LaPlaceVide : MonoBehaviour
{
    public static LaPlaceVide instance;

    [Header("Zone de la Place Vide")]
    public Transform centrePlace;
    public float rayonZone = 5.4f;
    public SpriteRenderer sceauSol;
    public GameObject portailVictoire;

    [Header("Cadence et vagues")]
    public float tauxRemplissage = 0.068f;
    public float tauxRecul = 0.032f;
    public GameObject prefabSlime;
    public GameObject prefabChomp;
    public Sprite spriteTrou;
    public Sprite spriteOmbreTrou;

    [Header("Musiques")]
    public AudioSource ambientMusic;
    public AudioSource bossMusic;
    public AudioSource victoryMusic;
    public float fadeDuration = 1f;

    public bool CombatDemarre { get; private set; }
    public bool EstTenue { get; private set; }
    public float Progression { get; private set; }

    private int vagueMaxLancee = -1;
    private readonly List<MobHealth> echosActifs = new List<MobHealth>();

    // HUD dedie a la jauge de Tenue
    private GameObject canvasJauge;
    private RectTransform fillRect;
    private Image fillImg;
    private TMP_Text txtStatut;
    private TMP_Text txtPct;

    private static readonly Color CouleurVide = new Color(0.68f, 0.44f, 0.96f, 0.72f);
    private static readonly Color CouleurTenue = new Color(0.98f, 0.82f, 0.34f, 0.92f);

    private void Awake()
    {
        if (instance != null && instance != this) return;
        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (canvasJauge != null) Destroy(canvasJauge);
    }

    private void Update()
    {
        if (sceauSol != null)
        {
            float vit = EstTenue ? 14f : (CombatDemarre ? 22f : 6f);
            sceauSol.transform.localRotation = Quaternion.Euler(0f, 0f, (Time.time * vit) % 360f);
        }

        if (EstTenue) return;
        if (PlayerHealth.instance == null || PlayerHealth.instance.EstMort)
        {
            if (canvasJauge != null) canvasJauge.SetActive(false);
            return;
        }

        Vector3 centre = centrePlace != null ? centrePlace.position : transform.position;
        float dist = Vector2.Distance(PlayerHealth.instance.transform.position, centre);

        if (!CombatDemarre)
        {
            if (dist <= rayonZone + 1.4f) DemarrerVeillee();
            return;
        }

        if (canvasJauge != null)
            canvasJauge.SetActive(!ChoixAmeliorationUI.EstOuvert && !PauseMenu.gameIsPaused);

        if (DialogueUI.IsOpen || PauseMenu.gameIsPaused || ChoixAmeliorationUI.EstOuvert) return;

        bool dansCercle = dist <= rayonZone;
        if (dansCercle)
            Progression = Mathf.Clamp01(Progression + tauxRemplissage * Time.deltaTime);
        else
            Progression = Mathf.Clamp01(Progression - tauxRecul * Time.deltaTime);

        if (sceauSol != null)
        {
            Color c = Color.Lerp(CouleurVide, CouleurTenue, dansCercle ? Mathf.Max(0.35f, Progression) : Progression * 0.4f);
            c.a = dansCercle ? 0.86f : 0.45f;
            sceauSol.color = c;
        }

        MettreAJourHud(dansCercle);

        if (Progression >= 0.35f && vagueMaxLancee < 1)
        {
            LancerVague(1);
            MessageDisplay.Show("LA PLACE SE REMPLIT — TIENS TON SOL", 2.4f);
        }
        else if (Progression >= 0.70f && vagueMaxLancee < 2)
        {
            LancerVague(2);
            MessageDisplay.Show("DERNIERE POUSSEE — NE CEDE PAS", 2.4f);
        }

        if (Progression >= 1f)
        {
            TerminerVeillee();
        }
    }

    public void DemarrerVeillee()
    {
        if (CombatDemarre || EstTenue) return;
        CombatDemarre = true;
        CreerJaugeHud();
        MessageDisplay.Show("LA PLACE VIDE — TIENS LE CERCLE SANS CEDER", 3.2f);
        StartCoroutine(Crossfade(bossMusic, ambientMusic));
        LancerVague(0);
    }

    /// <summary>Avance manuellement la progression (utile pour les tests automatises en Play Mode).</summary>
    public void ForcerProgression(float valeur)
    {
        if (!CombatDemarre) DemarrerVeillee();
        Progression = Mathf.Clamp01(valeur);
        MettreAJourHud(true);
        if (Progression >= 1f && !EstTenue) TerminerVeillee();
    }

    private void LancerVague(int num)
    {
        vagueMaxLancee = num;
        Vector3 centre = centrePlace != null ? centrePlace.position : transform.position;
        float rSpawn = rayonZone + 1.8f;

        if (num == 0)
        {
            InvoquerMob(prefabSlime, centre + Polaire(rSpawn, 30f), 115f, 35);
            InvoquerMob(prefabSlime, centre + Polaire(rSpawn, 150f), 115f, 35);
            InvoquerMob(prefabChomp, centre + Polaire(rSpawn, 270f), 145f, 45);
            InvoquerTrou(centre + Polaire(rayonZone * 0.65f, 90f));
        }
        else if (num == 1)
        {
            InvoquerMob(prefabChomp, centre + Polaire(rSpawn, 20f), 150f, 45);
            InvoquerMob(prefabChomp, centre + Polaire(rSpawn, 200f), 150f, 45);
            InvoquerTrou(centre + Polaire(rayonZone * 0.68f, 120f));
            InvoquerTrou(centre + Polaire(rayonZone * 0.68f, 300f));
        }
        else
        {
            InvoquerMob(prefabSlime, centre + Polaire(rSpawn, 0f), 125f, 40);
            InvoquerMob(prefabSlime, centre + Polaire(rSpawn, 180f), 125f, 40);
            InvoquerMob(prefabChomp, centre + Polaire(rSpawn, 90f), 160f, 50);
            InvoquerMob(prefabChomp, centre + Polaire(rSpawn, 270f), 160f, 50);
            InvoquerTrou(centre + Polaire(rayonZone * 0.62f, 45f));
            InvoquerTrou(centre + Polaire(rayonZone * 0.62f, 225f));
        }
    }

    private void InvoquerMob(GameObject prefab, Vector3 pos, float pv, int xp)
    {
        if (prefab == null) return;
        var go = Instantiate(prefab, pos, Quaternion.identity);
        go.name = "Echo_PlaceVide_" + echosActifs.Count;
        var mh = go.GetComponent<MobHealth>();
        if (mh != null)
        {
            mh.maxHealth = pv;
            mh.currentHealth = pv;
            mh.xpReward = xp;
            echosActifs.Add(mh);
        }
        var sr = go.GetComponent<SpriteRenderer>();
        if (sr != null) sr.color = new Color(0.84f, 0.78f, 0.96f, 0.92f);
        var b = go.GetComponent<MobBasic>();
        if (b != null) { b.teinteRepos = new Color(0.84f, 0.78f, 0.96f, 0.92f); b.Target = PlayerHealth.instance != null ? PlayerHealth.instance.gameObject : null; }
        var c = go.GetComponent<MobChomp>();
        if (c != null) { c.teinteRepos = new Color(0.84f, 0.78f, 0.96f, 0.92f); c.Target = PlayerHealth.instance != null ? PlayerHealth.instance.gameObject : null; }
    }

    private void InvoquerTrou(Vector3 pos)
    {
        var go = new GameObject("Trou_PlaceVide_" + echosActifs.Count);
        go.tag = "Mob";
        int layerMob = LayerMask.NameToLayer("Mob");
        if (layerMob >= 0) go.layer = layerMob;
        go.transform.position = pos;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = spriteTrou;
        sr.sortingLayerName = "Props";
        sr.sortingOrder = 0;
        sr.spriteSortPoint = SpriteSortPoint.Pivot;

        if (spriteOmbreTrou != null)
        {
            var sh = new GameObject("Ombre");
            sh.transform.SetParent(go.transform, false);
            var srSh = sh.AddComponent<SpriteRenderer>();
            srSh.sprite = spriteOmbreTrou;
            srSh.sortingLayerName = "Ombre_Sol";
            srSh.sortingOrder = 1;
            srSh.spriteSortPoint = SpriteSortPoint.Pivot;
        }

        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        var col = go.AddComponent<CircleCollider2D>();
        col.radius = 0.48f;
        col.offset = new Vector2(0f, 0.55f);

        var mh = go.AddComponent<MobHealth>();
        mh.maxHealth = 95f;
        mh.currentHealth = 95f;
        mh.xpReward = 40;
        echosActifs.Add(mh);

        go.AddComponent<TrouSilhouette>();
    }

    private void TerminerVeillee()
    {
        EstTenue = true;
        if (canvasJauge != null) { Destroy(canvasJauge); canvasJauge = null; }
        if (sceauSol != null) sceauSol.color = CouleurTenue;

        // Dissipe tous les echos restants
        foreach (var mh in echosActifs)
        {
            if (mh != null && !mh.EstMort) mh.MobDie();
        }
        echosActifs.Clear();

        SfxProceduraux.JouerVictoire();
        CarnetVeilleur.Debloquer("mob_place_vide");
        MessageDisplay.Show("LA PLACE VIDE EST TENUE — MIREVAUX RESPIRE", 4.0f);

        if (portailVictoire != null)
        {
            portailVictoire.SetActive(true);
            MessageDisplay.Show("LA BORNE DE RETOUR VERS LE BOURG EST OUVERTE", 3.4f);
        }

        StartCoroutine(Crossfade(victoryMusic, bossMusic));
        StartCoroutine(ProposerMarqueApresDelai(1.45f));
    }

    private IEnumerator ProposerMarqueApresDelai(float delai)
    {
        yield return new WaitForSecondsRealtime(delai);
        if (PlayerHealth.instance == null || !PlayerHealth.instance.EstMort)
        {
            ChoixAmeliorationUI.ProposerTirage(3);
        }
    }

    private void CreerJaugeHud()
    {
        if (canvasJauge != null) return;
        canvasJauge = new GameObject("HUD_PlaceVide");
        var cv = canvasJauge.AddComponent<Canvas>();
        cv.renderMode = RenderMode.ScreenSpaceOverlay;
        cv.sortingOrder = 30;
        var sc = canvasJauge.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920f, 1080f);
        sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        sc.matchWidthOrHeight = 0.5f;

        TMP_FontAsset fontTitre = null;
        foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            if (f != null && f.name.IndexOf("Oswald", System.StringComparison.OrdinalIgnoreCase) >= 0) { fontTitre = f; break; }
        fontTitre ??= TMP_Settings.defaultFontAsset;

        // Cadre bois + or en haut-centre (sous le bandeau de message)
        var bord = new GameObject("Cadre", typeof(RectTransform));
        bord.transform.SetParent(canvasJauge.transform, false);
        var rtB = bord.GetComponent<RectTransform>();
        rtB.anchorMin = rtB.anchorMax = rtB.pivot = new Vector2(0.5f, 1f);
        rtB.anchoredPosition = new Vector2(0f, -138f);
        rtB.sizeDelta = new Vector2(560f, 66f);
        bord.AddComponent<Image>().color = new Color(0.84f, 0.66f, 0.30f, 1f);

        var fond = new GameObject("Fond", typeof(RectTransform));
        fond.transform.SetParent(bord.transform, false);
        var rtF = fond.GetComponent<RectTransform>();
        rtF.anchorMin = Vector2.zero; rtF.anchorMax = Vector2.one;
        rtF.offsetMin = new Vector2(3f, 3f); rtF.offsetMax = new Vector2(-3f, -3f);
        fond.AddComponent<Image>().color = new Color(0.11f, 0.08f, 0.12f, 0.94f);

        var goLbl = new GameObject("Statut", typeof(RectTransform));
        goLbl.transform.SetParent(fond.transform, false);
        var rtL = goLbl.GetComponent<RectTransform>();
        rtL.anchorMin = rtL.anchorMax = rtL.pivot = new Vector2(0f, 1f);
        rtL.anchoredPosition = new Vector2(14f, -6f);
        rtL.sizeDelta = new Vector2(400f, 26f);
        txtStatut = goLbl.AddComponent<TextMeshProUGUI>();
        txtStatut.font = fontTitre;
        txtStatut.fontSize = 20f;
        txtStatut.color = new Color(0.98f, 0.90f, 0.62f, 1f);
        txtStatut.text = "LA PLACE VIDE — TIENS LE CERCLE";

        var goPct = new GameObject("Pct", typeof(RectTransform));
        goPct.transform.SetParent(fond.transform, false);
        var rtP = goPct.GetComponent<RectTransform>();
        rtP.anchorMin = rtP.anchorMax = rtP.pivot = new Vector2(1f, 1f);
        rtP.anchoredPosition = new Vector2(-14f, -6f);
        rtP.sizeDelta = new Vector2(100f, 26f);
        txtPct = goPct.AddComponent<TextMeshProUGUI>();
        txtPct.font = fontTitre;
        txtPct.fontSize = 20f;
        txtPct.alignment = TextAlignmentOptions.Right;
        txtPct.color = new Color(0.98f, 0.94f, 0.85f, 1f);
        txtPct.text = "0 %";

        var piste = new GameObject("Piste", typeof(RectTransform));
        piste.transform.SetParent(fond.transform, false);
        var rtPi = piste.GetComponent<RectTransform>();
        rtPi.anchorMin = new Vector2(0f, 0f); rtPi.anchorMax = new Vector2(1f, 0f);
        rtPi.pivot = new Vector2(0.5f, 0f);
        rtPi.anchoredPosition = new Vector2(0f, 9f);
        rtPi.sizeDelta = new Vector2(-28f, 16f);
        piste.AddComponent<Image>().color = new Color(0.18f, 0.14f, 0.24f, 1f);

        var fill = new GameObject("Fill", typeof(RectTransform));
        fill.transform.SetParent(piste.transform, false);
        fillRect = fill.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(0f, 1f);
        fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
        fillImg = fill.AddComponent<Image>();
        fillImg.color = CouleurTenue;
    }

    private void MettreAJourHud(bool dansCercle)
    {
        if (fillRect != null)
        {
            fillRect.anchorMax = new Vector2(Mathf.Clamp01(Progression), 1f);
            fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
        }
        if (fillImg != null)
            fillImg.color = dansCercle ? CouleurTenue : new Color(0.66f, 0.44f, 0.92f, 1f);
        if (txtPct != null)
            txtPct.text = Mathf.RoundToInt(Progression * 100f) + " %";
        if (txtStatut != null)
            txtStatut.text = dansCercle ? "LA PLACE VIDE — VEILLEE EN COURS" : "REVIENS DANS LE CERCLE !";
    }

    private static Vector3 Polaire(float r, float deg)
    {
        float rad = deg * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(rad) * r, Mathf.Sin(rad) * r, 0f);
    }

    private IEnumerator Crossfade(AudioSource fadeIn, AudioSource fadeOut)
    {
        float startOut = fadeOut != null ? fadeOut.volume : 0f;
        if (fadeIn != null)
        {
            fadeIn.volume = 0f;
            if (!fadeIn.isPlaying) fadeIn.Play();
        }
        float t = 0f;
        while (t < fadeDuration)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / Mathf.Max(0.01f, fadeDuration));
            if (fadeIn != null) fadeIn.volume = u * 0.52f;
            if (fadeOut != null) fadeOut.volume = Mathf.Lerp(startOut, 0f, u);
            yield return null;
        }
        if (fadeOut != null) { fadeOut.volume = 0f; fadeOut.Stop(); }
    }
}
