using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>Point d'entrée historique ; le village est désormais ouvert et habillé.</summary>
    public static class PoserLeVillage
    {
        public static string Poser() { return VillageOuvert.Construire(); }
        public static string Verifier() { return VillageOuvert.Verifier(); }
        public static string SauvegarderEtCapturer() { return VillageOuvert.SauvegarderEtCapturer(); }
        public static string RapportDeForme() { return VillageOuvert.Verifier(); }
        [MenuItem("Caution Anomaly/60. Poser le village")]
        public static void Menu() { Debug.Log(Poser()); }
        [MenuItem("Caution Anomaly/61. Verifier le village")]
        public static void MenuVerifier() { Debug.Log(Verifier()); }
    }
}