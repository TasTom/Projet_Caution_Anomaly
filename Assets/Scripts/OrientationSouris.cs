using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Fait regarder le joueur vers la souris.
///
/// L'art du personnage n'existe qu'en QUATRE directions : les clips s'appellent Mouv_Gauche,
/// Mouv_Droite, Mouv_Haut, Mouv_Bas, et il n'y a aucune diagonale — ni en marche, ni en
/// esquive, ni en attaque. « Regarder la souris » veut donc dire : s'aligner sur la cardinale
/// la plus proche. C'est le role de <see cref="Cardinale"/>.
///
/// Ce script est le SEUL ecrivain des parametres d'orientation de l'animator. Avant lui,
/// PlayerMovement les ecrivait depuis les touches de deplacement. Les deux sources ne peuvent
/// pas cohabiter : la derniere ecrite dans la frame gagnerait et l'orientation clignoterait.
/// Ces ecritures ont donc ete retirees de PlayerMovement.
///
/// Consequence assumee par l'auteur : marcher a l'oppose du curseur joue l'animation de marche
/// a l'envers — le personnage « moonwalk ». C'est le prix de l'orientation souris avec un art
/// a quatre directions, et c'est la convention des jeux a visee souris.
/// </summary>
public class OrientationSouris : MonoBehaviour
{
    /// <summary>Animator du joueur. Laisse vide, il est recupere sur le meme objet.</summary>
    public Animator animator;

    /// <summary>
    /// Camera qui convertit la position de la souris en position monde. Laissee vide,
    /// Camera.main est utilisee — la camera du projet est bien taguee MainCamera.
    /// </summary>
    public Camera cameraJeu;

    /// <summary>
    /// En dessous de cette distance, la souris est consideree comme posee SUR le joueur : la
    /// direction n'a plus de sens. On garde alors l'orientation precedente plutot que de la
    /// faire clignoter au moindre tremblement de souris.
    /// </summary>
    public float distanceMinimum = 0.05f;

    /// <summary>
    /// Derniere cardinale retenue. Reste a zero tant qu'aucune direction n'a ete vue : dans ce
    /// cas on n'ecrit rien, et l'animator garde ce que la scene lui a donne.
    /// </summary>
    private Vector2 derniereCardinale = Vector2.zero;

    private void Start()
    {
        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }
        if (cameraJeu == null)
        {
            cameraJeu = Camera.main;
        }
    }

    private void Update()
    {
        // Pendant un dialogue, la pause ou une fois mort, on fige l'orientation du sprite.
        if (DialogueUI.IsOpen || PauseMenu.gameIsPaused
            || (PlayerHealth.instance != null && PlayerHealth.instance.EstMort))
        {
            return;
        }

        if (cameraJeu == null)
        {
            cameraJeu = Camera.main;
        }

        Vector2 versSouris = DirectionVersSouris();
        if (versSouris != Vector2.zero)
        {
            derniereCardinale = Cardinale(versSouris);
        }

        if (animator == null || derniereCardinale == Vector2.zero)
        {
            return;
        }

        animator.SetFloat("Horizontal", derniereCardinale.x);
        animator.SetFloat("Vertical", derniereCardinale.y);
    }

    /// <summary>
    /// Direction NORMALISEE du joueur vers la souris, a l'angle exact. Renvoie zero si la
    /// souris est posee sur le joueur, ou si la camera manque.
    ///
    /// C'est cette direction exacte — et non la cardinale — que PlayerAttack utilise pour
    /// orienter la hitbox : l'auteur a choisi la visee precise. Le sprite, lui, ne peut montrer
    /// que quatre directions ; le geste et la zone touchee peuvent donc differer legerement,
    /// c'est assume.
    /// </summary>
    public Vector2 DirectionVersSouris()
    {
        if (cameraJeu == null)
        {
            return Vector2.zero;
        }

        // Lecture directe de la souris (Input System). Sans souris branchee, on renvoie zero —
        // le meme « je ne sais pas » que lorsque le curseur est pose sur le joueur : Update
        // garde alors la derniere cardinale au lieu de faire clignoter l'orientation.
        Mouse souris = Mouse.current;
        if (souris == null)
        {
            return Vector2.zero;
        }

        Vector2 positionEcran = souris.position.ReadValue();

        // Sur une camera orthographique 2D, la composante z de ScreenToWorldPoint n'influence
        // ni x ni y : on la remet a zero, comme le faisait Input.mousePosition.
        Vector3 point = cameraJeu.ScreenToWorldPoint(new Vector3(positionEcran.x, positionEcran.y, 0f));
        Vector2 direction = new Vector2(point.x - transform.position.x, point.y - transform.position.y);

        if (direction.sqrMagnitude < distanceMinimum * distanceMinimum)
        {
            return Vector2.zero;
        }

        return direction.normalized;
    }

    /// <summary>
    /// Ramene une direction quelconque sur l'une des quatre cardinales, en gardant le signe de
    /// l'axe dominant. Une direction exactement a 45 degres tombe sur l'horizontale, comme le
    /// fait la comparaison >=.
    /// </summary>
    public static Vector2 Cardinale(Vector2 direction)
    {
        if (Mathf.Abs(direction.x) >= Mathf.Abs(direction.y))
        {
            return new Vector2(direction.x >= 0f ? 1f : -1f, 0f);
        }

        return new Vector2(0f, direction.y >= 0f ? 1f : -1f);
    }
}
