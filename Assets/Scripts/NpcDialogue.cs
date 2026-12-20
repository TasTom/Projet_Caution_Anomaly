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

    [Tooltip("Identifiant d'entree du Carnet du Veilleur debloquee en lisant ce PNJ ou cette plaque.")]
    public string entreeCarnet = "";

    /// <summary>PNJ le plus proche a portee d'interaction, ou null.</summary>
    public static NpcDialogue ActiveNpc { get; private set; }

    // Ensemble des PNJ dont le trigger touche actuellement le joueur : evite que deux PNJ
    // proches (ex. Enfant et Chien a 0,85 u dans le Village) s'ecrasent mutuellement ou que
    // la sortie d'un seul efface ActiveNpc alors que l'autre est encore a portee.
    private static readonly System.Collections.Generic.HashSet<NpcDialogue> aPortee =
        new System.Collections.Generic.HashSet<NpcDialogue>();

    private bool playerInRange;
    private bool hasAutoStarted;
    private Transform joueurTransform;

    private void Start()
    {
        CircleCollider2D cercle = GetComponent<CircleCollider2D>();
        if (cercle != null && cercle.isTrigger && interactionRadius > 0f)
        {
            cercle.radius = interactionRadius;
        }
    }

    private static void ActualiserPnjActif(Transform refJoueur)
    {
        aPortee.RemoveWhere(n => n == null || !n.isActiveAndEnabled);
        if (aPortee.Count == 0)
        {
            ActiveNpc = null;
            return;
        }

        if (refJoueur == null)
        {
            foreach (var n in aPortee) { ActiveNpc = n; return; }
        }

        NpcDialogue meilleur = null;
        float distMin = float.MaxValue;
        Vector2 posJ = refJoueur.position;
        foreach (var n in aPortee)
        {
            float d = ((Vector2)n.transform.position - posJ).sqrMagnitude;
            if (d < distMin)
            {
                distMin = d;
                meilleur = n;
            }
        }
        ActiveNpc = meilleur;
    }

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
        if (PauseMenu.gameIsPaused || (PlayerHealth.instance != null && PlayerHealth.instance.EstMort))
        {
            SetPromptVisible(false);
            return;
        }

        if (DialogueUI.IsOpen)
        {
            SetPromptVisible(false);
            return;
        }

        if (playerInRange)
        {
            ActualiserPnjActif(joueurTransform);
        }

        bool estCibleActive = playerInRange && ActiveNpc == this;
        SetPromptVisible(estCibleActive);

        if (estCibleActive && TouchesClavier.Enfoncee(talkKey))
        {
            Talk();
        }
    }

    private void OnDisable()
    {
        playerInRange = false;
        aPortee.Remove(this);
        if (ActiveNpc == this)
        {
            ActualiserPnjActif(joueurTransform);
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
        if (!string.IsNullOrEmpty(entreeCarnet))
        {
            CarnetVeilleur.Debloquer(entreeCarnet);
        }
    }

    private void OnTriggerEnter2D(Collider2D collider)
    {
        if (!collider.CompareTag("Player"))
        {
            return;
        }

        playerInRange = true;
        joueurTransform = collider.transform;
        aPortee.Add(this);
        ActualiserPnjActif(joueurTransform);

        if (autoStart && !hasAutoStarted && !DialogueUI.IsOpen && ActiveNpc == this)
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
            aPortee.Remove(this);
            ActualiserPnjActif(collider.transform);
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
