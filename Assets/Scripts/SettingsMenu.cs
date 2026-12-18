using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

/// <summary>
/// Parametres audio et affichage. Persiste le volume via PlayerPrefs sans jamais forcer le plein ecran au demarrage.
/// </summary>
public class SettingsMenu : MonoBehaviour
{
    public const string CLE_VOLUME = "CautionAnomaly_Volume";

    public AudioMixer audioMixer;
    public Dropdown resolutionDropdown;
    public TMP_Dropdown resolutionDropdownTMP;
    public Slider volumeSlider;
    public Toggle fullScreenToggle;

    Resolution[] resolutions;

    public void Start()
    {
        // Restaure le volume sauvegarde (0.8 par defaut).
        float vol = PlayerPrefs.GetFloat(CLE_VOLUME, 0.8f);
        if (volumeSlider != null)
        {
            volumeSlider.SetValueWithoutNotify(vol);
        }
        SetVolume(vol);

        if (fullScreenToggle != null)
        {
            fullScreenToggle.SetValueWithoutNotify(Screen.fullScreen);
        }

        resolutions = Screen.resolutions
            .Select(r => new Resolution { width = r.width, height = r.height })
            .Distinct()
            .ToArray();

        if (resolutionDropdown == null && resolutionDropdownTMP == null)
        {
            return;
        }

        List<string> options = new List<string>();
        int currentResolutionIndex = 0;

        for (int i = 0; i < resolutions.Length; i++)
        {
            string option = resolutions[i].width + "x" + resolutions[i].height;
            options.Add(option);
            if (resolutions[i].width == Screen.width && resolutions[i].height == Screen.height)
            {
                currentResolutionIndex = i;
            }
        }

        if (resolutionDropdown != null)
        {
            resolutionDropdown.ClearOptions();
            resolutionDropdown.AddOptions(options);
            resolutionDropdown.value = currentResolutionIndex;
            resolutionDropdown.RefreshShownValue();
        }
        if (resolutionDropdownTMP != null)
        {
            resolutionDropdownTMP.ClearOptions();
            resolutionDropdownTMP.AddOptions(options);
            resolutionDropdownTMP.value = currentResolutionIndex;
            resolutionDropdownTMP.RefreshShownValue();
        }
        // Corrige : ne force PLUS Screen.fullScreen = true a chaque ouverture de scene.
    }

    public void SetVolume(float volume)
    {
        float v = Mathf.Clamp(volume, 0.0001f, 1f);
        PlayerPrefs.SetFloat(CLE_VOLUME, v);
        if (audioMixer == null)
        {
            return;
        }

        float dB = v > 0.0002f ? Mathf.Log10(v) * 20f : -80f;
        audioMixer.SetFloat("volume", dB);
    }

    public void SetFullScreen(bool isFullScreen)
    {
        Screen.fullScreen = isFullScreen;
    }

    public void SetResolution(int resolutionIndex)
    {
        if (resolutions == null || resolutionIndex < 0 || resolutionIndex >= resolutions.Length)
        {
            return;
        }

        Resolution resolution = resolutions[resolutionIndex];
        Screen.SetResolution(resolution.width, resolution.height, Screen.fullScreen);
    }
}
