using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Construit le PLAN de la carte du Tuto — etendu le 2026-12-20 pour tenir 5 a 10 minutes
    /// d'apprentissage progressif dans la carte 170 x 170 : un grand sentier en lacets (camp ->
    /// clairiere « frapper » -> « esquiver » -> premier melange -> halte de respiration -> grande
    /// melee -> ruines -> arene finale) + deux poches optionnelles d'exploration.
    ///
    /// Tout est declare au meme endroit et pose d'un seul geste, pour que le chemin, les ennemis,
    /// les 16 consignes et le decor ne puissent plus diverger. Relancable (100 % idempotent) :
    /// les 24 ennemis historiques de la scene (dont les deux examinateurs references par
    /// BossManager) sont conserves et replaces ; les renforts sont regeneres sous
    /// <c>Ennemis_Tuto_Extra</c>.
    /// </summary>
    public static class ConstruireLaCarteDuTuto
    {
        const int TAILLE = 170;
        const int CAMP_X0 = 62, CAMP_X1 = 89, CAMP_Y1 = 28;
        const string GROUPE_EXTRA = "Ennemis_Tuto_Extra";

        public readonly struct Clairiere
        {
            public readonly Vector2 centre;
            public readonly float rx, ry;
            public Clairiere(float x, float y, float rx, float ry)
            {
                centre = new Vector2(x, y);
                this.rx = rx;
                this.ry = ry;
            }
        }

        // 7 etapes progressives + 2 poches optionnelles, reparties en S large dans le 170 x 170.
        public static readonly Clairiere FRAPPER = new Clairiere(42f, 46f, 12f, 9.5f);
        public static readonly Clairiere POCHE_OUEST = new Clairiere(18f, 60f, 8.5f, 7.5f);
        public static readonly Clairiere ESQUIVER = new Clairiere(118f, 56f, 13f, 10f);
        public static readonly Clairiere MELEE_EST = new Clairiere(134f, 88f, 13f, 10.5f);
        public static readonly Clairiere HALTE = new Clairiere(96f, 94f, 8.5f, 6.5f);
        public static readonly Clairiere MELEE_OUEST = new Clairiere(48f, 96f, 14f, 11f);
        public static readonly Clairiere POCHE_NORD_OUEST = new Clairiere(20f, 114f, 9f, 8f);
        public static readonly Clairiere RUINES = new Clairiere(74f, 124f, 11.5f, 9f);
        public static readonly Clairiere ARENE = new Clairiere(118f, 146f, 16f, 12.5f);

        static readonly Clairiere[] CLAIRIERES =
        {
            FRAPPER, POCHE_OUEST, ESQUIVER, MELEE_EST, HALTE,
            MELEE_OUEST, POCHE_NORD_OUEST, RUINES, ARENE
        };

        static readonly Vector2[] JALONS =
        {
            new Vector2(75.5f, 25f), new Vector2(75.5f, 32f), new Vector2(60f, 39f), FRAPPER.centre,
            new Vector2(58f, 56f), new Vector2(84f, 54f), ESQUIVER.centre,
            new Vector2(132f, 70f), MELEE_EST.centre,
            new Vector2(116f, 95f), HALTE.centre, new Vector2(74f, 93f), MELEE_OUEST.centre,
            new Vector2(54f, 114f), RUINES.centre,
            new Vector2(95f, 132f), new Vector2(106f, 137f), ARENE.centre,
        };

        static readonly Vector2[][] BRANCHES_JALONS =
        {
            new[] { new Vector2(36f, 50f), new Vector2(27f, 55f), POCHE_OUEST.centre },
            new[] { new Vector2(40f, 102f), new Vector2(30f, 108f), POCHE_NORD_OUEST.centre },
        };

        /// <summary>Le chemin principal, lisse entre les jalons (Catmull-Rom).</summary>
        public static readonly List<Vector2> CHEMIN = Lisser(JALONS, 20);

        /// <summary>Embranchements vers les poches optionnelles.</summary>
        public static readonly List<Vector2>[] BRANCHES =
            BRANCHES_JALONS.Select(j => Lisser(j, 14)).ToArray();

        static List<Vector2> Lisser(Vector2[] p, int pas)
        {
            var points = new List<Vector2>();
            for (int i = 0; i < p.Length - 1; i++)
            {
                Vector2 a = p[Mathf.Max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Mathf.Min(p.Length - 1, i + 2)];
                for (int k = 0; k < pas; k++)
                {
                    float t = k / (float)pas, t2 = t * t, t3 = t2 * t;
                    points.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t2
                                       + (3f * b - a - 3f * c + d) * t3));
                }
            }
            points.Add(p[p.Length - 1]);
            return points;
        }

        public static float DistanceAuChemin(Vector2 p)
        {
            float d = DistanceAListe(p, CHEMIN);
            foreach (var b in BRANCHES) d = Mathf.Min(d, DistanceAListe(p, b));
            return d;
        }

        static float DistanceAListe(Vector2 p, List<Vector2> pts)
        {
            float d = float.MaxValue;
            foreach (var q in pts) d = Mathf.Min(d, (q - p).sqrMagnitude);
            return Mathf.Sqrt(d);
        }

        static bool DansLeCamp(int x, int y) => x >= CAMP_X0 && x <= CAMP_X1 && y <= CAMP_Y1;

        /// <summary>Bords irreguliers : l'auteur ne veut aucune forme geometrique.</summary>
        public static bool Libre(int x, int y)
        {
            if (x < 2 || y < 2 || x >= TAILLE - 2 || y >= TAILLE - 2) return false;
            Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
            float bruit = Mathf.PerlinNoise(x * 0.19f + 11f, y * 0.19f + 5f) - 0.5f;
            if (DistanceAuChemin(p) + bruit * 2.2f < 3.6f) return true;
            foreach (var c in CLAIRIERES)
            {
                float dx = (p.x - c.centre.x) / c.rx, dy = (p.y - c.centre.y) / c.ry;
                if (Mathf.Sqrt(dx * dx + dy * dy) + bruit * 0.36f < 1f) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- ce qui se passe sur le chemin

        /// <summary>
        /// Les 24 ennemis deja presents dans la scene (dont les deux examinateurs references par
        /// BossManager). Poses loin des entrees de clairiere pour laisser le joueur lire la
        /// consigne avant d'entrer dans le rayon de poursuite (8 unites).
        /// </summary>
        static readonly (string nom, float x, float y)[] ENNEMIS_SCENE =
        {
            // Etape 1 — FRAPPER (Slimes seuls)
            ("Slime", 42f, 43f), ("Slime (1)", 38f, 48f), ("Slime (2)", 34f, 44f), ("Slime (3)", 43f, 51f),

            // Etape 2 — ESQUIVER (Chomps / chargeurs seuls)
            ("Chomp", 117f, 52f), ("Chomp (1)", 122f, 54f), ("Chomp (2)", 118f, 59f),
            ("Chomp (3)", 125f, 58f), ("Chomp (4)", 121f, 62f), ("Chomp (5)", 127f, 53f),

            // Etape 3 — MELEE_EST (premier melange)
            ("Slime (4)", 129f, 88f), ("Slime (5)", 139f, 87f),
            ("Chomp (6)", 133f, 84f), ("Chomp (7)", 128f, 93f), ("Chomp (8)", 136f, 93f),
            ("Chomp (9)", 142f, 91f), ("Chomp (10)", 134f, 96f),

            // Etape 4 — MELEE_OUEST (un historique + renforts ci-dessous)
            ("Slime (6)", 46f, 94f),

            // Etape 6 — ARENE (escorte sur les flancs + 2 examinateurs Slime (8) et Chomp (12) devant le cristal)
            ("Slime (7)", 112f, 143f), ("Chomp (11)", 124f, 143f),
            ("ChompSpe1 (12)", 110f, 147.5f), ("ChompSpe1 (13)", 126f, 147.5f),
            ("Slime (8)", 114f, 150.5f), ("Chomp (12)", 122f, 150.5f),
        };

        /// <summary>
        /// Renforts clones depuis Slime / Chomp pour calibrer le Tuto sur 5 a 10 minutes
        /// (courbe XP : 1 niveau par grande etape, +2 poches optionnelles).
        /// </summary>
        static readonly (bool estChomp, float x, float y)[] ENNEMIS_EXTRA =
        {
            // Etape 1 — FRAPPER (+1 Slime = 5)
            (false, 36f, 50f),

            // Poche optionnelle 1 — POCHE_OUEST (3 Slimes)
            (false, 19f, 58f), (false, 15f, 61f), (false, 21f, 63f),

            // Etape 3 — MELEE_EST (+2 Slimes = 4 Slimes + 5 Chomps)
            (false, 141f, 84f), (false, 130f, 95f),

            // Etape 4 — MELEE_OUEST (+4 Slimes + 6 Chomps = 5 Slimes + 6 Chomps)
            (false, 51f, 91f), (false, 42f, 92f), (false, 48f, 100f), (false, 39f, 98f),
            (true, 53f, 97f), (true, 45f, 98f), (true, 41f, 102f),
            (true, 50f, 103f), (true, 38f, 94f), (true, 44f, 89f),

            // Poche optionnelle 2 — POCHE_NORD_OUEST (2 Slimes + 3 Chomps)
            (false, 22f, 112f), (false, 17f, 116f),
            (true, 23f, 116f), (true, 16f, 112f), (true, 20f, 118f),

            // Etape 5 — RUINES (3 Slimes + 3 Chomps, moitie nord-est)
            (false, 74f, 124f), (false, 79f, 122f), (false, 73f, 128f),
            (true, 78f, 127f), (true, 81f, 125f), (true, 76f, 130f),
        };

        /// <summary>
        /// Chaque consigne barre toute la largeur du couloir a l'endroit ou elle sert.
        /// Le texte (optionnel) corrige les mentions devenues fausses (barre de vie en haut a gauche,
        /// examinateurs non appeles « Gardiens de la Source »).
        /// </summary>
        static readonly (string nom, float x, float y, float w, float h, string texte)[] CONSIGNES =
        {
            ("01_deplacement", 75.5f, 14.5f, 4f,  4f,  null),
            ("10_parler",      75.5f, 20f,   12f, 2.5f, null),
            ("09_pause",       75.5f, 27f,   12f, 2.5f, null),
            ("02_attaquer",    64f,   37.5f, 6f,  10f, null),
            ("03_degats",      52f,   42.5f, 6f,  12f, null),
            ("06_experience",  53f,   53f,   6f,  12f, null),
            ("08_vie",         76f,   55f,   6f,  12f, "TA VIE EST EN HAUT A GAUCHE"),
            ("04_esquive",     96f,   55f,   6f,  12f, null),
            ("12_danger",      106f,  55.5f, 6f,  14f, null),
            ("05_cooldown",    131f,  70f,   12f, 5f,  null),
            ("07_niveau",      120f,  94.5f, 6f,  12f, null),
            ("11_soin",        96f,   94f,   14f, 10f, null),
            ("13_approche",    54f,   114f,  12f, 5f,  null),
            ("14_ruines",      65f,   120.5f, 8f, 14f, null),
            ("15_anomalie",    92f,   130.5f, 8f, 12f, null),
            ("16_arene",       103f,  135.5f, 10f, 12f, "DEUX EPREUVES T'ATTENDENT DEVANT LA PIERRE"),
        };

        // ---------------------------------------------------------------- construction

        [MenuItem("Caution Anomaly/79. Construire la carte du Tuto")]
        public static void Menu() => Debug.Log("[CarteTuto] " + Construire());

        public static string Construire()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Tuto.unity" || EditorApplication.isPlaying)
                throw new InvalidOperationException("Ouvrir Tuto.unity hors mode Play.");

            var racines = scene.GetRootGameObjects();
            var tilemaps = racines.SelectMany(g => g.GetComponentsInChildren<Tilemap>(true)).ToArray();
            var sol = tilemaps.First(t => t.name == "Tilemap");
            var collision = tilemaps.First(t => t.name == "Foret_Collision");

            var bilan = new List<string>
            {
                EcrireLeTerrain(sol, collision, tilemaps.First(t => t.name == "Camp_Mur")),
                ElaguerLesAnciensColliders(racines, collision),
                PlacerLesElements(scene, racines, collision),
            };
            bilan.Add(RefondreLeDecorDuTuto.Appliquer());   // habille et sauvegarde
            return string.Join(" ", bilan);
        }

        static string EcrireLeTerrain(Tilemap sol, Tilemap collision, Tilemap cloture)
        {
            var tuiles = new Dictionary<string, TileBase>();
            foreach (var c in sol.cellBounds.allPositionsWithin)
            {
                var t = sol.GetTile(c);
                if (t != null) tuiles[t.name] = t;
            }
            var herbes = Enumerable.Range(0, 16).Select(i => "TX Tileset Grass " + i)
                .Where(tuiles.ContainsKey).Select(n => tuiles[n]).ToArray();
            var paves = Enumerable.Range(0, 4).Select(i => "pave_" + i)
                .Where(tuiles.ContainsKey).Select(n => tuiles[n]).ToArray();
            TileBase mur = null;
            foreach (var c in collision.cellBounds.allPositionsWithin)
                if (collision.HasTile(c)) { mur = collision.GetTile(c); break; }
            if (herbes.Length == 0 || paves.Length == 0) throw new InvalidOperationException("Tuiles de sol introuvables.");

            var rng = new System.Random(1219);
            int libres = 0;
            for (int x = 0; x < TAILLE; x++)
            for (int y = 0; y < TAILLE; y++)
            {
                if (DansLeCamp(x, y)) continue;
                var cellule = new Vector3Int(x, y, 0);
                bool libre = Libre(x, y);
                collision.SetTile(cellule, libre ? null : mur);
                if (libre) libres++;

                float bruit = Mathf.PerlinNoise(x * 0.3f, y * 0.3f) - 0.5f;
                bool chemin = libre && DistanceAuChemin(new Vector2(x + 0.5f, y + 0.5f)) + bruit < 1.9f;
                var ancienne = sol.GetTile(cellule);
                if (chemin) sol.SetTile(cellule, paves[rng.Next(paves.Length)]);
                else if (ancienne != null && ancienne.name.StartsWith("pave")) sol.SetTile(cellule, herbes[rng.Next(herbes.Length)]);
            }
            // Les clotures et la haie du camp n'avaient AUCUNE collision : la porte nord est la seule sortie.
            foreach (var cellule in cloture.cellBounds.allPositionsWithin)
                if (cloture.HasTile(cellule)) collision.SetTile(cellule, mur);

            EditorUtility.SetDirty(sol);
            EditorUtility.SetDirty(collision);
            var composite = collision.GetComponent<CompositeCollider2D>();
            collision.GetComponent<TilemapCollider2D>().ProcessTilemapChanges();
            if (composite != null) composite.GenerateGeometry();
            return libres + " cellules praticables hors du camp.";
        }

        /// <summary>Les colliders recopies de l'ancienne foret boucheraient les clairieres.</summary>
        static string ElaguerLesAnciensColliders(GameObject[] racines, Tilemap collision)
        {
            int n = 0;
            foreach (var bc in racines.Where(g => g.name.StartsWith("Collisions_Arbres"))
                         .SelectMany(g => g.GetComponents<BoxCollider2D>()).ToArray())
            {
                var c = collision.WorldToCell(bc.offset);
                if (DansLeCamp(c.x, c.y)) continue;
                Object.DestroyImmediate(bc);
                n++;
            }
            return n + " anciens colliders retires.";
        }

        static string PlacerLesElements(Scene scene, GameObject[] racines, Tilemap collision)
        {
            // Nettoie les anciens renforts avant de relister la hierarchie (idempotent).
            var ancienGroupe = racines.FirstOrDefault(g => g.name == GROUPE_EXTRA);
            if (ancienGroupe != null) Object.DestroyImmediate(ancienGroupe);

            racines = scene.GetRootGameObjects();
            var tous = racines.SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform Trouver(string nom) => tous.FirstOrDefault(t => t.name == nom)
                                             ?? throw new InvalidOperationException("Objet introuvable : " + nom);
            Vector2 origine = collision.CellToWorld(Vector3Int.zero);
            void Placer(Transform t, float x, float y)
            {
                t.position = new Vector3(origine.x + x, origine.y + y, t.position.z);
                EditorUtility.SetDirty(t);
            }

            foreach (var e in ENNEMIS_SCENE)
            {
                if (!Libre((int)e.x, (int)e.y)) throw new InvalidOperationException(e.nom + " tomberait dans la foret.");
                Placer(Trouver(e.nom), e.x, e.y);
            }

            var modeleSlime = Trouver("Slime").gameObject;
            var modeleChomp = Trouver("Chomp").gameObject;
            var groupeExtra = new GameObject(GROUPE_EXTRA);
            SceneManager.MoveGameObjectToScene(groupeExtra, scene);
            int nbSlimesExtra = 0, nbChompsExtra = 0;
            foreach (var e in ENNEMIS_EXTRA)
            {
                if (!Libre((int)e.x, (int)e.y))
                    throw new InvalidOperationException($"Renfort ({e.x},{e.y}) tomberait dans la foret.");
                var clone = Object.Instantiate(e.estChomp ? modeleChomp : modeleSlime, groupeExtra.transform);
                clone.name = e.estChomp
                    ? $"Chomp_Tuto_{++nbChompsExtra:00}"
                    : $"Slime_Tuto_{++nbSlimesExtra:00}";
                clone.SetActive(true);
                Placer(clone.transform, e.x, e.y);
            }

            foreach (var c in CONSIGNES)
            {
                var t = Trouver(c.nom);
                Placer(t, c.x, c.y);
                var boite = t.GetComponent<BoxCollider2D>();
                boite.offset = Vector2.zero;
                boite.size = new Vector2(c.w, c.h);
                EditorUtility.SetDirty(boite);
                if (!string.IsNullOrEmpty(c.texte))
                {
                    var mt = t.GetComponent<MessageTrigger>();
                    if (mt != null) { mt.message = c.texte; EditorUtility.SetDirty(mt); }
                }
            }

            // La barre d'arene barre toute l'entree : on ne peut pas la contourner.
            var arenaTrigger = Trouver("ArenaTrigger");
            Placer(arenaTrigger, 106f, 137f);
            var arenaBox = arenaTrigger.GetComponent<BoxCollider2D>();
            if (arenaBox != null)
            {
                arenaBox.offset = Vector2.zero;
                arenaBox.size = new Vector2(12f, 12f);
                EditorUtility.SetDirty(arenaBox);
            }

            Placer(Trouver("Portail_Vers_Village"), ARENE.centre.x, ARENE.centre.y + 5.5f);

            // La camera couvre toute la carte 170 x 170.
            var suivi = tous.Select(t => t.GetComponent<SuiviCamera>()).First(s => s != null);
            suivi.coinMax = new Vector2(TAILLE, TAILLE);
            EditorUtility.SetDirty(suivi);

            int total = ENNEMIS_SCENE.Length + ENNEMIS_EXTRA.Length;
            return $"{total} ennemis ({ENNEMIS_EXTRA.Length} renforts) et {CONSIGNES.Length} consignes places.";
        }

        // ---------------------------------------------------------------- pipeline batch + verification

        public static void BatchReconstruireEtVerifier()
        {
            Debug.Log("[TutoPipeline] === Reconstruction complete (79 -> 78 -> 81 -> 82 -> 83) ===");
            EditorSceneManager.OpenScene("Assets/Scenes/Tuto.unity", OpenSceneMode.Single);
            Debug.Log("[TutoPipeline] 79+78 : " + Construire());

            InstallerLAmbianceMoonlighter.Installer();
            Debug.Log("[TutoPipeline] 81 : OK");

            CorrigerLesEnnemis.Menu();
            Debug.Log("[TutoPipeline] 82 : OK");

            RefaireLInterface.Menu();
            Debug.Log("[TutoPipeline] 83 : OK");

            string verif = VerifierTuto();
            Debug.Log("[TutoPipeline] VERIF : " + verif);
            if (verif.Contains("ECHEC"))
            {
                Debug.LogError("[TutoPipeline] Echec verification Tuto !");
                EditorApplication.Exit(1);
                return;
            }

            string qa = CapturerToutJeu.ExecuterAuditEtCaptures();
            Debug.Log("[TutoPipeline] QA : " + qa);
            if (qa.Contains("ECHEC"))
            {
                Debug.LogError("[TutoPipeline] Echec QA globale !");
                EditorApplication.Exit(1);
                return;
            }
            Debug.Log("[TutoPipeline] === Pipeline Tuto + QA 100% OK ===");
        }

        public static string VerifierTuto()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Tuto.unity", OpenSceneMode.Single);
            Physics2D.SyncTransforms();

            var erreurs = new List<string>();
            var scene = SceneManager.GetActiveScene();
            var racines = scene.GetRootGameObjects();
            var tilemap = racines.SelectMany(g => g.GetComponentsInChildren<Tilemap>(true))
                .First(t => t.name == "Foret_Collision");
            Vector2 origine = tilemap.CellToWorld(Vector3Int.zero);

            var joueur = GameObject.FindGameObjectWithTag("Player");
            if (joueur == null) return "ECHEC : Player introuvable.";
            var cap = joueur.GetComponent<CapsuleCollider2D>();
            Vector2 capSize = cap != null ? cap.size : new Vector2(0.59f, 0.88f);
            CapsuleDirection2D capDir = cap != null ? cap.direction : CapsuleDirection2D.Vertical;
            Vector2 capOff = cap != null ? cap.offset : Vector2.zero;

            // Masque des obstacles solides (hors Player et Mob).
            int maskSolide = Physics2D.GetLayerCollisionMask(joueur.layer);
            int layerMob = LayerMask.NameToLayer("Mob");
            if (layerMob >= 0) maskSolide &= ~(1 << layerMob);
            int layerPlayer = joueur.layer;
            maskSolide &= ~(1 << layerPlayer);

            // 1. Sondage pas fin (0.1 u) sur le chemin principal + 2 embranchements.
            var consignesTouchees = new HashSet<string>();
            bool arenaTouchee = false;
            int blocages = 0;
            Vector2 premierBlocage = Vector2.zero;
            string nomBlocage = "";
            float longueurChemin = 0f;

            void SonderListe(List<Vector2> pts, bool principal)
            {
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    Vector2 a = origine + pts[i];
                    Vector2 b = origine + pts[i + 1];
                    float seg = Vector2.Distance(a, b);
                    if (principal) longueurChemin += seg;
                    int steps = Mathf.Max(1, Mathf.CeilToInt(seg / 0.1f));
                    for (int s = 0; s <= steps; s++)
                    {
                        Vector2 pos = Vector2.Lerp(a, b, s / (float)steps);
                        var hits = Physics2D.OverlapCapsuleAll(pos + capOff, capSize, capDir, 0f);
                        foreach (var h in hits)
                        {
                            if (h == null || h.transform == joueur.transform || h.transform.IsChildOf(joueur.transform)) continue;
                            if (h.isTrigger)
                            {
                                if (h.GetComponent<MessageTrigger>() != null) consignesTouchees.Add(h.gameObject.name);
                                if (h.gameObject.name == "ArenaTrigger") arenaTouchee = true;
                                continue;
                            }
                            if (((1 << h.gameObject.layer) & maskSolide) != 0)
                            {
                                if (blocages == 0) { premierBlocage = pos - origine; nomBlocage = h.gameObject.name; }
                                blocages++;
                            }
                        }
                    }
                }
            }

            SonderListe(CHEMIN, true);
            foreach (var b in BRANCHES) SonderListe(b, false);

            // Consigne 01_deplacement au spawn du joueur (camp)
            foreach (var h in Physics2D.OverlapCapsuleAll((Vector2)joueur.transform.position + capOff, capSize, capDir, 0f))
                if (h != null && h.isTrigger && h.GetComponent<MessageTrigger>() != null)
                    consignesTouchees.Add(h.gameObject.name);
            // Parcours du camp entre le spawn et le debut du chemin (75.5, 14.5 -> 75.5, 25)
            SonderListe(new List<Vector2> { new Vector2(75.5f, 14.5f), new Vector2(75.5f, 25f) }, false);

            if (blocages > 0)
                erreurs.Add($"Chemin bloque ({blocages} sondes, 1er a ({premierBlocage.x:F1},{premierBlocage.y:F1}) sur {nomBlocage})");
            if (consignesTouchees.Count < CONSIGNES.Length)
            {
                var manquantes = CONSIGNES.Select(c => c.nom).Where(n => !consignesTouchees.Contains(n));
                erreurs.Add($"Consignes non traversees ({consignesTouchees.Count}/{CONSIGNES.Length}) : " + string.Join(", ", manquantes));
            }
            if (!arenaTouchee) erreurs.Add("ArenaTrigger non traverse par le chemin !");

            // 2. Verification des ennemis et de leurs colliders (menu 82).
            var mobs = Object.FindObjectsByType<MobHealth>(FindObjectsInactive.Include);
            int mobColliderOk = 0;
            foreach (var m in mobs)
            {
                var cercle = m.GetComponent<CircleCollider2D>();
                if (cercle == null || !cercle.enabled || cercle.radius <= 0.1f)
                    erreurs.Add("Collider invalide sur " + m.name);
                else mobColliderOk++;

                if (Vector2.Distance(m.transform.position, joueur.transform.position) < 12f)
                    erreurs.Add("Ennemi trop pres du spawn : " + m.name);
            }

            // 3. Verification BossManager + hitbox joueur vs colliders ennemis (Slime, Chomp, Boss).
            var bossMgr = Object.FindAnyObjectByType<BossManager>();
            if (bossMgr == null || bossMgr.bosses == null || bossMgr.bosses.Length != 2
                || bossMgr.bosses.Any(b => b == null))
                erreurs.Add("BossManager.bosses invalide !");
            else
            {
                foreach (var b in bossMgr.bosses)
                    if (Mathf.Abs(b.transform.localScale.x - 1f) > 0.05f)
                        erreurs.Add($"Boss {b.name} pas a l'echelle 1 ({b.transform.localScale.x})");
            }

            // Verifier portee d'attaque du joueur sur tous les ennemis (Slime, Chomp, Examinateurs).
            var atk = joueur.GetComponent<PlayerAttack>();
            Transform zoneAtk = atk != null && atk.attackArea != null ? atk.attackArea.transform : joueur.transform.Find("attackArea");
            if (zoneAtk == null && joueur.transform.childCount > 0) zoneAtk = joueur.transform.GetChild(0);
            var atkCol = zoneAtk != null ? zoneAtk.GetComponent<Collider2D>() : null;
            if (atkCol == null)
            {
                erreurs.Add("AttackArea Collider2D introuvable sur Player !");
            }
            else
            {
                bool etaitActif = zoneAtk.gameObject.activeSelf;
                zoneAtk.gameObject.SetActive(true);
                Physics2D.SyncTransforms();
                var b = atkCol.bounds;
                float atkMinY = b.min.y - joueur.transform.position.y;
                float atkMaxY = b.max.y - joueur.transform.position.y;
                zoneAtk.gameObject.SetActive(etaitActif);
                foreach (var m in mobs)
                {
                    var c = m.GetComponent<CircleCollider2D>();
                    if (c == null) continue;
                    float mobMinY = c.offset.y - c.radius;
                    float mobMaxY = c.offset.y + c.radius;
                    if (mobMaxY < atkMinY || mobMinY > atkMaxY)
                        erreurs.Add($"Bande Y de coup ratee sur {m.name} (mobY [{mobMinY:F2},{mobMaxY:F2}] vs atkY [{atkMinY:F2},{atkMaxY:F2}])");
                }
            }

            // 4. Ombre du joueur.
            var ombreJ = joueur.transform.Find("Ombre");
            if (ombreJ == null || !ombreJ.gameObject.activeSelf)
                erreurs.Add("Ombre 52° absente sur Player dans Tuto.unity");

            if (erreurs.Count > 0)
                return "ECHEC :\n- " + string.Join("\n- ", erreurs);

            return $"OK : chemin {longueurChemin:F0} u (+2 poches), 0 blocage, {consignesTouchees.Count}/{CONSIGNES.Length} consignes, ArenaTrigger OK, {mobColliderOk}/{mobs.Length} ennemis + 2 examinateurs (echelle 1) atteignables a l'epee, ombre joueur OK.";
        }
    }
}
