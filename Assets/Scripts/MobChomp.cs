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
    public float multiplicateurVitesse = 1f;
    public Color teinteRepos = Color.white;
    SpriteRenderer Sprite;

    //Parameter pour Charge/attaque
    private bool charge = false;
    private bool enTelegraphe = false;
    private float telegrapheTimer = 0f;
    public float telegrapheDuration = 0.36f;
    public float chargeTimer;
    public float chargeDuration = 1f;
    // Note : chargeCooldown demarre a 0 : le mob prepare sa charge des qu'il arrive a portee,
    // precedee d'un court telegraphe visuel lisible (0,36 s) permettant au joueur d'esquiver.
    private float chargeCooldown = 0f;
    public float damageCollision = 10;
    private MobHealth mobHealth;
    private Vector3 echelleBase = Vector3.one;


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
        echelleBase = transform.localScale;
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

        float distCible = Vector2.Distance(transform.position, Target.transform.position);
        float vitEff = speed * multiplicateurVitesse;

        if (!enTelegraphe && !charge && bounceTimer <= 0 && distCible < 8f && distCible > 5f)
        {
            dir = new Vector2(Target.transform.position.x - transform.position.x, Target.transform.position.y - transform.position.y);
            rb.MovePosition(rb.position + dir.normalized * vitEff * Time.deltaTime);
        }

        if (!enTelegraphe && !charge && bounceTimer <= 0 && chargeCooldown <= 0 && distCible <= 5f)
        {
            enTelegraphe = true;
            telegrapheTimer = telegrapheDuration / Mathf.Max(1f, multiplicateurVitesse);
            dirCharge = new Vector2(Target.transform.position.x - transform.position.x, Target.transform.position.y - transform.position.y);
            if (dirCharge.sqrMagnitude < 0.001f) dirCharge = Vector2.down;
        }

        if (enTelegraphe)
        {
            telegrapheTimer -= Time.deltaTime;
            dir = dirCharge;
            // Leger recul d'elan + ecrasement squash-stretch pour annoncer la charge
            float u = 1f - Mathf.Clamp01(telegrapheTimer / Mathf.Max(0.05f, telegrapheDuration));
            transform.localScale = new Vector3(echelleBase.x * (1f + 0.14f * u), echelleBase.y * (1f - 0.12f * u), echelleBase.z);
            if (telegrapheTimer <= 0f)
            {
                enTelegraphe = false;
                charge = true;
                chargeTimer = chargeDuration;
                chargeCooldown = chargeDuration;
                transform.localScale = echelleBase;
            }
        }
        else if (charge && chargeTimer > 0f)
        {
            dir = dirCharge;
            rb.MovePosition(rb.position + dirCharge.normalized * (3f * vitEff) * Time.deltaTime);
            chargeTimer -= Time.deltaTime;
        }
        else
        {
            charge = false;
            chargeTimer -= Time.deltaTime;
            chargeCooldown -= Time.deltaTime;
            transform.localScale = echelleBase;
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
            if (Sprite != null)
            {
                if (enTelegraphe)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 28f);
                    Color alerte = Color.Lerp(teinteRepos, new Color(1f, 0.44f, 0.22f, teinteRepos.a), 0.35f + 0.55f * pulse);
                    alerte.a = teinteRepos.a;
                    Sprite.color = alerte;
                }
                else
                {
                    Sprite.color = teinteRepos;
                }
            }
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
            if (playerHealth != null)
            {
                playerHealth.TakeDamage(damageCollision);
            }
        }
    }
}
