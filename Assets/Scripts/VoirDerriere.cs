using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rend transparent ce qui cache le heros : un toit, la couronne d'un arbre (2026-12-20). Sans cela
/// il disparaissait entierement en passant derriere une maison, et le joueur perdait sa position.
///
/// Seuls les grands dessins (au moins deux cases de haut) sont concernes, et seulement ceux que
/// le tri dessine devant lui : memes couches, pied plus bas que le sien.
/// </summary>
public class VoirDerriere : MonoBehaviour
{
    public float transparence = 0.42f;
    public float vitesse = 4f;

    private readonly List<SpriteRenderer> grands = new List<SpriteRenderer>();
    // Pour chaque dessin efface : x = sa transparence d'origine, y = la part qu'il en reste.
    // La part est tenue ici et non relue sur le dessin, qu'un autre script (le battement du
    // cristal) recolorie a chaque image.
    private readonly Dictionary<SpriteRenderer, Vector2> effaces = new Dictionary<SpriteRenderer, Vector2>();
    private readonly List<SpriteRenderer> enCours = new List<SpriteRenderer>();
    private SpriteRenderer heros;

    private void Start()
    {
        var joueur = GameObject.FindWithTag("Player");
        if (joueur != null) heros = joueur.GetComponent<SpriteRenderer>();
        if (heros == null) { enabled = false; return; }

        foreach (var s in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude))
        {
            if (s == heros || s.sprite == null || s.bounds.size.y < 2f) continue;
            if (s.sortingLayerName == "Sol" || s.sortingLayerName == "Ombre_Sol") continue;
            if (s.GetComponent<MobHealth>() != null) continue;
            grands.Add(s);
        }
    }

    private void LateUpdate()
    {
        if (heros == null) return;
        Vector3 pied = heros.transform.position;
        Vector3 buste = pied + Vector3.up * 0.7f;
        int rangHeros = SortingLayer.GetLayerValueFromID(heros.sortingLayerID);

        foreach (var s in grands)
        {
            if (s == null) continue;
            var b = s.bounds;
            // Marge sur les cotes : on ne s'efface pas quand le heros frole seulement le bord.
            bool cache = buste.x > b.min.x + 0.25f && buste.x < b.max.x - 0.25f
                && buste.y > b.min.y && buste.y < b.max.y - 0.1f
                && Devant(s, rangHeros, pied.y);
            if (cache && !effaces.ContainsKey(s)) effaces[s] = new Vector2(s.color.a, 1f);
        }

        enCours.Clear();
        enCours.AddRange(effaces.Keys);
        foreach (var s in enCours)
        {
            if (s == null) { effaces.Remove(s); continue; }
            var b = s.bounds;
            bool cache = buste.x > b.min.x + 0.25f && buste.x < b.max.x - 0.25f
                && buste.y > b.min.y && buste.y < b.max.y - 0.1f && Devant(s, rangHeros, pied.y);
            var etat = effaces[s];
            etat.y = Mathf.MoveTowards(etat.y, cache ? transparence : 1f, vitesse * Time.deltaTime);
            var c = s.color;
            c.a = etat.x * etat.y;
            s.color = c;
            if (!cache && etat.y >= 0.999f) effaces.Remove(s);
            else effaces[s] = etat;
        }
    }

    private bool Devant(SpriteRenderer s, int rangHeros, float piedHeros)
    {
        int rang = SortingLayer.GetLayerValueFromID(s.sortingLayerID);
        if (rang != rangHeros) return rang > rangHeros;
        if (s.sortingOrder != heros.sortingOrder) return s.sortingOrder > heros.sortingOrder;
        float pied = s.spriteSortPoint == SpriteSortPoint.Pivot ? s.transform.position.y : s.bounds.center.y;
        return pied < piedHeros;
    }
}
