using UnityEngine.SceneManagement;
using UnityEngine;

public class GameOverManager : MonoBehaviour
{
    public GameObject gameOverUI;

    [Tooltip("Elements du HUD masques pendant l'ecran de mort (barre de vie, compteur de points de vie).")]
    public GameObject[] hideOnDeath;
    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public static GameOverManager instance;

    private void Awake()
    {
        if (instance != null)
        {
            return;
        }
        instance = this;
    }



    public void OnPlayerDeath()
    {
        // Corrige : les singletons pouvaient etre null (ordre d'initialisation non garanti).
        if (CurrentSceneManager.instance != null
            && CurrentSceneManager.instance.isPlayerPresentByDefault
            && DontDestroyOnLoadScene.instance != null)
        {
            DontDestroyOnLoadScene.instance.RemoveFromDontDestroyOnLoad();
        }

        if (gameOverUI != null)
        {
            gameOverUI.SetActive(true);
        }

        // Le HUD de jeu n'a plus de sens une fois mort : on le masque pour laisser
        // toute la place a l'ecran de fin.
        SetHudVisible(false);
    }

    /// <summary>
    /// Affiche ou masque les elements de HUD listes dans hideOnDeath.
    /// </summary>
    private void SetHudVisible(bool visible)
    {
        if (hideOnDeath == null)
        {
            return;
        }

        foreach (var element in hideOnDeath)
        {
            if (element != null)
            {
                element.SetActive(visible);
            }
        }
    }

    public void RetryButton()
    {
        // Corrige : l'ordre d'origine (LoadScene puis Respawn) appliquait le soin a une
        // instance detruite par le rechargement. On soigne d'abord (utile si le joueur
        // survit via DontDestroyOnLoadScene), puis on remet l'etat global a zero et on recharge.
        if (PlayerHealth.instance != null)
        {
            PlayerHealth.instance.Respawn();
        }

        ResetGlobalState();

        if (gameOverUI != null)
        {
            gameOverUI.SetActive(false);
        }

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    /// <summary>
    /// Reprend la partie sans recharger la scene : ranime le joueur la ou il est tombe
    /// et referme l'ecran de mort. A la difference de RetryButton, la progression de la
    /// partie en cours (position du joueur, ennemis deja tues) est conservee.
    /// </summary>
    public void ResumeButton()
    {
        if (PlayerHealth.instance != null)
        {
            PlayerHealth.instance.Respawn();
        }

        ResetGlobalState();
        SetHudVisible(true);

        if (gameOverUI != null)
        {
            gameOverUI.SetActive(false);
        }
    }

    public void MainMenuButton()
    {
        // Corrige : Time.timeScale et gameIsPaused survivent au changement de scene.
        // Sans cette remise a zero, quitter en pause figeait le menu principal.
        ResetGlobalState();
        SceneManager.LoadScene("Menu");
    }

    /// <summary>
    /// Remet a zero l'etat global qui persiste d'une scene a l'autre (pause + echelle de temps).
    /// </summary>
    private static void ResetGlobalState()
    {
        Time.timeScale = 1f;
        PauseMenu.gameIsPaused = false;
    }
    public void QuitButton()
    {
        Application.Quit();
    }

}
