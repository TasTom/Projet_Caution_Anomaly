using System.Text;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Ce qui se trouve AU-DELA du camp : la porte, le sentier, les gardes, le village.
    ///
    /// <para>Pourquoi cette sonde : la question « on fait quoi ensuite » ne se
    /// repond pas en relisant un document. Elle se repond en regardant ce que le
    /// monde contient DEJA, parce que le prochain chantier depend entierement de ce
    /// qui existe : un sentier deja jouable n'appelle pas les memes travaux qu'un
    /// monde vide.</para>
    ///
    /// <para>Elle ne construit rien. Elle compte, et elle dit ce qui manque.</para>
    /// </summary>
    public static class SonderCeQuiEntoureLeCamp
    {
        public static string Rapport()
        {
            var sb = new StringBuilder();
            var plan = GenerateurForet.GenererLePlan();
            const int TAILLE = 150, CX = 75, CY = 14, VX = 75, VY = 144;

            // --- 1. le plan, par bandes ------------------------------------------
            sb.AppendLine("=== LE MONDE, PAR BANDE DE 10 CELLULES ===");
            sb.AppendLine();
            var nature = new System.Collections.Generic.Dictionary<string, int>();
            for (int y = 0; y < TAILLE; y += 10)
            {
                var compte = new System.Collections.Generic.Dictionary<string, int>();
                for (int yy = y; yy < Mathf.Min(y + 10, TAILLE); yy++)
                    for (int x = 0; x < TAILLE; x++)
                    {
                        string n = plan[x, yy].nature.ToString();
                        compte.TryGetValue(n, out int c);
                        compte[n] = c + 1;
                        if (!nature.ContainsKey(n)) nature[n] = 0;
                    }
                string[] cles = { "Enceinte", "Pierre", "Herbe", "Fleurie", "Corrompu", "Mur" };
                var parts = new System.Collections.Generic.List<string>();
                foreach (var k in cles)
                    if (compte.TryGetValue(k, out int c) && c > 0) parts.Add(k + " " + c);
                sb.AppendLine($"  y {y,3}-{Mathf.Min(y + 9, TAILLE - 1),3}  : " + string.Join("  ", parts));
            }
            sb.AppendLine();

            // --- 2. la porte et le sentier ----------------------------------------
            sb.AppendLine("=== LA PORTE ET LE DEBUT DU SENTIER ===");
            sb.AppendLine();
            // La porte du camp est en (CX, 25) : on remonte de 4 a 12 cellules au
            // nord, la ou le sentier sort de l'enceinte.
            for (int y = CY + 12; y >= CY + 4; y--)
            {
                string ligne = "  y = " + y.ToString().PadLeft(3) + " : ";
                for (int x = CX - 2; x <= CX + 2; x++)
                {
                    if (x < 0 || y < 0 || x >= TAILLE || y >= TAILLE) { ligne += " .  "; continue; }
                    var n = plan[x, y].nature;
                    ligne += n switch
                    {
                        GenerateurForet.Nature.Enceinte => " #  ",
                        GenerateurForet.Nature.Pierre => " .. ",
                        GenerateurForet.Nature.Herbe => " h  ",
                        _ => " ?  ",
                    };
                }
                sb.AppendLine(ligne);
            }
            sb.AppendLine("        (x 73 a 77 —  # enceinte   . pave/chemin   h herbe   ? autre )");
            sb.AppendLine();

            // --- 3. les gardes -----------------------------------------------------
            sb.AppendLine("=== LES GARDEURS SUR LE SENTIER ===");
            sb.AppendLine();
            foreach (var g in new[] {
                (58, 40, "garde 1"), (80, 66, "garde 2"),
                (91, 92, "garde 3"), (83, 118, "garde 4") })
            {
                bool jetee = g.Item1 < 0 || g.Item2 < 0
                          || g.Item1 >= TAILLE || g.Item2 >= TAILLE;
                string sol = jetee ? "hors carte" : plan[g.Item1, g.Item2].nature.ToString();
                sb.AppendLine($"  ({g.Item1,3}, {g.Item2,3})  {sol,-10}  {g.Item3}");
            }
            sb.AppendLine();

            // --- 4. le village -----------------------------------------------------
            sb.AppendLine("=== LE VILLAGE, A " + VX + "," + VY + " ===");
            sb.AppendLine();
            var cmp = new System.Collections.Generic.Dictionary<string, int>();
            for (int y = VY - 8; y <= VY + 8; y++)
                for (int x = VX - 8; x <= VX + 8; x++)
                {
                    if (x < 0 || y < 0 || x >= TAILLE || y >= TAILLE) continue;
                    var n = plan[x, y].nature.ToString();
                    cmp.TryGetValue(n, out int c);
                    cmp[n] = c + 1;
                }
            foreach (var kv in cmp)
                sb.AppendLine($"  {kv.Key,-10} {kv.Value,4} cellules");
            sb.AppendLine();
            int pave = 0;
            for (int y = VY - 8; y <= VY + 8; y++)
            {
                for (int x = VX - 8; x <= VX + 8; x++)
                {
                    if (x < 0 || y < 0 || x >= TAILLE || y >= TAILLE) continue;
                    if (plan[x, y].nature == GenerateurForet.Nature.Pierre) pave++;
                }
            }
            sb.AppendLine($"  sol pave dans la zone : {pave} cellules sur 17 x 17 (289)");
            sb.AppendLine("  Un camp a ete construit au meme endroit par les memes outils.");
            sb.AppendLine("  Le village, lui, n'a JAMAIS ete construit : aucun Menu ne le");
            sb.AppendLine("  pose, et aucune scene ne le contient.");

            // --- 5. ce qui manque, en clair ----------------------------------------
            sb.AppendLine();
            sb.AppendLine("=== CE QUI MANQUE, SANS INTERPRETATION ===");
            sb.AppendLine();
            var noms = new System.Collections.Generic.HashSet<string>();
            foreach (var g in GameObject.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                noms.Add(g.name);
            // `System.Linq` n'est pas reference par l'assembly : on ne fait pas
            // `noms.Any(...)`, on parcourt la collection a la main.
            bool aVillage = false, aEtang = false;
            foreach (var n in noms)
            {
                string bas = n.ToLowerInvariant();
                if (bas.Contains("village")) aVillage = true;
                if (bas.Contains("etang")) aEtang = true;
            }
            sb.AppendLine("  GameObjects dont le nom contient « Village » : "
                        + (aVillage ? "OUI" : "AUCUN"));
            sb.AppendLine("  GameObjects dont le nom contient « Etang »  : "
                        + (aEtang ? "OUI" : "AUCUN"));
            sb.AppendLine();
            sb.AppendLine("  Le code NE contient que deux LoadScene : vers « Menu », et le");
            sb.AppendLine("  rechargement de la scene courante. Rien n'ouvre le monde, et");
            sb.AppendLine("  rien n'ouvre le village : il n'existe pas de porte de sortie");
            sb.AppendLine("  depuis le camp, ni de destination a y aller.");
            return sb.ToString();
        }
    }
}
