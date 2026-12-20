using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.U2D;

/// <summary>
/// Rendu « pixel art » A L'ESSAI, choisi par l'auteur le 2026-12-19 parmi quatre simulations :
/// le monde est reduit a 16 pixels par case, ramene a une palette fixe, et les personnages
/// sont cernes d'un trait sombre. F2 compare avec le rendu d'origine.
///
/// Pourquoi un effet d'image et pas un simple reglage de la PixelPerfectCamera : regler la camera
/// sur 16 pixels par case changeait a peine l'image. Les sprites portent 13 a 250 pixels source
/// par case ; ce sont les aplats et les traits qui font lire « pixel art », pas la taille seule.
///
/// Ordre des composants, a respecter : PixelPerfectCamera, PUIS celui-ci, PUIS PostFX. Il passe
/// apres la premiere pour corriger sa grille, et avant le second pour que la vignette et le flash
/// de degats ne soient pas reduits a la palette. L'interface (Overlay) n'est pas touchee.
/// </summary>
[RequireComponent(typeof(Camera))]
public class RenduPixelArt : MonoBehaviour
{
    public bool actif = true;
    public Shader shaderCompose;
    public Shader shaderMasque;
    [Tooltip("Table 1024 x 32 generee par le menu Caution Anomaly/80. Vide : gros pixels, couleurs intactes.")]
    public Texture2D palette;
    [Range(0f, 1f), Tooltip("Force de l'etalonnage : teintes ci-dessous, contraste et couleur.")]
    public float chaleur = 0f;
    [Tooltip("Multiplicateur des tons clairs. Par defaut : lumiere doree de fin d'apres-midi.")]
    public Vector3 teinteClairs = new Vector3(1.07f, 1.01f, 0.90f);
    [Tooltip("Multiplicateur des tons sombres. Par defaut : ombres prune.")]
    public Vector3 teinteOmbres = new Vector3(0.95f, 0.91f, 1.05f);
    [Range(0f, 1f), Tooltip("Assombrit doucement les coins de l'ecran.")]
    public float vignette = 0f;
    public Color contour = new Color32(30, 18, 34, 255);
    public int pixelsParCase = 16;
    public Key toucheComparaison = Key.F2;

    private const int CoucheJoueur = 10, CoucheMob = 12;

    private Camera cam, camMasque;
    private Material materiau;
    private Matrix4x4 vue, projection;
    private MaterialPropertyBlock bloc;
    private readonly List<SpriteRenderer> personnages = new List<SpriteRenderer>();
    private static readonly int Marque = Shader.PropertyToID("_Marque");

    private void OnEnable()
    {
        cam = GetComponent<Camera>();
        if (shaderCompose == null || shaderMasque == null)
        {
            Debug.LogWarning("RenduPixelArt : shader manquant, rendu d'origine conserve.", this);
            enabled = false;
            return;
        }

        materiau = new Material(shaderCompose) { hideFlags = HideFlags.HideAndDontSave };
        var porteur = new GameObject("CameraMasquePixel") { hideFlags = HideFlags.HideAndDontSave };
        camMasque = porteur.AddComponent<Camera>();
        camMasque.enabled = false;
        bloc = new MaterialPropertyBlock();
    }

