using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : QUELLE EST LA FORME de la planche de pierre ?
    ///
    /// Pourquoi ce fichier existe, alors que SonderAlpha repond deja a une question proche.
    ///
    /// SonderAlpha demande « les pieces sont-elles pleines ? » et SonderLesTuiles demande
    /// « quel bord porte un joint ? ». Les deux ont rendu 50 pieces pleines a 99 %, et
    /// toutes fermees sur leurs quatre aretes — deux reponses qui n'ont de sens ni l'une ni
    /// l'autre pour une planche d'auto-tile, et qu'on a donc lues comme « ce pack n'a pas
    /// de bord ». C'est peut-etre vrai, mais aucune des deux sondes ne pouvait le prouver :
    /// elles regardent chaque piece ISOLEMENT.
    ///
    /// Or une planche de tuiles n'est jamais une collection de pieces isolees. C'est une
    /// IMAGE, decoupee. La question qui tranche est donc geometrique, pas chromatique :
    ///
    ///     ou sont les morceaux dans la planche, et qu'y a-t-il autour d'eux ?
    ///
    /// Si les 50 morceaux forment des BLOCS pleins de 3x3, alors la planche dessine des
    /// dalles entieres qu'on pose d'un seul geste, et « piece de bord » veut dire « bord de
    /// la dalle ». Si les 50 morceaux sont disperses en quinconce, alors c'est bien une
    /// planche d'auto-tile et la lecture precedente est fausse.
    ///
    /// Ce fichier repond a ca : il projette les rectangles sources des 50 pieces sur la
    /// grille de la planche, et rend la carte d'occupation. Rien n'est modifie, rien n'est
    /// devine — on lit des <c>textureRect</c>.
    /// </summary>
    public static class SonderPlanchePierre
    {
        const string DOSSIER_PALETTE = "Assets/Assets Market/Pixel Art Top Down - Basic/Tile Palette/TP Stone Ground";

        const string DOSSIER_HERBE = "Assets/Assets Market/Pixel Art Top Down - Basic/Tile Palette/TP Grass";

        /// <summary>Le rapport sur la palette de PIERRE. Raccourci de <see cref="RapportDe"/>.</summary>
        public static string Rapport()
        {
            return RapportDe(DOSSIER_PALETTE, "TX Tileset Stone Ground", "SG");
        }

        /// <summary>
        /// Le rapport sur la palette d'HERBE — meme outil, autre planche.
        ///
        /// L'outil a ete ecrit pour la pierre, mais la question qu'il pose (« qu'y a-t-il
        /// reellement sur cette planche, et ou ? ») vaut pour toutes. La planche d'herbe est
        /// celle qui porte les pieces de bord : c'est elle qui dira si le sentier peut se
        /// dessiner avec les tuiles du pack, ou s'il faut le batir autrement.
        /// </summary>
        public static string RapportHerbe()
        {
            return RapportDe(DOSSIER_HERBE, "TX Tileset Grass", "TG");
        }

        /// <summary>
        /// La carte d'une planche, puis la liste de ses pieces.
        ///
        /// La carte se lit comme un plan : chaque caractere est une CELLULE de tuile, et
        /// porte l'indice de la piece qui l'occupe (0-9 puis A-Z au-dela), ou '.' si la
        /// palette ne fournit rien pour cette cellule. Les lignes sont numerotees du BAS
        /// vers le HAUT, comme les coordonnees de texture d'Unity — et affichees du haut
        /// vers le bas, comme une image.
        /// </summary>
        public static string RapportDe(string dossier, string prefixeComplet, string court)
        {
            var sb = new StringBuilder();

            var pieces = Charger(dossier, prefixeComplet, court);
            sb.AppendLine("=== PALETTE DE PIERRE : " + pieces.Count + " pieces ===");
            if (pieces.Count == 0)
            {
                sb.AppendLine("ECHEC : aucune piece. Verifier le dossier :");
                sb.AppendLine("        " + dossier);
                return sb.ToString();
            }

            // Les planches distinctes, groupees par CHEMIN et non par reference : le projet
            // importe la meme image a deux endroits (Texture/ et TileSheet/Sols_Murs/), et
            // une reference de texture ne survit pas a un reimport de toute facon.
            var chemins = new List<string>();
            foreach (var p in pieces)
                if (!chemins.Contains(p.cheminTexte)) chemins.Add(p.cheminTexte);

            foreach (string chemin in chemins)
            {
                var liste = pieces.FindAll(p => p.cheminTexte == chemin);
                if (liste.Count == 0) continue;

                Texture2D tex = TexteDe(liste[0]);
                if (tex == null) continue;

                int cw = 0, ch = 0;
                foreach (var p in liste) { cw = Mathf.Max(cw, p.w); ch = Mathf.Max(ch, p.h); }
                if (cw <= 0 || ch <= 0) continue;

                int cols = tex.width / cw;
                int lignes = tex.height / ch;

                sb.AppendLine();
                sb.AppendLine("planche : " + System.IO.Path.GetFileName(chemin)
                            + "   " + tex.width + "x" + tex.height
                            + "   cellule " + cw + "x" + ch + "   grille " + cols + " x " + lignes);
                sb.AppendLine("          " + chemin);
                sb.AppendLine("          cellules fournies : " + liste.Count + " / " + (cols * lignes));

                // La carte d'occupation. On place chaque piece a sa cellule.
                var carte = new string[cols, lignes];
                foreach (var p in liste)
                {
                    int cx = p.x / cw;
                    int cy = p.y / ch;
                    if (cx < 0 || cy < 0 || cx >= cols || cy >= lignes) continue;

                    char marque = p.indice < 36 ? "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ"[p.indice] : '#';
                    // Deux pieces sur la meme cellule serait une anomalie de la palette :
                    // on la signale au lieu de l'ecraser en silence.
                    carte[cx, cy] = carte[cx, cy] == null ? marque.ToString() : "!";
                }

                sb.Append("     ");
                for (int x = 0; x < cols; x++) sb.Append(x % 10 == 0 ? (x / 10 % 10).ToString() : " ");
                sb.AppendLine();
                sb.Append("     ");
                for (int x = 0; x < cols; x++) sb.Append((x % 10).ToString());
                sb.AppendLine();

                for (int y = lignes - 1; y >= 0; y--)
                {
                    sb.Append("  " + (y % 10) + "  ");
                    for (int x = 0; x < cols; x++) sb.Append(carte[x, y] ?? ".");
                    sb.AppendLine();
                }

                sb.AppendLine("  '!' = deux pieces sur la meme cellule  |  '.' = aucune piece");

                // La carte d'ALPHA, et c'est elle qui tranche. Un chiffre par cellule, de 0
                // a 9 : la part de pixels opaques. Une cellule a 9 ou 0 ne dit rien de neuf
                // (pleine, ou vide). Une cellule a 3, 5 ou 7 dit qu'il y a une FORME ici, et
                // c'est exactement ce qu'une piece de bord est : de la matiere qui s'arrete.
                //
                // C'est la mesure que les deux sondes precedentes ne faisaient pas, parce
                // qu'elles posaient la question piece par piece au lieu de la poser a
                // l'echelle de la planche. Elles ont donc conclu « aucune bordure » sur un
                // echantillon — _0, _1 et _2 — qui tombe entierement dans la bande PLEINE
                // du haut. Un echantillon qui ne couvre pas le cas qu'on veut conclure.
                sb.AppendLine();
                sb.AppendLine("part de pixels OPAQUES par cellule (0 = vide, 9 = pleine) :");
                sb.Append("     ");
                for (int x = 0; x < cols; x++) sb.Append((x % 10).ToString());
                sb.AppendLine();
                for (int y = lignes - 1; y >= 0; y--)
                {
                    sb.Append("  " + (y % 10) + "  ");
                    for (int x = 0; x < cols; x++)
                    {
                        Piece p = PieceEn(liste, x, y, cw, ch);
                        sb.Append(p == null ? "." : PartOpaque(p, cw, ch));
                    }
                    sb.AppendLine();
                }

                // La carte de LUMINANCE moyenne. Elle dit ou sont les joints et les motifs :
                // un chiffre bas est une zone sombre. Elle sert a verifier que la forme lue
                // par l'alpha correspond bien a un DESSIN et pas a du bruit de compression.
                sb.AppendLine();
                sb.AppendLine("luminance MOYENNE par cellule (0 = sombre, 9 = clair) :");
                sb.Append("     ");
                for (int x = 0; x < cols; x++) sb.Append((x % 10).ToString());
                sb.AppendLine();
                for (int y = lignes - 1; y >= 0; y--)
                {
                    sb.Append("  " + (y % 10) + "  ");
                    for (int x = 0; x < cols; x++)
                    {
                        Piece p = PieceEn(liste, x, y, cw, ch);
                        sb.Append(p == null ? "." : LumMoyenne(p, cw, ch));
                    }
                    sb.AppendLine();
                }
            }

            sb.AppendLine();
            sb.AppendLine("=== LES " + pieces.Count + " PIECES ===");
            foreach (var p in pieces)
                sb.AppendLine("  " + p.indice.ToString().PadLeft(2) + "  " + p.nom.PadRight(30)
                            + " rect=" + p.x + "," + p.y + " " + p.w + "x" + p.h);

            // On rend a la texture ses reglages d'import. Sans cet appel, la sonde laisse
            // la planche du pack en non compresse et lisible apres son passage — un outil
            // qui modifie un asset tiers et ne le dit pas ment sur l'etat du depot.
            LectureTuiles.FermerTout();

            return sb.ToString();
        }

        static Piece PieceEn(List<Piece> liste, int cx, int cy, int cw, int ch)
        {
            foreach (var p in liste)
                if (p.x / cw == cx && p.y / ch == cy) return p;
            return null;
        }

        /// <summary>
        /// La part de pixels opaques d'une cellule, en un chiffre. C'est la mesure qui dit
        /// si une piece est « pleine » ou « taillee » — et donc s'il existe des bords.
        /// </summary>
        static char PartOpaque(Piece p, int cw, int ch)
        {
            Texture2D tex = TexteDe(p);
            if (tex == null) return '?';

            LectureTuiles.Ouvrir(tex);
            tex = TexteDe(p);                       // le reimport a pu remplacer le handle
            if (tex == null || !tex.isReadable) return '?';

            int opaques = 0;
            for (int y = 0; y < ch; y++)
                for (int x = 0; x < cw; x++)
                    if (tex.GetPixel(p.x + x, p.y + y).a > 0.5f) opaques++;

            int dixiemes = Mathf.RoundToInt(10f * opaques / (cw * ch));
            return (char)('0' + Mathf.Clamp(dixiemes, 0, 9));
        }

        /// <summary>La luminance moyenne d'une cellule, en un chiffre de 0 a 9.</summary>
        static char LumMoyenne(Piece p, int cw, int ch)
        {
            Texture2D tex = TexteDe(p);
            if (tex == null) return '?';

            LectureTuiles.Ouvrir(tex);
            tex = TexteDe(p);
            if (tex == null || !tex.isReadable) return '?';

            float somme = 0f;
            for (int y = 0; y < ch; y++)
                for (int x = 0; x < cw; x++)
                {
                    Color c = tex.GetPixel(p.x + x, p.y + y);
                    somme += 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
                }

            int dixiemes = Mathf.RoundToInt(10f * somme / (cw * ch));
            return (char)('0' + Mathf.Clamp(dixiemes, 0, 9));
        }

        /// <summary>
        /// Ecrit la planche en PNG, ZOOMEE et quadrillee, sous Assets/Captures/.
        ///
        /// Pourquoi une image et pas un rapport : la question « qu'y a-t-il sur cette
        /// planche ? » est une question de FORME, et une forme se regarde. Les cartes de
        /// chiffres disent ou sont les trous ; elles ne disent pas si le dessin se lit
        /// comme une dalle, un sentier ou un mur. Il faut l'oeil pour ca.
        ///
        /// Le fichier est ecrit SOUS Assets/ — c'est une capture de diagnostic, a
        /// supprimer avec delete_asset apres usage (CLAUDE.md, piege des captures).
        /// </summary>
        public static string EcrirePlancheZoomee(int zoom, bool quadriller)
        {
            return EcrirePlancheZoomeeDe(DOSSIER_PALETTE, "TX Tileset Stone Ground", "SG", zoom, quadriller);
        }

        /// <summary>Meme chose pour la planche d'herbe : c'est elle qui porte les bords.</summary>
        public static string EcrirePlancheHerbe(int zoom, bool quadriller)
        {
            return EcrirePlancheZoomeeDe(DOSSIER_HERBE, "TX Tileset Grass", "TG", zoom, quadriller);
        }

        public static string EcrirePlancheZoomeeDe(string dossier, string prefixeComplet, string court, int zoom, bool quadriller)
        {
            var pieces = Charger(dossier, prefixeComplet, court);
            if (pieces.Count == 0) return "ECHEC : palette vide.";
            if (zoom < 1) zoom = 1;

            LectureTuiles.Ouvrir(TexteDe(pieces[0]));

            // Le reimport a pu remplacer le handle : on le reprend APRES l'appel.
            Texture2D tex = TexteDe(pieces[0]);
            if (tex == null || !tex.isReadable)
            {
                LectureTuiles.FermerTout();
                return "ECHEC : texture non lisible.";
            }

            int w = tex.width, h = tex.height;
            Color[] src = tex.GetPixels();          // bas vers haut, ligne par ligne

            var sortie = new Texture2D(w * zoom, h * zoom, TextureFormat.RGBA32, false);
            var px = new Color32[w * zoom * h * zoom];

            for (int y = 0; y < h * zoom; y++)
                for (int x = 0; x < w * zoom; x++)
                {
                    Color c = src[(x / zoom) + (y / zoom) * w];
                    // Le fond transparent est rendu en gris tres sombre plutot qu'en vide :
                    // sur un afficheur blanc, du transparent et du blanc se ressemblent, et
                    // on ne verrait pas ou la forme s'arrete.
                    if (c.a < 0.5f) c = new Color(0.13f, 0.13f, 0.16f, 1f);
                    px[x + y * w * zoom] = c;
                }

            if (quadriller)
            {
                var trait = new Color32(200, 40, 40, 255);

                // Le trace des lignes doit BORNER sur la taille du tableau. La premiere
                // version bouclait avec « <= » sur la borne haute : le dernier trait tombait
                // exactement un cran au-dela de la fin du tableau, et faisait planter tout
                // l'export pour un pixel de trop. Un depassement d'un pixel ne se voit pas a
                // la lecture — il se voit au plantage.
                for (int traitX = 0; traitX * 32 * zoom < w * zoom; traitX++)
                {
                    int x = traitX * 32 * zoom;
                    for (int y = 0; y < h * zoom; y++) px[x + y * w * zoom] = trait;
                }

                for (int traitY = 0; traitY * 32 * zoom < h * zoom; traitY++)
                {
                    int y = traitY * 32 * zoom;
                    for (int x = 0; x < w * zoom; x++) px[x + y * w * zoom] = trait;
                }
            }

            sortie.SetPixels32(px);
            sortie.Apply();

            string dossierSortie = Application.dataPath + "/Captures";
            System.IO.Directory.CreateDirectory(dossierSortie);
            string fichier = "/planche_" + court + "_x" + zoom + ".png";
            System.IO.File.WriteAllBytes(dossierSortie + fichier, sortie.EncodeToPNG());

            LectureTuiles.FermerTout();
            Object.DestroyImmediate(sortie);

            return "ecrit : Assets/Captures" + fichier + "   (" + (w * zoom) + "x" + (h * zoom) + ")";
        }

        /// <summary>
        /// Une piece de la palette : son nom, son indice, et sa place dans la planche.
        ///
        /// On garde l'ASSET (<see cref="Tile"/>) et JAMAIS la texture. <see cref="LectureTuiles.Ouvrir"/>
        /// reimporte la texture pour la rendre lisible, et ce reimport DETRUIT le handle
        /// Texture2D qu'on tenait. L'asset, lui, survit et resout un handle neuf a chaque
        /// lecture. Mettre la texture en cache ici a produit « Index was outside the bounds
        /// of the array » — un plantage dont le message ne dit rien de la cause.
        /// </summary>
        class Piece
        {
            public string nom;
            public int indice;
            public Tile tuile;
            public string cheminTexte;
            public int x, y, w, h;
        }

        /// <summary>
        /// La texture d'une piece, resolue A L'INSTANT. Ne jamais garder le resultat
        /// au-dela d'un appel a <see cref="LectureTuiles.Ouvrir"/>.
        /// </summary>
        static Texture2D TexteDe(Piece p)
        {
            if (p == null || p.tuile == null || p.tuile.sprite == null) return null;
            return p.tuile.sprite.texture;
        }

        static List<Piece> Charger(string dossier, string prefixeComplet, string court)
        {
            var liste = new List<Piece>();

            foreach (string guid in AssetDatabase.FindAssets("t:TileBase", new[] { dossier }))
            {
                string chemin = AssetDatabase.GUIDToAssetPath(guid);
                string nom = System.IO.Path.GetFileNameWithoutExtension(chemin);

                var t = AssetDatabase.LoadAssetAtPath<Tile>(chemin);
                if (t == null || t.sprite == null) continue;

                Rect r = t.sprite.textureRect;

                liste.Add(new Piece
                {
                    nom = nom.Replace(prefixeComplet, court),
                    indice = Numero(nom),
                    tuile = t,
                    cheminTexte = AssetDatabase.GetAssetPath(t.sprite.texture),
                    x = Mathf.RoundToInt(r.x),
                    y = Mathf.RoundToInt(r.y),
                    w = Mathf.RoundToInt(r.width),
                    h = Mathf.RoundToInt(r.height)
                });
            }

            liste.Sort((a, b) => a.indice.CompareTo(b.indice));
            return liste;
        }

        static int Numero(string nom)
        {
            int i = nom.Length - 1;
            while (i >= 0 && char.IsDigit(nom[i])) i--;
            return int.TryParse(nom.Substring(i + 1), out int n) ? n : -1;
        }

        // ------------------------------------------------------------------
        // La forme de chaque tuile : ou est la pierre, ou est l'herbe
        // ------------------------------------------------------------------

        /// <summary>
        /// Seuil de saturation qui separe la pierre de l'herbe.
        ///
        /// Ce n'est PAS la luminance qui tranche : sur la planche d'herbe, les tuiles de
        /// pierre sortent a 5 dixiemes et les tuiles d'herbe a 4 — deux valeurs trop
        /// voisines pour un seuil fiable, et qui se recouvrent des qu'une tuile porte une
        /// fleur ou un caillou. Ce qui separe vraiment les deux matieres, c'est leur
        /// SATURATION : l'herbe du pack est un olive sature, la pierre un gris desature.
        ///
        /// Le seuil est volontairement bas (0,22) : mieux vaut classer un pixel sombre en
        /// herbe qu'effacer un caillou. Un seuil trop haut mange les pierres grises ; trop
        /// bas, il transforme l'herbe en pierre et la carte de forme devient un aplat. Le
        /// rapport imprime l'histogramme pour que le seuil soit VERIFIE, pas suppose.
        /// </summary>
        const float SATURATION_PIERRE = 0.22f;

        /// <summary>
        /// Vrai si une couleur est de la PIERRE et non de l'herbe — par la saturation,
        /// pour la raison dite ci-dessus.
        /// </summary>
        static bool EstPierre(Color c)
        {
            if (c.a < 0.5f) return false;

            float teinte, saturation, valeur;
            Color.RGBToHSV(c, out teinte, out saturation, out valeur);
            return saturation < SATURATION_PIERRE;
        }

        /// <summary>
        /// Vrai si le pixel appartient a la MATIERE posee (pierre ou mortier) plutot qu'a
        /// l'herbe.
        ///
        /// Pourquoi pas <see cref="EstPierre"/>. Le mortier du pack — le trait sombre qui
        /// separe deux dalles — est un brun sombre, donc SATURE : le classifieur « peu
        /// sature = pierre » le range dans l'herbe. Consequence visible sur la premiere
        /// version des cartes de forme : des lignes de « trous » parfaitement rectilignes
        /// apparaissaient a l'interieur de surfaces pleines. Ce n'etaient pas des trous,
        /// c'etaient les joints.
        ///
        /// Ce qui separe vraiment les deux matieres, c'est la CLAIRTE combinee a la
        /// saturation : l'herbe du pack est saturee ET claire (olive vif), le mortier est
        /// sature ET sombre, la pierre est desaturee. Un seuil sur la seule saturation ne
        /// peut pas les distinguer ; deux seuils le peuvent.
        ///
        /// Les valeurs viennent de la NOMENCLATURE imprimee par <see cref="Nomenclature"/>,
        /// pas d'une estimation.
        /// </summary>
        static bool EstMatiere(Color c, float satHerbe, float valHerbe)
        {
            if (c.a < 0.5f) return true;      // le vide compte comme matiere : il n'y a pas d'herbe

            float teinte, saturation, valeur;
            Color.RGBToHSV(c, out teinte, out saturation, out valeur);

            // Herbe = sature ET clair. Tout le reste est de la matiere.
            return !(saturation >= satHerbe && valeur >= valHerbe);
        }

        /// <summary>
        /// La couleur d'herbe de reference, lue sur la planche elle-meme.
        ///
        /// On prend la couleur QUANTIFIEE la plus frequente de toute la planche. Sur une
        /// planche de sol, c'est l'herbe : elle occupe le fond de toutes les tuiles. Le
        /// seuil se deduit donc du dessin au lieu d'etre choisi a l'oeil — et si le pack
        /// change de palette, la sonde suit toute seule.
        /// </summary>
        static void Nomenclature(string dossier, string prefixeComplet, string court,
                                 out float satHerbe, out float valHerbe, out string detail)
        {
            var compte = new Dictionary<int, int>();

            foreach (var p in Charger(dossier, prefixeComplet, court))
            {
                Texture2D tex = TexteDe(p);
                if (tex == null) continue;

                LectureTuiles.Ouvrir(tex);
                tex = TexteDe(p);
                if (tex == null || !tex.isReadable) continue;

                for (int y = 0; y < p.h; y += 2)
                    for (int x = 0; x < p.w; x += 2)
                    {
                        Color c = tex.GetPixel(p.x + x, p.y + y);
                        if (c.a < 0.5f) continue;

                        int cle = Cle(c);
                        compte[cle] = compte.TryGetValue(cle, out int n) ? n + 1 : 1;
                    }
            }

            // Les quinze couleurs les plus frequentes, en clair : c'est la nomenclature du
            // pack, et elle sert a VERIFIER les seuils au lieu de les supposer.
            var liste = new List<KeyValuePair<int, int>>(compte);
            liste.Sort((a, b) => b.Value.CompareTo(a.Value));

            var sb = new StringBuilder();
            sb.AppendLine("=== NOMENCLATURE DE LA PLANCHE (15 couleurs les plus frequentes) ===");
            sb.AppendLine("   part     RGB              saturation  clair");

            int totalPixels = 0;
            foreach (var kv in liste) totalPixels += kv.Value;

            for (int i = 0; i < liste.Count && i < 15; i++)
            {
                Color c = DepuisCle(liste[i].Key);
                float teinte, s, v;
                Color.RGBToHSV(c, out teinte, out s, out v);

                sb.AppendLine("   " + (100f * liste[i].Value / totalPixels).ToString("00.0", System.Globalization.CultureInfo.InvariantCulture)
                            + " %  (" + c.r.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                            + ", " + c.g.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                            + ", " + c.b.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                            + ")   " + s.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                            + "        " + v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            }

            // Le seuil d'herbe : la couleur dominante, avec une marge vers le bas pour
            // accepter les variantes un peu plus sombres du meme olive.
            Color dominante = DepuisCle(liste[0].Key);
            float t2, s2, v2;
            Color.RGBToHSV(dominante, out t2, out s2, out v2);

            satHerbe = Mathf.Max(0.30f, s2 * 0.75f);
            valHerbe = Mathf.Max(0.35f, v2 * 0.80f);

            sb.AppendLine();
            sb.AppendLine("   seuil retenu : herbe si saturation >= "
                        + satHerbe.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                        + " ET clair >= " + valHerbe.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));

            detail = sb.ToString();
        }

        static int Cle(Color c)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(c.r * 16f), 0, 16);
            int v = Mathf.Clamp(Mathf.RoundToInt(c.g * 16f), 0, 16);
            int b = Mathf.Clamp(Mathf.RoundToInt(c.b * 16f), 0, 16);
            return r * 289 + v * 17 + b;
        }

        static Color DepuisCle(int cle)
        {
            int r = cle / 289;
            int v = (cle - r * 289) / 17;
            int b = cle - r * 289 - v * 17;
            return new Color(r / 16f, v / 16f, b / 16f, 1f);
        }

        /// <summary>Le rapport de forme de la planche d'herbe, filtre par nom.</summary>
        public static string RapportFormesHerbe(string filtre)
        {
            return RapportFormes(DOSSIER_HERBE, "TX Tileset Grass", "TG", filtre);
        }

        /// <summary>
        /// Les 24 pieces de bord (`TG_34..TG_63`). Point d'entree SANS argument : le CLI
        /// redecoupe la ligne de commande sur les espaces et mange les guillemets, donc un
        /// appel avec une chaine litterale arrive mutile a l'editeur. Une methode sans
        /// argument ne peut pas etre mutilee.
        /// </summary>
        public static string RapportFormesBordsHerbe()
        {
            return RapportFormesHerbe("_");
        }

        /// <summary>Les 8 tuiles de pave, qui sont le REMPLISSAGE du sentier.</summary>
        public static string RapportFormesPavement()
        {
            return RapportFormesHerbe("Pavement");
        }

        /// <summary>
        /// La FORME de chaque tuile, en clair : ou est la pierre, ou est l'herbe.
        ///
        /// C'est la mesure qui manquait. Les trois sondes precedentes posaient la question
        /// « cette tuile est-elle pleine ? » — et sur la planche d'herbe, la reponse est
        /// oui pour les 64, parce que le fond est de l'herbe PLEINE et que la pierre est
        /// DESSINEE dessus. L'alpha ne peut donc rien dire ici : il n'y a aucun pixel vide.
        /// La seule lecture qui parle est chromatique — quelle matiere se trouve a cet
        /// endroit precis — et c'est ce que fait ce rapport.
        ///
        /// Chaque tuile est rendue par une grille de 8 x 8 caracteres, un caractere par
        /// bloc de 4 x 4 pixels. Assez fin pour distinguer un coin d'un cote, assez court
        /// pour que les 64 pieces tiennent dans un seul rapport.
        /// </summary>
        public static string RapportFormes(string dossier, string prefixeComplet, string court, string filtre)
        {
            var sb = new StringBuilder();

            var pieces = Charger(dossier, prefixeComplet, court);
            if (filtre != null && filtre.Length > 0)
                pieces = pieces.FindAll(p => p.nom.Contains(filtre));

            sb.AppendLine("=== FORMES : " + pieces.Count + " pieces ===");
            sb.AppendLine("  '#' = matiere posee (pierre OU mortier)   '.' = herbe   un caractere = 4 x 4 px");
            sb.AppendLine();

            // La nomenclature AVANT les formes : c'est elle qui donne les seuils, et qui
            // permet de les verifier. Un seuil choisi a l'oeil se trompe en silence ; un
            // seuil qu'on peut relire se corrige. La lecon vaut pour tout ce chantier.
            float satHerbe, valHerbe;
            string detail;
            Nomenclature(dossier, prefixeComplet, court, out satHerbe, out valHerbe, out detail);
            sb.AppendLine(detail);
            sb.AppendLine();

            foreach (var p in pieces)
            {
                Texture2D tex = TexteDe(p);
                if (tex == null) continue;

                LectureTuiles.Ouvrir(tex);
                tex = TexteDe(p);
                if (tex == null || !tex.isReadable) continue;

                sb.AppendLine(p.nom + "   " + p.w + "x" + p.h);

                for (int cy = 7; cy >= 0; cy--)
                {
                    sb.Append("    ");
                    for (int cx = 0; cx < 8; cx++)
                    {
                        int matiere = 0, total = 0;
                        for (int y = 0; y < 4; y++)
                            for (int x = 0; x < 4; x++)
                            {
                                Color c = tex.GetPixel(p.x + cx * 4 + x, p.y + cy * 4 + y);
                                total++;
                                if (EstMatiere(c, satHerbe, valHerbe)) matiere++;
                            }
                        sb.Append(matiere * 2 > total ? '#' : '.');
                    }
                    sb.AppendLine();
                }
            }

            LectureTuiles.FermerTout();
            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // Diagnostic : isoler l'etape qui casse
        // ------------------------------------------------------------------

        /// <summary>
        /// Execute chaque etape separement et dit laquelle echoue.
        ///
        /// Pourquoi ce detour. Un plantage dans un <c>eval</c> rend « Index was outside the
        /// bounds of the array » — sans fichier, sans ligne, sans pile d'appels. Un rapport
        /// qui plante en entier ne dit donc pas OU il a plante, et on corrige a l'aveugle.
        /// Ce point d'entree separe les etapes pour que l'echec se localise tout seul.
        /// C'est le meme principe que le reste du chantier : une mesure qui ne conclut pas
        /// se decoupe jusqu'a ce qu'elle conclue.
        /// </summary>
        public static string Diagnostic()
        {
            var sb = new StringBuilder();
            var pieces = new List<Piece>();

            // Etape 0, et elle n'est pas decorative : un eval lance juste apres un recompile
            // peut repondre depuis l'ANCIEN assembly, parce que le rechargement de domaine
            // n'est pas termine. Sans cette ligne, on corrige un code qui n'est pas celui
            // qui tourne — et on croit que le correctif n'a pas marche.
            Etape(sb, "0. Fraicheur de l'assembly", () =>
            {
                string cs = Application.dataPath + "/Editor/SonderPlanchePierre.cs";
                string dll = System.IO.Path.GetFullPath(Application.dataPath + "/../Library/ScriptAssemblies/Assembly-CSharp-Editor.dll");
                System.DateTime tcs = System.IO.File.GetLastWriteTime(cs);
                System.DateTime tdll = System.IO.File.GetLastWriteTime(dll);
                return "cs=" + tcs.ToString("HH:mm:ss") + "  dll=" + tdll.ToString("HH:mm:ss")
                     + (tdll > tcs ? "  -> A JOUR" : "  -> PERIME : l'assembly ne contient PAS la modification");
            });

            Etape(sb, "1. Charger la palette", () => { pieces = Charger(DOSSIER_PALETTE, "TX Tileset Stone Ground", "SG"); return pieces.Count + " pieces"; });

            Etape(sb, "2. Chemin de texture", () =>
            {
                if (pieces.Count == 0) return "aucune piece";
                var p = pieces[0];
                return p.nom + "  chemin=" + p.cheminTexte + "  rect=" + p.x + "," + p.y + " " + p.w + "x" + p.h;
            });

            Etape(sb, "3. TexteDe", () =>
            {
                Texture2D t = TexteDe(pieces[0]);
                return t == null ? "NULL" : t.name + " " + t.width + "x" + t.height + " readable=" + t.isReadable;
            });

            Etape(sb, "4. LectureTuiles.Ouvrir", () =>
            {
                LectureTuiles.Ouvrir(TexteDe(pieces[0]));
                Texture2D t = TexteDe(pieces[0]);
                return t == null ? "NULL apres ouvrir" : t.name + " readable=" + t.isReadable;
            });

            Etape(sb, "5. PartOpaque (1re piece)", () => { var p = pieces[0]; return "'" + PartOpaque(p, p.w, p.h) + "'"; });
            Etape(sb, "6. LumMoyenne (1re piece)", () => { var p = pieces[0]; return "'" + LumMoyenne(p, p.w, p.h) + "'"; });

            Etape(sb, "7. Indices de toutes les pieces", () =>
            {
                var mauvais = new List<string>();
                foreach (var p in pieces) if (p.indice < 0) mauvais.Add(p.nom);
                return mauvais.Count == 0 ? pieces.Count + " indices valides"
                                          : "INDICES NEGATIFS : " + string.Join(", ", mauvais.ToArray());
            });

            Etape(sb, "8. Rapport complet", () => Rapport().Length + " caracteres");
            Etape(sb, "9. PNG zoome", () => EcrirePlancheZoomee(4, true));
            Etape(sb, "10. Restauration des imports", () => { LectureTuiles.FermerTout(); return "fait"; });

            return sb.ToString();
        }

        static void Etape(StringBuilder sb, string nom, System.Func<string> action)
        {
            try
            {
                sb.AppendLine("  OK    " + nom + " : " + action());
            }
            catch (System.Exception e)
            {
                sb.AppendLine("  ECHEC " + nom + " : " + e.GetType().Name + " : " + e.Message);
                sb.AppendLine("        " + (e.StackTrace ?? "(pas de pile)").Replace("\n", "\n        "));
            }
        }

        [MenuItem("Caution Anomaly/8. Sonder la planche de pierre")]
        public static void Menu()
        {
            Debug.Log(Rapport());
        }

        [MenuItem("Caution Anomaly/9. Ecrire la planche de pierre zoomee")]
        public static void MenuZoom()
        {
            Debug.Log(EcrirePlancheZoomee(4, true));
        }

        [MenuItem("Caution Anomaly/10. Ecrire la planche d'herbe zoomee")]
        public static void MenuZoomHerbe()
        {
            Debug.Log(EcrirePlancheHerbe(4, true));
        }

        [MenuItem("Caution Anomaly/11. Formes des pieces de bord d'herbe")]
        public static void MenuFormesHerbe()
        {
            Debug.Log(RapportFormesHerbe("_"));
        }
    }
}
