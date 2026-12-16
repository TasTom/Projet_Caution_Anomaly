using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde de diagnostic : lit les BORDS REELLS de chaque tuile du pack, pixel par pixel.
    ///
    /// Pourquoi ce fichier existe. PoseDesBords doit choisir la bonne piece pour chaque
    /// cellule, et pour cela il lui faut une table « tel bord est ouvert -> telle tuile ».
    /// Cette table peut etre etablie de deux facons :
    ///
    ///   - en la DEVINANT d'apres les numeros des fichiers. C'est ce que faisait la
    ///     premiere version, et c'est faux : le pack numerote dans l'ordre de la planche
    ///     graphique, pas dans l'ordre logique des bords. La preuve est visible a l'ecran —
    ///     le camp etait un damier de pieces de bord semees au hasard.
    ///   - en la MESURANT.
    ///
    /// Ce fichier fait la seconde. Il ne modifie RIEN dans la scene : il lit des pixels et
    /// rend un rapport. C'est un outil, pas un generateur — on peut le supprimer sans rien
    /// casser, mais alors on perd la seule source de verite sur la forme des tuiles.
    ///
    /// ------------------------------------------------------------------------------
    /// CE QUE LA MESURE A ETABLI — et qui contredit les deux hypotheses precedentes.
    ///
    /// Hypothese 1, abandonnee : le pack decouperait ses tuiles par transparence. Faux. Le
    /// coin d'une tuile mesure RGBA(0,35 0,24 0,16 1,00) : entierement opaque.
    ///
    /// Hypothese 2, abandonnee : un bord serait « ferme » quand il porte un trait de joint
    /// sombre. Faux aussi, et c'est la mesure qui l'a dit — les 50 tuiles sortaient toutes
    /// fermees sur les quatre cotes, ce qui n'a aucun sens pour une planche d'auto-tile.
    ///
    /// Ce que la sonde a reellement trouve, en lisant la luminance brute d'une tuile de
    /// pierre :
    ///
    ///     cote gauche  : pixels 0-2   a 0,262  (3 px sombres)
    ///     cote droit   : pixel  31    a 0,262  (1 px sombre)
    ///     cote haut    : pixels 29-31 a 0,297  (3 px sombres)
    ///     cote bas     : pixel   0    a 0,297  (1 px)
    ///     interieur    : 0,517
    ///
    /// Autrement dit : chaque tuile porte un joint sur ses QUATRE aretes, mais ce joint est
    /// plus epais en haut et a gauche — c'est un biseau d'eclairage, pas une bordure de
    /// terrain. Les 50 pieces sont 50 variantes de MOTIF, pas une planche d'auto-tile.
    ///
    /// CONSEQUENCE, et c'est la decision de conception qui en decoule : il n'existe AUCUNE
    /// piece de bord de pierre a trouver. La table « tel bord est ouvert -> telle piece »
    /// n'existe pas dans ce pack, et la chercher est une impasse. Un bord de terrain se
    /// traite donc autrement — voir <see cref="PieceDePierre"/> dans PoseDesBords.
    /// </summary>
    public static class SonderLesTuiles
    {
        const string DOSSIER_PIERRE = "Assets/Assets Market/Pixel Art Top Down - Basic/Tile Palette/TP Stone Ground";
        const string DOSSIER_HERBE  = "Assets/Assets Market/Pixel Art Top Down - Basic/Tile Palette/TP Grass";

        /// <summary>
        /// La teinte du joint du pack, mesuree et non supposee.
        ///
        /// Le paquet peint son joint en RGBA(0,35 0,24 0,16) — un brun tres sombre, de
        /// luminance 0,26. La pierre, elle, tourne autour de 0,52, et les fleurs de
        /// l'herbe montent a 0,6. Seuil a mi-chemin, donc, et volontairement bas : un
        /// seuil trop haut raterait le joint, un seuil trop bas prendrait les pierres
        /// sombres du motif pour du joint.
        /// </summary>
        const float LUMINANCE_JOINT = 0.34f;

        /// <summary>Assombrit la pierre sans atteindre le joint : nuances internes du motif.</summary>
        const float LUMINANCE_PIERRE = 0.44f;

        /// <summary>Le masque des bords : 1 = est, 2 = nord, 4 = ouest, 8 = sud.</summary>
        public struct Bords
        {
            public bool est, nord, ouest, sud;

            public int Masque()
            {
                int m = 0;
                if (est) m |= 1;
                if (nord) m |= 2;
                if (ouest) m |= 4;
                if (sud) m |= 8;
                return m;
            }
        }

        /// <summary>Rapport complet sur les tuiles de pierre : leurs quatre aretes, en clair.</summary>
        public static string RapportPierre()
        {
            var sb = new StringBuilder();
            var liste = Charger(DOSSIER_PIERRE, "TX Tileset Stone Ground");

            sb.AppendLine("=== TX Tileset Stone Ground : " + liste.Count + " pieces ===");
            sb.AppendLine("Pour chaque piece : les quatre aretes en clair.");
            sb.AppendLine("  '.' = pierre claire   '-' = pierre sombre   '#' = joint");
            sb.AppendLine("Lecture faite en NON COMPRESSE : en DXT5, le joint se confond avec la pierre.");
            sb.AppendLine();

            foreach (var t in liste)
            {
                LectureTuiles.Ouvrir(t.sprite.texture);
                sb.AppendLine(NomCourt(t) + "  " + Bandeau(t));
            }

            LectureTuiles.FermerTout();
            return sb.ToString();
        }

        /// <summary>Rapport sur les pieces de bord d'herbe — celles qui, elles, existent vraiment.</summary>
        public static string RapportHerbe()
        {
            var sb = new StringBuilder();
            var liste = Charger(DOSSIER_HERBE, "TX Tileset Grass_");

            sb.AppendLine("=== TX Tileset Grass (pieces de bord) : " + liste.Count + " pieces ===");
            sb.AppendLine("  '.' = interieur   '#' = bord marque");
            sb.AppendLine();

            foreach (var t in liste)
            {
                LectureTuiles.Ouvrir(t.sprite.texture);
                sb.AppendLine(NomCourt(t) + "  " + Bandeau(t));
            }

            LectureTuiles.FermerTout();
            return sb.ToString();
        }

        /// <summary>
        /// Le tour d'une tuile, en une ligne : arete haute, basse, gauche et droite lues
        /// pixel par pixel. C'est la lecture la plus directe possible — pas de seuil
        /// agrege, pas de masque deduit, juste ce qu'il y a.
        /// </summary>
        static string Bandeau(Tile t)
        {
            Vector2Int taille = LectureTuiles.Taille(t);
            if (taille.x == 0)
                return "(sprite illisible)";

            var sb = new StringBuilder();
            sb.Append("haut[");
            for (int x = 0; x < taille.x; x++) sb.Append(Symbole(t, x, taille.y - 1));
            sb.Append("] bas[");
            for (int x = 0; x < taille.x; x++) sb.Append(Symbole(t, x, 0));
            sb.Append("] gauche[");
            for (int y = 0; y < taille.y; y++) sb.Append(Symbole(t, 0, y));
            sb.Append("] droite[");
            for (int y = 0; y < taille.y; y++) sb.Append(Symbole(t, taille.x - 1, y));
            sb.Append("]");

            return sb.ToString();
        }

        static char Symbole(Tile t, int px, int py)
        {
            float lum = LectureTuiles.Luminance(t, px, py);
            if (lum < 0f) return '?';
            if (lum < LUMINANCE_JOINT) return '#';
            if (lum < LUMINANCE_PIERRE) return '-';
            return '.';
        }

        /// <summary>
        /// Lit les quatre bords d'une tuile et rend le masque correspondant. Un bord est
        /// FERME s'il porte le joint sur une majorite de ses pixels.
        ///
        /// Reserve importante : mesure faite, ce masque vaut 15 pour les 50 pieces de
        /// pierre — elles portent toutes un joint sur leurs quatre aretes. Le masque n'est
        /// donc PAS utilisable pour choisir une piece de bord de pierre. Il reste utile
        /// pour les pieces d'herbe, ou la distinction existe vraiment.
        /// </summary>
        public static Bords LireBords(Tile t)
        {
            var b = new Bords();
            Vector2Int taille = LectureTuiles.Taille(t);
            if (taille.x == 0) return b;

            b.nord  = EstFerme(t, 0, taille.y - 1, taille.x, true);
            b.sud   = EstFerme(t, 0, 0,          taille.x, true);
            b.ouest = EstFerme(t, 0, 0,          taille.y, false);
            b.est   = EstFerme(t, taille.x - 1, 0, taille.y, false);

            return b;
        }

        /// <summary>Vrai si l'arete porte majoritairement le trait de joint.</summary>
        static bool EstFerme(Tile t, int x, int y, int longueur, bool horizontal)
        {
            if (!LectureTuiles.OuvrirSiBesoin(t)) return false;

            const float PART = 0.55f;
            int joints = 0;

            for (int i = 0; i < longueur; i++)
            {
                float lum = horizontal ? LectureTuiles.Luminance(t, x + i, y)
                                       : LectureTuiles.Luminance(t, x, y + i);
                if (lum >= 0f && lum < LUMINANCE_JOINT) joints++;
            }

            return longueur > 0 && (float)joints / longueur >= PART;
        }

        /// <summary>Table masque -> pieces, telle que la mesure la donne. Sert de controle.</summary>
        public static string RapportDesMasques()
        {
            var sb = new StringBuilder();

            foreach (var couple in new[] { new[] { DOSSIER_PIERRE, "TX Tileset Stone Ground" },
                                           new[] { DOSSIER_HERBE,  "TX Tileset Grass_" } })
            {
                var liste = Charger(couple[0], couple[1]);
                var parMasque = new Dictionary<int, List<string>>();

                foreach (var t in liste)
                {
                    LectureTuiles.Ouvrir(t.sprite.texture);
                    int m = LireBords(t).Masque();
                    if (!parMasque.ContainsKey(m)) parMasque[m] = new List<string>();
                    parMasque[m].Add(NomCourt(t));
                }

                LectureTuiles.FermerTout();

                var cles = new List<int>(parMasque.Keys);
                cles.Sort();
                sb.AppendLine("=== " + couple[1] + " (" + liste.Count + " pieces) ===");
                foreach (int m in cles)
                    sb.AppendLine("  masque " + m.ToString().PadLeft(2) + "  ->  " + parMasque[m].Count
                                + " piece(s) : " + string.Join(", ", parMasque[m].ToArray()));
            }

            return sb.ToString();
        }

        static string NomCourt(Tile t)
        {
            return t.name.Replace("TX Tileset ", "").PadRight(28);
        }

        static List<Tile> Charger(string dossier, string prefixe)
        {
            var liste = new List<Tile>();

            foreach (string guid in AssetDatabase.FindAssets("t:TileBase", new[] { dossier }))
            {
                string chemin = AssetDatabase.GUIDToAssetPath(guid);
                string nom = System.IO.Path.GetFileNameWithoutExtension(chemin);
                if (!nom.StartsWith(prefixe)) continue;

                var t = AssetDatabase.LoadAssetAtPath<Tile>(chemin);
                if (t != null && t.sprite != null) liste.Add(t);
            }

            liste.Sort((a, b) => Numero(a.name).CompareTo(Numero(b.name)));
            return liste;
        }

        static int Numero(string nom)
        {
            int i = nom.Length - 1;
            while (i >= 0 && char.IsDigit(nom[i])) i--;
            return int.TryParse(nom.Substring(i + 1), out int n) ? n : -1;
        }

        // ------------------------------------------------------------------
        // Point d'entree Unity
        // ------------------------------------------------------------------

        [MenuItem("Caution Anomaly/6. Sonder les tuiles du pack")]
        public static void MenuSonder()
        {
            Debug.Log(RapportPierre());
            Debug.Log(RapportDesMasques());
        }
    }
}
