using UnityEngine;

/// <summary>
/// Donne une vie douce aux lanternes et aux habitants du village sans alourdir
/// le rendu WebGL : pulsation lente des halos de lumière chaude et légère
/// respiration verticale des PNJ.
/// </summary>
public class AmbianceVillage : MonoBehaviour
{
    public enum Mode { HaloLanterne, RespirationPnj }

    public Mode mode = Mode.HaloLanterne;
    public float amplitude = 0.06f;
    public float frequence = 1.6f;
    public float dephasage = 0f;

    Vector3 positionBase;
    Vector3 echelleBase;
    SpriteRenderer rendu;
    float alphaBase;

    void Start()
    {
        positionBase = transform.localPosition;
        echelleBase = transform.localScale;
        rendu = GetComponent<SpriteRenderer>();
        if (rendu != null) alphaBase = rendu.color.a;
    }

    void Update()
    {
        float onde = Mathf.Sin(Time.time * frequence + dephasage);
        if (mode == Mode.HaloLanterne)
        {
            float facteur = 1f + onde * amplitude;
            transform.localScale = echelleBase * facteur;
            if (rendu != null)
            {
                Color c = rendu.color;
                c.a = Mathf.Clamp01(alphaBase * (1f + onde * amplitude * 1.4f));
                rendu.color = c;
            }
        }
        else
        {
            // Micro-respiration pixel-art subtile (étirement vertical très discret)
            float sy = 1f + onde * amplitude;
            float sx = 1f - onde * amplitude * 0.45f;
            transform.localScale = new Vector3(echelleBase.x * sx, echelleBase.y * sy, echelleBase.z);
            transform.localPosition = positionBase;
        }
    }
}
