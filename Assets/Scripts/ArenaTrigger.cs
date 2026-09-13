using UnityEngine;

/// <summary>
/// Declenche le combat final quand le joueur entre dans l'arene.
/// A placer sur un objet portant un Collider2D en trigger, a l'entree de l'arene.
///
/// Remplace l'ancienne zone qui lancait la musique du boss 39 unites trop tot,
/// bien avant que le boss ne soit visible.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class ArenaTrigger : MonoBehaviour
{
    [Tooltip("Tag de l'objet qui declenche l'arene.")]
    public string triggeringTag = "Player";

    [Tooltip("Ne declencher qu'une seule fois.")]
    public bool triggerOnce = true;

    private bool triggered;

    private void Reset()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
        {
            col.isTrigger = true;
        }
    }

    private void OnTriggerEnter2D(Collider2D collider)
    {
        if (triggered && triggerOnce)
        {
            return;
        }

        if (!collider.CompareTag(triggeringTag))
        {
            return;
        }

        triggered = true;

        if (BossManager.instance != null)
        {
            BossManager.instance.StartFight();
        }
        else
        {
            Debug.LogWarning("ArenaTrigger : aucun BossManager dans la scene.");
        }
    }
}
