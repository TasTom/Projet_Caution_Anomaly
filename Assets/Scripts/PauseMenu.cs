using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class PauseMenu : MonoBehaviour
{
    public static bool gameIsPaused = false;
    public GameObject pauseMenuUI;

    // Update is called once per frame
    void Update()
    {
        // Lecture directe du clavier (Input System). Sans clavier, Echap n'arrive simplement
        // pas : il n'y a rien d'autre a faire dans cet Update, donc pas de sortie en tete.
        Keyboard clavier = Keyboard.current;
        if (clavier != null && clavier.escapeKey.wasPressedThisFrame)
        {
            // Corrige : l'ecran de fin est un etat terminal, rien ne doit s'ouvrir par-dessus.
            // Sans cette garde, Echap sur l'ecran de mort mettait Time.timeScale a 0 et
            // affichait le panneau de pause — plein ecran, raycastTarget a 1 — qui RECOUVRAIT
            // les boutons Rejouer / Reprendre / Menu principal, devenus incliquables. Pire,
            // le « Reprendre » du menu de pause remettait timeScale a 1 avec le joueur
            // toujours mort : l'ecran de fin etait fige ou vivant selon qu'on avait ou non
            // appuye sur Echap.
            if (GameOverManager.instance != null && GameOverManager.instance.EcranDeMortAffiche)
            {
                return;
            }

            if (ChoixAmeliorationUI.EstOuvert)
            {
                return;
            }

            if (CarnetVeilleur.EstOuvert)
            {
                CarnetVeilleur.Instance.Fermer();
                return;
            }

            if (gameIsPaused)
            {
                Resume();
            }
            else
            {
                Paused();
            }
        }
    }

    public void Paused()
    {
        if (pauseMenuUI != null) pauseMenuUI.SetActive(true);
        Time.timeScale = 0f;
        gameIsPaused = true;
        SfxProceduraux.JouerClicUi();
    }

    public void Resume()
    {
        if (pauseMenuUI != null) pauseMenuUI.SetActive(false);
        Time.timeScale = 1f;
        gameIsPaused = false;
        SfxProceduraux.JouerClicUi();
    }

    public void LoadMainMenu()
    {
        if (DontDestroyOnLoadScene.instance != null)
        {
            DontDestroyOnLoadScene.instance.RemoveFromDontDestroyOnLoad();
        }

        DialogueUI.ForceClose();
        EtatRunJoueur.Reinitialiser();
        Resume();
        TransitionScene.ChargerScene("Menu");
    }
}
