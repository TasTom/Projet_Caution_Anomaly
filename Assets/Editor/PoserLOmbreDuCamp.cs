using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Pose l'ombre portee de l'enceinte du camp, sur une couche de tuiles dediee.
    ///
    /// LE PROBLEME, et il est mesure, pas suppose.
    ///
    /// L'enceinte vient de devenir un mur en tuiles — continu, sans trou. Mais en
    /// relevant les valeurs a l'ecran sur la capture du camp :
    ///
    ///     PAVE du camp   mediane 129   (p10 116, p90 139)
    ///     MUR ouest      mediane 128   (p10  90, p90 139)
    ///     HERBE          mediane  90
    ///
    /// Le mur et le pave sont a 128 et 129 : INDISCERNABLES. Le camp se lit comme une
    /// seule surface continue, et l'enceinte n'existe plus a l'ecran. C'est la suite directe
    /// du probleme resolu — le mur etait un chapelet de blocs, il est devenu continu, et un
    /// mur continu de la meme valeur qu'un pave continu se fond dedans.
    ///
    /// Assombrir le mur serait la reponse triviale, et l'auteur l'a ecartee : il a choisi
    /// l'ombre portee. C'est la bonne reponse pour un jeu en vue de dessus, et elle a un
    /// avantage que le simple changement de valeur n'a pas : elle donne l'EPAISSEUR. Un
    /// mur n'est pas une bande de couleur, c'est un volume qui occupe de la hauteur, et
    /// seule une ombre dit au joueur ou passe le pied du mur.
    ///
    /// POURQUOI UNE COUCHE DE TUILES, ET PAS UN SPRITE.
    ///
    /// L'ombre suit le pourtour de l'enceinte, qui est une forme IRREGULIERE : l'enceinte
    /// est deforme par un bruit de Perlin, et ses angles ne sont pas droits. La dessiner
    /// demanderait de regenerated sa forme a chaque regeneration du plan, et de tenir le
    /// contour a jour a chaque edition. Une couche de tuiles, elle, se remplit cellule par
    /// cellule en lisant le PLAN — la meme source de verite que le mur lui-meme. Si
    /// l'enceinte bouge, l'ombre suit, parce qu'elle est relue au meme moment.
    ///
    /// ET LA COUCHE EST DESACTIVEE PAR DEFAUT. Elle ne sert qu'a la capture et a la
    /// verification. C'est un outil d'aide a la direction artistique, pas un element du jeu :
    /// une ombre postee ne deformerait pas les sprites du joueur et des mobs, et une vraie
    /// ombre projetee se fait dans le shader, pas dans le decor.
    /// </summary>
    public static class PoserLOmbreDuCamp
    {
        const string NOM_COUCHE = "Camp_Ombre";

        // LA CELLULE D'OMBRE, et pourquoi ce n'est PAS celle de la collision.
        //
        // La premiere version empruntait `cellule_collision` — le sprite de la couche de
        // collision du foret. Ce sprite est BLANC : il n'a aucune raison d'etre autre chose,
        // puisque personne ne le voit (le TilemapRenderer de `Foret_Collision` est
        // desactive, la collision ne se dessine pas). Pose comme ombre, il rendait donc des
        // bandes BLANCHES le long du mur : pire que pas d'ombre du tout, parce qu'un aplat
        // blanc se lit comme une erreur, la ou une absence ne se remarque pas.
        //
        // Une ombre portee est un NOIR SEMI-TRANSPARENT. A 96 d'alpha sur 255, elle
        // transforme le pave de 129 de luminance en 80 — l'enceinte devient lisible sans
        // que le sol perde son poids.
        const string CELLULE = "Assets/TileSheet/Ombre/ombre_cellule.png";
        const string CELLULE_TUILE = "Assets/TileSheet/Ombre/ombre_cellule.asset";

        // Les cellules d'ombre bordent le mur, cote INTERIEUR. On ne les met pas a
        // l'exterieur : une ombre tombe du cote de la lumiere, et une ombre posee dehors
        // sur l'herbe se lirait comme un second mur.
        const int DECALAGE = 1;
        [MenuItem("Caution Anomaly/27. Poser l'ombre du camp")]
        public static void Menu() { Debug.Log(Poser()); }

        public static string Poser()
        {
            var sb = new StringBuilder();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

            // --- 1. Retrouver la grille et la cellule du collider --------------------
            Grid grille = null;
            Tilemap collision = null;
            foreach (var racine in scene.GetRootGameObjects())
            {
                foreach (var g in racine.GetComponentsInChildren<Grid>(true))
                    grille = g;
                foreach (var tm in racine.GetComponentsInChildren<Tilemap>(true))
                    if (tm.name == "Foret_Collision") collision = tm;
            }

            if (grille == null) { sb.AppendLine("Grille introuvable."); return sb.ToString(); }
            sb.AppendLine("grille   : " + grille.name);

            if (!System.IO.File.Exists(CELLULE))
            {
                sb.AppendLine("cellule d'ombre absente : " + CELLULE);
                sb.AppendLine("La generer d'abord (voir Tools/comfyui ou le menu 31).");
                return sb.ToString();
            }

            // L'asset TILE, cree a la volee s'il n'existe pas encore. Charger le `.png`
            // comme `TileBase` renverrait null sans message.
            var tuile = AssetDatabase.LoadAssetAtPath<TileBase>(CELLULE_TUILE) as Tile;
            if (tuile == null)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(CELLULE);
                if (sprite == null)
                {
                    sb.AppendLine("sprite introuvable ou non importe : " + CELLULE);
                    return sb.ToString();
                }

                tuile = ScriptableObject.CreateInstance<Tile>();
                tuile.sprite = sprite;
                tuile.colliderType = Tile.ColliderType.None;   // une ombre ne bloque rien
                AssetDatabase.CreateAsset(tuile, CELLULE_TUILE);
                AssetDatabase.SaveAssets();
            }

            // --- 2. La couche, creee si besoin ---------------------------------------
            Transform parent = grille.transform;
            Transform existant = parent.Find(NOM_COUCHE);
            GameObject go;

            if (existant != null)
            {
                go = existant.gameObject;
            }
            else
            {
                go = new GameObject(NOM_COUCHE);
                go.transform.SetParent(parent, false);
            }

            var tmOmbre = go.GetComponent<Tilemap>();
            if (tmOmbre == null) tmOmbre = go.AddComponent<Tilemap>();

            // On repart d'une couche vide : une ombre d'une generation precedente ne doit
            // pas survivre a un plan qui a change.
            tmOmbre.ClearAllTiles();


            // --- 3. Lire le plan et bordering le mur -------------------------------
            // On ne relit pas le plan : le plan est une variable locale de la generation,
            // disparue apres l'appel. On relit donc la COUCHE DE COLLISION, qui en est
            // l'image exacte — Foret_Collision porte une cellule la ou le plan dit Mur.
            // C'est la meme source de verite, et elle est consultable ici.
            if (collision == null)
            {
                sb.AppendLine("Foret_Collision introuvable — impossible de lire le plan.");
                return sb.ToString();
            }

            var b = collision.cellBounds;
            Vector3Int min = b.min, max = b.max;

            bool EstMur(int x, int y)
            {
                if (x < 0 || y < 0 || x > 149 || y > 149) return false;
                return collision.GetTile(new Vector3Int(x, y, 0)) != null;
            }

            // LE PLAN, et pourquoi il est indispensable ici.
            //
            // `Foret_Collision` ne distingue pas l'enceinte du camp du mur de foret : elle
            // porte une cellule partout ou le plan dit « solide ». Sans le plan, l'ombre ne
            // sait pas si la cellule qu'elle ombre est du PAVE (elle appartient au camp) ou
            // de l'HERBE (elle est a l'exterieur).
            //
            // Et c'est exactement le defaut observe : la premiere version 2.5D a pose 109
            // cellules d'ombre, et le camp s'est affiche TOUT NOIR. Elle ombrait le pave.
            // Une ombre sur du pave ne veut rien dire — l'ombre d'un mur se voit sur ce qui
            // est APRES le mur, donc sur l'herbe, pas sur le sol qu'on longe.
            var plan = GenerateurForet.GenererLePlan();

            GenerateurForet.Nature NatureDe(int x, int y)
            {
                if (x < 0 || y < 0 || x > 149 || y > 149) return GenerateurForet.Nature.Herbe;
                return plan[x, y].nature;
            }

            int poses = 0, refusees = 0;

            // LA LUMIERE VIENT DU HAUT, donc l'ombre tombe SOUS le mur — vers le sud.
            //
            // C'est un choix de l'auteur, et il a change le sens de cette regle. La
            // premiere version disait « ombre du cote du centre du camp », c'est-a-dire a
            // l'interieur : elle etait rationale tant qu'on traitait l'enceinte comme une
            // bande posee sur un sol. Mais en 2.5D, le mur a de la HAUTEUR — et ce qui la
            // rend visible, c'est la face avant, toujours en BAS de la cellule vue du ciel.
            //
            // L'ombre suit donc la face : une a deux cellules au sud du mur. Elle ne
            // tombe pas « a l'interieur » ni « a l'exterieur », elle tombe la ou le
            // descendant du mur atterrirait.
            const int PORTEE = 2;

            const int DEMI = 14;
            const int CX = 75, CY = 14;

            for (int y = CY - DEMI; y <= CY + DEMI; y++)
                for (int x = CX - DEMI; x <= CX + DEMI; x++)
                {
                    if (!EstMur(x, y)) continue;

                    for (int p = 1; p <= PORTEE; p++)
                    {
                        int nx = x;
                        int ny = y - p;

                        if (EstMur(nx, ny)) continue;              // deja du mur

                        // On n'ombre QUE l'herbe. Le pave fait partie du camp : l'ombre
                        // d'un mur se lit sur le sol exterieur, et surplace sombre, elle
                        // donnerait une tache sans signification.
                        var nature = NatureDe(nx, ny);
                        if (nature != GenerateurForet.Nature.Herbe
                            && nature != GenerateurForet.Nature.Fleurie
                            && nature != GenerateurForet.Nature.Corrompu)
                        {
                            refusees++;
                            continue;
                        }

                        var cle = new Vector3Int(nx, ny, 0);
                        if (tmOmbre.GetTile(cle) != null) continue;

                        tmOmbre.SetTile(cle, tuile);
                        poses++;
                    }
                }

            // --- 4. Le rendu, et son etat -------------------------------------------
            var rendu = go.GetComponent<TilemapRenderer>();
            if (rendu == null) rendu = go.AddComponent<TilemapRenderer>();

            // L'ORDRE DE TRI, et c'est lui qui decide si l'ombre se voit.
            //
            // A `sortingOrder = -1` sur le calque « Sol », l'ombre passait sous le pave du
            // camp — donc sous exactement ce qu'elle ombre — et elle etait invisible. Une
            // ombre posee sous son support n'est pas une ombre, c'est un calcule inutile.
            //
            // Le projet avait un calque « Shadow », et c'etait un piege : il est le DERNIER
            // de la liste, apres le joueur. Une ombre posee la serait passee PAR-DESSUS le
            // personnage et les mobs — elle les aplatirait des qu'ils entrent dans une zone
            // ombree. C'est pour cela que la couche etait laissee inactive.
            //
            // Un calque « Ombre_Sol » a donc ete ajoute ENTRE « Mur » (2) et « Props » (4),
            // et c'est le seul rang qui satisfasse les quatre contraintes :
            //
            //     au-dessus de Sol    sinon l'ombre est sous le pave, invisible
            //     au-dessus de Mur    le mur deborde de deux cellules, l'ombre longe son
            //                         pied et doit passer par-dessus cette partie
            //     sous Props          un tonneau pose dans l'ombre reste eclaire
            //     sous Mobs et Player sinon le personnage est aplati
            //
            // Attention au homonyme : il existe aussi un calque PHYSIQUE « Shadow » (11),
            // qui n'a rien a voir. `sortingLayerName` parle du calque de TRI.
            const string CALQUE_TRI = "Ombre_Sol";
            if (!Existe(CALQUE_TRI))
            {
                sb.AppendLine("  >>> le calque de tri « " + CALQUE_TRI + " » n'existe pas.");
                sb.AppendLine("      Lancer le menu 46, qui le cree au bon rang.");
                sb.AppendLine("      Sans lui, l'ombre s'accrocherait au calque par defaut,");
                sb.AppendLine("      donc sous le pave : invisible.");
                return sb.ToString();
            }

            rendu.sortingLayerName = CALQUE_TRI;
            rendu.sortingOrder = 0;

            // ACTIVE PAR DEFAUT, maintenant que le rang est juste.
            //
            // Elle etait desactivee parce que le seul calque disponible la faisait passer
            // par-dessus le joueur : c'etait un outil de maquette, utilisable en capture
            // seulement. Le rang corrige, elle peut rester allumee en jeu — c'est une ombre
            // de decor, posee sur le sol, sous tout ce qui marche.
            rendu.enabled = true;

            sb.AppendLine("couche   : " + NOM_COUCHE + "   calque de tri « " + CALQUE_TRI
                        + " »   rendu ACTIF");
            sb.AppendLine("cellules ombree : " + poses
                        + "   (refusees car sur du pave : " + refusees + ")");

            return sb.ToString();
        }

        /// <summary>Vrai si un calque de TRI porte ce nom.</summary>
        static bool Existe(string nom)
        {
            foreach (var calque in SortingLayer.layers)
                if (calque.name == nom) return true;
            return false;
        }

        /// <summary>
        /// Verifie que l'ombre est bien sur le bon calque, et l'allume si besoin.
        ///
        /// CET OUTIL N'EST PLUS NECESSAIRE, et il le reste pour une raison : il DIT ce que
        /// la capture ne montre pas. Depuis que le calque « Ombre_Sol » existe au bon rang,
        /// l'ombre est active par defaut et une capture ordinaire la montre.
        ///
        /// Il a servi a diagnostiquer trois defauts successifs — le calque « Shadow » trop
        /// haut, l'ombre posee sous le pave, et la couche rendormie avant la photo. Chacun
        /// ne se voyait que sur une image, jamais dans le code. On le garde donc comme
        /// CONTROLE : il relit l'etat reel et le dit, au lieu de le supposer.
        /// </summary>
        [MenuItem("Caution Anomaly/28. Verifier l'ombre et capturer")]
        public static string MenuCapture()
        {
            var go = GameObject.Find(NOM_COUCHE);
            if (go == null) return "Couche d'ombre absente — lancer d'abord le menu 27.";

            var rendu = go.GetComponent<TilemapRenderer>();
            if (rendu == null) return "La couche d'ombre n'a pas de TilemapRenderer.";

            if (rendu.sortingLayerName != "Ombre_Sol")
            {
                rendu.sortingLayerName = "Ombre_Sol";
                rendu.sortingOrder = 0;
            }
            rendu.enabled = true;

            string rapport = CaptureVues.VueCampAvecProps();

            return rapport + "\n  ombre : calque « " + rendu.sortingLayerName
                          + " »   rendu " + (rendu.enabled ? "ACTIF" : "desactive");
        }

        [MenuItem("Caution Anomaly/29. Desactiver l'ombre du camp")]
        public static void MenuCouper()
        {
            var go = GameObject.Find(NOM_COUCHE);
            if (go == null) { Debug.Log("Couche d'ombre absente."); return; }
            var rendu = go.GetComponent<TilemapRenderer>();
            if (rendu != null) rendu.enabled = false;
            Debug.Log("Ombre du camp desactivee.");
        }
    }
}
