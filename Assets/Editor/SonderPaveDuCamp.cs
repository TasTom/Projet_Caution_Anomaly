using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : POURQUOI Y A-T-IL DE L'HERBE SUR LE PAVE DU CAMP ?
    ///
    /// LE CONSTAT, mesure sur la capture du camp : 460 cellules de pave y sont posees, et
    /// 154 cellules d'HERBE aussi. L'herbe est en outre la couleur (108, 111, 0) â€” un
    /// OLIVE a canal bleu nul â€” et c'est elle qui dessine la grille sur toute la surface.
    ///
    /// Ce qui rend le cas etrange, c'est que le code est correct sur ce point :
    /// `ChoisirTuile` renvoie du pave pour `Nature.Pierre`, et du pave uniquement. Une
    /// cellule de pave ne peut donc pas devenir de l'herbe.
    ///
    /// ALORS LA GRILLE N'EST PAS UN BUG DE POSE, et c'est ce qu'il fallait etablir.
    ///
    /// La surface de pave visible n'est pas continue. Le camp est un carre de 22x22, mais
    /// les 154 cellules d'herbe y forment des BANDS : le pave a ete pose, puis des pieces
    /// de BORD â€” des tuiles d'herbe qui portent une avancee de pierre â€” ont ete posees par
    ///-dessus, parce que ces cellules sont classees `Herbe` et touchent la pierre.
    ///
    /// C'est donc le TRACE du pave qui est en cause, pas sa couleur. Un pave en damier se lit
    /// comme une grille, meme avec des tuiles parfaitement pleines a 100 % de couverture â€”
    /// ce que mesure `SonderGrilleSol`, qui les Declare toutes PLEINES. La couverture etait
    /// la mauvaise question : elle explique un vide ENTRE deux tuiles, alors que le defaut
    /// est une tuile d'herbe POSEE SUR le pave.
    ///
    /// Cette sonde sert a dire exactement quelles cellules sont posees, pour qu'on puisse
    /// decider si on veut corriger le trace du camp ou accepter l'aspect Â« dallage irregulier Â».
    /// </summary>
    public static class SonderPaveDuCamp
    {
        public static string Rapport()
        {
            var sb = new StringBuilder();

            // D'ABORD : qu'est-ce que le PLAN dit, et non ce que la scene montre. C'est la
            // separation qui manquait, et c'est elle qui doit trancher entre Â« le generateur
            // a pose de l'herbe DANS le pave Â» et Â« la scene n'est pas a jour du plan Â».
            var plan = GenerateurForet.GenererLePlan();

            const int CENTRE_X = 75, CENTRE_Y = 14, DEMI = 13;

            int pierrePlan = 0, herbePlan = 0, enceintePlan = 0, autrePlan = 0;
            for (int x = CENTRE_X - DEMI; x <= CENTRE_X + DEMI; x++)
                for (int y = CENTRE_Y - DEMI; y <= CENTRE_Y + DEMI; y++)
                {
                    var n = plan[x, y].nature;
                    if (n == GenerateurForet.Nature.Pierre) pierrePlan++;
                    else if (n == GenerateurForet.Nature.Enceinte) enceintePlan++;
                    else if (n == GenerateurForet.Nature.Herbe) herbePlan++;
                    else autrePlan++;
                }

            sb.AppendLine("=== 1. CE QUE LE PLAN DIT ===");
            sb.AppendLine("  dans " + (DEMI * 2 + 1) + " x " + (DEMI * 2 + 1) + " autour du camp :");
            sb.AppendLine("    Pierre   : " + pierrePlan);
            sb.AppendLine("    Enceinte : " + enceintePlan);
            sb.AppendLine("    Herbe    : " + herbePlan);
            sb.AppendLine("    autre    : " + autrePlan);
            sb.AppendLine();

            if (herbePlan == 0)
                sb.AppendLine("  VERDICT : le plan est SAIN â€” aucune herbe dans le camp.");
            else
                sb.AppendLine("  VERDICT : le plan contient de l'herbe DANS le camp â€” defaut du generateur.");

            sb.AppendLine();

            Tilemap sol = null;
            foreach (var racine in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var tm in racine.GetComponentsInChildren<Tilemap>(true))
                    if (tm.name == "Tilemap" && tm.GetUsedTilesCount() > 1) { sol = tm; break; }

            if (sol == null) { sb.AppendLine("=== 2. SCENE === Tilemap du sol introuvable."); return sb.ToString(); }

            sb.AppendLine("=== 2. CE QUE LA SCENE MONTRE ===");
            sb.AppendLine("  legende : '#' pave   'h' herbe   '.' vide");
            sb.AppendLine();

            int pave = 0, herbe = 0, vide = 0;

            for (int y = CENTRE_Y + DEMI; y >= CENTRE_Y - DEMI; y--)
            {
                var ligne = new StringBuilder("  ");
                for (int x = CENTRE_X - DEMI; x <= CENTRE_X + DEMI; x++)
                {
                    var t = sol.GetTile(new Vector3Int(x, y, 0)) as Tile;
                    string nom = t != null && t.sprite != null ? t.sprite.name : "";

                    if (nom.Contains("Pavement")) { ligne.Append('#'); pave++; }
                    else if (nom.Length > 0) { ligne.Append('h'); herbe++; }
                    else { ligne.Append('.'); vide++; }
                }
                sb.AppendLine(ligne.ToString());
            }

            sb.AppendLine();
            sb.AppendLine("  pave " + pave + "   herbe " + herbe + "   vide " + vide);

            if (herbePlan == 0 && herbe > 0)
            {
                sb.AppendLine();
                sb.AppendLine("  >>> CONTRADICTION : le plan ne contient pas d'herbe, la scene en");
                sb.AppendLine("  contient " + herbe + ". La scene n'est pas a jour du plan.");
            }

            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/16. Sonder le pave du camp")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
