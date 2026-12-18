using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Habille le HUD du Tuto dans la meme palette bois/or que le HUD du Village (HUD_Jeu), SANS rien
    /// reconstruire : seuls changent les sprites, les couleurs et la police des composants existants.
    ///
    /// Pourquoi un habillage et pas un remplacement : le HUD du Tuto est en UI « legacy » (Text) et ses
    /// quatre blocs — PlayerBar, DialogueBox, GameOverMenu, PauseMenu — sont cables par reference a
    /// DialogueUI, PlayerBar, GameOverManager et PauseMenu. Les remplacer par HUD_Jeu (TextMeshPro)
    /// aurait demande de recabler tout cela, dans une scene qui porte le lore canon. Ici aucune
    /// reference, aucun texte, aucune hierarchie ne bouge : c'est reversible d'un `git checkout`.
    ///
    /// Idempotent : on peut le relancer sans effet cumule.
    /// </summary>
    public static class HarmoniserLeHudDuTuto
    {
        const string SCENE = "Assets/Scenes/Tuto.unity";
        const string POLICE = "Assets/Assets Market/TextMesh Pro/Examples & Extras/Fonts/Oswald-Bold.ttf";

        static readonly Color BOIS_FOND = new Color(0.11f, 0.08f, 0.07f, 0.94f);
        static readonly Color IVOIRE = new Color(0.98f, 0.94f, 0.85f, 1f);
        static readonly Color VIE_FOND = new Color(0.24f, 0.08f, 0.10f, 1f);
        static readonly Color VIE_REMPLISSAGE = new Color(0.86f, 0.22f, 0.26f, 1f);
        static readonly Color XP_FOND = new Color(0.16f, 0.12f, 0.08f, 1f);
        static readonly Color XP_REMPLISSAGE = new Color(0.90f, 0.70f, 0.24f, 1f);
        static readonly Color BOUTON_NORMAL = new Color(0.22f, 0.16f, 0.12f, 1f);
        static readonly Color BOUTON_SURVOL = new Color(0.34f, 0.24f, 0.16f, 1f);
        static readonly Color BOUTON_PRESSE = new Color(0.15f, 0.10f, 0.08f, 1f);

        [MenuItem("Caution Anomaly/77. Habiller le HUD du Tuto (bois/or)")]
        public static void Menu() { Debug.Log("[HudTuto] " + Appliquer()); }

        public static string Appliquer()
        {
            EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);
            var canvas = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()
                .FirstOrDefault(g => g.name == "Canvas" && g.GetComponent<Canvas>() != null);
            if (canvas == null) return "ECHEC : Canvas HUD introuvable";

            var panneau = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_UI + "/ui_panneau_bois.png");
            var bouton = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_UI + "/ui_bouton_or.png");
            var cadre = AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_UI + "/ui_barre_cadre.png");
            var police = AssetDatabase.LoadAssetAtPath<Font>(POLICE);
            if (panneau == null || bouton == null || cadre == null) return "ECHEC : sprites UI introuvables (lancer l'installation du HUD)";

            int n = 0;
            var t = canvas.transform;

            // Jauges : cadre + fonds sombres, remplissage rubis (vie) et miel (xp).
            n += Habiller(t, "PlayerBar/Background", cadre, VIE_FOND);
            n += Colorer(t, "PlayerBar/Fill Area/Fill", VIE_REMPLISSAGE);
            n += Habiller(t, "PlayerBar/XpBar/Background_xp", cadre, XP_FOND);
            n += Colorer(t, "PlayerBar/XpBar/Fill Area/Fill", XP_REMPLISSAGE);

            // Le PlayerBar recolore Fill au runtime avec son degrade : on lui donne celui du Village.
            var barre = canvas.GetComponentInChildren<PlayerBar>(true);
            if (barre != null)
            {
                var g = new Gradient();
                g.SetKeys(
                    new[] {
                        new GradientColorKey(new Color(0.88f, 0.16f, 0.18f), 0f),
                        new GradientColorKey(new Color(0.92f, 0.54f, 0.18f), 0.45f),
                        new GradientColorKey(new Color(0.84f, 0.22f, 0.28f), 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
                barre.gradient = g;
                EditorUtility.SetDirty(barre);
                n++;
            }

            // Panneaux : bois sombre.
            n += Habiller(t, "DialogueBox", panneau, BOIS_FOND);
            // Cadre du portrait : l'ancien sprite (icon_frame) est magenta ; le Village utilise le meme panneau bois.
            n += Habiller(t, "DialogueBox/PortraitCadre", panneau, Color.white);
            n += Habiller(t, "GameOverMenu/Panel", panneau, BOIS_FOND);
            n += Habiller(t, "PauseMenu/Panel", panneau, BOIS_FOND);

            // Boutons : sprite or, teintes par ColorBlock comme CreerBoutonMoonlighter.
            foreach (var b in canvas.GetComponentsInChildren<Button>(true))
            {
                var img = b.GetComponent<Image>();
                if (img == null) continue;
                img.sprite = bouton; img.type = Image.Type.Sliced; img.color = Color.white;
                var cb = b.colors;
                cb.normalColor = BOUTON_NORMAL; cb.highlightedColor = BOUTON_SURVOL;
                cb.pressedColor = BOUTON_PRESSE; cb.selectedColor = BOUTON_SURVOL;
                cb.colorMultiplier = 1f;
                b.colors = cb;
                EditorUtility.SetDirty(b); EditorUtility.SetDirty(img);
                n++;
            }

            // Textes : meme police que le reste (Oswald), meme ivoire ; le texte lui-meme n'est jamais touche.
            if (police != null)
            {
                foreach (var tx in canvas.GetComponentsInChildren<Text>(true))
                {
                    tx.font = police;
                    // Oswald est plus haute que la police d'origine : avec « Truncate » les petits textes
                    // (compteur de vie, niveau) disparaissaient entierement, leur rectangle etant trop bas.
                    tx.verticalOverflow = VerticalWrapMode.Overflow;
                    if (tx.name != "Title") tx.color = IVOIRE;
                    EditorUtility.SetDirty(tx);
                    n++;
                }
            }

            // Langue : tout le jeu est en francais (CLAUDE.md §1), or ces menus etaient restes en anglais alors
            // que ceux du Village et de la Foret sont en francais. On ne traduit que des libelles d'interface
            // exacts, connus d'avance — jamais un texte de dialogue ni de lore.
            var libelles = new System.Collections.Generic.Dictionary<string, string>
            {
                { "GAME OVER", "VOUS ETES TOMBE" }, { "GAME PAUSED", "PAUSE" }, { "RESUME", "REPRENDRE" },
                { "Retry", "RECOMMENCER" }, { "MAIN MENU", "MENU PRINCIPAL" }, { "QUIT", "QUITTER" },
            };
            foreach (var racineMenu in new[] { "GameOverMenu", "PauseMenu" })
            {
                var menu = t.Find(racineMenu);
                if (menu == null) continue;
                foreach (var tx in menu.GetComponentsInChildren<Text>(true))
                {
                    string neuf;
                    if (libelles.TryGetValue(tx.text, out neuf))
                    {
                        tx.text = neuf;
                        if (neuf == "VOUS ETES TOMBE") tx.color = new Color(0.95f, 0.36f, 0.36f, 1f);
                        EditorUtility.SetDirty(tx);
                        n++;
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(canvas.scene);
            EditorSceneManager.SaveScene(canvas.scene);
            return "OK : " + n + " elements habilles";
        }

        static int Habiller(Transform racine, string chemin, Sprite sprite, Color couleur)
        {
            var c = racine.Find(chemin);
            var img = c != null ? c.GetComponent<Image>() : null;
            if (img == null) { Debug.LogWarning("[HudTuto] image absente : " + chemin); return 0; }
            img.sprite = sprite; img.type = Image.Type.Sliced; img.color = couleur;
            EditorUtility.SetDirty(img);
            return 1;
        }

        static int Colorer(Transform racine, string chemin, Color couleur)
        {
            var c = racine.Find(chemin);
            var img = c != null ? c.GetComponent<Image>() : null;
            if (img == null) { Debug.LogWarning("[HudTuto] image absente : " + chemin); return 0; }
            img.color = couleur;
            EditorUtility.SetDirty(img);
            return 1;
        }
    }
}
