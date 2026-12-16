using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEditor;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : POURQUOI LE PAVE DESSINE-T-IL UNE GRILLE ?
    ///
    /// LE SYMPTOME, mesure sur la capture du camp : le sol en pierre est traverse de lignes
    /// VERTES tous les 0,29 unite — et non tous les 1 unite, ce qu'on attendrait si la grille
    /// de la Tilemap etait en cause. Or la grille est mesuree a `m_CellSize: 1, 1`.
    ///
    /// Donc 0,29 n'est pas la cellule. C'est le SPRITE de la tuile : il ne couvre pas sa
    /// cellule, il y entre avec un facteur. Deux consequences, et la seconde est la grave :
    ///
    ///   1. il reste du VIDE entre les tuiles, et c'est l'herbe du dessous qui se voit —
    ///      d'ou les lignes vertes ;
    ///   2. le sprite etant plus petit que sa cellule, il est REECHASSE, et le motif
    ///      se repete donc plus souvent qu'une unite.
    ///
    /// CE QUE LA SONDE MESURE, et pourquoi la precedente sondait le mauvais objet.
    ///
    /// `SonderPave` comparait la LUMINANCE du bord et du centre, et concluait « pleines » —
    /// ce qui est vrai, et sans rapport. Une tuile peut etre parfaitement uniforme ET ne pas
    /// couvrir sa cellule : les deux questions sont differentes, et seule la deuxieme
    /// explique la grille.
    ///
    /// On mesure donc l'ETENDUE REELLE du sprite par rapport a sa cellule, en pixels de la
    /// planche ET en unites monde, puisque c'est la seconde qui decrit ce qui s'affiche.
    /// </summary>
    public static class SonderGrilleSol
    {
        public static string Rapport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== GRILLE DU SOL : LA TUILE COUVRE-T-ELLE SA CELLULE ? ===");
            sb.AppendLine();

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

            // La cellule du monde, mesuree sur la Tilemap du sol.
            Tilemap sol = null;
            foreach (var racine in scene.GetRootGameObjects())
                foreach (var tm in racine.GetComponentsInChildren<Tilemap>(true))
                    if (tm.name == "Tilemap" && tm.GetUsedTilesCount() > 0) { sol = tm; break; }
            if (sol == null) { sb.AppendLine("Tilemap du sol introuvable."); return sb.ToString(); }

            var grille = sol.GetComponentInParent<Grid>();
            Vector3 cellule = grille != null ? grille.cellSize : Vector3.one;
            float tailleCellule = Mathf.Max(cellule.x, cellule.y);

            sb.AppendLine("  grille du monde : " + cellule + "   (cellule " + tailleCellule + " u)");
            sb.AppendLine();

            // Les tuiles de pave, mesurees a la source.
            const string DOSSIER = "Assets/Assets Market/Pixel Art Top Down - Basic/Tile Palette/TP Grass";

            var paires = new System.Collections.Generic.List<KeyValuePair<string, Sprite>>();

            foreach (string g in AssetDatabase.FindAssets("t:TileBase", new[] { DOSSIER }))
            {
                string chemin = AssetDatabase.GUIDToAssetPath(g);
                if (!System.IO.Path.GetFileNameWithoutExtension(chemin).StartsWith("TX Tileset Grass Pavement"))
                    continue;

                var tile = AssetDatabase.LoadAssetAtPath<Tile>(chemin);
                if (tile == null || tile.sprite == null) continue;

                paires.Add(new KeyValuePair<string, Sprite>(tile.name, tile.sprite));
            }

            paires.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));

            sb.AppendLine("  " + "tuile".PadRight(30) + "px".PadRight(12) + "unites".PadRight(10)
                        + "couverture");

            foreach (var paire in paires)
            {
                float pxX, pxY, uniteX, uniteY;
                Etendue(paire.Value, out pxX, out pxY);
                Unite(paire.Value, out uniteX, out uniteY);

                // La couverture est le rapport entre ce que la tuile affiche et la cellule.
                float couverture = Mathf.Max(uniteX, uniteY) / tailleCellule;

                string verdict = couverture > 0.999f ? "   PLEINE"
                               : couverture > 0.98f ? "   joint leger"
                               : couverture > 0.90f ? "   JOINT VISIBLE"
                               : "   NE COUVRE PAS";

                sb.AppendLine("  " + paire.Key.PadRight(30)
                            + F(pxX + "x" + pxY).PadRight(12)
                            + F(uniteX + "x" + uniteY).PadRight(10)
                            + F(couverture * 100f + " %").PadRight(10) + verdict);
            }

            sb.AppendLine();
            sb.AppendLine("  LA COULEUR QUI FORME LES LIGNES :");
            sb.AppendLine("  releve sur la capture, la couleur des lignes est (108, 111, 0) —");
            sb.AppendLine("  canal BLEU a ZERO. Ce n'est pas de l'herbe : c'est un olive.");
            sb.AppendLine("  Or elle compte 617 pixels, contre 1 300 pour le pave lui-meme,");
            sb.AppendLine("  soit pres de 30 % de l'ecran du camp. Ce n'est pas un lisere,");
            sb.AppendLine("  c'est une SECONDE IMAGE posee par-dessus le pave.");
            sb.AppendLine();

            // La couleur de chaque tuile de pave, lue dans sa texture. Si elle vaut
            // (108, 111, 0), le pave EST la source des lignes et il n'y a rien a chercher
            // ailleurs.
            sb.AppendLine("  couleur de chaque tuile de pave, lue dans sa texture :");

            foreach (var paire in paires)
            {
                var dominante = CouleurDominante(paire.Value);
                bool suspecte = Mathf.Abs(dominante.r - 108) < 12
                                && Mathf.Abs(dominante.g - 111) < 12
                                && dominante.b < 12;

                sb.AppendLine("  " + paire.Key.PadRight(30)
                            + ("(" + Mathf.RoundToInt(dominante.r * 255) + ", "
                                + Mathf.RoundToInt(dominante.g * 255) + ", "
                                + Mathf.RoundToInt(dominante.b * 255) + ")").PadRight(22)
                            + (suspecte ? "  <== C'EST LA COULEUR DES LIGNES" : ""));
            }

            sb.AppendLine();
            sb.AppendLine("=== CE QUI EST REELLEMENT POSE SUR LE CAMP ===");
            sb.AppendLine();

            // Les tuiles posees, en clair : la scene ne stocke que des GUID, donc on
            // interroge la Tilemap elle-meme plutot que de chercher un nom dans le YAML.
            // Une scene ne dit pas « pave 6 » — elle dit « cette tuile-la, 1 288 fois ».
            var comptees = new Dictionary<string, int>();

            for (int x = 0; x < 150; x++)
                for (int y = 0; y < 150; y++)
                {
                    // `GetTile` renvoie un `TileBase`, et `sprite` est un membre de `Tile`.
                    // C'est le meme piege que dans `SonderPave` : le type de retour n'est pas
                    // le type du composant, et le compilateur le dit — la reflexion, elle,
                    // aurait renvoye null sans rien signaler.
                    var base_ = sol.GetTile(new Vector3Int(x, y, 0)) as Tile;
                    if (base_ == null || base_.sprite == null) continue;

                    // On ne compte que l'INTERIEUR du camp : c'est la que le pave est pose.
                    if (Mathf.Abs(x - 75) > 12 || Mathf.Abs(y - 14) > 12) continue;

                    string nom = base_.sprite.name;
                    if (!comptees.ContainsKey(nom)) comptees[nom] = 0;
                    comptees[nom]++;
                }

            sb.AppendLine("  " + "tuile posee sur le camp".PadRight(34) + "cellules"
                        + "couleur");

            var tri = new List<KeyValuePair<string, int>>(comptees);
            tri.Sort((a, b) => b.Value.CompareTo(a.Value));

            foreach (var kv in tri)
            {
                Sprite sprite = null;
                foreach (var p in paires) if (p.Value.name == kv.Key) sprite = p.Value;

                string couleur = "(sprite hors table)";
                if (sprite != null)
                {
                    Color d = CouleurDominante(sprite);
                    couleur = "(" + Mathf.RoundToInt(d.r * 255) + ", "
                            + Mathf.RoundToInt(d.g * 255) + ", "
                            + Mathf.RoundToInt(d.b * 255) + ")";
                }

                sb.AppendLine("  " + kv.Key.PadRight(34) + kv.Value.ToString().PadLeft(8) + "   " + couleur);
            }

            sb.AppendLine();
            sb.AppendLine("  Une couleur « hors table » signifie que le pave utilise une tuile");
            sb.AppendLine("  qui n'est PAS dans « TX Tileset Grass Pavement » : c'est elle qui");
            sb.AppendLine("  porte l'olive des lignes.");

            sb.AppendLine();
            sb.AppendLine("  Une couverture inferieure a 100 % laisse voir le sol d'en dessous");
            sb.AppendLine("  entre deux tuiles : c'est la source des lignes vertes.");
            sb.AppendLine("  Le vide est d'autant plus visible qu'il est fin — 3 % d'une cellule");
            sb.AppendLine("  donnent un trait de 3 px, que le point-filtre ne rattrape pas.");

            return sb.ToString();
        }

        /// <summary>L'etendue opaque, en pixels de la planche.</summary>
        static void Etendue(Sprite sprite, out float l, out float hauteur)
        {
            Texture2D tex = sprite.texture;
            if (!tex.isReadable) { LectureTuiles.Ouvrir(tex); tex = sprite.texture; }

            Rect r = sprite.rect;
            int x0 = Mathf.RoundToInt(r.x), y0 = Mathf.RoundToInt(r.y);
            int w = Mathf.RoundToInt(r.width), hh = Mathf.RoundToInt(r.height);

            int minX = w, maxX = -1, minY = hh, maxY = -1;
            for (int x = 0; x < w; x++)
                for (int y = 0; y < hh; y++)
                {
                    Color c = tex.GetPixel(x0 + x, y0 + y);
                    if (c.a < 0.5f) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }

            if (maxX < 0) { l = 0f; hauteur = 0f; return; }

            l = maxX - minX + 1;
            hauteur = maxY - minY + 1;
        }

        /// <summary>
        /// L'etendue en UNITES MONDE : les pixels reels, divises par le PPU du sprite.
        ///
        /// Diviser par le PPU et non par la taille du rect est ce qui fait la difference
        /// entre la cause et le symptome. Le rect est la case de la PLANCHE ; seule la
        /// division par le PPU dit ce qui s'affiche a l'ecran.
        /// </summary>
        static void Unite(Sprite sprite, out float l, out float hauteur)
        {
            float px, py;
            Etendue(sprite, out px, out py);

            float ppu = sprite.pixelsPerUnit;
            if (ppu <= 0f) ppu = 32f;

            l = px / ppu;
            hauteur = py / ppu;
        }

        /// <summary>
        /// La couleur dominante d'un sprite, en ignorant les pixels transparents.
        ///
        /// La moyenne brute ne conviendrait pas : elle mélangerait tous les pixels
        /// intermédiaires d'un degrade, et ne dirait rien de la couleur qu'on voit. On
        /// regroupe donc par valeur et on garde la plus frequente — c'est la couleur de
        /// l'APLAT, celle qui remplit la tuile.
        /// </summary>
        static Color CouleurDominante(Sprite sprite)
        {
            Texture2D tex = sprite.texture;
            if (!tex.isReadable) { LectureTuiles.Ouvrir(tex); tex = sprite.texture; }

            Rect r = sprite.rect;
            int x0 = Mathf.RoundToInt(r.x), y0 = Mathf.RoundToInt(r.y);
            int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);

            var comptes = new Dictionary<int, int>();
            var couleurs = new Dictionary<int, Color>();

            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    Color c = tex.GetPixel(x0 + x, y0 + y);
                    if (c.a < 0.9f) continue;

                    // On regroupe au 1/8 pres : une texture comprimee n'a jamais deux
                    // fois exactement la meme valeur, et un groupe trop fin ne trouve rien.
                    int cle = ((int)(c.r * 7.99f) << 16) | ((int)(c.g * 7.99f) << 8) | (int)(c.b * 7.99f);

                    if (!comptes.ContainsKey(cle)) { comptes[cle] = 0; couleurs[cle] = c; }
                    comptes[cle]++;
                }

            if (comptes.Count == 0) return Color.magenta;

            int meilleure = 0, plusGrand = -1;
            foreach (var kv in comptes)
                if (kv.Value > plusGrand) { plusGrand = kv.Value; meilleure = kv.Key; }

            return couleurs[meilleure];
        }

        static string F(string s) { return s; }
        static string F(float v)
        {
            return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        }

        [MenuItem("Caution Anomaly/15. Sonder la grille du sol")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
