using TMPro;
using UnityEngine.SceneManagement;
using UnityEngine;

public class GameOverManager : MonoBehaviour
{
    public GameObject gameOverUI;

    [Tooltip("Bouton « Reprendre » de l'ecran de mort. Masque quand la reprise en place n'est pas permise.")]
    public GameObject boutonReprise;

    [Tooltip("Autorise la reprise en place : le joueur est ranime la ou il est tombe, sans recharger la scene, et la progression de la partie est conservee. Vrai dans le tuto, ou mourir ne doit pas sanctionner. A passer a faux dans les niveaux, ou mourir doit terminer la course.")]
    public bool repriseAutorisee = true;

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

    /// <summary>
    /// Vrai tant que l'ecran de fin est affiche. Deduit de l'objet lui-meme plutot que tenu
    /// dans un drapeau a part : un drapeau separe finirait par se desynchroniser de
    /// l'affichage reel. Lu par PauseMenu, qui ne doit pas s'ouvrir par-dessus.
    /// </summary>
    public bool EcranDeMortAffiche
    {
        get { return gameOverUI != null && gameOverUI.activeSelf; }
    }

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

            // En expedition (repriseAutorisee == false), la mort declenche le Rappel vers le Bourg
            // (LORE.md §7) : on met a jour le libelle du bouton principal sans casser les bindings.
            if (!repriseAutorisee)
            {
                Transform btnRelancer = gameOverUI.transform.Find("Carte_GameOver/Btn_Go_Relancer");
                if (btnRelancer != null)
                {
                    var tmp = btnRelancer.GetComponentInChildren<TMP_Text>(true);
                    if (tmp != null) tmp.text = "RAPPEL AU BOURG";
                }
                Transform titreGo = gameOverUI.transform.Find("Carte_GameOver/Titre_GameOver");
                if (titreGo != null)
                {
                    var tmpTitre = titreGo.GetComponent<TMP_Text>();
                    if (tmpTitre != null) tmpTitre.text = "LE BOURG TE RAPPELLE";
                }
            }
        }

        // Le bouton « Reprendre » n'a de sens que la ou la reprise en place est permise.
        // On le MASQUE au lieu de le desactiver : un bouton grise laisse croire a une
        // indisponibilite passagere, alors que la reprise est simplement hors sujet ici —
        // le joueur chercherait a comprendre pourquoi il ne peut pas cliquer.
        if (boutonReprise != null)
        {
            boutonReprise.SetActive(repriseAutorisee);
        }

        // Une conversation laissee ouverte garde DialogueUI.IsOpen a true, et le joueur ne
        // peut plus ni bouger, ni attaquer, ni s'orienter tant qu'il vaut true. Sur le chemin
        // « Reprendre », qui ne recharge pas la scene, il se reveillerait vivant mais
        // paralyse — et la boite de dialogue est dessinee PAR-DESSUS l'ecran de fin (c'est un
        // frere posterieur dans le Canvas). La mort interrompt donc la conversation.
        DialogueUI.ForceClose();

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
        if (PlayerHealth.instance != null)
        {
            PlayerHealth.instance.Respawn();
        }

        ResetGlobalState();

        if (gameOverUI != null)
        {
            gameOverUI.SetActive(false);
        }

        // En expedition (reprise interdite), on revient au Bourg via le Rappel (LORE.md §7) :
        // les acquis temporaires de la run s'effacent, mais le Carnet du Veilleur survit.
        if (!repriseAutorisee)
        {
            EtatRunJoueur.DeclencherRappelAuBourg();
            TransitionScene.ChargerScene("Village", "Sud", false);
            return;
        }

        EtatRunJoueur.Reinitialiser();
        TransitionScene.ChargerScene(SceneManager.GetActiveScene().name);
    }

    /// <summary>
    /// Reprend la partie sans recharger la scene : ranime le joueur la ou il est tombe
    /// et referme l'ecran de mort. A la difference de RetryButton, la progression de la
    /// partie en cours (position du joueur, ennemis deja tues) est conservee.
    /// </summary>
    public void ResumeButton()
    {
        // Ceinture et bretelles : le bouton est masque quand la reprise est refusee, mais un
        // appui ne doit pas pouvoir ranimer le joueur pour autant — un bouton mal cible dans
        // une future scene, ou un appel programme, contournerait le masquage.
        if (!repriseAutorisee)
        {
            return;
        }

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
        ResetGlobalState();
        EtatRunJoueur.Reinitialiser();
        TransitionScene.ChargerScene("Menu");
    }

    /// <summary>
    /// Remet a zero l'etat global qui persiste d'une scene a l'autre (pause, echelle de temps,
    /// conversation ouverte).
    /// </summary>
    private static void ResetGlobalState()
    {
        Time.timeScale = 1f;
        PauseMenu.gameIsPaused = false;

        // Corrige : `DialogueUI.IsOpen` est un static, et il survit donc a la scene qui l'a
        // pose. Il n'est remis a false que par DialogueUI.Awake et par Close() ; une scene
        // depourvue de DialogueUI ne fait ni l'un ni l'autre et herit du drapeau tel quel.
        // Appele ici, l'etat est remis a zero sur les trois sorties de l'ecran de mort
        // (Relancer, Reprendre, Menu principal). Sans effet observable aujourd'hui — la mort
        // ferme deja la conversation, et Menu.unity ne contient pas de DialogueUI — mais un
        // drapeau global qui ment sur l'etat d'une scene detruite est exactement le genre de
        // chose qui casse plus tard, loin de sa cause.
        DialogueUI.ForceClose();
    }
    public void QuitButton()
    {
        Application.Quit();
    }

}
