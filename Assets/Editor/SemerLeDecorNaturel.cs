using System.Text;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Seme le decor naturel : pierres et fleurs, sur l'HERBE.
    ///
    /// POURQUOI CE DECOR, et ce qu'il fait pour le jeu.
    ///
    /// La foret est faite de trois choses : des arbres, de l'herbe, et un sentier. C'est
    /// suffisant pour un fond, pas pour un lieu — l'oeil n'a rien ou se poser entre deux
    /// troncs, et le sol vert reste une surface uniforme sur des dizaines de cellules.
    ///
    /// Deux pieces suffisent a corriger cela, et chacune a un role precis :
    ///
    ///     PIERRE   casse la monotonie. Un caillou isole dit « ce coin n'est pas entretenu »
    ///              et marque les carrefours, la ou le sentier se separe.
    ///
    ///     FLEURS   dit au joueur qu'une zone est SURE. C'est le vocabulaire du genre depuis
    ///              toujours : les jeux semettent des fleurs la ou il n'y a pas de danger,
    ///              et le joueur l'apprend sans qu'on le lui dise. C'est un repere, pas une
    ///              decoration.
    ///
    /// OU ILS SE POSENT, ET OU ILS NE SE POSENT PAS.
    ///
    ///   - sur l'HERBE uniquement, jamais sur le pave du camp ni sur le sentier. Une fleur
    ///     au milieu d'une place pavee se lit comme un oubli d'assemblage ;
    ///   - PAS sur une cellule de mur : le sol sous les arbres existe, mais y semer du
    ///     decor le rend visible a travers les trouees, et brouille la lecture de la foret ;
    ///   - PAS dans les clairieres, qui sont les zones de combat : un decor qui se pose la
    ///     ou l'on se bat devient un obstacle visuel au pire moment.
    ///
    /// La densite est faible a dessein — quelques pour cent des cellules d'herbe. Le decor
    /// naturel qui couvre la moitie du sol n'est plus du decor, c'est une texture, et il
    /// coute un GameObject par cellule dans une cible WebGL.
    /// </summary>
    public static class SemerLeDecorNaturel
    {
        const string DOSSIER_PROPS = "Assets/Characters/Props";
        const string NOM_RACINE = "Foret_Decor";

        const int TAILLE = 150;

        /// <summary>
        /// Densite du semis : une cellule d'herbe sur N recoit quelque chose.
        ///
        /// 34 pour les pierres, 22 pour les fleurs : environ 3 % et 4,5 % des cellules
        /// d'herbe, soit un decor tous les cinq a sept pas. Au-dela, la foret se lit comme
        /// un champ de cailloux ; en deca, le decor ne se voit pas et ne sert a rien.
        /// </summary>
        const int DENSITE_PIERRE = 34;
        const int DENSITE_FLEURS = 22;

        /// <summary>
        /// Le rayon ou l'on ne seme rien autour du camp.
        ///
        /// Le camp est un lieu BATI : une fleur poussee dans son pave, ou un caillou contre
        /// son mur, se lirait comme un manque de soin. On laisse donc une couronne de sol
        /// nu autour de l'enceinte, et le decor commence au-dela.
        /// </summary>
        const int RAYON_CAMP = 16;

        [MenuItem("Caution Anomaly/47. Semer le decor naturel")]
        public static void Menu() { Debug.Log(Semer()); }

        public static string Semer()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== DECOR NATUREL : PIERRES ET FLEURS ===");
            sb.AppendLine();

            var plan = GenerateurForet.GenererLePlan();

            var pierre = Charger("pierre");
            var fleurs = Charger("fleurs");

            if (pierre == null && fleurs == null)
            {
                sb.AppendLine("Aucun sprite de decor.");
                sb.AppendLine("Les generer : python Tools/comfyui/generer_les_props.py");
                sb.AppendLine("puis les preparer : python Tools/comfyui/preparer_prop.py");
                return sb.ToString();
            }

            sb.AppendLine("  pierre : " + (pierre != null ? "ok" : "ABSENTE"));
            sb.AppendLine("  fleurs : " + (fleurs != null ? "ok" : "ABSENTES"));
            sb.AppendLine();

            var racine = TrouverOuCreer(NOM_RACINE);
            for (int i = racine.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(racine.transform.GetChild(i).gameObject);

            // Les clairieres : les zones ouvertes de la foret, ou l'on se bat.
            var clairieres = TrouverLesClairieres();

            if (clairieres.Length == 0)
            {
                sb.AppendLine("  >>> AUCUNE CLAIRIERE CONNUE. Le decor serait seme jusque");
                sb.AppendLine("      dans les zones de combat. Regenerer la foret d'abord");
                sb.AppendLine("      (menu 5), qui remplit la liste.");
                return sb.ToString();
            }

            sb.AppendLine("  clairieres a proteger : " + clairieres.Length);

            int cxp = 75, cyp = 14;
            int pierres = 0, fleursPosees = 0, refuses = 0;

            var alea = new System.Random(GenerateurForet.GRAINE + 7);

            for (int x = 0; x < TAILLE; x++)
                for (int y = 0; y < TAILLE; y++)
                {
                    var nature = plan[x, y].nature;

                    // L'HERBE SEULE. Ni le pave, ni le sentier, ni les murs.
                    bool herbe = nature == GenerateurForet.Nature.Herbe
                              || nature == GenerateurForet.Nature.Fleurie;
                    if (!herbe) continue;

                    // La couronne autour du camp reste nue.
                    if (Mathf.Abs(x - cxp) <= RAYON_CAMP && Mathf.Abs(y - cyp) <= RAYON_CAMP)
                    { refuses++; continue; }

                    // Les clairieres sont les zones de combat : pas de decor dedans.
                    if (DansUneClairiere(clairieres, x, y)) { refuses++; continue; }

                    int tirage = alea.Next(DENSITE_PIERRES_ET_FLEURS);

                    if (tirage == 0 && pierre != null)
                    {
                        if (Poser(pierre, racine.transform, x, y, 1.1f)) pierres++;
                    }
                    else if (tirage == DENSITE_PIERRES_ET_FLEURS / 2 && fleurs != null)
                    {
                        if (Poser(fleurs, racine.transform, x, y, 1.0f)) fleursPosees++;
                    }
                }

            sb.AppendLine("  pierres posees : " + pierres);
            sb.AppendLine("  fleurs posees  : " + fleursPosees);
            sb.AppendLine("  cellules laissees nues : " + refuses
                        + "   (camp et clairieres)");
            sb.AppendLine();
            sb.AppendLine("  Les deux densites sont FAIBLES a dessein : un decor qui couvre");
            sb.AppendLine("  la moitie du sol n'est plus du decor, c'est une texture — et");
            sb.AppendLine("  chaque piece est un GameObject de plus dans une cible WebGL.");

            return sb.ToString();
        }

        /// <summary>La densite, exprimee comme « une cellule sur N ».</summary>
        const int DENSITE_PIERRES_ET_FLEURS = 30;

        static Sprite Charger(string nom)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>($"{DOSSIER_PROPS}/{nom}.png");
        }

        static bool Poser(Sprite s, Transform parent, int x, int y, float echelle)
        {
            if (s == null) return false;

            var objet = new GameObject(s.name);
            Undo.RegisterCreatedObjectUndo(objet, "Semer " + s.name);
            objet.transform.SetParent(parent, false);

            // Une DEMI-CELLULE de decalage, comme les props du camp : un objet pose sur un
            // coin de case chevauche quatre cellules, et les sprites voisins se coupent.
            objet.transform.position = new Vector3(x + 0.5f, y + 0.5f, 0f);

            var rendu = objet.AddComponent<SpriteRenderer>();
            rendu.sprite = s;
            rendu.sortingLayerName = "Props";

            // Le decor naturel se melange aux arbres : une fleur doit pouvoir passer
            // DERRIERE un tronc. On le met donc au meme rang que les props, et le tri par Y
            // du renderer fait le reste.
            rendu.sortingOrder = 0;

            objet.transform.localScale = new Vector3(echelle, echelle, 1f);
            return true;
        }

        /// <summary>
        /// Les clairieres posees par la generation de la foret.
        ///
        /// On les lit depuis `PoserLaForet.DernieresClairieres`, qui est la SEULE source qui
        /// dise ou elles sont. Ce ne sont pas des objets de la scene : c'est un masque
        /// calcule pendant la generation, et garde en memoire.
        ///
        /// La premiere version de cet outil cherchait des GameObjects nommes
        /// « Clairiere_ ». Ils n'existent pas — la liste revenait vide, et le decor se semait
        /// donc AUSSI dans les zones de combat. Un filtre qui ne trouve rien ne leve aucune
        /// erreur : il laisse simplement passer ce qu'il devait arreter.
        /// </summary>
        static Vector2Int[] TrouverLesClairieres()
        {
            return PoserLaForet.DernieresClairieres.ToArray();
        }

        static bool DansUneClairiere(Vector2Int[] clairieres, int x, int y)
        {
            if (clairieres == null) return false;

            for (int i = 0; i < clairieres.Length; i++)
            {
                float dx = x - clairieres[i].x;
                float dy = y - clairieres[i].y;
                if (dx * dx + dy * dy <= 36f) return true;   // rayon 6 cellules
            }
            return false;
        }

        static GameObject TrouverOuCreer(string nom)
        {
            var trouve = GameObject.Find(nom);
            if (trouve != null) return trouve;

            var racine = UnityEngine.SceneManagement.SceneManager
                .GetActiveScene().GetRootGameObjects();
            for (int i = 0; i < racine.Length; i++)
                if (racine[i].name == "Grid")
                {
                    var neuf = new GameObject(nom);
                    neuf.transform.SetParent(racine[i].transform, false);
                    return neuf;
                }

            return new GameObject(nom);
        }
    }
}
