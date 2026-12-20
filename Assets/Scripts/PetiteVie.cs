using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// La petite vie qui fait qu'un lieu respire, a la facon de Moonlighter (« peaufiner au max »,
/// 2026-12-20) : fumee des cheminees, braises de la forge et du feu de camp, poussiere sous les
/// pas, images remanentes de l'esquive, papillons au Village et au Tuto, lucioles dans la foret.
///
/// Comme AmbianceMoonlighter, tout est cree a l'execution d'apres le nom des sprites : les
/// generateurs de scenes peuvent tout refaire, et retirer ce composant rend la scene d'origine.
/// </summary>
public class PetiteVie : MonoBehaviour
{
    public int papillons = 7;
    public int lucioles = 0;
    public bool traces = true;

    private class Volant
    {
        public Transform corps;
        public SpriteRenderer rendu, halo;
        public Vector3 centre;
        public float phase;
        public bool lumineux;
    }

    private struct Source
    {
        public Vector3 position;
        public bool fumee;
        public float attente;
    }

    // Haut des cheminees et foyers, en fraction de l'image (depuis le coin haut gauche).
    private static readonly Dictionary<string, Vector2> Cheminees = new Dictionary<string, Vector2>
    {
        { "cottage_ocre", new Vector2(0.200f, 0.02f) }, { "cottage_terracotta", new Vector2(0.725f, 0.02f) },
        { "echoppe_marchand", new Vector2(0.206f, 0.02f) }, { "forge_atelier", new Vector2(0.767f, 0.02f) },
        { "herboristerie", new Vector2(0.246f, 0.02f) }, { "maison_sage", new Vector2(0.712f, 0.08f) },
        { "feu_camp_0", new Vector2(0.5f, 0.25f) }
    };

    private static readonly Dictionary<string, Vector2> Foyers = new Dictionary<string, Vector2>
    {
        { "forge_atelier", new Vector2(0.74f, 0.85f) }, { "feu_camp_0", new Vector2(0.5f, 0.55f) }
    };

    private readonly List<Source> sources = new List<Source>();
    private readonly List<Volant> volants = new List<Volant>();
    private Camera cam;
    private Transform heros;
    private Animator animateur;
    private SpriteRenderer dessinHeros;
    private Vector3 dernierePosition;
    private float attentePas, attenteImage;
    private bool enEsquive;
    private Sprite[] fumee, poussiere, braise;

    private void Start()
    {
        cam = GetComponent<Camera>();
        fumee = new[] { Eclats.Disque(3), Eclats.Disque(5), Eclats.Disque(6), Eclats.Disque(7), Eclats.Disque(8) };
        poussiere = new[] { Eclats.Disque(5), Eclats.Disque(4), Eclats.Disque(3), Eclats.Disque(2) };
        braise = new[] { Eclats.Disque(1) };

        foreach (var sr in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude))
        {
            if (sr.sprite == null) continue;
            if (Cheminees.TryGetValue(sr.sprite.name, out var haut)) Ajouter(sr, haut, true);
            if (Foyers.TryGetValue(sr.sprite.name, out var foyer)) Ajouter(sr, foyer, false);
        }

        var joueur = GameObject.FindWithTag("Player");
        if (joueur != null)
        {
            heros = joueur.transform;
            animateur = joueur.GetComponent<Animator>();
            dessinHeros = joueur.GetComponent<SpriteRenderer>();
            dernierePosition = heros.position;
        }

