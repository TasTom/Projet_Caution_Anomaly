using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MobBasic : MonoBehaviour
{
    public int speed;
    public float initialSpeed;
    public GameObject Target;
    public Animator animator;
    Vector2 dir = Vector2.zero;
    public Rigidbody2D rb;
    public bool track;

    //Parameter pour Bounce

    public float bounceSpeed;
    public float bounceCooldownTimer;
    public float bounceCooldown = 10f; // Temps de récupération entre chaque Bounce
    public float bounceDuration = 0.8f; // Durée du Bounce
    public float bounceTimer; // Temps restant pour l'esquive

    // Corrige : un `hitCooldown = 5f` etait declare ici, documente « Temps de recuperation
    // entre chaque coup », et lu NULLE PART — ni ici, ni ailleurs dans le projet.
    // La cadence reelle des degats de contact est celle du rebond : `bounceCooldownTimer <= 0`
    // dans OnCollisionEnter2D, puis `bounceCooldownTimer = bounceCooldown` (2 s en scene).
    // Supprime plutot que branche, pour deux raisons :
    //   - la scene serialise ce champ a 0 sur les 24 mobs : le brancher tel quel aurait
    //     supprime toute cadence, les mobs frappant a chaque frame de contact. (Le seul
    //     `hitCooldown: 3` de la scene appartient au Player, c'est un autre champ, sur un
    //     autre script — PlayerMovement — et il n'est pas lu non plus.)
    //   - c'est le choix deja fait pour `dodgeDistance` — supprimer plutot que brancher, pour
    //     ne pas changer le ressenti. Un reglage affiche qui ne fait rien vaut moins que rien.
    private CircleCollider2D collider2d;
    private bool bounce = false;
    public Vector2 bounceDirection;

    //Parameter pour OnHit
    public float damageCollision = 10;
    public float multiplicateurVitesse = 1f;
    public Color teinteRepos = Color.white;
    SpriteRenderer Sprite;
    private MobHealth mobHealth;


    // Start is called before the first frame update
    void Start()
    {
        if (animator == null) animator = GetComponent<Animator>();
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        collider2d = GetComponent<CircleCollider2D>();
        mobHealth = GetComponent<MobHealth>();
        if (Target == null)
        {
            Target = GameObject.FindGameObjectWithTag("Player");
        }
        initialSpeed = speed;
        Sprite = GetComponent<SpriteRenderer>();
        if (Sprite != null) teinteRepos = Sprite.color;
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        if (mobHealth != null && mobHealth.EstMort)
        {
            return;
        }

        if (DialogueUI.IsOpen || (PlayerHealth.instance != null && PlayerHealth.instance.EstMort))
        {
            if (animator != null)
            {
                animator.SetBool("IsMoving", false);
            }

            return;
        }

        if (Target == null)
        {
            Target = GameObject.FindGameObjectWithTag("Player");
            if (Target == null) return;
        }

        Vector2 dir = Vector2.zero;
        
        //transform.Translate(dir.normalized * speed * Time.deltaTime, Space.World);
        if (bounceTimer <= 0 && (Vector2.Distance(transform.position, Target.transform.position) < 8f))
        {
            dir = new Vector2(Target.transform.position.x - transform.position.x, Target.transform.position.y - transform.position.y);
            rb.MovePosition(rb.position + dir.normalized * (speed * multiplicateurVitesse) * Time.deltaTime);
            
        }
        
        animator.SetFloat("Horizontal", dir.x);
        animator.SetFloat("Vertical", dir.y);

        if (dir.magnitude > 0)
        {
            animator.SetBool("IsMoving", true);
            
        }
        else 
        {
            animator.SetBool("IsMoving", false);
            rb.MovePosition(rb.position + dir.normalized * speed * Time.deltaTime);

        }

        //Bounce du Mob
        if ((bounce == true) && (bounceCooldownTimer > 0) )
        {
            bounceSpeed = bounceSpeed * 0.9f;
            Sprite.color = Color.red;

            rb.MovePosition(rb.position + (bounceDirection.normalized)* bounceSpeed * Time.deltaTime);
            bounceTimer -= Time.deltaTime;
            if (bounceSpeed <= 1)
            {
                bounce = false;
            }

        }
        else
        {
            if (Sprite != null) Sprite.color = teinteRepos;
            bounceSpeed = initialSpeed;
            bounceCooldownTimer -= Time.deltaTime;
            bounceTimer -= Time.deltaTime;
        }


    }
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (bounceCooldownTimer <= 0 && collision.gameObject.tag == "Player")
        {
            //Debut Bounce Parameter
            Vector2 collisionNormal = collision.contacts[0].normal;
            bounceDirection = collisionNormal;
            bounce = true;
            // Corrige : on ecrasait le cooldown avec la duree du rebond
            // (bounceDuration = 0.5 s au lieu du champ bounceCooldown = 2 s).
            bounceCooldownTimer = bounceCooldown;
            bounceSpeed = 3 * initialSpeed;
            bounceTimer = bounceDuration;
            //FIN Bounce Parameter
            //Debut Damage
            PlayerHealth playerHealth = collision.transform.GetComponent<PlayerHealth>();
            if (playerHealth != null)
            {
                playerHealth.TakeDamage(damageCollision);
            }
        }
    }
}