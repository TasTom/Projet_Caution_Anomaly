using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.U2D;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Pose sur le Village, le Tuto et la Foret Pourpre les gros pixels (sans palette reduite),
    /// l'etalonnage, les ombres nettes, le vent et les feuilles, avec une ambiance propre a chaque
    /// lieu. A relancer si un generateur a refait une camera. Le menu est deja en pixel art.
    /// </summary>
    public static class InstallerLAmbianceMoonlighter
    {
        private struct Lieu
        {
            public string scene, sol;
            public float herbeDoree, vignette, feuillesParSeconde, teintePostFX, fleurs;
            public Color32 fleurA, fleurB, fleurC;
            public Color teinteHerbe, teinteTerre, teinteDalles;
            public Vector3 clairs, ombres;
            public Color32 feuilleSombre, feuilleClaire;
            public int papillons, lucioles;
        }

        private static readonly Vector3 ClairsDores = new Vector3(1.07f, 1.01f, 0.90f);
        private static readonly Vector3 OmbresPrune = new Vector3(0.95f, 0.91f, 1.05f);

        private static readonly Lieu[] Lieux =
        {
            new Lieu
            {
                scene = "Assets/Scenes/Village.unity", sol = "Assets/Art/Village60/Mat_VillageTerrain25D.mat",
                herbeDoree = 1f, vignette = 0.55f, feuillesParSeconde = 2.5f, papillons = 7,
                fleurs = 0.55f, fleurA = new Color32(250, 244, 224, 255), fleurB = new Color32(250, 198, 62, 255),
                fleurC = new Color32(232, 112, 130, 255),
                teinteHerbe = Color.white, teinteTerre = Color.white, teinteDalles = Color.white,
                clairs = ClairsDores, ombres = OmbresPrune,
                feuilleSombre = new Color32(232, 128, 44, 255), feuilleClaire = new Color32(240, 190, 62, 255)
            },
            // Le Tuto et la foret ont deja une vignette dans PostFX : une seconde les noircirait.
            new Lieu
            {
                scene = "Assets/Scenes/Tuto.unity", sol = "Assets/Art/Village60/Mat_TutoTerrain.mat",
                herbeDoree = 1f, vignette = 0f, feuillesParSeconde = 2.5f, teintePostFX = 0f, papillons = 7,
                fleurs = 0.5f, fleurA = new Color32(250, 244, 224, 255), fleurB = new Color32(250, 198, 62, 255),
                fleurC = new Color32(232, 112, 130, 255),
                teinteHerbe = Color.white, teinteTerre = Color.white, teinteDalles = Color.white,
                clairs = ClairsDores, ombres = OmbresPrune,
                feuilleSombre = new Color32(232, 128, 44, 255), feuilleClaire = new Color32(240, 190, 62, 255)
            },
            new Lieu
            {
                scene = "Assets/Scenes/ForetPourpre.unity", sol = "Assets/Art/Personnages52/ForetPourpre/Mat_ForetPourpreTerrain.mat",
                herbeDoree = 0f, vignette = 0f, feuillesParSeconde = 2f, teintePostFX = 0.16f, lucioles = 30,
                fleurs = 0.35f, fleurA = new Color32(196, 150, 240, 255), fleurB = new Color32(236, 232, 250, 255),
                fleurC = new Color32(230, 130, 196, 255),
                // Bois corrompu au crepuscule : mousse emeraude-prune sombre, terre froide, dalles lavande.
                teinteHerbe = new Color(0.58f, 0.66f, 0.78f, 1f),
                teinteTerre = new Color(0.72f, 0.65f, 0.80f, 1f),
                teinteDalles = new Color(0.84f, 0.78f, 0.95f, 1f),
                // Crepuscule violet : une lumiere doree se battrait avec la teinte de la foret.
                clairs = new Vector3(1.03f, 0.97f, 1.07f), ombres = new Vector3(0.91f, 0.87f, 1.12f),
                feuilleSombre = new Color32(146, 84, 196, 255), feuilleClaire = new Color32(214, 124, 200, 255)
            },
            new Lieu
            {
                scene = "Assets/Scenes/LeBornage.unity", sol = "Assets/Art/Personnages52/LeBornage/Mat_LeBornageTerrain.mat",
                herbeDoree = 0f, vignette = 0f, feuillesParSeconde = 1.6f, teintePostFX = 0.14f, lucioles = 36,
                fleurs = 0.22f, fleurA = new Color32(210, 204, 244, 255), fleurB = new Color32(166, 150, 224, 255),
                fleurC = new Color32(236, 236, 252, 255),
                // Veilee morte (LORE.md §12D) : herbe cendree froide, terre ardoise, dalles amethyste-pierre.
                teinteHerbe = new Color(0.50f, 0.57f, 0.68f, 1f),
                teinteTerre = new Color(0.70f, 0.73f, 0.84f, 1f),
                teinteDalles = new Color(0.75f, 0.73f, 0.94f, 1f),
                // Veilee morte : crepuscule argent-lilas, deux plans superposes.
                clairs = new Vector3(0.98f, 0.97f, 1.09f), ombres = new Vector3(0.86f, 0.86f, 1.14f),
                feuilleSombre = new Color32(136, 120, 188, 255), feuilleClaire = new Color32(216, 206, 242, 255)
            },
            new Lieu
            {
                scene = "Assets/Scenes/Mirevaux.unity", sol = "Assets/Art/Personnages52/Mirevaux/Mat_MirevauxTerrain.mat",
                herbeDoree = 0f, vignette = 0f, feuillesParSeconde = 1.4f, teintePostFX = 0.14f, lucioles = 40,
                fleurs = 0.08f, fleurA = new Color32(224, 214, 234, 255), fleurB = new Color32(158, 114, 214, 255),
                fleurC = new Color32(240, 234, 244, 255),
                // Hameau recense et efface (LORE.md §8, §12D) : herbe cendree-parchemin, rue craie, dalles violettes.
                teinteHerbe = new Color(0.48f, 0.46f, 0.54f, 1f),
                teinteTerre = new Color(0.76f, 0.72f, 0.68f, 1f),
                teinteDalles = new Color(0.64f, 0.52f, 0.82f, 1f),
                clairs = new Vector3(0.98f, 0.94f, 1.04f), ombres = new Vector3(0.80f, 0.76f, 1.06f),
                feuilleSombre = new Color32(132, 108, 168, 255), feuilleClaire = new Color32(224, 214, 232, 255)
            }
        };

        [MenuItem("Caution Anomaly/81. Installer l'ambiance Moonlighter (Village, Tuto, Foret)")]
        public static void Installer()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("Quitter le mode Play d'abord."); return; }
            ReglerLesTextures();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            string depart = EditorSceneManager.GetActiveScene().path;
            foreach (var lieu in Lieux) Poser(lieu);
            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(depart)) EditorSceneManager.OpenScene(depart);
            Debug.Log("Ambiance Moonlighter installee sur le Village, le Tuto et la Foret Pourpre.");
        }

        private const string Sols = "Assets/Art/Village60/Sol/";

        private static Texture2D Texture(string nom)
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>(Sols + nom);
        }

        /// <summary>Les textures neuves (Tools/textures_sol.py) prennent les reglages d'import des anciennes.</summary>
        private static void ReglerLesTextures()
        {
            AssetDatabase.Refresh();
            Copier("sol_herbe_512.png", "sol_herbe_lisse_512.png");
            Copier("sol_terre_512.png", "sol_terre_lisse_512.png");
            Copier("sol_dalles_512.png", "sol_dalles_irregulieres_512.png");
        }

        private static void Copier(string modele, string cible)
        {
            var source = AssetImporter.GetAtPath(Sols + modele) as TextureImporter;
            var neuf = AssetImporter.GetAtPath(Sols + cible) as TextureImporter;
            if (source == null || neuf == null) { Debug.LogError("Ambiance : texture de sol absente, " + cible); return; }
            var reglages = new TextureImporterSettings();
            source.ReadTextureSettings(reglages);
            neuf.SetTextureSettings(reglages);
            neuf.SetPlatformTextureSettings(source.GetDefaultPlatformTextureSettings());
            neuf.SaveAndReimport();
        }

        private static void Poser(Lieu lieu)
        {
            var scene = EditorSceneManager.OpenScene(lieu.scene);
            var camera = Camera.main;
            if (camera == null) { Debug.LogError("Ambiance : pas de camera principale dans " + lieu.scene); return; }

            var rendu = camera.GetComponent<RenduPixelArt>();
            if (rendu == null) rendu = camera.gameObject.AddComponent<RenduPixelArt>();
            rendu.shaderCompose = Shader.Find("CautionAnomaly/RenduPixelArt");
            rendu.shaderMasque = Shader.Find("CautionAnomaly/MasquePersonnage");
            rendu.palette = null;
            rendu.chaleur = 0.8f;
            rendu.teinteClairs = lieu.clairs;
            rendu.teinteOmbres = lieu.ombres;
            rendu.vignette = lieu.vignette;
            rendu.enabled = true;
            PlacerAvantPostFX(camera, rendu);
            ReglerPostFX(camera, lieu);

            // 270 pixels de haut a 16 par case : un multiple entier de 540, 1080 et 2160. La
            // PixelPerfectCamera du Tuto faisait varier le champ avec la taille de la fenetre (12
            // cases de demi-hauteur en 1024 x 768, 8,4 ailleurs) : desactivee, les trois lieux se
            // cadrent pareil. RenduPixelArt tient deja la grille de pixels.
            var parfaite = camera.GetComponent<PixelPerfectCamera>();
            if (parfaite != null) { parfaite.enabled = false; EditorUtility.SetDirty(parfaite); }
            camera.orthographicSize = 270f / (2f * rendu.pixelsParCase);
            EditorUtility.SetDirty(camera);

            var vie = camera.GetComponent<PetiteVie>();
            if (vie == null) vie = camera.gameObject.AddComponent<PetiteVie>();
            vie.papillons = lieu.papillons;
            vie.lucioles = lieu.lucioles;
            EditorUtility.SetDirty(vie);
            if (camera.GetComponent<BarresEnnemis>() == null) camera.gameObject.AddComponent<BarresEnnemis>();
            if (camera.GetComponent<VoirDerriere>() == null) camera.gameObject.AddComponent<VoirDerriere>();
            foreach (var jus in Object.FindObjectsByType<JuiceCombat>(FindObjectsInactive.Include))
            {
                jus.shaderEclat = Shader.Find("CautionAnomaly/SpriteEclat");
                EditorUtility.SetDirty(jus);
            }
            FaireRespirer();

            var ambiance = camera.GetComponent<AmbianceMoonlighter>();
            if (ambiance == null) ambiance = camera.gameObject.AddComponent<AmbianceMoonlighter>();
            ambiance.shaderOmbre = Shader.Find("CautionAnomaly/OmbreNette");
            ambiance.shaderVent = Shader.Find("CautionAnomaly/Vent");
            ambiance.feuillesParSeconde = lieu.feuillesParSeconde;
            ambiance.feuilleSombre = lieu.feuilleSombre;
            ambiance.feuilleClaire = lieu.feuilleClaire;

            if (lieu.sol != null)
            {
                var sol = AssetDatabase.LoadAssetAtPath<Material>(lieu.sol);
                if (sol == null) Debug.LogError("Ambiance : sol introuvable, " + lieu.sol);
                else
                {
                    sol.SetFloat("_Automne", lieu.herbeDoree);
                    sol.SetTexture("_HerbeTex", Texture("sol_herbe_lisse_512.png"));
                    sol.SetTexture("_TerreTex", Texture("sol_terre_lisse_512.png"));
                    sol.SetTexture("_PaveTex", Texture("sol_dalles_irregulieres_512.png"));
                    sol.SetFloat("_Deforme", 1f);
                    sol.SetFloat("_Fleurs", lieu.fleurs);
                    sol.SetColor("_FleurA", lieu.fleurA);
                    sol.SetColor("_FleurB", lieu.fleurB);
                    sol.SetColor("_FleurC", lieu.fleurC);
                    sol.SetColor("_TeinteHerbe", lieu.teinteHerbe);
                    sol.SetColor("_TeinteTerre", lieu.teinteTerre);
                    sol.SetColor("_TeinteDalles", lieu.teinteDalles);
                    EditorUtility.SetDirty(sol);
                    // Tout de suite : ouvrir la scene suivante decharge le materiau, et la
                    // modification non ecrite serait perdue sans un mot.
                    AssetDatabase.SaveAssetIfDirty(sol);
                }
            }

            Debug.Log("[Vegetation] " + scene.name + " : " + RafraichirLaVegetation.Appliquer());

            EditorUtility.SetDirty(rendu);
            EditorUtility.SetDirty(ambiance);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Les habitants du Village respirent deja ; ceux du Tuto restaient figes.</summary>
        private static void FaireRespirer()
        {
            int n = 0;
            foreach (var pnj in Object.FindObjectsByType<NpcDialogue>(FindObjectsInactive.Exclude))
            {
                if (pnj.GetComponent<SpriteRenderer>() == null || pnj.GetComponent<AmbianceVillage>() != null) continue;
                var souffle = pnj.gameObject.AddComponent<AmbianceVillage>();
                souffle.mode = AmbianceVillage.Mode.RespirationPnj;
                souffle.amplitude = 0.025f;
                souffle.frequence = 2.1f + 0.22f * (n++ % 6);
                EditorUtility.SetDirty(souffle);
            }
        }

        /// <summary>
        /// PostFX etalonnait deja l'image : par-dessus le notre, l'herbe du Tuto devenait fluo. On lui
        /// laisse la vignette, les degats, la teinte violette de la foret et la montee pres de
        /// l'anomalie ; saturation, contraste et lignes de balayage reviennent au neutre.
        /// L'aberration chromatique de base est a zero : appliquee apres la reduction, elle decalait
        /// les couleurs d'une fraction de pixel et cassait la grille (2026-12-20).
        /// </summary>
        private static void ReglerPostFX(Camera camera, Lieu lieu)
        {
            var fx = camera.GetComponent<PostFX>();
            if (fx == null) return;
            fx.saturation = 1f;
            fx.contrast = 1f;
            fx.scanlineIntensity = 0f;
            fx.aberration = 0f;
            fx.tintAmount = lieu.teintePostFX;
            EditorUtility.SetDirty(fx);
        }

        /// <summary>
        /// Les effets d'image s'appliquent dans l'ordre des composants : la vignette et le flash de
        /// degats doivent venir APRES la reduction en gros pixels.
        /// </summary>
        private static void PlacerAvantPostFX(Camera camera, RenduPixelArt rendu)
        {
            var fx = camera.GetComponent<PostFX>();
            if (fx == null) return;
            var composants = camera.GetComponents<Component>();
            int ecart = System.Array.IndexOf(composants, rendu) - System.Array.IndexOf(composants, fx);
            for (int i = 0; i < ecart; i++) ComponentUtility.MoveComponentUp(rendu);
        }
    }
}
