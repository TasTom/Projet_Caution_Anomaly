using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MobHealth : MonoBehaviour
{
    public float maxHealth = 100;
    public float currentHealth;
    public MobBar mobBar;
    public Animator mobAnimator;

    [Tooltip("Experience donnee au joueur quand ce mob meurt. 0 = calcule automatiquement (vie max / 4).")]
    public int xpReward = 0;


    [Tooltip("Minuterie d'immunite restante. Se remplit toute seule : ne pas regler ici, voir hitImmunityDuration.")]
    public float OnHitTime;

    [Tooltip("Duree d'immunite apres un coup recu, en secondes. Doit rester INFERIEURE a la cadence " +
             "d'attaque du joueur (initialTimeAttack = 0,5 s en scene), sinon un clic sur deux est " +
             "jete en silence et le DPS reel plafonne a degats / immunite.")]
    public float hitImmunityDuration = 0.3f;

    [Tooltip("Multiplicateur de degats recus (1 = normal, < 1 = dephase, > 1 = convergence).")]
    public float multiplicateurDegatsRecus = 1f;

    /// <summary>Declenche a chaque coup encaisse par ce mob (degats, position monde). Point d'accroche unique pour VFX/SFX/hitstop/nombres.</summary>
    public static event System.Action<MobHealth, float> MobTouche;

    /// <summary>Declenche pour afficher un retour textuel de combat (ex. DEPHASE, FENTE !, CONVERGENCE).</summary>
    public static event System.Action<MobHealth, string> MobEtatTexte;

    /// <summary>Declenche a la mort de ce mob.</summary>
    public static event System.Action<MobHealth> MobVaincu;

    /// <summary>Vrai une fois le mob mort (bloque tout degat supplementaire et tout mouvement residuel).</summary>
    public bool EstMort { get { return estMort; } }

    private bool estMort = false;
    private Rigidbody2D rbCache;
    private Vector2 reculVelocite;
    private float reculTimer;

    void Start()
    {
        rbCache = GetComponent<Rigidbody2D>();
        currentHealth = maxHealth;
        if (mobBar != null)
        {
            mobBar.SetMaxHealth(maxHealth);
        }
    }

    void FixedUpdate()
    {
        if (OnHitTime > 0)
        {
            OnHitTime -= Time.deltaTime;
        }

        if (!estMort && reculTimer > 0f && rbCache != null && rbCache.simulated)
        {
            rbCache.MovePosition(rbCache.position + reculVelocite * Time.fixedDeltaTime);
            reculVelocite *= 0.80f;
            reculTimer -= Time.fixedDeltaTime;
        }
    }

    /// <summary>Applique un court recul physique lorsqu'un coup d'epee touche cet ennemi.</summary>
    public void RecevoirRecul(Vector2 direction, float force)
    {
        if (estMort || force <= 0f || direction.sqrMagnitude < 0.001f) return;
        // Les boss lourds (>= 300 PV) resistent davantage au recul pour garder leur presence.
        float resistance = maxHealth >= 300f ? 0.35f : 1f;
        reculVelocite = direction.normalized * (force * resistance);
        reculTimer = 0.14f;
    }

    /// <summary>Emet une courte etiquette de combat flottante au-dessus de ce mob.</summary>
    public void NotifierEtat(string libelle)
    {
        if (!string.IsNullOrEmpty(libelle) && MobEtatTexte != null)
        {
            MobEtatTexte(this, libelle);
        }
    }

    public void TakeDamage(float damage)
    {
        if (estMort || OnHitTime > 0)
        {
            return;
        }

        float mult = Mathf.Max(0f, multiplicateurDegatsRecus);
        float degatsReels = Mathf.Max(1f, Mathf.Round(damage * mult));
        if (mult <= 0.45f)
        {
            NotifierEtat("DEPHASE");
        }
        else if (mult >= 1.2f)
        {
            NotifierEtat("CONVERGENCE");
        }

        currentHealth = Mathf.Max(0f, currentHealth - degatsReels);
        if (mobBar != null)
        {
            mobBar.SetHealth(currentHealth);
        }
        OnHitTime = hitImmunityDuration;

        if (MobTouche != null)
        {
            MobTouche(this, degatsReels);
        }

        if (currentHealth <= 0)
        {
            MobDie();
            return;
        }
    }

    public void MobDie()
    {
        if (estMort)
        {
            return;
        }
        estMort = true;

        if (mobAnimator != null)
        {
            mobAnimator.SetBool("IsDead", true);
            mobAnimator.SetBool("IsMoving", false);
        }

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.simulated = false;
        }

        // Masque le Canvas entier de la barre de vie (avant, seul le script etait desactive,
        // laissant une barre vide flotter au-dessus des cadavres).
        if (mobBar != null)
        {
            mobBar.enabled = false;
            mobBar.gameObject.SetActive(false);
        }

        if (MobVaincu != null)
        {
            MobVaincu(this);
        }

        if (PlayerLevel.instance != null)
        {
            PlayerLevel.instance.AddXp(GetXpReward());
        }
    }

    /// <summary>
    /// Experience donnee par ce mob. Si xpReward n'est pas renseigne, la valeur decoule de la
    /// vie maximale : un boss a 500 PV rapporte donc bien plus qu'un mob a 100 PV.
    /// </summary>
    public int GetXpReward()
    {
        return xpReward > 0 ? xpReward : Mathf.Max(1, Mathf.RoundToInt(maxHealth / 4f));
    }

    public void MobRespawn()
    {
        estMort = false;
        if (mobAnimator != null)
        {
            mobAnimator.SetBool("IsDead", false);
        }

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.simulated = true;
        }

        currentHealth = maxHealth;

        if (mobBar != null)
        {
            mobBar.gameObject.SetActive(true);
            mobBar.enabled = true;
            mobBar.SetHealth(currentHealth);
        }
    }
}