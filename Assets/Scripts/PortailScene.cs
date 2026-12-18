using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Zone de passage entre scenes (ex. Tuto -> Village, Village <-> Foret Pourpre).
/// Peut se declencher au franchissement direct ou sur appui de [E] avec bandeau d'invite.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class PortailScene : MonoBehaviour
{
    [Header("Destination")]
    public string sceneDestination = "Village";
    public string pointApparition = "Sud";
    public bool conserverProgression = true;

    [Header("Declenchement")]
    public bool demanderToucheE = true;
    public Key toucheInteraction = Key.E;
    public string libelleDestination = "PARTIR EN EXPEDITION";
    public bool afficherMessageEntreeZone = true;

    private bool joueurPresent;
    private bool dejaDeclenche;

    private void Reset()
    {
        var col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;
    }

    private void Update()
    {
        if (!joueurPresent || dejaDeclenche || TransitionScene.EnTransition) return;
        if (PauseMenu.gameIsPaused || DialogueUI.IsOpen) return;
        if (PlayerHealth.instance != null && PlayerHealth.instance.EstMort) return;

        if (!demanderToucheE || TouchesClavier.Enfoncee(toucheInteraction))
        {
            ActiverPortail();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        joueurPresent = true;

        if (!demanderToucheE)
        {
            ActiverPortail();
        }
        else if (afficherMessageEntreeZone && !string.IsNullOrEmpty(libelleDestination))
        {
            MessageDisplay.Show("[E] " + libelleDestination, 2.2f);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            joueurPresent = false;
        }
    }

    private void ActiverPortail()
    {
        if (dejaDeclenche || string.IsNullOrEmpty(sceneDestination)) return;
        dejaDeclenche = true;
        SfxProceduraux.JouerPortail();
        TransitionScene.ChargerScene(sceneDestination, pointApparition, conserverProgression);
    }
}
