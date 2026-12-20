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
    /// Construit le PLAN de la carte du Tuto — plan valide par l'auteur le 2026-12-19 : un seul
    /// chemin du sud au nord, camp, trois clairieres de lecon, ruines, arene.
    ///
    /// Pourquoi il a fallu reconstruire : le chemin avait ete regenere sans que rien d'autre ne
    /// suive. Les 16 consignes etaient hors de la carte, la zone de boss etait a cote du chemin et
    /// les ennemis dans les arbres. Ici tout est declare au meme endroit et pose d'un seul geste,
    /// pour que le chemin et ce qui s'y passe ne puissent plus diverger.
    ///
    /// Le camp (x 62..89, y 0..28) est conserve, ses clotures recoivent leur collision. L'outil ecrit dans les tilemaps (sol pave
    /// = chemin, Foret_Collision = foret), puis <see cref="RefondreLeDecorDuTuto"/> habille.
    /// Relancable : tout ce qu'il pose est recalcule depuis ce fichier.
    /// </summary>
    public static class ConstruireLaCarteDuTuto
    {
        const int TAILLE = 170;
        const int CAMP_X0 = 62, CAMP_X1 = 89, CAMP_Y1 = 28;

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

        public static readonly Clairiere FRAPPER = new Clairiere(70f, 47f, 11f, 9f);
        public static readonly Clairiere ESQUIVER = new Clairiere(84f, 73f, 11f, 9.5f);
        public static readonly Clairiere MELEE = new Clairiere(68f, 101f, 12f, 10f);
        public static readonly Clairiere RUINES = new Clairiere(80f, 119f, 9f, 7f);
        public static readonly Clairiere ARENE = new Clairiere(76f, 142f, 15f, 12f);

        static readonly Clairiere[] CLAIRIERES = { FRAPPER, ESQUIVER, MELEE, RUINES, ARENE };

        static readonly Vector2[] JALONS =
        {
            new Vector2(75.5f, 25f), new Vector2(74f, 34f), FRAPPER.centre,
            new Vector2(75f, 61f), ESQUIVER.centre,
            new Vector2(78f, 87f), MELEE.centre,
            new Vector2(72f, 113f), RUINES.centre,
            new Vector2(79f, 129f), ARENE.centre,
        };

        /// <summary>Le chemin, lisse entre les jalons (Catmull-Rom).</summary>
        public static readonly List<Vector2> CHEMIN = Lisser(JALONS, 24);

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

        public static float XDuChemin(float y)
        {
            Vector2 proche = CHEMIN[0];
            foreach (var q in CHEMIN)
                if (Mathf.Abs(q.y - y) < Mathf.Abs(proche.y - y)) proche = q;
            return proche.x;
        }

        static float DistanceAuChemin(Vector2 p)
        {
            float d = float.MaxValue;
            foreach (var q in CHEMIN) d = Mathf.Min(d, (q - p).sqrMagnitude);
            return Mathf.Sqrt(d);
        }

        static bool DansLeCamp(int x, int y) => x >= CAMP_X0 && x <= CAMP_X1 && y <= CAMP_Y1;

        /// <summary>Bords irreguliers : l'auteur ne veut aucune forme geometrique.</summary>
        static bool Libre(int x, int y)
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
        /// Les ennemis de chaque clairiere. Des slimes seuls d'abord (frapper), puis des chargeurs
        /// (esquiver), puis les deux. Poses dans la moitie nord pour que le joueur entre, lise la
        /// consigne, puis soit repere (les mobs poursuivent dans un rayon de 8).
        /// </summary>
        static readonly (string nom, float x, float y)[] ENNEMIS =
        {
            ("Slime", 66f, 49f), ("Slime (1)", 74f, 50f), ("Slime (2)", 69f, 53f), ("Slime (3)", 75f, 46f),

            ("Chomp", 80f, 72f), ("Chomp (1)", 88f, 72f), ("Chomp (2)", 83f, 77f),
            ("Chomp (3)", 90f, 76f), ("Chomp (4)", 86f, 80f), ("Chomp (5)", 80f, 78f),

            ("Slime (4)", 62f, 102f), ("Slime (5)", 74f, 100f), ("Slime (6)", 68f, 108f),
            ("Chomp (6)", 65f, 98f), ("Chomp (7)", 65f, 106f), ("Chomp (8)", 72f, 105f),
            ("Chomp (9)", 61f, 106f), ("Chomp (10)", 74f, 107f),

            ("Slime (8)", 70f, 144f), ("Chomp (12)", 82f, 144f),
            ("ChompSpe1 (12)", 72f, 148f), ("ChompSpe1 (13)", 80f, 148f),
            ("Chomp (11)", 66f, 140f), ("Slime (7)", 86f, 140f),
        };

        /// <summary>Chaque consigne est placee juste avant le moment ou elle sert.</summary>
        static readonly (string nom, float y, float largeur)[] CONSIGNES =
        {
            ("01_deplacement", 14.5f, 4f), ("10_parler", 20f, 12f), ("09_pause", 27f, 12f),
            ("02_attaquer", 33f, 12f), ("03_degats", 41f, 24f), ("06_experience", 52f, 24f),
            ("08_vie", 58f, 12f), ("04_esquive", 64f, 16f), ("12_danger", 69f, 24f),
            ("05_cooldown", 82f, 12f), ("07_niveau", 86f, 12f), ("11_soin", 90f, 14f),
            ("13_approche", 113f, 14f), ("14_ruines", 118f, 20f), ("15_anomalie", 127f, 12f),
            ("16_arene", 134f, 24f),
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
                PlacerLesElements(racines, collision),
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
            // Les clotures et la haie du camp n'avaient AUCUNE collision (deja vrai avec les
            // anciennes murailles) : on les traversait. La porte nord est la seule sortie.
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

        static string PlacerLesElements(GameObject[] racines, Tilemap collision)
        {
            var tous = racines.SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform Trouver(string nom) => tous.FirstOrDefault(t => t.name == nom)
                                             ?? throw new InvalidOperationException("Objet introuvable : " + nom);
            Vector2 origine = collision.CellToWorld(Vector3Int.zero);
            void Placer(Transform t, float x, float y)
            {
                t.position = new Vector3(origine.x + x, origine.y + y, t.position.z);
                EditorUtility.SetDirty(t);
            }

            foreach (var e in ENNEMIS)
            {
                if (!Libre((int)e.x, (int)e.y)) throw new InvalidOperationException(e.nom + " tomberait dans la foret.");
                Placer(Trouver(e.nom), e.x, e.y);
            }

            foreach (var c in CONSIGNES)
            {
                var t = Trouver(c.nom);
                Placer(t, c.y < CAMP_Y1 ? 75.5f : XDuChemin(c.y), c.y);
                var boite = t.GetComponent<BoxCollider2D>();
                boite.offset = Vector2.zero;
                boite.size = new Vector2(c.largeur, c.nom == "01_deplacement" ? 4f : 2.5f);
                EditorUtility.SetDirty(boite);
            }

            // La barre d'arene barre toute l'entree : on ne peut pas la contourner.
            Placer(Trouver("ArenaTrigger"), XDuChemin(132f), 132f);
            Placer(Trouver("Portail_Vers_Village"), ARENE.centre.x, ARENE.centre.y + 3f);

            // La camera s'arretait a 150 sur une carte de 170 : le nord de l'arene restait hors champ.
            var suivi = tous.Select(t => t.GetComponent<SuiviCamera>()).First(s => s != null);
            suivi.coinMax = new Vector2(TAILLE, TAILLE);
            EditorUtility.SetDirty(suivi);

            return $"{ENNEMIS.Length} ennemis et {CONSIGNES.Length} consignes places.";
        }
    }
}
