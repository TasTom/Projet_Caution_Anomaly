using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlayerBar : MonoBehaviour
{
    public Slider slider;
    public Gradient gradient;
    public Image Fill;

    public PlayerHealth playerHealth;
    public GameObject PointDeVie;
    public Text pdvText;
    public TMP_Text pdvTextTMP;
    public float MaxHealth;

    void Start()
    {
        if (PointDeVie == null && pdvText == null && pdvTextTMP == null)
        {
            PointDeVie = GameObject.Find("PointDeVie");
        }

        if (PointDeVie != null)
        {
            if (pdvText == null) pdvText = PointDeVie.GetComponent<Text>();
            if (pdvTextTMP == null) pdvTextTMP = PointDeVie.GetComponent<TMP_Text>();
        }

        if (slider != null)
        {
            RafraichirTexte(slider.value);
        }
    }

    public void SetMaxHealth(float health)
    {
        if (slider != null)
        {
            slider.maxValue = health;
            slider.value = health;
        }

        if (Fill != null && gradient != null)
        {
            Fill.color = gradient.Evaluate(1f);
        }

        // Corrige : met a jour le compteur des l'initialisation (avant, il restait fige jusqu'au premier coup).
        RafraichirTexte(health);
    }

    public void SetHealth(float health)
    {
        if (slider != null)
        {
            slider.value = health;
        }

        RafraichirTexte(health);

        if (Fill != null && gradient != null && slider != null)
        {
            Fill.color = gradient.Evaluate(slider.normalizedValue);
        }
    }

    private void RafraichirTexte(float health)
    {
        float max = slider != null ? slider.maxValue : health;
        string txt = Mathf.CeilToInt(health) + " / " + Mathf.CeilToInt(max);
        if (pdvText != null) pdvText.text = txt;
        if (pdvTextTMP != null) pdvTextTMP.text = txt;
    }
}


