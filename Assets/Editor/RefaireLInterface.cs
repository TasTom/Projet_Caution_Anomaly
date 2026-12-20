using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Finit l'interface (2026-12-20, « peaufiner au max ») :
    ///  - Tuto : la barre de vie quitte le bas du centre, ou « LV: » etait coupe, pour le coin haut
    ///    gauche avec le portrait, comme au Village ; les consignes et « [E] PARLER » prennent un fond ;
    ///  - les trois lieux : le rappel des touches, une longue ligne qui faisait debogage, devient
    ///    une rangee de touches dessinees.
    ///
    /// Aucun composant du HUD du Tuto n'est remplace : on deplace et on ajoute du decor, les
    /// references de PlayerBar, DialogueUI et MessageDisplay restent les memes. Idempotent.
    /// </summary>
    public static class RefaireLInterface
    {
        private static readonly Color Ivoire = new Color(0.98f, 0.94f, 0.85f, 1f);
        private static readonly Color Or = new Color(0.96f, 0.80f, 0.36f, 1f);
        private static readonly Color Encre = new Color(0.16f, 0.10f, 0.08f, 1f);

        [MenuItem("Caution Anomaly/83. Refaire l'interface (HUD du Tuto, rappel des touches)")]
        public static void Menu()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("Quitter le mode Play d'abord."); return; }
            RefaireLePrefab();
            RefaireLeTuto();
            Debug.Log("[Interface] HUD du Tuto et rappel des touches refaits.");
        }

        private static void RefaireLePrefab()
        {
            string chemin = ConstruirePrefabsEtUi.DOSSIER_PREFAB + "/HUD_Jeu.prefab";
            var racine = PrefabUtility.LoadPrefabContents(chemin);
            var rappel = racine.transform.Find("Rappel_Touches");
            if (rappel != null) DessinerLesTouches((RectTransform)rappel);
            PrefabUtility.SaveAsPrefabAsset(racine, chemin);
            PrefabUtility.UnloadPrefabContents(racine);
        }

        /// <summary>Remplace la ligne de texte du rappel par des touches et leur role.</summary>
        public static void DessinerLesTouches(RectTransform rappel)
        {
            for (int i = rappel.childCount - 1; i >= 0; i--) Object.DestroyImmediate(rappel.GetChild(i).gameObject);
            var police = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/Assets Market/TextMesh Pro/Examples & Extras/Resources/Fonts & Materials/Oswald Bold SDF.asset")
                ?? TMP_Settings.defaultFontAsset;
            var capuchon = Sprite("ui_barre_cadre");

            float x = 12f;
            var touches = new[] { "ZQSD", "CLIC", "ESPACE", "E", "J", "ECHAP" };
            var roles = new[] { "Bouger", "Epee", "Esquive", "Interagir", "Carnet", "Pause" };
            for (int i = 0; i < touches.Length; i++)
            {
                var touche = Image("Touche_" + touches[i], rappel, capuchon, new Color(1f, 0.93f, 0.74f, 1f));
                var lettre = Ecrire("Lettre", touche.rectTransform, touches[i], police, 17f, Encre, TextAlignmentOptions.Center);
                float large = Mathf.Max(30f, lettre.GetPreferredValues(touches[i]).x + 16f);
                Placer(touche.rectTransform, x, large, 28f);
                Etirer(lettre.rectTransform);
                x += large + 7f;

                var role = Ecrire("Role_" + roles[i], rappel, roles[i], police, 18f, Ivoire, TextAlignmentOptions.Left);
                float largeur = role.GetPreferredValues(roles[i]).x + 2f;
                Placer(role.rectTransform, x, largeur, 28f);
                x += largeur + 22f;
            }
            rappel.sizeDelta = new Vector2(x - 8f, 44f);
            EditorUtility.SetDirty(rappel);
        }

        private static void RefaireLeTuto()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Tuto.unity");
            var barre = Object.FindAnyObjectByType<PlayerBar>(FindObjectsInactive.Include);
            if (barre == null) { Debug.LogError("[Interface] PlayerBar introuvable dans le Tuto."); return; }
            var canvas = (RectTransform)barre.GetComponentInParent<Canvas>(true).transform;

            // Cadre du statut : memes mesures que Bloc_Statut_Joueur du HUD du Village.
            var cadre = Panneau(canvas, "Cadre_Statut", new Vector2(0f, 1f), new Vector2(52f, -44f), new Vector2(456f, 118f));
            cadre.SetAsFirstSibling();
            var medaillon = Panneau(cadre, "Medaillon_Hero", new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(92f, 92f));
            var portrait = Image("Portrait_Hero", medaillon,
                AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_UI + "/Portraits/portrait_hero.png"), Color.white);
            portrait.type = UnityEngine.UI.Image.Type.Simple;
            portrait.preserveAspect = true;
            Etirer(portrait.rectTransform, 6f);

            var vie = (RectTransform)barre.transform;
            Ancrer(vie, new Vector2(0f, 1f), new Vector2(170f, -96f), new Vector2(320f, 26f));
            Remplir(vie, "Background", "Fill Area", 3f);

            var niveau = vie.Find("text_level");
            var nombre = vie.Find("level_player");
            if (niveau != null)
            {
                Ancrer((RectTransform)niveau, new Vector2(0f, 1f), new Vector2(0f, 40f), new Vector2(40f, 34f));
                Legende(niveau.GetComponent<Text>(), "NV.", TextAnchor.MiddleLeft, 24, Or);
            }
            if (nombre != null)
            {
                Ancrer((RectTransform)nombre, new Vector2(0f, 1f), new Vector2(42f, 40f), new Vector2(60f, 34f));
                Legende(nombre.GetComponent<Text>(), null, TextAnchor.MiddleLeft, 24, Or);
            }

            var xp = vie.Find("XpBar") as RectTransform;
            if (xp != null)
            {
                Ancrer(xp, new Vector2(0f, 1f), new Vector2(0f, -34f), new Vector2(320f, 14f));
                Remplir(xp, "Background_xp", "Fill Area", 2f);
            }

            var pdv = canvas.Find("PointDeVie") as RectTransform;
            if (pdv != null)
            {
                Ancrer(pdv, new Vector2(0f, 1f), new Vector2(490f, -60f), new Vector2(180f, 30f));
                pdv.pivot = new Vector2(1f, 1f);
                pdv.anchoredPosition = new Vector2(490f, -60f);
                Legende(pdv.GetComponent<Text>(), null, TextAnchor.MiddleRight, 22, Ivoire);
            }

            HabillerLesConsignes(canvas);
            HabillerLInvite(canvas);

            var rappel = canvas.Find("Rappel_Touches") as RectTransform;
            if (rappel == null)
            {
                rappel = Panneau(canvas, "Rappel_Touches", Vector2.zero, new Vector2(52f, 32f), new Vector2(720f, 44f));
                rappel.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.82f);
            }
            rappel.SetSiblingIndex(cadre.GetSiblingIndex() + 1);
            DessinerLesTouches(rappel);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Les consignes flottaient en grand au milieu : un bandeau de bois en haut.</summary>
        private static void HabillerLesConsignes(RectTransform canvas)
        {
            var messages = Object.FindAnyObjectByType<MessageDisplay>(FindObjectsInactive.Include);
            if (messages == null || messages.messageText == null) return;
            var texte = messages.messageText;

            // 760 x 72 comme au Village : plus haut (118), il recouvrait la tente et la Vieille au camp.
            var bandeau = Panneau(canvas, "Bandeau_Message", new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(760f, 72f));
            var groupe = bandeau.GetComponent<CanvasGroup>();
            if (groupe == null) groupe = bandeau.gameObject.AddComponent<CanvasGroup>();
            groupe.alpha = 0f;
            groupe.blocksRaycasts = false;
            groupe.interactable = false;
            bandeau.SetSiblingIndex(texte.transform.parent == canvas ? texte.transform.GetSiblingIndex() : bandeau.GetSiblingIndex());

            var rect = texte.rectTransform;
            rect.SetParent(bandeau, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(24f, 8f); rect.offsetMax = new Vector2(-24f, -8f);
            rect.localScale = Vector3.one;
            texte.alignment = TextAnchor.MiddleCenter;
            texte.resizeTextForBestFit = true;
            texte.resizeTextMinSize = 18;
            texte.resizeTextMaxSize = 28;
            texte.fontSize = 28;
            texte.horizontalOverflow = HorizontalWrapMode.Wrap; // « Overflow » laissait deborder le bandeau
            texte.verticalOverflow = VerticalWrapMode.Truncate;
            texte.color = Ivoire;
            EditorUtility.SetDirty(texte);

            // MessageDisplay fond alors le bandeau entier, texte compris.
            messages.fondGroupe = groupe;
            messages.introMessage = "HAMEAU DE LA VERNE";
            EditorUtility.SetDirty(messages);
        }

        private static void HabillerLInvite(RectTransform canvas)
        {
            var dialogue = Object.FindAnyObjectByType<DialogueUI>(FindObjectsInactive.Include);
            if (dialogue == null || dialogue.promptText == null) return;

            var fond = canvas.Find("Invite_Interaction") as RectTransform;
            if (fond == null)
                fond = Panneau(canvas, "Invite_Interaction", new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(280f, 52f));
            var rect = dialogue.promptText.rectTransform;
            rect.SetParent(fond, false);
            Etirer(rect, 8f);
            dialogue.promptText.gameObject.SetActive(true);
            dialogue.promptText.alignment = TextAnchor.MiddleCenter;
            dialogue.promptText.fontSize = 26;
            dialogue.promptText.color = Or;
            fond.gameObject.SetActive(false);
            dialogue.promptRoot = fond.gameObject;
            EditorUtility.SetDirty(dialogue);
        }

        private static Sprite Sprite(string nom)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(ConstruirePrefabsEtUi.DOSSIER_UI + "/" + nom + ".png");
        }

        private static RectTransform Panneau(RectTransform parent, string nom, Vector2 ancre, Vector2 position, Vector2 taille)
        {
            var existant = parent.Find(nom) as RectTransform;
            if (existant != null) { Ancrer(existant, ancre, position, taille); return existant; }
            var image = Image(nom, parent, Sprite("ui_panneau_bois"), Color.white);
            Ancrer(image.rectTransform, ancre, position, taille);
            return image.rectTransform;
        }

        private static Image Image(string nom, RectTransform parent, Sprite sprite, Color couleur)
        {
            var existant = parent.Find(nom);
            var go = existant != null ? existant.gameObject : new GameObject(nom, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            if (image == null) image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.color = couleur;
            image.raycastTarget = false;
            EditorUtility.SetDirty(image);
            return image;
        }

        private static TextMeshProUGUI Ecrire(string nom, RectTransform parent, string texte, TMP_FontAsset police,
            float taille, Color couleur, TextAlignmentOptions alignement)
        {
            var go = new GameObject(nom, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.font = police;
            tmp.text = texte;
            tmp.fontSize = taille;
            tmp.color = couleur;
            tmp.alignment = alignement;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void Ancrer(RectTransform r, Vector2 ancre, Vector2 position, Vector2 taille)
        {
            r.anchorMin = r.anchorMax = r.pivot = ancre;
            r.anchoredPosition = position;
            r.sizeDelta = taille;
            r.localScale = Vector3.one; // l'ancien HUD du Tuto etait agrandi par l'echelle (x3, x1,5)
            EditorUtility.SetDirty(r);
        }

        private static void Placer(RectTransform r, float x, float largeur, float hauteur)
        {
            Ancrer(r, new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(largeur, hauteur));
        }

        private static void Etirer(RectTransform r, float marge = 0f)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(marge, marge); r.offsetMax = new Vector2(-marge, -marge);
            r.localScale = Vector3.one;
            EditorUtility.SetDirty(r);
        }

        private static void Remplir(RectTransform jauge, string fond, string zone, float marge)
        {
            var f = jauge.Find(fond) as RectTransform;
            if (f != null) Etirer(f);
            var z = jauge.Find(zone) as RectTransform;
            if (z == null) return;
            Etirer(z, marge);
            var remplissage = z.Find("Fill") as RectTransform;
            if (remplissage != null)
            {
                remplissage.anchorMin = Vector2.zero;
                remplissage.offsetMin = remplissage.offsetMax = Vector2.zero;
                EditorUtility.SetDirty(remplissage);
            }
        }

        private static void Legende(Text texte, string contenu, TextAnchor alignement, int taille, Color couleur)
        {
            if (texte == null) return;
            if (contenu != null) texte.text = contenu;
            texte.alignment = alignement;
            texte.fontSize = taille;
            texte.color = couleur;
            texte.horizontalOverflow = HorizontalWrapMode.Overflow;
            texte.verticalOverflow = VerticalWrapMode.Overflow;
            EditorUtility.SetDirty(texte);
        }
    }
}
