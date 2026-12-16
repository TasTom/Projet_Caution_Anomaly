using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : POURQUOI LES ARBRES SONT VIOLETS.
    ///
    /// Le chantier portait la conclusion inverse, et elle etait fausse. Le document
    /// attribuait le violet au post-traitement (`PostFX`, tint + aberration, cible
    /// `BossManager.bosses[0]`). Verifie en coupant le composant PostFX et en recapturant
    /// le meme massif : les arbres restent violets. Le post-traitement n'y est donc pour
    /// rien, ou pas seul.
    ///
    /// C'est la meme lecon que le reste du chantier, appliquee une fois de plus : une
    /// capture ne dit pas CE QU'ELLE MONTRE. « Les arbres sont violets a l'ecran » est un
    /// fait ; « c'est PostFX qui les teint » etait une hypothese, et elle n'a jamais ete
    /// testee.
    ///
    /// Ce fichier descend donc d'un cran : il lit ce que le rendu lit vraiment — la
    /// couleur du SpriteRenderer (qui teinte le sprite), le shader du materiau, la
    /// couleur du materiau, et la couleur MOYENNE de la texture source. Si la texture est
    /// verte et que le sprite s'affiche violet, la cause est forcement dans les trois
    /// premiers.
    ///
    /// Ce qu'il faut comprendre : dans Unity, un sprite affiche = couleur du SpriteRenderer
    /// x couleur du materiau x texture. Trois facteurs, et une seule multiplication. La
    /// sonde les donne tous les trois, donc la cause se lit au lieu de se chercher.
    /// </summary>
    public static class SonderArbres
    {
        /// <summary>Nom de la racine qui porte les arbres poses (voir PoserLaForet).</summary>
        const string RACINE = "Foret_Arbres";

        public static string Rapport()
        {
            var sb = new StringBuilder();

            GameObject racine = null;
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include))
                if (go.name == RACINE) { racine = go; break; }

            if (racine == null)
            {
                sb.AppendLine("ECHEC : aucune racine « " + RACINE + " » dans la scene.");
                sb.AppendLine("        Lancer d'abord PoserLaForet.PoserTout().");
                return sb.ToString();
            }

            sb.AppendLine("=== RACINE « " + RACINE + " » : " + racine.transform.childCount + " enfants ===");
            sb.AppendLine();

            int aVoir = Mathf.Min(3, racine.transform.childCount);

            for (int i = 0; i < aVoir; i++)
            {
                Transform enfant = racine.transform.GetChild(i);
                sb.AppendLine("----------------------------------------------------------------");
                sb.AppendLine("ARBRE " + i + " : « " + enfant.name + " »");
                sb.AppendLine("  position " + enfant.position);
                sb.AppendLine("  echelle  " + enfant.localScale);

                var rendus = enfant.GetComponentsInChildren<SpriteRenderer>(true);
                sb.AppendLine("  SpriteRenderers : " + rendus.Length);

                foreach (var r in rendus)
                {
                    sb.AppendLine("    - objet « " + r.gameObject.name + " »  actif=" + r.gameObject.activeInHierarchy);
                    sb.AppendLine("      sprite        : " + (r.sprite == null ? "AUCUN" : r.sprite.name));

                    if (r.sprite != null && r.sprite.texture != null)
                        sb.AppendLine("      texture       : " + r.sprite.texture.name
                                    + "  " + r.sprite.texture.width + "x" + r.sprite.texture.height
                                    + "  couleur moyenne " + CouleurMoyenne(r.sprite.texture));

                    // LA ligne qui tranche : c'est le facteur multiplicatif numero un.
                    sb.AppendLine("      renderer.color: " + r.color);

                    if (r.sharedMaterial == null)
                    {
                        sb.AppendLine("      materiau      : AUCUN");
                    }
                    else
                    {
                        var m = r.sharedMaterial;
                        sb.AppendLine("      materiau      : " + m.name + "   shader " + (m.shader == null ? "AUCUN" : m.shader.name));
                        sb.AppendLine("      materiau _Color / color : " + CouleurDuMateriau(m));
                        sb.AppendLine("      proprietes    : " + Proprietes(m));
                    }

                    sb.AppendLine("      tri           : layer « " + r.sortingLayerName + " » ordre " + r.sortingOrder);
                    sb.AppendLine("      taille monde  : " + r.bounds.size);
                }
            }

            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // La question qui tranche : les PIXELS du sprite
        // ------------------------------------------------------------------

        /// <summary>
        /// Lit les pixels du sprite d'arbre, a la source, et dit de QUELLE planche ils
        /// viennent.
        ///
        /// Pourquoi ce detour, apres avoir innocente le post-traitement, le shader, le
        /// materiau, le renderer et le prefab. Il ne reste que deux possibilites, et elles
        /// s'excluent :
        ///
        ///   - soit les pixels du sprite sont DEJA violets, et la cause est dans l'asset —
        ///     typiquement une planche importee deux fois, dont le sprite tire la mauvaise ;
        ///   - soit ils sont verts, et la transformation se fait au RENDU.
        ///
        /// Le nom de la texture ne suffit pas a trancher : le projet contient DEUX fichiers
        /// nommes « TX Plant.png » — celui du pack (65 183 octets, vert) et une
        /// recoloration maison dans Assets/TileSheet/Props/Arbre_buisson/ (2 322 octets,
        /// violette). Deux fichiers, un seul nom : `texture.name` rend « TX Plant » dans
        /// les deux cas et ne dit rien. C'est le CHEMIN qui tranche.
        ///
        /// On lit aussi `rect` ET `textureRect`, qui ne sont egaux que si le sprite n'est
        /// pas range dans un atlas. Le projet a une SpriteAtlasDatabase ; si elle est
        /// active, `textureRect` designe une zone de l'ATLAS et non de la planche, et lire
        /// la planche avec ce rectangle donne des pixels qui n'ont rien a voir.
        /// </summary>
        public static string PixelsDuSprite()
        {
            var sb = new StringBuilder();

            var racine = GameObject.Find(RACINE);
            if (racine == null) { return "ECHEC : racine " + RACINE + " introuvable."; }

            var aVoir = new System.Collections.Generic.List<Sprite>();
            foreach (var rendu in racine.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (rendu.sprite == null) continue;
                if (rendu.gameObject.name != "Upper" && rendu.gameObject.name != "Shadow") continue;
                if (aVoir.Contains(rendu.sprite)) continue;
                aVoir.Add(rendu.sprite);
                if (aVoir.Count >= 4) break;
            }

            if (aVoir.Count == 0) { return "ECHEC : aucun sprite « Upper » ou « Shadow » trouve."; }

            foreach (var sprite in aVoir)
            {
                Texture2D tex = sprite.texture;

                sb.AppendLine("=== SPRITE « " + sprite.name + " » ===");
                sb.AppendLine("  texture      : " + tex.name + "  " + tex.width + "x" + tex.height);
                sb.AppendLine("  chemin       : " + UnityEditor.AssetDatabase.GetAssetPath(tex));
                sb.AppendLine("  sprite.rect        : " + sprite.rect);
                sb.AppendLine("  sprite.textureRect : " + sprite.textureRect);
                sb.AppendLine("  rect == textureRect ? "
                            + (sprite.rect == sprite.textureRect ? "OUI (pas d'atlas)" : "NON — le sprite est range dans un atlas"));
                sb.AppendLine("  texture lisible : " + tex.isReadable);

                LectureTuiles.Ouvrir(tex);
                tex = sprite.texture;
                if (tex == null || !tex.isReadable)
                {
                    sb.AppendLine("  ECHEC : texture illisible apres ouverture.");
                    LectureTuiles.FermerTout();
                    continue;
                }

                Rect r = sprite.rect;

                // Les pixels du sprite, lus dans la PLANCHE (rect) — la seule zone qui
                // decrit l'art du sprite, quel que soit l'atlas.
                float sr = 0f, sg = 0f, sb2 = 0f;
                int n = 0;
                int x0 = Mathf.RoundToInt(r.x), y0 = Mathf.RoundToInt(r.y);
                int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);

                for (int y = 0; y < h; y += 2)
                    for (int x = 0; x < w; x += 2)
                    {
                        int px = x0 + x, py = y0 + y;
                        if (px < 0 || py < 0 || px >= tex.width || py >= tex.height) continue;

                        Color c = tex.GetPixel(px, py);
                        if (c.a < 0.5f) continue;
                        sr += c.r; sg += c.g; sb2 += c.b; n++;
                    }

                if (n == 0) sb.AppendLine("  moyenne du rect : (que du transparent)");
                else sb.AppendLine("  moyenne du rect : ("
                                 + (sr / n).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ", "
                                 + (sg / n).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ", "
                                 + (sb2 / n).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ")");

                // Le pixel le plus opaque du rect : s'il est violet, l'art l'est.
                int meilleurX = -1, meilleurY = -1;
                float meilleurA = 0f;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int px = x0 + x, py = y0 + y;
                        if (px < 0 || py < 0 || px >= tex.width || py >= tex.height) continue;
                        Color c = tex.GetPixel(px, py);
                        if (c.a > meilleurA) { meilleurA = c.a; meilleurX = px; meilleurY = py; }
                    }

                if (meilleurX >= 0)
                {
                    Color c = tex.GetPixel(meilleurX, meilleurY);
                    sb.AppendLine("  pixel le plus opaque, a (" + meilleurX + ", " + meilleurY + ") : "
                                + "RGBA(" + c.r.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                                + ", " + c.g.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                                + ", " + c.b.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                                + ", " + c.a.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ")");
                }

                LectureTuiles.FermerTout();
            }

            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // L'etat d'import de la planche — la derniere piste
        // ------------------------------------------------------------------

        /// <summary>
        /// L'etat d'import de « TX Plant.png », puis une reimportation forcee.
        ///
        /// Pourquoi cette derniere piste. Quatre captures ont innocente tour a tour le
        /// post-traitement, le shader, le materiau, le renderer, le prefab et le contexte —
        /// y compris un SpriteRenderer neuf, seul au milieu d'une zone d'herbe vide, qui
        /// sort VIOLET. Un sprite vert qui s'affiche violet avec un materiau neutre ne peut
        /// plus rien devoir au rendu : il ne reste que la TEXTURE, telle que la lit le GPU.
        ///
        /// Et c'est la que la sonde precedente s'est trompee sans le dire : elle lisait les
        /// pixels APRES avoir fait passer la texture en lisible et non compressee
        /// (<see cref="LectureTuiles.Ouvrir"/>), donc en lisant une version que le GPU
        /// n'utilise pas. Un ecart entre les deux est exactement le genre de chose qu'une
        /// mesure bien faite doit pouvoir voir — et celle-la le masquait.
        ///
        /// On imprime donc les reglages d'import AVANT de toucher a quoi que ce soit, puis
        /// on force une reimportation, puis on redonne les reglages d'apres. Si l'affichage
        /// redevient vert, c'est que le fichier importe etait corrompu : une reimportation
        /// est alors le correctif, et il est gratuit.
        /// </summary>
        public static string EtatImportPlante()
        {
            var sb = new StringBuilder();

            string chemin = "Assets/Assets Market/Pixel Art Top Down - Basic/Texture/TX Plant.png";
            var tex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(chemin);

            if (tex == null)
            {
                sb.AppendLine("ECHEC : texture introuvable en " + chemin);
                return sb.ToString();
            }

            sb.AppendLine("=== IMPORT DE " + chemin + " ===");
            sb.AppendLine(Reglages(chemin));

            sb.AppendLine();
            sb.AppendLine("--- reimportation forcee ---");
            UnityEditor.AssetDatabase.ImportAsset(chemin, UnityEditor.ImportAssetOptions.ForceUpdate | UnityEditor.ImportAssetOptions.ForceSynchronousImport);

            sb.AppendLine(Reglages(chemin));

            // Un controle qui vaut la peine : la MEME lecture que la sonde precedente,
            // refaite apres la reimportation. Si la moyenne change, c'est que la version
            // affichee et la version lue n'etaient pas la meme image.
            var sprites = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(chemin);
            foreach (var o in sprites)
            {
                var s = o as Sprite;
                if (s == null || s.name != "TX Tree T2 Upper") continue;

                LectureTuiles.Ouvrir(s.texture);
                Texture2D t = s.texture;
                if (t != null && t.isReadable)
                {
                    Rect r = s.rect;
                    float sr = 0f, sg = 0f, sb2 = 0f; int n = 0;
                    for (int y = 0; y < Mathf.RoundToInt(r.height); y += 2)
                        for (int x = 0; x < Mathf.RoundToInt(r.width); x += 2)
                        {
                            Color c = t.GetPixel(Mathf.RoundToInt(r.x) + x, Mathf.RoundToInt(r.y) + y);
                            if (c.a < 0.5f) continue;
                            sr += c.r; sg += c.g; sb2 += c.b; n++;
                        }
                    if (n > 0)
                        sb.AppendLine("  TX Tree T2 Upper, moyenne apres reimport : ("
                                    + (sr / n).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ", "
                                    + (sg / n).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ", "
                                    + (sb2 / n).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ")");
                }
                LectureTuiles.FermerTout();
            }

            return sb.ToString();
        }

        static string Reglages(string chemin)
        {
            var importeur = UnityEditor.AssetImporter.GetAtPath(chemin) as UnityEditor.TextureImporter;
            if (importeur == null) return "  (pas d'importeur de texture)";

            var sb = new StringBuilder();
            sb.AppendLine("  lisible (isReadable)   : " + importeur.isReadable);
            sb.AppendLine("  compression            : " + importeur.textureCompression);
            sb.AppendLine("  sRGB (Color Texture)   : " + importeur.sRGBTexture);
            sb.AppendLine("  alphaIsTransparency    : " + importeur.alphaIsTransparency);
            sb.AppendLine("  mipmaps                : " + importeur.mipmapEnabled);
            sb.AppendLine("  type de texture        : " + importeur.textureType);
            sb.AppendLine("  mode sprite            : " + importeur.spriteImportMode);
            sb.AppendLine("  taille max             : " + importeur.maxTextureSize);
            sb.AppendLine("  filtre                 : " + importeur.filterMode);
            sb.AppendLine("  format plateforme      : " + importeur.GetPlatformTextureSettings("Standalone").format
                        + "   (override=" + importeur.GetPlatformTextureSettings("Standalone").overridden + ")");
            sb.AppendLine("  format WebGL           : " + importeur.GetPlatformTextureSettings("WebGL").format
                        + "   (override=" + importeur.GetPlatformTextureSettings("WebGL").overridden + ")");
            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // QUI est a cet endroit precis ?
        // ------------------------------------------------------------------

        /// <summary>
        /// Liste les objets qui se trouvent REELLEMENT au point demande, avec leur racine,
        /// leur sprite et leur ordre de tri.
        ///
        /// La question a deja ete posee deux fois sur ce projet, et deux fois la reponse a
        /// ete fausse faute de l'avoir posee. Le document raconte : « j'ai d'abord annonce
        /// que les arbres violets etaient un defaut de ma generation ; l'investigation a
        /// prouve que c'etait l'ancien monde, a ~400 unites, que la camera cadrait
        /// encore. » La lecon avait ete notee, et pourtant la meme erreur a failli etre
        /// refaite ici : quatre captures ont cherche une cause dans les arbres sans jamais
        /// verifier que ce qu'on voyait ETAIT les arbres.
        ///
        /// Une capture ne dit pas ce qu'elle montre. Cette sonde le dit : elle prend un
        /// point du monde et rend la liste de ce qui s'y trouve, racine par racine. Si un
        /// objet y figure qui n'appartient pas a la foret generee, il se nommera tout seul.
        /// </summary>
        public static string QuiEstLa(float x, float y)
        {
            var sb = new StringBuilder();
            var point = new Vector2(x, y);

            sb.AppendLine("=== OBJETS PRESENTS EN (" + x + ", " + y + ") ===");
            sb.AppendLine();

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var trouves = 0;

            foreach (var racine in scene.GetRootGameObjects())
                foreach (var rendu in racine.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    Bounds b = rendu.bounds;
                    if (point.x < b.min.x || point.x > b.max.x) continue;
                    if (point.y < b.min.y || point.y > b.max.y) continue;

                    trouves++;
                    if (trouves > 40) continue;

                    sb.AppendLine("  racine « " + racine.name + " »   objet « " + rendu.gameObject.name + " »");
                    sb.AppendLine("      sprite « " + (rendu.sprite == null ? "aucun" : rendu.sprite.name) + " »"
                                + "   texture « " + (rendu.sprite == null || rendu.sprite.texture == null ? "aucune" : rendu.sprite.texture.name) + " »");
                    sb.AppendLine("      chemin texture : " + (rendu.sprite == null || rendu.sprite.texture == null
                                ? "-" : UnityEditor.AssetDatabase.GetAssetPath(rendu.sprite.texture)));
                    sb.AppendLine("      couleur " + rendu.color + "   tri " + rendu.sortingOrder
                                + "   actif " + rendu.gameObject.activeInHierarchy);
                    sb.AppendLine("      bornes " + b.min + " -> " + b.max);
                }

            sb.AppendLine();
            sb.AppendLine("total : " + trouves + " SpriteRenderer(s) couvrant ce point.");

            return sb.ToString();
        }

        /// <summary>Les racines de la scene, avec leur poids — pour reperer une racine oubliee.</summary>
        public static string RacinesDeLaScene()
        {
            var sb = new StringBuilder();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

            sb.AppendLine("=== RACINES DE LA SCENE « " + scene.name + " » ===");

            foreach (var go in scene.GetRootGameObjects())
            {
                var rendus = go.GetComponentsInChildren<SpriteRenderer>(true);
                var enfants = go.GetComponentsInChildren<Transform>(true);

                sb.AppendLine("  « " + go.name + " »   actif=" + go.activeSelf
                            + "   descendants=" + (enfants.Length - 1)
                            + "   SpriteRenderers=" + rendus.Length);
            }

            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // POURQUOI la foret ne se dessine pas
        // ------------------------------------------------------------------

        /// <summary>
        /// La foret existe, est active, et ne s'affiche pas. Pourquoi.
        ///
        /// C'est le troisieme symptome de la meme famille sur ce chantier, et le plus utile
        /// a retenir : « ca ne s'affiche pas » n'est pas une observation, c'est deja une
        /// conclusion. Ce qui est observe, c'est une image ou il n'y a rien — et une image
        /// ou il n'y a rien ressemble exactement a une image ou il n'y a rien d'autre.
        ///
        /// Un objet peut etre present et invisible pour quatre raisons, et elles s'excluent :
        ///   - il est desactive (lui ou un parent) ;
        ///   - son renderer est desactive ;
        ///   - il est sur une couche que la camera ne regarde pas (culling mask) ;
        ///   - il est trie derriere un autre (sorting layer / order).
        ///
        /// Ce rapport les quatre, dans cet ordre, et c'est le premier qui repond qui
        /// explique. On ne cherche pas : on lit.
        /// </summary>
        public static string PourquoiInvisible()
        {
            var sb = new StringBuilder();

            var racine = GameObject.Find(RACINE);
            if (racine == null) return "ECHEC : racine " + RACINE + " introuvable.";

            sb.AppendLine("=== « " + RACINE + " » : " + racine.transform.childCount + " enfants ===");
            sb.AppendLine("  actif (lui)          : " + racine.activeSelf);
            sb.AppendLine("  actif (hierarchie)   : " + racine.activeInHierarchy);
            sb.AppendLine("  couche               : " + racine.layer + " (« " + LayerMask.LayerToName(racine.layer) + " »)");

            // 1) La camera : que regarde-t-elle ?
            var cam = Camera.main;
            if (cam == null)
            {
                sb.AppendLine();
                sb.AppendLine("  CAMERA PRINCIPALE : AUCUNE (Camera.main est nul)");
                sb.AppendLine("  -> rien de ce qui suit ne peut s'afficher, quelle qu'en soit la raison.");
            }
            else
            {
                sb.AppendLine();
                sb.AppendLine("  CAMERA « " + cam.name + " »");
                sb.AppendLine("    cullingMask = " + cam.cullingMask + "  (bit " + racine.layer + " = "
                            + (((cam.cullingMask >> racine.layer) & 1) == 1 ? "REGARDE" : "IGNORE") + ")");
                sb.AppendLine("    orthographique = " + cam.orthographic + "   taille " + cam.orthographicSize);
                sb.AppendLine("    position " + cam.transform.position + "   z near/far " + cam.nearClipPlane + " / " + cam.farClipPlane);
                sb.AppendLine("    position z des arbres : " + (racine.transform.childCount > 0 ? racine.transform.GetChild(0).position.z.ToString() : "-"));
            }

            // 2) Les sorting layers du projet, et celui que les arbres demandent.
            sb.AppendLine();
            sb.AppendLine("  SORTING LAYERS DU PROJET :");

            var ids = new List<int>();
            foreach (var sl in SortingLayer.layers)
            {
                sb.AppendLine("    id " + sl.id + "  « " + sl.name + " »  valeur " + sl.value);
                ids.Add(sl.id);
            }

            if (racine.transform.childCount == 0) return sb.ToString();

            var premier = racine.transform.GetChild(0);
            var rendus = premier.GetComponentsInChildren<SpriteRenderer>(true);

            sb.AppendLine();
            sb.AppendLine("  PREMIER ARBRE « " + premier.name + " » : " + rendus.Length + " SpriteRenderer(s)");

            foreach (var r in rendus)
            {
                bool idConnu = ids.Contains(r.sortingLayerID);
                sb.AppendLine("    - « " + r.gameObject.name + " »");
                sb.AppendLine("        actif hierarchie : " + r.gameObject.activeInHierarchy);
                sb.AppendLine("        renderer.enabled : " + r.enabled);
                sb.AppendLine("        couche objet     : " + r.gameObject.layer + " (« " + LayerMask.LayerToName(r.gameObject.layer) + " »)");

                if (cam != null)
                    sb.AppendLine("        regarde par la camera : "
                                + ((((cam.cullingMask >> r.gameObject.layer) & 1) == 1) ? "OUI" : "NON"));

                sb.AppendLine("        sortingLayer     : « " + r.sortingLayerName + " » (id " + r.sortingLayerID
                            + (idConnu ? ", connu)" : ", INCONNU du projet)"));
                sb.AppendLine("        sortingOrder     : " + r.sortingOrder);
                sb.AppendLine("        materiau         : " + (r.sharedMaterial == null ? "AUCUN" : r.sharedMaterial.name));
                sb.AppendLine("        sprite           : " + (r.sprite == null ? "AUCUN" : r.sprite.name));
                sb.AppendLine("        bounds           : " + r.bounds.min + " -> " + r.bounds.max);
                sb.AppendLine("        visible (renderer.isVisible) : " + r.isVisible);
            }

            return sb.ToString();
        }

        // ------------------------------------------------------------------
        // Les colliders : la carte est-elle jouable ?
        // ------------------------------------------------------------------

        /// <summary>
        /// Compte les colliders sous chaque groupe du niveau.
        ///
        /// La question n'est pas cosmetique : une carte sans collider est une IMAGE. Le
        /// joueur s'y deplace parce que rien ne l'arrete, mais rien ne l'empeche non plus de
        /// traverser les arbres et de sortir de la carte. Le rendu peut etre parfait et le
        /// niveau injouable — ce sont deux chantiers distincts, et celui-ci se verifie en
        /// comptant, pas en regardant.
        ///
        /// On compte par groupe parce que c'est la repartition qui renseigne : si la foret
        /// porte des colliders et pas le camp, c'est le camp qu'il faut reprendre, et le
        /// total seul ne le dirait pas.
        /// </summary>
        public static string CompterColliders()
        {
            var sb = new StringBuilder();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

            sb.AppendLine("=== COLLIDERS PAR RACINE ===");

            foreach (var racine in scene.GetRootGameObjects())
            {
                var colliders = racine.GetComponentsInChildren<Collider2D>(true);
                var rb = racine.GetComponentsInChildren<Rigidbody2D>(true);
                var rendus = racine.GetComponentsInChildren<SpriteRenderer>(true);

                if (colliders.Length == 0 && rendus.Length == 0) continue;

                sb.AppendLine("  « " + racine.name + " »"
                            + "   sprites " + rendus.Length
                            + "   Collider2D " + colliders.Length
                            + "   Rigidbody2D " + rb.Length);

                // Le detail des types, mais seulement s'il y en a : « 0 collider » se lit
                // dans la ligne du dessus, inutile d'en dire plus.
                if (colliders.Length > 0)
                {
                    var types = new Dictionary<string, int>();
                    foreach (var c in colliders)
                    {
                        string n = c.GetType().Name;
                        types[n] = types.TryGetValue(n, out int v) ? v + 1 : 1;
                    }

                    sb.Append("      ");
                    foreach (var kv in types) sb.Append(kv.Key + " x" + kv.Value + "   ");
                    sb.AppendLine();
                }
            }

            // Etat du sol : c'est lui qui portera le joueur s'il porte un collider.
            sb.AppendLine();
            sb.AppendLine("=== TILEMAPS ===");

            foreach (var tm in Object.FindObjectsByType<UnityEngine.Tilemaps.Tilemap>(FindObjectsInactive.Include))
                sb.AppendLine("  « " + tm.name + " »   couche de tri « " + tm.GetComponent<Renderer>()?.sortingLayerName
                            + " »   Collider2D : " + (tm.GetComponent<Collider2D>() == null ? "AUCUN" : tm.GetComponent<Collider2D>().GetType().Name)
                            + "   Rigidbody2D : " + (tm.GetComponent<Rigidbody2D>() == null ? "AUCUN" : tm.GetComponent<Rigidbody2D>().bodyType.ToString()));

            return sb.ToString();
        }

        /// <summary>
        /// La couleur d'un materiau, quelle que soit la propriete qu'il utilise. Un shader
        /// Sprite standard prend `_Color` ; un shader custom peut n'avoir que `color`, ou
        /// rien du tout. On teste les deux plutot que d'en supposer une.
        /// </summary>
        static string CouleurDuMateriau(Material m)
        {
            string resultat = "";

            if (m.HasProperty("_Color")) resultat += "_Color=" + m.GetColor("_Color") + "  ";
            if (m.HasProperty("_RendererColor")) resultat += "_RendererColor=" + m.GetColor("_RendererColor") + "  ";
            if (m.HasProperty("_TintColor")) resultat += "_TintColor=" + m.GetColor("_TintColor") + "  ";
            if (m.HasProperty("_TintAmount")) resultat += "_TintAmount=" + m.GetFloat("_TintAmount") + "  ";

            return resultat.Length == 0 ? "(aucune propriete de couleur connue)" : resultat;
        }

        static string Proprietes(Material m)
        {
            var sb = new StringBuilder();

            if (m.shader == null) return "(shader absent)";

            int n = m.shader.GetPropertyCount();
            for (int i = 0; i < n; i++)
            {
                string nom = m.shader.GetPropertyName(i);
                var type = m.shader.GetPropertyType(i);

                if (type == UnityEngine.Rendering.ShaderPropertyType.Color)
                    sb.Append(nom + "=" + m.GetColor(nom) + " ");
                else if (type == UnityEngine.Rendering.ShaderPropertyType.Float
                      || type == UnityEngine.Rendering.ShaderPropertyType.Range)
                    sb.Append(nom + "=" + m.GetFloat(nom).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " ");
            }

            string r = sb.ToString();
            return r.Length == 0 ? "(que des textures)" : r;
        }

        /// <summary>
        /// La couleur MOYENNE d'une texture, lue sur ses pixels opaques seulement.
        ///
        /// Sans l'exclusion des pixels transparents, la moyenne est tiree vers le noir par
        /// tout le vide du sprite, et elle ne dit plus rien. C'est le genre de detail qui
        /// fait lire « la texture est sombre » la ou elle est claire.
        /// </summary>
        static string CouleurMoyenne(Texture2D tex)
        {
            LectureTuiles.Ouvrir(tex);
            if (!tex.isReadable)
            {
                LectureTuiles.FermerTout();
                return "(texture non lisible)";
            }

            float r = 0f, v = 0f, b = 0f;
            int n = 0;

            for (int y = 0; y < tex.height; y += 2)
                for (int x = 0; x < tex.width; x += 2)
                {
                    Color c = tex.GetPixel(x, y);
                    if (c.a < 0.5f) continue;
                    r += c.r; v += c.g; b += c.b; n++;
                }

            LectureTuiles.FermerTout();

            if (n == 0) return "(que du transparent)";
            return "(" + (r / n).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                 + ", " + (v / n).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                 + ", " + (b / n).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ")";
        }
    }
}
