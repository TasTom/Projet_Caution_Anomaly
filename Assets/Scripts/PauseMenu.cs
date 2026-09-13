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
        pauseMenuUI.SetActive(true);
        Time.timeScale = 0f;
        gameIsPaused = true;
    }

    public void Resume()
    {
        pauseMenuUI.SetActive(false);
        Time.timeScale = 1f;
        gameIsPaused = false;
    }

    public void LoadMainMenu()
    {
        // Corrige : c'etait la SEULE dereference de singleton du projet sans test de null —
        // GameOverManager fait le meme appel avec une double garde. Elle n'est pas atteignable
        // aujourd'hui, PauseMenu et DontDestroyOnLoadScene partageant le meme GameObject dans
        // les scenes actuelles, mais une NullReferenceException ici laisserait le bouton sans
        // effet ET Time.timeScale a 0, un etat qui se propage a la scene suivante.
        if (DontDestroyOnLoadScene.instance != null)
        {
            DontDestroyOnLoadScene.instance.RemoveFromDontDestroyOnLoad();
        }

        // Corrige : c'est le SEUL chemin qui laissait reellement `DialogueUI.IsOpen` a true en
        // quittant la scene. Echap n'est pas bloque pendant une conversation — la garde de
        // DialogueUI.Update ne coupe que E et Espace — donc « Echap puis Menu principal »
        // detruisait un DialogueUI ouvert sans jamais passer par Close(). Le drapeau lui
        // survit : il n'est remis a false que par DialogueUI.Awake, or la scene Menu n'en
        // contient aucun. Sans effet visible aujourd'hui, mais c'est un etat global qui
        // affirme qu'une conversation est en cours dans une scene qui n'existe plus.
        DialogueUI.ForceClose();

        Resume();
        SceneManager.LoadScene("Menu");
    }
}
