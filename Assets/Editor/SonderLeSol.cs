using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : OU EST L'HERBE, ET POURQUOI N'EST-ELLE PAS TEINTEE ?
    ///
    /// Apres avoir teinte 12 817 sprites en violet, la foret est aubergine et les troncs
    /// violets — mais l'herbe, qui couvre la majeure partie de la surface, est RESTEE
    /// jaune-vert. C'est elle qui donne l'ecart, maintenant.
    ///
    /// Deux hypotheses, a trancher :
    ///   1. l'herbe vient d'un objet que le filtre de tinting ne voyait pas ;
    ///   2. l'herbe est le FOND DE LA CAMERA, et non un objet.
    ///
    /// La deuxieme serait la plus grave : un fond de camera ne se teinte pas comme un
    /// sprite, et le symptome serait exactement celui-la.
    ///
    /// Le filtre de TeindreLeDecor reconnait le decor par le PREFIXE DU NOM DE TEXTURE
    /// (« TX Plant », « TX Grass »...). Un objet d'herbe dont la texture ne commence par
    /// aucun de ces prefixes n'est donc jamais teinte.
    /// </summary>
    public static class SonderLeSol
    {
        /// <summary>
        /// Combien de cellules le sol porte-t-il REELLEMENT ?
        ///
        /// CE COMPTE EST LA LECON DE CE SOND, et l'erreur a ete faite deux fois.
        ///
        /// `Tilemap.GetUsedTilesCount()` ne compte PAS les cases peintes : il compte les
        /// tuiles DISTINCTES. Une carte de 22 500 cases peintes avec 58 types de tuiles
        /// renvoie 58. J'en ai conclu deux fois « le sol a disparu » — alors qu'il etait
        /// la, dans `Grid/Tilemap`, comme l'avait dit l'auteur du projet en regardant la scene.
        ///
        /// Le seul compte qui repond est un PARCOURS des positions qui portent une tuile.
        /// `cellBounds` ne suffit pas non plus : c'est une enveloppe, elle compte les cases
        /// vides de l'interieur.
        /// </summary>
        public static string Cellules()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== SOL : COMBIEN DE CELLULES ? ===");
            sb.AppendLine();

            var tilemaps = Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include);
            sb.AppendLine("  tilemaps dans la scene : " + tilemaps.Length);
            sb.AppendLine();

            foreach (var tm in tilemaps)
            {
                if (tm == null) continue;

                var rendu = tm.GetComponent<TilemapRenderer>();
                string parent = tm.transform.parent != null ? tm.transform.parent.name : "(racine)";

                int peintes = 0;
                var b = tm.cellBounds;
                // `cellPositions` n'existe pas sur `Tilemap`. La seule facon de compter les
                // cases REELLEMENT peintes est de parcourir les bornes, ce qui est un peu
                // plus lent mais ne depend d'aucune propriete douteuse — et c'est la lecon
                // du chapitre : une API supposee ne se compile pas, une API mesuree si.
                for (int x = b.xMin; x < b.xMax; x++)
                    for (int y = b.yMin; y < b.yMax; y++)
                        if (tm.GetTile(new Vector3Int(x, y, 0)) != null) peintes++;

                sb.AppendLine("  " + tm.name.PadRight(18)
                            + " parent " + parent.PadRight(10)
                            + " tuiles distinctes " + tm.GetUsedTilesCount().ToString().PadLeft(4)
                            + "   cellules peintes " + peintes.ToString().PadLeft(6)
                            + "   rendu " + (rendu == null ? "ABSENT" : (rendu.enabled ? "ACTIF" : "desactive")));

                if (b.xMax > b.xMin)
                    sb.AppendLine("      bornes : x " + b.xMin + ".." + (b.xMax - 1)
                                + "   y " + b.yMin + ".." + (b.yMax - 1)
                                + "   (" + (b.xMax - b.xMin) + " x " + (b.yMax - b.yMin) + ")");

                // La teinte d'une Tilemap est sur `Tilemap.color`, PAS sur le renderer.
                // C'est le second piege de la serie : `TilemapRenderer` n'a pas de `color`,
                // et le compileur le dit — ce que la reflexion, elle, aurait tu.
                sb.AppendLine("      teinte Tilemap.color = " + tm.color);

                sb.AppendLine();
            }

            return sb.ToString();
        }

        public static string Rapport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== OU EST L'HERBE ? ===");
            sb.AppendLine();

            Camera cam = Camera.main;
            if (cam != null)
            {
                sb.AppendLine("--- FOND DE CAMERA ---");
                sb.AppendLine("  clearFlags : " + cam.clearFlags
                            + (cam.clearFlags == CameraClearFlags.SolidColor ? "  (fond uni)" : "  (PAS un fond uni)"));
                sb.AppendLine("  couleur    : " + cam.backgroundColor);
                sb.AppendLine();
            }

            sb.AppendLine("--- GRANDS OBJETS DE DECOR ---");
            sb.AppendLine("  " + "objet".PadRight(28) + "surface u".PadRight(12) + "couleur");

            float max = 0f;
            var rendus = new List<SpriteRenderer>();
            foreach (var racine in UnityEngine.SceneManagement.SceneManager
                                        .GetActiveScene().GetRootGameObjects())
                foreach (var r in racine.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (r.sprite == null) continue;
                    float s = r.bounds.size.x * r.bounds.size.y;
                    if (s < 4f) continue;
                    rendus.Add(r);
                    if (s > max) max = s;
                }

            var lignes = new List<string>();
            foreach (var r in rendus)
            {
                float s = r.bounds.size.x * r.bounds.size.y;
                if (s < max * 0.2f) continue;
                lignes.Add("  " + Nom(r).PadRight(28) + N(s).PadRight(12) + r.color
                         + "   tex=" + (r.sprite == null ? "?" : r.sprite.name));
            }
            lignes.Sort();
            for (int i = 0; i < lignes.Count && i < 18; i++) sb.AppendLine(lignes[i]);

            sb.AppendLine();
            sb.AppendLine("--- TILEMAPS ---");
            foreach (var racine in UnityEngine.SceneManagement.SceneManager
                                        .GetActiveScene().GetRootGameObjects())
                foreach (var tm in racine.GetComponentsInChildren<Tilemap>(true))
                {
                    var rendu = tm.GetComponent<TilemapRenderer>();
                    sb.AppendLine("  " + tm.name.PadRight(20)
                                + tm.GetUsedTilesCount() + " tuiles   rendu "
                                + (rendu == null ? "ABSENT" : (rendu.enabled ? "actif" : "desactive")));
                }

            return sb.ToString();
        }

        static string Nom(SpriteRenderer r)
        {
            Transform t = r.transform;
            string n = t.name;
            while (t.parent != null) { t = t.parent; n = t.name + "/" + n; }
            return n.Length > 27 ? "…" + n.Substring(n.Length - 26) : n;
        }

        static string N(float f)
        {
            return f.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
