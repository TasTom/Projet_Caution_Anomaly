using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Barres de vie des ennemis, dessinees au pixel au-dessus de leur tete (2026-12-20).
///
/// Les anciennes barres etaient des Canvas regles a la main pour chaque dessin : apres le
/// changement de personnages elles barraient le corps des ennemis, en vert fluo au Tuto. Ici elles
/// se placent d'apres la taille reelle du sprite, ne paraissent qu'une fois l'ennemi blesse, et
/// laissent une trainee claire qui montre le coup porte.
///
/// Le composant MobBar reste en place (MobHealth lui parle) : seul son affichage est coupe.
/// </summary>
public class BarresEnnemis : MonoBehaviour
{
    public Color vie = new Color32(228, 62, 74, 255);
    public Color vieExaminateur = new Color32(198, 96, 244, 255);
    public Color trainee = new Color32(255, 236, 190, 255);
    public Color fond = new Color32(52, 20, 34, 255);
    public Color bord = new Color32(24, 14, 26, 255);

    private class Barre
    {
        public MobHealth mob;
        public SpriteRenderer corps, cadre, creux, traine, plein;
        public float hauteur, affiche, pause;
        public int largeur;
    }

    private readonly List<Barre> barres = new List<Barre>();
    private Sprite point;

    private void Start()
    {
        var texture = new Texture2D(1, 1) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixel(0, 0, Color.white);
        texture.Apply();
        point = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0f, 0.5f), 16f);
        point.hideFlags = HideFlags.HideAndDontSave;

        foreach (var mob in FindObjectsByType<MobHealth>(FindObjectsInactive.Include)) Equiper(mob);
    }

    private void Equiper(MobHealth mob)
    {
        var corps = mob.GetComponent<SpriteRenderer>();
        if (corps == null || corps.sprite == null) return;
        if (mob.mobBar != null)
        {
            var ancienne = mob.mobBar.GetComponentInChildren<Canvas>(true);
            if (ancienne != null) ancienne.enabled = false;
        }

        bool fort = mob.maxHealth >= 250f;
        var barre = new Barre
        {
            mob = mob, corps = corps, affiche = 1f,
            largeur = fort ? 28 : 14,
            // Le haut du dessin au repos : une image d'animation plus grande ne fait pas sauter la barre.
            hauteur = corps.sprite.bounds.max.y * mob.transform.lossyScale.y + 0.28f
        };
        barre.cadre = Trait("Cadre", bord, 28000);
        barre.creux = Trait("Creux", fond, 28001);
        barre.traine = Trait("Trainee", trainee, 28002);
        barre.plein = Trait("Vie", fort ? vieExaminateur : vie, 28003);
        barres.Add(barre);
        Montrer(barre, false);
    }

    private SpriteRenderer Trait(string nom, Color couleur, int ordre)
    {
        var rendu = new GameObject("Barre" + nom).AddComponent<SpriteRenderer>();
        rendu.transform.SetParent(transform.parent, false);
        rendu.sprite = point;
        rendu.color = couleur;
        rendu.sortingLayerName = "Shadow";
        rendu.sortingOrder = ordre;
        Eclats.HorsMasque(rendu);
        return rendu;
    }

    private static void Montrer(Barre b, bool oui)
    {
        b.cadre.enabled = b.creux.enabled = b.traine.enabled = b.plein.enabled = oui;
    }

    private void LateUpdate()
    {
        foreach (var b in barres)
        {
            if (b.mob == null) { Montrer(b, false); continue; }
            float part = Mathf.Clamp01(b.mob.currentHealth / Mathf.Max(1f, b.mob.maxHealth));
            bool visible = !b.mob.EstMort && b.mob.gameObject.activeInHierarchy && b.mob.currentHealth > 0f && part < 0.999f;
            if (!visible) { Montrer(b, false); b.affiche = part > 0f ? part : b.affiche; continue; }
            if (!b.plein.enabled) Montrer(b, true);

            // La trainee attend un instant avant de rejoindre la vie restante.
            if (part < b.affiche - 0.001f)
            {
                b.pause += Time.deltaTime;
                if (b.pause > 0.25f) b.affiche = Mathf.MoveTowards(b.affiche, part, Time.deltaTime * 0.9f);
            }
            else { b.affiche = part; b.pause = 0f; }

            var p = b.mob.transform.position;
            float x = Mathf.Round((p.x - b.largeur / 32f) * 16f) / 16f;
            float y = Mathf.Round((p.y + b.hauteur) * 16f) / 16f;
            Poser(b.cadre, x - 1f / 16f, y, b.largeur + 2, 4);
            Poser(b.creux, x, y, b.largeur, 2);
            Poser(b.traine, x, y, Mathf.CeilToInt(b.affiche * b.largeur), 2);
            Poser(b.plein, x, y, Mathf.CeilToInt(part * b.largeur), 2);
        }
    }

    // Le point fait 1 pixel a 16 par case : son echelle est directement une taille en pixels.
    private static void Poser(SpriteRenderer trait, float x, float y, int large, int haut)
    {
        trait.transform.position = new Vector3(x, y, 0f);
        trait.transform.localScale = new Vector3(large, haut, 1f);
    }
}
