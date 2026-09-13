using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Boite de dialogue du jeu. Affiche un nom et des lignes de texte, une a la fois.
/// Le joueur avance avec la touche d'interaction (E), ferme a la fin.
///
/// Pendant l'ouverture, <see cref="IsOpen"/> vaut true : le deplacement et l'attaque
/// du joueur sont bloques (voir PlayerMovement et PlayerAttack).
/// </summary>
public class DialogueUI : MonoBehaviour
{
    [Header("Elements d'interface")]
    public GameObject panel;
    public Text nameText;
    public Text bodyText;

    [Tooltip("Texte d'aide affiche en bas de la boite.")]
    public Text hintText;

    [Tooltip("Invite affichee quand le joueur peut parler a un personnage.")]
    public Text promptText;

    [Header("Reglages")]
    [Tooltip("Vitesse d'ecriture du texte, en caracteres par seconde. 0 = instantane.")]
    public float charactersPerSecond = 45f;

    [Tooltip("Touche pour avancer dans le dialogue.")]
    public KeyCode advanceKey = KeyCode.E;

    [Tooltip("Touche pour passer le texte en cours.")]
    public KeyCode skipKey = KeyCode.Space;

    /// <summary>Vrai quand une conversation est en cours.</summary>
    public static bool IsOpen { get; private set; }

    public static DialogueUI instance;

    private readonly List<string> queue = new List<string>();
    private string currentSpeaker;
    private string currentLine;
    private bool typing;
    private int openedFrame;
    private Coroutine typingRoutine;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            return;
        }

        instance = this;
        IsOpen = false;

        if (panel != null)
        {
            panel.SetActive(false);
        }
    }

    private void Update()
    {
        if (!IsOpen)
        {
            // Invite de dialogue : visible quand le joueur est a portee d'un personnage.
            UpdatePrompt();
            return;
        }

        // La touche qui a ouvert le dialogue ne doit pas le faire avancer aussitot :
        // NpcDialogue lit la touche dans le meme Update que nous. On ignore donc
        // toute entree pendant les deux premieres frames.
        if (Time.frameCount <= openedFrame + 1)
        {
            return;
        }

        // Space passe le texte en cours d'ecriture.
        if (typing && Input.GetKeyDown(skipKey))
        {
            FinishTyping();
            return;
        }

        if (Input.GetKeyDown(advanceKey) || Input.GetKeyDown(skipKey))
        {
            Next();
        }
    }

    private void UpdatePrompt()
    {
        if (promptText == null)
        {
            return;
        }

        bool show = NpcDialogue.ActiveNpc != null;
        if (promptText.gameObject.activeSelf != show)
        {
            promptText.gameObject.SetActive(show);
        }
    }

    /// <summary>
    /// Ouvre une conversation.
    /// </summary>
    /// <param name="speaker">Nom affiche en haut de la boite.</param>
    /// <param name="lines">Lignes de dialogue, affichees une par une.</param>
    public static void Open(string speaker, string[] lines)
    {
        if (instance == null || lines == null || lines.Length == 0)
        {
            return;
        }

        instance.Begin(speaker, lines);
    }

    private void Begin(string speaker, string[] lines)
    {
        currentSpeaker = speaker;
        queue.Clear();
        queue.AddRange(lines);

        IsOpen = true;
        openedFrame = Time.frameCount;

        if (panel != null)
        {
            panel.SetActive(true);
        }

        if (nameText != null)
        {
            nameText.text = speaker;
        }

        ShowNextLine();
    }

    private void Next()
    {
        // Une ligne en cours d'ecriture : on la termine d'abord.
        if (typing)
        {
            FinishTyping();
            return;
        }

        if (queue.Count == 0)
        {
            Close();
            return;
        }

        ShowNextLine();
    }

    private void ShowNextLine()
    {
        if (queue.Count == 0)
        {
            Close();
            return;
        }

        string line = queue[0];
        queue.RemoveAt(0);
        currentLine = line;

        if (typingRoutine != null)
        {
            StopCoroutine(typingRoutine);
        }

        if (bodyText != null)
        {
            typingRoutine = StartCoroutine(TypeLine(line));
        }
    }

    private IEnumerator TypeLine(string line)
    {
        typing = true;
        bodyText.text = "";

        if (charactersPerSecond <= 0f)
        {
            bodyText.text = line;
        }
        else
        {
            float delay = 1f / charactersPerSecond;
            for (int i = 0; i < line.Length; i++)
            {
                bodyText.text = line.Substring(0, i + 1);
                // Temps non echelle : le texte defile meme en pause.
                yield return new WaitForSecondsRealtime(delay);
            }
        }

        typing = false;
        UpdateHint();
    }

    private void FinishTyping()
    {
        if (typingRoutine != null)
        {
            StopCoroutine(typingRoutine);
            typingRoutine = null;
        }

        typing = false;

        // On affiche la ligne complete : le texte n'est plus ecrit caractere par caractere.
        if (bodyText != null && currentLine != null)
        {
            bodyText.text = currentLine;
        }

        UpdateHint();
    }

    private void UpdateHint()
    {
        if (hintText == null)
        {
            return;
        }

        hintText.text = queue.Count > 0 ? "[E] SUIVANT" : "[E] FERMER";
    }

    private void Close()
    {
        if (typingRoutine != null)
        {
            StopCoroutine(typingRoutine);
            typingRoutine = null;
        }

        typing = false;
        queue.Clear();
        IsOpen = false;

        if (panel != null)
        {
            panel.SetActive(false);
        }
    }
}
