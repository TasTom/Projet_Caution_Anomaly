using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : LES OBJETS DE JEU SONT-ILS DANS LA CARTE ?
    ///
    /// Pourquoi cette question, et pourquoi maintenant.
    ///
    /// La carte a ete entierement refaite : elle occupe desormais les cellules (0,0) a
    /// (150,150), l'origine du monde. Le joueur, la camera, les 24 mobs et les 7 PNJ, eux,
    /// ont ete places pour l'ANCIEN monde — celui qui s'etendait autour de (409, 281) et
    /// qui a ete retire de la scene. Personne ne les a deplaces avec la carte.
    ///
    /// C'est le genre de defaut qu'aucune capture ne montre tant qu'on ne regarde pas au bon
    /// endroit : la camera cadre le camp, le camp est beau, et le joueur est a 400 unites de
    /// la, hors de l'image. Le jeu ne demarre pas « dans un decor vide » — il demarre
    /// ailleurs, et rien ne le signale.
    ///
    /// Ce fichier repond donc a une question unique et verifiable : pour chaque objet qui
    /// compte pour le gameplay, ses coordonnees tombent-elles DANS les bornes de la carte ?
    /// Un « non » est un blocage de jouabilite, pas une imperfection.
    /// </summary>
    public static class SonderPlacement
    {
        struct Groupe
        {
            public string nom;
            public Transform racine;
        }

        public static string Rapport()
        {
            var sb = new StringBuilder();

            int taille = GenerateurForet.TAILLE;
            int demiCamp = GenerateurForet.DEMI_CAMP;
            var centreCamp = new Vector2Int(GenerateurForet.CAMP_X, GenerateurForet.CAMP_Y);

            sb.AppendLine("=== CARTE : cellules 0.." + taille + " en x et y ===");
            sb.AppendLine("    camp : centre (" + centreCamp.x + ", " + centreCamp.y + "), demi-largeur "
                        + demiCamp + "  ->  x " + (centreCamp.x - demiCamp) + ".." + (centreCamp.x + demiCamp)
                        + ", y " + (centreCamp.y - demiCamp) + ".." + (centreCamp.y + demiCamp));
            sb.AppendLine("    village : (" + GenerateurForet.VILLAGE_X + ", " + GenerateurForet.VILLAGE_Y + ")");
            sb.AppendLine();

            var objets = new List<string>();

            // --- Les objets uniques, par nom ---
            AjouterObjetUnique(sb, "Player", taille);
            AjouterObjetUnique(sb, "Main Camera", taille);
            AjouterObjetUnique(sb, "ArenaTrigger", taille);

            // Ces trois-la ne sont pas des objets de gameplay mais des EFFETS de plein
            // monde : l'objet « Anomalie » (que l'auteur veut retirer), la brume, et le plan
            // du champ de vision. Eux aussi ont ete places pour l'ancien monde, et un effet
            // oublie au mauvais endroit ne se voit pas — il ne fait simplement plus rien.
            AjouterObjetUnique(sb, "Anomalie", taille);
            AjouterObjetUnique(sb, "Brume", taille);
            AjouterObjetUnique(sb, "FOWPlane", taille);

            // --- Les groupes : on donne la position de chaque membre ---
            foreach (var g in TrouverGroupes())
            {
                sb.AppendLine("--- " + g.nom + " (" + g.racine.childCount + " enfants directs) ---");

                int dedans = 0, dehors = 0;

                foreach (Transform enfant in g.racine)
                {
                    Vector3 p = enfant.position;
                    bool dans = DansLaCarte(p, taille);

                    // On n'affiche le detail que pour les premiers : au-dela, c'est la
                    // REPARTITION qui compte, pas la liste.
                    if (sb.Length < 4000 || !dans)
                        sb.AppendLine("    " + (dans ? "  dans " : "HORS  ") + enfant.name.PadRight(24)
                                    + " (" + p.x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                                    + ", " + p.y.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ")");

                    if (dans) dedans++; else dehors++;
                }

                sb.AppendLine("    -> " + dedans + " dans la carte, " + dehors + " HORS carte");
                sb.AppendLine();
            }

            return sb.ToString();
        }

        static void AjouterObjetUnique(StringBuilder sb, string nom, int taille)
        {
            var go = GameObject.Find(nom);
            if (go == null) { sb.AppendLine("--- « " + nom + " » : INTROUVABLE ---"); sb.AppendLine(); return; }

            Vector3 p = go.transform.position;
            sb.AppendLine("--- « " + nom + " » ---");
            sb.AppendLine("    position (" + p.x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                        + ", " + p.y.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ")   "
                        + (DansLaCarte(p, taille) ? "DANS la carte" : "HORS CARTE"));
            sb.AppendLine();
        }

        static bool DansLaCarte(Vector3 p, int taille)
        {
            return p.x >= 0f && p.x <= taille && p.y >= 0f && p.y <= taille;
        }

        // ------------------------------------------------------------------
        // Les effets de plein monde
        // ------------------------------------------------------------------

        /// <summary>
        /// De quoi sont faits les objets d'ambiance, et quelle surface ils couvrent.
        ///
        /// Ils ont un point commun qui les rend faciles a oublier : AUCUN ne se plaint quand
        /// il est au mauvais endroit. Un mobile qui n'est pas dans la carte se voit tout de
        /// suite ; une brume posee a 400 unites ne se voit pas du tout, elle ne fait
        /// simplement plus rien — et le jeu parait plus pauvre sans qu'on sache pourquoi.
        ///
        /// On rend donc leur surface reelle et la surface de la carte, pour que la
        /// comparaison se fasse en chiffres plutot qu'a l'estimee.
        /// </summary>
        public static string DetailDesEffets()
        {
            var sb = new StringBuilder();
            int taille = GenerateurForet.TAILLE;

            sb.AppendLine("=== EFFETS DE PLEIN MONDE ===");
            sb.AppendLine("  surface de la carte : " + taille + " x " + taille + " unites");
            sb.AppendLine();

            foreach (string nom in new[] { "Brume", "FOWPlane", "Anomalie" })
            {
                var go = GameObject.Find(nom);
                if (go == null) { sb.AppendLine("--- « " + nom + " » : absent de la scene ---"); continue; }

                sb.AppendLine("--- « " + nom + " » ---");
                sb.AppendLine("    position  : " + go.transform.position);
                sb.AppendLine("    echelle   : " + go.transform.localScale);

                // La surface couverte, s'il y a un renderer pour la donner. Un objet sans
                // renderer (un simple declencheur) n'a pas de surface, et le dire vaut mieux
                // que d'afficher un zero qu'on lirait comme « surface nulle ».
                var r = go.GetComponent<Renderer>();
                if (r != null) sb.AppendLine("    surface   : " + r.bounds.size.x.ToString("0.#") + " x "
                                           + r.bounds.size.y.ToString("0.#") + " unites   (bornes "
                                           + r.bounds.min.x.ToString("0.#") + ".." + r.bounds.max.x.ToString("0.#") + " en x)");
                else sb.AppendLine("    surface   : (pas de Renderer)");

                var composants = go.GetComponents<Component>();
                sb.Append("    composants : ");
                foreach (var c in composants) sb.Append(c.GetType().Name + " ");
                sb.AppendLine();
                sb.AppendLine();
            }

            return sb.ToString();
        }

        /// <summary>
        /// Les groupes du jeu, retrouves par leur nom. On ne les code pas en dur dans une
        /// liste de positions : ils peuvent avoir ete renommes, et un nom absent doit se
        /// voir dans le rapport plutot que de faire disparaitre une ligne en silence.
        /// </summary>
        static List<Groupe> TrouverGroupes()
        {
            var liste = new List<Groupe>();

            foreach (string nom in new[] { "Mobs", "SlimeMob", "ChompMob", "Boss", "PNJ" })
            {
                var go = GameObject.Find(nom);
                if (go != null) liste.Add(new Groupe { nom = nom, racine = go.transform });
            }

            return liste;
        }
    }
}
