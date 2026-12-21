using UnityEngine;

/// <summary>
/// Mecanique et signature visuelle du boss duo « Le Convoi » dans Le Bornage (LORE.md §10.1) :
///  - Superposition cyclique tant que les deux moities sont vivantes : une moitie est ancree
///    (100 % degats, sceau vif) tandis que l'autre est dephasee (25 % degats, semi-translucide).
///  - Convergence : pendant 2 s a chaque bascule, OU des que les deux moities sont rassemblees
///    a moins de 3,8 u l'une de l'autre, les deux plans coincident (125 % degats sur les deux,
///    lien spectral or-cyan eclatant).
///  - Phase 2 (Surcharge) : quand l'une des deux moities tombe, le lien se brise et la survivante
///    passe en overdrive (+32 % vitesse, 100 % degats, sceau rapide).
/// </summary>
public class EffetConvoi : MonoBehaviour
{
    public MobHealth tete;
    public MobHealth suite;
    public Transform sceauTete;
    public Transform sceauSuite;
    public SpriteRenderer haloTete;
    public SpriteRenderer haloSuite;

    [Header("Lien spectral")]
    public int segments = 22;
    public float largeurBase = 0.15f;
    public float amplitudeOnde = 0.22f;

    [Header("Mecanique de Superposition")]
    public float dureePhase = 6.0f;
    public float dureeConvergence = 2.0f;
    public float distanceConvergence = 2.4f;
    public float multDegatsDephase = 0.25f;
    public float multDegatsConvergence = 1.25f;
    public float bonusVitesseSurcharge = 1.32f;

    /// <summary>Etat de superposition courant, lisible pour les tests et le debogage.</summary>
    public string EtatSuperposition { get; private set; } = "TETE_ANCREE";

    private LineRenderer lien;
    private Material matLien;
    private SpriteRenderer srSceauTete;
    private SpriteRenderer srSceauSuite;
    private MobChomp iaTete;
    private MobBasic iaSuite;
    private bool surchargeAnnoncee;
    private float horlogeSuperposition;

    private static readonly Color CyanSpectral = new Color(0.44f, 0.94f, 1.00f, 0.86f);
    private static readonly Color LavandeSpectrale = new Color(0.76f, 0.64f, 1.00f, 0.78f);
    private static readonly Color OrConvergence = new Color(1.00f, 0.88f, 0.36f, 0.96f);
    private static readonly Color OverdriveCyan = new Color(0.78f, 0.99f, 1.00f, 0.96f);
    private static readonly Color TeinteDephasee = new Color(0.62f, 0.78f, 1.00f, 0.44f);
    private static readonly Color TeinteSurcharge = new Color(0.90f, 1.00f, 1.00f, 1.00f);
    private static readonly Color TeinteConvergence = new Color(1.00f, 0.97f, 0.86f, 1.00f);

    private void Start()
    {
        if (sceauTete != null) srSceauTete = sceauTete.GetComponent<SpriteRenderer>();
        if (sceauSuite != null) srSceauSuite = sceauSuite.GetComponent<SpriteRenderer>();
        if (tete != null) iaTete = tete.GetComponent<MobChomp>();
        if (suite != null) iaSuite = suite.GetComponent<MobBasic>();
        CreerLienSpectral();
    }

    private void CreerLienSpectral()
    {
        var go = new GameObject("Lien_Spectral_Convoi");
        go.transform.SetParent(transform, false);
        lien = go.AddComponent<LineRenderer>();
        lien.positionCount = Mathf.Max(8, segments);
        lien.useWorldSpace = true;
        lien.sortingLayerName = "Props";
        lien.sortingOrder = 12;
        lien.numCapVertices = 2;
        lien.textureMode = LineTextureMode.Stretch;

        var sh = Shader.Find("Sprites/Default");
        if (sh != null)
        {
            matLien = new Material(sh);
            lien.sharedMaterial = matLien;
        }

        // Exclut le lien du masque de contour pixel-art (evite un trait noir autour de l'energie).
        var mpb = new MaterialPropertyBlock();
        lien.GetPropertyBlock(mpb);
        mpb.SetFloat("_HorsMasque", 1f);
        lien.SetPropertyBlock(mpb);

        AppliquerCouleurLien(false);
        lien.widthMultiplier = largeurBase;
    }

