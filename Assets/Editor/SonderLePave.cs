using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : ce que couvre REELLEMENT une tuile, et lesquelles sont posees.
    ///
    /// CE QUE CETTE SONDE A DIT, ET CE QU'IL A FALLUT CORRIGER APRES COUP.
    ///
    /// Une premiere version lisait aussi les PIXELS de la texture du sprite, pour verifier
    /// si la tuile portait de l'herbe sur son pourtour. Elle a produit une carte de 32 x 32
    /// parfaitement dessinee — et entierement fausse. La moyenne RGB rapportee etait
    /// exactement (0, 0, 0) : `Texture2D.GetPixels` renvoie du NOIR OPAQUE quand la
    /// texture n'est pas lisible, sans lever d'exception. Une carte de « 100 % de la
    /// surface en vert » a donc ete construite sur du noir, et elle etait credible.
    ///
    /// Cette lecture a ete SUPPRIMEE. Elle ne pouvait rien prouver, et une sonde qui
    /// conclut faux est plus dangereuse qu'une sonde absente : elle donne un air de
    /// certitude a une mesure qui n'a jamais eu lieu. La regle qui la remplace tient en une
    /// ligne — quand deux instruments se contredisent, verifier lequel des deux ment. Ici
    /// la confrontation avec la capture a tranche immediatement.
    ///
    /// CE QUI RESTE, et qui est solide : la COUVERTURE. On suit le GUID depuis la scene
    /// jusqu'a l'asset, et on compare ce que le sprite DESSINE (rect / PPU) a ce que la
    /// cellule OUVRE (taille de tuile x taille de cellule). C'est le seul calcul qui decide
    /// si une tuile se pose juste, et il ne depend d'aucune lecture de pixels.
    ///
    /// D'ou sort le defaut du pave, lui, n'est PAS ici. Il est dans l'art : les pieces
    /// « TX Tileset Grass Pavement » contiennent 19 a 30 % de pixels d'herbe, ce que
    /// seule une lecture de la planche PNG revele. Voir `Tools/comfyui/fabriquer_pave.py`.
    /// </summary>
    public static class SonderLePave
    {
        public static string Rapport()
        {
            var sb = new StringBuilder();

            Tilemap sol = TrouverLeSol();
            if (sol == null) { sb.AppendLine("Tilemap introuvable."); return sb.ToString(); }

            // On cherche une cellule de pave et on remonte jusqu'a elle. Les tuiles
            // generees ne contiennent pas « Pavement » dans leur nom : on accepte donc
            // aussi « pave_ », sinon la sonde ne trouverait plus rien depuis l'installation.
            Tile trouvee = null;
            Vector3Int ou = default;
            for (int y = 25; y >= 3 && trouvee == null; y--)
                for (int x = 62; x <= 88 && trouvee == null; x++)
                {
                    var t = sol.GetTile(new Vector3Int(x, y, 0)) as Tile;
                    if (t == null || t.sprite == null) continue;
                    string n = t.sprite.name;
                    if (n.Contains("Pavement") || n.StartsWith("pave_"))
                    { trouvee = t; ou = new Vector3Int(x, y, 0); }
                }

            if (trouvee == null) { sb.AppendLine("Aucune tuile de pave trouvee."); return sb.ToString(); }

            Sprite sp = trouvee.sprite;
            var rect = sp.rect;

            sb.AppendLine("=== LA CHAINE COMPLETE, DE LA SCENE A LA SOURCE ===");
            sb.AppendLine();
            sb.AppendLine("  cellule mesuree   : " + ou.x + "," + ou.y);
            sb.AppendLine("  nom de la tuile   : " + trouvee.name);
            sb.AppendLine("  nom du sprite     : " + sp.name);
            sb.AppendLine("  source            : " + AssetDatabase.GetAssetPath(sp));
            sb.AppendLine();
            sb.AppendLine("  sprite.rect       : " + rect.width + " x " + rect.height);
            sb.AppendLine("  sprite PPU        : " + sp.pixelsPerUnit);
            sb.AppendLine("  sprite pivot      : " + sp.pivot);

            // `Tile.size` a ete renomme entre les versions d'Unity : passer par
            // SerializedObject lit le champ serialise quel que soit son nom, et donne en
            // prime la valeur reellement enregistree sur l'asset.
            var so = new SerializedObject(trouvee);
            var pSize = so.FindProperty("m_Size");
            Vector2Int tailleTuile = (pSize != null && pSize.propertyType == SerializedPropertyType.Vector2Int)
                ? pSize.vector2IntValue : Vector2Int.one;
            var pAncre = so.FindProperty("m_TileAnchor");
            Vector2Int ancre = pAncre != null ? pAncre.vector2IntValue : Vector2Int.zero;

            sb.AppendLine("  tile  m_Size      : " + tailleTuile.x + " x " + tailleTuile.y
                        + (pSize == null ? "   (champ absent : lecture impossible)" : ""));
            sb.AppendLine("  tile  m_TileAnchor: " + ancre.x + " x " + ancre.y);
            sb.AppendLine("  tilemap  cellSize : " + sol.cellSize.x + " x " + sol.cellSize.y);
            sb.AppendLine("  tilemap  tileAnch : " + sol.tileAnchor);
            sb.AppendLine();

            // Ce que la tuile couvre reellement, en unites monde.
            float largeurSprite = rect.width / sp.pixelsPerUnit;
            float hauteurSprite = rect.height / sp.pixelsPerUnit;
            float largeurTuile = tailleTuile.x * sol.cellSize.x;
            float hauteurTuile = tailleTuile.y * sol.cellSize.y;

            float couvertureX = largeurSprite / largeurTuile;
            float couvertureY = hauteurSprite / hauteurTuile;

            sb.AppendLine("  ce que la tuile DESSINE : " + largeurSprite.ToString("0.0000")
                        + " x " + hauteurSprite.ToString("0.0000") + " unite(s)");
            sb.AppendLine("  ce que la cellule OUVRE : " + largeurTuile.ToString("0.0000")
                        + " x " + hauteurTuile.ToString("0.0000") + " unite(s)");
            sb.AppendLine();
            sb.AppendLine("  COUVERTURE           : " + couvertureX.ToString("P2") + "  x  "
                        + couvertureY.ToString("P2"));
            sb.AppendLine();

            if (couvertureX >= 0.995f && couvertureY >= 0.995f)
            {
                sb.AppendLine("  La tuile couvre sa cellule entierement. Aucune bande de fond ne");
                sb.AppendLine("  peut apparaitre ENTRE deux tuiles : le pave est pose plein.");
                sb.AppendLine();
                sb.AppendLine("  Donc si une grille traversait le sol du camp, elle ne serait");
                sb.AppendLine("  pas un decalage de pose : elle serait DANS le dessin des tuiles.");
                sb.AppendLine("  Il faut le lire sur la planche PNG, pas ici.");
            }
            else
            {
                sb.AppendLine("  >>> LA TUILE NE COUVRE PAS LA CELLULE.");
                sb.AppendLine("      il manque " + (largeurTuile - largeurSprite).ToString("0.0000")
                            + " unite en x, " + (hauteurTuile - hauteurSprite).ToString("0.0000")
                            + " en y, soit " + ((1f - couvertureX * couvertureY) * 100f).ToString("0.0")
                            + " % de chaque cellule — la bande de fond.");
                if (Mathf.Approximately(couvertureX, couvertureY))
                    sb.AppendLine("      Les deux couvertures sont egales : le sprite est entier, c'est l'ECHELLE qui est fausse (PPU).");
                else
                    sb.AppendLine("      Elles different : c'est le RECT du sprite qui est tronque.");
            }

            return sb.ToString();
        }

        /// <summary>Le premier Tilemap de la scene qui porte vraiment des cellules.</summary>
        static Tilemap TrouverLeSol()
        {
            foreach (var racine in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var tm in racine.GetComponentsInChildren<Tilemap>(true))
                    if (tm.name == "Tilemap" && tm.GetUsedTilesCount() > 1) return tm;
            return null;
        }

        /// <summary>
        /// Liste les sprites REELLEMENT poses sur les cellules de pave, avec le rectangle
        /// qu'ils occupent dans l'atlas.
        ///
        /// Pourquoi ne pas se contenter du nom. « TX Tileset Grass Pavement 3 » ne dit pas
        /// QUELLE piece c'est : le nom est un rang dans une planche, et l'atlas n'est pas
        /// toujours tranche dans l'ordre du nom. C'est deja ce qui a fait perdre une
        /// mesure : on a lu le bloc (colonne 1, rangee 5) en croyant lire la piece 3, et on
        /// en a conclu « 100 % pierre » sur une piece qui ne l'etait pas.
        ///
        /// Le rect est la seule identite veridique d'un sprite tranche, et c'est celle
        /// qu'on donne au mesureur. Tout se mesure donc sur le rectangle annonce, jamais
        /// sur le nom.
        /// </summary>
        public static string LesTuilesDuPave()
        {
            var sb = new StringBuilder();
            Tilemap sol = TrouverLeSol();
            if (sol == null) return "Tilemap introuvable.";

            var comptes = new System.Collections.Generic.Dictionary<string, int>();

            for (int y = 27; y >= 1; y--)
                for (int x = 62; x <= 88; x++)
                {
                    var t = sol.GetTile(new Vector3Int(x, y, 0)) as Tile;
                    if (t == null || t.sprite == null) continue;
                    string n = t.sprite.name;
                    if (!n.Contains("Pavement") && !n.StartsWith("pave_")) continue;
                    string cle = t.sprite.name + "   rect(" + (int)t.sprite.rect.x + ","
                               + (int)t.sprite.rect.y + ")  " + t.sprite.texture.name;
                    comptes.TryGetValue(cle, out int k);
                    comptes[cle] = k + 1;
                }

            sb.AppendLine("=== SPRITES REELLEMENT POSES SUR LE PAVE DU CAMP ===");
            sb.AppendLine();
            if (comptes.Count == 0)
            {
                sb.AppendLine("  AUCUN — le pave utilise ne porte aucun de ces noms.");
                return sb.ToString();
            }

            foreach (var kv in comptes)
                sb.AppendLine("  " + kv.Value.ToString().PadLeft(4) + " cellules  " + kv.Key);

            sb.AppendLine();
            sb.AppendLine("  RAPPEL DE LECTURE, pour les atlas du pack : ils font 256 x 256");
            sb.AppendLine("  sur une grille de 32 px, soit 8 colonnes. Un rect (x, y) se lit en");
            sb.AppendLine("  coordonnees UNITY, c'est-a-dire depuis le BAS de l'image. La rangee");
            sb.AppendLine("  en coordonnees IMAGE (haut en bas) vaut  7 - (y / 32).");

            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/21. Sonder la couverture du pave")]
        public static void Menu() { Debug.Log(Rapport()); }

        [MenuItem("Caution Anomaly/22. Lister les tuiles du pave")]
        public static void MenuTuiles() { Debug.Log(LesTuilesDuPave()); }
    }
}
