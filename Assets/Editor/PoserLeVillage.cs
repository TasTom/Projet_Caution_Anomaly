using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Point d'entrée principal du générateur de village : délègue au pipeline
    /// 2.5D plongeant 52° (Blender + FLUX 3 Klein 128 PPU + terrain organique splatmap).
    /// </summary>
    public static class PoserLeVillage
    {
        public static string Importer() { return Village25DBuilder.Importer(); }
        public static string Poser() { return Village25DBuilder.Construire(); }
        public static string Verifier() { return Village25DBuilder.Verifier(); }
        public static string SauvegarderEtCapturer() { return Village25DBuilder.SauvegarderEtCapturer(); }
        public static string RapportDeForme() { return Village25DBuilder.Verifier(); }

        [MenuItem("Caution Anomaly/60. Poser le village")]
        public static void Menu() { Debug.Log(Poser()); }

        [MenuItem("Caution Anomaly/61. Verifier le village")]
        public static void MenuVerifier() { Debug.Log(Verifier()); }
    }
}
