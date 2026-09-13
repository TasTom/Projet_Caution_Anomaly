using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    public string levelToLoad;
    public GameObject settingsWindow;

    void Start()
    {
        settingsWindow.SetActive(false); // Exécuter lors du lancement du programme
    }

    public void StartGame()
    {
        SceneManager.LoadScene(levelToLoad); 
    }

    public void SettingsButton()
    {
       settingsWindow.SetActive(true);
    }

    public void CloseSettingsWindow()
    { 
        settingsWindow.SetActive(false); 
    }
    public void QuitGame()
    {
        Application.Quit();
    } 
}
