using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class PlayerAttack : MonoBehaviour
{
    public float initialTimeAttack = 0.5f;
    public float timeAttack;
    public float attackDamage = 20; // Degats de l'attaque
    /// <summary>Zone de coup orientee vers la souris. Laissee vide, cherche l'enfant "attackArea" puis l'enfant 0.</summary>
    public GameObject attackArea;
    public Animator animator;

    /// <summary>
    /// Source de la direction de visee. Laissee vide, elle est recuperee sur le meme objet.
    /// </summary>
    public OrientationSouris orientationSouris;

    // Start is called before the first frame update
    void Start()
    {
        if (attackArea == null)
        {
            Transform trouve = transform.Find("attackArea");
            if (trouve != null) attackArea = trouve.gameObject;
            else if (transform.childCount > 0) attackArea = transform.GetChild(0).gameObject;
        }

        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }

        if (orientationSouris == null)
        {
            orientationSouris = GetComponent<OrientationSouris>();
        }
    }

    // Update is called once per frame
    void Update()
    {
        // Le joueur n'attaque que s'il a la main sur ses actions. Deux etats la lui retirent :
        // un dialogue ouvert, et la mort.
        //
        // Corrige : le second manquait. PlayerAttack ne lisait que DialogueUI.IsOpen et
        // ignorait que le joueur etait mort — or l'ecran de fin ne desactive pas ce script, et
        // le bouton Unity se declenche au RELACHEMENT du clic alors que
        // Input.GetMouseButtonDown le fait a l'APPUI. Le clic sur « Reprendre » partait donc
        // en attaque AVANT que Respawn() ne soit appele : la hitbox s'ouvrait, IsAttack
        // passait a true, timeAttack s'armait pour 0,5 s — et le joueur ressuscitait en plein
        // coup, avec une zone active capable de toucher un mob sur le chemin du retour. Meme
        // chose pour « Relancer » et « Menu principal ».
        //
        // On lit l'etat du joueur (PlayerHealth.EstMort) plutot que l'ecran de fin : c'est le
        // drapeau qui fait deja autorite pour TakeDamage et Die, et un gameOverUI mal cable
        // ne peut pas le rendre muet. Le test est ecrit pour ne JAMAIS bloquer si le
        // singleton manque — un joueur qui ne peut plus attaquer du tout serait bien pire
        // que le defaut corrige.
        bool peutAgir = !DialogueUI.IsOpen && !PauseMenu.gameIsPaused
            && (PlayerHealth.instance == null || !PlayerHealth.instance.EstMort);

        if (!peutAgir)
        {
            // On referme l'attaque en cours plutot que de la laisser armee : un coup ouvert
            // juste avant la mort ne doit pas survivre a l'ecran de fin.
            if (attackArea != null)
            {
                attackArea.SetActive(false);
            }
            if (animator != null)
            {
                animator.SetBool("IsAttack", false);
            }
            return;
        }

        // Lecture directe de la souris (Input System). Souris absente = pas de clic du tout ;
        // on ne sort pas en tete pour autant, le `else` doit continuer a faire courir timeAttack.
        Mouse souris = Mouse.current;
        bool clicGauche = souris != null && souris.leftButton.wasPressedThisFrame;

        // Un clic qui tombe au-dessus de l'interface n'attaque plus — decision de l'auteur.
        // Le bouton « Reprendre » de l'ecran de fin etait deja ecarte par la garde du dessus,
        // mais le panneau de pause, lui, est plein ecran : sans ce filtre, cliquer sur
        // « Reprendre » du menu de pause declenchait une attaque en revenant au jeu.
        //
        // IsPointerOverGameObject ne voit que les canvas sondees par l'EventSystem, donc
        // celles qui portent un GraphicRaycaster. Verifie en scene : les 24 canvas « MobBar »
        // (barres de vie des mobs, en WorldSpace) n'en ont aucun — leurs raycastTarget sont
        // inertes et ne peuvent pas avaler un clic destine a un mob. Le seul canvas sonde est
        // le HUD, et sa plus grande cible fait 470x30 : aucune ne couvre l'ecran.
        EventSystem interfaceJeu = EventSystem.current;
        bool surInterface = interfaceJeu != null && interfaceJeu.IsPointerOverGameObject();

        if (clicGauche && !surInterface && timeAttack <=0)
            {
            Attack();
            animator.SetBool("IsAttack", true);
            }
        else
        {
            timeAttack -= Time.deltaTime;
        }
        if (timeAttack < 0)
        {
            animator.SetBool("IsAttack", false);
            attackArea.SetActive(false);
        }

    }


    /// <summary>
    /// Oriente la hitbox dans la direction visee, puis ouvre le coup.
    ///
    /// Remplace quatre `if` independants qui appelaient transform.Rotate — une rotation
    /// RELATIVE. Comme ils ne s'excluaient pas, les rotations s'additionnaient en diagonale :
    ///
    ///   haut-droite   90 + 0   =  90  (attendu  45)
    ///   haut-gauche   90 + 180 = 270  (attendu 135)
    ///   bas-droite   270 + 0   = 270  (attendu 315)
    ///   bas-gauche   180 + 270 = 450 = 90  (attendu 225)
    ///
    /// Les quatre diagonales tombaient donc pile sur une cardinale : la hitbox partait a 90
    /// degres de la visee. Seules les quatre directions cardinales etaient justes.
    ///
    /// Atan2 donne directement l'angle absolu, et conserve la convention deja utilisee par la
    /// hitbox (droite = 0, haut = 90). Sur une direction nulle il renvoie 0, soit la droite :
    /// exactement ce que faisait l'ancien code dans ce cas.
    /// </summary>
    public void Attack()
    {
        // Direction EXACTE vers la souris. L'auteur a choisi la visee precise plutot que
        // l'alignement sur les quatre cardinales de l'animation : la hitbox peut donc pointer
        // en diagonale pendant que le sprite frappe vers une cardinale. C'est assume.
        Vector2 dir = Vector2.zero;
        if (orientationSouris != null)
        {
            dir = orientationSouris.DirectionVersSouris();
        }

        // Repli : souris posee sur le joueur, ou composant absent. On garde alors la derniere
        // direction regardee, celle que l'animator retient — c'est exactement ce que faisait
        // le code d'origine, qui lisait ces deux parametres pour toute direction.
        if (dir == Vector2.zero)
        {
            dir.x = animator.GetFloat("Horizontal");
            dir.y = animator.GetFloat("Vertical");
        }

        if (attackArea == null)
        {
            return;
        }

        attackArea.SetActive(true);
        SfxProceduraux.JouerCoupEpee();

        // Ouvre le coup : sans cet appel, AttackArea garderait en memoire les mobs touches au
        // coup precedent et ne leur infligerait plus jamais aucun degat.
        AttackArea zone = attackArea.GetComponent<AttackArea>();
        if (zone != null)
        {
            zone.NouveauCoup();
        }

        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        attackArea.transform.rotation = Quaternion.Euler(0f, 0f, angle);

        timeAttack = initialTimeAttack;
    }
}
