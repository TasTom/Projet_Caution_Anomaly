using UnityEngine;

/// <summary>
/// Pilote les boutons du Menu principal (nouvelle partie / tutoriel, acces direct Village, parametres, quitter).
/// </summary>
public class MainMenu : MonoBehaviour
{
    public string levelToLoad = "Tuto";
    public string villageSceneName = "Village";
    public GameObject settingsWindow;

    void Start()
    {
        Time.timeScale = 1f;
        PauseMenu.gameIsPaused = false;
        DialogueUI.ForceClose();
        if (settingsWindow != null)
        {
            settingsWindow.SetActive(false);
        }
    }

    public void StartGame()
    {
        SfxProceduraux.JouerClicUi();
        EtatRunJoueur.Reinitialiser();
        TransitionScene.ChargerScene(string.IsNullOrEmpty(levelToLoad) ? "Tuto" : levelToLoad);
    }

    public void StartVillage()
    {
        SfxProceduraux.JouerClicUi();
        EtatRunJoueur.Reinitialiser();
        TransitionScene.ChargerScene(string.IsNullOrEmpty(villageSceneName) ? "Village" : villageSceneName, "Sud");
    }

    public void SettingsButton()
    {
        SfxProceduraux.JouerClicUi();
        if (settingsWindow != null) settingsWindow.SetActive(true);
    }

    public void CloseSettingsWindow()
    {
        SfxProceduraux.JouerClicUi();
        if (settingsWindow != null) settingsWindow.SetActive(false);
    }

    public void QuitGame()
    {
        SfxProceduraux.JouerClicUi();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
