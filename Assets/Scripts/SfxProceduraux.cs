using UnityEngine;

/// <summary>
/// Synthetiseur leger d'effets sonores pixel-art generes en memoire (AudioClip.Create).
/// Comble l'absence totale de clips SFX dans le projet sans ajouter aucun binaire lourd et
/// fonctionne en natif sur WebGL comme sur Desktop.
/// </summary>
public class SfxProceduraux : MonoBehaviour
{
    public static SfxProceduraux instance;

    private AudioSource source;
    private AudioClip clipEpee;
    private AudioClip clipImpact;
    private AudioClip clipMortMob;
    private AudioClip clipEsquive;
    private AudioClip clipDegatJoueur;
    private AudioClip clipNiveau;
    private AudioClip clipDialogue;
    private AudioClip clipClic;
    private AudioClip clipPortail;
    private AudioClip clipVictoire;

    private static SfxProceduraux Assurer()
    {
        if (!Application.isPlaying) return null;
        if (instance != null) return instance;

        var go = new GameObject("SfxProceduraux_Audio");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SfxProceduraux>();
        instance.Initialiser();
        return instance;
    }

    private void Initialiser()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;

        clipEpee        = CreerBalayageBruit(0.11f, 920f, 240f, 0.42f, 0.35f);
        clipImpact      = CreerBalayageBruit(0.13f, 260f, 75f,  0.65f, 0.45f);
        clipMortMob     = CreerBalayageBruit(0.22f, 420f, 95f,  0.55f, 0.30f);
        clipEsquive     = CreerBalayageBruit(0.14f, 340f, 680f, 0.30f, 0.55f);
        clipDegatJoueur = CreerBalayageBruit(0.20f, 190f, 62f,  0.68f, 0.38f);
        clipDialogue    = CreerTonPur(0.045f, 520f, 560f, 0.22f);
        clipClic        = CreerTonPur(0.055f, 680f, 840f, 0.28f);
        clipNiveau      = CreerArpege(new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.085f, 0.35f);
        clipVictoire    = CreerArpege(new[] { 392.0f, 523.25f, 659.25f, 783.99f, 1046.5f }, 0.11f, 0.36f);
        clipPortail     = CreerArpege(new[] { 330.0f, 440.0f, 587.33f, 880.0f }, 0.09f, 0.32f);
    }

    private void Jouer(AudioClip clip, float volume, float pitchVar = 0.08f)
    {
        if (source == null || clip == null) return;
        float volGlobal = PlayerPrefs.GetFloat(SettingsMenu.CLE_VOLUME, 0.8f);
        source.pitch = 1f + Random.Range(-pitchVar, pitchVar);
        source.PlayOneShot(clip, Mathf.Clamp01(volume * volGlobal));
    }

    public static void JouerCoupEpee()       { var s = Assurer(); if (s != null) s.Jouer(s.clipEpee, 0.55f, 0.10f); }
    public static void JouerImpactMob()      { var s = Assurer(); if (s != null) s.Jouer(s.clipImpact, 0.72f, 0.12f); }
    public static void JouerMortMob()        { var s = Assurer(); if (s != null) s.Jouer(s.clipMortMob, 0.65f, 0.10f); }
    public static void JouerEsquive()        { var s = Assurer(); if (s != null) s.Jouer(s.clipEsquive, 0.45f, 0.08f); }
    public static void JouerDegatJoueur()    { var s = Assurer(); if (s != null) s.Jouer(s.clipDegatJoueur, 0.78f, 0.06f); }
    public static void JouerMonteeNiveau()   { var s = Assurer(); if (s != null) s.Jouer(s.clipNiveau, 0.65f, 0.02f); }
    public static void JouerVictoire()       { var s = Assurer(); if (s != null) s.Jouer(s.clipVictoire, 0.65f, 0.01f); }
    public static void JouerPortail()        { var s = Assurer(); if (s != null) s.Jouer(s.clipPortail, 0.60f, 0.02f); }
    public static void JouerClicUi()         { var s = Assurer(); if (s != null) s.Jouer(s.clipClic, 0.45f, 0.04f); }
    public static void JouerDialogueBip(float v = 0.45f) { var s = Assurer(); if (s != null) s.Jouer(s.clipDialogue, v, 0.14f); }

    private static AudioClip CreerTonPur(float duree, float f0, float f1, float amp)
    {
        const int sr = 22050;
        int n = Mathf.Max(64, Mathf.RoundToInt(sr * duree));
        float[] data = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float freq = Mathf.Lerp(f0, f1, t);
            phase += 2f * Mathf.PI * freq / sr;
            float env = Mathf.Sin(Mathf.PI * t);
            data[i] = Mathf.Sin(phase) * env * amp;
        }
        var clip = AudioClip.Create("sfx_ton", n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreerBalayageBruit(float duree, float f0, float f1, float amp, float mixBruit)
    {
        const int sr = 22050;
        int n = Mathf.Max(64, Mathf.RoundToInt(sr * duree));
        float[] data = new float[n];
        float phase = 0f;
        System.Random rng = new System.Random(Mathf.RoundToInt(f0 * 17f + duree * 1000f));
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float freq = Mathf.Lerp(f0, f1, t * t);
            phase += 2f * Mathf.PI * freq / sr;
            float env = Mathf.Pow(1f - t, 1.5f) * Mathf.Min(1f, t * 18f);
            float onde = Mathf.Sin(phase) * (1f - mixBruit) + ((float)rng.NextDouble() * 2f - 1f) * mixBruit;
            data[i] = onde * env * amp;
        }
        var clip = AudioClip.Create("sfx_impact", n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreerArpege(float[] notes, float dureeNote, float amp)
    {
        const int sr = 22050;
        int parNote = Mathf.Max(64, Mathf.RoundToInt(sr * dureeNote));
        int total = parNote * notes.Length;
        float[] data = new float[total];
        for (int k = 0; k < notes.Length; k++)
        {
            float phase = 0f;
            float freq = notes[k];
            for (int i = 0; i < parNote; i++)
            {
                float t = i / (float)parNote;
                phase += 2f * Mathf.PI * freq / sr;
                float env = Mathf.Pow(1f - t, 1.1f) * Mathf.Min(1f, t * 20f);
                float sample = (Mathf.Sin(phase) * 0.75f + Mathf.Sin(phase * 2f) * 0.25f) * env * amp;
                data[k * parNote + i] = sample;
            }
        }
        var clip = AudioClip.Create("sfx_arpege", total, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }
}
