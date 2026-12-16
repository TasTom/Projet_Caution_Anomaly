using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : QUELLE TAILLE FAIT RÉELLEMENT UN PREFAB DU PACK ?
    ///
    /// LE PROBLÈME À RÉSOUDRE, et il est visible sur la capture du camp : l'enceinte se lit
    /// comme un CHAPelet de blocs, avec de l'herbe entre eux. Ce n'est pas une question de
    /// style, c'est une question de taille — et la seule façon de le savoir est de mesurer
    /// ce que le pack dessine vraiment, pas ce que son nom promet.
    ///
    /// POURQUOI NE PAS SE CONTENTER DU SPRITE. Un prefab peut être composé de plusieurs
    /// enfants, chacun avec son propre sprite, son pivot et son décalage. Le sprite
    /// principal n'est pas forcément celui qui définit l'encombrement. On mesure donc
    /// l'EMPREINTE RÉELLE : la boîte qui contient tous les SpriteRenderer de la prefab,
    /// exprimée en unités monde une fois la transformation du prefab appliquée.
    ///
    /// C'est cette empreinte qu'il faut comparer à la cellule du camp, qui fait 1 unité. Une
    /// empreinte de 0,5 unité laisse voir la moitié de l'herbe autour du bloc — et c'est
    /// exactement ce que montre la capture.
    ///
    /// L'échelle de référence, rappelée ici parce qu'elle n'est nulle part ailleurs :
    ///
    ///     1 cellule de Tilemap  =  1 unité monde
    ///     1 sprite de 32 px à 32 PPU  =  1 unité
    ///     le joueur fait 32 px à l'échelle 1,5  =  1,5 unité
    ///
    /// Une enceinte qui doit arrêter le joueur fait donc au MINIMUM une unité de large, et
    /// un pilier d'angle, deux.
    /// </summary>
    public static class SonderLesPrefabsDuCamp
    {
        public static string Rapport()
        {
            var sb = new StringBuilder();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

            var noms = new[]
            {
                "PF Props Pillar", "PF Props Rune Pillar X2", "PF Props Rune Pillar X3",
                "PF Props Brick T1", "PF Props Brick T2", "PF Props Brick T3",
                "PF Props Gate"
            };

            sb.AppendLine("=== EMPREINTE REELLE DES PREFABS DU PACK ===");
            sb.AppendLine();
            sb.AppendLine("  repere : 1 unite = 1 cellule = le pave. Un mur doit faire");
            sb.AppendLine("           au MINIMUM 1 unite, sinon l'herbe passe autour.");
            sb.AppendLine();

            List<string> assetPaths = new List<string>();
            foreach (var g in AssetDatabase.FindAssets("t:Prefab"))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                foreach (var n in noms)
                    if (System.IO.Path.GetFileNameWithoutExtension(p) == n) { assetPaths.Add(p); break; }
            }

            if (assetPaths.Count == 0)
            {
                sb.AppendLine("  aucun prefab trouve pour " + string.Join(", ", noms));
                return sb.ToString();
            }

            foreach (string chemin in assetPaths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(chemin);
                if (prefab == null) continue;

                var rends = prefab.GetComponentsInChildren<SpriteRenderer>(true);
                if (rends.Length == 0)
                {
                    sb.AppendLine("  " + prefab.name + " : aucun SpriteRenderer.");
                    continue;
                }

                // L'empreinte, exprimée dans le repere du prefab : on passe par les
                // positions locales des sprites, pas par les bounds du GameObject, qui
                // incluent d'eventuels enfants sans rendu.
                float minX = float.MaxValue, minY = float.MaxValue;
                float maxX = float.MinValue, maxY = float.MinValue;
                float uniteMin = float.MaxValue;

                foreach (var r in rends)
                {
                    if (r.sprite == null) continue;
                    var b = r.sprite.bounds;               // en unites, sprite local
                    Vector3 c = r.transform.localPosition;

                    minX = Mathf.Min(minX, c.x + b.min.x);
                    minY = Mathf.Min(minY, c.y + b.min.y);
                    maxX = Mathf.Max(maxX, c.x + b.max.x);
                    maxY = Mathf.Max(maxY, c.y + b.max.y);

                    uniteMin = Mathf.Min(uniteMin, Mathf.Min(b.size.x, b.size.y));
                }

                if (minX > maxX) continue;

                float l = maxX - minX, h = maxY - minY;
                float centreX = (minX + maxX) / 2f, centreY = (minY + maxY) / 2f;

                string verdict = (l >= 0.95f && h >= 0.95f) ? "couvre la cellule"
                               : (l >= 0.7f) ? "pres — l'herbe passe"
                                             : "TROP PETIT";

                sb.AppendLine("  " + prefab.name);
                sb.AppendLine("      sprites enfants : " + rends.Length);
                sb.AppendLine("      empreinte       : " + l.ToString("0.00") + " x " + h.ToString("0.00") + " unite(s)");
                sb.AppendLine("      centre          : " + centreX.ToString("0.00") + " , " + centreY.ToString("0.00"));
                sb.AppendLine("      plus petit span : " + uniteMin.ToString("0.00") + " unite(s)");
                sb.AppendLine("      -> " + verdict);
                sb.AppendLine();
            }

            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/26. Sonder les prefabs du camp")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
