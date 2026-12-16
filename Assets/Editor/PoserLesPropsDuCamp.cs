using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Pose les props du camp : un autel central, des zones de travail, des tombes.
    ///
    /// POURQUOI UN OUTIL ET NON DES PLACEMENTS A LA MAIN.
    ///
    /// Parce que le camp est regenere a chaque appel de `PoserLaForet.PoserTout()` : tout ce
    /// qui est pose « a la main » disparait au prochain tirage, et il faut le remettre. Une
    /// scene regeneree n'est donc JAMAIS configuree a la main dans ce projet — meme
    /// remarque que pour la foret et l'enceinte, qui sont posees par le generateur.
    ///
    /// ET SURTOUT : une disposition de props ecrite en dur se lit comme une decoration. Un
    /// camp qui « raconte » quelque chose a des FONCTIONS — un feu au centre ou l'on se
    /// rassemble, un etabli contre un mur, des tombes dans un angle calme. C'est cette
    /// hierarchie la qui rend un lieu lisible, et elle se code en zones, pas en coordonnees.
    ///
    /// LES ZONES, et pourquoi celles-la.
    ///
    ///   - le feu de camp AU CENTRE, dans un cercle de pierres : c'est le point de
    ///     rassemblement, et un lieu ou l'on ne sait pas ou aller n'est pas un camp ;
    ///   - l'etabli et l'enclume a l'OUEST, contre l'enceinte : un travail se fait contre
    ///     un mur, pas en plein milieu ou l'on marche ;
    ///   - les tombes au NORD-EST : un angle calme, a l'ecart du passage, ce qui se lit
    ///     sans qu'on ait besoin d'un signe ;
    ///   - les caisses et les tonneaux PRES de l'enceinte et de la porte : on range ce qu'on
    ///     transporte en arrivant, et la porte reste degagee.
    ///
    /// LA PORTE RESTE LIBRE. C'est la seule contrainte de circulation, et elle est
    /// absolute : la porte est a (75, 25) et le couloir du sentier descend jusqu'a elle.
    /// Un coffre devant la porte n'est pas un coffre, c'est un bug de parcours.
    /// </summary>
    public static class PoserLesPropsDuCamp
    {
        const string DOSSIER_PROPS = "Assets/Characters/Props";
        const string NOM_RACINE = "Camp_Props";

        /// <summary>Ce qui protege le passage : la porte et le couloir de sortie.</summary>
        const int PORTE_X = 75;
        const int PORTE_Y = 25;
        const int RAYON_PROTECTION = 3;

        public static string Poser()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== POSE DES PROPS DU CAMP ===");

            // Le plan est calcule UNE FOIS et passe aux appels. `Poser` le rechargeait a
            // chaque prop — douze generations completes du plan de 150x150 pour poser douze
            // objets, soit plusieurs secondes par pose. Le plan ne change pas pendant la
            // pose ; le recalculer n'apportait rien.
            var plan = GenerateurForet.GenererLePlan();
            int cx = GenerateurForet.CAMP_X;
            int cy = 14;

            var racine = TrouverOuCreer(NOM_RACINE);
            for (int i = racine.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(racine.transform.GetChild(i).gameObject);

            int poses = 0, manques = 0;
            var parent = racine.transform;

            // --- 1. Le feu de camp, au centre ---
            //
            // LA HAUTEUR VOULUE DE CHAQUE PROP, et c'est ici qu'elle est declaree.
            //
            // Ces valeurs decrivent une HIERARCHIE : ce que le joueur enjambe sans y
            // pretendre attention, ce qu'il longe, et ce qui domine le camp. Un decor n'est
            // pas une collection d'objets de la meme taille — c'est une gradation, et le
            // joueur la lit en entrant.
            //
            // Le feu est le plus bas de tous : on passe devant, et sa lueur suffit a
            // signaler qu'il y a un feu la. Il fait 0,45 u contre 1,5 pour le joueur.
            poses += Poser(sprite("feu_camp"), parent, plan, cx + 1, cy, ref poses, ref manques, 0.45f);

            // --- 2. L'etabli, a l'ouest contre l'enceinte ---
            poses += Poser(sprite("enclume"), parent, plan, cx - 7, cy + 3, ref poses, ref manques, 0.80f);
            poses += Poser(sprite("ratelier"), parent, plan, cx - 7, cy - 2, ref poses, ref manques, 1.25f);

            // --- 3. Les tombes et les ruines, au nord-est, a l'ecart du passage ---
            poses += Poser(sprite("sacs"), parent, plan, cx + 7, cy + 5, ref poses, ref manques, 0.85f);
            poses += Poser(sprite("charrette"), parent, plan, cx + 8, cy - 3, ref poses, ref manques, 0.95f);

            // --- 4. Le stock, contre l'enceinte et loin de la porte ---
            poses += Poser(sprite("tonneaux"), parent, plan, cx - 5, cy + 7, ref poses, ref manques, 0.95f);
            poses += Poser(sprite("caisse"), parent, plan, cx + 5, cy - 7, ref poses, ref manques, 0.85f);
            poses += Poser(sprite("buche"), parent, plan, cx - 2, cy - 7, ref poses, ref manques, 0.50f);

            // --- 5. OU L'ON VIT, et c'est ce qui manquait ---
            //
            // Les huit props precedents disent ce qu'on FABRIQUE ici : une enclume, un
            // ratelier, une charrette. Aucun ne dit qu'on y DORT. Un camp sans couche est
            // un atelier, pas un camp — et c'est exactement ce que la capture montrait.
            //
            // On ajoute donc le troisieme usage d'un camp, apres le travail et le stock :
            //
            //     tente      on dort        au NORD-OUEST, a l'ecart du passage
            //     banniere   on marque      pres de la tente, pour que le lieu ait un nom
            //     banc       on s'assoit    contre le feu, c'est le seul meuble qui se partage
            //
            // Le nord-ouest est le coin le plus LIBRE du camp : la porte est au nord, le
            // sentier descend du nord vers le centre, et les zones de travail occupent
            // l'ouest et le nord-est. La tente y tient sans rien genner.
            poses += Poser(sprite("tente"), parent, plan, cx - 6, cy + 6, ref poses, ref manques, 1.60f);
            poses += Poser(sprite("banniere"), parent, plan, cx - 3, cy + 8, ref poses, ref manques, 1.90f);
            poses += Poser(sprite("banc"), parent, plan, cx + 3, cy + 2, ref poses, ref manques, 0.55f);

            sb.AppendLine();
            sb.AppendLine("props poses : " + poses + "   manquants : " + manques);
            return sb.ToString();
        }

        /// <summary>
        /// Pose un prop a la HAUTEUR voulue, en refusant trois endroits non negociables.
        /// </summary>
        static int Poser(Sprite s, Transform parent, GenerateurForet.Cellule[,] plan,
                         int x, int y, ref int poses, ref int manques,
                         float hauteurVoulue = 0.48f)
        {
            if (s == null) { manques++; return 0; }

            // 1. LA PORTE. Un objet devant la porte est un bug de parcours, pas un
            //    decoration : le joueur doit pouvoir sortir du camp.
            if (Mathf.Abs(x - PORTE_X) <= RAYON_PROTECTION && y >= PORTE_Y - 1) return 0;

            // 2. L'ENCEINTE. Un prop dans le mur est un prop qu'on ne voit pas.
            if (plan[x, y].nature == GenerateurForet.Nature.Enceinte) return 0;

            // 3. LE PAVE LIBRE. On ne pose que sur la pierre du camp.
            if (plan[x, y].nature != GenerateurForet.Nature.Pierre) return 0;

            var objet = new GameObject(s.name);
            Undo.RegisterCreatedObjectUndo(objet, "Poser " + s.name);
            objet.transform.SetParent(parent, false);
            objet.transform.position = new Vector3(x + 0.5f, y + 0.5f, 0f);

            var rendu = objet.AddComponent<SpriteRenderer>();
            rendu.sprite = s;
            rendu.sortingLayerName = "Props";

            // ON VISE UNE HAUTEUR, ET NON UNE ECHELLE — c'est la correction qui rend le decor
            // coherent, et elle change tout.
            //
            // Les sprites generes n'occupent pas la meme place dans leur image de 32 x 32.
            // Mesure sur le CONTOUR OPAQUE :
            //
            //     tente      32 x 18 px   ->  0,56 unite sur le disque
            //     caisse     31 x 32 px   ->  0,97 unite
            //     banc       32 x 24 px   ->  0,75 unite
            //     ratelier   29 x 32 px   ->  0,91 unite
            //
            // Une meme echelle donne donc des hauteurs sans rapport : posee a 2,6, la tente
            // fait 0,52 unite et la caisse 0,48 — la tente, qui devrait DOMINER le camp, y
            // est plus petite qu'un tas de tonneaux. Mesure sur la scene : les onze props
            // font tous entre 0,39 et 0,52 unite, donc ils sont indistinguables les uns des
            // autres. Un decor ou tout est de la meme taille n'a pas de hierarchie, et ne
            // se lit pas.
            //
            // L'echelle est donc CALCULEE depuis la hauteur voulue :
            //
            //     echelle = hauteurVoulue / tailleDuSprite
            //
            /// `bounds.size.y` est la hauteur du CONTOUR OPAQUE, en unites — pas celle de son
            /// image. C'est exactement la grandeur qu'il faut : c'est elle que le joueur voit.
            float hauteurReelle = s.bounds.size.y;
            float e = hauteurReelle > 0.001f ? hauteurVoulue / hauteurReelle : 1f;

            objet.transform.localScale = new Vector3(e, e, 1f);

            poses++;
            return 1;
        }

        static Sprite sprite(string nom)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(DOSSIER_PROPS + "/" + nom + ".png");
        }

        static GameObject TrouverOuCreer(string nom)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            foreach (var r in scene.GetRootGameObjects())
                if (r.name == nom) return r;

            var cree = new GameObject(nom);
            Undo.RegisterCreatedObjectUndo(cree, "Creer " + nom);
            return cree;
        }

        [MenuItem("Caution Anomaly/19. Poser les props du camp")]
        public static void Menu() { Debug.Log(Poser()); }
    }
}
