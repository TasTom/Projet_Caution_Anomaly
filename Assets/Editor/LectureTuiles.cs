using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Le point de lecture PIXEL des tuiles du pack, pour les outils d'habillage.
    ///
    /// Historique — a lire avant d'accuser ce fichier.
    ///
    /// Les outils d'habillage (PoseDesBords, SonderLesTuiles) ont besoin de connaitre la
    /// FORME dessinee dans une tuile, pas seulement son nom. La premiere tentative lisait
    /// directement <c>sprite.texture.GetPixel</c>, et elle a echoue de trois facons, toutes
    /// silencieuses :
    ///
    ///   1. la texture n'est pas lisible. <c>GetPixel</c> ne leve alors RIEN sur une
    ///      texture non lisible — il rend du gris moyen. Le diagnostic etait donc faux,
    ///      pas absent.
    ///   2. le paquet livre DXT5 : les valeurs lues sont la version compressee du dessin.
    ///      Une bande de 1 px mesuree 0,52 en DXT5 mesure 0,36 en non compresse — les
    ///      creneaux et les lignes de maçonnerie disparaissaient purement et simplement.
    ///   3. la meme planche est importee DEUX FOIS dans le projet (Texture/ et
    ///      TileSheet/Sols_Murs/). Selon celle que le sprite tire, la lecture change.
    ///
    /// D'ou ce fichier : il bascule la texture en non compresse et lisible, lit, puis
    /// restaure les reglages D'ORIGINE — ceux qu'il a lus avant de toucher a quoi que ce
    /// soit, pas ceux qu'il suppose. Un outil qui laisse un asset tiers modifie apres son
    /// passage est un outil qui ment sur l'etat du depot.
    ///
    /// Cout assume : un aller-retour d'import par texture, et une reimportation en fin de
    /// lecture. C'est le prix d'une mesure juste, et il se paie une fois par passe.
    /// </summary>
    public static class LectureTuiles
    {
        /// <summary>Les reglages d'import d'une texture, pour pouvoir les remettre a l'identique.</summary>
        struct Reglages
        {
            public bool lisible;
            public TextureImporterCompression compression;
            public bool appliques;
        }

        static readonly Dictionary<Texture2D, Reglages> memo = new Dictionary<Texture2D, Reglages>();

        /// <summary>
        /// Ouvre une lecture fiable de la texture, en changeant ses reglages si besoin.
        /// Appeler <see cref="FermerTout"/> quand la lecture est finie.
        /// </summary>
        public static void Ouvrir(Texture2D tex)
        {
            if (tex == null || memo.ContainsKey(tex)) return;

            string chemin = AssetDatabase.GetAssetPath(tex);
            var importeur = AssetImporter.GetAtPath(chemin) as TextureImporter;

            if (importeur == null)
            {
                // Pas d'importeur : c'est une texture fabriquee en memoire, deja lisible.
                memo[tex] = new Reglages { appliques = false };
                return;
            }

            var origine = new Reglages
            {
                lisible = importeur.isReadable,
                compression = importeur.textureCompression,
                appliques = true
            };

            if (!importeur.isReadable || importeur.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importeur.isReadable = true;
                importeur.textureCompression = TextureImporterCompression.Uncompressed;
                importeur.SaveAndReimport();
            }

            memo[tex] = origine;
        }

        /// <summary>
        /// Ouvre la lecture d'une tuile et dit si elle est exploitable. Raccourci pour les
        /// appels qui n'ont que la tuile sous la main.
        /// </summary>
        public static bool OuvrirSiBesoin(Tile t)
        {
            if (t == null || t.sprite == null) return false;
            Ouvrir(t.sprite.texture);
            return t.sprite.texture.isReadable;
        }

        /// <summary>Rend aux textures leurs reglages d'import d'origine.</summary>
        public static void FermerTout()
        {
            foreach (var kv in memo)
            {
                Texture2D tex = kv.Key;
                Reglages r = kv.Value;
                if (!r.appliques || tex == null) continue;

                string chemin = AssetDatabase.GetAssetPath(tex);
                var importeur = AssetImporter.GetAtPath(chemin) as TextureImporter;
                if (importeur == null) continue;

                if (importeur.isReadable != r.lisible || importeur.textureCompression != r.compression)
                {
                    importeur.isReadable = r.lisible;
                    importeur.textureCompression = r.compression;
                    importeur.SaveAndReimport();
                }
            }

            memo.Clear();
        }

        /// <summary>
        /// Lit la luminance (0,299 R + 0,587 V + 0,114 B) d'un pixel de tuile.
        ///
        /// Une texture NON LISIBLE rend du gris moyen sans lever d'exception : on refuse
        /// plutot que de rendre une mesure inventee qui aurait l'air d'une mesure.
        /// </summary>
        public static float Luminance(Tile t, int px, int py)
        {
            if (t == null || t.sprite == null) return 0f;

            Texture2D tex = t.sprite.texture;
            if (!tex.isReadable) return -1f;

            Rect r = t.sprite.textureRect;
            Color c = tex.GetPixel(Mathf.RoundToInt(r.x) + px, Mathf.RoundToInt(r.y) + py);
            return 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
        }

        /// <summary>La couleur d'un pixel de tuile, ou null si la texture n'est pas lisible.</summary>
        public static Color? Couleur(Tile t, int px, int py)
        {
            if (t == null || t.sprite == null) return null;

            Texture2D tex = t.sprite.texture;
            if (!tex.isReadable) return null;

            Rect r = t.sprite.textureRect;
            return tex.GetPixel(Mathf.RoundToInt(r.x) + px, Mathf.RoundToInt(r.y) + py);
        }

        /// <summary>La taille en pixels d'une tuile. Le pack est en 32x32, mais on ne le suppose pas.</summary>
        public static Vector2Int Taille(Tile t)
        {
            if (t == null || t.sprite == null) return Vector2Int.zero;
            Rect r = t.sprite.textureRect;
            return new Vector2Int(Mathf.RoundToInt(r.width), Mathf.RoundToInt(r.height));
        }
    }
}
