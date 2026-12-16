using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Pose l'enceinte du camp en MUR 2.5D de trois cellules de haut.
    ///
    /// POURQUOI UN TILEMAP SEPARE, et ce n'est pas un detail d'organisation.
    ///
    /// Unity dessine les cellules d'un Tilemap dans l'ORDRE DE LEUR Y croissant : la cellule
    /// en y=4 est dessinee APRES celle en y=3, et par-dessus. Or un mur de 3 cellules pose
    /// en y=3 doit se voir jusqu'en y=5 — donc par-dessus les cellules de sol de y=4 et y=5.
    ///
    /// Sur le meme Tilemap que le sol, le sol le recouvrirait : le mur serait dessine d'abord
    /// parce qu'il est plus bas, puis efface par le pave. C'est l'inverse de ce qu'on veut —
    /// le joueur doit pouvoir passer DERRIERE le mur, pas devant.
    ///
    /// D'ou deux Tilemaps, et deux calques de tri :
    ///
    ///     Tilemap        calque « Sol »   le pave, l'herbe, les bords
    ///     Camp_Mur       calque « Mur »   l'enceinte, dessinee APRES
    ///
    /// Le projet avait deja le calque « Mur » (rang 2, juste au-dessus de « Sol ») : il
    /// attendait cet usage.
    ///
    /// L'ANCRE DU TILEMAP, et pourquoi elle change tout.
    ///
    /// Le sprite du mur a son PIVOT EN BAS, et mesure 3 cellules. Unity pose le pivot sur
    /// l'ANCRE de la cellule — et l'ancre par defaut d'un Tilemap est le CENTRE de la case.
    /// Le pied du mur atterrirait donc a mi-hauteur de sa cellule, et les trois cellules du
    /// mur seraient decalees d'une demi-case vers le haut : un demi-decalage qui ne se voit
    /// pas sur une capture de la tuile seule, et qui se voit tres bien en jeu.
    ///
    /// On met donc l'ancre du Tilemap a (0.5, 0) : le pivot tombe sur le BAS de la cellule,
    /// et le mur occupe exactement y, y+1 et y+2.
    ///
    ///     ancre (0.5, 0.5)  ->  mur decale d'une demi-case vers le haut
    ///     ancre (0.5, 0.0)  ->  pied du mur sur le sol de sa cellule
    ///
    /// C'est une propriete du TILEMAP et non de la tuile : elle s'applique a tout le calque,
    /// ce qui est sans inconvenient ici puisqu'il ne porte que des murs.
    /// </summary>
    public static class PoserLeMurDuCamp
    {
        const string NOM_TILEMAP = "Camp_Mur";
        const string DOSSIER = "Assets/TileSheet/Mur3D";
        const string CALQUE_TRI = "Mur";

        const int TAILLE = 150;
        const int CX = 75, CY = 14;
        const int DEMI = 14;

        [MenuItem("Caution Anomaly/39. Poser le mur du camp")]
        public static void Menu() { Debug.Log(Poser()); }

        public static string Poser()
        {
            var sb = new StringBuilder();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

            // --- 1. La grille --------------------------------------------------------
            Grid grille = null;
            foreach (var racine in scene.GetRootGameObjects())
                foreach (var g in racine.GetComponentsInChildren<Grid>(true))
                    grille = g;

            if (grille == null) { sb.AppendLine("Grille introuvable."); return sb.ToString(); }

            // --- 2. Le jeu de tuiles -------------------------------------------------
            //
            // DEUX JEUX, et c'est le masque qui choisit entre eux.
            //
            // `exposees` porte la face : le mur tel qu'on le voit quand rien ne le cache
            // devant. `couvertes` n'a que son couronnement, la face etant transparente.
            //
            // Le choix se fait sur UN SEUL BIT : y a-t-il un mur juste au SUD de la cellule ?
            //
            //     mur au sud     -> couverte   sa face serait cachee par lui
            //     pas de mur sud -> exposee    c'est elle qui porte la face de la course
            //
            // C'est la meme logique que le masque a 16 pieces des bords d'herbe, ramenee a
            // ce qui compte pour un mur de trois cellules : dans une course nord-sud, une
            // seule face doit se voir, celle du mur le plus au SUD.
            var exposees = new List<Tile>();
            var couvertes = new List<Tile>();

            for (int i = 0; i < 4; i++)
            {
                var t = AssetDatabase.LoadAssetAtPath<Tile>($"{DOSSIER}/mur3d_{i}.asset");
                if (t != null) exposees.Add(t);
            }
            for (int i = 0; i < 4; i++)
            {
                var t = AssetDatabase.LoadAssetAtPath<Tile>($"{DOSSIER}/mur3d_couvert_{i}.asset");
                if (t != null) couvertes.Add(t);
            }

            // LE MUR EST RESTE A UNE CELLULE DE LARGE, et c'est decisionnel.
            //
            // Un rang interieur avait ete pose ici, pour donner au mur une epaisseur
            // reelle. Il ne peut pas en avoir, et la raison est geometrique : la piece
            // interieure etait posee sur la case voisine VERS LE CENTRE du camp, donc a
            // COTE du mur, et sa tuile faisait 2 unites la ou le mur en fait 3. Son
            // sommet arrivait donc toujours une unite SOUS celui du mur : elle
            // n'ajoutait aucune epaisseur, elle repeignait par-dessus.
            //
            // Elle remplacait en outre le couronnement. Sur une facade qui court
            // nord-sud, chaque cellule a un mur au sud : les 12 cellules du mur est
            // de x=84 ont donc recu la piece interieure, et leur dessus a ete remplace
            // par une face verticale. Le mur devenait une bande sombre et uniforme qui
            // remontait a travers le camp — exactement l'inverse de l'effet vise.
            //
            // Choix de l'auteur, 2026-09-27 : mur d'une cellule, face 2 + couronnement 1.
            // Pour un mur epais, il faudrait deux cellules D'EMPREINTE — donc dilater
            // l'enceinte vers l'interieur, et refaire collision, sol et props.

            if (exposees.Count == 0 || couvertes.Count == 0)
            {
                sb.AppendLine("Tuiles de mur incompletes — lancer d'abord le menu 36.");
                sb.AppendLine("  exposees : " + exposees.Count + " / 4");
                sb.AppendLine("  couvertes: " + couvertes.Count + " / 4");
                return sb.ToString();
            }
            sb.AppendLine("tuiles de mur : " + exposees.Count + " exposees, "
                        + couvertes.Count + " couvertes");

            // --- 3. Le Tilemap -------------------------------------------------------
            Transform parent = grille.transform;
            Transform existant = parent.Find(NOM_TILEMAP);
            GameObject go = existant != null ? existant.gameObject : new GameObject(NOM_TILEMAP);
            if (existant == null) go.transform.SetParent(parent, false);

            var tuilemap = go.GetComponent<Tilemap>();
            if (tuilemap == null) tuilemap = go.AddComponent<Tilemap>();

            // On repart d'un calque vide : un mur d'une generation precedente ne doit pas
            // survivre a un plan qui a change.
            tuilemap.ClearAllTiles();

            // L'ANCRE, ecrite AVANT de poser quoi que ce soit. L'ecrire apres deplacerait
            // toutes les cellules deja posees, et le resultat serait le meme — mais on
            // prefere que la lecture du code suive l'ordre reel des operations.
            tuilemap.tileAnchor = new Vector3(0.5f, 0f, 0f);

            // --- 4. Le rendu ---------------------------------------------------------
            var rendu = go.GetComponent<TilemapRenderer>();
            if (rendu == null) rendu = go.AddComponent<TilemapRenderer>();

            bool calqueExiste = false;
            foreach (var c in SortingLayer.layers) if (c.name == CALQUE_TRI) calqueExiste = true;

            if (!calqueExiste)
            {
                sb.AppendLine("  >>> le calque de tri « " + CALQUE_TRI + " » n'existe pas.");
                sb.AppendLine("      Le mur serait dessine sur le calque par defaut, donc");
                sb.AppendLine("      au meme rang que le sol, et l'ordre de dessin");
                sb.AppendLine("      redeviendrait celui des Y — le sol masquerait le mur.");
                return sb.ToString();
            }

            rendu.sortingLayerName = CALQUE_TRI;
            rendu.sortingOrder = 0;
            rendu.enabled = true;

            // MODE INDIVIDUEL, et ce n'est pas un reglage de confort.
            //
            // En mode `Chunk`, Unity regroupe les tuiles par paquets et les dessine paquet
            // par paquet. L'ordre de tri par cellule (`TileData.sortingOrder`, porte par
            // `TuileTrieeParY`) n'est alors plus respecte a la lettre : un mur du nord peut
            // sortir par-dessus un mur du sud qu'il devrait masquer, et le defaut depend de
            // la taille du paquet — donc il apparait sur certaines cellules et pas d'autres.
            //
            // En mode `Individual`, chaque tuile est un sprite a part entiere, trie par son
            // ordre puis par sa position. C'est le mode prevu pour les murs hauts, et il
            // coute peu : 133 cellules de mur, pas des milliers.
            rendu.mode = TilemapRenderer.Mode.Individual;

            // --- 5. Le plan ----------------------------------------------------------
            var plan = GenerateurForet.GenererLePlan();

            bool estEnceinte(int x, int y)
            {
                if (x < 0 || y < 0 || x >= TAILLE || y >= TAILLE) return false;
                return plan[x, y].nature == GenerateurForet.Nature.Enceinte;
            }

            // --- 6. La pose ----------------------------------------------------------
            var alea = new System.Random(20482);
            int poses = 0, facesPosees = 0, cretesPosees = 0;

            for (int y = CY - DEMI; y <= CY + DEMI; y++)
                for (int x = CX - DEMI; x <= CX + DEMI; x++)
                {
                    if (!estEnceinte(x, y)) continue;

                    // LE SEUL BIT QUI COMPTE ICI : y a-t-il un mur juste au sud ?
                    bool murAuSud = estEnceinte(x, y - 1);

                    var jeu = murAuSud ? couvertes : exposees;
                    tuilemap.SetTile(new Vector3Int(x, y, 0), jeu[alea.Next(jeu.Count)]);

                    if (murAuSud) cretesPosees++;
                    else facesPosees++;
                    poses++;
                }

            tuilemap.CompressBounds();
            EditorUtility.SetDirty(go);

            // --- 7. Ce que les murs RECOUVRENT ---------------------------------------
            //
            // Un mur de 3 cellules deborde vers le nord : sa cellule de sol en y, et son
            // sprite de y a y+3. Il masque donc les deux cellules du dessus. Sur l'enceinte
            // d'un camp, cela veut dire que le mur du SUD cache les deux rangees de sol les
            // plus basses du camp, et tout ce qui y est pose.
            //
            // Ce n'est pas un defaut — c'est la hauteur du mur, et un mur haut cache ce
            // qu'il y a derriere. Mais c'est un fait a CONNAITRE, parce qu'il reduit l'aire
            // de jeu utilisable, et qu'un prop pose dans ces deux rangees disparaitrait
            // sous le mur sans que rien ne le signale.
            //
            // On mesure donc, et on le dit.
            int interieurCache = 0;
            int propsCaches = 0;

            bool estPierre(int x, int y)
            {
                if (x < 0 || y < 0 || x >= TAILLE || y >= TAILLE) return false;
                return plan[x, y].nature == GenerateurForet.Nature.Pierre;
            }

            bool couvertParUnMur(int x, int y)
            {
                // Un mur en (wx, wy) couvre la colonne wx et les rangees wy, wy+1, wy+2.
                for (int d = 0; d <= 2; d++)
                    if (estEnceinte(x, y - d)) return true;
                return false;
            }

            for (int y = CY - DEMI; y <= CY + DEMI; y++)
                for (int x = CX - DEMI; x <= CX + DEMI; x++)
                    if (estPierre(x, y) && couvertParUnMur(x, y)) interieurCache++;

            // Les props, meubles et prefabs : tout SpriteRenderer pose dans le camp dont la
            // case est couverte par un mur. On les cherche par leur position monde, parce
            // que c'est ainsi que le joueur les voit — pas par leur appartenance a un objet.
            foreach (var r in Object.FindObjectsByType<SpriteRenderer>(
                         FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r.sortingLayerName != "Props") continue;

                var p = r.transform.position;
                int cx = Mathf.RoundToInt(p.x);
                int cy = Mathf.RoundToInt(p.y);

                if (Mathf.Abs(cx - CX) > DEMI || Mathf.Abs(cy - CY) > DEMI) continue;
                if (couvertParUnMur(cx, cy)) propsCaches++;
            }

            sb.AppendLine("cellules de mur posees : " + poses);
            sb.AppendLine("  dont faces visibles  : " + facesPosees
                        + "   (rien au sud)");
            sb.AppendLine("  dont cretes seules   : " + cretesPosees
                        + "   (un mur au sud les cache)");
            sb.AppendLine("calque de tri          : " + rendu.sortingLayerName
                        + "   ordre " + rendu.sortingOrder
                        + "   mode " + rendu.mode);
            sb.AppendLine("ancre du Tilemap       : " + tuilemap.tileAnchor);
            sb.AppendLine();
            sb.AppendLine("  Une cellule sur deux porte une face visible, en moyenne :");
            sb.AppendLine("  dans une course, seule la plus au sud en montre une. Les");
            sb.AppendLine("  autres ne dessinent que leur crete, ce qui rend le sommet");
            sb.AppendLine("  du mur CONTINU au lieu d'alterner clair et sombre.");
            sb.AppendLine();
            sb.AppendLine("  === CE QUE LES MURS RECOUVRENT ===");
            sb.AppendLine("  cellules de sol du camp masquees : " + interieurCache);
            sb.AppendLine("  props masques                    : " + propsCaches);
            sb.AppendLine();

            if (propsCaches > 0)
            {
                sb.AppendLine("  >>> " + propsCaches + " prop(s) sont CACHES par un mur.");
                sb.AppendLine("      Ils existent, la collision est active, mais le joueur ne");
                sb.AppendLine("      les voit pas : ils sont derriere un mur de 3 cellules.");
                sb.AppendLine("      Les deplacer, ou reduire le mur.");
            }
            else if (interieurCache > 0)
            {
                sb.AppendLine("  Aucun prop cache. Les " + interieurCache + " cellules masquees");
                sb.AppendLine("  sont du sol nu, au pied du mur sud — c'est la conséquence");
                sb.AppendLine("  normale d'un mur de 3 cellules, et non un defaut de tri.");
            }

            sb.AppendLine();
            sb.AppendLine("  Les trois cellules d'un mur occupent y, y+1 et y+2 a partir de");
            sb.AppendLine("  sa cellule de sol. L'ancre (0.5, 0) est ce qui place le PIED");
            sb.AppendLine("  sur le bas de la case — avec l'ancre par defaut (0.5, 0.5), le");
            sb.AppendLine("  mur monterait d'une demi-case de trop.");
            sb.AppendLine();
            sb.AppendLine("  L'ordre de tri par cellule vient de `TuileTrieeParY`, pas du");
            sb.AppendLine("  Tilemap : un mur du sud doit passer DEVANT un mur du nord qui");
            sb.AppendLine("  le chevauche sur deux cellules. Sans ce tri, l'ordre dependrait");
            sb.AppendLine("  du decoupage en paquets, donc du hasard.");

            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/41. Effacer le mur du camp")]
        public static void MenuEffacer()
        {
            var go = GameObject.Find(NOM_TILEMAP);
            if (go == null) { Debug.Log("Aucun « " + NOM_TILEMAP + " » a effacer."); return; }

            var tm = go.GetComponent<Tilemap>();
            if (tm != null) tm.ClearAllTiles();
            Debug.Log("Mur du camp efface.");
        }
    }
}
