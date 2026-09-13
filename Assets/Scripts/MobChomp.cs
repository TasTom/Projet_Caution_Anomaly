using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MobChomp : MonoBehaviour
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
    // entre chaque coup », et lu NULLE PART. Meme constat que dans MobBasic : la cadence reelle
    // est celle du rebond (`bounceCooldownTimer` dans OnCollisionEnter2D, 2 s en scene), et le
    // champ est serialise a 0 sur les mobs de la scene — le brancher aurait supprime la cadence.
    private CircleCollider2D collider2d;
    private bool bounce = false;
    public Vector2 bounceDirection;
    Vector2 dirCharge;

    //Parameter pour OnHit
    SpriteRenderer Sprite;

    //Parameter pour Charge/attaque
    private bool charge = false;
    public float chargeTimer;
    public float chargeDuration = 1f;
    // Note : chargeCooldown demarre a 0 (comportement d'origine conserve) : le mob peut donc
    // charger des sa premiere frame. La charge se declenche a moins de 5 unites du joueur.
    private float chargeCooldown = 0f;
    public float damageCollision = 10;


    // Start is called before the first frame update
    void Start()
    {
        animator = GetComponent<Animator>();
        //collider2d = GetComponent<BoxCollider2D>();
        collider2d = GetComponent<CircleCollider2D>();
        // Corrige : variable locale materialPlayer supprimee (jamais lue, elle masquait le champ).

        initialSpeed = speed;
        Sprite = GetComponent<SpriteRenderer>();
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        // Pendant un dialogue, le joueur est entierement fige : deplacement et attaque
        // (PlayerMovement, PlayerAttack), orientation comprise (OrientationSouris). Les mobs
        // le sont donc aussi. Sans ce gel, le joueur pouvait mourir au milieu d'une
        // conversation sans aucun moyen de reagir — les mobs continuaient de poursuivre et de
        // charger une cible immobile. Le gel coupe aussi la charge en cours et ses minuteries
        // (chargeTimer, chargeCooldown), qui reprennent a la fermeture de la boite.
        if (DialogueUI.IsOpen)
        {
            if (animator != null)
            {
                animator.SetBool("IsMoving", false);
            }

            return;
        }

        Vector2 dir = Vector2.zero;

        //transform.Translate(dir.normalized * speed * Time.deltaTime, Space.World);
        if ((bounceTimer <= 0) && Vector2.Distance(transform.position, Target.transform.position) < 8f && Vector2.Distance(transform.position, Target.transform.position) > 5f)
        {
            dir = new Vector2(Target.transform.position.x - transform.position.x, Target.transform.position.y - transform.position.y);
            rb.MovePosition(rb.position + dir.normalized * speed * Time.deltaTime);

        }
        if (bounceTimer <= 0 && chargeCooldown <= 0 && (Vector2.Distance(transform.position, Target.transform.position)) <= 5f )
        {
            charge = true;
            dirCharge = new Vector2(Target.transform.position.x - transform.position.x, Target.transform.position.y - transform.position.y);
            //rb.MovePosition(rb.position + dir.normalized * (3 * speed) * Time.deltaTime);
            chargeTimer = chargeDuration;
            chargeCooldown = chargeDuration;
        }
        else 
        {
            chargeTimer -= Time.deltaTime;
            
        }
        
        if (charge == true && chargeTimer > 0)
        {
            rb.MovePosition(rb.position + dirCharge.normalized * (3 * speed) * Time.deltaTime);
  
        }
        if (chargeTimer <= 0)
        {
            charge = false;
            chargeCooldown -= Time.deltaTime;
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
            if (charge == false)
            {
                rb.MovePosition(rb.position + dir.normalized * speed * Time.deltaTime);
            }
            

        }

        //Bounce du Mob
        if ((bounce == true) && (bounceCooldownTimer > 0))
        {
            bounceSpeed = bounceSpeed * 0.9f;
            Sprite.color = Color.red;

            rb.MovePosition(rb.position + (bounceDirection.normalized) * bounceSpeed * Time.deltaTime);
            bounceTimer -= Time.deltaTime;
            if (bounceSpeed <= 1)
            {
                bounce = false;
            }

        }
        else
        {
            Sprite.color = Color.white;
            bounceSpeed = initialSpeed;
            bounceCooldownTimer -= Time.deltaTime;
            bounceTimer -= Time.deltaTime;
        }


    }
    void OnCollisionEnter2D(Collision2D collision)
    {
        if (bounceCooldownTimer <= 0 && collision.gameObject.tag == "Player")
        {
            Vector2 collisionNormal = collision.contacts[0].normal;

            bounceDirection = collisionNormal;
            bounce = true;
            // Corrige : on ecrasait le cooldown avec la duree du rebond
            // (bounceDuration = 0.5 s au lieu du champ bounceCooldown = 2 s).
            bounceCooldownTimer = bounceCooldown;
            bounceSpeed = 3 * initialSpeed;
            
            bounceTimer = bounceDuration;
            PlayerHealth playerHealth = collision.transform.GetComponent<PlayerHealth>();
            playerHealth.TakeDamage(damageCollision);
        }
    }
}
