using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;

namespace Cainos.PixelArtTopDown_Basic
{
    public class PlayerMovement : MonoBehaviour
    {
        //Parameter pour Mouvement
        public float speed;
        public float initialSpeed;
        public Rigidbody2D rb;
        //private bool isdash = false;
        public Vector2 dir = Vector2.zero;

        public Animator animator;


        //Parameter pour Dodge
        // Il n'y a volontairement PAS de champ « distance d'esquive » : la distance EST
        // speed * 1.1 * dodgeDuration (soit 6 * 1.1 * 0,76 = 5,0 unites en scene).
        // Un dodgeDistance a existe ici, regle a 8 dans l'inspecteur et lu nulle part : il
        // annoncait une distance que le code n'appliquait pas. Supprime plutot que branche,
        // pour ne pas changer le ressenti de l'esquive.
        public float dodgeDuration = 0.2f; // Durée de l'esquive
        public float dodgeCooldown = 1f; // Temps de récupération entre chaque esquive
        private Vector2 dodgeDirection; // Direction de l'esquive
        private float dodgeTimer; // Temps restant pour l'esquive
        private float dodgeCooldownTimer;// Temps de récupération restant
        //Parameter pour Bounce

        public float bounceSpeed;
        public float bounceCooldownTimer;
        public float bounceCooldown = 10f; // Temps de récupération entre chaque Bounce
        public float bounceDuration; // Durée du Bounce
        public float bounceTimer; // Temps restant pour l'esquive

        private CapsuleCollider2D collider2d;
        private bool bounce = false;
        public Vector2 bounceDirection;

        //Parameter pour OnHit
        public float hitCooldown = 5f; // Temps de récupération entre chaque coup
        SpriteRenderer Sprite;
        public static PlayerMovement instance;

        private void Awake()
        {
            if (instance != null)
            {
                return;
            }
            instance = this;
        }

        private void Start()
        {
            animator = GetComponent<Animator>();
            //collider2d = GetComponent<BoxCollider2D>();
            collider2d = GetComponent<CapsuleCollider2D>();
            // Corrige : variable locale materialPlayer supprimee (jamais lue).
            initialSpeed = speed;
            Sprite = GetComponent<SpriteRenderer>();

        }