        for (int i = 0; i < papillons; i++) volants.Add(CreerPapillon(i));
        for (int i = 0; i < lucioles; i++) volants.Add(CreerLuciole(i));
    }

    private void Ajouter(SpriteRenderer sr, Vector2 point, bool estFumee)
    {
        var s = sr.sprite;
        var local = new Vector3((point.x * s.rect.width - s.pivot.x) / s.pixelsPerUnit,
            ((1f - point.y) * s.rect.height - s.pivot.y) / s.pixelsPerUnit, 0f);
        if (sr.flipX) local.x = -local.x;
        sources.Add(new Source { position = sr.transform.TransformPoint(local), fumee = estFumee, attente = Random.value });
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Emettre(dt);
        Voler();
        if (traces && heros != null) SuivreLeHeros(dt);
    }

    private void Emettre(float dt)
    {
        for (int i = 0; i < sources.Count; i++)
        {
            var s = sources[i];
            s.attente -= dt;
            if (s.attente <= 0f && Vector2.Distance(s.position, transform.position) < 24f)
            {
                if (s.fumee)
                {
                    Eclats.Lancer(fumee, s.position + (Vector3)Random.insideUnitCircle * 0.08f,
                        new Vector3(Random.Range(-0.35f, -0.15f), Random.Range(0.45f, 0.65f)), Random.Range(2.8f, 3.6f),
                        new Color(0.97f, 0.95f, 0.96f, 0.85f), new Color(0.76f, 0.74f, 0.84f, 0f), "Shadow", 29000);
                    s.attente = Random.Range(0.28f, 0.45f);
                }
                else
                {
                    Eclats.Lancer(braise, s.position + new Vector3(Random.Range(-0.3f, 0.3f), 0f),
                        new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.6f, 1.3f)), Random.Range(0.6f, 1.2f),
                        new Color(1f, 0.85f, 0.35f, 1f), new Color(1f, 0.35f, 0.1f, 0f), "Shadow", 29001);
                    s.attente = Random.Range(0.08f, 0.22f);
                }
            }
            sources[i] = s;
        }
    }

    private void SuivreLeHeros(float dt)
    {
        Vector3 p = heros.position;
        Vector3 deplacement = p - dernierePosition;
        float vitesse = deplacement.magnitude / dt;
        dernierePosition = p;
        bool esquive = animateur != null && animateur.GetBool("IsDodge");

        if (esquive && !enEsquive)
            for (int i = 0; i < 8; i++) Poussiere(p, Random.insideUnitCircle * 2.2f);
        enEsquive = esquive;

        if (esquive)
        {
            attenteImage -= dt;
            if (attenteImage <= 0f && dessinHeros != null)
            {
                Eclats.Lancer(new[] { dessinHeros.sprite }, p + Vector3.up * 0.02f, Vector3.zero, 0.28f,
                    new Color(0.55f, 0.80f, 1f, 0.55f), new Color(0.55f, 0.45f, 1f, 0f),
                    dessinHeros.sortingLayerName, dessinHeros.sortingOrder, miroir: dessinHeros.flipX);
                attenteImage = 0.045f;
            }
            return;
        }

        attentePas -= dt;
        if (vitesse > 1.5f && vitesse < 20f && attentePas <= 0f)
        {
            // Dans le sillage : nee sous les pieds, elle restait cachee derriere le corps.
            Vector3 sillage = p - deplacement.normalized * 0.5f;
            for (int i = 0; i < 2; i++)
                Poussiere(sillage, new Vector2(Random.Range(-0.5f, 0.5f), Random.Range(0.1f, 0.6f)));
            attentePas = 0.13f;
        }
    }

    // Un rien au-dessus des pieds : avec le tri sur Y, le nuage passe derriere le heros.
    private void Poussiere(Vector3 pieds, Vector2 elan)
    {
        Eclats.Lancer(poussiere, pieds + new Vector3(Random.Range(-0.35f, 0.35f), 0.08f), elan, Random.Range(0.3f, 0.45f),
            new Color(0.76f, 0.62f, 0.42f, 0.85f), new Color(0.80f, 0.68f, 0.50f, 0f), "Props", 0, frein: 4f);
    }

    private Volant CreerPapillon(int i)
    {
        var teintes = new[] { new Color32(255, 250, 232, 255), new Color32(255, 204, 70, 255), new Color32(255, 150, 120, 255) };
        var v = Creer("Papillon", Eclats.Dessin("##.##", "#####", ".#.#."), teintes[i % teintes.Length], 29500);
        v.halo = Halo(v.corps, Eclats.Dessin("##"), new Color(0.12f, 0.08f, 0.2f, 0.28f), "Ombre_Sol", 20);
        v.halo.transform.localPosition = new Vector3(0f, -0.8f, 0f);
        return v;
    }

    private Volant CreerLuciole(int i)
    {
        var teinte = i % 3 == 0 ? new Color(1f, 0.75f, 1f) : new Color(0.80f, 0.62f, 1f);
        var v = Creer("Luciole", Eclats.Disque(2), teinte, 29500);
        v.lumineux = true;
        v.halo = Halo(v.corps, Eclats.Disque(7), new Color(teinte.r, teinte.g, teinte.b, 0.22f), "Shadow", 29499);
        return v;
    }

    private Volant Creer(string nom, Sprite image, Color teinte, int ordre)
    {
        var rendu = new GameObject(nom).AddComponent<SpriteRenderer>();
        rendu.sprite = image;
        rendu.color = teinte;
        rendu.sortingLayerName = "Shadow";
        rendu.sortingOrder = ordre;
        Eclats.HorsMasque(rendu);
        return new Volant { corps = rendu.transform, rendu = rendu, centre = DansLeChamp(), phase = Random.value * 40f };
    }

    private SpriteRenderer Halo(Transform parent, Sprite image, Color teinte, string couche, int ordre)
    {
        var rendu = new GameObject("Halo").AddComponent<SpriteRenderer>();
        rendu.transform.SetParent(parent, false);
        rendu.sprite = image;
        rendu.color = teinte;
        rendu.sortingLayerName = couche;
        rendu.sortingOrder = ordre;
        Eclats.HorsMasque(rendu);
        return rendu;
    }

    private Vector3 DansLeChamp()
    {
        float h = cam != null ? cam.orthographicSize : 8.4f;
        float l = h * (cam != null ? cam.aspect : 1.78f);
        return new Vector3(transform.position.x + Random.Range(-l, l), transform.position.y + Random.Range(-h, h), 0f);
    }

    private void Voler()
    {
        float t = Time.time;
        foreach (var v in volants)
        {
            // Sorti du champ de loin : il revient ailleurs, hors de vue ou presque.
            if (Vector2.Distance(v.centre, transform.position) > 24f) v.centre = DansLeChamp();
            float lent = v.lumineux ? 0.35f : 1f;
            float a = t * lent + v.phase;
            v.corps.position = v.centre + new Vector3(Mathf.Sin(a * 0.6f) * 2.2f + Mathf.Sin(a * 1.7f) * 0.5f,
                Mathf.Cos(a * 0.45f) * 1.4f + Mathf.Sin(a * 2.3f) * 0.3f, 0f);
            if (v.lumineux)
            {
                float eclat = 0.55f + 0.45f * Mathf.Sin(t * 2.2f + v.phase * 3f);
                var c = v.rendu.color; c.a = eclat; v.rendu.color = c;
                var h = v.halo.color; h.a = 0.26f * eclat; v.halo.color = h;
            }
            else
            {
                v.rendu.sprite = Mathf.Repeat(t * 7f + v.phase, 1f) < 0.5f
                    ? Eclats.Dessin("##.##", "#####", ".#.#.")
                    : Eclats.Dessin(".#.#.", ".###.", "..#..");
                v.rendu.flipX = Mathf.Cos(a * 0.6f) < 0f;
            }
        }
    }
}
