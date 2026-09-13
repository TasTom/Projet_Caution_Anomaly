using UnityEngine;

namespace CautionAnomaly.Effets
{
    /// <summary>
    /// Fait pulser le coeur de l'anomalie : respiration lente de l'echelle, de la
    /// luminosite et de la teinte. L'anomalie doit sembler vivante, pas posee la.
    ///
    /// Le script fonctionne aussi sans lumiere additionnelle : la teinte et
    /// l'echelle suffisent a attirer l'oeil meme a distance.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class AnomalyPulse : MonoBehaviour
    {
        [Header("Respiration")]
        [Tooltip("Amplitude de la variation d'echelle (0.06 = +-6%).")]
        public float amplitudeEchelle = 0.07f;

        [Tooltip("Vitesse de la pulsation, en cycles par seconde.")]
        public float vitesse = 0.55f;

        [Header("Couleur")]
        [Tooltip("Couleur au repos.")]
        public Color couleurRepos = new Color(1f, 1f, 1f, 1f);

        [Tooltip("Couleur au pic de la pulsation.")]
        public Color couleurPic = new Color(1f, 0.72f, 1f, 1f);

        [Header("Rotation lente des eclats")]
        [Tooltip("Vitesse de rotation en degres par seconde. 0 pour desactiver.")]
        public float rotation = 6f;

        [Tooltip("Si vrai, les eclats enfants tournent autour du coeur.")]
        public bool faireTournerLesEnfants = true;

        private SpriteRenderer rendu;
        private Light lumiere;
        private float baseEchelle = 1f;
        private float phase;
        private Transform[] enfants;

        private void Awake()
        {
            rendu = GetComponent<SpriteRenderer>();
            lumiere = GetComponentInParent<Light>();
            baseEchelle = transform.localScale.x;
            phase = Random.Range(0f, 10f);

            // Les eclats : tous les SpriteRenderer freres sauf nous.
            var tous = GetComponentsInChildren<SpriteRenderer>(true);
            var liste = new System.Collections.Generic.List<Transform>();
            foreach (var r in tous)
                if (r.transform != transform) liste.Add(r.transform);
            enfants = liste.ToArray();
        }

        private void Update()
        {
            if (rendu == null) return;

            // On utilise le temps non mis a l'echelle : l'anomalie continue de pulser
            // meme quand le jeu est en pause, ce qui la rend plus inquietante.
            float t = Time.unscaledTime * vitesse + phase;
            float onde = (Mathf.Sin(t * Mathf.PI * 2f) + 1f) * 0.5f;   // 0..1

            float e = baseEchelle * (1f + (onde - 0.5f) * 2f * amplitudeEchelle);
            transform.localScale = new Vector3(e, e, 1f);
            rendu.color = Color.Lerp(couleurRepos, couleurPic, onde);

            if (lumiere != null)
                lumiere.intensity = Mathf.Lerp(1.6f, 3.0f, onde);

            if (faireTournerLesEnfants && enfants != null && enfants.Length > 0)
            {
                float pas = rotation * Time.unscaledDeltaTime;
                for (int i = 0; i < enfants.Length; i++)
                {
                    if (enfants[i] == null) continue;
                    enfants[i].Rotate(0f, 0f, pas * (i % 2 == 0 ? 1f : -1f));
                    enfants[i].localPosition = Quaternion.Euler(0f, 0f, pas) * enfants[i].localPosition;
                }
            }
        }
    }
}
