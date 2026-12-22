using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Audio;

public class OptionsMenuUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject optionsPanel;
    [SerializeField] private GameObject joystickArea;

    [Header("Sliders")]
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider sfxSlider;
    [SerializeField] private Slider voiceSlider;

    [Header("Audio")]
    [SerializeField] private AudioMixer audioMixer;

    [Header("Settings")]
    [SerializeField] private bool pauseGameplay = true;

    private const string MusicKey = "Settings_Music";
    private const string SFXKey = "Settings_SFX";
    private const string VoiceKey = "Settings_Voice";

    private float savedMusic = 1f;
    private float savedSFX = 1f;
    private float savedVoice = 1f;

    private float previousTimeScale;
    private bool previousJoystickState;
    private bool pausedByMenu;

    public bool IsOpen { get; private set; }
    private bool initialized;
    private readonly HashSet<string> failedParameters = new HashSet<string>();

    private void Awake()
    {
        // Both UI and gameplay SFX must use the exact same mixer asset.
        if (audioMixer == null)
            audioMixer = Resources.Load<AudioMixer>("GameAudio");
        if (audioMixer != null)
            SoundPlayer.ConfigureMixer(audioMixer);
        else
            Debug.LogError("[OptionsMenuUI] GameAudio mixer is not assigned.", this);

        if (optionsPanel != null)
            optionsPanel.SetActive(false);
    }

    private void Start()
    {
        if (musicSlider == null ||
            sfxSlider == null ||
            voiceSlider == null)
        {
            Debug.LogError(
                "[OptionsMenuUI] Slider references missing.",
                this
            );

            enabled = false;
            return;
        }

        LoadSettings();
        initialized = true;

        musicSlider.onValueChanged.AddListener(
            SetMusicVolume
        );

        sfxSlider.onValueChanged.AddListener(
            SetSFXVolume
        );

        voiceSlider.onValueChanged.AddListener(
            SetVoiceVolume
        );
    }

    public void OpenOptions()
    {
        if (!initialized || !isActiveAndEnabled ||
            IsOpen ||
            optionsPanel == null)
            return;

        IsOpen = true;

        musicSlider.SetValueWithoutNotify(savedMusic);
        sfxSlider.SetValueWithoutNotify(savedSFX);
        voiceSlider.SetValueWithoutNotify(savedVoice);

        if (joystickArea != null)
        {
            previousJoystickState =
                joystickArea.activeSelf;

            joystickArea.SetActive(false);
        }

        if (pauseGameplay)
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            pausedByMenu = true;
        }

        optionsPanel.SetActive(true);
    }

    public void Confirm()
    {
        if (!IsOpen)
            return;

        savedMusic = musicSlider.value;
        savedSFX = sfxSlider.value;
        savedVoice = voiceSlider.value;

        PlayerPrefs.SetFloat(MusicKey, savedMusic);
        PlayerPrefs.SetFloat(SFXKey, savedSFX);
        PlayerPrefs.SetFloat(VoiceKey, savedVoice);

        PlayerPrefs.Save();
        ApplySavedVolumes();

        ClosePanel();
    }

    public void Cancel()
    {
        if (!IsOpen)
            return;

        musicSlider.SetValueWithoutNotify(savedMusic);
        sfxSlider.SetValueWithoutNotify(savedSFX);
        voiceSlider.SetValueWithoutNotify(savedVoice);

        ApplySavedVolumes();

        ClosePanel();
    }

    public void CloseOptions()
    {
        Cancel();
    }

    private void ClosePanel()
    {
        IsOpen = false;

        if (optionsPanel != null)
            optionsPanel.SetActive(false);

        if (joystickArea != null)
            joystickArea.SetActive(
                previousJoystickState
            );

        if (pausedByMenu)
        {
            Time.timeScale = previousTimeScale;
            pausedByMenu = false;
        }
    }

    private void LoadSettings()
    {
        savedMusic = Mathf.Clamp01(
            PlayerPrefs.GetFloat(MusicKey, 1f)
        );

        savedSFX = Mathf.Clamp01(
            PlayerPrefs.GetFloat(SFXKey, 1f)
        );

        savedVoice = Mathf.Clamp01(
            PlayerPrefs.GetFloat(VoiceKey, 1f)
        );

        musicSlider.SetValueWithoutNotify(savedMusic);
        sfxSlider.SetValueWithoutNotify(savedSFX);
        voiceSlider.SetValueWithoutNotify(savedVoice);

        ApplySavedVolumes();
    }

    private void ApplySavedVolumes()
    {
        SetMusicVolume(savedMusic);
        SetSFXVolume(savedSFX);
        SetVoiceVolume(savedVoice);
    }

    public void SetMusicVolume(float value)
    {
        SetMixerVolume("MusicVolume", value);
    }

    public void SetSFXVolume(float value)
    {
        SetMixerVolume("SFXVolume", value);
    }

    public void SetVoiceVolume(float value)
    {
        SetMixerVolume("VoiceVolume", value);
    }

    private void SetMixerVolume(
        string parameterName,
        float value
    )
    {
        if (audioMixer == null)
            return;

        value = Mathf.Clamp01(value);
        float volumeDB = value <= 0.0001f
            ? -80f
            : Mathf.Log10(value) * 20f;

        if (!audioMixer.SetFloat(parameterName, volumeDB))
        {
            if (failedParameters.Add(parameterName))
                Debug.LogWarning("[OptionsMenuUI] Unable to set exposed mixer parameter: " +
                                 parameterName, this);
        }
        else
        {
            failedParameters.Remove(parameterName);
        }
    }

    private void OnDisable()
    {
        if (IsOpen)
            Cancel();
    }

    private void OnDestroy()
    {
        if (musicSlider != null)
            musicSlider.onValueChanged.RemoveListener(
                SetMusicVolume
            );

        if (sfxSlider != null)
            sfxSlider.onValueChanged.RemoveListener(
                SetSFXVolume
            );

        if (voiceSlider != null)
            voiceSlider.onValueChanged.RemoveListener(
                SetVoiceVolume
            );
    }
}