using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : OUV EST LA BANDE VERTE ENTRE LES PAVES ?
    ///
    /// L'etat du dossier, et il est net. Les cinq pieces de pave reellement posees ont
    /// ete lues ligne par ligne dans l'atlas : 32 x 32, 100 % pierre, ZERO pixel de vert.
    /// La capture, elle, montre des bandes vert olive large de 3 a 6 pixels, de periode
    /// 8 pixels, entre des cellules de pave qui, elles, font pres de 16 pixels de cote.
    ///
    /// Deux mesures ne peuvent pas etre vraies ensemble. Donc SOIT la capture ment — mais
    /// elle rend dans une RenderTexture 1280x720 native, sans sous-echantillonnage, et le
    /// zoom confirme la bande a l'oeil — SOIT la bande ne vient pas des tuiles de pave.
    ///
    /// Restent trois sources possibles, et elles n'appellent pas le meme correctif :
    ///   - un DEUXIEME tilemap de sol dessine PAR-DESSUS, avec un decalage d'une cellule ;
    ///   - une teinte de TilemapRenderer qui ecrase le bleu de la pierre ;
    ///   - une tuile voisine posee un cran trop haut, dont le bord d'herbe deborde.
    ///
    /// Cette sonde ne suppose aucune des trois. Elle interroge la scene : la liste
    /// COMPLETE des tilemaps, avec leur couche, leur ordre de tri, leur teinte et le
    /// nombre REEL de cellules posees. Si deux couches de sol se partagent la meme zone,
    /// la reponse est la premiere — et la correction se fait sur la pose, pas sur l'art.
    ///
    /// Le nombre de cellules est calcule par un parcours `GetTile` reel. `GetUsedTilesCount`
    /// ne compte que les TYPES de tuiles distincts, et s'en servir pour dire « combien de
    /// cellules » a deja produit deux faux diagnostics dans ce projet.
    /// </summary>
    public static class SonderLesCalques
    {
        public static string Rapport()
        {
            var sb = new StringBuilder();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

            sb.AppendLine("=== TOUS LES TILEMAPS DE LA SCENE " + scene.name + " ===");
            sb.AppendLine();

            var liste = new System.Collections.Generic.List<Tilemap>();

            foreach (var racine in scene.GetRootGameObjects())
                foreach (var tm in racine.GetComponentsInChildren<Tilemap>(true))
                    liste.Add(tm);

            // Les plus petits d'abord : un calque de 6 cellules se cache derriere un calque
            // de 20 000, et c'est precisement celui-la qu'on cherche.
            liste.Sort((a, b) => Cellules(a).CompareTo(Cellules(b)));

            foreach (var tm in liste)
            {
                var r = tm.GetComponent<TilemapRenderer>();
                int n = Cellules(tm);

                sb.AppendLine("  " + tm.name);
                sb.AppendLine("      parent          : " + (tm.transform.parent ? tm.transform.parent.name : "(racine)"));
                sb.AppendLine("      cellules posees: " + n);
                sb.AppendLine("      couche (gameobj): " + LayerNom(tm.gameObject.layer));
                sb.AppendLine("      renderer        : " + (r ? (r.enabled ? "ACTIF" : "desactive") : "AUCUN"));
                if (r)
                {
                    sb.AppendLine("      ordre de tri    : " + r.sortingOrder
                                + "  sur le calque « " + LayerNom(r.sortingLayerID) + " »");
                    sb.AppendLine("      mode de tri     : " + r.mode);
                    Color c = tm.color;
                    sb.AppendLine("      teinte du TM    : (" + c.r.ToString("0.000") + ", "
                                + c.g.ToString("0.000") + ", " + c.b.ToString("0.000")
                                + ", " + c.a.ToString("0.000") + ")");
                }
                var col = tm.GetComponent<TilemapCollider2D>();
                sb.AppendLine("      collider        : " + (col ? (col.enabled ? "ACTIF" : "desactive") : "aucun"));
                sb.AppendLine();
            }

            sb.AppendLine("=== CE QUE CELA IMPLIQUE ===");
            sb.AppendLine();
            sb.AppendLine("  La teinte est le suspect principal, et voici pourquoi elle se");
            sb.AppendLine("  cache si on ne regarde qu'elle. Une teinte est un MULTIPLIATEUR.");
            sb.AppendLine("  La pierre du pave a un bleu de 107. Pour qu'une bande vire au vert");
            sb.AppendLine("  (bleu 0 a 4), il faudrait un bleu de multiplicateur nul — donc la");
            sb.AppendLine("  PIERRE entiere deviendrait verte, pas seulement les joints.");
            sb.AppendLine();
            sb.AppendLine("  Or la pierre est grise a l'ecran ET verte sur les joints dans la");
            sb.AppendLine("  meme image. Une teinte ne peut pas faire les deux : elle agit sur");
            sb.AppendLine("  toute la cellule uniformement. La teinte est donc ecartee.");
            sb.AppendLine();
            sb.AppendLine("  Reste l'hypothese d'un second calque, ou d'un decalage de pose.");
            sb.AppendLine("  La liste ci-dessus dit s'il existe un calque de sol concurrent.");
            sb.AppendLine("  A defaut, il faut mesurer le decalage : est-ce que la bande verte");
            sb.AppendLine("  tombe exactement sur les joints de la planche ?");

            return sb.ToString();
        }

        /// <summary>Nombre REEL de cellules posees, par parcours. Pas un compteur de types.</summary>
        static int Cellules(Tilemap tm)
        {
            // `localBounds` est un Bounds en espace LOCAL : ses coordonnees dependent du
            // transform du Tilemap, pas de la grille. On repasse donc par la grille — c'est
            // le seul repere qui ait un sens pour compter des cellules.
            var b = tm.cellBounds;
            Vector3Int min = b.min, max = b.max;
            int n = 0;
            for (int y = min.y; y <= max.y; y++)
                for (int x = min.x; x <= max.x; x++)
                    if (tm.GetTile(new Vector3Int(x, y, 0)) != null) n++;
            return n;
        }

        static string LayerNom(int id)
        {
            return LayerMask.LayerToName(id) + " (" + id + ")";
        }

        [MenuItem("Caution Anomaly/23. Sonder les calques")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
