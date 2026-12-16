using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>Maisons ouvertes en coupe, construites en tuiles indépendantes.</summary>
    public static class BatirUneMaison
    {
        public const int HAUTEUR = 5;
        public const int GRAINE = 20482;
        const string DOSSIER = "Assets/TileSheet/MurPack/murpack_";
        static TileBase plein, gauche, droite, couronnement;

        public static string ChargerLesPieces()
        {
            // Les variantes comprennent des fragments et des angles : elles ne
            // sont pas interchangeables. Ces quatre silhouettes ont été vérifiées.
            plein = AssetDatabase.LoadAssetAtPath<TileBase>(DOSSIER + "mur_plein_0.asset");
            gauche = AssetDatabase.LoadAssetAtPath<TileBase>(DOSSIER + "jambage_gauche_0.asset");
            droite = AssetDatabase.LoadAssetAtPath<TileBase>(DOSSIER + "jambage_droit_0.asset");
            couronnement = AssetDatabase.LoadAssetAtPath<TileBase>(DOSSIER + "couronnement_0.asset");
            if (plein == null || gauche == null || droite == null || couronnement == null)
                throw new InvalidOperationException("Pièces de maison manquantes.");
            return "4 pièces modulaires vérifiées ; profondeur 5 ; entrée de 2 cellules";
        }

        public static bool EstMur(int dx, int dy, int largeur)
        {
            int porte = largeur / 2 - 1;
            return dy >= HAUTEUR - 2 || dx == 0 || dx == largeur - 1
                || (dy == 0 && (dx < porte || dx > porte + 1));
        }

        public static int Poser(Tilemap murs, int x, int y, int largeur, System.Random rng, Tilemap sol)
        {
            if (largeur < 5) throw new ArgumentOutOfRangeException(nameof(largeur));
            ChargerLesPieces();
            // Vérifier toute l'emprise avant écriture évite d'écraser une maison voisine.
            for (int dy = 0; dy < HAUTEUR; dy++)
                for (int dx = 0; dx < largeur; dx++)
                    if (murs.HasTile(new Vector3Int(x + dx, y + dy, 0))) return 0;
            int compte = 0;
            Color teinte = Color.Lerp(new Color(0.82f, 0.75f, 0.65f), Color.white, (float)rng.NextDouble() * 0.4f);
            for (int dy = 0; dy < HAUTEUR; dy++)
                for (int dx = 0; dx < largeur; dx++)
                {
                    var c = new Vector3Int(x + dx, y + dy, 0);
                    // Le sol reste du dallage : l'ancien code y posait des briques de façade.
                    if (sol != null && sol.HasTile(c))
                    { sol.SetTileFlags(c, TileFlags.None); sol.SetColor(c, teinte); }
                    if (!EstMur(dx, dy, largeur)) continue;
                    murs.SetTile(c, dy == HAUTEUR - 1 ? couronnement
                        : dy == HAUTEUR - 2 || dy == 0 ? plein : dx == 0 ? gauche : droite);
                    compte++;
                }
            return compte;
        }
        public static string Rapport() { return ChargerLesPieces(); }
        [MenuItem("Caution Anomaly/62. Batir une maison")]
        public static void Menu() { Debug.Log(Rapport()); }
    }
}
