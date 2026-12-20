using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ambiance inspiree de Moonlighter, demandee par l'auteur le 2026-12-19 (« le jeu le plus beau
/// possible ») : ombres plates et nettes, arbres et plantes qui bougent avec le vent, feuilles
/// qui tombent (orange au Village et au Tuto, violettes dans la Foret Pourpre).
///
/// Tout est pose A L'EXECUTION, a partir du nom des sprites : les scenes sont reconstruites par
/// des generateurs, qui ecraseraient des materiaux poses a la main sur des milliers d'objets.
/// Retirer ce composant rend la scene d'origine.
/// </summary>
public class AmbianceMoonlighter : MonoBehaviour
{
    public Shader shaderOmbre;
    public Shader shaderVent;
    public Color couleurOmbre = new Color(0.17f, 0.11f, 0.27f, 0.30f);
    [Tooltip("Debattement du haut des arbres, en cases. 1/16 = un pixel a l'ecran.")]
    public float forceVentArbres = 0.07f;
    public float forceVentPlantes = 0.05f;
    public bool feuilles = true;
    public Color feuilleSombre = new Color32(232, 128, 44, 255);
    public Color feuilleClaire = new Color32(240, 190, 62, 255);
    public float feuillesParSeconde = 2.5f;

    private readonly List<Object> aDetruire = new List<Object>();

    private void Start()
    {
        Material ombre = Creer(shaderOmbre);
        Material ventArbres = Creer(shaderVent);
        Material ventPlantes = Creer(shaderVent);
        if (ombre != null) ombre.SetColor("_Couleur", couleurOmbre);
        if (ventArbres != null) ventArbres.SetFloat("_Amplitude", forceVentArbres);
        if (ventPlantes != null)
        {
            ventPlantes.SetFloat("_Amplitude", forceVentPlantes);
            ventPlantes.SetFloat("_Vitesse", 1.9f);
        }

        foreach (var sr in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include))
        {
            if (sr.sprite == null) continue;
            string nom = sr.sprite.name;

            if (nom.EndsWith("_shadow") || nom.StartsWith("Ombre_Contact") || nom.StartsWith("TX Shadow"))
            {
                if (ombre != null) sr.sharedMaterial = ombre;
            }
            else if (nom.StartsWith("arbre_"))
            {
                if (ventArbres != null) sr.sharedMaterial = ventArbres;
            }
            else if (nom.StartsWith("fougere") || nom.StartsWith("ble_dore") || nom.StartsWith("massif_fleurs")
                     || nom.StartsWith("buisson") || nom.StartsWith("corde_linge") || nom.StartsWith("touffe_"))
            {
                if (ventPlantes != null) sr.sharedMaterial = ventPlantes;
            }
        }

        if (feuilles) SemerLesFeuilles();
    }

    private Material Creer(Shader shader)
    {
        if (shader == null) return null;
        var materiau = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        aDetruire.Add(materiau);
        return materiau;
    }

    /// <summary>
    /// Des feuilles de 4 pixels lachees au-dessus de l'ecran, qui derivent avec le vent. L'emetteur
    /// suit la camera mais les particules vivent dans le monde : elles ne « collent » pas a l'ecran.
    /// </summary>
    private void SemerLesFeuilles()
    {
        var cam = GetComponent<Camera>();
        float demiHauteur = cam != null ? cam.orthographicSize : 8f;

        var porteur = new GameObject("FeuillesQuiTombent");
        porteur.transform.SetParent(transform, false);
        porteur.transform.localPosition = new Vector3(4f, demiHauteur + 1f, -transform.position.z);

        var systeme = porteur.AddComponent<ParticleSystem>();
        systeme.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var principal = systeme.main;
        principal.loop = true;
        principal.prewarm = true;
        principal.duration = 12f;
        principal.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f);
        principal.startSpeed = 0f;
        principal.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.32f);
        principal.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        principal.startColor = new ParticleSystem.MinMaxGradient(feuilleSombre, feuilleClaire);
        principal.simulationSpace = ParticleSystemSimulationSpace.World;
        principal.maxParticles = 80;

        var emission = systeme.emission;
        emission.rateOverTime = feuillesParSeconde;

        var forme = systeme.shape;
        forme.shapeType = ParticleSystemShapeType.Box;
        forme.scale = new Vector3(40f, 2f, 0f);

        var vitesse = systeme.velocityOverLifetime;
        vitesse.enabled = true;
        vitesse.space = ParticleSystemSimulationSpace.World;
        vitesse.x = new ParticleSystem.MinMaxCurve(-1.3f, -0.4f);
        vitesse.y = new ParticleSystem.MinMaxCurve(-1.7f, -0.9f);
        vitesse.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        var tournoiement = systeme.rotationOverLifetime;
        tournoiement.enabled = true;
        tournoiement.z = new ParticleSystem.MinMaxCurve(-2f, 2f);

        var bruit = systeme.noise;
        bruit.enabled = true;
        bruit.strength = 0.5f;
        bruit.frequency = 0.45f;

        var rendu = porteur.GetComponent<ParticleSystemRenderer>();
        var materiau = Creer(Shader.Find("Sprites/Default"));
        if (materiau != null)
        {
            materiau.mainTexture = DessinerUneFeuille();
            rendu.sharedMaterial = materiau;
        }
        var couches = SortingLayer.layers;
        rendu.sortingLayerID = couches[couches.Length - 1].id;
        rendu.sortingOrder = 30000;
        var blocFeuilles = new MaterialPropertyBlock();
        blocFeuilles.SetFloat("_HorsMasque", 1f);
        rendu.SetPropertyBlock(blocFeuilles);

        systeme.Play();
    }

    private Texture2D DessinerUneFeuille()
    {
        // Lignes de bas en haut : une petite feuille en amande, avec sa nervure plus sombre.
        string[] dessin = { "##..", "#+#.", ".#+#", "..##" };
        var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
            {
                char c = dessin[y][x];
                texture.SetPixel(x, y, c == '#' ? Color.white : c == '+' ? new Color(0.72f, 0.72f, 0.72f) : Color.clear);
            }
        texture.Apply();
        aDetruire.Add(texture);
        return texture;
    }

    private void OnDestroy()
    {
        foreach (var objet in aDetruire)
            if (objet != null) Destroy(objet);
    }
}
