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
    
    public float MaxHealth;


    // Start is called before the first frame update
    void Start()
    {
        // Note : ce composant vit sur un prefab d'UI, donc GetComponent<PlayerHealth>()
        // renvoie toujours null (le champ n'est pas utilise dans ce script).
        playerHealth = GetComponent<PlayerHealth>();

        // Corrige : Find + GetComponent sans test -> NullReferenceException des que
        // l'objet "PointDeVie" est renomme, deplace ou remplace par du TextMeshPro.
        if (PointDeVie == null)
        {
            PointDeVie = GameObject.Find("PointDeVie");
        }

        if (PointDeVie != null)
        {
            pdvText = PointDeVie.GetComponent<Text>();
        }
     
        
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
        // Corrige : pdvText et Fill peuvent etre null (objet renomme / TextMeshPro).
        if (pdvText != null)
        {
            pdvText.text = (health+(" / ")+slider.maxValue);
        }

        if (Fill != null && gradient != null)
        {
            Fill.color = gradient.Evaluate(slider.normalizedValue);
        }
    }

    


}


