using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Exporte une planche de contact de toutes les tuiles du pack, avec leurs
    /// pixels reels, pour pouvoir mesurer la composition des bords cote Python.
    ///
    /// C'est indispensable : les noms d'assets sont trompeurs (espace pour l'herbe,
    /// underscore pour la pierre) et une tuile peut avoir un nom qui ne dit rien de
    /// son contenu. On mesure donc, on ne devine pas.
    /// </summary>
    public static class DumpTuiles
    {
        const string DOSSIER = "Assets/Assets Market/Pixel Art Top Down - Basic/Tile Palette";

        [MenuItem("Caution Anomaly/Dumper les tuiles reelles")]
        public static void Dumper()
        {
            string racine = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string sortie = Path.Combine(racine, "Tools/tuiles_reelles.png");
            string legende = Path.Combine(racine, "Tools/tuiles_reelles.csv");

            var guids = AssetDatabase.FindAssets("t:TileBase", new[] { DOSSIER });
            var chemins = new List<string>();
            foreach (var g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g).Replace('\\', '/');
                if (p.EndsWith(".asset")) chemins.Add(p);
            }
            chemins.Sort();

            // On ne garde que les familles de sol (on ecarte les murs).
            var retenues = new List<string>();
            foreach (var p in chemins)
            {
                string f = Path.GetFileName(p);
                if (f.StartsWith("TX Tileset Grass") || f.StartsWith("TX Tileset Stone Ground"))
                    retenues.Add(p);
            }

            const int TUILE = 32;
            const int COLONNES = 16;
            int lignes = (retenues.Count + COLONNES - 1) / COLONNES;
            var planche = new Texture2D(COLONNES * TUILE, lignes * TUILE, TextureFormat.RGBA32, false);
            var pixels = new Color32[COLONNES * TUILE * lignes * TUILE];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0);

            var sb = new StringBuilder();
            sb.AppendLine("index;chemin;nom;sprite;x;y");

            var atlas = new Dictionary<Texture2D, Color32[]>();
            var textures = new List<Texture2D>();
            var lisibilite = new Dictionary<TextureImporter, bool>();
            int placees = 0;

            // On charge d'abord les sprites pour connaitre les textures concernees.
            var infos = new List<KeyValuePair<string, Sprite>>();
            foreach (var p in retenues)
            {
                var tuile = AssetDatabase.LoadAssetAtPath<UnityEngine.Tilemaps.TileBase>(p);
                var t = tuile as UnityEngine.Tilemaps.Tile;
                Sprite sp = (t != null) ? t.sprite : null;
                if (sp != null && !textures.Contains(sp.texture)) textures.Add(sp.texture);
                infos.Add(new KeyValuePair<string, Sprite>(p, sp));
            }

            // Les textures du pack sont compressees et non lisibles : on les ouvre
            // le temps du dump, puis on remet l'etat d'origine.
            foreach (var tex in textures)
            {
                if (tex == null) continue;
                string cheminTex = AssetDatabase.GetAssetPath(tex);
                var imp = AssetImporter.GetAtPath(cheminTex) as TextureImporter;
                if (imp == null) continue;
                lisibilite[imp] = imp.isReadable;
                if (!imp.isReadable)
                {
                    imp.isReadable = true;
                    imp.SaveAndReimport();
                }
            }

            for (int i = 0; i < infos.Count; i++)
            {
                string chemin = infos[i].Key;
                Sprite sp = infos[i].Value;
                if (sp == null)
                {
                    sb.AppendLine(i + ";" + chemin + ";" + Path.GetFileNameWithoutExtension(chemin) + ";AUCUN SPRITE;;");
                    continue;
                }

                Color32[] src;
                if (!atlas.TryGetValue(sp.texture, out src))
                {
                    src = sp.texture.GetPixels32();
                    atlas[sp.texture] = src;
                }

                int cibleX = (i % COLONNES) * TUILE;
                int cibleY = (lignes - 1 - (i / COLONNES)) * TUILE;   // ligne 0 = haut
                int ox = Mathf.RoundToInt(sp.textureRect.x);
                int oy = Mathf.RoundToInt(sp.textureRect.y);
                int larg = sp.texture.width;

                for (int y = 0; y < TUILE; y++)
                {
                    for (int x = 0; x < TUILE; x++)
                    {
                        int sx = ox + x;
                        int sy = oy + y;                       // depuis le bas de la texture
                        if (sx < 0 || sx >= larg || sy < 0) continue;
                        int indexSrc = sy * larg + sx;
                        if (indexSrc < 0 || indexSrc >= src.Length) continue;

                        int dx = cibleX + x;
                        int dy = cibleY + (TUILE - 1 - y);     // la sortie compte depuis le haut
                        if (dx < 0 || dx >= planche.width || dy < 0 || dy >= planche.height) continue;
                        pixels[dy * planche.width + dx] = src[indexSrc];
                    }
                }

                sb.AppendLine(i + ";" + chemin + ";" + Path.GetFileNameWithoutExtension(chemin)
                    + ";" + sp.name + ";" + (i % COLONNES) + ";" + (i / COLONNES));
                placees++;
            }

            planche.SetPixels32(pixels);
            planche.Apply();
            File.WriteAllBytes(sortie, planche.EncodeToPNG());
            File.WriteAllText(legende, sb.ToString());
            Object.DestroyImmediate(planche);

            // restauration de la lisibilite
            foreach (var kv in lisibilite)
            {
                if (kv.Key == null) continue;
                if (kv.Key.isReadable != kv.Value)
                {
                    kv.Key.isReadable = kv.Value;
                    kv.Key.SaveAndReimport();
                }
            }

            Debug.Log("[DumpTuiles] " + placees + " tuiles sur " + retenues.Count
                + " -> " + sortie + " (" + COLONNES + "x" + lignes + " cellules de " + TUILE + " px)");
        }
    }
}
