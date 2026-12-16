using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : la couche d'ombre du camp est-elle la, et est-elle visible ?
    ///
    /// LE PIEGE, et il est facile d'y tomber. L'ombre se pose, la couche affiche 49 cellules,
    /// et pourtant la capture ne montre RIEN. Trois raisons possibles, et elles se
    /// distinguent par une seule question : la couche existe-t-elle ?
    ///
    ///   1. la couche n'a pas ete creee — le menu n'a jamais tourne ;
    ///   2. la couche existe mais son rendu est DESACTIVE — c'est le comportement voulu,
    ///      et c'est aussi la raison la plus probable ;
    ///   3. la couche est visible mais la capture ne la rend pas.
    ///
    /// Le cas 2 est le piege parce qu'il est VOLONTAIRE : `PoserLOmbreDuCamp` laisse le
    /// rendu eteint, parce qu'une ombre posee ecraserait les sprites du joueur et des mobs
    /// en jeu. Le menu de capture l'allume puis le rendormit — donc apres la capture, la
    /// couche est de nouveau invisible, et une capture manuelle ulterieure ne montrera
    /// rien. Ce n'est pas un bug, c'est l'outil qui fait ce qu'il doit faire.
    ///
    /// Cette sonde tranche, et elle dit aussi si la cellule d'ombre est bien une TILE et
    /// pas un simple sprite — parce que poser un SpriteRenderer sur un Tilemap ne rend
    /// rien, silencieusement.
    /// </summary>
    public static class SonderLOmbre
    {
        public static string Rapport()
        {
            var sb = new StringBuilder();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

            var go = GameObject.Find("Camp_Ombre");
            if (go == null)
            {
                sb.AppendLine("Camp_Ombre INTROUVABLE.");
                sb.AppendLine("  -> le menu 27 n'a pas ete joue, ou la scene a ete regeneree depuis.");
                sb.AppendLine("  -> RAPPEL : `PoserLaForet.PoserTout()` recree le camp et SUPPRIME");
                sb.AppendLine("     ce qui est sous `Camp_Enceinte`. L'ombre doit etre reposee apres");
                sb.AppendLine("     chaque regeneration — c'est une dependance d'ordre, pas un oubli.");
                return sb.ToString();
            }

            var tm = go.GetComponent<Tilemap>();
            var rendu = go.GetComponent<TilemapRenderer>();

            sb.AppendLine("=== ETAT DE LA COUCHE D'OMBRE ===");
            sb.AppendLine();
            sb.AppendLine("  objet       : " + go.name);
            sb.AppendLine("  parent      : " + (go.transform.parent ? go.transform.parent.name : "(racine)"));
            sb.AppendLine("  couche      : " + LayerMask.LayerToName(go.layer) + " (" + go.layer + ")");
            sb.AppendLine("  Tilemap     : " + (tm != null ? "present" : "ABSENT"));
            sb.AppendLine("  Renderer    : " + (rendu != null ? (rendu.enabled ? "ACTIF" : "DESACTIF") : "ABSENT"));

            if (tm == null) return sb.ToString();

            int cellules = 0;
            TileBase uneTuile = null;
            var b = tm.cellBounds;
            for (int y = b.yMin; y <= b.yMax; y++)
                for (int x = b.xMin; x <= b.xMax; x++)
                {
                    var t = tm.GetTile(new Vector3Int(x, y, 0));
                    if (t == null) continue;
                    cellules++;
                    if (uneTuile == null) uneTuile = t;   // une VRAIE cellule, pas le coin des bornes
                }

            sb.AppendLine("  cellules    : " + cellules);
            sb.AppendLine("  tuile       : " + (uneTuile != null
                ? uneTuile.name + "   sprite=" + (uneTuile is Tile tt && tt.sprite != null
                    ? tt.sprite.name + "  " + tt.sprite.rect.width + "x" + tt.sprite.rect.height
                    : "AUCUN")
                : "aucune"));
            sb.AppendLine();

            if (rendu != null && !rendu.enabled)
            {
                sb.AppendLine("  >>> L'OMBRE EST CACHEE. C'est l'etat voulu.");
                sb.AppendLine();
                sb.AppendLine("  La couche ne se voit qu'entre le menu 27 (poser) et le menu 28");
                sb.AppendLine("  (capturer), qui l'allume puis le rendormit aussitot. Une capture");
                sb.AppendLine("  manuelle ulterieure ne la montrera donc pas : c'est attendu.");
                sb.AppendLine();
                sb.AppendLine("  Pour la voir durablement, activer le menu 29 à l'envers — c'est-a-dire");
                sb.AppendLine("  cocher le TilemapRenderer de « Camp_Ombre » dans l'inspecteur, et");
                sb.AppendLine("  penser à le decocher ensuite.");
            }

            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/30. Sonder l'ombre du camp")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
