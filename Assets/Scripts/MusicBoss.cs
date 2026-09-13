using System.Collections;
using UnityEngine;

/// <summary>
/// Bascule la musique lorsqu'un objet entre dans la zone de declenchement.
/// Sert a passer de la musique d'ambiance a celle du boss, puis au theme de victoire.
///
/// Corrige par rapport a la version d'origine :
///  - ne se declenche plus pour n'importe quel collider (mobs, ombres...), seulement pour le joueur ;
///  - ne se declenche qu'une seule fois, sinon la musique du boss redemarrait a chaque passage ;
///  - fondu enchaine au lieu d'une coupure brutale ;
///  - fonctionne meme si le jeu est en pause (temps non echelle) ;
///  - verifie que les sources audio sont bien assignees.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class MusicBoss : MonoBehaviour
{
    [Header("Musiques")]
    [Tooltip("Musique lancee a l'entree dans la zone.")]
    public AudioSource zoneAMusic;

    [Tooltip("Musique arretee a l'entree dans la zone.")]
    public AudioSource zoneBMusic;

    [Header("Reglages")]
    [Tooltip("Duree du fondu entre les deux musiques, en secondes.")]
    public float fadeDuration = 0.8f;

    [Tooltip("Tag de l'objet qui declenche la zone.")]
    public string triggeringTag = "Player";

    [Tooltip("Ne declencher qu'une seule fois (recommande pour une musique de boss).")]
    public bool triggerOnce = true;

    [Tooltip("Message court affiche a l'entree dans la zone. Vide = aucun message.")]
    [TextArea]
    public string messageOnTrigger = "";

    private bool hasTriggered;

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
        // Corrige : l'original reagissait a tout collider, y compris les mobs.
        if (!collider.CompareTag(triggeringTag))
        {
            return;
        }

        if (triggerOnce && hasTriggered)
        {
            return;
        }

        if (zoneAMusic == null && zoneBMusic == null)
        {
            return;
        }

        hasTriggered = true;

        if (!string.IsNullOrEmpty(messageOnTrigger))
        {
            MessageDisplay.Show(messageOnTrigger, 3f);
        }

        StartCoroutine(Crossfade());
    }

    private IEnumerator Crossfade()
    {
        float startA = zoneAMusic != null ? zoneAMusic.volume : 0f;
        float startB = zoneBMusic != null ? zoneBMusic.volume : 0f;

        // La musique entrante demarre immediatement, a volume nul.
        if (zoneAMusic != null)
        {
            zoneAMusic.volume = 0f;
            if (!zoneAMusic.isPlaying)
            {
                zoneAMusic.Play();
            }
        }

        if (fadeDuration <= 0f)
        {
            ApplyVolumes(1f, 0f);
        }
        else
        {
            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                // Temps non echelle : le fondu continue meme si le jeu est en pause.
                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(elapsed / fadeDuration);
                ApplyVolumes(Mathf.Lerp(startA, 1f, progress), Mathf.Lerp(startB, 0f, progress));
                yield return null;
            }

            ApplyVolumes(1f, 0f);
        }

        if (zoneBMusic != null)
        {
            zoneBMusic.Stop();
        }
    }

    private void ApplyVolumes(float volumeA, float volumeB)
    {
        if (zoneAMusic != null)
        {
            zoneAMusic.volume = volumeA;
        }

        if (zoneBMusic != null)
        {
            zoneBMusic.volume = volumeB;
        }
    }
}