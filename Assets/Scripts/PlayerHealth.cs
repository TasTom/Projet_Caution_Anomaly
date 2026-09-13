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
    // Start is called before the first frame update
    public static PlayerHealth instance;

    /// <summary>
    /// Declenche a chaque fois que le joueur perd des points de vie.
    /// Utilise par le post-traitement (voir PostFX) pour le voile rouge.
    /// </summary>
    public event System.Action Damaged;

    // Corrige : empeche Die() de s'executer deux fois (degats multiples sur un joueur deja mort).
    private bool isDead = false;

    private void Awake()
    {
        if (instance != null)
        {
            return;
        }
        instance = this;
    }


    void Start()
    {
        currentHealth = maxHealth;
        if (healthBar != null)
        {
            healthBar.SetMaxHealth(maxHealth);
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
        OnHitTime = 0.76f;

        // Previent les abonnes (post-traitement, effets sonores...).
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
        OnHitTime = 0f;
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
