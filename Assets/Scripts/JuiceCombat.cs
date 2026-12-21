using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Retour de combat (game feel) centralise : s'abonne aux evenements MobHealth.MobTouche,
/// MobHealth.MobVaincu et PlayerHealth.Damaged pour declencher hitstop court, flash blanc sur
/// les ennemis, etincelles, eclatement a la mort, micro-secousse camera, nombres de degats
/// flottants et SFX d'impact. Il fete aussi la montee de niveau.
/// </summary>
public class JuiceCombat : MonoBehaviour
{
    public float dureeHitstop = 0.032f;
    public float intensiteSecousseCoup = 0.14f;
    public float intensiteSecousseJoueur = 0.26f;
    public Shader shaderEclat;

    private Material eclat;
    private readonly System.Collections.Generic.Dictionary<SpriteRenderer, Material> enFlash =
        new System.Collections.Generic.Dictionary<SpriteRenderer, Material>();
    private int niveauVu;
    private bool hitstopEnCours;
    private PlayerHealth phAbonne;

    private void OnEnable()
    {
        MobHealth.MobTouche += SurMobTouche;
        MobHealth.MobEtatTexte += SurMobEtatTexte;
        MobHealth.MobVaincu += SurMobVaincu;
        AbonnerJoueur();
    }

    private void OnDisable()
    {
        MobHealth.MobTouche -= SurMobTouche;
        MobHealth.MobEtatTexte -= SurMobEtatTexte;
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

        var progression = PlayerLevel.instance;
        if (progression == null) return;
        if (niveauVu > 0 && progression.Level > niveauVu) Gerbe(progression.transform.position + Vector3.up * 0.6f,
            24, 4.5f, 0.7f, new Color(1f, 0.95f, 0.55f, 1f), new Color(1f, 0.65f, 0.15f, 0f), 3, 3f);
        niveauVu = progression.Level;
    }

    // Une poignee d'eclats qui partent du point dans toutes les directions.
    private static void Gerbe(Vector3 point, int nombre, float force, float duree, Color debut, Color fin, int taille, float gravite)
    {
        var images = new[] { Eclats.Disque(taille), Eclats.Disque(Mathf.Max(1, taille - 1)), Eclats.Disque(1) };
        for (int i = 0; i < nombre; i++)
        {
            Vector2 elan = Random.insideUnitCircle.normalized * force * Random.Range(0.45f, 1f);
            Eclats.Lancer(images, point, elan, duree * Random.Range(0.7f, 1.2f), debut, fin, "Shadow", 29600,
                gravite, 3f);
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
        var corps = mob.GetComponent<SpriteRenderer>();
        Gerbe(corps != null ? corps.bounds.center : mob.transform.position, degats >= 30f ? 14 : 9, 6f, 0.22f,
            Color.white, new Color(1f, 0.75f, 0.25f, 0f), 2, 0f);
        AfficherNombreDegats(mob.transform.position + Vector3.up * 0.9f, Mathf.RoundToInt(degats), degats >= 30f);

        if (!hitstopEnCours && !PauseMenu.gameIsPaused)
        {
            StartCoroutine(MicroHitstop(dureeHitstop));
        }
    }

    private void SurMobVaincu(MobHealth mob)
    {
        SfxProceduraux.JouerMortMob();
        if (mob != null)
        {
            var corps = mob.GetComponent<SpriteRenderer>();
            Vector3 centre = corps != null ? corps.bounds.center : mob.transform.position;
            Gerbe(centre, 18, 5f, 0.55f, new Color(0.86f, 0.45f, 1f, 1f), new Color(0.35f, 0.12f, 0.55f, 0f), 3, 8f);
            Gerbe(centre, 8, 1.6f, 0.6f, new Color(0.95f, 0.92f, 1f, 0.8f), new Color(0.6f, 0.55f, 0.75f, 0f), 6, -0.5f);
        }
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
        if (sr == null || shaderEclat == null) yield break;
        if (eclat == null) eclat = new Material(shaderEclat) { hideFlags = HideFlags.HideAndDontSave };
        // Le materiau d'origine n'est retenu qu'au premier coup : un second pendant le flash
        // retiendrait le blanc et l'ennemi le resterait.
        if (!enFlash.ContainsKey(sr)) enFlash[sr] = sr.sharedMaterial;
        sr.sharedMaterial = eclat;
        yield return new WaitForSecondsRealtime(0.085f);
        if (sr == null) yield break;
        if (enFlash.TryGetValue(sr, out var origine)) { sr.sharedMaterial = origine; enFlash.Remove(sr); }
        if (mob != null && mob.EstMort) sr.color = new Color(0.55f, 0.50f, 0.62f, 0.75f);
    }

    private void SurMobEtatTexte(MobHealth mob, string libelle)
    {
        if (mob == null || string.IsNullOrEmpty(libelle)) return;
        Color c = libelle == "DEPHASE"
            ? new Color(0.68f, 0.86f, 1.00f, 1f)
            : (libelle == "CONVERGENCE"
                ? new Color(1.00f, 0.90f, 0.36f, 1f)
                : new Color(0.56f, 0.98f, 1.00f, 1f));
        AfficherEtiquette(mob.transform.position + Vector3.up * 1.45f, libelle, c);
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

    private void AfficherEtiquette(Vector3 posMonde, string texte, Color couleur)
    {
        var go = new GameObject("Etat_" + texte);
        go.transform.position = posMonde;
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = texte;
        tmp.fontSize = 3.2f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = couleur;
        tmp.outlineWidth = 0.30f;
        tmp.outlineColor = new Color32(18, 14, 28, 255);
        tmp.sortingLayerID = SortingLayer.NameToID("Props");
        tmp.sortingOrder = 122;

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
