using System.Text;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Sonde : QUE SONT LES PERSONNAGES, reellement ?
    ///
    /// La question n'est pas academique — elle decide de ce qu'on peut refaire et avec
    /// quels outils. Un sprite STATIQUE et un sprite ANIME multipose ne sont pas le meme
    /// probleme : le premier se dessine, le second exige une coherence entre les poses que
    /// la generation d'image ne sait pas produire.
    ///
    /// On mesure donc, pour chaque famille :
    ///   - la resolution reelle du sprite (et non la taille affichee) ;
    ///   - le nombre de SPRITE RENDERERS, car un personnage en 4 directions = 4 rendus,
    ///     souvent enfants d'un meme objet ;
    ///   - la presence d'un ANIMATOR, qui distingue le sprite anime du sprite fixe ;
    ///   - le nombre de sprites distincts, qui dit si le personnage a vraiment plusieurs
    ///     images ou si les 2 fichiers du dossier sont la meme image en double.
    /// </summary>
    public static class SonderPersonnages
    {
        public static string Rapport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== PERSONNAGES : SPRITES REELS ET ANIMATION ===");
            sb.AppendLine();
            // --- Le joueur ---
            var joueur = GameObject.FindGameObjectWithTag("Player");
            if (joueur != null) Decrire(sb, "JOUEUR", joueur.transform);
            else sb.AppendLine("JOUEUR : introuvable (tag).");

            sb.AppendLine();

            // --- Les PNJ ---
            var pnj = new System.Collections.Generic.List<GameObject>();
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include,
                                                                    FindObjectsSortMode.None))
                if (go.name.StartsWith("NPC_")) pnj.Add(go);

            pnj.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            sb.AppendLine("--- PNJ (" + pnj.Count + ") ---");
            foreach (var go in pnj) Decrire(sb, "  " + go.name, go.transform);

            sb.AppendLine();
            sb.AppendLine(Mobs());

            sb.AppendLine();
            sb.AppendLine(Comparaison());
            return sb.ToString();
        }

        /// <summary>
        /// La comparaison qui compte : la TAILLE AFFICHEE de chaque famille, et surtout
        /// l'ECART avec le joueur.
        ///
        /// Pourquoi c'est la bonne mesure, et pourquoi elle a ete ajoutee tard. Une capture
        /// du camp a montre des PNJ qui paraissaient « moins detailles » que le joueur. Le
        /// reflexe est d'aller chercher un probleme d'asset — un sprite mal genere, une
        /// reduction qui a mange des details. C'est FAUX, et voila pourquoi la mesure est
        /// indispensable : a taille egale, deux sprites de meme style se lisent pareil.
        ///
        /// Or les tailles ne sont pas egales. Un personnage qui occupe 8,9 % de l'ecran et un
        /// autre 11,25 % n'ont pas le meme nombre de pixels a l'ecran : le second en a 26 %
        /// de plus. Il parait « plus detaille » sans l'etre, et le reproche tombe sur l'asset
        /// alors que la cause est une echelle.
        ///
        /// C'est la meme famille de faute que le cadrage camera, ou une impression visuelle
        /// (« trop large ») a failli entrainer une correction qui n'avait rien a voir.
        /// </summary>
        static string Comparaison()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== COMPARAISON DES TAILLES AFFICHEES ===");

            var joueur = GameObject.FindGameObjectWithTag("Player");
            if (joueur == null) { sb.AppendLine("  joueur introuvable"); return sb.ToString(); }

            float hauteurEcran = SonderCamera.TailleEffectivePublique() * 2f;

            float refJoueur = Hauteur(joueur.transform);
            if (refJoueur <= 0f) { sb.AppendLine("  joueur sans sprite"); return sb.ToString(); }

            // La meme mesure, ramenee en pourcentage de l'ecran : c'est la seule unite
            // qui rend deux familles comparables sans connaitre leur taille de sprite.
            float partJoueur = 100f * refJoueur / hauteurEcran;
            sb.AppendLine("  hauteur d'ecran : " + N(hauteurEcran) + " u");
            sb.AppendLine();
            sb.AppendLine("  " + "famille".PadRight(20) + "hauteur".PadRight(12)
                        + "% de l'ecran".PadRight(15) + "ecart au joueur");

            sb.AppendLine("  " + "JOUEUR".PadRight(20) + N(refJoueur).PadRight(12)
                        + (N(partJoueur) + " %").PadRight(15) + "reference");

            // Les PNJ : on prend le premier, et on signale s'ils divergent entre eux —
            // deux PNJ de tailles differentes_passeraient inapercus jusqu'a les avoir
            // compares.
            var pnj = new System.Collections.Generic.List<GameObject>();
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include,
                                                                    FindObjectsSortMode.None))
                if (go.name.StartsWith("NPC_")) pnj.Add(go);
            pnj.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            float minPnj = float.MaxValue, maxPnj = 0f;

            foreach (var go in pnj)
            {
                float h = Hauteur(go.transform);
                if (h <= 0f) continue;

                float part = 100f * h / hauteurEcran;
                if (part < minPnj) minPnj = part;
                if (part > maxPnj) maxPnj = part;

                sb.AppendLine("  " + go.name.PadRight(20) + N(h).PadRight(12)
                            + (N(part) + " %").PadRight(15)
                            + Signe(100f * (h - refJoueur) / refJoueur) + " %");
            }

            // Les mobs, en moyenne : ils sont 24, tous au meme modele.
            var mobs = new System.Collections.Generic.List<float>();
            foreach (var m in Object.FindObjectsByType<MobHealth>(FindObjectsInactive.Include))
            {
                float h = Hauteur(m.transform);
                if (h > 0f) mobs.Add(h);
            }

            if (mobs.Count > 0)
            {
                float moy = 0f;
                foreach (float h in mobs) moy += h;
                moy /= mobs.Count;

                sb.AppendLine("  " + "MOBS (moyenne, " + mobs.Count + ")".PadRight(20)
                            + N(moy).PadRight(12)
                            + (N(100f * moy / hauteurEcran) + " %").PadRight(15)
                            + Signe(100f * (moy - refJoueur) / refJoueur) + " %");
            }

            if (pnj.Count > 0 && maxPnj - minPnj > 0.05f)
                sb.AppendLine("  note : les PNJ varient entre " + N(minPnj) + " et " + N(maxPnj)
                            + " % — ils devraient tous faire la meme taille.");

            return sb.ToString();
        }

        static string Signe(float v)
        {
            return (v >= 0f ? "+" : "") + N(v);
        }

        /// <summary>La hauteur affichee en unites monde, mesuree par les bounds des rendus.</summary>
        static float Hauteur(Transform t)
        {
            var rendus = t.GetComponentsInChildren<SpriteRenderer>(true);
            if (rendus.Length == 0) return 0f;

            bool premier = true;
            Bounds union = default(Bounds);
            foreach (var r in rendus)
            {
                if (premier) { union = r.bounds; premier = false; }
                else union.Encapsulate(r.bounds);
            }

            return union.size.y;
        }

        static void Decrire(StringBuilder sb, string etiquette, Transform t)
        {
            var rendus = t.GetComponentsInChildren<SpriteRenderer>(true);
            var sprites = new System.Collections.Generic.List<Sprite>();
            foreach (var r in rendus)
                if (r.sprite != null && !sprites.Contains(r.sprite)) sprites.Add(r.sprite);

            var animator = t.GetComponentInChildren<Animator>(true);

            string resolution = sprites.Count > 0
                ? sprites[0].rect.width + "x" + sprites[0].rect.height
                : "AUCUN";

            string ppu = sprites.Count > 0 ? N(sprites[0].pixelsPerUnit) : "-";

            sb.AppendLine(etiquette.PadRight(20)
                        + " rendus " + rendus.Length.ToString().PadLeft(2)
                        + "  sprites " + sprites.Count.ToString().PadLeft(2)
                        + "  " + resolution.PadRight(10)
                        + " PPU " + ppu.PadRight(5)
                        + "  Animator " + (animator != null ? "OUI" : "non")
                        + "  taille " + Taille(t));
        }

        /// <summary>La taille affichee, qui est ce que le joueur voit — et non la resolution du sprite.</summary>
        static string Taille(Transform t)
        {
            var rendus = t.GetComponentsInChildren<SpriteRenderer>(true);
            if (rendus.Length == 0) return "-";

            bool premier = true;
            Bounds union = default(Bounds);
            foreach (var r in rendus)
            {
                if (premier) { union = r.bounds; premier = false; }
                else union.Encapsulate(r.bounds);
            }

            return N(union.size.x) + " x " + N(union.size.y) + " u";
        }

        static string Mobs()
        {
            var sb = new StringBuilder();
            sb.AppendLine("--- MOBS (par composant MobHealth) ---");

            var sante = Object.FindObjectsByType<MobHealth>(FindObjectsInactive.Include);
            var vus = new System.Collections.Generic.HashSet<string>();
            int total = 0;

            foreach (var m in sante)
            {
                total++;
                if (!vus.Add(m.gameObject.name)) continue;
                Decrire(sb, "  " + m.gameObject.name, m.transform);
            }

            sb.AppendLine("  (" + total + " mobs en tout, " + vus.Count + " modeles distincts)");
            return sb.ToString();
        }

        static string N(float f)
        {
            return f.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
