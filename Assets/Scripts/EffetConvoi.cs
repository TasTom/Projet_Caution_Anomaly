using UnityEngine;

/// <summary>
/// Signature visuelle du boss duo « Le Convoi » dans Le Bornage :
///  - Lien spectral ondulant (LineRenderer) entre Le_Convoi_Tete et Le_Convoi_Suite
///    tant que les deux moities sont vivantes (« LES DEUX PLANS SE SUPERPOSENT »).
///  - Sceaux runiques rotatifs sous chaque moitie, qui s'intensifient en overdrive
///    lorsque l'une des deux moities tombe.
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

    private LineRenderer lien;
    private Material matLien;
    private SpriteRenderer srSceauTete;
    private SpriteRenderer srSceauSuite;

    private static readonly Color CyanSpectral = new Color(0.44f, 0.94f, 1.00f, 0.86f);
    private static readonly Color LavandeSpectrale = new Color(0.76f, 0.64f, 1.00f, 0.78f);
    private static readonly Color OverdriveCyan = new Color(0.78f, 0.99f, 1.00f, 0.96f);

    private void Start()
    {
        if (sceauTete != null) srSceauTete = sceauTete.GetComponent<SpriteRenderer>();
        if (sceauSuite != null) srSceauSuite = sceauSuite.GetComponent<SpriteRenderer>();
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

        var grad = new Gradient();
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
        lien.colorGradient = grad;
        lien.widthMultiplier = largeurBase;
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

        AnimerSceau(sceauTete, srSceauTete, haloTete, teteVivante, seulSurvivant, 18f, t);
        AnimerSceau(sceauSuite, srSceauSuite, haloSuite, suiteVivante, seulSurvivant, -22f, t + 1.4f);

        if (lien == null) return;
        lien.enabled = duoActif;
        if (!duoActif) return;

        Vector3 a = tete.transform.position + new Vector3(0f, 0.85f, 0f);
        Vector3 b = suite.transform.position + new Vector3(0f, 0.78f, 0f);
        Vector3 dir = b - a;
        float dist = dir.magnitude;
        Vector3 perp = dist > 0.001f ? new Vector3(-dir.y / dist, dir.x / dist, 0f) : Vector3.up;

        int n = lien.positionCount;
        float pulse = 0.86f + 0.18f * Mathf.Sin(t * 4.5f);
        lien.widthMultiplier = largeurBase * pulse;

        for (int i = 0; i < n; i++)
        {
            float u = i / (float)(n - 1);
            float env = Mathf.Sin(u * Mathf.PI);
            float onde = (Mathf.Sin(u * 10f - t * 5.2f) * 0.65f + Mathf.Sin(u * 18f + t * 7.8f) * 0.35f)
                         * amplitudeOnde * env;
            lien.SetPosition(i, Vector3.Lerp(a, b, u) + perp * onde);
        }
    }

    private static void AnimerSceau(Transform sceau, SpriteRenderer srSceau, SpriteRenderer halo,
        bool vivant, bool overdrive, float vitesseDeg, float t)
    {
        if (sceau != null)
        {
            sceau.gameObject.SetActive(vivant);
            if (vivant)
            {
                float mult = overdrive ? 1.9f : 1f;
                // Le parent applique l'aplatissement 52° (scale Y = 0.60), on tourne l'enfant dans son plan.
                sceau.localRotation = Quaternion.Euler(0f, 0f, (t * vitesseDeg * mult) % 360f);
                if (srSceau != null)
                {
                    float a = (overdrive ? 0.88f : 0.62f) + 0.14f * Mathf.Sin(t * (overdrive ? 6f : 3f));
                    Color c = overdrive ? OverdriveCyan : CyanSpectral;
                    c.a = Mathf.Clamp01(a);
                    srSceau.color = c;
                }
            }
        }

        if (halo != null)
        {
            halo.gameObject.SetActive(vivant);
            if (vivant)
            {
                float a = (overdrive ? 0.84f : 0.56f) + 0.12f * Mathf.Sin(t * 4.2f);
                Color c = overdrive ? OverdriveCyan : new Color(0.52f, 0.90f, 1.00f, a);
                c.a = Mathf.Clamp01(a);
                halo.color = c;
            }
        }
    }
}
