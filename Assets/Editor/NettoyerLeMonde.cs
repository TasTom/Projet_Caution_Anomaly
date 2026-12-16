using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// LE NETTOYAGE DU MONDE — retirer l'ancien decor de la scene.
    ///
    /// Pourquoi ce fichier, et pourquoi maintenant.
    ///
    /// Le chantier cherchait depuis plusieurs heures pourquoi « les arbres sont violets ».
    /// Cinq hypotheses ont ete testees et eliminees, une par une, chacune par une capture :
    /// le post-traitement (coupe : toujours violet), le shader du pack (materiau remplace :
    /// toujours violet), le materiau et le renderer (blancs tous les deux), l'art lui-meme
    /// (TX Plant.png est vert), l'import de la texture (reglages normaux, reimport sans
    /// effet). Aucune n'etait la cause, et aucune ne pouvait l'etre.
    ///
    /// La sonde <see cref="SonderArbres.QuiEstLa"/> a donne la reponse en une ligne : au
    /// point qu'on croyait regarder, il y avait SIX sprites — cinq appartenaient a la
    /// racine « Canvas », l'ancien decor, et tiraient leur art de
    /// Assets/TileSheet/Props/Arbre_buisson/, un dossier de recoloration violette. La foret
    /// generee n'etait pour rien dans l'affaire, et elle n'avait meme jamais ete a l'ecran
    /// a cet endroit.
    ///
    /// C'est la deuxieme fois que ce projet paie cette erreur. Le document la raconte deja,
    /// mot pour mot : « j'ai d'abord annonce que les arbres violets etaient un defaut de ma
    /// generation ; l'investigation a prouve que c'etait l'ancien monde, a ~400 unites. »
    /// La lecon avait ete ecrite, et elle n'a pas suffi — parce qu'elle etait ecrite comme
    /// une anecdote et non comme une procedure. La procedure, la voici : AVANT d'accuser un
    /// rendu, demander a l'editeur CE QUI SE TROUVE au point qu'on regarde.
    ///
    /// Le nettoyage a d'ailleurs un second interet, et il est plus lourd : la racine
    /// « Canvas » porte 8 202 descendants et 7 799 SpriteRenderers, pour une cible WebGL.
    /// C'est le plus gros gain de comptage disponible sur cette scene.
    /// </summary>
    public static class NettoyerLeMonde
    {
        /// <summary>
        /// La racine du MONDE. Attention : ce n'est pas le HUD — les deux objets portent le
        /// meme nom « Canvas » et ont des roles opposes (voir CLAUDE.md §4). Celle-ci est la
        /// seule qui ait des enfants ; l'autre est le HUD en ScreenSpaceOverlay.
        /// </summary>
        const string RACINE_MONDE = "Canvas";

        /// <summary>
        /// Les groupes a RETIRER, nommes un par un.
        ///
        /// Ecrit comme une liste de retrait, et non comme une liste de conservation, et
        /// c'est un choix de surete. Une premiere version gardait « ce qui est dans la
        /// liste A_GARDER » : elle aurait supprime la camera, le joueur, les trois sources
        /// audio et le plan de champ de vision, parce que je ne les avais pas cites. Une
        /// liste de conservation se trompe en effacant ; une liste de retrait se trompe en
        /// laissant en place. Entre les deux, le mauvais choix n'est pas le meme.
        /// </summary>
        static readonly string[] A_RETIRER =
        {
            // Sous « Grid » : les trois couches de l'ancien niveau. Le nouveau n'ecrit
            // que dans « Tilemap » — le sol — donc ces trois-la ne servent plus a rien et
            // c'est « PropsSolide » qui porte l'essentiel du decor violet.
            "PropsSolide",           // 7 533 descendants, 7 249 sprites
            "Props",
            "Tilemap decor solide",

            // Sous la racine du monde.
            "Decors",                //   467 descendants
            "TX Bush_5",

            // L'objet « Anomalie » : decision de l'auteur, « que des traces, l'objet
            // disparait ». Ce n'est pas un simple conteneur de decor — il porte le coeur de
            // cristal, la lueur violette et les dix eclats. Le retirer est ce qui fait
            // passer le tuto d'un « cristal a atteindre » a un monde contamine qu'on
            // traverse, et c'est ce que la carte raconte deja avec ses cellules Corrompu.
            //
            // Verifie avant de le retirer : RIEN dans le code ne le reference. Le seul
            // mecanisme qui s'en approchait, PostFX.intensifyNearAnomaly, vise en realite
            // « BossManager.bosses[0] » — un mob (CLAUDE.md §4). Le retrait ne casse donc
            // aucun appelant, il rend simplement le nom « anomalie » a ce qu'il designe
            // vraiment dans la nouvelle carte : les traces au sol.
            "Anomalie",
        };

        /// <summary>
        /// Liste l'arbre de la racine du monde sur trois niveaux, avec le poids de chaque
        /// groupe.
        ///
        /// Trois niveaux et pas un : le premier essai n'en affichait qu'un, et il annonçait
        /// « Grid, 7 569 descendants » sans dire ce qu'il y avait dedans. Or c'est
        /// precisement la question — la Grid contient mes quatre tilemaps ET une grande
        /// partie de l'ancien decor, et les confondre reviendrait soit a ne rien nettoyer,
        /// soit a effacer le niveau.
        /// </summary>
        public static string Lister()
        {
            var sb = new StringBuilder();

            GameObject racine = TrouverRacineDuMonde();
            if (racine == null)
            {
                sb.AppendLine("ECHEC : racine du monde introuvable.");
                return sb.ToString();
            }

            sb.AppendLine("=== ARBRE DE LA RACINE « " + RACINE_MONDE + " » ===");
            sb.AppendLine("  (la racine du monde, pas le HUD : deux objets portent ce nom)");
            sb.AppendLine();

            foreach (Transform enfant in racine.transform)
            {
                int d = Descendants(enfant.gameObject);
                sb.AppendLine("[" + (EstDans(enfant.name, A_RETIRER) ? "X" : " ") + "] "
                            + enfant.name + "   (" + d + " descendants, "
                            + enfant.GetComponentsInChildren<SpriteRenderer>(true).Length + " sprites)");

                if (d == 0) continue;

                // Deuxieme niveau : seulement pour les groupes qui pesent, sinon le
                // rapport devient illisible et on ne le lit plus.
                foreach (Transform petit in enfant)
                {
                    int dd = Descendants(petit.gameObject);
                    sb.AppendLine("    [" + (EstDans(petit.name, A_RETIRER) ? "X" : " ") + "] "
                                + petit.name + "   (" + dd + " descendants, "
                                + petit.GetComponentsInChildren<SpriteRenderer>(true).Length + " sprites)");

                    if (dd < 40) continue;

                    // Troisieme niveau : uniquement sous les gros, et sans detail au-dela.
                    int vus = 0;
                    foreach (Transform feuille in petit)
                    {
                        if (vus++ >= 25) { sb.AppendLine("        ... (suite tronquee)"); break; }
                        sb.AppendLine("        [" + (EstDans(feuille.name, A_RETIRER) ? "X" : " ") + "] "
                                    + feuille.name + "   (" + Descendants(feuille.gameObject) + ")");
                    }
                }
            }

            sb.AppendLine();
            sb.AppendLine("  '[X]' = figure dans A_RETIRER, donc supprime par RetirerAncienDecor().");
            return sb.ToString();
        }

        static int Descendants(GameObject go)
        {
            return go.GetComponentsInChildren<Transform>(true).Length - 1;
        }

        static bool EstDans(string nom, string[] liste)
        {
            foreach (string n in liste) if (nom == n) return true;
            return false;
        }

        /// <summary>
        /// Retire les groupes nommes dans <see cref="A_RETIRER"/>, ou qu'ils soient dans
        /// l'arbre du monde.
        ///
        /// On cherche PARTOUT sous la racine, et non seulement parmi ses enfants directs :
        /// le premier listage a montre que l'ancien decor se cache aussi SOUS « Grid », a
        /// cote des tilemaps du niveau. Une suppression qui ne regarderait qu'un niveau ne
        /// l'aurait pas vu, et aurait rendu un rapport de succes en laissant le probleme
        /// en place.
        ///
        /// Le rapport avant / apres est rendu avec le resultat : un nettoyage qu'on ne peut
        /// pas chiffrer n'est pas un nettoyage, c'est un espoir.
        /// </summary>
        public static string RetirerAncienDecor()
        {
            var sb = new StringBuilder();

            GameObject racine = TrouverRacineDuMonde();
            if (racine == null) return "ECHEC : racine du monde introuvable.";

            if (A_RETIRER.Length == 0)
            {
                sb.AppendLine("A_RETIRER est vide : rien ne sera retire.");
                sb.AppendLine("Remplir la liste avec les noms donnes par Lister(), puis relancer.");
                return sb.ToString();
            }

            int avant = Descendants(racine);

            var aRetirer = new List<Transform>();
            foreach (var t in racine.GetComponentsInChildren<Transform>(true))
            {
                if (t == racine.transform) continue;
                if (!EstDans(t.name, A_RETIRER)) continue;

                // Un groupe dont un ANCETRE est deja dans la liste serait retire deux fois :
                // la deuxieme suppression porterait sur un objet detruit. On ne garde donc
                // que les plus hauts de chaque branche.
                bool sousUnAutre = false;
                for (Transform p = t.parent; p != null && p != racine.transform; p = p.parent)
                    if (EstDans(p.name, A_RETIRER)) { sousUnAutre = true; break; }

                if (!sousUnAutre) aRetirer.Add(t);
            }

            var noms = new List<string>();
            int objets = 0;

            // Undo.DestroyObjectImmediate et non Object.DestroyImmediate : la suppression
            // reste ANNULABLE par Ctrl+Z dans l'editeur. Un nettoyage de 8 000 objets qu'on
            // ne peut pas defaire n'est pas un outil, c'est un pari — et sur une scene de
            // 1,36 M de lignes non versionnee dans l'instant, le pari est mauvais.
            Undo.SetCurrentGroupName("Retirer l'ancien decor");
            int groupe = Undo.GetCurrentGroup();

            foreach (var t in aRetirer)
            {
                objets += Descendants(t.gameObject) + 1;
                if (noms.Count < 20) noms.Add(t.name + "  (" + (Descendants(t.gameObject) + 1) + ")");
                Undo.DestroyObjectImmediate(t.gameObject);
            }

            Undo.CollapseUndoOperations(groupe);

            int apres = Descendants(racine);

            sb.AppendLine("=== NETTOYAGE DE LA RACINE « " + RACINE_MONDE + " » ===");
            sb.AppendLine("  groupes retires  : " + aRetirer.Count);
            sb.AppendLine("  objets retires   : " + objets);
            sb.AppendLine("  avant : " + avant + " descendants");
            sb.AppendLine("  apres : " + apres + " descendants");
            sb.AppendLine();

            foreach (var n in noms) sb.AppendLine("    - " + n);
            if (aRetirer.Count > noms.Count)
                sb.AppendLine("    ... et " + (aRetirer.Count - noms.Count) + " autre(s)");

            return sb.ToString();
        }

        /// <summary>
        /// La racine du monde : le PREMIER objet nomme « Canvas » qui porte la Grid. On ne
        /// se fie pas a l'ordre ni au nom seul — deux objets portent ce nom, et les
        /// confondre reviendrait a effacer le HUD ou a croire nettoye ce qui ne l'est pas.
        /// </summary>
        static GameObject TrouverRacineDuMonde()
        {
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include))
            {
                if (go.name != RACINE_MONDE) continue;
                if (go.GetComponentInChildren<UnityEngine.Tilemaps.Tilemap>(true) != null) return go;
            }
            return null;
        }

        [MenuItem("Caution Anomaly/12. Lister les enfants de la racine du monde")]
        public static void MenuLister()
        {
            Debug.Log(Lister());
        }

        [MenuItem("Caution Anomaly/13. Retirer l'ancien decor")]
        public static void MenuRetirer()
        {
            Debug.Log(RetirerAncienDecor());
        }
    }
}
