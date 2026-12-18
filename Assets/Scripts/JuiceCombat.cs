using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Retour de combat (game feel) centralise : s'abonne aux evenements MobHealth.MobTouche,
/// MobHealth.MobVaincu et PlayerHealth.Damaged pour declencher hitstop court, flash blanc sur
/// les ennemis, micro-secousse camera, nombres de degats flottants et SFX d'impact.
/// </summary>
public class JuiceCombat : MonoBehaviour
{
    public float dureeHitstop = 0.032f;
    public float intensiteSecousseCoup = 0.14f;
    public float intensiteSecousseJoueur = 0.26f;

    private bool hitstopEnCours;
    private PlayerHealth phAbonne;

    private void OnEnable()
    {
        MobHealth.MobTouche += SurMobTouche;
        MobHealth.MobVaincu += SurMobVaincu;
        AbonnerJoueur();
    }

    private void OnDisable()
    {
        MobHealth.MobTouche -= SurMobTouche;
        MobHealth.MobVaincu -= SurMobVaincu;
        if (phAbonne != null)
        {
            phAbonne.Damaged -= SurJoueurTouche;
            phAbonne = null;
        }
    }

    private void Update()
    {
        if (phAbonne == null && PlayerHealth.instance != null)
        {
            AbonnerJoueur();
        }
    }

    private void AbonnerJoueur()
    {
        if (PlayerHealth.instance != null && phAbonne != PlayerHealth.instance)
        {
            if (phAbonne != null) phAbonne.Damaged -= SurJoueurTouche;
            phAbonne = PlayerHealth.instance;
            phAbonne.Damaged += SurJoueurTouche;
        }
    }

    private void SurMobTouche(MobHealth mob, float degats)
    {
        if (mob == null) return;
        SfxProceduraux.JouerImpactMob();

        if (SuiviCamera.instance != null)
        {
            SuiviCamera.instance.Secouer(intensiteSecousseCoup, 0.11f);
        }

        StartCoroutine(FlashBlancMob(mob));
        AfficherNombreDegats(mob.transform.position + Vector3.up * 0.9f, Mathf.RoundToInt(degats), degats >= 30f);

        if (!hitstopEnCours && !PauseMenu.gameIsPaused)
        {
            StartCoroutine(MicroHitstop(dureeHitstop));
        }
    }

    private void SurMobVaincu(MobHealth mob)
    {
        SfxProceduraux.JouerMortMob();
        if (SuiviCamera.instance != null)
        {
            SuiviCamera.instance.Secouer(intensiteSecousseCoup * 1.4f, 0.15f);
        }
    }

    private void SurJoueurTouche()
    {
        if (SuiviCamera.instance != null)
        {
            SuiviCamera.instance.Secouer(intensiteSecousseJoueur, 0.16f);
        }
    }

    private IEnumerator MicroHitstop(float duree)
    {
        hitstopEnCours = true;
        Time.timeScale = 0.06f;
        yield return new WaitForSecondsRealtime(duree);
        if (!PauseMenu.gameIsPaused)
        {
            Time.timeScale = 1f;
        }
        hitstopEnCours = false;
    }

    private IEnumerator FlashBlancMob(MobHealth mob)
    {
        var sr = mob.GetComponent<SpriteRenderer>();
        if (sr == null) yield break;
        Color origine = sr.color;
        sr.color = new Color(1f, 0.95f, 0.78f, 1f);
        yield return new WaitForSecondsRealtime(0.085f);
        if (sr != null && !mob.EstMort)
        {
            sr.color = origine;
        }
        else if (sr != null && mob.EstMort)
        {
            sr.color = new Color(0.55f, 0.50f, 0.62f, 0.75f);
        }
    }

    /// <summary>Affiche un nombre de degats flottant lisible (blanc normal, or gros coup) au-dessus du point d'impact.</summary>
    private void AfficherNombreDegats(Vector3 posMonde, int valeur, bool grosCoup)
    {
        var go = new GameObject("Degat_" + valeur);
        go.transform.position = posMonde + new Vector3(Random.Range(-0.25f, 0.25f), 0f, 0f);
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = valeur.ToString();
        tmp.fontSize = grosCoup ? 5.2f : 4.0f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = grosCoup ? new Color(1f, 0.86f, 0.25f, 1f) : new Color(1f, 0.97f, 0.90f, 1f);
        tmp.outlineWidth = 0.28f;
        tmp.outlineColor = new Color32(28, 18, 36, 255);
        tmp.sortingLayerID = SortingLayer.NameToID("Props");
        tmp.sortingOrder = 120;

        StartCoroutine(AnimerNombre(go, tmp));
    }

    private IEnumerator AnimerNombre(GameObject go, TextMeshPro tmp)
    {
        float t = 0f;
        const float duree = 0.65f;
        Vector3 depart = go.transform.position;
        Color c0 = tmp.color;
        while (t < duree && go != null)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / duree);
            go.transform.position = depart + Vector3.up * (u * 1.15f);
            float sc = u < 0.2f ? Mathf.Lerp(0.75f, 1.2f, u / 0.2f) : Mathf.Lerp(1.2f, 0.92f, (u - 0.2f) / 0.8f);
            go.transform.localScale = Vector3.one * sc;
            tmp.color = new Color(c0.r, c0.g, c0.b, 1f - Mathf.Pow(u, 2.2f));
            yield return null;
        }
        if (go != null) Destroy(go);
    }
}
