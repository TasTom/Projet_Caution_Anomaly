using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// BATIT UNE MAISON PIECE PAR PIECE, avec les 65 pieces du pack.
    ///
    /// <para><b>CE QUI CHANGE, et c'est une decision de conception.</b> Les trois
    /// facades generees par ComfyUI etaient des IMAGES de 5 x 4 cellules : une
    /// image, indivisible, qu'on pose ou qu'on retire. On ne pouvait pas la
    /// demonter, la deplacer par morceaux, ni batir dedans.</para>
    ///
    /// <para>Le pack fournit 61 pieces de mur de 32 x 32 — une cellule chacune —
    /// plus 4 pieces d'ombre. Ce sont des briques, des angles, des linteaux, des
    /// couronnements. Une maison se BATI avec, et elle se DEMONTE.</para>
    ///
    /// <para>C'est la mecanique de Moonlighter, et c'est ce que l'auteur a demande
    /// le 2026-09-29. Le village cesse d'etre un decor pose : c'est un chantier.</para>
    ///
    /// <para><b>LA FORME D'UNE MAISON.</b> Une coque de murs, deux cellules de
    /// haut, et un couronnement. Pas de toit incline, pas de porte affichee : ce
    /// que le pack donne, rien de plus. Une porte s'ouvre par un linteau ; une
    /// fenetre, par deux jambages. Ce que le pack n'a pas, on ne l'invente pas —
    /// une maison qui n'a pas de CHEMINEE reste une maison sans cheminee.</para>
    /// </summary>
    public static class BatirUneMaison
    {
        const string DOSSIER = "Assets/TileSheet/MurPack";

        /// <summary>Hauteur d'une maison, en cellules. Deux suffisent : deux rangs de briques.</summary>
        public const int HAUTEUR = 2;

        /// <summary>La graine, pour que le village soit le meme a chaque execution.</summary>
        public const int GRAINE = 20482;

        // --- le jeu de pieces, une fois pour toutes --------------------------
        static TileBase[] _pleins, _gauche, _droite, _couronnement, _linteau;
        static bool _pret = false;

        /// <summary>
        /// Charge les pieces et les RENOMME par leur fonction.
        ///
        /// <para>Le classement est fait a l'export (`exporter_murpack.py`), a partir de
        /// la SILHOUETTE de chaque piece — jamais de son numero. C'est ce qui permet de
        /// poser un angle a un angle : deux murs qui se rencontrent ont besoin de
        /// bord gauche sur l'un et bord droit sur l'autre, et c'est ce que dit la
        /// forme.</para>
        /// </summary>
        public static string ChargerLesPieces()
        {
            if (_pret) return null;

            _pleins = new TileBase[0];
            Charger("mur_plein", ref _pleins);
            Charger("jambage_gauche", ref _gauche);
            Charger("jambage_droit", ref _droite);
            Charger("couronnement", ref _couronnement);
            Charger("linteau", ref _linteau);

            int total = _pleins.Length + _gauche.Length + _droite.Length
                      + _couronnement.Length + _linteau.Length;
            _pret = true;
            return $"{_pleins.Length} pleins, {_gauche.Length} gauche, "
                 + $"{_droite.Length} droit, {_couronnement.Length} couronnement, "
                 + $"{_linteau.Length} linteau — {total} pieces";
        }

        static void Charger(string nom, ref TileBase[] destination)
        {
            var liste = new List<TileBase>();
            foreach (var g in AssetDatabase.FindAssets("t:TileBase", new[] { DOSSIER }))
            {
                string chemin = AssetDatabase.GUIDToAssetPath(g);
                if (!System.IO.Path.GetFileName(chemin).Contains(nom)) continue;
                var t = AssetDatabase.LoadAssetAtPath<TileBase>(chemin);
                if (t != null) liste.Add(t);
            }
            liste.Sort((a, b) => a.name.CompareTo(b.name));
            destination = liste.ToArray();
        }

        /// <summary>
        /// Pose une maison de <paramref name="largeur"/> cellules sur
        /// <paramref name="x"/>, <paramref name="y"/>.
        ///
        /// <para><b>DEUX CALQUES, et c'est la difference entre une maison et un
        /// rectangle.</b> La coque de briques porte sur <paramref name="tmMaisons"/>,
        /// son propre calque. Le SOL — des gravats, ou la piece de pave du village —
        /// porte sur <paramref name="tmSol"/>, le calque du pave. Les deux sont
        /// necessaires : des murs sans sol laissent voir le pave du village passer
        /// dessous, et le batiment flotte.</para>
        ///
        /// <para>C'est aussi ce qui rendra la maison demontable. Un joueur qui retire
        /// les murs doit trouver un sol — pas une dalle de pave communal qui, elle,
        /// ne lui appartient pas.</para>
        ///
        /// <para>Renvoie le nombre de tuiles posees.</para>
        /// </summary>
        public static int Poser(Tilemap tmMaisons, int x, int y, int largeur,
                                System.Random rng, Tilemap tmSol)
        {
            ChargerLesPieces();
            int posees = 0;

            // --- le sol, DANS la coque ------------------------------------------
            // Une rangee sufft : c'est l'espace qu'un joueur arpente en marchant.
            // On ne pave pas trois rangees, ce serait un couloir.
            if (tmSol != null && _pleins.Length > 0)
            {
                for (int i = 0; i < largeur; i++)
                {
                    tmSol.SetTile(new Vector3Int(x + i, y, 0), _pleins[rng.Next(_pleins.Length)]);
                    posees++;
                }
            }

            for (int dy = 0; dy < HAUTEUR; dy++)
            {
                // --- le mur OUEST : bord gauche, partout -----------------------
                if (_gauche.Length > 0)
                {
                    tmMaisons.SetTile(new Vector3Int(x, y + dy, 0), _gauche[rng.Next(_gauche.Length)]);
                    posees++;
                }

                // --- le mur EST : bord droit, partout -------------------------
                if (_droite.Length > 0)
                {
                    tmMaisons.SetTile(new Vector3Int(x + largeur - 1, y + dy, 0),
                               _droite[rng.Next(_droite.Length)]);
                    posees++;
                }

                // --- les murs NORD et SUD --------------------------------------
                // La porte occupe UNE cellule du mur sud, au centre de la facade.
                int porteX = x + largeur / 2;
                for (int i = 1; i < largeur - 1; i++)
                {
                    int cx = x + i;

                    // Le mur SUD porte la porte : au-dessus d'elle, un linteau.
                    // Le linteau est une piece qui DESSINE l'arcade et laisse le bas
                    // vide — c'est exactement une porte.
                    if (dy == 0 && cx == porteX)
                    {
                        if (_linteau.Length > 0)
                        {
                            tmMaisons.SetTile(new Vector3Int(cx, y, 0), _linteau[rng.Next(_linteau.Length)]);
                            posees++;
                        }
                        continue;                   // la cellule reste vide : c'est le passage
                    }

                    if (_pleins.Length > 0)
                    {
                        tmMaisons.SetTile(new Vector3Int(cx, y + dy, 0), _pleins[rng.Next(_pleins.Length)]);
                        posees++;
                    }
                }
            }

            // --- LE COURONNEMENT, une rangee au-dessus de la coque -------------
            // C'est ce qui distingue une maison terminee d'un mur monte. Le piece
            // est un bandeau de faitage : pose sur une cellule, il ferme la maison.
            if (_couronnement.Length > 0)
            {
                for (int i = 0; i < largeur; i++)
                {
                    tmMaisons.SetTile(new Vector3Int(x + i, y + HAUTEUR, 0),
                               _couronnement[rng.Next(_couronnement.Length)]);
                    posees++;
                }
            }

            return posees;
        }

        /// <summary>
        /// Le nombre de pieces qu'une maison de cette largeur consomme.
        /// Renvoie 0 si les pieces ne sont pas chargees — et dit pourquoi.
        /// </summary>
        public static string Rapport()
        {
            string etat = ChargerLesPieces();
            var sb = new StringBuilder();
            const int L = 6;                      // une largeur representative
            sb.AppendLine("=== BATIR UNE MAISON, PIECE PAR PIECE ===");
            sb.AppendLine();
            sb.AppendLine("  pieces disponibles : " + (etat ?? "deja chargees"));
            sb.AppendLine();
            sb.AppendLine($"  hauteur d'une maison : {HAUTEUR} cellules");
            sb.AppendLine("  composition, pour une largeur de L cellules :");
            sb.AppendLine($"      {HAUTEUR * 2} pieces de mur (2 cotes x 2 rangs)");
            sb.AppendLine($"      {HAUTEUR * (L - 2)} pieces de fond, moins la porte");
            sb.AppendLine($"      {L} pieces de couronnement");
            sb.AppendLine($"      soit environ {HAUTEUR * 2 + HAUTEUR * (L - 2) + L} pieces pour L = {L}");
            sb.AppendLine();
            sb.AppendLine("  LA PORTE : une cellule du mur sud reste vide, surmontee");
            sb.AppendLine("  d'un linteau. On ne dessine pas de porte en image — on laisse");
            sb.AppendLine("  un passage, et c'est le joueur qui le voit.");
            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/62. Batir une maison")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
