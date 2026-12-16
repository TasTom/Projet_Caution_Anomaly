using System.Text;
using UnityEditor;
using UnityEngine;

namespace CautionAnomaly.EditorTools
{
    /// <summary>
    /// Banc d'essai : A QUELLE RESOLUTION, ET AVEC QUELLE ECHELLE ?
    ///
    /// LA QUESTION QUI EST REELLEMENT OUVERTE.
    ///
    /// Un sprite plus grand n'est pas automatiquement meilleur. Il y a une CONTRAINTE
    /// D'ECHELLE qui decide de tout : dans un jeu pixel art, un pixel d'art doit occuper un
    /// nombre ENTIER de pixels d'ecran, sinon le moteur doit soit le duplicer, soit en
    /// sauter un — et dans les deux cas le sprite parait mal.
    ///
    /// On mesure donc, au lieu de raisonner dans le vide.
    ///
    ///     1 pixel de SPRITE  = 1,5 u / (resolution x echelle)
    ///     1 unite monde      = 16,875 u de haut pour 1080 px  ->  64 px d'ecran
    ///     donc 1 pixel de sprite = 1,5 / resolution x 64 x echelle px d'ecran
    ///
    /// Pour le joueur (sprite 32, echelle 1,5) : 1,5 / 32 x 64 x 1,5 = **4,5 px d'ecran**.
    /// Ce n'est pas entier non plus — et le jeu marche pourtant. Donc le critere « entier »
    /// est trop strict ici, parce que le PixelPerfectCamera rogne la POSITION de la camera et
    /// que tous les sprites du projet sont a la meme echelle. Ce qui compte vraiment, c'est
    /// que TOUS les sprites d'une scene aient la MEME finesse de pixel, sinon ils se
    /// distingueront l'un de l'autre par la taille des blocs — et ca se voit plus que
    /// n'importe quel defaut de dessin.
    ///
    /// Ce banc mesure donc trois choses, par sprite candidat :
    ///   - sa finesse en pixels d'ecran ;
    ///   - son ecart a celle du joueur ;
    ///   - la taille affichee, qui doit rester 1,5 u.
    /// </summary>
    public static class BancResolution
    {
        /// <summary>Unites monde visibles en hauteur, mesurees (SonderCamera.TailleEffective).</summary>
        const float HAUTEUR_ECRAN = 16.875f;

        /// <summary>Hauteur du rendu en pixels.</summary>
        const int PIXELS_ECRAN = 1080;

        /// <summary>Taille monde de reference des personnages.</summary>
        const float TAILLE_REFERENCE = 1.5f;

