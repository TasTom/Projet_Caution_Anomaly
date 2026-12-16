using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : QUELLE VARIANTE DE MUR EST POSEE, cellule par cellule ?
    ///
    /// Le masque « y a-t-il un mur au sud » a ete ecrit, il rapporte 61 faces et 72 cretes,
    /// et pourtant le profil de valeur de la capture est IDENTIQUE AU CARACTERE PRES a ce
    /// qu'il etait avant. Deux mesures qui ne concordent pas, donc l'une des deux est fausse
    /// et il faut savoir laquelle avant de toucher a quoi que ce soit.
    ///
    /// Cette sonde lis la VERITE de la scene : pour chaque cellule d'enceinte, le nom de la
    /// tuile posee, et l'etat de son voisin sud. Elle dit si le masque a vraiment choisi,
    /// ou s'il a choisi la meme chose partout — ce qui est le mode d'echec le plus probable,
    /// et le seul qui produirait un rendu inchange.
    /// </summary>
    public static class SonderLesVariantesDuMur
    {
        const int CX = 75, CY = 14;
        const int DEMI = 14;
        const int TAILLE = 150;

        public static string Rapport()
        {
            var sb = new StringBuilder();

            var go = GameObject.Find("Camp_Mur");
            if (go == null) { sb.AppendLine("Camp_Mur introuvable."); return sb.ToString(); }

            var tm = go.GetComponent<Tilemap>();
            if (tm == null) { sb.AppendLine("pas de Tilemap."); return sb.ToString(); }

            // Le plan, pour savoir qui a un voisin sud.
            var plan = GenerateurForet.GenererLePlan();
            bool estEnceinte(int x, int y)
            {
                if (x < 0 || y < 0 || x >= TAILLE || y >= TAILLE) return false;
                return plan[x, y].nature == GenerateurForet.Nature.Enceinte;
            }

            sb.AppendLine("=== CE QUI EST REELLEMENT POSE ===");
            sb.AppendLine();

            int faces = 0, cretes = 0, autres = 0, incoherents = 0;

            for (int y = CY - DEMI; y <= CY + DEMI; y++)
                for (int x = CX - DEMI; x <= CX + DEMI; x++)
                {
                    if (!estEnceinte(x, y)) continue;

                    var t = tm.GetTile(new Vector3Int(x, y, 0));
                    if (t == null) { autres++; continue; }

                    string nom = t.name;
                    bool estCouvert = nom.Contains("couvert");

                    if (estCouvert) cretes++; else faces++;

                    // LE CONTROLE QUI COMPTE : la variante posee correspond-elle au plan ?
                    bool murAuSud = estEnceinte(x, y - 1);
                    bool attenduCouvert = murAuSud;

                    if (estCouvert != attenduCouvert) incoherents++;
                }

            sb.AppendLine("  tuiles exposees  : " + faces);
            sb.AppendLine("  tuiles couvertes : " + cretes);
            sb.AppendLine("  sans tuile       : " + autres);
            sb.AppendLine("  INCOHERENTES     : " + incoherents
                        + "   (la variante ne correspond pas au plan)");
            sb.AppendLine();

            if (incoherents > 0)
            {
                sb.AppendLine("  >>> Le masque ne choisit pas ce qu'il doit. Regarder");
                sb.AppendLine("      `estEnceinte(x, y - 1)` dans PoserLeMurDuCamp.");
            }
            else
            {
                sb.AppendLine("  Le masque est coherent avec le plan. Si le rendu ne change");
                sb.AppendLine("  pas, c'est donc l'AFFICHAGE des tuiles couvertes qui ne fait");
                sb.AppendLine("  pas son travail — et le suspect est l'ALPHA : une tuile");
                sb.AppendLine("  transparente dont la zone de face reste OPAQUE NOIRE, ou");
                sb.AppendLine("  dont le sprite est importe sans alpha.");
            }
            sb.AppendLine();

            // --- la transparence, verifiee a la source ---------------------------
            sb.AppendLine("=== TRANSPARENCE DES TUILES COUVERTES ===");
            sb.AppendLine();

            for (int i = 0; i < 4; i++)
            {
                var t = AssetDatabase.LoadAssetAtPath<TileBase>(
                    $"Assets/TileSheet/Mur3D/mur3d_couvert_{i}.asset") as Tile;
                if (t == null) { sb.AppendLine("  couvert_" + i + " : ABSENT"); continue; }

                var sp = t.sprite;
                if (sp == null) { sb.AppendLine("  couvert_" + i + " : sans sprite"); continue; }

                var importeur = AssetImporter.GetAtPath(
                    AssetDatabase.GetAssetPath(sp)) as TextureImporter;

                bool lisible = sp.texture != null && sp.texture.isReadable;

                // On lit le pixel du MILIEU de la zone de face. S'il est opaque, la
                // variante couverte ne cache rien, et le masque ne sert a rien.
                string etat = "lecture impossible (texture non lisible)";
                if (lisible)
                {
                    // La zone de face est, dans le sprite, entre la ligne 32 et 95 en partant
                    // du HAUT de l'image ; en coordonnees texture, depuis le bas, c'est 0..63.
                    var c = sp.texture.GetPixel(sp.texture.width / 2, 32);
                    etat = "alpha au milieu de la face = " + c.a.ToString("0.00")
                         + (c.a < 0.05f ? "   OK transparent" : "   !!! OPAQUE");
                }

                sb.AppendLine("  couvert_" + i + " : " + etat);
                sb.AppendLine("      import : alphaIsTransparency="
                            + (importeur != null ? importeur.alphaIsTransparency.ToString() : "?")
                            + "  compression=" + (importeur != null ? importeur.textureCompression.ToString() : "?")
                            + "  compresse=" + (sp.texture != null ? sp.texture.isReadable.ToString() : "?"));
            }

            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/43. Sonder les variantes du mur")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
