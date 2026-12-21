using Cainos.PixelArtTopDown_Basic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pilote la jauge de recharge d'esquive dans le bloc statut du HUD.
/// Se branche automatiquement sur PlayerMovement.instance : fonctionne aussi bien
/// sur HUD_Jeu.prefab (Village, ForetPourpre, LeBornage) que sur le HUD du Tuto.
/// </summary>
public class HudEsquive : MonoBehaviour
{
    public RectTransform fillRect;
    public Image fillImage;
    public TMP_Text labelTMP;
    public Text labelLegacy;

    private static readonly Color CouleurPrete = new Color(0.42f, 0.88f, 0.94f, 1f);
    private static readonly Color CouleurRecharge = new Color(0.32f, 0.50f, 0.64f, 0.95f);
    private static readonly Color CouleurActive = new Color(1.00f, 0.94f, 0.72f, 1f);
    private static readonly Color CouleurFlash = new Color(0.88f, 0.99f, 1.00f, 1f);
    private static readonly Color LabelPret = new Color(0.82f, 0.95f, 0.98f, 1f);
    private static readonly Color LabelRecharge = new Color(0.62f, 0.66f, 0.72f, 0.88f);

    private bool etaitPrete = true;
    private float flashTimer;

    private void LateUpdate()
    {
        var pm = PlayerMovement.instance;
        float fraction = pm != null ? pm.FractionEsquivePrete : 1f;
        bool active = pm != null && pm.EstEnEsquive;
        bool prete = !active && fraction >= 0.999f;

        if (prete && !etaitPrete)
            flashTimer = 0.22f;
        etaitPrete = prete;

        if (flashTimer > 0f)
            flashTimer = Mathf.Max(0f, flashTimer - Time.unscaledDeltaTime);

        if (fillRect != null)
        {
            float aff = active ? 1f : Mathf.Clamp01(fraction);
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(aff, 1f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
        }

        if (fillImage != null)
        {
            if (active)
                fillImage.color = CouleurActive;
            else if (prete)
                fillImage.color = flashTimer > 0f
                    ? Color.Lerp(CouleurPrete, CouleurFlash, flashTimer / 0.22f)
                    : CouleurPrete;
            else
                fillImage.color = CouleurRecharge;
        }

        Color cLabel = active ? CouleurActive : (prete ? LabelPret : LabelRecharge);
        if (labelTMP != null) labelTMP.color = cLabel;
        if (labelLegacy != null) labelLegacy.color = cLabel;
    }
}
