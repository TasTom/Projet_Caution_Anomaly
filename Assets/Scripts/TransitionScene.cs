using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Gestionnaire persistant de transitions en fondu noir entre les scenes.
/// Acte la regle de CLAUDE.md §5 ("La transition camp -> village : fondu noir, le joueur garde
/// niveau, XP et vie"). S'auto-cree au premier appel pour fonctionner depuis n'importe quelle scene.
/// </summary>
public class TransitionScene : MonoBehaviour
{
    public float dureeFondu = 0.42f;

    public static TransitionScene instance;
    public static bool EnTransition { get; private set; }

    private CanvasGroup groupe;

    private static TransitionScene AssurerInstance()
    {
        if (instance != null) return instance;

        var go = new GameObject("TransitionScene_Fondu");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<TransitionScene>();
        instance.ConstruireVoile();
        return instance;
    }

    private void ConstruireVoile()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9999;

        groupe = gameObject.AddComponent<CanvasGroup>();
        groupe.alpha = 0f;
        groupe.blocksRaycasts = false;
        groupe.interactable = false;

        var imgGo = new GameObject("VoileNoir");
        imgGo.transform.SetParent(transform, false);
        var rt = imgGo.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        var img = imgGo.AddComponent<UnityEngine.UI.Image>();
        img.color = new Color(0.05f, 0.04f, 0.07f, 1f);
        img.raycastTarget = false;
    }

    /// <summary>Lance un fondu noir propre, sauvegarde l'etat du joueur si demande, puis charge la scene.</summary>
    public static void ChargerScene(string nomScene, string pointApparition = "", bool conserverProgression = false)
    {
        if (string.IsNullOrEmpty(nomScene) || EnTransition) return;

        if (conserverProgression)
        {
            EtatRunJoueur.CapturerDepuisScene();
        }
        EtatRunJoueur.PointApparition = pointApparition ?? "";

        var inst = AssurerInstance();
        inst.StartCoroutine(inst.SequenceTransition(nomScene));
    }

    private IEnumerator SequenceTransition(string nomScene)
    {
        EnTransition = true;
        DialogueUI.ForceClose();
        PauseMenu.gameIsPaused = false;
        Time.timeScale = 1f;

        if (groupe != null)
        {
            groupe.blocksRaycasts = true;
            yield return Fondu(0f, 1f);
        }

        AsyncOperation op = SceneManager.LoadSceneAsync(nomScene);
        if (op != null)
        {
            while (!op.isDone) yield return null;
        }
        else
        {
            SceneManager.LoadScene(nomScene);
            yield return null;
        }

        // Laisse une frame d'initialisation a la nouvelle scene (SuiviCamera.SnapSurCible, HUD)
        yield return null;

        if (groupe != null)
        {
            yield return Fondu(1f, 0f);
            groupe.blocksRaycasts = false;
        }

        EnTransition = false;
    }

    private IEnumerator Fondu(float de, float vers)
    {
        float t = 0f;
        float d = Mathf.Max(0.05f, dureeFondu);
        while (t < d)
        {
            t += Time.unscaledDeltaTime;
            groupe.alpha = Mathf.Lerp(de, vers, Mathf.Clamp01(t / d));
            yield return null;
        }
        groupe.alpha = vers;
    }
}
