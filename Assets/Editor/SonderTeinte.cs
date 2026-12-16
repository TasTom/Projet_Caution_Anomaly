using System.Text;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde et reglage : LA TEINTE DU MONDE.
    ///
    /// Le decor du pack est jaune-vert ; l'interface, le lore et la source sont violets.
    /// Ces deux palettes sont opposees. Le shader `PostFX` peut tourner la teinte du monde
    /// entier par une simple addition d'angle en HSV — ce qu'aucune teinte par objet ne peut
    /// faire.
    ///
    /// L'ECHELLE : la teinte de depart est MESUREE (~60 deg), et non supposee. Comme le
    /// decor est case, on a `depart -> depart + rotation`, et donc
    /// `rotation = arrivee - depart`. Avec une arrivee a 270, la rotation vaut 210 — et comme
    /// le shader travaille sur -180..+180, on prend 210 - 360 = **-150 deg**, qui donne le
    /// meme resultat.
    ///
    /// LA FORCE EST A 0.85 ET NON 1.0, et c'est une question de lisibilite, pas de gout.
    /// A 1.0 la rotation est totale et le monde devient monochrome violet : plus aucune
    /// hierarchie de lecture entre l'herbe, le bois et la pierre, puisque tout porte la meme
    /// teinte. A 0.85 il subsiste une part de la teinte d'origine, donc le vert des feuilles
    /// se distingue encore du violet du sol. Un monde d'une seule couleur ne se lit plus en
    /// profondeur.
    /// </summary>
    public static class SonderTeinte
    {
        /// <summary>Teinte mesuree du decor du pack, en degres. Mesure, pas supposee.</summary>
        const float TEINTE_DECOR = 60f;

        /// <summary>Teinte visee, choisie sur l'interface du projet (mesuree a 245-293 deg).</summary>
        const float TEINTE_CIBLE = 270f;

        const float FORCE = 0.85f;

        public static string Appliquer(float degre, float force, float saturationCible)
        {
            var sb = new StringBuilder();

            Camera cam = Camera.main;
            if (cam == null) { sb.AppendLine("ECHEC : aucune MainCamera."); return sb.ToString(); }

            var postfx = cam.GetComponent<PostFX>();
            if (postfx == null) { sb.AppendLine("ECHEC : pas de PostFX sur la camera."); return sb.ToString(); }

            // `SetDirty` NE SUFFIT PAS, et c'est mesure : apres avoir utilise
            // `Undo.RecordObject` + `EditorUtility.SetDirty`, les trois champs restaient
            // absents du fichier de scene — aucune ligne `hueShift` dans le YAML. La
            // modification n'a existé que en memoire, et elle a disparu au chargement
            // suivant.
            //
            // La methode qui marche est `SerializedObject` : elle passe par la couche de
            // serialisation d'Unity, qui est exactement celle qui ecrit le YAML. C'est la
            // meme lecon que le `Canvas.sortingLayerID` (CLAUDE.md §4) — une propriete
            // modifiee puis sauvegardee ne l'est pas forcement.
            var so = new SerializedObject(postfx);
            so.FindProperty("hueShift").floatValue = degre;
            so.FindProperty("hueShiftStrength").floatValue = force;
            so.FindProperty("hueTargetSaturation").floatValue = saturationCible;
            so.ApplyModifiedProperties();

            EditorUtility.SetDirty(postfx);

            // On RELIT ce qu'on a ecrit, parce que « applique » n'est pas « ecrit ».
            var relu = new SerializedObject(postfx);
            float luDegre = relu.FindProperty("hueShift").floatValue;
            float luForce = relu.FindProperty("hueShiftStrength").floatValue;
            float luSat = relu.FindProperty("hueTargetSaturation").floatValue;

            sb.AppendLine("=== TEINTE DU MONDE ===");
            sb.AppendLine("  relu apres ecriture : rotation " + N(luDegre)
                        + "   force " + N(luForce) + "   saturation " + N(luSat));
            if (Mathf.Abs(luDegre - degre) > 0.01f
                || Mathf.Abs(luForce - force) > 0.01f
                || Mathf.Abs(luSat - saturationCible) > 0.01f)
            {
                sb.AppendLine("  ATTENTION : la valeur relue ne correspond pas a celle demandee.");
                sb.AppendLine("              Le composant n'est probablement pas celui de la camera.");
            }
            sb.AppendLine();
            sb.AppendLine("  depart mesure : " + N(TEINTE_DECOR) + " deg   (decor du pack)");
            sb.AppendLine("  arrivee visee : " + N(Normaliser(TEINTE_DECOR + degre * force)) + " deg");
            sb.AppendLine();
            sb.AppendLine("  inverse : rotation a 0 pour revenir a l'original.");
            return sb.ToString();
        }

        /// <summary>La rotation qui mene de la teinte de depart a la teinte visee.</summary>
        public static string RotationVersLeViolet()
        {
            float rotation = Normaliser(TEINTE_CIBLE - TEINTE_DECOR);
            if (rotation > 180f) rotation -= 360f;

            return Appliquer(rotation, FORCE, 0f);
        }

        /// <summary>Ramene un angle dans 0..360.</summary>
        static float Normaliser(float d)
        {
            while (d < 0f) d += 360f;
            while (d >= 360f) d -= 360f;
            return d;
        }

        static string N(float f)
        {
            return f.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        }

        [MenuItem("Caution Anomaly/12. Teinte du monde : vers le violet")]
        public static void MenuViolet() { Debug.Log(RotationVersLeViolet()); }

        [MenuItem("Caution Anomaly/13. Teinte du monde : annuler")]
        public static void MenuNeutre() { Debug.Log(Appliquer(0f, 0f, 0f)); }
    }
}
