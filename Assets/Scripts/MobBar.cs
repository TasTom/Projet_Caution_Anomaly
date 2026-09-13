
using UnityEngine;
using UnityEngine.UI;

public class MobBar : MonoBehaviour
{
    public Slider slider;
    public Gradient gradient;
    public Image Fill;


    public MobHealth mobHealth;

    public GameObject PointDeVie;

    public Text pdvText;

    public float MaxHealth;


    // Start is called before the first frame update
    void Start()
    {
        mobHealth = GetComponent<MobHealth>();
        //PointDeVie = GameObject.Find("PointDeVie");
        //pdvText = PointDeVie.GetComponent<Text>();


    }

    // Update is called once per frame
    void Update()
    {

    }

    public void SetMaxHealth(float health)
    {
        slider.maxValue = health;
        slider.value = health;

        if (Fill != null && gradient != null)
        {
            Fill.color = gradient.Evaluate(1f);
        }

    }

    public void SetHealth(float health)
    {

        slider.value = health;
        if (Fill != null && gradient != null)
        {
            Fill.color = gradient.Evaluate(slider.normalizedValue);
        }
    }




}
