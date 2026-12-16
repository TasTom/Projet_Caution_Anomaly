using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Capture des vues du niveau, a la maniere d'un appareil photo de developpement.
    /// On repositionne la camera, on rend dans une RenderTexture et on ecrit un PNG.
    ///
    /// On n'utilise PAS ScreenCapture : il renvoie une image grise quand la fenetre
    /// Unity n'est pas au premier plan.
    /// </summary>
    public static class CaptureVues
    {
        public struct Vue
        {
            public string nom;
            public Vector2 cible;
            public float taille;   // demi-hauteur en unites
        }

        /// <summary>
        /// Zoom de diagnostic sur la portion OUEST de l'enceinte (x=62..66).
        ///
        /// <para>Existe parce que `unity command eval` mange les guillemets : on ne
        /// peut pas passer un nom de fichier libre a `CapturerAu`. Une vue nommee
        /// dans le source est le seul moyen d'obtenir un cadrage arbitraire.</para>
        /// </summary>
        public static string VueMurOuest() { return CapturerAu("90murouest", 64f, 14f, 7f); }

        /// <summary>
        /// Zoom sur la colonne x=84, la plus longue de rang interieur (12 cellules
        /// contigues, y=4..15). C'est la seule colonne ou l'on peut echantillonner
        /// le mur de haut en bas sans tomber dans la porte du camp.
        /// </summary>
        public static string VueMurSudEst() { return CapturerAu("91mursudest", 84f, 9f, 8f); }

        /// <summary>
        /// Vue large de l'enceinte, calee sur sa facade SUD (y=25).
        ///
        /// <para>Elle sert a juger ce que le mur AVALE : a 3 unites de haut, il
        /// projette son ombre sur deux rangees de sol au nord, et c'est la que se
        /// trouve tout ce que le joueur approche en venant du village. C'est le seul
        /// endroit ou l'on peut voir si le camp « respire » encore.</para>
        /// </summary>
        public static string VueEnceinteSud() { return CapturerAu("95enceintesud", 75f, 24f, 11f); }

        /// <summary>
        /// Le bourg en plan large. `VueVillage` cadre sur 40 unites de haut, ce qui
        /// ne suffit plus : le village fait 60 cellules de cote depuis le
        /// 2026-09-29. Il faut une demi-hauteur de 36 pour le voir entier.
        /// </summary>
        public static string VueVillageBourg() { return CapturerAu("97bourg", 75f, 144f, 36f); }

        /// <summary>
        /// Les vues de reference de la carte. La carte fait 150x150 cellules posees a
        /// partir de l'origine (Grid et Tilemap ramenes en 0,0 — voir PoserLaForet), le
        /// camp est a (75, 14) et le village a (75, 144).
        ///
        /// Les coordonnees precedent (409, 285) etaient celles de l'ANCIEN monde, a
        /// ~400 unites. Cadrer la ne montrait plus rien du nouveau decor — ce qui a fait
        /// croire un moment que la foret generee ne s'affichait pas, alors que la camera
        /// regardait ailleurs.
        /// </summary>
        static readonly Vue[] VUES =
        {
            new Vue { nom = "01_camp",           cible = new Vector2(75f, 14f),  taille = 13f },
            new Vue { nom = "02_camp_large",     cible = new Vector2(75f, 14f),  taille = 26f },
            new Vue { nom = "03_porte",          cible = new Vector2(75f, 30f),  taille = 14f },
            new Vue { nom = "04_sentier_bas",    cible = new Vector2(75f, 50f),  taille = 20f },
            new Vue { nom = "05_sentier_milieu", cible = new Vector2(75f, 90f),  taille = 20f },
            new Vue { nom = "06_village",        cible = new Vector2(75f, 140f), taille = 20f },
            new Vue { nom = "07_carte",          cible = new Vector2(75f, 75f),  taille = 78f },
        };

        // ------------------------------------------------------------------
        // Points d'entree SANS argument, pour le CLI
        // ------------------------------------------------------------------
        // Le CLI redecoupe la ligne de commande sur les espaces et mange les guillemets :
        // un appel du genre CapturerAu("camp",75,14,13) arrive mutile a l'editeur.
        // Une methode sans argument ne peut pas etre mutilee.

        public static string VueCamp()     { return CapturerAu("01_camp", 75f, 14f, 13f); }
        public static string VueCampLarge(){ return CapturerAu("02_camp_large", 75f, 14f, 26f); }

        /// <summary>
        /// Le camp, post-traitement coupe. Meme raison que pour les arbres : la seule facon
        /// de savoir ce que l'effet apporte est de le retirer et de regarder.
        /// </summary>
        public static string VueCampSansEffet() { return SansEffet("41_camp_sans_effet", 75f, 14f, 26f); }
        public static string VuePorte()    { return CapturerAu("03_porte", 75f, 30f, 14f); }
        public static string VueSentierBas(){ return CapturerAu("04_sentier_bas", 75f, 50f, 20f); }
        public static string VueSentierMilieu(){ return CapturerAu("05_sentier_milieu", 75f, 90f, 20f); }
        public static string VueVillage()  { return CapturerAu("06_village", 75f, 140f, 20f); }
        public static string VueCarte()    { return CapturerAu("07_carte", 75f, 75f, 78f); }

        // Les quatre points de garde, calcules par GenerateurForet. Ce sont les endroits ou
        // le sentier est contraint de passer : c'est la que les mobs ont ete poses, et c'est
        // donc la qu'il faut regarder pour verifier qu'ils sont bien SUR le chemin.
        public static string VueGarde1() { return CapturerAu("50_garde1", 58f, 40f, 14f); }
        public static string VueGarde2() { return CapturerAu("51_garde2", 80f, 66f, 14f); }
        public static string VueGarde3() { return CapturerAu("52_garde3", 91f, 92f, 14f); }
        public static string VueGarde4() { return CapturerAu("53_garde4_boss", 83f, 118f, 16f); }

        /// <summary>Le camp au plus pres : le joueur et les sept villageois.</summary>
        public static string VueJoueur() { return CapturerAu("60_joueur", 75.5f, 14.5f, 12f); }

        /// <summary>
        /// Capture une vue RAPPROCHEE d'un massif d'arbres (autour de 31, 66 : le plus
        /// gros massif visible sur la vue d'ensemble).
        /// </summary>
        public static string VueArbres()   { return CapturerAu("10_arbres", 31f, 66f, 9f); }

        /// <summary>
        /// UN SEUL ARBRE, en grand. Les premiers enfants de « Foret_Arbres » sont poses
        /// autour de (0,5 ; 5,5) — le pourtour de la carte est un mur plein, donc c'est la
        /// que le premier arbre tombe. Cadrer serre sert a voir de quoi une tuile d'arbre a
        /// l'air SANS avoir a l'imaginer depuis une vue d'ensemble.
        ///
        /// LE CADRAGE A ETE CORRIGE, et c'est le defaut le plus instructif de cette vue.
        ///
        /// Elle cadrait (0,5 ; 5,5) avec 2,5 u de demi-hauteur, soit un cadre de y = 3,0
        /// a y = 8,0 mesure depuis le PIED de l'arbre. Or un arbre du pack monte a ~4 u :
        /// la canopee sortait donc par le haut du cadre, et la vue ne montrait jamais qu'un
        /// tronc pâle surmonté d'une amorce de feuillage.
        ///
        /// Ce cadrage a coute une fausse piste lors de la correction des rotations : une
        /// silhouette pale et verticale dans l'angle de l'image a ete prise pour un objet
        /// anormal — un tronc sans canopee, peut-etre un prefab casse. La sonde
        /// (SonderOrientation.AutourDe) a montre que c'etait un « PF Props Tree T1 »
        /// parfaitement banal, avec ses trois sprites actifs. Le defaut etait dans la VUE,
        /// pas dans la scene.
        ///
        /// La lecon complete la plus ancienne du projet : une capture ne dit pas ce qu'elle
        /// montre. Ici elle ne disait meme pas ce qu'elle CADRAIT.
        /// </summary>
        public static string VueArbreIsole() { return CapturerAu("12_arbre_isole", 0.5f, 8.0f, 4.5f); }

        /// <summary>Le meme arbre, post-traitement coupe. Meme cadrage que ci-dessus.</summary>
        public static string VueArbreIsoleSansEffet()
        {
            return SansEffet("20_arbre_sans_effet", 0.5f, 8.0f, 4.5f);
        }

        /// <summary>
        /// Le meme arbre, mais avec un materiau NEUTRE (Sprites/Default) a la place du
        /// materiau du pack.
        ///
        /// C'est le test qui separe les deux causes possibles. Un sprite affiche = couleur
        /// du renderer x couleur du materiau x texture — trois facteurs qui multiplient.
        /// La sonde a montre que les deux premiers valent blanc et que la texture est verte.
        /// Si le sprite reste violet malgre un materiau neutre, alors les trois facteurs
        /// sont innocents et c'est le SHADER du pack. S'il redevient vert, c'est le shader.
        /// </summary>
        public static string VueArbreMateriauNeutre()
        {
            var racine = TrouverRacine("Foret_Arbres");
            if (racine == null) return "ECHEC : racine Foret_Arbres introuvable.";

            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return "ECHEC : shader Sprites/Default introuvable.";

            var rendus = racine.GetComponentsInChildren<SpriteRenderer>(true);
            var anciens = new Material[rendus.Length];
            var provisoire = new Material(shader);

            for (int i = 0; i < rendus.Length; i++)
            {
                anciens[i] = rendus[i].sharedMaterial;
                rendus[i].sharedMaterial = provisoire;
            }

            string r;
            try { r = CapturerAu("21_arbre_materiau_neutre", 0.5f, 5.5f, 2.5f); }
            finally
            {
                for (int i = 0; i < rendus.Length; i++) if (rendus[i] != null) rendus[i].sharedMaterial = anciens[i];
                Object.DestroyImmediate(provisoire);
            }

            return r + "   (" + rendus.Length + " SpriteRenderers passes en Sprites/Default)";
        }

        /// <summary>
        /// Le meme arbre, enfants « Shadow » desactives.
        /// </summary>
        public static string VueArbreSansOmbre()
        {
            var racine = TrouverRacine("Foret_Arbres");
            if (racine == null) return "ECHEC : racine Foret_Arbres introuvable.";

            var ombres = new System.Collections.Generic.List<GameObject>();
            foreach (var t in racine.GetComponentsInChildren<Transform>(true))
                if (t.name == "Shadow") ombres.Add(t.gameObject);

            var etats = new bool[ombres.Count];
            for (int i = 0; i < ombres.Count; i++) { etats[i] = ombres[i].activeSelf; ombres[i].SetActive(false); }

            string r;
            try { r = CapturerAu("22_arbre_sans_ombre", 0.5f, 5.5f, 2.5f); }
            finally { for (int i = 0; i < ombres.Count; i++) if (ombres[i] != null) ombres[i].SetActive(etats[i]); }

            return r + "   (" + ombres.Count + " objets Shadow desactives)";
        }

        /// <summary>
        /// LE TEMOIN SEUL, AU MILIEU DE NULLE PART.
        ///
        /// Le temoin precedent etait pose a cote des vrais arbres, dans un cadre ou
        /// figuraient aussi un panneau de bois et de la foret. Une capture ne dit pas ce
        /// qu'elle montre : on ne peut pas jurer que la forme violette du cadre etait le
        /// temoin et pas un arbre voisin.
        ///
        /// Ici, le temoin est pose a (75, 75) — le milieu de la carte, une zone d'herbe
        /// rase que la generation ne remplit jamais d'objets — et le cadre est si serre
        /// qu'il n'y a RIEN d'autre dedans. Si la forme est violette ici, elle est violette
        /// toute seule, et il ne reste plus rien a accuser d'autre que le sprite lui-meme.
        /// </summary>
        public static string VueTemoinSeul()
        {
            var racine = TrouverRacine("Foret_Arbres");
            if (racine == null) return "ECHEC : racine Foret_Arbres introuvable.";

            Sprite sprite = null;
            foreach (var rendu in racine.GetComponentsInChildren<SpriteRenderer>(true))
                if (rendu.sprite != null && rendu.gameObject.name == "Upper") { sprite = rendu.sprite; break; }

            if (sprite == null) return "ECHEC : sprite « Upper » introuvable.";

            var provisoire = new Material(Shader.Find("Sprites/Default"));
            var go = new GameObject("TEMOIN_SEUL");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = Color.white;
            sr.sharedMaterial = provisoire;
            sr.sortingOrder = 10;

            go.transform.position = new Vector3(75f, 75f, 0f);
            go.transform.localScale = Vector3.one * 1.07f;

            string r;
            try { r = CapturerAu("31_temoin_seul", 75f, 75f, 2.5f); }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(provisoire);
            }

            return r + "   sprite=" + sprite.name;
        }

        static GameObject TrouverRacine(string nom)
        {
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include))
                if (go.name == nom) return go;
            return null;
        }

        /// <summary>
        /// LE TEST D'ISOLEMENT : un SpriteRenderer tout neuf, hors de tout prefab, avec le
        /// MEME sprite que les arbres et un materiau neutre.
        ///
        /// Pourquoi ce detour. Quatre captures ont deja innocente tour a tour : le
        /// post-traitement (coupe, arbres toujours violets), le shader du pack (materiau
        /// remplace, toujours violets), le materiau (couleur blanche), le renderer (couleur
        /// blanche), et l'art lui-meme (TX Plant.png est vert sans ambiguite). A ce point,
        /// la seule chose qui reste a faire n'est plus de chercher une cause mais de
        /// fabriquer un cas simple : un sprite pose a la main, qui ne partage RIEN avec les
        /// arbres sauf le sprite et la texture.
        ///
        /// Il est pose DANS LE MEME CADRE que les vrais arbres, exprès. Comparer deux
        /// captures separees laisse toujours subsister le doute que quelque chose d'autre a
        /// change entre les deux ; dans une seule image, la comparaison est immediate.
        /// </summary>
        public static string VueArbreTemoin()
        {
            var racine = TrouverRacine("Foret_Arbres");
            if (racine == null) return "ECHEC : racine Foret_Arbres introuvable.";

            Sprite sprite = null;
            foreach (var rendu in racine.GetComponentsInChildren<SpriteRenderer>(true))
                if (rendu.sprite != null && rendu.gameObject.name == "Upper") { sprite = rendu.sprite; break; }

            if (sprite == null) return "ECHEC : sprite « Upper » introuvable.";

            var provisoire = new Material(Shader.Find("Sprites/Default"));
            var go = new GameObject("TEMOIN_ARBRE");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = Color.white;
            sr.sharedMaterial = provisoire;
            sr.sortingOrder = 10;

            // A droite du cadre : les vrais arbres sont a x ~ 0,5, le temoin a x = 7.
            go.transform.position = new Vector3(7f, 5.5f, 0f);
            go.transform.localScale = Vector3.one * 1.07f;

            string r;
            try { r = CapturerAu("30_arbre_temoin", 3.5f, 5.5f, 3.5f); }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(provisoire);
            }

            return r + "   sprite=" + sprite.name + "  texture=" + (sprite.texture == null ? "aucune" : sprite.texture.name);
        }

        /// <summary>Capture une vue avec tous les PostFX coupes.</summary>
        static string SansEffet(string nom, float cx, float cy, float taille)
        {
            var effets = Object.FindObjectsByType<PostFX>(FindObjectsInactive.Include);
            var etats = new bool[effets.Length];
            for (int i = 0; i < effets.Length; i++) { etats[i] = effets[i].enabled; effets[i].enabled = false; }

            string r;
            try { r = CapturerAu(nom, cx, cy, taille); }
            finally { for (int i = 0; i < effets.Length; i++) if (effets[i] != null) effets[i].enabled = etats[i]; }

            return r + "   (" + effets.Length + " PostFX coupe(s))";
        }

        /// <summary>
        /// La meme vue, POST-TRAITEMENT COUPE.
        ///
        /// Sert a separer ce qui vient du decor de ce qui vient de l'effet. Une capture ne
        /// dit pas ce qu'elle montre : un voile plein ecran se lit exactement comme une
        /// couleur du decor, et c'est l'erreur qui a deja ete commise une fois sur ce
        /// projet — les « arbres violets » attribues a la generation alors qu'ils venaient
        /// de PostFX. On coupe donc l'effet et on compare, au lieu de conclure.
        /// </summary>
        public static string VueArbresSansEffet()
        {
            var effets = Object.FindObjectsByType<PostFX>(FindObjectsInactive.Include);
            var etats = new bool[effets.Length];
            for (int i = 0; i < effets.Length; i++) { etats[i] = effets[i].enabled; effets[i].enabled = false; }

            string r;
            try { r = CapturerAu("11_arbres_sans_effet", 31f, 66f, 9f); }
            finally { for (int i = 0; i < effets.Length; i++) if (effets[i] != null) effets[i].enabled = etats[i]; }

            return r + "   (" + effets.Length + " PostFX coupe(s))";
        }

        /// <summary>
        /// Capture une seule vue, a la demande. C'est le point d'entree qui sert a
        /// VERIFIER un rendu : on regarde l'endroit qu'on vient de changer, au lieu
        /// d'imaginer ce qu'il donne.
        /// </summary>
        public static string CapturerAu(string nom, float cx, float cy, float taille)
        {
            Capturer(new[] { new Vue { nom = nom, cible = new Vector2(cx, cy), taille = taille } });
            return "capture : " + nom + "  centre " + cx + "," + cy + "  demi-hauteur " + taille;
        }

        /// <summary>
        /// Le cadrage TEL QUE LE JOUEUR LE VOIT, et c'est une distinction qui compte.
        ///
        /// Toutes les autres vues de ce fichier prennent une demi-hauteur en parametre, ce
        /// qui sert a cadrer serre sur un objet precis. Celle-ci ne choisit rien : elle lit
        /// la taille que le `PixelPerfectCamera` impose en jeu et capture avec elle. C'est la
        /// seule vue qui permette de juger un cadrage, parce que c'est la seule qui montre
        /// ce que le joueur a sous les yeux.
        ///
        /// Rappel du piege : `Camera.orthographicSize` vaut 16 dans la scene serialisee et
        /// 8,4375 en jeu. Une capture prise avec la valeur serialisee montre une vue deux
        /// fois trop large, sans que rien ne le signale.
        /// </summary>
        public static string VueCadrageJeu()
        {
            float taille = SonderCamera.TailleEffectivePublique();
            return CapturerAu("70_cadrage_jeu", 75.5f, 14.5f, taille)
                 + "   (demi-hauteur " + taille + " = celle du jeu)";
        }

        /// <summary>Le meme cadrage, pres du bord bas de la carte.</summary>
        public static string VueCadrageBord()
        {
            float taille = SonderCamera.TailleEffectivePublique();
            return CapturerAu("71_cadrage_bord", 75.5f, 3f, taille);
        }

        /// <summary>Le meme cadrage, dans un massif de la foret.</summary>
        public static string VueCadrageForet()
        {
            float taille = SonderCamera.TailleEffectivePublique();
            return CapturerAu("72_cadrage_foret", 31f, 66f, taille);
        }

        /// <summary>
        /// Le cadrage tel qu'il est MAINTENANT : on ne choisit ni le centre ni la taille,
        /// on lit ceux de la camera et on capture.
        ///
        /// C'est la vue qui verifie un CLAMP. Une vue cadree a la main sur un point donne
        /// (comme `VueCadrageBord`) montre ce qu'une camera non bridee montrerait ; elle ne
        /// dit rien de ce que le joueur voit vraiment, puisque la position de la camera est
        /// justement ce que le clamp change. Seule une capture qui part de la camera
        /// repond a la question « est-ce qu'on voit du vide ? ».
        /// </summary>
        public static string VueCameraActuelle()
        {
            Camera cam = Camera.main;
            if (cam == null) return "ECHEC : aucune MainCamera.";

            Vector3 p = cam.transform.position;
            return CapturerAu("74_camera_actuelle", p.x, p.y, cam.orthographicSize)
                 + "   (position reelle de la camera)";
        }

        /// <summary>
        /// Une variante de zoom, pour COMPARER avant de decider. La cible est la meme que
        /// `VueCadrageJeu` : on ne compare donc que la taille, ce qui est le seul objet de
        /// la question.
        /// </summary>
        public static string VueCadrageSerre()
        {
            return CapturerAu("73_cadrage_serre", 75.5f, 14.5f, 5.625f)
                 + "   (zoom x3 : demi-hauteur 5,625)";
        }

        /// <summary>
        /// Capture l'interface — le HUD et la boite de dialogue — par le renderer de canevas.
        ///
        /// LE DETOUR PAR `UiPreviewRenderer` N'EST PAS UN CAPRICE, c'est le resultat d'un
        /// echec. La premiere version de cette methode appelait
        /// `ScreenCapture.CaptureScreenshotAsTexture()`, au motif que seule une lecture du
        /// framebuffer final peut montrer un canvas en Screen Space - Overlay. L'appel n'a
        /// rien produit : aucune erreur, aucun fichier, et un retour de succes — le pire des
        /// cas, puisqu'on croit avoir verifie.
        ///
        /// Le fichier portait l'avertissement des sa premiere ligne : « On n'utilise PAS
        /// ScreenCapture : il renvoie une image grise quand la fenetre Unity n'est pas au
        /// premier plan. » La lecon n'est pas que ScreenCapture est mauvais, c'est qu'un
        /// savoir deja ecrit dans le projet doit etre lu AVANT d'ajouter une methode, pas
        /// decouvert apres.
        ///
        /// `UiPreviewRenderer` resout le probleme autrement, et de facon robuste : il pose
        /// deux cameras temporaires (le decor puis l'interface) et rend dans SA propre
        /// RenderTexture. Il ne depend donc ni de la fenetre, ni de son premier plan, ni du
        /// mode Play.
        /// </summary>
        public static string CapturerLInterface(string nom, bool avecDecor)
        {
            return UiPreviewRenderer.Render("Canvas", nom, 1920, 1080, avecDecor);
        }

        /// <summary>
        /// Verifie LES SEPT PNJ d'un coup : pour chacun, ouvre sa conversation et capture
        /// l'interface.
        ///
        /// Pourquoi les sept et pas un. Un portrait qui s'affiche ne prouve rien pour les six
        /// autres : le branchement est fait sur sept objets distincts, et une erreur de
        /// correspondance (le portrait de la vieille sur le mineur) ne se voit QUE si l'on
        /// regarde les sept a la suite. Le meme raisonnement que pour un test qui ne peut pas
        /// echouer : verifier un seul des sept ne teste que le branchement du premier.
        ///
        /// A LANCER EN MODE PLAY : ce sont les dialogues du jeu qui sont captures, et
        /// `Talk()` ne fait rien si les conversations sont deja fermees par un `Awake` qui
        /// vient de tourner.
        /// </summary>
        public static string VerifierLesSeptPortraits()
        {
            var sb = new StringBuilder();

            // On parcourt les NpcDialogue de la scene plutot qu'une liste de noms ecrite ici :
            // un PNJ ajoute plus tard serait teste sans qu'on y pense, et un PNJ renomme ne
            // ferait pas echouer la boucle en silence.
            var tous = Object.FindObjectsByType<NpcDialogue>(FindObjectsInactive.Include,
                                                             FindObjectsSortMode.None);
            sb.AppendLine("=== VERIFICATION DES PORTRAITS (" + tous.Length + " PNJ) ===");

            int ok = 0, sansPortrait = 0;

            foreach (var pnj in tous)
            {
                if (pnj.portrait == null)
                {
                    sb.AppendLine("  " + pnj.gameObject.name.PadRight(16) + " AUCUN PORTRAIT");
                    sansPortrait++;
                    continue;
                }

                pnj.Talk();

                string nom = "91_portrait_" + pnj.gameObject.name.Replace("NPC_", "");
                string fichier = CapturerLInterface(nom, true);

                sb.AppendLine("  " + pnj.gameObject.name.PadRight(16) + " -> "
                            + pnj.portrait.name.PadRight(10) + "  " + fichier);
                ok++;
            }

            sb.AppendLine();
            sb.AppendLine("avec portrait : " + ok + "   sans portrait : " + sansPortrait);
            return sb.ToString();
        }

        /// <summary>Le village en plan large. `VueVillage` existe deja plus haut.</summary>
        public static string VueVillageLarge() { return CapturerAu("81_village_large", 75f, 140f, 26f); }

        /// <summary>Le camp, avec ses props.</summary>
        public static string VueCampAvecProps(){ return CapturerAu("02_camp_props", 75f, 14f, 22f); }

        [MenuItem("Caution Anomaly/Capturer des vues")]
        public static void Capturer()
        {
            Capturer(VUES);
        }

        public static void Capturer(Vue[] vues)
        {
            string dossier = Path.GetFullPath(Path.Combine(Application.dataPath, "../Tools/vues"));
            Directory.CreateDirectory(dossier);

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            Camera cam = null;
            foreach (var go in scene.GetRootGameObjects())
                foreach (var c in go.GetComponentsInChildren<Camera>(true))
                    if (cam == null || c.depth > cam.depth) { }
            // camera principale de la scene
            cam = Camera.main;
            if (cam == null)
            {
                foreach (var g in scene.GetRootGameObjects())
                    foreach (var c in g.GetComponentsInChildren<Camera>(true))
                        if (cam == null) cam = c;
            }
            if (cam == null) { Debug.LogError("[CaptureVues] aucune camera"); return; }

            // On met la camera de cote le temps des captures.
            var anciennePos = cam.transform.position;
            var ancienOrtho = cam.orthographic; 
            var ancienneTaille = cam.orthographicSize;
            var ancienneCible = cam.targetTexture;
            var ancienFond = cam.clearFlags;
            var ancienneCouleur = cam.backgroundColor;

            // LE PIXEL RECT, et c'est le piege des captures en mode Play.
            //
            // `PixelPerfectCamera.OnPreCull` ecrit `m_Camera.pixelRect` quand son propre
            // pixelRect n'est pas nul — ce qui est le cas des qu'un `upscaleRT` est actif.
            // Ce rectangle est calcule pour la resolution de l'ECRAN (1920x1080 ici), pas
            // pour la render texture de la capture (1280x720). Le rendu se retrouve donc
            // decoupe a un rectangle qui depasse la cible, et la capture revient avec des
            // bandes noires sur deux cotes.
            //
            // C'est exactement ce qui s'est produit : une capture prise en Play a montre
            // du noir en haut et a droite, et ce noir a failli etre lu comme « la camera
            // montre le vide » — c'est-a-dire comme la confirmation du defaut meme qu'on
            // venait de corriger. Une capture hors Play n'a pas ce probleme, parce que le
            // composant ne tourne pas : d'ou deux series d'images qui ne se ressemblaient
            // pas, pour la meme scene.
            var ancienRect = cam.rect;
            var ancienPixelRect = cam.pixelRect;

            var ancienGo = cam.gameObject.activeSelf;

            const int L = 1280, Hc = 720;
            var rt = new RenderTexture(L, Hc, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 1;

            cam.targetTexture = rt;
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.07f, 0.11f);

            // Le viewport est remis a plein cadre, en PIXELS et en NORMALISE : le composant
            // ecrit tantot l'un, tantot l'autre, et n'en restaurer qu'un seul laisserait
            // l'autre en place pour la capture suivante.
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            cam.pixelRect = new Rect(0f, 0f, L, Hc);

            // LE PIXEL PERFECT DOIT ETRE COUPE PENDANT LA CAPTURE, et ce n'est pas un
            // contournement : c'est la seule facon d'obtenir l'image demandee.
            //
            // Reposer `pixelRect` juste au-dessus ne suffit pas. `cam.Render()` declenche
            // `OnPreCull`, ou le composant REECRIT `m_Camera.pixelRect` avec un rectangle
            // calcule pour la resolution de l'ECRAN — 1920x1080 — alors que la cible de la
            // capture fait 1280x720. Le rendu se retrouve donc rogne a 960x540 (le quart
            // bas-gauche), et la capture revient avec deux bandes noires.
            //
            // Deux tentatives ont ete perdues avant de comprendre, et la lecon vaut d'etre
            // ecrite : le noir de ces bandes ressemblait exactement au « vide hors de la
            // carte » qu'on venait de corriger. Une capture prise pendant une modification
            // peut donc ACCUSER A TORT le code qu'on est en train de verifier. Quand une
            // image confirme trop bien ce qu'on attendait, il faut se demander si c'est
            // l'outil qui parle.
            //
            // Desactive, le composant lache aussi `orthographicSize`, ce qui rend a
            // `v.taille` son role : la capture cadre alors exactement ce qui est demande.
            var pixelPerfect = TrouverPixelPerfect(cam);
            bool pixelPerfectActif = pixelPerfect != null && pixelPerfect.enabled;
            if (pixelPerfect != null) pixelPerfect.enabled = false;

            foreach (var v in vues)
            {
                cam.transform.position = new Vector3(v.cible.x, v.cible.y, -10f);
                cam.orthographicSize = v.taille;
                cam.Render();

                RenderTexture.active = rt;
                var tex = new Texture2D(L, Hc, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, L, Hc), 0, 0);
                tex.Apply();
                RenderTexture.active = null;

                byte[] png = tex.EncodeToPNG();
                File.WriteAllBytes(Path.Combine(dossier, v.nom + ".png"), png);
                Object.DestroyImmediate(tex);
                Debug.Log("[CaptureVues] " + v.nom + " -> " + Path.Combine(dossier, v.nom + ".png"));
            }

            cam.targetTexture = ancienneCible;
            cam.orthographic = ancienOrtho;
            cam.orthographicSize = ancienneTaille;
            cam.transform.position = anciennePos;
            cam.clearFlags = ancienFond;
            cam.backgroundColor = ancienneCouleur;
            cam.rect = ancienRect;
            cam.pixelRect = ancienPixelRect;
            if (pixelPerfect != null) pixelPerfect.enabled = pixelPerfectActif;
            cam.gameObject.SetActive(ancienGo);

            rt.Release();
            Object.DestroyImmediate(rt);
            Debug.Log("[CaptureVues] termine : " + dossier);
        }

        /// <summary>
        /// Retrouve le composant de pixel perfect de la camera SANS NOMMER SON TYPE.
        ///
        /// Le chercher par `GetComponent&lt;PixelPerfectCamera&gt;` obligerait a ecrire son
        /// namespace, et ce composant vit dans DEUX namespaces selon l'installation :
        /// `UnityEngine.U2D` quand le projet tire `com.unity.2d.pixel-perfect`, et
        /// `UnityEngine.Rendering.Universal` sous URP. Un `using` explicite lierait ce
        /// fichier d'outillage a un choix de pipeline qui n'a rien a voir avec lui.
        ///
        /// On passe donc par le nom : c'est un peu moins direct, et ca reste vrai meme si
        /// le projet change de pipeline.
        /// </summary>
        static Behaviour TrouverPixelPerfect(Camera cam)
        {
            foreach (var c in cam.GetComponents<Component>())
            {
                if (c == null) continue;
                if (c.GetType().Name.IndexOf("PixelPerfect") < 0) continue;

                var comportement = c as Behaviour;
                if (comportement != null) return comportement;
            }

            return null;
        }
    }
}
