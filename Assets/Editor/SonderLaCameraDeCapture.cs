using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : pourquoi le camp sort NOIR de la capture, alors que les 22 500 tuiles du
    /// sol sont posees et le rendu actif ?
    ///
    /// L'ETAT, et il est incontestable par trois mesures independantes :
    ///
    ///     SonderLeSol     Tilemap  73 types  22 500 cellules  rendu ACTIF
    ///     SonderLePave    pave_0   couverture 100 %  source Assets/TileSheet/Pave
    ///     le PNG lui-meme 5 couleurs, alpha 255, aucun noir
    ///
    /// Le pixel de la capture est (0, 0, 0) — NOIR PUR. Ce n'est pas un pave sombre, ni
    /// une ombre, ni un aplat : c'est la couleur de fond de la camera, celle que pose
    /// `CaptureVues` avant le rendu.
    ///
    /// Autrement dit : rien n'est dessine LA ou on regarde. La capture ne defile pas sur
    /// une zone vide — elle capture le fond, parce que la camera ne pointe pas le camp, ou
    /// parce que le rendu ne se fait pas.
    ///
    /// ON REGARDE DONC LA CAMERA. Sa position, sa taille orthographique, son calque de
    /// tri, et surtout son `targetTexture` et son `cullingMask` : un camera qui ne voit
    /// QUE les calques de decor ne montrera jamais le sol, quelle que soit la scene.
    /// C'est le piege le plus probable, et il ne se diagnose pas en regardant l'image —
    /// il se diagnose en regardant ce que la camera est reellement calee sur.
    /// </summary>
    public static class SonderLaCameraDeCapture
    {
        public static string Rapport()
        {
            var sb = new StringBuilder();

            Camera[] cameras = Camera.allCameras;

            sb.AppendLine("=== CAMERAS DE LA SCENE ===");
            sb.AppendLine("  cameras actives : " + cameras.Length);
            sb.AppendLine();

            foreach (var cam in cameras)
            {
                sb.AppendLine("  camera : " + cam.name);
                sb.AppendLine("      position       : " + cam.transform.position);
                sb.AppendLine("      orthoSize      : " + cam.orthographicSize);
                sb.AppendLine("      cullingMask    : " + cam.cullingMask
                            + "   (couches visibles)");
                sb.AppendLine("      targetTexture  : " + (cam.targetTexture == null
                                                        ? "AUCUN" : cam.targetTexture.name));
                sb.AppendLine("      background     : " + cam.backgroundColor
                            + "   flags " + cam.clearFlags);
                sb.AppendLine("      near / far     : " + cam.nearClipPlane + " / " + cam.farClipPlane);
                sb.AppendLine("      active         : " + cam.enabled);
                sb.AppendLine("      gameObject actif : " + cam.gameObject.activeInHierarchy);
                sb.AppendLine();
            }

            sb.AppendLine("=== CE QU'IL FAUT COMPARER ===");
            sb.AppendLine();
            sb.AppendLine("  Si le cullingMask ne contient PAS la couche du sol — la couche");
            sb.AppendLine("  affectee au GameObject « Tilemap » — la camera ne le verra jamais.");
            sb.AppendLine("  Le masque se lit en bits : couche N = 1 << N.");
            sb.AppendLine();

            // On retrouve la couche reelle du sol, et on dit si la camera la voit.
            foreach (var racine in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var tm in racine.GetComponentsInChildren<Tilemap>(true))
                {
                    if (tm.name != "Tilemap") continue;
                    int couche = tm.gameObject.layer;
                    bool vuPar = (cameras.Length > 0) && (cameras[0].cullingMask & (1 << couche)) != 0;
                    sb.AppendLine("  sol « Tilemap » : couche " + couche
                                + "   bit = " + (1 << couche)
                                + "   vu par la camera : " + vuPar);
                }

            return sb.ToString();
        }

        [MenuItem("Caution Anomaly/35. Sonder la camera de capture")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