    private void AppliquerCouleurLien(bool convergence)
    {
        if (lien == null) return;
        var grad = new Gradient();
        if (convergence)
        {
            grad.SetKeys(
                new[] {
                    new GradientColorKey(OrConvergence, 0f),
                    new GradientColorKey(OverdriveCyan, 0.5f),
                    new GradientColorKey(OrConvergence, 1f)
                },
                new[] {
                    new GradientAlphaKey(0.88f, 0f),
                    new GradientAlphaKey(1.00f, 0.5f),
                    new GradientAlphaKey(0.88f, 1f)
                }
            );
        }
        else
        {
            grad.SetKeys(
                new[] {
                    new GradientColorKey(CyanSpectral, 0f),
                    new GradientColorKey(LavandeSpectrale, 0.5f),
                    new GradientColorKey(CyanSpectral, 1f)
                },
                new[] {
                    new GradientAlphaKey(0.70f, 0f),
                    new GradientAlphaKey(0.92f, 0.5f),
                    new GradientAlphaKey(0.70f, 1f)
                }
            );
        }
        lien.colorGradient = grad;
    }

    private void OnDestroy()
    {
        if (matLien != null) Destroy(matLien);
    }

    private void LateUpdate()
    {
        bool teteVivante = tete != null && tete.gameObject.activeInHierarchy && tete.currentHealth > 0f;
        bool suiteVivante = suite != null && suite.gameObject.activeInHierarchy && suite.currentHealth > 0f;
        bool duoActif = teteVivante && suiteVivante;
        bool seulSurvivant = teteVivante ^ suiteVivante;

        float t = Time.time;

        bool convergence = false;
        bool teteAncree = true;
        bool suiteAncree = true;

        if (duoActif)
        {
            horlogeSuperposition += Time.deltaTime;
            float demiCycle = Mathf.Max(1f, dureePhase + dureeConvergence);
            float cycle = demiCycle * 2f;
            float pos = horlogeSuperposition % cycle;

            float dist = Vector2.Distance(tete.transform.position, suite.transform.position);
            bool proche = dist <= distanceConvergence;

            if (proche || (pos >= dureePhase && pos < demiCycle) || pos >= demiCycle + dureePhase)
            {
                convergence = true;
                teteAncree = true;
                suiteAncree = true;
                EtatSuperposition = "CONVERGENCE";
            }
            else if (pos < dureePhase)
            {
                teteAncree = true;
                suiteAncree = false;
                EtatSuperposition = "TETE_ANCREE";
            }
            else
            {
                teteAncree = false;
                suiteAncree = true;
                EtatSuperposition = "SUITE_ANCREE";
            }

            AppliquerEtatMoitie(tete, iaTete, null, teteAncree, convergence, false);
            AppliquerEtatMoitie(suite, null, iaSuite, suiteAncree, convergence, false);
        }
        else if (seulSurvivant)
        {
            EtatSuperposition = "SURCHARGE";
            if (!surchargeAnnoncee)
            {
                surchargeAnnoncee = true;
                MessageDisplay.Show("LE CONVOI SE REFERME — SURCHARGE", 2.4f);
            }
            if (teteVivante) AppliquerEtatMoitie(tete, iaTete, null, true, false, true);
            if (suiteVivante) AppliquerEtatMoitie(suite, null, iaSuite, true, false, true);
        }
        else
        {
            EtatSuperposition = "VAINCU";
        }

        AnimerSceau(sceauTete, srSceauTete, haloTete, teteVivante, teteAncree, convergence, seulSurvivant, 18f, t);
        AnimerSceau(sceauSuite, srSceauSuite, haloSuite, suiteVivante, suiteAncree, convergence, seulSurvivant, -22f, t + 1.4f);

        if (lien == null) return;
        lien.enabled = duoActif;
        if (!duoActif) return;

        AppliquerCouleurLien(convergence);

        Vector3 a = tete.transform.position + new Vector3(0f, 0.85f, 0f);
        Vector3 b = suite.transform.position + new Vector3(0f, 0.78f, 0f);
        Vector3 dir = b - a;
        float d = dir.magnitude;
        Vector3 perp = d > 0.001f ? new Vector3(-dir.y / d, dir.x / d, 0f) : Vector3.up;

        int n = lien.positionCount;
        float multLarg = convergence ? 1.55f : 1f;
        float pulse = (0.86f + 0.18f * Mathf.Sin(t * (convergence ? 8.5f : 4.5f))) * multLarg;
        lien.widthMultiplier = largeurBase * pulse;

        for (int i = 0; i < n; i++)
        {
            float u = i / (float)(n - 1);
            float env = Mathf.Sin(u * Mathf.PI);
            float amp = convergence ? amplitudeOnde * 0.55f : amplitudeOnde;
            float onde = (Mathf.Sin(u * 10f - t * 5.2f) * 0.65f + Mathf.Sin(u * 18f + t * 7.8f) * 0.35f) * amp * env;
            lien.SetPosition(i, Vector3.Lerp(a, b, u) + perp * onde);
        }
    }

