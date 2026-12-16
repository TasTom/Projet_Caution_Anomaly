using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Prepare les tuiles du mur 2.5D de 3 cellules de haut, et les ombres degradees.
    ///
    /// LE POINT QUI REND CE MUR DIFFERENT DE TOUS LES AUTRES, et c'est une ancre.
    ///
    /// Une tuile ordinaire occupe sa cellule, et rien de plus. Celle-la fait 32 x 96 px —
    /// trois cellules de haut — mais elle ne doit toucher qu'UNE cellule de la grille : celle
    /// du sol sur lequel le mur s'eleve. Les deux cellules au-dessus restent du decor
    /// ordinaire, et le mur passe DEVANT.
    ///
    /// C'est realise par `m_TileAnchor`. Unity dessine le sprite de facon que son PIVOT
    /// tombe sur l'ancre, comptee en cellules depuis le coin bas-gauche de la cellule. Avec
    /// un sprite de 3 cellules dont le pivot est au centre, il faut donc lever l'ancre de
    /// 1,5 cellule pour que le bas du sprite repose sur le sol.
    ///
    ///     m_Size         (1, 1)      une seule cellule occupee
    ///     m_TileAnchor   (0.5, 1.5)  le sprite s'eleve de 3 cellules au-dessus
    ///
    /// Sans ce decalage, le mur serait centre sur sa cellule : la moitie deborderait vers
    /// le bas, SOUS le sol, et le joueur semblerait marcher dans le mur. C'est un defaut
    /// qui ne se voit pas sur une capture isolee de la tuile — il n'apparait qu'en jeu.
    ///
    /// LE CALQUE DE TRI, et il n'est pas negociable.
    ///
    /// Unity dessine les cellules d'un Tilemap dans l'ordre de leur Y croissant : la cellule
    /// de sol en y=4 est dessinee APRES celle de y=3, et par-dessus. Or le mur de 3 cellules
    /// pose en y=3 deborde jusqu'a y=5, donc sur les cellules de sol de y=4 et y=5. Le sol
    /// masquerait le mur — exactement l'inverse de ce qu'on veut, puisque le joueur passe
    /// derriere le mur.
    ///
    /// Il faut donc un SECOND Tilemap, dessine apres le sol. Le projet a un calque de tri
    /// « Mur », juste au-dessus de « Sol » : il est fait pour cela. C'est pourquoi le mur ne
    /// vit pas sur le calque de sol, et pourquoi cette separation est documentee ici.
    /// </summary>
    public static class InstallerLeMur3D
    {
        const string DOSSIER = "Assets/TileSheet/Mur3D";
        const int PPU = 32;
        const int LARGEUR = 32;
        const int HAUTEUR = 96;          // 3 cellules

        [MenuItem("Caution Anomaly/36. Installer le mur 3D")]
        public static void Menu() { Debug.Log(Installer()); }

        public static string Installer()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== MUR 2.5D — 3 CELLULES DE HAUT ===");
            sb.AppendLine();

            int exposes = 0, couverts = 0, ombres = 0;

            // LES DEUX VARIANTES DE MUR, et pourquoi il en faut deux.
            //
            // `mur3d_N` porte une face : c'est le mur tel qu'on le voit quand rien ne le
            // cache devant. `mur3d_couvert_N` n'a QUE son couronnement, la face etant
            // transparente : c'est le mur tel qu'il doit apparaitre quand un autre mur se
            // trouve juste au sud de lui.
            //
            // Sans la seconde variante, chaque cellule d'une course nord-sud dessine sa
            // propre face, et la crete alterne clair / sombre une fois par cellule — mesure
            // sur la capture : 137 / 95 / 137 / 95. Une seule face doit se voir, celle du
            // mur le plus au sud.
            for (int i = 0; i < 4; i++) { if (InstallerUne(sb, "mur3d_" + i, estUnMur: true)) exposes++; }
            for (int i = 0; i < 4; i++) { if (InstallerUne(sb, "mur3d_couvert_" + i, estUnMur: true)) couverts++; }

            // IL N'Y A PAS DE RANG INTERIEUR, et il ne doit pas y en avoir un.
            //
            // Le mur est reste a UNE cellule de large (face 2 + couronnement 1, soit
            // 3 unites de haut). C'est un choix de l'auteur, tranche le 2026-09-27.
            //
            // Un rang interieur avait ete pose, dans l'intention de donner au mur une
            // epaisseur REELLE. Il ne peut pas en avoir, et la raison est geometrique :
            //
            //   - le rang interieur etait pose sur la case voisine VERS LE CENTRE du
            //     camp, donc a COTE du mur et non dessous ;
            //   - sa tuile fait 2 unites de haut, le mur en fait 3 — son sommet arrive
            //     donc TOUJOURS une unite SOUS le sommet du mur, et il n'ajoute jamais
            //     d'epaisseur. Il ne fait que repeindre par-dessus.
            //
            // Pire, il remplacait le couronnement. Sur une facade qui court nord-sud,
            // chaque cellule a un mur au sud : les 12 cellules du mur est de x=84
            // ont donc toutes recu la piece interieure, et leur couronnement a ete
            // remplace par une face verticale. Resultat : une bande sombre et uniforme
            // qui remonte a travers le camp, sans dessus — l'inverse de ce qu'on voulait.
            //
            // Le curseur `mur3d_int_*` et le script `fabriquer_mur_interieur.py` ont
            // ete supprimes. Pour un mur epais, il faudrait deux cellules D'EMPREINTE
            // (dilation de l'enceinte vers l'interieur, collision et props a refaire),
            // pas une tuile posee a cote.
            for (int i = 0; i < 3; i++) { if (InstallerUne(sb, "ombre3d_" + i, estUnMur: false)) ombres++; }

            sb.AppendLine();
            sb.AppendLine("  murs exposes : " + exposes + " / 4   (face visible)");
            sb.AppendLine("  murs couverts: " + couverts + " / 4   (face transparente)");
            sb.AppendLine("  ombres       : " + ombres + " / 3");
            sb.AppendLine();
            sb.AppendLine("  Le PIVOT du sprite est ce qui fait que le mur s'ELEVE au-dessus");
            sb.AppendLine("  de sa cellule de sol. Unity 6 n'expose plus `Tile.tileAnchor` :");
            sb.AppendLine("  le decalage passe par `TextureImporterSettings.spritePivot`, avec");
            sb.AppendLine("  un alignement libre — la voie du Sprite Editor, et la seule qui");
            sb.AppendLine("  soit persistante. Sans pivot bas, le mur serait centre sur sa");
            sb.AppendLine("  cellule, la moitie passerait sous le sol, et le joueur semblerait");
            sb.AppendLine("  marcher DANS le mur.");

            return sb.ToString();
        }

        static bool InstallerUne(StringBuilder sb, string nom, bool estUnMur)
        {
            // ON ENTOURE, ET ON DIT OU. Un `NullReferenceException` leve depuis un outil
            // d'editor remonte au CLI sous la forme « Object reference not set », sans
            // fichier ni ligne — et le rapport entier est perdu avec lui. On prefere un
            // message qui nomme l'etape : c'est la difference entre « ca plante » et
            // « ca plante au moment d'ecrire le sprite dans l'asset ».
            try
            {
                return InstallerUneEtape(sb, nom, estUnMur);
            }
            catch (System.Exception e)
            {
                sb.AppendLine("  " + nom + " : ECHEC — " + e.GetType().Name + " : " + e.Message);
                return false;
            }
        }

        static bool InstallerUneEtape(StringBuilder sb, string nom, bool estUnMur)
        {
            string cheminImage = $"{DOSSIER}/{nom}.png";
            string cheminTuile = $"{DOSSIER}/{nom}.asset";

            if (!File.Exists(cheminImage))
            {
                sb.AppendLine("  " + nom + " : IMAGE ABSENTE");
                return false;
            }

            var importeur = AssetImporter.GetAtPath(cheminImage) as TextureImporter;
            if (importeur == null) { sb.AppendLine("  " + nom + " : pas encore importe"); return false; }

            importeur.textureType = TextureImporterType.Sprite;
            importeur.spriteImportMode = SpriteImportMode.Single;
            importeur.spritePixelsPerUnit = PPU;
            importeur.filterMode = FilterMode.Point;         // un mur flou n'est pas un mur
            importeur.textureCompression = TextureImporterCompression.Uncompressed;
            importeur.mipmapEnabled = false;
            importeur.wrapMode = TextureWrapMode.Clamp;
            importeur.alphaIsTransparency = true;            // l'ombre est semi-transparente

            // LE PIVOT SE REGLE AVANT L'IMPORT, pas apres. `spritePivot` est un reglage
            // d'IMPORT : l'ecrire apres coup ne change rien au sprite deja charge, et il
            // faut un `SaveAndReimport` pour que le nouveau pivot soit reflechi. On passe
            // donc par `SetTextureSettings`, qui ecrit tous les reglages d'un coup, et on
            // relit le sprite APRES.
            importeur.SaveAndReimport();
            ReglerLePivot(cheminImage, estUnMur ? 0f : 0.5f);

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(cheminImage);
            if (sprite == null) { sb.AppendLine("  " + nom + " : pas de sprite"); return false; }

            // Un mur fait 3 cellules de haut ; l'ombre n'en fait qu'une, posee au sol.
            int hauteurAttendue = estUnMur ? HAUTEUR : LARGEUR;

            if (sprite.rect.width != LARGEUR || sprite.rect.height != hauteurAttendue)
            {
                sb.AppendLine($"  {nom} : ATTENTION — sprite {sprite.rect.width}x{sprite.rect.height}, "
                            + $"attendu {LARGEUR}x{hauteurAttendue}");
            }

            // LA TUILE DOIT ETRE UNE `TuileTrieeParY`, PAS UNE `Tile` ORDINAIRE.
            //
            // C'est elle, et elle seule, qui porte l'ordre de tri par position — le seul
            // mecanisme qui garantisse qu'un mur du sud passe devant un mur du nord quand
            // leurs sprites de 3 cellules se chevauchent. Une `Tile` ordinaire rendrait les
            // deux dans l'ordre du paquet, et le nord pourrait recouvrir le sud.
            //
            // Un asset cree avant ce changement est une `Tile` simple : il n'a AUCUN tri.
            // On le remplace donc, au lieu de le reutiliser — le garder produirait un mur
            // qui marche a moitie, et seulement sur les cellules ou le hazard du paquet
            // tombe bien.
            var tuile = AssetDatabase.LoadAssetAtPath<TileBase>(cheminTuile) as TuileTrieeParY;
            if (tuile == null)
            {
                if (AssetDatabase.LoadAssetAtPath<TileBase>(cheminTuile) != null)
                    AssetDatabase.DeleteAsset(cheminTuile);

                tuile = ScriptableObject.CreateInstance<TuileTrieeParY>();
                AssetDatabase.CreateAsset(tuile, cheminTuile);
            }
            tuile.sprite = sprite;
            tuile.colliderType = Tile.ColliderType.None;   // la collision vient de Foret_Collision
            EditorUtility.SetDirty(tuile);

            if (estUnMur) AncrerLeMur(tuile, sprite);
            else AncrerLOmbre(tuile, sprite);

            // On RELIT ce qui est reellement enregistre. Un sprite a pivot haut pose sans
            // erreur laisse un mur centre sur sa cellule, et rien ne le signale.
            Sprite reelle = tuile.sprite;

            // Le rapport doit supporter un sprite ABSENT : c'est exactement le cas qui a
            // produit un `NullReferenceException` ici meme. `tuile.sprite = sprite` avait
            // disparu lors d'une reecriture du bloc, et la ligne qui lit `reelle.rect` ne
            // testait que `ratio` — elle plantait donc la ou elle devait signaler.
            if (reelle == null)
            {
                sb.AppendLine("  " + nom + " : AUCUN SPRITE lie a la tuile.");
                return false;
            }

            float ratio = reelle.pivot.y / Mathf.Max(1f, reelle.rect.height);
            bool pivotOk = Mathf.Approximately(ratio, estUnMur ? 0f : 0.5f);

            sb.AppendLine("  " + nom + " : sprite " + reelle.rect.width + "x" + reelle.rect.height
                        + "  pivot " + ratio.ToString("0.00")
                        + (pivotOk ? "  OK" : "  !!! PIVOT ATTENDU "
                                    + (estUnMur ? "0.00" : "0.50")));
            return pivotOk;
        }

        /// <summary>
        /// Le mur occupe UNE cellule, mais son sprite en occupe trois.
        ///
        /// L'ANCRAGE N'EXISTE PLUS. C'est la decouverte qui a coute le plus cher, et elle
        /// est venue d'une liste de proprietes, pas d'une supposition. Unity 6 n'expose plus
        /// `Tile.tileAnchor` : la propriete a disparu du ScriptableObject, et l'asset ecrit
        /// ne contient ni `m_Size` ni `m_TileAnchor` — toutes les tuiles du projet, celles
        /// du pack comprises, n'ont que `m_Sprite` et `m_ColliderType`. Un `FindProperty` sur
        /// un nom disparu renvoie null sans lever d'exception : l'ancre etait donc un
        /// no-op silencieux, et l'asset restait vide.
        ///
        /// LA SOLUTION EST DANS LE PIVOT DU SPRITE, pas dans l'asset de la tuile.
        ///
        /// Unity dessine une tuile en plaçant le PIVOT de son sprite sur sa cellule. Le
        /// sprite du mur fait 3 cellules de haut et son pivot est au CENTRE, donc sa moitie
        /// deborderait vers le bas — sous le sol, et le joueur semblerait marcher dans le
        /// mur. Il suffit de mettre le pivot tout en BAS du sprite : la cellule porte alors
        /// le pied du mur, et les deux cellules au-dessus portent la face. C'est exactement
        /// ce que fait un jeu 2.5D, et c'est gratuit — aucun offset a tenir a jour.
        ///
        ///     pivot en bas    (0.5, 0)   ->  le mur s'eleve
        ///     pivot au centre (0.5, 0.5) ->  le mur est centre, il s'enfonce de 1,5 cellule
        /// </summary>
        static void AncrerLeMur(Tile tuile, Sprite sprite)
        {
            var so = new SerializedObject(tuile);
            var pCollider = so.FindProperty("m_ColliderType");
            if (pCollider != null) pCollider.enumValueIndex = 0;   // None
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Regle le PIVOT du sprite par l'importateur, et c'est la voie qui marche.
        ///
        /// POURQUOI PAS UN SOUS-ASSET. La premiere version creait un second sprite avec
        /// `Sprite.Create` et l'ajoutait a l'image par `AddObjectToAsset`. Cette voie ne leve
        /// aucune erreur et ne produit RIEN : le sous-asset n'apparait pas, le sprite relu
        /// est l'original, et l'installateur repartait en boucle en annoncant « pivot 0,50,
        /// attendu 0,00 » — c'est-a-dire en detectant correctement son propre echec sans
        /// pouvoir le corriger.
        ///
        /// La bonne voie est celle de l'EDITOR : `TextureImporterSettings.spritePivot`, avec
        /// un alignement libre. C'est ce que fait le Sprite Editor quand on deplace le pivot
        /// a la main, et contrairement a un sous-asset, c'est persistant, relu au prochain
        /// import, et ca survit a un redemarrage.
        ///
        ///     settings.spriteAlignment = Custom
        ///     settings.spritePivot     = (0.5, 0)     pour un mur : le pied en bas
        ///     settings.spritePivot     = (0.5, 0.5)   pour l'ombre : centre
        ///
        /// Le pivot se regle en FRACTION du rect, de 0 a 1 — et non en pixels. C'est
        /// l'inverse de `Sprite.pivot`, qui rend des pixels : confondre les deux fait ecrire
        /// un pivot de 48 sur une image de 32, que Unity borne silencieusement a 1.
        /// </summary>
        static bool ReglerLePivot(string cheminImage, float pivotY)
        {
            var importeur = AssetImporter.GetAtPath(cheminImage) as TextureImporter;
            if (importeur == null) return false;

            var reglages = new TextureImporterSettings();
            importeur.ReadTextureSettings(reglages);

            // Deja au bon pivot : ne pas reimporter pour rien. Un `SaveAndReimport` coute
            // plusieurs secondes sur une image, et l'installateur en fait sept.
            if (reglages.spriteAlignment == (int)SpriteAlignment.Custom
                && Mathf.Approximately(reglages.spritePivot.y, pivotY))
                return true;

            reglages.spriteAlignment = (int)SpriteAlignment.Custom;
            reglages.spritePivot = new Vector2(0.5f, pivotY);
            importeur.SetTextureSettings(reglages);
            importeur.SaveAndReimport();
            return true;
        }

        /// <summary>
        /// L'ombre est une cellule plate, posee au sol. Son pivot reste au centre : elle ne
        /// s'eleve pas, elle couvre exactement sa cellule.
        /// </summary>
        static void AncrerLOmbre(Tile tuile, Sprite sprite)
        {
            var so = new SerializedObject(tuile);
            var pCollider = so.FindProperty("m_ColliderType");
            if (pCollider != null) pCollider.enumValueIndex = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