        public static string Rapport()
        {
            var sb = new StringBuilder();

            Camera cam = Camera.main;
            float hauteurReelle = cam != null ? SonderCamera.TailleEffectivePublique() * 2f : HAUTEUR_ECRAN;
            float densite = PIXELS_ECRAN / hauteurReelle;   // pixels d'ecran par unite monde

            sb.AppendLine("=== DENSITE DE L'ECRAN ===");
            sb.AppendLine("  " + N(hauteurReelle) + " u visibles pour " + PIXELS_ECRAN + " px");
            sb.AppendLine("  soit " + N(densite) + " px d'ecran par unite monde");
            sb.AppendLine();

            sb.AppendLine("=== LE JOUEUR (reference) ===");
            var joueur = GameObject.FindGameObjectWithTag("Player");
            if (joueur == null)
            {
                sb.AppendLine("  joueur introuvable");
                return sb.ToString();
            }

            float echelleJoueur = joueur.transform.localScale.x;
            var spriteJoueur = SpriteDuJoueur(joueur);

            sb.AppendLine("  sprite " + (spriteJoueur == null ? "?" : spriteJoueur.rect.width + "x" + spriteJoueur.rect.height)
                        + "  PPU " + (spriteJoueur == null ? "?" : N(spriteJoueur.pixelsPerUnit))
                        + "  echelle " + N(echelleJoueur));
            float finesseJoueur = Finesse(spriteJoueur.rect.width, echelleJoueur, densite);
            sb.AppendLine("  => 1 pixel d'art = " + N(finesseJoueur) + " px d'ecran");
            sb.AppendLine();

            sb.AppendLine("=== CANDIDATS ===");
            sb.AppendLine("  " + "resolution".PadRight(12) + "PPU".PadRight(7) + "echelle"
                        + "taille".PadRight(9) + "finesse".PadRight(10) + "ecart au joueur");

            // Les couples a tester. Ce sont les SEULS qui tiennent 1,5 u avec une echelle
            // « ronde » : le rapport resolution/PPU doit donner la bonne taille de depart.
            string[] sprites = { "sage", "sage64_test" };
            string[] noms = { "PNJ 32 (actuel)", "PNJ 64 (natif)" };

            for (int i = 0; i < sprites.Length; i++)
            {
                var s = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Characters/NPC/Sprites/" + sprites[i] + ".png");
                if (s == null) { sb.AppendLine("  " + noms[i] + " : introuvable"); continue; }

                float res = s.rect.width;

                // Pour tenir 1,5 u, echelle = 1,5 / (resolution / PPU).
                float echelle = TAILLE_REFERENCE / (res / 32f);
                float finesse = Finesse(res, echelle, densite);
                float ecart = Mathf.Abs(finesse - finesseJoueur) / finesseJoueur * 100f;

                sb.AppendLine("  " + noms[i].PadRight(18)
                            + N(res).PadRight(7)
                            + N(echelle).PadRight(9)
                            + N(res / 32f * echelle).PadRight(9)
                            + (N(finesse) + " px").PadRight(10)
                            + N(ecart) + " %"
                            + (ecart < 20f ? "   <== compatible" : ""));
            }

            sb.AppendLine();
            sb.AppendLine("Lecture : plus la finesse est PROCHE de celle du joueur, plus le jeu");
            sb.AppendLine("parait coherent. Un sprite deux fois plus fin se voit immediatement");
            sb.AppendLine("a cote du joueur, meme si individuellement il est plus beau.");

            return sb.ToString();
        }

        /// <summary>
        /// La finesse d'un pixel d'art, en pixels d'ecran.
        ///
        /// ATTENTION A LA FORMULE — et l'erreur a ete commise une fois ici, donc elle est
        /// commentee. Un pixel du sprite vaut :
        ///
        ///     1 unite monde  = 1 / (resolution / PPU) unites
        ///                   puis divisee par `resolution` pour un seul pixel
        ///                   puis multipliee par l'echelle et par la densite d'ecran
        ///
        /// soit, en une ligne :
        ///
        ///     finesse = 1 / (resolution / PPU) / resolution x echelle x densite
        ///
        /// La premiere version OUBLIAIT LE `/ resolution` et rendait 96 px pour le joueur.
        /// C'est absurde : 96 px d'ecran pour UN pixel d'art signifierait que le sprite
        /// entier du joueur tiendrait dans un seul pixel. Le chiffre etait assez gros pour
        /// paraitre plausible, ce qui est exactement le risque d'un calcul de ce genre :
        /// une erreur ne s'annonce pas, elle donne un nombre.
        ///
        /// La regle : un calcul de finesse doit toujours pouvoir se CONTROLLER a la main.
        /// Ici : 32 px de sprite sur 96 px d'ecran = 3 px d'ecran par pixel. Le controle
        /// mental et la formule donnent le meme resultat, donc on peut y faire confiance.
        /// </summary>
        static float Finesse(float resolution, float echelle, float densite)
        {
            return 1f / (resolution / 32f) / resolution * echelle * densite;
        }

        static Sprite SpriteDuJoueur(GameObject joueur)
        {
            foreach (var r in joueur.GetComponentsInChildren<SpriteRenderer>(true))
                if (r.sprite != null) return r.sprite;
            return null;
        }

        static string N(float f)
        {
            return f.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
