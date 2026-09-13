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
        // Corrige : accolades manquantes (comme dans PlayerHealth) et barre non verifiee.
        if (OnHitTime > 0)
        {
            return;
        }

        currentHealth = Mathf.Max(0f, currentHealth - damage);
        if (mobBar != null)
        {
            mobBar.SetHealth(currentHealth);
        }
        // Reglable, et non plus 0,76 code en dur : AttackArea empeche desormais un meme coup de
        // compter deux fois, donc l'immunite n'a plus besoin de couvrir toute la cadence
        // d'attaque du joueur. Elle ne sert plus que de filet de securite entre deux coups.
        OnHitTime = hitImmunityDuration;

        // Verifie si le mob est a 0 PV.
        // (Le commentaire d'origine parlait du joueur : c'etait une copie de PlayerHealth.)
        if (currentHealth <= 0)
        {
            MobDie();
            return;
        }

    }

    public void MobDie()
    {
        //jouer l'animation die
        if (mobAnimator != null)
        {
            mobAnimator.SetBool("IsDead", true);
        }

        //bloquer le movement
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.simulated = false;
        }

        if (mobBar != null)
        {
            mobBar.enabled = false;
        }

        // Recompense le joueur : c'est ce qui remplit enfin la barre d'experience du HUD.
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
        //bloquer le movement
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.simulated = true;
        }

        currentHealth = maxHealth;

        if (mobBar != null)
        {
            // Corrige : MobDie desactivait la barre sans jamais la reactiver.
            mobBar.enabled = true;
            mobBar.SetHealth(currentHealth);
        }
    }
}