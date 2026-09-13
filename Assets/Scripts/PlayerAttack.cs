using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerAttack : MonoBehaviour
{
    public float initialTimeAttack = 0.5f;
    public float timeAttack;
    public float attackDamage = 20; // Degats de l'attaque
    private GameObject attackArea = default;
    public Animator animator;

    // Start is called before the first frame update
    void Start()
    {
        // Index d'enfant 0 code en dur : reordonner les enfants du Player casse l'attaque.
        attackArea = transform.GetChild(0).gameObject;
    }

    // Update is called once per frame
    void Update()
    {
        // Pendant un dialogue, le joueur ne peut pas attaquer.
        if (DialogueUI.IsOpen)
        {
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

        if (Input.GetMouseButtonDown(0) && timeAttack <=0)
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
        Vector2 dir = Vector2.zero;
        dir.x = animator.GetFloat("Horizontal");
        dir.y = animator.GetFloat("Vertical");

        attackArea.SetActive(true);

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
