using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Configure proprement les parametres projet (Build Settings, PlayerSettings, AlwaysIncludedShaders)
    /// via les API officielles Unity sans jamais editer les fichiers YAML ProjectSettings a la main.
    /// </summary>
    public static class ConfigurerProjetGlobal
    {
        [MenuItem("Caution Anomaly/70. Configurer Build Settings & Shaders WebGL")]
        public static void MenuConfigurer()
        {
            Debug.Log(Appliquer());
        }

        public static string Appliquer()
        {
            // 1. Identite produit propre (etait "My project (1)")
            PlayerSettings.productName = "Caution Anomaly";
            PlayerSettings.companyName = "CautionAnomaly";

            // 2. Scenes actives dans l'ordre du flux joueur : Menu -> Tuto -> Village -> ForetPourpre (si presente)
            string[] scenesOrdre =
            {
                "Assets/Scenes/Menu.unity",
                "Assets/Scenes/Tuto.unity",
                "Assets/Scenes/Village.unity",
                "Assets/Scenes/ForetPourpre.unity",
            };
            var liste = new List<EditorBuildSettingsScene>();
            foreach (string path in scenesOrdre)
            {
                if (File.Exists(path))
                {
                    liste.Add(new EditorBuildSettingsScene(path, true));
                }
            }
            EditorBuildSettings.scenes = liste.ToArray();

            // 3. AlwaysIncludedShaders pour eviter tout stripping silencieux en build WebGL
            string[] shadersRequis =
            {
                "CautionAnomaly/PostFX",
                "CautionAnomaly/VillageTerrain25D",
                "CautionAnomaly/HaloAdditifVillage",
            };
            var gfx = AssetDatabase.LoadAssetAtPath<GraphicsSettings>("ProjectSettings/GraphicsSettings.asset");
            int ajoutes = 0;
            if (gfx != null)
            {
                var so = new SerializedObject(gfx);
                var prop = so.FindProperty("m_AlwaysIncludedShaders");
                var deja = new HashSet<Object>();
                for (int i = 0; i < prop.arraySize; i++)
                {
                    var obj = prop.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (obj != null) deja.Add(obj);
                }

                foreach (string nom in shadersRequis)
                {
                    var sh = Shader.Find(nom);
                    if (sh != null && !deja.Contains(sh))
                    {
                        int idx = prop.arraySize;
                        prop.InsertArrayElementAtIndex(idx);
                        prop.GetArrayElementAtIndex(idx).objectReferenceValue = sh;
                        deja.Add(sh);
                        ajoutes++;
                    }
                }
                so.ApplyModifiedProperties();
            }

            AssetDatabase.SaveAssets();
            return $"Configuration projet OK : {liste.Count} scenes dans Build Settings ({string.Join(", ", liste.Select(s => Path.GetFileNameWithoutExtension(s.path)))}), {ajoutes} shader(s) ajoutes a AlwaysIncludedShaders.";
        }

        public static void BatchConfigurer()
        {
            Debug.Log("[Projet] " + Appliquer());
        }
    }
}

