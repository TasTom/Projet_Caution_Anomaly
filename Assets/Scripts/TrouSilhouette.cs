using Cainos.PixelArtTopDown_Basic;
using UnityEngine;

/// <summary>
/// Ennemi canonique de Mirevaux (LORE.md §10.1) — Trou-en-forme-de-gens :
/// immobile, il « se remplit » quand le joueur s'approche puis libere une onde radiale
/// qui blesse et repousse hors du terrain (particulierement redoutable dans La Place Vide).
/// Peut etre tranche a l'epee avant de se remplir completement.
/// </summary>
public class TrouSilhouette : MonoBehaviour
{
    public float rayonActivation = 4.6f;
    public float rayonOnde = 3.6f;
    public float dureeRemplissage = 1.65f;
    public float cooldownOnde = 2.1f;
    public float degatsOnde = 12f;
    public float forceRepousse = 1.6f;

    private MobHealth mobHealth;
    private SpriteRenderer sr;
    private Vector3 echelleBase = Vector3.one;
    private float charge;
    private float cooldown;

    private static readonly Color CouleurRepos = new Color(0.92f, 0.88f, 1.00f, 0.94f);
    private static readonly Color CouleurCharge = new Color(0.86f, 0.44f, 1.00f, 1.00f);

    private void Start()
    {
        mobHealth = GetComponent<MobHealth>();
        sr = GetComponent<SpriteRenderer>();
        echelleBase = transform.localScale;
    }

    private void Update()
    {
        if (mobHealth != null && mobHealth.EstMort)
        {
            transform.localScale = echelleBase;
            return;
        }

        if (DialogueUI.IsOpen || PauseMenu.gameIsPaused || ChoixAmeliorationUI.EstOuvert) return;
        if (PlayerHealth.instance == null || PlayerHealth.instance.EstMort) return;

        if (cooldown > 0f)
        {
            cooldown -= Time.deltaTime;
            if (sr != null) sr.color = new Color(0.75f, 0.70f, 0.88f, 0.72f);
            transform.localScale = echelleBase;
            return;
        }

        Vector3 posJoueur = PlayerHealth.instance.transform.position;
        float dist = Vector2.Distance(transform.position, posJoueur);

        if (dist <= rayonActivation)
        {
            charge += Time.deltaTime / Mathf.Max(0.2f, dureeRemplissage);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (10f + charge * 22f));
            if (sr != null) sr.color = Color.Lerp(CouleurRepos, CouleurCharge, Mathf.Clamp01(charge * 0.75f + pulse * 0.25f));
            float amp = 1f + 0.14f * charge * (0.6f + 0.4f * pulse);
            transform.localScale = new Vector3(echelleBase.x * amp, echelleBase.y * (1f + 0.08f * charge), echelleBase.z);

            if (charge >= 1f)
            {
                DeclencherOnde(posJoueur);
                charge = 0f;
                cooldown = cooldownOnde;
                transform.localScale = echelleBase;
            }
        }
        else
        {
            charge = Mathf.Max(0f, charge - Time.deltaTime * 0.8f);
            if (sr != null) sr.color = Color.Lerp(CouleurRepos, CouleurCharge, charge);
            transform.localScale = echelleBase;
        }
    }

    private void DeclencherOnde(Vector3 posJoueur)
    {
        // Eclats visuels radiaux (hors masque contour)
        var imgs = new[] { Eclats.Disque(3), Eclats.Disque(2), Eclats.Disque(1) };
        for (int i = 0; i < 16; i++)
        {
            float ang = i * (Mathf.PI * 2f / 16f);
            Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            Eclats.Lancer(imgs, transform.position + Vector3.up * 0.55f, dir * 5.2f, 0.36f,
                new Color(0.84f, 0.52f, 1.00f, 1f), new Color(0.32f, 0.16f, 0.58f, 0f),
                "Shadow", 29600, 0f, 3.5f);
        }

        if (SuiviCamera.instance != null) SuiviCamera.instance.Secouer(0.16f, 0.12f);
        SfxProceduraux.JouerImpactMob();

        float dist = Vector2.Distance(transform.position, posJoueur);
        if (dist <= rayonOnde)
        {
            var pm = PlayerMovement.instance;
            if (pm != null && pm.EstEnEsquive) return; // L'esquive traverse l'onde proprement !

            PlayerHealth.instance.TakeDamage(degatsOnde);
            if (pm != null)
            {
                Vector2 pushDir = ((Vector2)(posJoueur - transform.position)).normalized;
                if (pushDir.sqrMagnitude < 0.01f) pushDir = Vector2.up;
                pm.ImpulsionAttaque(pushDir, forceRepousse);
            }
        }
    }
}
