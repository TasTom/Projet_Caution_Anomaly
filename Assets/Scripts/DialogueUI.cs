using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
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
    public TMP_Text nameTextTMP;
    public TMP_Text bodyTextTMP;

    [Tooltip("Image du portrait, a gauche du texte. Le cadre entier est masque quand le " +
             "PNJ n'a pas de portrait : un cadre vide se lirait comme un portrait manquant.")]
    public Image portraitImage;

    [Tooltip("Conteneur du portrait (cadre + image). Masque quand il n'y a pas de portrait.")]
    public GameObject portraitFrame;

    [Tooltip("Texte d'aide affiche en bas de la boite.")]
    public Text hintText;
    public TMP_Text hintTextTMP;

    [Tooltip("Invite affichee quand le joueur peut parler a un personnage.")]
    public Text promptText;
    public TMP_Text promptTextTMP;
    [Tooltip("Conteneur optionnel de l'invite (pilote aussi un bandeau fond + texte).")]
    public GameObject promptRoot;

    [Tooltip("Bandeau de rappel des touches (masque automatiquement pendant un dialogue).")]
    public GameObject rappelTouches;

    [Header("Reglages")]
    [Tooltip("Vitesse d'ecriture du texte, en caracteres par seconde. 0 = instantane.")]
    public float charactersPerSecond = 45f;

    // Ces deux champs etaient des KeyCode. La migration vers l'Input System les passe a Key :
    // c'est l'enum du nouveau backend, et le seul type que Keyboard accepte. ATTENTION — le
    // changement de type ne preserve PAS la valeur serialisee : KeyCode.E vaut 101 et Key 101
    // vaut F8 ; KeyCode.Space vaut 32 et Key 32 vaut R. Les neuf champs de la scene (ce
    // DialogueUI et les sept PNJ) ont donc ete reecrits via le CLI, puis relus pour verification.
    [Tooltip("Touche pour avancer dans le dialogue.")]
    public Key advanceKey = Key.E;

    [Tooltip("Touche pour passer le texte en cours.")]
    public Key skipKey = Key.Space;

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

        if (rappelTouches == null)
        {
            Canvas canvasParent = GetComponentInParent<Canvas>(true);
            Transform racine = canvasParent != null ? canvasParent.transform : transform;
            Transform trouve = racine.Find("Rappel_Touches");
            if (trouve != null) rappelTouches = trouve.gameObject;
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

        // Pendant la pause, l'avancement est gele. Sans cette garde, E faisait defiler la
        // conversation derriere le menu de pause — la boite de dialogue est dessinee
        // AU-DESSUS de lui (enfant d'index 6 contre 4 dans le Canvas) — et le joueur la
        // retrouvait a moitie avancee en reprenant, sans avoir rien vu.
        // Le texte, lui, continue de s'ecrire : TypeLine utilise WaitForSecondsRealtime,
        // c'est un choix assume de l'auteur, on n'y touche pas.
        if (PauseMenu.gameIsPaused)
        {
            return;
        }

        // La touche qui a ouvert le dialogue ne doit pas le faire avancer aussitot :
        // NpcDialogue lit la touche dans le meme Update que nous. On ignore donc
        // toute entree pendant les deux premieres frames.
        if (Time.frameCount <= openedFrame + 1)
        {
            return;
        }

        // Lectures directes du clavier (Input System). TouchesClavier absorbe les deux pieges :
        // clavier absent, et valeur hors bornes — l'indexeur de Keyboard LEVE une exception au
        // lieu de renvoyer null.
        bool passer = TouchesClavier.Enfoncee(skipKey);
        bool avancer = TouchesClavier.Enfoncee(advanceKey);

        // Space passe le texte en cours d'ecriture.
        if (typing && passer)
        {
            FinishTyping();
            return;
        }

        if (avancer || passer)
        {
            Next();
        }
    }

    private void UpdatePrompt()
    {
        bool show = NpcDialogue.ActiveNpc != null && !PauseMenu.gameIsPaused
            && (PlayerHealth.instance == null || !PlayerHealth.instance.EstMort);
        AppliquerInvite(show);

        if (show && NpcDialogue.ActiveNpc != null)
        {
            string invite = "[E] PARLER — " + NpcDialogue.ActiveNpc.npcName;
            if (promptTextTMP != null) promptTextTMP.text = invite;
        }
    }

    /// <summary>
    /// Montre ou masque l'invite « [E] PARLER ». Extrait de <see cref="UpdatePrompt"/> parce que
    /// <see cref="Begin"/> doit aussi pouvoir la masquer : <c>Update</c> n'appelle plus
    /// UpdatePrompt tant qu'un dialogue est ouvert, donc l'invite restait affichee, telle quelle,
    /// par-dessus la boite de dialogue pendant toute la conversation.
    /// </summary>
    private void AppliquerInvite(bool show)
    {
        if (promptRoot != null)
        {
            if (promptRoot.activeSelf != show) promptRoot.SetActive(show);
        }
        else if (promptTextTMP != null)
        {
            if (promptTextTMP.gameObject.activeSelf != show) promptTextTMP.gameObject.SetActive(show);
        }
        else if (promptText != null)
        {
            if (promptText.gameObject.activeSelf != show) promptText.gameObject.SetActive(show);
        }
    }

    /// <summary>
    /// Ouvre une conversation, sans portrait.
    /// </summary>
    /// <param name="speaker">Nom affiche en haut de la boite.</param>
    /// <param name="lines">Lignes de dialogue, affichees une par une.</param>
    public static void Open(string speaker, string[] lines)
    {
        Open(speaker, lines, null);
    }

    /// <summary>
    /// Ouvre une conversation avec le portrait du personnage.
    ///
    /// Sur POURQUOI un portrait est AFFECTE ou non, et pas seulement « present » : les sept PNJ
    /// de la scene n'ont pas tous une tete dessinee, et un cadre affiche avec une image vide
    /// se lit comme un portrait manquant — un defaut d'affichage, pas une absence voulue.
    /// On masque donc le cadre ENTIER quand il n'y a rien a montrer.
    ///
    /// Le portrait est passe EN PARAMETRE et non lu depuis le PNJ : DialogueUI n'a aucune
    /// raison de connaitre NpcDialogue. C'est l'appelant qui sait qui parle, c'est donc a lui
    /// de le dire — et ca permet d'ouvrir une conversation sans PNJ (un panneau, une pancarte,
    /// un monologue) sans detourner un objet existant.
    /// </summary>
    /// <param name="portrait">Portrait a afficher, ou null.</param>
    public static void Open(string speaker, string[] lines, Sprite portrait)
    {
        if (instance == null || lines == null || lines.Length == 0)
        {
            return;
        }

        instance.Begin(speaker, lines, portrait);
    }

    /// <summary>
    /// Ferme la conversation en cours sans passer par le joueur.
    ///
    /// Appele a la mort. Une conversation laissee ouverte garde <see cref="IsOpen"/> a true,
    /// et PlayerMovement, PlayerAttack et OrientationSouris sortent tous en tete tant qu'il
    /// vaut true : un joueur ranime par « Reprendre » — qui ne recharge pas la scene —
    /// resterait vivant mais PARALYSE, sans rien pour le lui signaler, et la boite de
    /// dialogue resterait dessinee par-dessus l'ecran de fin.
    ///
    /// La conversation n'est pas perdue : si le joueur ranime reste a portee du PNJ, l'invite
    /// de dialogue reapparait et E la rouvre depuis le debut.
    /// </summary>
    public static void ForceClose()
    {
        if (instance == null || !IsOpen)
        {
            return;
        }

        instance.Close();
    }

    private void Begin(string speaker, string[] lines, Sprite portrait)
    {
        currentSpeaker = speaker;
        queue.Clear();
        queue.AddRange(lines);

        IsOpen = true;
        openedFrame = Time.frameCount;

        // L'invite et le rappel des touches n'ont plus de raison d'etre : la conversation est ouverte.
        AppliquerInvite(false);
        if (rappelTouches != null) rappelTouches.SetActive(false);

        if (panel != null)
        {
            panel.SetActive(true);
        }

        // Le portrait, avant le nom : si l'image est absente, tout le cadre disparait et le
        // texte reprend la place. On ne laisse jamais un cadre vide.
        if (portraitImage != null)
        {
            portraitImage.sprite = portrait;
            portraitImage.enabled = portrait != null;
        }

        if (portraitFrame != null)
        {
            portraitFrame.SetActive(portrait != null);
        }

        if (nameText != null) nameText.text = speaker;
        if (nameTextTMP != null) nameTextTMP.text = speaker;

        SfxProceduraux.JouerDialogueBip();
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

        if (bodyText != null || bodyTextTMP != null)
        {
            typingRoutine = StartCoroutine(TypeLine(line));
        }
    }

    private void EcrireCorps(string texte)
    {
        if (bodyText != null) bodyText.text = texte;
        if (bodyTextTMP != null) bodyTextTMP.text = texte;
    }

    private IEnumerator TypeLine(string line)
    {
        typing = true;
        EcrireCorps("");

        if (charactersPerSecond <= 0f)
        {
            EcrireCorps(line);
        }
        else
        {
            float delay = 1f / charactersPerSecond;
            for (int i = 0; i < line.Length; i++)
            {
                EcrireCorps(line.Substring(0, i + 1));
                if (i % 5 == 0 && line[i] != ' ')
                {
                    SfxProceduraux.JouerDialogueBip(0.35f);
                }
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

        if (currentLine != null)
        {
            EcrireCorps(currentLine);
        }

        UpdateHint();
    }

    private void UpdateHint()
    {
        string aide = queue.Count > 0 ? "[E] SUIVANT" : "[E] FERMER";
        if (hintText != null) hintText.text = aide;
        if (hintTextTMP != null) hintTextTMP.text = aide;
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

        if (rappelTouches != null)
        {
            rappelTouches.SetActive(true);
        }
    }
}
