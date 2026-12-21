using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class PlayerHealth : MonoBehaviour
{
    public float maxHealth = 100;
    public float currentHealth;
    public PlayerBar healthBar;
    public Animator PlayerMovementAnimator;
    
  
    public float OnHitTime;

    [Tooltip("Duree d'invincibilite accordee apres un coup recu, et a la reapparition. Miroir de MobHealth.hitImmunityDuration : le pendant mobile etait deja devenu un reglage, le joueur ne l'etait pas.")]
    public float hitImmunityDuration = 0.76f;

    // Start is called before the first frame update
    public static PlayerHealth instance;

    /// <summary>
    /// Declenche a chaque fois que le joueur perd des points de vie.
    /// Utilise par le post-traitement (voir PostFX) pour le voile rouge.
    /// </summary>
    public event System.Action Damaged;

    // Corrige : empeche Die() de s'executer deux fois (degats multiples sur un joueur deja mort).
    private bool isDead = false;
    public float VieMaxDeBase { get; private set; } = 100f;

    /// <summary>
    /// Vrai entre la mort et la reapparition. Lecture seule, exposee pour que les scripts de
    /// combat puissent refuser une action tant que l'ecran de fin est affiche.
    ///
    /// C'est le drapeau qui fait deja autorite pour TakeDamage et Die : le lire plutot que de
    /// deduire l'etat de l'ecran de fin evite qu'un gameOverUI mal cable laisse le joueur
    /// mort continuer a frapper.
    /// </summary>
    public bool EstMort
    {
        get { return isDead; }
    }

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

    void Start()
    {
        VieMaxDeBase = maxHealth;
        if (PlayerMovementAnimator == null)
        {
            PlayerMovementAnimator = GetComponent<Animator>();
        }

        if (EtatRunJoueur.EstActif)
        {
            maxHealth = EtatRunJoueur.VieMax;
            currentHealth = Mathf.Clamp(EtatRunJoueur.VieCourante, 1f, maxHealth);
        }
        else
        {
            currentHealth = maxHealth;
        }

        if (healthBar != null)
        {
            healthBar.SetMaxHealth(maxHealth);
            healthBar.SetHealth(currentHealth);
        }

        if (!string.IsNullOrEmpty(EtatRunJoueur.MessageArrivee))
        {
            string msg = EtatRunJoueur.MessageArrivee;
            EtatRunJoueur.MessageArrivee = "";
            MessageDisplay.Show(msg, 3.6f);
        }
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        if (OnHitTime > 0)
        {
            OnHitTime -= Time.deltaTime;
        }
    }

    public void TakeDamage(float damage)
    {
        // Corrige : sans accolades, l'ancien code mettait a jour la barre de vie et
        // relancait l'invincibilite meme quand aucun degat n'etait applique.
        // Le test de degats de debug (touche H) a egalement ete retire.
        if (isDead || OnHitTime > 0)
        {
            return;
        }

        currentHealth = Mathf.Max(0f, currentHealth - damage);
        if (healthBar != null)
        {
            healthBar.SetHealth(currentHealth);
        }
        OnHitTime = hitImmunityDuration;
        SfxProceduraux.JouerDegatJoueur();

        if (Damaged != null)
        {
            Damaged();
        }

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    public void Die()
    {
        if (isDead)
        {
            return;
        }
        isDead = true;

        //jouer l'animation die
        if (PlayerMovementAnimator != null)
        {
            PlayerMovementAnimator.SetBool("Die", true);
        }

        //bloquer le movement
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.simulated = false;
        }

        // Corrige : GameOverManager.instance pouvait etre null (aucun test avant l'appel).
        if (GameOverManager.instance != null)
        {
            GameOverManager.instance.OnPlayerDeath();
        }
        //PlayerMovement.instance.enabled = false;
        

    }
    public void Respawn()
    {
        if (PlayerMovementAnimator != null)
        {
            PlayerMovementAnimator.SetBool("Die", false);
        }

        //bloquer le movement
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.simulated = true;
        }

        isDead = false;

        // Corrige : la reapparition ne donnait AUCUN i-frame (OnHitTime = 0), alors que tout
        // autre degat en accorde 0,76 s. Sur le chemin « Reprendre », qui ranime le joueur la
        // ou il est tombe sans recharger la scene, le mob qui a porte le coup fatal est reste
        // sur le cadavre — l'ecran de fin ne met pas le jeu en pause et MobBasic poursuit la
        // position du joueur. La capsule se reactivait donc DANS le collider du mob : le
        // premier pas physique encaissait damageCollision = 10 sans la moindre immunite.
        // Meme duree qu'un coup normal, sur decision de l'auteur : la reapparition n'est pas
        // un cas a part, et cette fenetre suffit a sortir du collider.
        OnHitTime = hitImmunityDuration;
        currentHealth = maxHealth;

        if (healthBar != null)
        {
            healthBar.SetHealth(currentHealth);
        }
    }

    /// <summary>
    /// Augmente la vie maximale du joueur, puis met la barre a jour.
    /// Utilise par la montee de niveau (voir PlayerLevel).
    /// </summary>
    /// <param name="amount">Vie maximale gagnee.</param>
    /// <param name="healToFull">True : soigne completement. False : conserve la vie actuelle.</param>
    public void AddMaxHealth(float amount, bool healToFull)
    {
        if (amount <= 0f)
        {
            return;
        }

        maxHealth += amount;
        currentHealth = healToFull ? maxHealth : Mathf.Min(currentHealth, maxHealth);

        if (healthBar != null)
        {
            healthBar.SetMaxHealth(maxHealth);
            healthBar.SetHealth(currentHealth);
        }
    }
}
