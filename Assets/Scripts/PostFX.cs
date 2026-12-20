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

    // --- Cohérence chromatique du monde ---
    //
    // Le decor du pack est jaune-vert (teinte 60 deg) alors que le lore, l'interface et le
    // post-traitement sont violets (245-293 deg). Ces deux palettes sont opposees : elles se
    // battent au lieu de se repondre.
    //
    // La correction se fait ICI, par une rotation de TEINTE dans le shader, et non par une
    // teinte multiplicative sur chaque objet. La raison est mesuree : le multiplicateur a
    // fait passer l'herbe de 60 deg a 4 deg — donc au ROUGE, dans le mauvais sens, avec une
    // saturation a 100 %. Un multiplicateur ne fait qu'amplifier ou attenuer chaque canal ;
    // il ne peut pas tourner une teinte, et le meme multiplicateur ne peut pas amener un
    // jaune-vert, un vert et un gris au meme violet. La rotation se fait par PIXEL, et chaque
    // teinte de depart trouve son chemin.
    //
    // Valeur par defaut : 0. Le monde garde donc ses couleurs d'origine tant que la valeur
    // n'est pas reglee — un defaut de zero ne peut pas casser une session de jeu.
    [Tooltip("Rotation de teinte en DEGREES. 0 = aucune. Le decor du pack est jaune-vert "
             + "(60 deg) ; l'interface et le lore sont violets (~270 deg).")]
    [Range(-180f, 180f)] public float hueShift = 0f;

    [Tooltip("Force de la rotation. 0 = aucun changement, 1 = complet.")]
    [Range(0f, 1f)] public float hueShiftStrength = 0.5f;

    [Tooltip("Ramene la saturation vers cette valeur. 0 = inchangée, 1 = couleurs ternes.")]
    [Range(0f, 1f)] public float hueTargetSaturation = 0f;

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

    [Tooltip("Reference directe au shader CautionAnomaly/PostFX pour eviter le stripping en build WebGL.")]
    public Shader postFxShader;

    [Tooltip("Transform explicite de l'anomalie (sinon repli sur BossManager).")]
    public Transform cibleAnomalie;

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
        shader = postFxShader != null ? postFxShader : Shader.Find("CautionAnomaly/PostFX");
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

        if (cibleAnomalie != null)
        {
            anomaly = cibleAnomalie;
        }
        else if (intensifyNearAnomaly && BossManager.instance != null && BossManager.instance.bosses != null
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
        return FindAnyObjectByType<PlayerHealth>();
    }

    private void OnPlayerDamaged()
    {
        damageFlash = 1f;
    }

    private void Update()
    {
        // HORS DU MODE PLAY, L'EFFET DE DEGATS N'A AUCUN SENS — ET IL EST NUISIBLE.
        //
        // Le composant porte [ExecuteAlways] : Update tourne donc aussi dans l'editeur. Or
        // PlayerHealth n'y est jamais initialise, donc currentHealth vaut 0, donc le rapport
        // de vie vaut 0, donc le voile « vie basse » se declenche a PLEINE PUISSANCE. Toute
        // la scene apparait teintee de rouge dans l'editeur, en permanence, meme camera au
        // repos.
        //
        // Ce n'etait pas une impression. Mesure sur deux captures du meme cadre, le voile
        // fait passer l'herbe de (82, 85, 16) a (127, 66, 22) et l'arbre de (99, 101, 24) a
        // (112, 91, 0) : rouge en hausse, vert et bleu ecrases — la signature exacte de
        // _DamageColor (0,75 ; 0,05 ; 0,12).
        //
        // La consequence a retenir : le rendu n'etait pas faux, il etait faux DANS L'EDITEUR
        // et seulement la. La vignette, l'etalonnage, l'aberration et le shader ont tous ete
        // innocent es tour a tour avant qu'une comparaison chiffree ne designe le voile.
        if (!Application.isPlaying)
        {
            damageFlash = 0f;
            currentDamage = 0f;
            return;
        }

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

        // Corrige : utilisait damageRise (0,08 s) au lieu de damageFade (1,6/s) -> le flash disparaissait en 80 ms.
        if (damageFlash > 0f)
        {
            damageFlash = Mathf.Max(0f, damageFlash - Time.unscaledDeltaTime * Mathf.Max(0.1f, damageFade));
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

        // A l'approche de l'anomalie, la vignette et la teinte se resserrent legerement sans
        // ajouter d'aberration chromatique (qui cassait la grille pixel art a 16 px/case).
        float vig = vignetteIntensity;
        float teinte = tintAmount;
        if (intensifyNearAnomaly && anomaly != null && Camera.main != null)
        {
            float d = Vector2.Distance(anomaly.position, Camera.main.transform.position);
            float prox = Mathf.InverseLerp(anomalyRange, 0f, d);
            vig += prox * 0.14f;
            teinte = Mathf.Clamp01(teinte + prox * 0.08f);
        }

        material.SetFloat("_VignetteIntensity", vig);
        material.SetFloat("_VignetteSoftness", vignetteSoftness);
        material.SetColor("_TintColor", tintColor);
        material.SetFloat("_TintAmount", teinte);
        material.SetFloat("_Saturation", saturation);
        material.SetFloat("_HueShift", hueShift);
        material.SetFloat("_HueSaturation", hueShiftStrength);
        material.SetFloat("_Desaturate", hueTargetSaturation);
        material.SetFloat("_Contrast", contrast);
        material.SetFloat("_Aberration", aberration);
        material.SetFloat("_ScanlineIntensity", scanlineIntensity);
        material.SetFloat("_ScanlineCount", scanlineCount);
        material.SetFloat("_DamageFlash", currentDamage);
        material.SetColor("_DamageColor", damageColor);

        Graphics.Blit(source, destination, material);
    }
}
