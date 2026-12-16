using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Construit la scene « Village », la premiere scene apres le tuto.
    ///
    /// <para>Le village est a (75, 144) sur la carte de 150 x 150 — donc au bord NORD,
    /// ou la carte s'arrete. Il n'a jamais ete construit : `SonderCeQuiEntoureLeCamp`
    /// mesure 0 GameObject, et aucun Menu ne le posait. Cette scene le cree.</para>
    ///
    /// <para><b>LE PROBLEME DE TAILLE, et il commande tout le reste.</b> La carte
    /// fait 150 lignes, et le village occupe les lignes 137 a 149 — les treize
    /// dernieres. Une scene qui reproduirait la carte entiere ferait 38,6 Mo comme
    /// `Tuto.unity`, pour un lieu de 13 lignes. On ne recopie donc pas le monde : on
    /// construit un LIEU, dimensionne pour lui.</para>
    ///
    /// <para>On ne pose que ce qui existe deja comme outil : la grille, la tilemap de
    /// sol, l'herbe, le pave, la cloture, et les memes prefabs que le camp. Rien
    /// n'est invente — c'est une regle du projet : on reutilise `PoseDesBords` et
    /// `GenerateurForet` plutot que d'ecrire un second generateur.</para>
    /// </summary>
    public static class PoserLeVillage
    {
        /// <summary>
        /// Le village est a (75, 144) sur la carte — les MEMES ancres que le plan.
        ///
        /// <para>On ne les redonne pas ici : le village s'est d'abord construit sur
        /// 75,144 recopie a la main, et le generateur les derivait de `TAILLE` — donc
        /// les recopier pouvait desaccorder les deux sans qu'aucune des deux
        /// copies ne soit fausse. Elles viennent des constantes du plan, et c'est
        /// la seule facon que les deux ne puissent pas diverger.</para>
        /// </summary>
        const int VX = GenerateurForet.VILLAGE_X;
        const int VY = GenerateurForet.VILLAGE_Y;

        /// <summary>
        /// Taille du plan, pour la signature de `PoseDesBords.ChoisirTuile`.
        /// C'est celle de la carte, et c'est VOLONTAIRE : le village n'a pas sa
        /// propre carte, il occupe une fenetre de celle-la. Reutiliser la grille
        /// evite d'ecrire une seconde methode de choix de tuile — donc d'avoir deux
        /// reponses possibles a « quelle tuile va ici ».
        /// </summary>
        const int TAILLE = GenerateurForet.TAILLE;

        /// <summary>
        /// Rayon MOYEN du village, en cellules.
        ///
        /// <para><b>30 depuis le 2026-09-29.</b> C'etait 15 — un hameau de 31 x 31,
        /// avec deux rangs de maisons et une place. L'auteur l'a juge « trop petit,
        /// decor insuffisant », et le diagnostic etait juste : huit maisons sur une
        /// place de 22 cellules, ca donne un village qu'on traverse en trois pas.</para>
        ///
        /// <para><b>Ce n'est PLUS un rayon, c'est une moyenne.</b> Le village
        /// etait un DISQUE PARFAIT : la capture montrait un cercle net, des maisons
        /// sur trois anneaux concentriques, et 325 px de haut sur 1280 de large. Un
        /// cercle est une figure de geomietrie, pas un village — c'est la critique
        /// de l'auteur, et elle etait exacte.</para>
        ///
        /// <para>La forme vient maintenant de `RayonEn(x, y)` : le bruit de
        /// Perlin, plus deux lobes. Le village a donc des redents, des etirements, des
        /// encoches. Il est plus large que haut, comme un village.</para>
        /// </summary>
        const int DEMI = 30;

        /// <summary>
        /// L'amplitude du bruit, en cellules. C'est ce qui casse le cercle.
        ///
        /// <para><b>2,5 depuis le 2026-09-29.</b> C'etait 6, et le village en
        /// deux morceaux : mesure, 23 % du pave en composantes isolees, et une cloture
        /// qui traversait le village en diagonale. Sur un rayon de 30, une amplitude
        /// de 12 represente 40 % — et un contour ne peut pas avoir des encoches plus
        /// profondes que la moitie de son rayon sans se separer de lui-meme.</para>
        ///
        /// <para>La regle, donc : le bruit ne depasse jamais R/6. Ici 5 sur 30, c'est
        /// 1/6. Assez pour que la forme cesse d'etre un cercle, pas assez pour ouvrir
        /// une breche.</para>
        /// </summary>
        const float BORD_IRREGULIER = 2.5f;

        /// <summary>
        /// L'ecrasement vertical. Un village est plus large que haut, et un disque
        /// ne l'est pas. A 0,72, le bourg fait 60 cellules de large sur 43 de haut.
        /// </summary>
        const float Ecrasement = 0.72f;

        /// <summary>
        /// Le rayon du village DANS LA DIRECTION DONNEE, en cellules.
        ///
        /// <para><b>C'est la fonction qui casse le geometrique.</b> Un disque n'a
        /// qu'un rayon ; un village en a autant que de directions. Trois termes
        /// s'additionnent, et chacun corrige un defaut du precedent :</para>
        ///
        /// <para><b>1. L'ECRASEMENT.</b> Un village est plus large que haut, parce
        /// qu'il s'etire le long d'une route ou d'une riviere. On divise la distance
        /// verticale par 0,72 avant de comparer — sans cela, le village ferait 60
        /// cellules dans tous les sens, et c'est cette egalite qui se lit comme une
        /// geometrie.</para>
        ///
        /// <para><b>2. LE BRUIT DE PERLIN.</b> C'est la meme technique que les
        /// facades du camp (`DeformationDeFacade`) : un decalage ecrit en dur
        /// donnerait un motif, un bruit donne des redents sans patron. La
        /// frequence est basse — 0,055, contre 0,19 pour les facades — parce qu'une
        /// facade fait 30 cellules de long et un village 60 : a la frequence du
        /// camp, le bruit ferait du bruit de pixellation, pas du contour.</para>
        ///
        /// <para><b>3. LE LOBE.</b> Un etirement dans UNE direction. Il casse ce
        /// que le bruit seul ne casse pas : un bruit est symetrique en moyenne, donc
        /// un village reste grossierement rond. Un lobe l'allonge, ce qu'a un village
        /// construit le long d'un chemin.</para>
        ///
        /// <para><b>LE PIEGE DES DEUX FORMULES, et il a coupe le village en deux.</b>
        /// Il y avait deux facons de demander « quel est le rayon ici » :
        /// `RayonEn(angle, x, y)`, qui prend un angle, et `RayonEn(x, y)`, qui le
        /// deduit de la cellule. Elles ne donnaient PAS le meme resultat : les lobes
        /// lisaient l'angle fourni, le bruit lisait la direction de la cellule. Deux
        /// appels au meme endroit donnaient donc deux rayons differents, et la
        /// diffusion s'arretait sur la couture entre les deux — un village coupe en
        /// deux quartiers, avec la cloture qui traversait la fente.</para>
        ///
        /// <para>Il n'y a plus qu'UNE formule. Elle prend la cellule, elle en deduit
        /// l'angle, et bruit comme lobes lisent ce meme angle. Une seule source de
        /// verite : c'est la seule facon que deux appels concordent.</para>
        /// </summary>
        public static float RayonEn(int x, int y)
        {
            float dx = x - VX;
            float dy = (y - VY) / Ecrasement;

            float r = Mathf.Sqrt(dx * dx + dy * dy);
            if (r < 0.001f) return DEMI;

            float ux = dx / r, uy = dy / r;
            float angle = Mathf.Atan2(uy, ux);

            // LE BRUIT, ET POURQUOI IL EST INDEXE SUR UNE ECHELLE, PAS SUR LA DIRECTION.
            //
            // Premiere version : `PerlinNoise(ux * 1,7, uy * 1,7)` avec ux, uy les
            // vecteurs UNITAIRES. C'est ce qui produisait le LOSANGE de la capture —
            // une figure a quatre aretes vives, 348 px de large au milieu et 10 px en
            // haut comme en bas. La raison est geometrique : sur un quart de tour, le
            // point (ux, uy) parcourt un ARC DE CERCLE de rayon 1, et PerlinNoise est
            // a gradient continu. Un arc de rayon 1 couvert d'un bruit de basse
            // frequence donne des paliers — la fonction varie lentement quand le rayon
            // 1 se deforme, et le contour herite la facette.
            //
            // Il faut indexer le bruit sur une echelle ou le point PARCOURS la
            // surface. On multiplie par le rayon du village, pas par 1.
            float echelle = DEMI * 0.35f;
            float p = Mathf.PerlinNoise(ux * echelle + 11.3f, uy * echelle + 4.7f) - 0.5f;

            // ET SURTOUT : DEUX OCTAVES. Un seul octave reste un degrade simple — un
            // lobe, puis un lobe oppose. Deux se cassent mutuellement : le premier
            // donne la forme large, le second les redents que le premier n'a pas.
            float p2 = Mathf.PerlinNoise(ux * echelle * 2.7f + 3.1f,
                                         uy * echelle * 2.7f + 8.9f) - 0.5f;

            float bruit = (p * 0.75f + p2 * 0.25f) * BORD_IRREGULIER * 2f;

            // LE LOBE, et il est FAIBLE. Cinq cellules donnaient un village de rayon
            // 20 a 40 : trop, et c'etait une forme de fuseau. Trois suffit.
            float lobe = Mathf.Cos(angle - 0.6f) * 3f;

            return DEMI + bruit + lobe;
        }

        const string NOM_TILEMAP = "Tilemap";
        const string NOM_CLO = "Village_Cloture";
        const string NOM_MAISON = "Village_Maisons";
        const string NOM_DECOR = "Village_Decor";

        /// <summary>La graine, pour que le village soit le meme a chaque execution.</summary>
        const int GRAINE = 20482;

        /// <summary>
        /// Mesure l'etendue du rayon sur 360 degres.
        ///
        /// <para><b>Pourquoi une mesure, et pas un calcul sur le papier.</b> La
        /// formule est une somme de trois termes, et rien ne dit a l'oeil qu'elle
        /// donne un village et pas quatre quartiers separes. La premiere version
        /// brisait a lobes de 5 et 4, plus un bruit de 12, et le resultat etait un
        /// village coupe en quatre par des diagonales d'herbe : la forme etait
        /// irreguliere, mais elle n'etait plus continuee.</para>
        ///
        /// <para>Ce qu'il faut controler n'est pas « la forme est-elle jolie » : c'est
        /// l'ETENDUE — de combien le rayon varie-t-il. Trop peu, le village reste un
        /// disque ; trop, il se creuse et se decoupe en quartiers.</para>
        /// </summary>
        public static string RapportDeForme()
        {
            // ON MESURE SUR LE POURTOUR, pas au centre.
            //
            // Premier defaut de cette mesure : elle appelait `RayonEn(a, VX, VY)`, ou
            // la distance est nulle — donc la fonction renvoie `DEMI` par son cas de
            // garde, et le resultat etait « etendue 0 » quel que soit le village. Une
            // mesure qui renvoie toujours la meme valeur ne mesure rien ; c'est le
            // meme piege que la colonne tombee dans la porte.
            //
            // On part donc d'un point a 30 unites du centre, et on suit le rayon.
            float min = 9999f, max = 0f;
            for (int a = 0; a < 360; a += 2)
            {
                float rad = a * Mathf.Deg2Rad;
                int px = VX + Mathf.RoundToInt(Mathf.Cos(rad) * DEMI);
                int py = VY + Mathf.RoundToInt(Mathf.Sin(rad) * DEMI / Ecrasement);
                float rn = RayonEn(px, py);
                if (rn < min) min = rn;
                if (rn > max) max = rn;
            }

            var sb = new StringBuilder();
            sb.AppendLine("=== LA FORME DU VILLAGE ===");
            sb.AppendLine();
            sb.AppendLine($"  rayon min  : {min:0.0}");
            sb.AppendLine($"  rayon max  : {max:0.0}");
            sb.AppendLine($"  etendue    : {max - min:0.0} cellules");
            sb.AppendLine();
            if (max - min < 4f)
                sb.AppendLine("  >>> trop peu : le village reste un disque.");
            else if (max - min > 16f)
                sb.AppendLine("  >>> trop : le village se creuse et se coupe en quartiers.");
            else
                sb.AppendLine("  L'etendue est saine — irregulier SANS se decouper.");
            return sb.ToString();
        }

        public static string Poser()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== VILLAGE — CONSTRUCTION ===");
            sb.AppendLine();

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            sb.AppendLine($"scene active : {scene.name}   ({scene.path})");
            sb.AppendLine();

            // --- 0. On purge, puis on refuse de batir dans la mauvaise scene -----
            if (scene.name != "Village")
            {
                sb.AppendLine("  >>> la scene active n'est pas « Village ».");
                sb.AppendLine("      Construire ici contaminerait le tuto. Ouvrir d'abord");
                sb.AppendLine("      Assets/Scenes/Village.unity, puis relancer.");
                return sb.ToString();
            }

            // LE MEME DEFAUT, POUR LA GRILLE, LA CAMERA ET LES MAISONS.
            //
            // `GameObject.Find` retrouve le PREMIER objet de ce nom, pas le bon.
            // Si une construction anterieure a laisse une seconde camera — cas
            // rencontre : une capture en laisse une derriere elle — la nouvelle
            // s'empile et l'ancienne continue de cadrer.
            //
            // La purge porte sur les DEUX familles de maisons : les anciennes
            // `Maison_Nord_1` posees en SPRITE, et les nouvelles `Village_Maisons` en
            // TUILES. C'etait la une accumulation invisible — mesure : `Maison_Nord_1`
            // etait presente TROIS fois dans la scene, dont deux hors de la racine, et
            // la capture montrait sept maisons par rang la ou il n'y en avait que
            // quatre. Un objet reconstruit doit repartir de zero, ou la scene n'est
            // plus un etat mais un empilement.
            foreach (var racine in scene.GetRootGameObjects())
            {
                for (int i = racine.transform.childCount - 1; i >= 0; i--)
                {
                    var c = racine.transform.GetChild(i);
                    if (c.name == NOM_TILEMAP || c.name == NOM_CLO
                        || c.name == NOM_MAISON || c.name == NOM_DECOR
                        || c.name == "Main Camera" || c.name.StartsWith("Maison_"))
                        Object.DestroyImmediate(c.gameObject);
                }
                if (racine.name == "Main Camera"
                    || racine.name == NOM_MAISON || racine.name == NOM_DECOR
                    || racine.name.StartsWith("Maison_"))
                    Object.DestroyImmediate(racine);
            }

            var rng = new System.Random(GRAINE);

            // --- 1. la grille ----------------------------------------------------
            // Une cellule = 1 unite. C'est le contrat du projet : PPU 32, et toutes
            // les tuiles sont dimensionnees la-dessus.
            var grille = GameObject.Find("Grid");
            if (grille == null) grille = new GameObject("Grid");
            var grid = grille.GetComponent<Grid>();
            if (grid == null) grid = grille.AddComponent<Grid>();
            grid.cellSize = new Vector3(1f, 1f, 0f);

            // LA GRILLE EST RAMENEE A L'ORIGINE, comme dans le tuto. Sans cela, le
            // village se poserait en (75, 144) sur une grille elle-meme decalee, et
            // le decor serait a 75 unites de l'origine alors qu'il devrait etre
            // au centre. C'est le meme centrage que `PoserLaForet` applique.
            grille.transform.position = Vector3.zero;
            sb.AppendLine($"grille : {grille.name}   cellule {grid.cellSize.x} x {grid.cellSize.y}");
            sb.AppendLine($"         position {grille.transform.position}   (ramenee a l'origine)");
            sb.AppendLine();

            // --- 2. la camera ----------------------------------------------------
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            cam.orthographic = true;
            cam.orthographicSize = 16f;      // 32 unites de haut, comme le tuto
            cam.transform.position = new Vector3(VX, VY, -10f);
            cam.transform.rotation = Quaternion.identity;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(18, 16, 24, 255);
            cam.cullingMask = -1;
            cam.transform.SetParent(grille.transform, true);
            sb.AppendLine($"camera : orthographique   taille {cam.orthographicSize * 2f} unites");
            sb.AppendLine($"         position ({VX}, {VY})   fond {cam.backgroundColor}");
            sb.AppendLine();

            // --- 3. la tilemap de sol --------------------------------------------
            var tmGo = new GameObject(NOM_TILEMAP);
            tmGo.transform.SetParent(grille.transform, false);
            var tm = tmGo.AddComponent<Tilemap>();
            tm.tileAnchor = new Vector3(0.5f, 0f, 0f);
            var rendu = tmGo.AddComponent<TilemapRenderer>();

            bool calqueSol = false;
            foreach (var c in SortingLayer.layers) if (c.name == "Sol") calqueSol = true;
            if (calqueSol) rendu.sortingLayerName = "Sol";
            rendu.sortingOrder = 0;
            sb.AppendLine($"calque de sol « Sol » : {(calqueSol ? "trouve" : "ABSENT — calque par defaut")}");
            sb.AppendLine();

            // --- 4. le plan du village, puis le sol ------------------------------
            //
            // ON REUTILISE `PoseDesBords`, et c'est la regle du projet : on ne
            // repete pas un choix de tuile deja ecrit. `ChoisirTuile(x, y, plan,
            // rng)` ne lit QUE `plan[x, y].nature` — le village n'a donc pas besoin
            // d'une seconde methode, il a besoin d'un plan.
            //
            // La forme du village est un DISQUE de rayon DEMI. A l'interieur on
            // pave une place, et on laisse de l'herbe sur le pourtour : c'est le
            // meme contraste que le camp — un pave net au milieu, de l'herbe
            // autour. Et c'est ce qui fera tomber la bordure d'herbe de `PoseDesBords`
            // a la lisiere du pave, toute seule.
            // LE VILLAGE EST A Y=144 SUR UNE CARTE DE 150 LIGNES. C'est ce qui vient
            // de faire planter la premiere version : la boucle de sol allait jusqu'a
            // Y + DEMI + 1, soit 160, et le tableau du plan s'arrete a 150. Dix
            // lignes hors bornes, et un `IndexOutOfRangeException` sans un mot
            // plus — le plantage ne disait pas quelle ligne, ni quel tableau.
            //
            // Le rayon et le centre ne bougeront pas de si tot, mais la carte, si.
            // La garde est donc explicite, et elle est ici parce que c'est ICI que
            // le village touche le bord : un lieu au bord d'une carte n'est pas un
            // cas particulier, c'est une frontiere.
            int yMax = Mathf.Min(TAILLE - 1, VY + DEMI);
            if (VY + DEMI > TAILLE - 1)
                sb.AppendLine($"  >>> ATTENTION : le village deborde de la carte "
                            + $"(Y {VY + DEMI} > {TAILLE - 1}). Il sera tronque.");

            var plan = new GenerateurForet.Cellule[TAILLE, TAILLE];
            for (int y = 0; y < TAILLE; y++)
                for (int x = 0; x < TAILLE; x++)
                {
                    // LE TEST D'APPARTENANCE, et il n'est plus geometrique.
                    //
                    // C'etait `Mathf.Sqrt(dx*dx + dy*dy) <= DEMI`, c'est-a-dire un
                    // cercle parfait. Toute la forme du village en dependait, donc
                    // toutes les lignes qui suivent en dependaient aussi. On demande
                    // desormais a `RayonEn` si la cellule est dedans.
                    int dx = x - VX, dy = y - VY;
                    float r = RayonEn(x, y);

                    // LE PAVE VA JUSQU'AU BORD, et c'est une correction.
                    //
                    // La premiere version lisait « pave jusqu'a DEMI - 4, herbe au-dela ».
                    // Sur un rayon de 15, quatre cellules c'etait une lisiere — une
                    // couronne, comique. Sur un rayon de 30, ca fait une bande de
                    // vingt-quatre cellules, soit PRES DU TIERS du village en herbe
                    // verte : mesure, 704 cellules sur 2843. Le pavage s'arretait au
                    // milieu de la place et le village lisait comme un disque de
                    // gazon pate de pavés — un disque DOUBLE, en plus.
                    //
                    // LE PLAN : pave partout a l'interieur, herbe dehors. Pas de
                    // lisiere — sur un bord bruite, elle s'etire en diagonale a
                    // travers du village et le coupe en quatre quartiers verts.
                    plan[x, y].nature = r > DEMI
                        ? GenerateurForet.Nature.Herbe
                        : GenerateurForet.Nature.Pierre;
                }

            // LE SOL, et il est pose AVANT la cloture — parce que la cloture se deduit
            // du sol, et non l'inverse. C'est l'ordre qui compte : un contour qu'on
            // calcule sur un rayon, puis qu'on pose sur un disque, laisse toujours
            // un decalage. Ici il n'y a qu'une seule forme, et les deux s'accordent.
            PoseDesBords.PreparerLesTables();
            int posees = 0, pave = 0, herbe = 0, sansTuile = 0;

            for (int y = VY - DEMI - 2; y <= Mathf.Min(yMax, VY + DEMI + 2); y++)
            {
                for (int x = VX - DEMI - 2; x <= VX + DEMI + 2; x++)
                {
                    if (RayonEn(x, y) > DEMI) continue;

                    // LA PORTE reste degagee : c'est elle que le joueur emprunte.
                    bool estPorte = Mathf.Abs(x - VX) <= 1 && y < VY;
                    if (estPorte) continue;

                    // LE PAVE VA JUSQU'A LA CLOTURE. Il n'y a pas de lisiere.
            //
            // La premiere version laissait deux cellules d'herbe, pour que la
            // bordure d'herbe de `PoseDesBords` ait de quoi se poser. Sur un bord
            // DROIT, deux cellules ne se voient pas. Sur un bord bruite, elles
            // s'etirent le long de toute la lisiere — et la lisiere traverse alors
            // le village en diagonale, en le coupant en quatre quartiers verts. La
            // capture montrait exactement ca.
            //
            // Le rasteriseur de `PoseDesBords` ne pose sa bordure d'herbe que la ou
            // l'herbe TOUCHE le pave : sans lisiere, il n'y en a pas, et c'est
            // correct. Un bourg est pave jusqu'a son mur.
            var t = PoseDesBords.ChoisirTuile(x, y, plan, rng);
                    if (t == null) { sansTuile++; continue; }
                    tm.SetTile(new Vector3Int(x, y, 0), t);
                    posees++;
                    pave++;
                }
            }
            sb.AppendLine($"emprise : rayon moyen {DEMI} cellules   pave {pave}   lisere {herbe}");
            sb.AppendLine($"         {posees} tuiles posees, {sansTuile} sans tuile (doit valoir 0)");
            if (sansTuile > 0)
                sb.AppendLine("         >>> une cellule sans tuile est un trou visible.");
            sb.AppendLine();

            // --- 5. la cloture ----------------------------------------------------
            // Un village est entoure. On pose la MEME piece que le camp — `mur3d`,
            // avec sa face et son couronnement — pour que la silhouette soit la
            // sienne, et non celle d'un second mur invente ici.
            var cloGo = new GameObject(NOM_CLO);
            cloGo.transform.SetParent(grille.transform, false);
            var clo = cloGo.AddComponent<Tilemap>();
            clo.tileAnchor = new Vector3(0.5f, 0f, 0f);
            var renduClo = cloGo.AddComponent<TilemapRenderer>();
            bool calqueMur = false;
            foreach (var c in SortingLayer.layers) if (c.name == "Mur") calqueMur = true;
            if (calqueMur) renduClo.sortingLayerName = "Mur";
            renduClo.mode = TilemapRenderer.Mode.Individual;

            var mursDuCamp = new List<TileBase>();
            for (int i = 0; i < 4; i++)
            {
                var t = AssetDatabase.LoadAssetAtPath<TileBase>($"Assets/TileSheet/Mur3D/mur3d_{i}.asset");
                if (t != null) mursDuCamp.Add(t);
            }
            var couverts = new List<TileBase>();
            for (int i = 0; i < 4; i++)
            {
                var t = AssetDatabase.LoadAssetAtPath<TileBase>($"Assets/TileSheet/Mur3D/mur3d_couvert_{i}.asset");
                if (t != null) couverts.Add(t);
            }

            // --- la cloture : LE CONTOUR, ET PAS UNE ANNULE ---------------------
            //
            // La premiere version faisait `abs(RayonEn(x,y) - DEMI) < 0,5`. Sur un
            // bord BRUIT, ca ne dit pas « le pourtour » : ca dit « les cellules dont
            // le rayon happenne d'etre 30 ». Comme le rayon varie de 24 a 36, ces
            // cellules forment des DIAGONALES qui traversent le village — mesure :
            // 296 cellules de cloture, la-d ou le disque en donnait 197. Et la
            // porte disparait, parce que sa cellules n'a plus le bon rayon.
            //
            // La cloture d'un village irregulier ne se deduit pas d'une equation :
            // elle se REMPLIT. On part de la cellule centrale, on inonde vers
            // l'exterieur, et la frontier de ce qui est rempli EST le pourtour.
            var dansLeVillage = new bool[TAILLE, TAILLE];
            var file = new System.Collections.Generic.Queue<Vector2Int>();
            file.Enqueue(new Vector2Int(VX, VY));
            dansLeVillage[VX, VY] = true;

            while (file.Count > 0)
            {
                var c = file.Dequeue();
                for (int k = 0; k < 4; k++)
                {
                    int nx = c.x + (k == 0 ? 1 : k == 1 ? -1 : 0);
                    int ny = c.y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= TAILLE || ny >= TAILLE) continue;
                    if (dansLeVillage[nx, ny]) continue;
                    if (RayonEn(nx, ny) > DEMI) continue;       // on ne deborde pas
                    dansLeVillage[nx, ny] = true;
                    file.Enqueue(new Vector2Int(nx, ny));
                }
            }

            int murs = 0, portes = 0;
            if (mursDuCamp.Count > 0)
            {
                for (int y = VY - DEMI - 4; y <= Mathf.Min(yMax, VY + DEMI + 4); y++)
                {
                    for (int x = VX - DEMI - 4; x <= VX + DEMI + 4; x++)
                    {
                        if (x < 0 || y < 0 || x >= TAILLE || y >= TAILLE) continue;
                        if (dansLeVillage[x, y]) continue;
                        if (x + 1 < TAILLE && dansLeVillage[x + 1, y]
                            || x - 1 >= 0 && dansLeVillage[x - 1, y]
                            || y + 1 < TAILLE && dansLeVillage[x, y + 1]
                            || y - 1 >= 0 && dansLeVillage[x, y - 1])
                        {
                            // LA PORTE, au sud : c'est par la que le joueur arrive.
                            if (Mathf.Abs(x - VX) <= 1 && y < VY) { portes++; continue; }

                            bool murAuSud = y - 1 >= 0 && dansLeVillage[x, y - 1];
                            var jeu = murAuSud && couverts.Count > 0 ? couverts : mursDuCamp;
                            clo.SetTile(new Vector3Int(x, y, 0), jeu[rng.Next(jeu.Count)]);
                            murs++;
                        }
                    }
                }
            }
            sb.AppendLine($"cloture : {murs} cellules posees, {portes} ouvertes pour la porte");
            sb.AppendLine($"         pieces : {mursDuCamp.Count} exposees, {couverts.Count} couvertes");
            if (mursDuCamp.Count == 0)
                sb.AppendLine("         >>> AUCUNE piece de mur : la cloture est vide. Lancer le menu 36.");
            sb.AppendLine("         la porte est au SUD, la ou le sentier du tuto arrive");
            sb.AppendLine();

            // --- 6. les maisons, baties piece par piece -------------------------
            // --- 7. le mobilier --------------------------------------------------
            int maisons = BatirLesMaisons(sb, grille.transform, rng, tm);
            int mobilier = SemerLeMobilier(sb, grille.transform, rng);

            sb.AppendLine();
            sb.AppendLine("=== LE VILLAGE ===");
            sb.AppendLine();
            sb.AppendLine($"  maisons baties : {maisons}   (coque de briques, demontable)");
            sb.AppendLine($"  objets de decor : {mobilier}");
            sb.AppendLine();
            sb.AppendLine("  --- ce qui reste a poser ---");
            sb.AppendLine("  1. les PNJ du village, et leurs dialogues");
            sb.AppendLine("  2. le trigger de sortie vers le tuto, et celui d'arrivee");
            sb.AppendLine();
            sb.AppendLine("  Le village est BATIT. Sol et cloture viennent de `PoseDesBords`,");
            sb.AppendLine("  les maisons de `BatirUneMaison` — piece par piece, avec les 61");
            sb.AppendLine("  pieces du pack. Ce qui manque, ce sont les PNJ et le cable.");
            return sb.ToString();
        }

        /// <summary>
        /// Pose les maisons le long de deux rues, en rang, autour de la place.
        ///
        /// <para>La regle de pose est simple, et elle est la seule chose qui decide de
        /// l'aspect d'un village : une maison fait face a la place, dos aux murs
        /// exterieurs. C'est ce que fait un village, et c'est ce qui evite le
        /// probleme de la facade regardee de dos — qu'aucune tuile ne prevoit.</para>
        ///
        /// <para>Le pas est de MAISON_LARGEUR + 2 cellules : deux cellules de
        /// respiration entre deux maisons. Posees collees, elles formeraient un
        /// mur continu, et le village ne se lirait plus comme un hameau.</para>
        /// </summary>
        /// <summary>
        /// Batit les maisons du village, PIECE PAR PIECE, et les range autour de la place.
        ///
        /// <para><b>Ce n'est plus un poser de facades.</b> Avant le 2026-09-29, on
        /// posait des images de 5 x 4 cellules generees par ComfyUI : indivisibles,
        /// demontables une par une. Desormais on construit une coque de briques avec
        /// les 61 pieces du pack, et le village devient un chantier.</para>
        ///
        /// <para><b>LES SIX RUES.</b> Le village est un disque de rayon 30, avec une
        /// place de rayon 8 au centre. Les maisons se rangent sur trois anneaux, face
        /// a la place, avec une respiration entre deux maisons : posees collees, elles
        /// formeraient un mur continu, et le village ne se lirait plus.</para>
        ///
        /// <para><b>LE CALQUE.</b> Les maisons portent sur une TILEMAP DEDIEE, pas sur
        /// celle du sol. C'est ce qui les rend demontables : une tuile de batiment
        /// n'a rien a faire sur la carte du pave, et les melanger rendrait la
        /// destruction impossible — il faudrait chercher « la tuile qui est un mur »
        /// parmi 700 pavés.</para>
        /// </summary>
        static int BatirLesMaisons(StringBuilder sb, Transform parent, System.Random rng, Tilemap tmSol)
        {
            string etat = BatirUneMaison.ChargerLesPieces();
            sb.AppendLine("  pieces de construction : " + etat);
            sb.AppendLine();

            // --- le calque des maisons ------------------------------------------
            var tmAncien = parent.Find(NOM_MAISON);
            if (tmAncien != null) Object.DestroyImmediate(tmAncien.gameObject);
            var maisonsGo = new GameObject(NOM_MAISON);
            maisonsGo.transform.SetParent(parent, false);
            var tmMaisons = maisonsGo.AddComponent<Tilemap>();
            tmMaisons.tileAnchor = new Vector3(0.5f, 0.5f, 0f);
            var renduMaisons = maisonsGo.AddComponent<TilemapRenderer>();
            bool calqueBatiment = false;
            foreach (var c in SortingLayer.layers) if (c.name == "Props") calqueBatiment = true;
            if (calqueBatiment) renduMaisons.sortingLayerName = "Props";
            renduMaisons.mode = TilemapRenderer.Mode.Individual;

            // --- LES MAISONS, et comment elles cessent d'etre un anneau ---------
            //
            // La version precedente les posait sur TROIS RAYONS FIXES — 12, 20, 26 —
            // avec un pas d'angle regulier. Sur la capture, ca donnait trois
            // couronnes concentriques parfaitement lisibles autour de la place :
            // la meme geometrie que le disque, une fois le disque casse.
            //
            // On les pose donc sur un BROWNOUTAGE, et c'est la meme idee que le
            // bord du village : ce qui casse le geometrique, c'est une position qui
            // varie. On tire un rayon bruite et un angle bruite, et on refuse une
            // maison sur la place ou contre la cloture.
            int maisons = 0, tuiles = 0;
            int[][] largeurs = {
                new[] { 5, 7, 5, 9, 6, 5, 7, 6 },      // les plus grandes, pres de la place
                new[] { 4, 5, 4, 6, 5, 4, 5, 6 },
                new[] { 4, 4, 5, 4, 4, 5, 4, 4 },
            };

            int cibles = 30;
            int essais = 0;
            while (maisons < cibles && essais < 1200)
            {
                essais++;
                float angle = rng.Next(0, 360) * Mathf.Deg2Rad;

                // le rayon REEL du village dans cette direction, bruite vers l'interieur
                float r = RayonEn(VX + Mathf.RoundToInt(Mathf.Cos(angle) * DEMI), VY + Mathf.RoundToInt(Mathf.Sin(angle) * DEMI / Ecrasement));
                float dedans = 9f + rng.Next(0, 1) * (r - 14f);

                int x = VX + Mathf.RoundToInt(Mathf.Cos(angle) * dedans);
                int y = VY + Mathf.RoundToInt(Mathf.Sin(angle) * dedans / Ecrasement);

                // hors de la place, hors de la lisere, hors de la porte
                if (RayonEn(x, y) > DEMI - 3f) continue;
                int dPlace = Mathf.RoundToInt(Mathf.Sqrt((x - VX) * (x - VX)
                                                      + ((y - VY) / Ecrasement) * ((y - VY) / Ecrasement)));
                if (dPlace < 9) continue;
                if (x >= VX - 2 && x <= VX + 2 && y < VY) continue;

                int largeur = largeurs[Mathf.Min(2, dPlace / 12)][maisons % 8];

                // la maison s'ouvre vers la place
                int x0 = (x - VX) >= 0 ? x - largeur + 1 : x;
                if (RayonEn(x0, y) > DEMI - 1f) continue;   // elle deborderait
                if (RayonEn(x0 + largeur - 1, y) > DEMI - 1f) continue;

                                    // LE SOL DE LA MAISON, pose sur le calque du PAVE — pas sur
                // celui des murs. C'est ce qui distingue une maison d'un
                // rectangle de briques pose sur un trottoir : sans lui, le
                // pave passe sous la coque et la maison flotte. Et c'est
                // surtout ce qui rendra la maison DEMONTABLE : un joueur qui
                // retire les murs doit trouver un sol, pas une dalle de pave
                // qui ne lui appartient pas.
                int pose = BatirUneMaison.Poser(tmMaisons, x0, y, largeur, rng, tmSol);
                if (pose == 0) continue;
                tuiles += pose;
                maisons++;
            }

            sb.AppendLine($"  maisons baties : {maisons}   (sur {essais} essais)");
            sb.AppendLine($"  tuiles posees  : {tuiles}");
            if (maisons < 20)
                sb.AppendLine("  >>> moins de 20 maisons : le tirage n'a pas trouve assez de place.");
            return maisons;
        }

        /// <summary>
        /// Seme le mobilier du village : ce qui fait qu'un pave n'est pas une place.
        ///
        /// <para>Le pack fournit 70 props — tonneaux, caisses, coffres, etablis,
        /// statues, puits, bancs de pierre, lanternes, escaliers. On en seme le long
        /// des murs des maisons et sur la place. C'est gratuit, et c'est exactement
        /// ce qui manquait : un village sans mobilier est un lotissement.</para>
        /// </summary>
        static int SemerLeMobilier(StringBuilder sb, Transform parent, System.Random rng)
        {
            var noms = new[]
            {
                "PF Props Barrel", "PF Props Crate", "PF Props Crate Small",
                "PF Props Chest", "PF Props Pot A", "PF Props Pot B", "PF Props Pot C",
                "PF Props Stone Bench S", "PF Props Stone Lantern", "PF Props Statue",
                "PF Props Well", "PF Props Altar",
            };

            var prefabs = new List<GameObject>();
            foreach (var nom in noms)
            {
                foreach (var g in AssetDatabase.FindAssets("t:Prefab",
                         new[] { "Assets/Assets Market/Pixel Art Top Down - Basic/Prefab" }))
                {
                    string chemin = AssetDatabase.GUIDToAssetPath(g);
                    if (!System.IO.Path.GetFileNameWithoutExtension(chemin).Equals(nom)) continue;
                    var p = AssetDatabase.LoadAssetAtPath<GameObject>(chemin);
                    if (p != null) prefabs.Add(p);
                }
            }

            sb.AppendLine($"  mobilier disponible : {prefabs.Count} prefab(s)");
            if (prefabs.Count == 0)
            {
                sb.AppendLine("  >>> aucun mobilier : le village restera nu.");
                return 0;
            }

            var ancien = parent.Find(NOM_DECOR);
            if (ancien != null) Object.DestroyImmediate(ancien.gameObject);
            var decor = new GameObject(NOM_DECOR).transform;
            decor.SetParent(parent, false);

            int poses = 0;
            // Sur la place et le long des murs des maisons, jamais sur la porte.
            int essais = 0;
            while (poses < 70 && essais < 400)
            {
                essais++;
                float rad = rng.Next(0, 360) * Mathf.Deg2Rad;
                float distance = 4f + rng.Next(0, DEMI - 6);
                int x = VX + Mathf.RoundToInt(Mathf.Cos(rad) * distance);
                int y = VY + Mathf.RoundToInt(Mathf.Sin(rad) * distance);

                // La porte du sud reste degagee.
                if (x >= VX - 2 && x <= VX + 2 && y < VY) continue;

                // Le mobilier ne se pose pas DANS un mur de maison.
                var tmMaisons = parent.Find(NOM_MAISON)?.GetComponent<Tilemap>();
                if (tmMaisons != null && tmMaisons.GetTile(new Vector3Int(x, y, 0)) != null) continue;

                var prefab = prefabs[rng.Next(prefabs.Count)];
                var objet = (GameObject)PrefabUtility.InstantiatePrefab(prefab, decor);
                if (objet == null) continue;
                objet.transform.position = new Vector3(x + 0.5f, y + 0.5f, 0f);
                objet.transform.localScale = Vector3.one;
                foreach (var sr in objet.GetComponentsInChildren<SpriteRenderer>())
                    sr.sortingLayerName = "Props";
                poses++;
            }

            sb.AppendLine($"  objets poses : {poses}   (sur {essais} essais)");
            return poses;
        }

        [MenuItem("Caution Anomaly/60. Poser le village")]
        public static void Menu() { Debug.Log(Poser()); }
    }
}
