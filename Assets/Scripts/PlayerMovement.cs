using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;
using UnityEngine.InputSystem;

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
        private float tempsFinEsquive = -10f;
        private bool etaitEnEsquive = false;
        private bool fenteEsquiveConsommee = true;
        private float dodgeCooldownBase = -1f;

        /// <summary>Applique les modificateurs de run (Marques de Veillee) de maniere idempotente.</summary>
        public void AppliquerModificateursRun()
        {
            if (dodgeCooldownBase < 0f) dodgeCooldownBase = dodgeCooldown;
            dodgeCooldown = Mathf.Max(0.25f, dodgeCooldownBase * EtatRunJoueur.MultRechargeEsquive);
        }

        /// <summary>Vrai pendant la glissade d'esquive active.</summary>
        public bool EstEnEsquive => dodgeTimer > 0f;

        /// <summary>Temps ecoule depuis la fin de la derniere esquive (permet la fente post-esquive).</summary>
        public float TempsDepuisFinEsquive => EstEnEsquive ? 0f : (Time.time - tempsFinEsquive);

        /// <summary>
        /// Vrai une seule fois dans la fenetre qui suit une esquive, pour declencher une
        /// fente critique recompense par le bon timing d'esquive.
        /// </summary>
        public bool ConsommerFenteEsquive(float fenetreSecondes)
        {
            if (EstEnEsquive || fenteEsquiveConsommee) return false;
            if (Time.time - tempsFinEsquive > fenetreSecondes) return false;
            fenteEsquiveConsommee = true;
            return true;
        }

        /// <summary>Petit pas en avant lors d'un coup d'epee (sans traverser les murs).</summary>
        public void ImpulsionAttaque(Vector2 direction, float distance)
        {
            if (rb == null || dodgeTimer > 0f || bounceTimer > 0f || direction.sqrMagnitude < 0.001f) return;
            rb.MovePosition(rb.position + direction.normalized * distance);
        }

        /// <summary>
        /// Etat de disponibilite de l'esquive pour le HUD : 0 pendant l'esquive,
        /// monte lineairement de 0 a 1 pendant la recuperation, 1 lorsque prete.
        /// </summary>
        public float FractionEsquivePrete
        {
            get
            {
                if (dodgeTimer > 0f) return 0f;
                if (dodgeCooldown <= 0.001f || dodgeCooldownTimer <= 0f) return 1f;
                return Mathf.Clamp01(1f - dodgeCooldownTimer / dodgeCooldown);
            }
        }
        //Parameter pour Bounce

        public float bounceSpeed;
        public float bounceCooldownTimer;
        public float bounceCooldown = 10f; // Temps de récupération entre chaque Bounce
        public float bounceDuration; // Durée du Bounce
        public float bounceTimer; // Temps restant pour l'esquive

        private CapsuleCollider2D collider2d;
        private LayerMask excludeLayersInitiaux;
        private int coucheMob = -1;
        private bool bounce = false;
        public Vector2 bounceDirection;

        //Parameter pour OnHit

        // Corrige : un `hitCooldown` etait declare ici, documente « Temps de recuperation entre
        // chaque coup », et lu NULLE PART — meme constat que dans MobBasic et MobChomp, ou le
        // champ portait le meme nom et la meme valeur par defaut. Trois declarations, zero
        // lecture : le projet affichait un reglage qui ne reglait rien.
        // La cadence reelle des degats subis par le joueur est `PlayerHealth.hitImmunityDuration`
        // (0,76 s) : TakeDamage sort en tete tant que OnHitTime > 0. La scene serialisait ce
        // champ-la a 3, une valeur qui n'a jamais rien gouverne.
        // Supprime plutot que branche, comme `dodgeDistance` avant lui : le brancher aurait
        // change le ressenti, et ce n'est pas une reparation mais une decision d'equilibrage.
        SpriteRenderer Sprite;
        public static PlayerMovement instance;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                return;
            }
            instance = this;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        private void Start()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (rb == null) rb = GetComponent<Rigidbody2D>();
            collider2d = GetComponent<CapsuleCollider2D>();
            if (collider2d != null)
            {
                excludeLayersInitiaux = collider2d.excludeLayers;
            }
            coucheMob = LayerMask.NameToLayer("Mob");
            initialSpeed = speed;
            Sprite = GetComponent<SpriteRenderer>();
            AppliquerModificateursRun();
        }

        /// <summary>
        /// Active ou retire l'invulnerabilite d'esquive sans traverser les murs : on exclut
        /// UNIQUEMENT la couche Mob du collider au lieu de desactiver la capsule entiere.
        /// Avant ce correctif, desactiver CapsuleCollider2D permettait de rouler a travers les
        /// batiments, falaises et limites de carte.
        /// </summary>
        private void AppliquerCollisionEsquive(bool enEsquive)
        {
            if (collider2d == null) return;
            if (!collider2d.enabled) collider2d.enabled = true;
            if (enEsquive && coucheMob >= 0)
            {
                collider2d.excludeLayers = excludeLayersInitiaux | (1 << coucheMob);
            }
            else
            {
                collider2d.excludeLayers = excludeLayersInitiaux;
            }
        }


        private void FixedUpdate()
        {
            // Le joueur n'a la main sur ses actions ni pendant un dialogue, ni une fois mort.
            // Les deux cas se traitent pareil : animation au repos, esquive abandonnee, et
            // collider rendu au joueur.
            bool mainRendue = DialogueUI.IsOpen || ChoixAmeliorationUI.EstOuvert
                || (PlayerHealth.instance != null && PlayerHealth.instance.EstMort);

            if (mainRendue)
            {
                // Corrige : ce `return` sortait AVANT la remise a false de IsDodge (plus bas)
                // et AVANT le bloc qui rend son collider au joueur (tout en bas de FixedUpdate).
                // Un dialogue ouvert en plein esquive laissait donc IsDodge a true et le
                // CapsuleCollider2D desactive pendant TOUTE la conversation, et l'esquive
                // reprenait ensuite ou elle s'etait arretee. Deux consequences : le joueur
                // etait invulnerable tant que la boite restait ouverte, et le dodgeTimer
                // gele decalait la recuperation d'esquive d'autant.
                //
                // Decision de l'auteur : la conversation INTERROMPT l'esquive, elle ne la met
                // pas en attente — comme le deplacement, qui est purement coupe. Le reliquat
                // d'esquive est donc abandonne, et la capsule rendue immediatement.
                //
                // Le cooldown, lui, reste consomme : le rembourser permettrait d'esquiver,
                // d'ouvrir un dialogue et de recuperer l'esquive, autant de fois qu'on veut.
                //
                // La mort est venue se ranger dans le meme cas. Sur l'ecran de fin, Espace
                // lancait encore une esquive : IsDodge passait a true et la capsule etait
                // desactivee, si bien que le joueur ressuscitait en plein dodge avec
                // l'invulnerabilite qui va avec, par-dessus les i-frames de reapparition.
                // Comme cette garde sort AVANT la lecture d'Espace, aucune esquive ne peut
                // plus demarrer sur un cadavre.
                if (animator != null)
                {
                    animator.SetBool("IsMoving", false);
                    animator.SetBool("IsDodge", false);
                }
                dodgeTimer = 0f;

                // Meme invariant : l'esquive est coupee et la collision avec les mobs est rendue.
                AppliquerCollisionEsquive(false);
                return;
            }

            Vector2 dir = Vector2.zero;

                // Lectures directes du peripherique (Input System) : ZQSD/WASD + fleches directionnelles.
                Keyboard clavier = Keyboard.current;
                bool toucheGauche = clavier != null && (clavier.aKey.isPressed || clavier.leftArrowKey.isPressed);
                bool toucheDroite = clavier != null && (clavier.dKey.isPressed || clavier.rightArrowKey.isPressed);
                bool toucheHaut = clavier != null && (clavier.wKey.isPressed || clavier.upArrowKey.isPressed);
                bool toucheBas = clavier != null && (clavier.sKey.isPressed || clavier.downArrowKey.isPressed);

                // Equivalent exact de l'ancien `if (A || D) dir.x = GetAxisRaw("Horizontal")` :
                // l'axe legacy etait deja gate sur A et D, si bien que les liaisons manette de
                // l'Input Manager ne l'atteignaient jamais. Les deux touches enfoncees ensemble
                // s'annulent, comme le faisait GetAxisRaw.
                dir.x = (toucheDroite ? 1f : 0f) - (toucheGauche ? 1f : 0f);
                dir.y = (toucheHaut ? 1f : 0f) - (toucheBas ? 1f : 0f);
                                                           // FIN DE CREATION DU DEPLACEMENT

                // `isPressed` — un ETAT — et non `wasPressedThisFrame`, qui est un FRONT.
                // Ce FixedUpdate tourne 0, 1 ou 2 fois par frame rendue, alors que le front
                // « vient d'etre enfonce » se calcule par pas d'ENTREE, c'est-a-dire une fois
                // par Update : ButtonControl.wasPressedThisFrame compare
                // InputUpdate.s_UpdateStepCount, pas Time.frameCount. Lu ici, un appui tombe
                // pendant une frame sans pas physique n'est JAMAIS vu, et l'esquive disparait
                // en silence. A 60 images par seconde pour un pas fixe de 0,02 s, la plupart
                // des frames font 16,7 ms : beaucoup n'executent aucun FixedUpdate, donc
                // l'appui est perdu une fois sur plusieurs — sans erreur, sans trace.
                // C'est exactement le piege que la documentation Unity signale pour GetKeyDown
                // dans FixedUpdate, et c'est pourquoi l'ancien code lisait `Input.GetKey`, un
                // etat lui aussi. On retrouve donc le comportement d'origine a l'identique :
                // Espace MAINTENU relance une esquive des que la recuperation le permet.
                if (clavier != null && clavier.spaceKey.isPressed && dodgeCooldownTimer <= 0)
                {
                    // Corrige : esquive a l'arret.
                    // Le garde-fou existait deja (`if (dodgeDirection == Vector2.zero)`) mais son
                    // corps etait VIDE. L'esquive partait donc quand meme : le joueur perdait
                    // 0,76 s d'invulnerabilite (le CapsuleCollider2D est desactive pendant
                    // IsDodge) et 0,8 s de recuperation, pour un deplacement NUL.
                    //
                    // On esquive desormais dans la derniere direction regardee, c'est-a-dire
                    // celle que l'animator retient. Depuis l'arrivee d'OrientationSouris, cette
                    // direction est celle de la SOURIS : a l'arret, le joueur esquive donc la ou
                    // il regarde. S'il n'y a aucune direction connue — souris jamais vue, ou
                    // posee sur le joueur — on ne consomme rien.
                    Vector2 directionEsquive = new Vector2(dir.x, dir.y).normalized;
                    if (directionEsquive == Vector2.zero)
                    {
                        directionEsquive = new Vector2(
                            animator.GetFloat("Horizontal"),
                            animator.GetFloat("Vertical")).normalized;
                    }

                    if (directionEsquive != Vector2.zero)
                    {
                        if (animator != null) animator.SetBool("IsDodge", true);
                        dodgeDirection = directionEsquive;
                        dodgeTimer = dodgeDuration;          // Réinitialiser le temps d'esquive
                        dodgeCooldownTimer = dodgeCooldown;  // Réinitialiser le temps de récupération
                        SfxProceduraux.JouerEsquive();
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
            // Invulnerabilite aux mobs pendant l'esquive tout en restant bloque par les murs/batiments.
            bool enEsquive = animator != null ? animator.GetBool("IsDodge") : (dodgeTimer > 0f);
            if (etaitEnEsquive && !enEsquive)
            {
                tempsFinEsquive = Time.time;
                fenteEsquiveConsommee = false;
            }
            etaitEnEsquive = enEsquive;
            AppliquerCollisionEsquive(enEsquive);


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
