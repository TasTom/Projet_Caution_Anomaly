using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Personnage non joueur avec qui le joueur peut parler.
///
/// Quand le joueur entre dans le rayon d'interaction, une invite "[E] PARLER" apparait.
/// Appuyer sur E ouvre la boite de dialogue (voir DialogueUI).
///
/// Le PNJ peut aussi afficher un message automatique la premiere fois qu'on l'approche,
/// utile pour un tutoriel ou le joueur ne pense pas forcement a appuyer sur E.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class NpcDialogue : MonoBehaviour
{
    [Header("Identite")]
    [Tooltip("Nom affiche en haut de la boite de dialogue.")]
    public string npcName = "VILLAGEOIS";

    [Tooltip("Lignes de dialogue, affichees une par une.")]
    [TextArea(2, 6)]
    public string[] lines;

    [Tooltip("Portrait affiche dans la boite de dialogue. Laisse vide, le cadre du portrait " +
             "disparait et le texte reprend toute la largeur.")]
    public Sprite portrait;

    [Header("Interaction")]
    [Tooltip("Distance a laquelle le joueur peut parler au PNJ.")]
    public float interactionRadius = 2.5f;

    // Etait un KeyCode : voir le commentaire de DialogueUI.advanceKey. KeyCode.E (101) relu
    // comme Key vaut F8 — la valeur serialisee a donc ete reecrite via le CLI sur les 7 PNJ.
    [Tooltip("Touche pour parler.")]
    public Key talkKey = Key.E;

    [Tooltip("Affiche automatiquement le dialogue la premiere fois que le joueur approche.")]
    public bool autoStart = false;

    [Header("Habillage")]
    [Tooltip("Objet contenant l'invite '[E] PARLER'. Cree automatiquement si vide.")]
    public GameObject promptObject;

    /// <summary>Vrai quand une conversation est en cours.</summary>
    public static NpcDialogue ActiveNpc { get; private set; }

    private bool playerInRange;
    private bool hasAutoStarted;

    private void Reset()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
        {
            col.isTrigger = true;
        }
    }

    private void Update()
    {
        // Pendant la pause, aucune entree n'est lue : le jeu est fige, la conversation ne doit
        // pas s'ouvrir par-dessus le menu de pause. L'invite est masquee pour la meme raison —
        // elle serait dessinee derriere le panneau plein ecran, donc visible sans etre utile.
        if (PauseMenu.gameIsPaused)
        {
            SetPromptVisible(false);
            return;
        }

        if (DialogueUI.IsOpen)
        {
            // Un dialogue est en cours : plus d'invite et on n'ecoute pas la touche.
            SetPromptVisible(false);
            return;
        }

        SetPromptVisible(playerInRange);

        if (playerInRange && TouchesClavier.Enfoncee(talkKey))
        {
            Talk();
        }
    }

    private void OnDisable()
    {
        if (ActiveNpc == this)
        {
            ActiveNpc = null;
        }
    }

    /// <summary>
    /// Ouvre la conversation avec ce PNJ.
    /// </summary>
    public void Talk()
    {
        if (lines == null || lines.Length == 0)
        {
            return;
        }

        DialogueUI.Open(npcName, lines, portrait);
    }

    private void OnTriggerEnter2D(Collider2D collider)
    {
        if (!collider.CompareTag("Player"))
        {
            return;
        }

        playerInRange = true;
        ActiveNpc = this;

        if (autoStart && !hasAutoStarted && !DialogueUI.IsOpen)
        {
            hasAutoStarted = true;
            Talk();
        }
    }

    private void OnTriggerExit2D(Collider2D collider)
    {
        if (collider.CompareTag("Player"))
        {
            playerInRange = false;

            if (ActiveNpc == this)
            {
                ActiveNpc = null;
            }
        }
    }

    private void SetPromptVisible(bool visible)
    {
        if (promptObject != null && promptObject.activeSelf != visible)
        {
            promptObject.SetActive(visible);
        }
    }
}
