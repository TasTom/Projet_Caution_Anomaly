using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Gere l'affrontement final : musique du boss puis victoire.
///
/// Remplace l'ancien systeme ou la victoire se declenchait en marchant dans une zone,
/// ce qui permettait de "gagner" sans jamais affronter les boss.
///
/// Deroulement :
///  1. le joueur entre dans l'arene  -> musique de boss (fondu enchaine)
///  2. les deux boss meurent         -> musique de victoire + message
/// </summary>
public class BossManager : MonoBehaviour
{
    [Header("Boss a vaincre")]
    [Tooltip("Tous ces boss doivent mourir pour declencher la victoire.")]
    public MobHealth[] bosses;

    [Header("Musiques")]
    [Tooltip("Musique d'ambiance, jouee au depart et arretee pendant le combat.")]
    public AudioSource ambientMusic;

    [Tooltip("Musique du combat, lancee a l'entree dans l'arene.")]
    public AudioSource bossMusic;

    [Tooltip("Musique jouee une fois les boss vaincus.")]
    public AudioSource victoryMusic;

    [Header("Messages")]
    [Tooltip("Message affiche a l'entree dans l'arene.")]
    [TextArea]
    public string arenaMessage = "";

    [Tooltip("Message affiche une fois les boss vaincus.")]
    [TextArea]
    public string victoryMessage = "ANOMALIE NEUTRALISEE";

    [Tooltip("Duree du fondu entre deux musiques, en secondes.")]
    public float fadeDuration = 1f;

    [Header("Sortie apres victoire")]
    [Tooltip("Objet (portail/borne) active automatiquement a la victoire des boss.")]
    public GameObject portailVictoire;

    [Tooltip("Message secondaire affiche apres la banniere de victoire pour guider vers le portail.")]
    public string messageSortie = "LA VOIE VERS LE VILLAGE EST OUVERTE";

    public static BossManager instance;

    /// <summary>Vrai une fois les boss vaincus.</summary>
    public bool IsVictory { get; private set; }

    private bool fightStarted;
    private bool victoryStarted;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            return;
        }

        instance = this;
    }

    private void Start()
    {
        if (bosses == null || bosses.Length == 0)
        {
            Debug.LogWarning("BossManager : aucun boss assigne, la victoire ne sera jamais declenchee.");
        }
    }

    private void Update()
    {
        if (victoryStarted || bosses == null || bosses.Length == 0)
        {
            return;
        }

        // Le combat demarre aussi des qu'un boss est touche : si le joueur contourne la
        // barre d'entree de l'arene, la musique doit quand meme se lancer.
        if (!fightStarted)
        {
            foreach (var boss in bosses)
            {
                if (boss != null && boss.currentHealth < boss.maxHealth)
                {
                    StartFight();
                    break;
                }
            }
        }

        // Detection de la mort des boss. Simple et robuste : deux boss, un test par frame.
        foreach (var boss in bosses)
        {
            if (boss != null && boss.currentHealth > 0f)
            {
                return; // il reste un boss en vie
            }
        }

        Victory();
    }

    /// <summary>
    /// Lance le combat : a appeler depuis la zone d'entree de l'arene.
    /// </summary>
    public void StartFight()
    {
        if (fightStarted || IsVictory)
        {
            return;
        }

        fightStarted = true;

        if (!string.IsNullOrEmpty(arenaMessage))
        {
            MessageDisplay.Show(arenaMessage, 3f);
        }

        StartCoroutine(Crossfade(bossMusic, ambientMusic));
    }

    private void Victory()
    {
        victoryStarted = true;
        IsVictory = true;
        SfxProceduraux.JouerVictoire();

        if (!string.IsNullOrEmpty(victoryMessage))
        {
            MessageDisplay.Show(victoryMessage, 4f);
        }

        if (portailVictoire != null)
        {
            portailVictoire.SetActive(true);
            if (!string.IsNullOrEmpty(messageSortie))
            {
                MessageDisplay.Show(messageSortie, 3.5f);
            }
        }

        AudioSource playing = fightStarted ? bossMusic : ambientMusic;
        StartCoroutine(Crossfade(victoryMusic, playing));

        // En expedition (hors Tuto), propose une Marque de Veillee apres la fanfare de victoire.
        string nomScene = SceneManager.GetActiveScene().name;
        if (nomScene != "Tuto")
        {
            StartCoroutine(ProposerMarqueApresDelai(1.35f));
        }
    }

    private IEnumerator ProposerMarqueApresDelai(float delai)
    {
        yield return new WaitForSecondsRealtime(delai);
        if (PlayerHealth.instance == null || !PlayerHealth.instance.EstMort)
        {
            ChoixAmeliorationUI.ProposerTirage(3);
        }
    }

    /// <summary>
    /// Fait monter <paramref name="fadeIn"/> et descendre <paramref name="fadeOut"/>.
    /// Utilise le temps non echelle pour continuer meme en pause.
    /// </summary>
    private IEnumerator Crossfade(AudioSource fadeIn, AudioSource fadeOut)
    {
        if (fadeIn == null && fadeOut == null)
        {
            yield break;
        }

        // Corrige : `startIn` etait lu AVANT que la source entrante soit remise a zero, une
        // ligne plus bas. Il valait donc le volume serialise de la scene — 1 sur les trois
        // musiques — et l'ecriture `fadeIn.volume = 0f` etait aussitot defaite par la premiere
        // frame du fondu : Mathf.Lerp(1f, 1f, t) vaut 1 pour tout t. La piste entrante
        // demarrait a plein volume au lieu de monter, et seul le fondu sortant fonctionnait.
        // La source entrante part donc toujours de zero : c'est la seule lecture possible,
        // puisque son volume vient d'etre remis a zero juste avant.
        float startOut = fadeOut != null ? fadeOut.volume : 0f;

        if (fadeIn != null)
        {
            fadeIn.volume = 0f;
            if (!fadeIn.isPlaying)
            {
                fadeIn.Play();
            }
        }

        if (fadeDuration > 0f)
        {
            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / fadeDuration);
                if (fadeIn != null) fadeIn.volume = t;
                if (fadeOut != null) fadeOut.volume = Mathf.Lerp(startOut, 0f, t);
                yield return null;
            }
        }

        if (fadeIn != null) fadeIn.volume = 1f;
        if (fadeOut != null)
        {
            fadeOut.volume = 0f;
            fadeOut.Stop();
        }
    }
}
