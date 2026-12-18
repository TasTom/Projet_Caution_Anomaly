using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Affiche des messages courts au centre de l'ecran : avertissement d'entree de zone,
/// approche de la source de l'anomalie, fin de partie.
///
/// Appeler <see cref="Show"/> depuis n'importe quel script. Le message apparait en fondu,
/// reste affiche, puis disparait en fondu. Utilise le temps non echelle : les messages
/// restent lisibles meme si le jeu est en pause.
/// </summary>
public class MessageDisplay : MonoBehaviour
{
    [Header("Affichage")]
    [Tooltip("Texte legacy utilise pour afficher les messages (Tuto).")]
    public Text messageText;
    [Tooltip("Texte TextMeshPro utilise dans le nouveau HUD.")]
    public TMP_Text messageTextTMP;
    [Tooltip("CanvasGroup optionnel du bandeau complet pour fondre fond + texte d'un bloc.")]
    public CanvasGroup fondGroupe;

    [Tooltip("Duree du fondu d'apparition et de disparition, en secondes.")]
    public float fadeDuration = 0.5f;

    [Header("Messages automatiques")]
    [Tooltip("Message affiche au lancement de la scene. Vide = aucun message.")]
    [TextArea]
    public string introMessage = "";

    [Tooltip("Duree d'affichage du message d'introduction, en secondes.")]
    public float introDuration = 3f;

    public static MessageDisplay instance;

    private Coroutine routine;

    // File d'attente : si plusieurs messages arrivent en meme temps (deux zones de
    // consigne franchies coup sur coup), ils s'affichent l'un apres l'autre au lieu
    // de se remplacer.
    private readonly System.Collections.Generic.Queue<string> fileTexte =
        new System.Collections.Generic.Queue<string>();
    private readonly System.Collections.Generic.Queue<float> fileDuree =
        new System.Collections.Generic.Queue<float>();

    /// <summary>Vrai pendant qu'un message ou la file est en cours.</summary>
    public static bool IsBusy
    {
        get { return instance != null && instance.routine != null; }
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            return;
        }

        instance = this;

        if (messageText != null || messageTextTMP != null || fondGroupe != null)
        {
            SetAlpha(0f);
        }
    }

    private void Start()
    {
        if (!string.IsNullOrEmpty(introMessage))
        {
            Show(introMessage, introDuration);
        }
    }

    /// <summary>
    /// Affiche un message. S'il y en a deja un a l'ecran, celui-ci est mis en attente
    /// et s'affichera a la suite.
    /// </summary>
    /// <param name="message">Texte a afficher.</param>
    /// <param name="holdDuration">Duree d'affichage hors fondus, en secondes.</param>
    public static void Show(string message, float holdDuration = 3f)
    {
        if (instance == null || string.IsNullOrEmpty(message))
        {
            return;
        }

        instance.Enqueue(message, holdDuration);
    }

    private void Enqueue(string message, float holdDuration)
    {
        // Eviter de repeter le meme message deux fois de suite.
        if (routine != null && fileTexte.Count > 0 && fileTexte.Peek() == message)
        {
            return;
        }

        fileTexte.Enqueue(message);
        fileDuree.Enqueue(holdDuration);

        if (routine == null)
        {
            routine = StartCoroutine(Pump());
        }
    }

    /// <summary>
    /// Depile les messages un par un, dans l'ordre d'arrivee.
    /// </summary>
    private System.Collections.IEnumerator Pump()
    {
        while (fileTexte.Count > 0)
        {
            string texte = fileTexte.Dequeue();
            float duree = fileDuree.Dequeue();
            yield return Sequence(texte, duree);
        }

        routine = null;
    }

    private System.Collections.IEnumerator Sequence(string message, float holdDuration)
    {
        if (messageText != null) messageText.text = message;
        if (messageTextTMP != null) messageTextTMP.text = message;

        yield return Fade(0f, 1f);
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, holdDuration));
        yield return Fade(1f, 0f);
        // Corrige : ne plus remettre routine = null ici ! C'est Pump() qui le fait une fois la file vide,
        // sinon un message mis en file pendant un affichage lançait un second Pump() concurrent.
    }

    private IEnumerator Fade(float from, float to)
    {
        if (fadeDuration <= 0f)
        {
            SetAlpha(to);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            SetAlpha(Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / fadeDuration)));
            yield return null;
        }

        SetAlpha(to);
    }

    private void SetAlpha(float alpha)
    {
        if (fondGroupe != null)
        {
            fondGroupe.alpha = alpha;
            return;
        }

        if (messageText != null)
        {
            Color color = messageText.color;
            messageText.color = new Color(color.r, color.g, color.b, alpha);
        }
        if (messageTextTMP != null)
        {
            Color color = messageTextTMP.color;
            messageTextTMP.color = new Color(color.r, color.g, color.b, alpha);
        }
    }
}
