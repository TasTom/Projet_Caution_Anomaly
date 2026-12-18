using UnityEngine;

/// <summary>
/// Suivi de camera : centrage sur le joueur, lissage independant du framerate, et
/// maintien de la vue A L'INTERIEUR de la carte.
///
/// POURQUOI CE FICHIER EXISTE — trois defauts mesures dans le `CameraFollow` du pack
/// Cainos (`Assets/Assets Market/Pixel Art Top Down - Basic/Script/CameraFollow.cs`).
///
/// 1. LA CAMERA MONTRE LE VIDE. Le CameraFollow vise le joueur, point. Aucun clamp,
///    aucune notion de bornes. Or la zone marchable de la carte atteint les bords :
///    parcours mesure depuis le camp (`SonderCamera.ZoneAccessible`), de la cellule 1 a
///    la cellule 148 en x comme en y. Avec une demi-vue de 8,44 u en vertical et de 15 u
///    en horizontal, la camera montre donc jusqu'a 14 unites de vide sur les cotes et
///    7,4 unites en bas. Ce n'est pas une imperfection : c'est un morceau d'ecran noir en
///    permanence des qu'on s'approche d'un bord.
///
/// 2. LE LISSAGE DEPEND DU FRAMERATE. Le CameraFollow ecrit :
///
///        transform.position = Vector3.Lerp(transform.position, cible, lerpSpeed * dt);
///
///    Ce n'est pas un lissage, c'est un facteur applique a chaque frame. Le resultat
///    depend donc entierement du nombre de frames par seconde : a 30 fps la camera suit
///    deux fois plus lentement qu'a 60, et sur WebGL le framerate varie d'une machine a
///    l'autre et d'un moment a l'autre. Deux joueurs n'ont pas le meme jeu sous les yeux,
///    et personne ne peut regler le ressenti puisque sa duree n'est pas fixe.
///    `SmoothDamp` prend un TEMPS de rattrapage en secondes : le comportement est le meme
///    partout.
///
/// 3. L'OFFSET EST CAPTURE AU DEMARRAGE. Le CameraFollow calcule
///    `offset = transform.position - target.position` dans son `Start()`, puis conserve
///    cet offset pour toujours. Si la camera n'est pas parfaitement centree sur le joueur
///    a cet instant precis — ce qui depend de l'ordre d'initialisation des scripts, donc
///    du hasard — le decalage est fige pour toute la partie. Ici il n'y a pas d'offset
///    capture : il y a un decalage explicite, visible dans l'inspecteur.
///
/// CE QUI N'EST PAS FAIT ICI : le pixel perfect. Il est deja tenu par le
/// `PixelPerfectCamera` pose sur la meme camera, qui rogne la position a la grille de
/// pixels quand on active `m_PixelSnapping`. Reduire la position ici aussi serait un
/// second arrondi sur le premier : deux arrondis ne font pas un pixel parfait, ils font
/// un arrondi qu'on ne peut plus suivre. Le script ne touche donc qu'a la POSITION
/// VISE, et laisse le composant specialise faire son travail.
/// </summary>
public class SuiviCamera : MonoBehaviour
{
    /// <summary>
    /// Objet suivi. Laisse vide, il est retrouve par le tag "Player" — c'est ce que fait
    /// deja le reste du projet pour designer le joueur, et un tag survit a un renommage
    /// d'objet, contrairement a un `GameObject.Find("Player")`.
    /// </summary>
    public Transform cible;

    /// <summary>
    /// Temps de rattrapage, en SECONDES. C'est la duree que met la camera a combler
    /// l'essentiel de son retard, pas un facteur par frame : a 0,18 s, le comportement
    /// est identique a 30 comme a 144 images par seconde.
    ///
    /// Trop court, la camera est collee au joueur et le moindre changement de direction
    /// secoue l'image ; trop long, elle traine et le joueur sort du champ. 0,18 s est le
    /// reglage de depart, a ajuster au ressenti — c'est un champ, pas une constante.
    /// </summary>
    public float tempsRattrapage = 0.18f;

    /// <summary>Decalage applique en plus de la position du joueur. (0,0) = centre.</summary>
    public Vector2 decalage = Vector2.zero;

    /// <summary>
    /// Maintient la vue dans la carte. A laisser a vrai : sans elle, la camera montre le
    /// vide des qu'on approche d'un bord (voir defaut n°1 plus haut).
    /// </summary>
    public bool garderDansLaCarte = true;

