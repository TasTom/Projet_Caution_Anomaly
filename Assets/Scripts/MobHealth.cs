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

    /// <summary>Declenche a chaque coup encaisse par ce mob (degats, position monde). Point d'accroche unique pour VFX/SFX/hitstop/nombres.</summary>
    public static event System.Action<MobHealth, float> MobTouche;

    /// <summary>Declenche a la mort de ce mob.</summary>
    public static event System.Action<MobHealth> MobVaincu;

    /// <summary>Vrai une fois le mob mort (bloque tout degat supplementaire et tout mouvement residuel).</summary>
    public bool EstMort { get { return estMort; } }

    private bool estMort = false;

    // Corrige : le singleton statique etait faux avec plusieurs mobs par scene (seule la
    // premiere instance s'enregistrait) et n'etait lu nulle part. Il est supprime.

    void Start()
    {
        currentHealth = maxHealth;
        if (mobBar != null)
        {
            mobBar.SetMaxHealth(maxHealth);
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
        if (estMort || OnHitTime > 0)
        {
            return;
        }

        currentHealth = Mathf.Max(0f, currentHealth - damage);
        if (mobBar != null)
        {
            mobBar.SetHealth(currentHealth);
        }
        OnHitTime = hitImmunityDuration;

        if (MobTouche != null)
        {
            MobTouche(this, damage);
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