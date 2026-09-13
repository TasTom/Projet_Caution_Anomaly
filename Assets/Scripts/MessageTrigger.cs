using UnityEngine;

/// <summary>
/// Affiche un message court quand le joueur entre dans une zone.
/// Sert aux consignes de tutoriel qui n'ont pas besoin d'un personnage pour les dire
/// ("MAINTIENS ESPACE POUR ESQUIVER", par exemple).
///
/// A placer sur un objet portant un Collider2D en trigger.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class MessageTrigger : MonoBehaviour
{
    [Header("Message")]
    [TextArea(2, 5)]
    public string message = "";

    [Tooltip("Duree d'affichage du message, en secondes.")]
    public float duration = 3.5f;

    [Tooltip("Ne declencher qu'une seule fois dans la partie.")]
    public bool triggerOnce = true;

    [Header("Conditions")]
    [Tooltip("Tag de l'objet qui declenche la zone.")]
    public string triggeringTag = "Player";

    [Tooltip("Delai avant l'affichage, en secondes. Utile pour enchainer deux messages.")]
    public float delay = 0f;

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

        if (string.IsNullOrEmpty(message))
        {
            return;
        }

        triggered = true;

        if (delay > 0f)
        {
            Invoke("Show", delay);
        }
        else
        {
            Show();
        }
    }

    private void Show()
    {
        MessageDisplay.Show(message, duration);
    }
}
