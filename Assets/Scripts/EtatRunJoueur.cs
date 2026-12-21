using System.Collections.Generic;
using Cainos.PixelArtTopDown_Basic;
using UnityEngine;

/// <summary>
/// Pont de persistance de run entre les scenes (Tuto -> Village <-> Foret Pourpre <-> Le Bornage)
/// et support du Rappel (LORE.md §7) :
///  - En cours d'expedition, conserve niveau, XP, vie, degats ET les Marques de Veillee choisies
///    apres chaque boss (degats, cadence, recharge d'esquive, portee, fente, vie max).
///  - Lors d'un Rappel au Bourg (mort en expedition), efface les acquis temporaires de la run
///    tandis que le Carnet du Veilleur (PlayerPrefs) survit integralement.
/// </summary>
public static class EtatRunJoueur
{
    public const string CLE_RAPPELS = "CautionAnomaly_Rappels_v1";

    public static bool EstActif { get; private set; }
    public static int Niveau { get; private set; } = 1;
    public static int XpCourante { get; private set; } = 0;
    public static float VieMax { get; private set; } = 100f;
    public static float VieCourante { get; private set; } = 100f;
    public static float DegatsAttaque { get; private set; } = 20f;
    public static string PointApparition { get; set; } = "";
    public static bool TutoTermine { get; set; } = false;
    public static string MessageArrivee { get; set; } = "";

    // Modificateurs de run (Marques de Veillee choisies apres chaque boss)
    public static float BonusDegats { get; private set; } = 0f;
    public static float MultCadenceAttaque { get; private set; } = 1f;
    public static float MultRechargeEsquive { get; private set; } = 1f;
    public static float MultPorteeEpee { get; private set; } = 1f;
    public static float MultFenteEsquive { get; private set; } = 1f;
    public static float BonusVieMax { get; private set; } = 0f;
    public static readonly List<string> AmeliorationsChoisies = new List<string>();

    /// <summary>Nombre total de Rappels vers le Bourg enregistres sur ce profil.</summary>
    public static int NombreRappels => PlayerPrefs.GetInt(CLE_RAPPELS, 0);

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
                // Stocke les degats hors BonusDegats pour ne jamais cumuler deux fois au chargement.
                DegatsAttaque = Mathf.Max(1f, atk.attackDamage - BonusDegats);
            }
        }
    }

    /// <summary>
    /// Enregistre une Marque de Veillee pour la run courante et l'applique immediatement
    /// au joueur actif en scene.
    /// </summary>
    public static void AjouterAmelioration(string id, string titre)
    {
        if (string.IsNullOrEmpty(id)) return;
        AmeliorationsChoisies.Add(titre);
        EstActif = true;

        float soinImmediat = 0f;
        switch (id)
        {
            case "lame_reprise":
                BonusDegats += 8f;
                break;
            case "cadence_guet":
                MultCadenceAttaque = Mathf.Max(0.55f, MultCadenceAttaque * 0.82f);
                break;
            case "pas_ombre":
                MultRechargeEsquive = Mathf.Max(0.45f, MultRechargeEsquive * 0.78f);
                break;
            case "pointe_fente":
                MultFenteEsquive += 0.35f;
                break;
            case "allonge_sentier":
                MultPorteeEpee = Mathf.Min(1.75f, MultPorteeEpee * 1.22f);
                break;
            case "souffle_verne":
                BonusVieMax += 30f;
                soinImmediat = 999f;
                break;
        }

        AppliquerSurJoueurActuel(soinImmediat);
    }

    /// <summary>
    /// Applique de maniere idempotente tous les modificateurs de run sur les composants
    /// du joueur present dans la scene courante.
    /// </summary>
    public static void AppliquerSurJoueurActuel(float soinImmediat = 0f)
    {
        if (PlayerHealth.instance != null)
        {
            var ph = PlayerHealth.instance;
            float baseMax = ph.VieMaxDeBase;
            float nouveauMax = Mathf.Max(baseMax, (EstActif ? Mathf.Max(baseMax, VieMax) : baseMax)) + (soinImmediat > 0f ? 30f : 0f);
            if (soinImmediat > 0f)
            {
                ph.AddMaxHealth(30f, true);
                VieMax = ph.maxHealth;
                VieCourante = ph.currentHealth;
            }
        }

        if (PlayerMovement.instance != null)
        {
            PlayerMovement.instance.AppliquerModificateursRun();
        }

        var atk = Object.FindAnyObjectByType<PlayerAttack>();
        if (atk != null)
        {
            atk.AppliquerModificateursRun();
        }
    }

    /// <summary>
    /// Declenche le Rappel vers le Bourg (mort en expedition) :
    ///  - incremente le compteur persistant de Rappels ;
    ///  - reinitialise les acquis temporaires de la run (PV, XP non ecrite, Marques de Veillee) ;
    ///  - preserve integralement le Carnet du Veilleur (PlayerPrefs).
    /// </summary>
    public static void DeclencherRappelAuBourg()
    {
        int n = NombreRappels + 1;
        PlayerPrefs.SetInt(CLE_RAPPELS, n);
        PlayerPrefs.Save();

        Reinitialiser();
        PointApparition = "Sud";
        MessageArrivee = "LE BOURG TE RAPPELLE — TON CARNET DEMEURE";
    }

    /// <summary>Remet a zero l'etat de run (retour au Menu principal, Rappel ou relance complete).</summary>
    public static void Reinitialiser()
    {
        EstActif = false;
        Niveau = 1;
        XpCourante = 0;
        VieMax = 100f;
        VieCourante = 100f;
        DegatsAttaque = 20f;
        PointApparition = "";
        BonusDegats = 0f;
        MultCadenceAttaque = 1f;
        MultRechargeEsquive = 1f;
        MultPorteeEpee = 1f;
        MultFenteEsquive = 1f;
        BonusVieMax = 0f;
        AmeliorationsChoisies.Clear();
    }
}