    /// <summary>
    /// Coins de la carte, en unites monde. Ce sont les bornes du SOL.
    ///
    /// Elles sont ecrites ici et non lues depuis `GenerateurForet`, pour une raison de
    /// fond : `GenerateurForet` est un script EDITEUR (il vit dans `Assets/Editor/`, donc
    /// dans `Assembly-CSharp-Editor`). Le code de jeu ne peut pas le voir, et c'est
    /// heureux — un niveau ne se genere pas au lancement du jeu. Si la taille de la carte
    /// change un jour, c'est ici qu'il faut la reporter, et le commentaire est la pour que
    /// ce soit trouve.
    ///
    /// Carte actuelle : `GenerateurForet.TAILLE` = 150, cellules 0 a 149, donc le sol
    /// couvre 0 a 150 unites.
    /// </summary>
    public Vector2 coinMin = new Vector2(0f, 0f);
    public Vector2 coinMax = new Vector2(150f, 150f);

    Vector3 vitesse;
    Camera cameraDuJeu;
    float shakeTemps;
    float shakeIntensite;
    Vector3 basePosLisse;

    public static SuiviCamera instance;

    void Awake()
    {
        instance = this;
        cameraDuJeu = GetComponent<Camera>();

        if (cible == null)
        {
            var trouve = GameObject.FindGameObjectWithTag("Player");
            if (trouve != null) cible = trouve.transform;
        }
        basePosLisse = transform.position;
    }

    void Start()
    {
        SnapSurCible();
    }

    /// <summary>Positionne immediatement la camera sur le joueur (evite un glissement au chargement de scene).</summary>
    public void SnapSurCible()
    {
        if (cible == null)
        {
            var trouve = GameObject.FindGameObjectWithTag("Player");
            if (trouve != null) cible = trouve.transform;
        }
        if (cible == null || cameraDuJeu == null) return;
        Vector2 vise = (Vector2)cible.position + decalage;
        if (garderDansLaCarte) vise = RamenerDansLaCarte(vise);
        basePosLisse = new Vector3(vise.x, vise.y, transform.position.z);
        transform.position = basePosLisse;
        vitesse = Vector3.zero;
    }

    /// <summary>Micro-secousse de camera pour le juice d'impact en combat.</summary>
    public void Secouer(float intensite, float duree)
    {
        shakeIntensite = Mathf.Max(shakeIntensite, intensite);
        shakeTemps = Mathf.Max(shakeTemps, duree);
    }

    void LateUpdate()
    {
        if (cible == null)
        {
            var trouve = GameObject.FindGameObjectWithTag("Player");
            if (trouve != null) cible = trouve.transform;
        }
        if (cible == null || cameraDuJeu == null) return;

        Vector2 vise = (Vector2)cible.position + decalage;
        if (garderDansLaCarte) vise = RamenerDansLaCarte(vise);

        Vector3 arrivee = new Vector3(vise.x, vise.y, transform.position.z);
        basePosLisse = Vector3.SmoothDamp(basePosLisse, arrivee, ref vitesse,
                                          Mathf.Max(0.0001f, tempsRattrapage));

        Vector3 decShake = Vector3.zero;
        if (shakeTemps > 0f && !PauseMenu.gameIsPaused)
        {
            shakeTemps -= Time.unscaledDeltaTime;
            float amp = shakeIntensite * Mathf.Clamp01(shakeTemps / 0.14f);
            decShake = new Vector3(Random.Range(-amp, amp), Random.Range(-amp, amp), 0f);
            if (shakeTemps <= 0f) shakeIntensite = 0f;
        }

        transform.position = basePosLisse + decShake;
    }

    /// <summary>
    /// Ramene un point vise a l'interieur des limites, en tenant compte de la place que la
    /// CAMERA occupe autour de ce point.
    ///
    /// La taille de la vue est lue sur la camera et non ecrite en dur : c'est le
    /// `PixelPerfectCamera` qui la decide, et il la recalcule selon la resolution de
    /// reference. La relire ici garantit que le clamp reste juste si ce reglage change —
    /// une constante recopiee finirait par mentir, et un clamp qui ment laisse passer du
    /// vide sur un bord au lieu d'echouer franchement.
    ///
    /// Le cas ou la carte est PLUS PETITE que la vue est traite a part : clamper y
    /// inverserait les bornes (min > max) et ferait sauter la camera d'un bord a l'autre.
    /// On centre alors sur l'axe concerne.
    /// </summary>
    Vector2 RamenerDansLaCarte(Vector2 p)
    {
        float demiHauteur = cameraDuJeu.orthographicSize;
        float demiLargeur = demiHauteur * cameraDuJeu.aspect;

        p.x = RamenerUnAxe(p.x, coinMin.x, coinMax.x, demiLargeur);
        p.y = RamenerUnAxe(p.y, coinMin.y, coinMax.y, demiHauteur);

        return p;
    }

    static float RamenerUnAxe(float valeur, float min, float max, float demiVue)
    {
        float milieu = (min + max) * 0.5f;

        // Carte plus etroite que la vue : on centre, il n'y a rien a clamer.
        if (max - min <= demiVue * 2f) return milieu;

        return Mathf.Clamp(valeur, min + demiVue, max - demiVue);
    }
}
