using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Petits eclats faits de sprites de quelques pixels : poussiere, fumee, braises, etincelles.
///
/// Des sprites recycles plutot qu'un ParticleSystem : ils se trient avec le decor (la poussiere
/// passe DERRIERE le heros), grandissent par images dessinees plutot que par etirement, ce qui
/// garde des pixels francs, et un seul appel suffit depuis n'importe quel script.
/// </summary>
public class Eclats : MonoBehaviour
{
    private class Grain
    {
        public SpriteRenderer rendu;
        public Sprite[] images;
        public Vector3 vitesse;
        public Color debut, fin;
        public float age, duree, gravite, frein;
    }

    private static Eclats instance;
    private static MaterialPropertyBlock bloc;
    private static readonly Dictionary<string, Sprite> formes = new Dictionary<string, Sprite>();
    private readonly List<Grain> actifs = new List<Grain>();
    private readonly Stack<Grain> libres = new Stack<Grain>();

    /// <summary>Lache un eclat. Les images defilent sur la duree, la couleur va de debut a fin.</summary>
    public static void Lancer(Sprite[] images, Vector3 position, Vector3 vitesse, float duree, Color debut, Color fin,
        string couche, int ordre, float gravite = 0f, float frein = 0f, bool miroir = false)
    {
        if (instance == null) instance = new GameObject("Eclats").AddComponent<Eclats>();
        var grain = instance.libres.Count > 0 ? instance.libres.Pop() : instance.Creer();
        grain.images = images;
        grain.vitesse = vitesse;
        grain.duree = Mathf.Max(0.01f, duree);
        grain.age = 0f;
        grain.debut = debut;
        grain.fin = fin;
        grain.gravite = gravite;
        grain.frein = frein;
        var rendu = grain.rendu;
        rendu.transform.position = position;
        rendu.sprite = images[0];
        rendu.color = debut;
        rendu.flipX = miroir;
        rendu.sortingLayerName = couche;
        rendu.sortingOrder = ordre;
        rendu.enabled = true;
        instance.actifs.Add(grain);
    }

    private Grain Creer()
    {
        var porteur = new GameObject("Eclat");
        porteur.transform.SetParent(transform, false);
        var rendu = porteur.AddComponent<SpriteRenderer>();
        rendu.spriteSortPoint = SpriteSortPoint.Pivot;
        HorsMasque(rendu);
        return new Grain { rendu = rendu };
    }

    /// <summary>Ce rendu ne compte pas dans le repere des contours (voir MasquePersonnage.shader).</summary>
    public static void HorsMasque(SpriteRenderer rendu)
    {
        if (bloc == null) bloc = new MaterialPropertyBlock();
        rendu.GetPropertyBlock(bloc);
        bloc.SetFloat("_HorsMasque", 1f);
        rendu.SetPropertyBlock(bloc);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        for (int i = actifs.Count - 1; i >= 0; i--)
        {
            var g = actifs[i];
            g.age += dt;
            if (g.age >= g.duree)
            {
                g.rendu.enabled = false;
                libres.Push(g);
                actifs.RemoveAt(i);
                continue;
            }
            float t = g.age / g.duree;
            g.vitesse.y -= g.gravite * dt;
            g.vitesse *= Mathf.Max(0f, 1f - g.frein * dt);
            g.rendu.transform.position += g.vitesse * dt;
            g.rendu.sprite = g.images[Mathf.Min(g.images.Length - 1, (int)(t * g.images.Length))];
            g.rendu.color = Color.Lerp(g.debut, g.fin, t);
        }
    }

    /// <summary>Disque plein de « diametre » pixels, a 16 pixels par case.</summary>
    public static Sprite Disque(int diametre)
    {
        var lignes = new string[diametre];
        float c = (diametre - 1) / 2f, r = diametre / 2f;
        for (int y = 0; y < diametre; y++)
        {
            var ligne = new char[diametre];
            for (int x = 0; x < diametre; x++)
                ligne[x] = (x - c) * (x - c) + (y - c) * (y - c) <= r * r ? '#' : '.';
            lignes[y] = new string(ligne);
        }
        return Dessin(lignes);
    }

    /// <summary>Sprite dessine a la main, du haut vers le bas : « # » plein, « + » ombre, « . » vide.</summary>
    public static Sprite Dessin(params string[] lignes)
    {
        string cle = string.Join("|", lignes);
        if (formes.TryGetValue(cle, out var connu) && connu != null) return connu;

        int large = lignes[0].Length, haut = lignes.Length;
        var texture = new Texture2D(large, haut, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        for (int y = 0; y < haut; y++)
            for (int x = 0; x < large; x++)
            {
                char c = lignes[haut - 1 - y][x];
                texture.SetPixel(x, y, c == '#' ? Color.white : c == '+' ? new Color(0.7f, 0.7f, 0.7f) : Color.clear);
            }
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0, 0, large, haut), new Vector2(0.5f, 0.5f), 16f, 0,
            SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        formes[cle] = sprite;
        return sprite;
    }
}
