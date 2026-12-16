using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Pose le portrait dans la boite de dialogue et le branche sur les sept PNJ.
    ///
    /// POURQUOI UN OUTIL EDITEUR PLUTOT QU'UNE SERIE DE COMMANDES CLI.
    ///
    /// La pose demande sept operations liees — creer un cadre, creer l'image, regler deux
    /// RectTransform, decaler le texte, assigner deux references sur DialogueUI, puis les sept
    /// sprites sur les sept PNJ. Faites a la main, ces sept operations ne sont pas
    /// reproductibles : rejouer la scene ou reprendre le travail sur une autre machine
    /// donnerait un resultat different, et personne ne saurait lequel est le bon.
    ///
    /// Ce fichier EST la specification de la mise en page. Le relire dit exactement comment
    /// le portrait est place, ce qu'aucune scene serialisee ne dit — dans le YAML, on ne voit
    /// que des nombres.
    ///
    /// LA MISE EN PAGE, et pourquoi celle-la.
    ///
    ///     DialogueBox            1500 x 300, ancre au centre, y = -340
    ///     |- PortraitCadre       160 x 160, a gauche du panneau
    ///     |  |- PortraitImage    128 x 128, centre du cadre
    ///     |- Name                inchange
    ///     |- Body                decale de 200 px vers la droite
    ///     |- Hint, Prompt        inchanges
    ///
    /// Le texte est decale DE FACON PERMANENTE, et non seulement quand un portrait est
    /// affiche. C'est une decision : faire varier la position du texte selon que le locuteur a
    /// un portrait ferait sauter la mise en page d'une replique a l'autre, et le lecteur
    /// suivrait ce mouvement au lieu de lire. Les sept PNJ ont tous un portrait, donc la
    /// bande de gauche est occupee en pratique ; le jour ou un locuteur n'en aurait pas, la
    /// bande resterait vide — ce qui ne promet rien, contrairement a un cadre vide.
    /// </summary>
    public static class PoserLesPortraits
    {
        const string CHEMIN_HUD = "/Canvas/DialogueBox";
        const string DOSSIER_PORTRAITS = "Assets/Characters/Portraits";

        const float TAILLE_CADRE = 160f;
        const float TAILLE_IMAGE = 128f;

        /// <summary>
        /// Marge ajoutee a gauche du texte pour degager la bande du portrait. 200 px pour un
        /// cadre de 160 : il reste 40 px entre le bord droit du portrait et le texte, ce qui
        /// se lit comme une separation sans trouer la mise en page.
        /// </summary>
        const float MARGE_PORTRAIT = 200f;

        /// <summary>
        /// Marge d'origine du texte dans le panneau, de chaque cote. Elle vient du
        /// `sizeDelta.x` de -120 mesure sur le Body avant toute modification : sur un panneau
        /// de 1500, cela laisse 60 px a gauche et 60 a droite.
        ///
        /// ELLE EST ECRITE ICI plutot que relue sur l'objet, et c'est necessaire : une fois la
        /// premiere pose faite, la valeur du RectTransform n'est plus la marge d'origine mais
        /// la marge d'origine PLUS celle du portrait. La relire pour la modifier donnerait un
        /// decalage cumulatif — le defaut exact que cette constante sert a corriger.
        /// </summary>
        const float MARGE_TEXTE = 60f;

        /// <summary>Les sept PNJ de la scene et leur portrait, par nom d'objet.</summary>
        static readonly Dictionary<string, string> PORTRAITS = new Dictionary<string, string>
        {
            { "NPC_sage",    "sage" },
            { "NPC_vieille", "vieille" },
            { "NPC_mineur",  "mineur" },
            { "NPC_capuche", "capuche" },
            { "NPC_enfant",  "enfant" },
            { "NPC_femme",   "femme" },
            { "NPC_chien",   "chien" },
        };

        public static string Poser()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== POSE DES PORTRAITS DE DIALOGUE ===");

            var ui = Object.FindObjectsByType<DialogueUI>(FindObjectsInactive.Include,
                                                          FindObjectsSortMode.None);
            if (ui == null || ui.Length == 0) { sb.AppendLine("ECHEC : aucun DialogueUI."); return sb.ToString(); }

            DialogueUI dialogue = ui[0];
            sb.AppendLine("DialogueUI : « " + dialogue.gameObject.name + " »");

            // 1) Le panneau, par le champ `panel` du composant et non par un chemin en dur.
            //    Un chemin casserait au premier renommage, et la scene en contient deja deux
            //    qui s'appellent « Canvas » — un chemin en dur est exactement le genre de
            //    raccourci qui se paie par une modification dans la mauvaise scene.
            GameObject panneau = dialogue.panel;
            if (panneau == null) { sb.AppendLine("ECHEC : le champ `panel` du DialogueUI est vide."); return sb.ToString(); }
            sb.AppendLine("panneau    : « " + panneau.name + " »");

            var rtPanneau = panneau.GetComponent<RectTransform>();
            if (rtPanneau == null) { sb.AppendLine("ECHEC : le panneau n'a pas de RectTransform."); return sb.ToString(); }
            float largeurPanneau = rtPanneau.sizeDelta.x;
            sb.AppendLine("taille     : " + largeurPanneau + " x " + rtPanneau.sizeDelta.y);

            // 2) Le cadre et l'image. On les CREE s'ils manquent, on les REUTILISE sinon :
            //    relancer cet outil doit etre sans effet sur une scene deja posee, sans quoi
            //    chaque correction de mise en page empilerait un cadre de plus.
            GameObject cadre = TrouverEnfant(panneau.transform, "PortraitCadre");
            if (cadre == null)
            {
                cadre = new GameObject("PortraitCadre", typeof(RectTransform), typeof(Image));
                Undo.RegisterCreatedObjectUndo(cadre, "Creer PortraitCadre");
                cadre.transform.SetParent(panneau.transform, false);
                sb.AppendLine("PortraitCadre : cree");
            }
            else sb.AppendLine("PortraitCadre : reutilise");

            GameObject image = TrouverEnfant(cadre.transform, "PortraitImage");
            if (image == null)
            {
                image = new GameObject("PortraitImage", typeof(RectTransform), typeof(Image));
                Undo.RegisterCreatedObjectUndo(image, "Creer PortraitImage");
                image.transform.SetParent(cadre.transform, false);
                sb.AppendLine("PortraitImage : cree");
            }
            else sb.AppendLine("PortraitImage : reutilise");

            // 3) La geometrie.
            var rtCadre = cadre.GetComponent<RectTransform>();
            rtCadre.anchorMin = new Vector2(0f, 0.5f);
            rtCadre.anchorMax = new Vector2(0f, 0.5f);
            rtCadre.pivot = new Vector2(0f, 0.5f);
            rtCadre.sizeDelta = new Vector2(TAILLE_CADRE, TAILLE_CADRE);

            // 40 px du bord gauche du panneau : le cadre respire, sans s'eloigner du coin.
            const float MARGE_INTERNE = 40f;
            rtCadre.anchoredPosition = new Vector2(MARGE_INTERNE, 0f);

            var rtImage = image.GetComponent<RectTransform>();
            rtImage.anchorMin = new Vector2(0.5f, 0.5f);
            rtImage.anchorMax = new Vector2(0.5f, 0.5f);
            rtImage.pivot = new Vector2(0.5f, 0.5f);
            rtImage.sizeDelta = new Vector2(TAILLE_IMAGE, TAILLE_IMAGE);
            rtImage.anchoredPosition = Vector2.zero;

            // 4) Les sprites. Le cadre vient du pack HUD du projet (le meme que les panneaux
            //    et les boutons), ce qui garde la boite de dialogue coherente avec le reste de
            //    l'interface plutot que d'introduire un cadre d'une autre facture.
            var imgCadre = cadre.GetComponent<Image>();
            var imgPortrait = image.GetComponent<Image>();

            Sprite spriteCadre = ChargerSpriteDuPack("icon_frame");
            if (spriteCadre != null)
            {
                imgCadre.sprite = spriteCadre;
                imgCadre.type = Image.Type.Sliced;
            }
            else sb.AppendLine("note : sprite « icon_frame » introuvable, le cadre restera uni.");

            imgCadre.color = new Color(0.988f, 0.965f, 0.925f, 1f);   // le creme de la charte
            imgCadre.raycastTarget = false;

            imgPortrait.color = Color.white;
            imgPortrait.preserveAspect = true;
            imgPortrait.raycastTarget = false;
            imgPortrait.enabled = false;

            // 5) Le texte decale, de facon permanente (voir le commentaire de classe).
            //
            // LE CALCUL EST ABSOLU, et c'est une correction, pas un detail. La premiere
            // version AJOUTAIT la marge a la valeur courante du RectTransform :
            //
            //     taille.x -= MARGE_PORTRAIT;
            //     position.x += MARGE_PORTRAIT / 2f;
            //
            // Relancer l'outil decalait donc le texte une deuxieme fois — mesure : -520 au
            // lieu de -320, et 200 au lieu de 100. Un outil de mise en page qui n'est pas
            // idempotent est pire qu'inutile : il faut se souvenir du nombre de fois qu'on
            // l'a lance, et ce nombre ne figure nulle part.
            //
            // On part donc des MARGES, pas de la position : la mise en page est decrite une
            // fois (60 px de marge de chaque cote, plus 200 px a gauche pour le portrait) et
            // recalculee en entier a chaque appel. Relancer l'outil ne change plus rien.
            var rtTexte = dialogue.bodyText != null ? dialogue.bodyText.GetComponent<RectTransform>() : null;
            if (rtTexte != null)
            {
                float margeGauche = MARGE_TEXTE + MARGE_PORTRAIT;
                float margeDroite = MARGE_TEXTE;

                float largeurTexte = largeurPanneau - margeGauche - margeDroite;

                rtTexte.sizeDelta = new Vector2(largeurTexte - largeurPanneau, rtTexte.sizeDelta.y);
                rtTexte.anchoredPosition = new Vector2((margeGauche - margeDroite) / 2f,
                                                       rtTexte.anchoredPosition.y);

                sb.AppendLine("texte      : largeur " + largeurTexte + " (marges "
                            + margeGauche + " / " + margeDroite + ")"
                            + "   sizeDelta.x " + rtTexte.sizeDelta.x
                            + "   position.x " + rtTexte.anchoredPosition.x);
            }

            // 6) Les references du DialogueUI.
            dialogue.portraitFrame = cadre;
            dialogue.portraitImage = imgPortrait;
            EditorUtility.SetDirty(dialogue);

            // 7) Les sept sprites sur les sept PNJ.
            sb.AppendLine();
            sb.AppendLine("--- BRANCHEMENT DES PNJ ---");
            int branches = 0, manquants = 0;

            foreach (var paire in PORTRAITS)
            {
                var pnj = TrouverParNom(paire.Key);
                if (pnj == null) { sb.AppendLine("  " + paire.Key.PadRight(14) + " INTROUVABLE"); manquants++; continue; }

                var dialoguePnj = pnj.GetComponent<NpcDialogue>();
                if (dialoguePnj == null) { sb.AppendLine("  " + paire.Key.PadRight(14) + " sans NpcDialogue"); manquants++; continue; }

                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(
                    DOSSIER_PORTRAITS + "/" + paire.Value + ".png");

                if (sprite == null) { sb.AppendLine("  " + paire.Key.PadRight(14) + " sprite manquant"); manquants++; continue; }

                dialoguePnj.portrait = sprite;
                EditorUtility.SetDirty(dialoguePnj);
                branches++;
                sb.AppendLine("  " + paire.Key.PadRight(14) + " -> " + paire.Value + ".png");
            }

            sb.AppendLine();
            sb.AppendLine("PNJ branches : " + branches + "   problemes : " + manquants);
            return sb.ToString();
        }

        // ------------------------------------------------------------------

        static GameObject TrouverEnfant(Transform parent, string nom)
        {
            foreach (Transform enfant in parent)
                if (enfant.name == nom) return enfant.gameObject;
            return null;
        }

        /// <summary>
        /// Trouve un objet par nom dans TOUTE la scene, y compris inactif.
        ///
        /// `GameObject.Find` ignore les objets inactifs, et les sept PNJ ne le sont pas — mais
        /// le panneau de dialogue, si. Un `Find` classique aurait donc echoue sur une partie
        /// des cibles sans que rien ne l'explique, ce qui est le pire des cas : un outil qui
        /// marche parfois.
        /// </summary>
        static GameObject TrouverParNom(string nom)
        {
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include,
                                                                    FindObjectsSortMode.None))
                if (go.name == nom) return go;
            return null;
        }

        /// <summary>
        /// Charge un sprite du pack d'interface du projet, par son nom.
        ///
        /// ON CHARGE TOUS LES ASSETS DES PLANCHES, et c'est necessaire : `icon_frame` n'est pas
        /// un fichier, c'est un SOUS-SPRITE decoupe dans `HUD Menus.png` (import Multiple).
        /// `AssetDatabase.FindAssets("icon_frame t:Sprite")` ne le trouve pas, parce que
        /// FindAssets indexe les NOMS DE FICHIERS : le seul fichier est « HUD Menus », et le
        /// filtre par nom de fichier qui suit rejette tout.
        ///
        /// C'est exactement le meme piege que les prefabs du pack de decors (voir
        /// PoserLaForet.RACINE_PROPS), et il s'est referme ici malgre le commentaire qui
        /// prevenait : le nom cherche etait celui d'un sous-asset, pas d'un fichier.
        /// Le symptome ne dit rien — la fonction rend simplement `null`, sans erreur, et le
        /// cadre reste uni sans que personne ne sache pourquoi.
        /// </summary>
        static Sprite ChargerSpriteDuPack(string nom)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/HUD", "Assets/SimplePixelUI", "Assets/OArielG" }))
            {
                string chemin = AssetDatabase.GUIDToAssetPath(guid);

                foreach (var objet in AssetDatabase.LoadAllAssetsAtPath(chemin))
                {
                    var sprite = objet as Sprite;
                    if (sprite != null && sprite.name == nom) return sprite;
                }
            }

            return null;
        }

        [MenuItem("Caution Anomaly/8. Poser les portraits de dialogue")]
        public static void Menu()
        {
            Debug.Log(Poser());
        }
    }
}
