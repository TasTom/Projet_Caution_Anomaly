using UnityEngine;

/// <summary>
/// Post-traitement plein ecran : vignette, etalonnage, aberration chromatique,
/// lignes de balayage et voile de degats.
///
/// A poser sur la camera principale. Le shader est applique via OnRenderImage,
/// ce qui fonctionne avec le pipeline Built-in.
///
/// Le voile rouge se declenche a la baisse de vie et a chaque coup recu.
/// </summary>
[RequireComponent(typeof(Camera))]
[ExecuteAlways]
public class PostFX : MonoBehaviour
{
    [Header("Vignette")]
    [Tooltip("Rayon ou la vignette commence a assombrir.")]
    [Range(0f, 2f)] public float vignetteIntensity = 0.85f;

    [Tooltip("Douceur de la transition de la vignette.")]
    [Range(0.01f, 2f)] public float vignetteSoftness = 0.65f;

    [Header("Etalonnage")]
    [Tooltip("Couleur vers laquelle les tons moyens sont tires.")]
    public Color tintColor = new Color(1f, 0.94f, 1f, 1f);

    [Tooltip("Force de la teinte. 0 = aucune.")]
    [Range(0f, 1f)] public float tintAmount = 0.12f;

    [Tooltip("Saturation. 1 = inchangee.")]
    [Range(0f, 2f)] public float saturation = 1.08f;

    [Tooltip("Contraste. 1 = inchange.")]
    [Range(0.5f, 2f)] public float contrast = 1.06f;

    [Header("Aberration chromatique")]
    [Tooltip("Separation des canaux, plus forte vers les bords. 0 = desactive.")]
    [Range(0f, 3f)] public float aberration = 0.35f;

    [Header("Lignes de balayage")]
    [Tooltip("Intensite des lignes. 0 = desactive (recommande pour garder l'image nette).")]
    [Range(0f, 0.5f)] public float scanlineIntensity = 0.04f;

    [Tooltip("Nombre de lignes sur la hauteur de l'ecran.")]
    public float scanlineCount = 540f;

    [Header("Degats")]
    [Tooltip("Couleur du voile quand le joueur est touche.")]
    public Color damageColor = new Color(0.75f, 0.05f, 0.12f, 0.55f);

    [Tooltip("Montee du voile a chaque coup, en secondes.")]
    public float damageRise = 0.08f;

    [Tooltip("Vitesse de disparition du voile.")]
    public float damageFade = 1.6f;

    [Tooltip("Voile permanent quand la vie est basse.")]
    [Range(0f, 1f)] public float lowHealthAmount = 0.45f;

    [Header("Anomalie")]
    [Tooltip("Intensifie l'aberration pres de l'anomalie.")]
    public bool intensifyNearAnomaly = true;

    [Tooltip("Duree du battement du coeur quand la vie est basse.")]
    public float lowHealthPulseSpeed = 3f;

    private Material material;
    private Shader shader;

    private float damageFlash;
    private float currentDamage;

    private PlayerHealth playerHealth;
    private Transform anomaly;
    private float anomalyRange = 22f;

    private void OnEnable()
    {
        shader = Shader.Find("CautionAnomaly/PostFX");
        if (shader == null)
        {
            Debug.LogWarning("PostFX : shader 'CautionAnomaly/PostFX' introuvable.");
            enabled = false;
            return;
        }

        material = new Material(shader);
        material.hideFlags = HideFlags.HideAndDontSave;

        playerHealth = FindPlayerHealth();
        if (playerHealth != null)
        {
            playerHealth.Damaged += OnPlayerDamaged;
        }

        if (intensifyNearAnomaly && BossManager.instance != null && BossManager.instance.bosses != null
            && BossManager.instance.bosses.Length > 0 && BossManager.instance.bosses[0] != null)
        {
            anomaly = BossManager.instance.bosses[0].transform;
        }
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.Damaged -= OnPlayerDamaged;
        }

        if (material != null)
        {
            DestroyImmediate(material);
            material = null;
        }
    }

    private static PlayerHealth FindPlayerHealth()
    {
        foreach (var ph in FindObjectsOfType<PlayerHealth>())
        {
            return ph;
        }
        return null;
    }

    private void OnPlayerDamaged()
    {
        damageFlash = 1f;
    }

    private void Update()
    {
        // Le joueur peut apparaitre apres ce composant : on le retrouve au besoin.
        if (playerHealth == null)
        {
            playerHealth = FindPlayerHealth();
            if (playerHealth != null)
            {
                playerHealth.Damaged += OnPlayerDamaged;
            }
        }

        if (anomaly == null && intensifyNearAnomaly && BossManager.instance != null
            && BossManager.instance.bosses != null && BossManager.instance.bosses.Length > 0
            && BossManager.instance.bosses[0] != null)
        {
            anomaly = BossManager.instance.bosses[0].transform;
        }

        // Le voile de degats monte d'un coup puis retombe doucement.
        if (damageFlash > 0f)
        {
            damageFlash = Mathf.Max(0f, damageFlash - Time.unscaledDeltaTime / damageRise);
        }

        // Voile permanent proportionnel au manque de vie, avec battement.
        float lowHealth = 0f;
        if (playerHealth != null && playerHealth.maxHealth > 0f)
        {
            float ratio = Mathf.Clamp01(playerHealth.currentHealth / playerHealth.maxHealth);
            if (ratio < 0.35f)
            {
                float manque = Mathf.InverseLerp(0.35f, 0f, ratio);
                float battement = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * lowHealthPulseSpeed * Mathf.PI);
                lowHealth = manque * lowHealthAmount * battement;
            }
        }

        currentDamage = Mathf.Max(damageFlash, lowHealth);
    }

    private void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (material == null)
        {
            Graphics.Blit(source, destination);
            return;
        }

        // L'aberration augmente a l'approche de l'anomalie : le monde se deforme.
        float ab = aberration;
        if (anomaly != null && Camera.main != null)
        {
            float d = Vector2.Distance(anomaly.position, Camera.main.transform.position);
            ab += Mathf.InverseLerp(anomalyRange, 0f, d) * 0.9f;
        }

        material.SetFloat("_VignetteIntensity", vignetteIntensity);
        material.SetFloat("_VignetteSoftness", vignetteSoftness);
        material.SetColor("_TintColor", tintColor);
        material.SetFloat("_TintAmount", tintAmount);
        material.SetFloat("_Saturation", saturation);
        material.SetFloat("_Contrast", contrast);
        material.SetFloat("_Aberration", ab);
        material.SetFloat("_ScanlineIntensity", scanlineIntensity);
        material.SetFloat("_ScanlineCount", scanlineCount);
        material.SetFloat("_DamageFlash", currentDamage);
        material.SetColor("_DamageColor", damageColor);

        Graphics.Blit(source, destination, material);
    }
}
