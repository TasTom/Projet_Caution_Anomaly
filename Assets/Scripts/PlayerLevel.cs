using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Gere l'experience et les niveaux du joueur.
/// L'experience est donnee par les mobs tues (voir MobHealth), ce qui remplit enfin la barre
/// d'experience et le compteur "LV:" du HUD, jusqu'ici decoratifs.
///
/// Chaque niveau augmente les degats d'attaque et la vie maximale, puis soigne le joueur.
/// </summary>
public class PlayerLevel : MonoBehaviour
{
    [Header("Progression")]
    [Tooltip("Niveau au demarrage de la partie.")]
    public int startLevel = 1;

    [Tooltip("Experience necessaire pour passer du niveau 1 au niveau 2.")]
    public int baseXpToLevel = 100;

    [Tooltip("Experience supplementaire exigee a chaque niveau suivant.")]
    public int xpGrowthPerLevel = 50;

    [Header("Recompenses de niveau")]
    [Tooltip("Points de vie maximum gagnes par niveau.")]
    public float healthPerLevel = 20f;

    [Tooltip("Degats d'attaque gagnes par niveau.")]
    public float damagePerLevel = 5f;

    [Tooltip("Soigne completement le joueur a chaque montee de niveau.")]
    public bool healOnLevelUp = true;

    [Header("Interface")]
    [Tooltip("Barre d'experience (enfant XpBar de la barre de vie).")]
    public Slider xpBar;

    [Tooltip("Texte du niveau (legacy).")]
    public Text levelText;
    [Tooltip("Texte du niveau (TextMeshPro, nouveau HUD).")]
    public TMP_Text levelTextTMP;

    public static PlayerLevel instance;

    /// <summary>Niveau actuel du joueur.</summary>
    public int Level { get; private set; }

    /// <summary>Experience accumulee dans le niveau en cours.</summary>
    public int CurrentXp { get; private set; }

    /// <summary>Experience totale necessaire pour atteindre le niveau suivant.</summary>
    public int XpToNextLevel { get; private set; }

    private PlayerHealth health;
    private PlayerAttack attack;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            return;
        }

        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    private void Start()
    {
        health = GetComponent<PlayerHealth>();
        attack = GetComponent<PlayerAttack>();

        if (EtatRunJoueur.EstActif)
        {
            Level = Mathf.Max(1, EtatRunJoueur.Niveau);
            CurrentXp = Mathf.Max(0, EtatRunJoueur.XpCourante);
            XpToNextLevel = XpRequiredFor(Level);
            if (attack != null) attack.DefinirDegatsDeBase(EtatRunJoueur.DegatsAttaque);
        }
        else
        {
            Level = Mathf.Max(1, startLevel);
            CurrentXp = 0;
            XpToNextLevel = XpRequiredFor(Level);
        }

        RefreshUi();
    }

    /// <summary>
    /// Experience necessaire pour passer du niveau indique au suivant.
    /// </summary>
    public int XpRequiredFor(int level)
    {
        return baseXpToLevel + Mathf.Max(0, level - 1) * xpGrowthPerLevel;
    }

    /// <summary>
    /// Ajoute de l'experience et declenche autant de montees de niveau que necessaire.
    /// </summary>
    public void AddXp(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        CurrentXp += amount;

        // Boucle : un gros gain d'experience peut faire monter plusieurs niveaux d'un coup.
        while (CurrentXp >= XpToNextLevel)
        {
            CurrentXp -= XpToNextLevel;
            LevelUp();
        }

        RefreshUi();
    }

    private void LevelUp()
    {
        Level++;
        XpToNextLevel = XpRequiredFor(Level);

        if (attack != null)
        {
            attack.attackDamage += damagePerLevel;
        }

        if (health != null)
        {
            health.AddMaxHealth(healthPerLevel, healOnLevelUp);
        }

        SfxProceduraux.JouerMonteeNiveau();
        MessageDisplay.Show("NIVEAU " + Level, 1.5f);
    }

    private void RefreshUi()
    {
        if (xpBar != null)
        {
            xpBar.maxValue = XpToNextLevel;
            xpBar.value = CurrentXp;
        }

        if (levelText != null)
        {
            levelText.text = Level.ToString();
        }

        if (levelTextTMP != null)
        {
            levelTextTMP.text = "NV. " + Level;
        }
    }
}