    private void AppliquerEtatMoitie(MobHealth mh, MobChomp chomp, MobBasic basic,
        bool ancre, bool convergence, bool surcharge)
    {
        if (mh == null) return;
        mh.multiplicateurDegatsRecus = surcharge
            ? 1f
            : (convergence ? multDegatsConvergence : (ancre ? 1f : multDegatsDephase));

        Color teinte = surcharge
            ? TeinteSurcharge
            : (convergence ? TeinteConvergence : (ancre ? Color.white : TeinteDephasee));

        float vit = surcharge ? bonusVitesseSurcharge : 1f;
        if (chomp != null) { chomp.teinteRepos = teinte; chomp.multiplicateurVitesse = vit; }
        if (basic != null) { basic.teinteRepos = teinte; basic.multiplicateurVitesse = vit; }
    }

    private static void AnimerSceau(Transform sceau, SpriteRenderer srSceau, SpriteRenderer halo,
        bool vivant, bool ancre, bool convergence, bool overdrive, float vitesseDeg, float t)
    {
        if (sceau != null)
        {
            sceau.gameObject.SetActive(vivant);
            if (vivant)
            {
                float mult = overdrive ? 2.1f : (convergence ? 1.5f : (ancre ? 1.0f : 0.45f));
                sceau.localRotation = Quaternion.Euler(0f, 0f, (t * vitesseDeg * mult) % 360f);
                if (srSceau != null)
                {
                    Color c = overdrive
                        ? OverdriveCyan
                        : (convergence ? OrConvergence : (ancre ? CyanSpectral : new Color(0.54f, 0.64f, 0.88f, 0.32f)));
                    float baseAlpha = overdrive ? 0.90f : (convergence ? 0.88f : (ancre ? 0.72f : 0.28f));
                    c.a = Mathf.Clamp01(baseAlpha + 0.12f * Mathf.Sin(t * (overdrive ? 6f : 3.2f)));
                    srSceau.color = c;
                }
            }
        }

        if (halo != null)
        {
            halo.gameObject.SetActive(vivant);
            if (vivant)
            {
                Color c = overdrive
                    ? OverdriveCyan
                    : (convergence ? OrConvergence : (ancre ? new Color(0.52f, 0.90f, 1.00f, 1f) : new Color(0.46f, 0.54f, 0.76f, 1f)));
                float a = (overdrive ? 0.84f : (convergence ? 0.78f : (ancre ? 0.56f : 0.20f))) + 0.10f * Mathf.Sin(t * 4.2f);
                c.a = Mathf.Clamp01(a);
                halo.color = c;
            }
        }
    }
}