    private void Start()
    {
        foreach (var sr in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include))
        {
            int couche = sr.gameObject.layer;
            // Les habitants du Village n'ont pas tous de dialogue : leur sprite les designe.
            string dessin = sr.sprite != null ? sr.sprite.name : "";
            bool personnage = couche == CoucheJoueur || couche == CoucheMob
                || sr.GetComponent<NpcDialogue>() != null || dessin.StartsWith("pnj_");
            if (personnage && !sr.name.StartsWith("Shadow") && !dessin.EndsWith("_shadow")) personnages.Add(sr);
        }
    }

    private void OnDisable()
    {
        if (materiau != null) Destroy(materiau);
        if (camMasque != null) Destroy(camMasque.gameObject);
    }

    private void Update()
    {
        if (!TouchesClavier.Enfoncee(toucheComparaison)) return;
        actif = !actif;
        MessageDisplay.Show(actif ? "RENDU PIXEL ART" : "RENDU D'ORIGINE", 1.2f);
    }

    /// <summary>
    /// La PixelPerfectCamera cale la vue sur 1/32 de case. A 16 pixels par case, ce demi-pas
    /// ferait grouiller les bords pendant que la camera suit le joueur : on recale sur 1/16.
    /// </summary>
    private void OnPreCull()
    {
        if (!actif) return;
        float pas = 1f / pixelsParCase;
        Vector3 p = transform.position;
        var ecart = new Vector3(Mathf.Round(p.x / pas) * pas - p.x, Mathf.Round(p.y / pas) * pas - p.y, 0f);
        cam.worldToCameraMatrix = Matrix4x4.TRS(-ecart, Quaternion.identity, new Vector3(1f, 1f, -1f))
                                  * transform.worldToLocalMatrix;
    }

    private void OnPreRender()
    {
        if (!actif) return;
        PixelPerfectRendering.pixelSnapSpacing = 1f / pixelsParCase;
        vue = cam.worldToCameraMatrix;
        projection = cam.projectionMatrix;

        foreach (var sr in personnages)
        {
            if (sr == null) continue;
            sr.GetPropertyBlock(bloc);
            bloc.SetFloat(Marque, 1f);
            sr.SetPropertyBlock(bloc);
        }
    }

    private void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (!actif || materiau == null)
        {
            Graphics.Blit(source, destination);
            return;
        }

        // Un facteur ENTIER entre l'ecran et l'image reduite : avec un facteur a virgule, certains
        // pixels du jeu couvrent quatre pixels d'ecran et leurs voisins cinq, et l'image bave.
        int facteur = Mathf.Max(1, Mathf.RoundToInt(source.height / (2f * cam.orthographicSize * pixelsParCase)));
        int hauteur = Mathf.Max(1, source.height / facteur);
        int largeur = Mathf.Max(1, source.width / facteur);
        var petit = RenderTexture.GetTemporary(largeur, hauteur, 0, source.format);
        var sortie = RenderTexture.GetTemporary(largeur, hauteur, 0, source.format);
        var masque = RenderTexture.GetTemporary(largeur, hauteur, 16, RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.Linear);

        // Reduction : en bilineaire, a moitie taille, chaque pixel est la moyenne de quatre. Au-dela
        // d'un facteur deux, un seul passage sauterait des pixels et les bords grouilleraient :
        // on divise par deux autant de fois qu'il le faut.
        var filtre = source.filterMode;
        source.filterMode = FilterMode.Bilinear;
        RenderTexture etape = source;
        while (etape.width / 2 >= largeur && etape.height / 2 >= hauteur)
        {
            var moitie = RenderTexture.GetTemporary(etape.width / 2, etape.height / 2, 0, source.format);
            moitie.filterMode = FilterMode.Bilinear;
            Graphics.Blit(etape, moitie);
            if (etape != source) RenderTexture.ReleaseTemporary(etape);
            etape = moitie;
        }
        Graphics.Blit(etape, petit);
        if (etape != source) RenderTexture.ReleaseTemporary(etape);
        source.filterMode = filtre;

        RendreLeMasque(masque);

        petit.filterMode = FilterMode.Point;
        masque.filterMode = FilterMode.Point;
        materiau.SetTexture("_Masque", masque);
        materiau.SetTexture("_Palette", palette);
        materiau.SetFloat("_AvecPalette", palette != null ? 1f : 0f);
        materiau.SetFloat("_Chaleur", chaleur);
        materiau.SetVector("_TeinteClairs", teinteClairs);
        materiau.SetVector("_TeinteOmbres", teinteOmbres);
        materiau.SetFloat("_Vignette", vignette);
        // _Contour n'est pas declare dans les Properties du shader : Unity ne le convertit pas
        // tout seul, et sans cette ligne le trait sombre sort lavande.
        materiau.SetColor("_Contour", QualitySettings.activeColorSpace == ColorSpace.Linear ? contour.linear : contour);
        Graphics.Blit(petit, sortie, materiau);

        // Agrandissement sans lissage : ce sont les gros pixels.
        sortie.filterMode = FilterMode.Point;
        Graphics.Blit(sortie, destination);

        RenderTexture.ReleaseTemporary(petit);
        RenderTexture.ReleaseTemporary(sortie);
        RenderTexture.ReleaseTemporary(masque);
    }

    private void RendreLeMasque(RenderTexture masque)
    {
        camMasque.CopyFrom(cam);
        camMasque.enabled = false;
        camMasque.targetTexture = masque;
        camMasque.rect = new Rect(0f, 0f, 1f, 1f);
        camMasque.clearFlags = CameraClearFlags.SolidColor;
        camMasque.backgroundColor = Color.black;
        // Rien n'est ecarte, pas meme la couche « interface » : les habitants et une partie du
        // decor du Tuto y sont, herites de la racine du monde nommee « Canvas ».
        camMasque.allowHDR = false;
        camMasque.allowMSAA = false;
        camMasque.transparencySortMode = cam.transparencySortMode;
        camMasque.transparencySortAxis = cam.transparencySortAxis;
        camMasque.worldToCameraMatrix = vue;
        camMasque.projectionMatrix = projection;

        PixelPerfectRendering.pixelSnapSpacing = 1f / pixelsParCase;
        camMasque.RenderWithShader(shaderMasque, "");
        PixelPerfectRendering.pixelSnapSpacing = 0f;
        camMasque.targetTexture = null;
    }
}
