using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Point d'entrée principal du générateur de village : délègue au pipeline
    /// Moonlighter Pixel Art HD 128x128 (VillageMoonlighter128).
    /// </summary>
    public static class PoserLeVillage
    {
        public static string Importer() { return VillageMoonlighter128.Importer(); }
        public static string Poser() { return VillageMoonlighter128.Construire(); }
        public static string Verifier() { return VillageMoonlighter128.Verifier(); }
        public static string SauvegarderEtCapturer() { return VillageMoonlighter128.SauvegarderEtCapturer(); }
        public static string RapportDeForme() { return VillageMoonlighter128.Verifier(); }

        [MenuItem("Caution Anomaly/60. Poser le village")]
        public static void Menu() { Debug.Log(Poser()); }

        [MenuItem("Caution Anomaly/61. Verifier le village")]
        public static void MenuVerifier() { Debug.Log(Verifier()); }
    }
}
