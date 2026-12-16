using System.Text;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEditor;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : QUELLE TUILE DE PAVE EST VRAIMENT SANS BORDURE ?
    ///
    /// LE DEFAUT, mesure sur une capture du camp (`Tools/vues/02_camp_large.png`) :
    /// le sol en pierre dessine une GRILLE, une ligne par tuile. Le releve ligne a ligne
    /// donne un motif qui se repete toutes les 14 px d'ecran, soit une unite monde — donc
    /// une tuile :
    ///
    ///     remplissage     luminance 129     RGB (134, 130, 118)   gris
    ///     ligne claire    luminance 144     RGB (145, 147, 134)
    ///     ligne sombre    luminance 100     RGB (116, 112,   0)   vert a ZERO
    ///
    /// Le vert a zero sur la ligne sombre dit l'essentiel : ce n'est PAS une teinte de
    /// pierre. C'est la couleur d'une tuile d'HERBE, ou d'une bordure olive. Une tuile de
    /// remplissage qui porte un liseré n'est pas une tuile de remplissage.
    ///
    /// CE QUE LA SONDE MESURE, et pourquoi cette mesure-la.
    ///
    /// Une tuile de remplissage doit etre PLEINE : ses bords doivent avoir la meme couleur
    /// que son centre. On compare donc, pour chaque variante, la moyenne des quatre BORDS
    /// a la moyenne du CENTRE, et on rend l'ecart.
    ///
    /// Un ecart faible = la tuile couvre. Un ecart eleve = elle a un liseré, et la poser
    /// a cote d'une autre dessinera un trait.
    ///
    /// Cette mesure remplace une affirmation qui etait fausse : le commentaire de
    /// `PoseDesBords` annoncait « 0-5 PLEINES, 6-7 taillees ». Le sol montre une grille,
    /// donc au moins une des cinq « pleines » ne l'est pas. Un commentaire ne se verifie
    /// pas, une mesure si.
    /// </summary>
    public static class SonderPave
    {
        public static string Rapport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== TUILES DE PAVE : LESQUELLES SONT PLEINES ? ===");
            sb.AppendLine();

            // On charge par le MEME chemin et le MEME type que le generateur, pour mesurer
            // ce qu'il utilise reellement — pas ce qu'on croit qu'il utilise.
            //
            // Le type est `TileBase`, pas `Sprite` : les tuiles sont des assets `.asset` qui
            // POINTENT sur un sprite, dans une planche importee en Multi. Chercher des sprites
            // ne trouve rien du tout, et c'est exactement ce que la premiere version de cette
            // sonde a fait — un « aucune tuile trouvee » qui ne voulait pas dire « il n'y en a
            // pas » mais « je n'ai pas cherche au bon endroit ».
            const string DOSSIER = "Assets/Assets Market/Pixel Art Top Down - Basic/Tile Palette/TP Grass";

            var trouvees = new System.Collections.Generic.List<TileBase>();
            var sprites = new System.Collections.Generic.List<Sprite>();

            foreach (string g in AssetDatabase.FindAssets("t:TileBase", new[] { DOSSIER }))
            {
                string chemin = AssetDatabase.GUIDToAssetPath(g);
                string nom = System.IO.Path.GetFileNameWithoutExtension(chemin);

                if (!nom.StartsWith("TX Tileset Grass Pavement")) continue;

                var tile = AssetDatabase.LoadAssetAtPath<Tile>(chemin);
                if (tile == null || tile.sprite == null) continue;

                trouvees.Add(tile);
                sprites.Add(tile.sprite);
            }

            if (trouvees.Count == 0)
            {
                sb.AppendLine("aucune tuile de pave trouvee dans " + DOSSIER);
                return sb.ToString();
            }

            // Ordre stable : le numero du pave est a la fin du nom.
            var paires = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, Sprite>>();
            for (int i = 0; i < trouvees.Count; i++)
                paires.Add(new System.Collections.Generic.KeyValuePair<string, Sprite>(trouvees[i].name, sprites[i]));
            paires.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));

            sb.AppendLine("  " + "tuile".PadRight(30) + "bords".PadRight(10)
                        + "centre".PadRight(10) + "ecart");

            foreach (var paire in paires)
            {
                float bords, centre;
                Mesurer(paire.Value, out bords, out centre);

                float ecart = centre - bords;

                // Un ecart de luminance sous 3 unites ne se voit pas a l'ecran ; au-dessus
                // de 8, le liseré est franc.
                string verdict;
                if (ecart < 3f) verdict = "   PLENE";
                else if (ecart < 8f) verdict = "   bord leger";
                else verdict = "   BORD FRANC";

                // LE TEST QUI MANQUAIT. La mesure de luminance IGNORE les pixels
                // transparents — donc une tuile dont le bord est vide se lit « pleine »,
                // et c'est exactement ce que ce projet cherchait a savoir.
                //
                // On mesure donc l'ETENDUE OPAQUE de la tuile : si elle ne couvre pas toute
                // la cellule, il reste une bande vide entre deux tuiles posees cote a cote,
                // et c'est le sol d'en dessous — l'herbe olive — qui apparait. Un lisere
                // d'herbe entre deux dalles, voila la grille mesuree sur le camp.
                float etendueX, etendueY;
                MesurerEtendue(paire.Value, out etendueX, out etendueY);

                sb.AppendLine("  " + paire.Key.PadRight(30)
                            + N(bords).PadRight(10) + N(centre).PadRight(10)
                            + Signe(ecart) + verdict
                            + "   opaque " + N(etendueX * 100f) + "% x " + N(etendueY * 100f) + "%");
            }

            sb.AppendLine();
            sb.AppendLine("  ecart = centre - bords, en luminance.");
            sb.AppendLine("  Positif : le centre est plus clair, la tuile a un liseré sombre.");
            sb.AppendLine("  Proche de zero : la tuile couvre, elle peut servir de remplissage.");
            return sb.ToString();
        }

        /// <summary>
        /// La luminance moyenne des quatre bords et du centre, dans la texture source.
        ///
        /// On lit la TEXTURE et non le rendu : au rendu, l'eclairage, la teinte de l'objet
        /// et le post-traitement s'ajoutent, et on ne saurait plus si l'ecart vient de la
        /// tuile ou de son environnement. C'est la meme lecon que le detourage des portraits :
        /// pour juger un asset, il faut le lire a la source.
        /// </summary>
        static void Mesurer(Sprite sprite, out float bords, out float centre)
        {
            Texture2D tex = sprite.texture;
            Rect r = sprite.rect;

            bool lisible = tex.isReadable;
            if (!lisible)
            {
                LectureTuiles.Ouvrir(tex);
                tex = sprite.texture;
            }

            int x0 = Mathf.RoundToInt(r.x);
            int y0 = Mathf.RoundToInt(r.y);
            int l = Mathf.RoundToInt(r.width);
            int h = Mathf.RoundToInt(r.height);

            // Deux pixels de marge : c'est l'epaisseur ou se dessine un liseré.
            const int MARGE = 2;

            float sommeBords = 0f;
            int nBords = 0;
            float sommeCentre = 0f;
            int nCentre = 0;

            for (int x = 0; x < l; x++)
                for (int y = 0; y < h; y++)
                {
                    int px = x0 + x, py = y0 + y;
                    if (px < 0 || py < 0 || px >= tex.width || py >= tex.height) continue;

                    Color c = tex.GetPixel(px, py);
                    if (c.a < 0.5f) continue;

                    float lum = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;

                    bool surLeBord = x < MARGE || y < MARGE || x >= l - MARGE || y >= h - MARGE;

                    if (surLeBord) { sommeBords += lum; nBords++; }
                    else { sommeCentre += lum; nCentre++; }
                }

            bords = nBords > 0 ? sommeBords / nBords : 0f;
            centre = nCentre > 0 ? sommeCentre / nCentre : 0f;
        }

        static string N(float f)
        {
            return f.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// La part de la cellule REELLEMENT couverte par des pixels opaques.
        ///
        /// C'est le test qui repond a la question de la grille : deux tuiles posees cote a
        /// cote ne se touchent que si chacune couvre 100 % de sa cellule. A 95 %, il reste
        /// 5 % de vide entre elles, et c'est le sol d'en dessous qui se voit.
        /// </summary>
        static void MesurerEtendue(Sprite sprite, out float partX, out float partY)
        {
            Texture2D tex = sprite.texture;
            if (!tex.isReadable) { LectureTuiles.Ouvrir(tex); tex = sprite.texture; }

            Rect r = sprite.rect;
            int x0 = Mathf.RoundToInt(r.x);
            int y0 = Mathf.RoundToInt(r.y);
            int l = Mathf.RoundToInt(r.width);
            int h = Mathf.RoundToInt(r.height);

            int minX = l, maxX = -1, minY = h, maxY = -1;

            for (int x = 0; x < l; x++)
                for (int y = 0; y < h; y++)
                {
                    Color c = tex.GetPixel(x0 + x, y0 + y);
                    if (c.a < 0.5f) continue;

                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }

            if (maxX < 0) { partX = 0f; partY = 0f; return; }

            partX = (maxX - minX + 1) / (float)l;
            partY = (maxY - minY + 1) / (float)h;
        }

        static string Signe(float f)
        {
            return ((f >= 0f ? "+" : "") + N(f)).PadRight(14);
        }

        [MenuItem("Caution Anomaly/14. Sonder le pave")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
