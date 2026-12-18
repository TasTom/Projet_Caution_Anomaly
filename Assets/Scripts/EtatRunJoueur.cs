using UnityEngine;

/// <summary>
/// Pont de persistance leger entre les scenes (Tuto -> Village <-> Foret Pourpre).
/// Conserve exactement ce que CLAUDE.md §5 exige : niveau, experience, vie et degats du joueur,
/// sans avoir a trimballer des objets de scene via DontDestroyOnLoadScene qui casseraient les
/// references de HUD ou de camera d'une scene a l'autre.
/// </summary>
public static class EtatRunJoueur
{
    public static bool EstActif { get; private set; }
    public static int Niveau { get; private set; } = 1;
    public static int XpCourante { get; private set; } = 0;
    public static float VieMax { get; private set; } = 100f;
    public static float VieCourante { get; private set; } = 100f;
    public static float DegatsAttaque { get; private set; } = 20f;
    public static string PointApparition { get; set; } = "";
    public static bool TutoTermine { get; set; } = false;

    /// <summary>Capture l'etat actuel du joueur en scene avant un changement de scene.</summary>
    public static void CapturerDepuisScene()
    {
        if (PlayerHealth.instance != null)
        {
            VieMax = Mathf.Max(1f, PlayerHealth.instance.maxHealth);
            VieCourante = Mathf.Clamp(PlayerHealth.instance.currentHealth, 1f, VieMax);
            EstActif = true;
        }

        if (PlayerLevel.instance != null)
        {
            Niveau = Mathf.Max(1, PlayerLevel.instance.Level);
            XpCourante = Mathf.Max(0, PlayerLevel.instance.CurrentXp);
            EstActif = true;

            PlayerAttack atk = PlayerLevel.instance.GetComponent<PlayerAttack>();
            if (atk != null)
            {
                DegatsAttaque = Mathf.Max(1f, atk.attackDamage);
            }
        }
    }

    /// <summary>Remet a zero l'etat de partie (retour au Menu principal ou relance complete).</summary>
    public static void Reinitialiser()
    {
        EstActif = false;
        Niveau = 1;
        XpCourante = 0;
        VieMax = 100f;
        VieCourante = 100f;
        DegatsAttaque = 20f;
        PointApparition = "";
    }
}