        private void FixedUpdate()
        {
            // Pendant un dialogue, le joueur ne bouge pas : on remet l'animation au repos.
            if (DialogueUI.IsOpen)
            {
                if (animator != null)
                {
                    animator.SetBool("IsMoving", false);
                }
                return;
            }

            Vector2 dir = Vector2.zero;



                if (Input.GetKey(KeyCode.A))       // DEBUT DE CREATION DU DEPLACEMENT
                {

                    dir.x = Input.GetAxisRaw("Horizontal");
                    animator.SetFloat("Horizontal",dir.x );
                    animator.SetFloat("Vertical", dir.y);
                }
                else if (Input.GetKey(KeyCode.D))
                {
                    dir.x = Input.GetAxisRaw("Horizontal");
                    animator.SetFloat("Horizontal",dir.x );
                    animator.SetFloat("Vertical", dir.y);
                }

                if (Input.GetKey(KeyCode.W))
                {
                    dir.y = Input.GetAxisRaw("Vertical");
                    animator.SetFloat("Horizontal", dir.x);
                    animator.SetFloat("Vertical",dir.y );
                }
                else if (Input.GetKey(KeyCode.S))
                {
                    dir.y = Input.GetAxisRaw("Vertical");
                    animator.SetFloat("Horizontal", dir.x);
                    animator.SetFloat("Vertical",dir.y );
                }                                          // FIN DE CREATION DU DEPLACEMENT

                if (Input.GetKey(KeyCode.Space) && dodgeCooldownTimer <= 0)
                {
                    // Corrige : esquive a l'arret.
                    // Le garde-fou existait deja (`if (dodgeDirection == Vector2.zero)`) mais son
                    // corps etait VIDE. L'esquive partait donc quand meme : le joueur perdait
                    // 0,76 s d'invulnerabilite (le CapsuleCollider2D est desactive pendant
                    // IsDodge) et 0,8 s de recuperation, pour un deplacement NUL.
                    //
                    // On esquive desormais dans la derniere direction regardee — celle que
                    // l'animator retient — ce qui est le comportement attendu quand on appuie sur
                    // espace sans touche de deplacement. S'il n'y a aucune direction connue (le
                    // joueur n'a jamais bouge), on ne consomme rien.
                    Vector2 directionEsquive = new Vector2(dir.x, dir.y).normalized;
                    if (directionEsquive == Vector2.zero)
                    {
                        directionEsquive = new Vector2(
                            animator.GetFloat("Horizontal"),
                            animator.GetFloat("Vertical")).normalized;
                    }

                    if (directionEsquive != Vector2.zero)
                    {
                        animator.SetBool("IsDodge", true);
                        dodgeDirection = directionEsquive;
                        dodgeTimer = dodgeDuration;          // Réinitialiser le temps d'esquive
                        dodgeCooldownTimer = dodgeCooldown;  // Réinitialiser le temps de récupération
                    }
                }

            // Corrige : les trois minuteries sont desormais independantes.
            // Avant, ce `else if` etait accroche au bloc d'esquive ci-dessus, et la remise a zero
            // de IsDodge comme la recuperation d'esquive etaient enfermees dans la branche de
            // marche, elle-meme sautee pendant un rebond (bounceTimer > 0). Deux consequences :
            //   - un contact avec un mob coutait 0,5 s de recuperation d'esquive en plus du recul ;
            //   - si le joueur esquivait au moment du contact, IsDodge restait a true, le
            //     CapsuleCollider2D restait desactive et il devenait invulnerable.
            if (dodgeTimer > 0 )
                {
                    // Déplacer le joueur dans la direction de l'esquive
                    rb.MovePosition(rb.position + dodgeDirection * (speed*1.1f) * Time.deltaTime);

                    dodgeTimer -= Time.deltaTime;
                }
                else
                {
                    // Toujours remis a false, meme pendant un rebond : c'est ce qui rend son
                    // collider au joueur.
                    animator.SetBool("IsDodge", false);

                    if (bounceTimer <= 0)
                    {
                        rb.MovePosition(rb.position + (dir.normalized) * (speed) * Time.deltaTime);
                    }
                }

            // La recuperation court des la FIN de l'esquive, et non plus seulement quand le joueur
            // a le droit de marcher. Le `dodgeTimer <= 0` conserve le rythme d'origine :
            // esquive (0,76 s) puis recuperation (0,8 s).
            if (dodgeTimer <= 0 && dodgeCooldownTimer > 0)
            {
                dodgeCooldownTimer -= Time.deltaTime;
            }

            // Ajouter le vecteur bounce dégressif au player
            if ((bounce == true) && (bounceCooldownTimer > 0))
            {
                bounceSpeed =  bounceSpeed*0.9f;
                Sprite.color = Color.red;

                rb.MovePosition(rb.position + (dir.normalized + bounceDirection.normalized).normalized * bounceSpeed * Time.deltaTime);
                bounceTimer -= Time.deltaTime;
                if (bounceSpeed <=1 )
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





            if (dir.magnitude > 0 && (animator.GetBool("IsDodge") == false) && (animator.GetBool("IsAttack") == false))
                {
                    animator.SetBool("IsMoving", true);
                }
                else
                {
                    animator.SetBool("IsMoving", false);
                    //animator.SetBool("IsMoving", dir.magnitude > 0);
                }
            //Création de l'invicibilité pendant l'esquive en désactivant le collider
            if (animator.GetBool("IsDodge") == true)
            {
                //GetComponent<BoxCollider2D>().enabled = false; // Désactive le Rigidbody
                GetComponent<CapsuleCollider2D>().enabled = false;

            }
            else
            {
                //GetComponent<BoxCollider2D>().enabled = true;  // Active le Rigidbody
                GetComponent<CapsuleCollider2D>().enabled = true;
            }


        }

        void OnCollisionEnter2D(Collision2D collision)
        {


                if (bounceCooldownTimer <= 0 && collision.gameObject.tag == "Mob")
                {
                    Vector2 collisionNormal = collision.contacts[0].normal;

                    bounceDirection = collisionNormal;
                    bounce = true;
                    // Corrige : on ecrasait le cooldown avec la duree du rebond
                    // (bounceDuration = 0.5 s au lieu du champ bounceCooldown = 1 s sur le Player).
                    bounceCooldownTimer = bounceCooldown;
                    bounceSpeed = 3 * speed;

                    bounceTimer = bounceDuration;
                }

        }

    }
}
