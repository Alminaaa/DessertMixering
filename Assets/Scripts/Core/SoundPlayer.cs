using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Plays short 2D sound effects at full volume (no distance fade).
/// Created automatically the first time it is used. No setup needed.
///
/// Usage: SoundPlayer.Play(clip, volume, pitchVariation);
/// </summary>
public class SoundPlayer : MonoBehaviour
{
    private const int PoolSize = 12;

    private static SoundPlayer instance;
    private static bool isQuitting;
    private static AudioMixer configuredMixer;
    private static AudioMixerGroup configuredSfxGroup;
    private static bool warnedMissingGroup;

    private AudioSource[] sources;
    private int nextIndex;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        isQuitting = false;
        configuredMixer = null;
        configuredSfxGroup = null;
        warnedMissingGroup = false;
        Application.quitting -= OnQuitting;
        Application.quitting += OnQuitting;
    }

    private static void OnQuitting()
    {
        isQuitting = true;
    }

    /// <summary>
    /// Uses the mixer assigned in OptionsMenuUI, even when it is outside Resources.
    /// Existing and future pooled sources share its SFX group.
    /// </summary>
    public static void ConfigureMixer(AudioMixer mixer)
    {
        if (mixer == null) return;

        configuredMixer = mixer;
        configuredSfxGroup = FindSfxGroup(mixer);
        warnedMissingGroup = false;

        if (instance != null)
            instance.ApplyMixerGroup();
    }

    private static AudioMixerGroup FindSfxGroup(AudioMixer mixer)
    {
        if (mixer == null) return null;
        foreach (AudioMixerGroup group in mixer.FindMatchingGroups("SFX"))
        {
            if (group != null && group.name == "SFX") return group;
        }
        return null;
    }

    private void ApplyMixerGroup()
    {
        if (sources == null) return;
        foreach (AudioSource source in sources)
            if (source != null) source.outputAudioMixerGroup = configuredSfxGroup;
    }

    /// <summary>
    /// Plays a sound once.
    /// pitchVariation 0.05 = pitch changes randomly by +-5%, so repeated sounds feel less robotic.
    /// </summary>
    public static void Play(AudioClip clip, float volume = 1f, float pitchVariation = 0f)
    {
        if (clip == null || isQuitting)
            return;

        if (instance == null)
            CreateInstance();

        instance.PlayInternal(clip, volume, pitchVariation);
    }

    private static void CreateInstance()
    {
        GameObject go = new GameObject("[SoundPlayer]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SoundPlayer>();
    }

    private void Awake()
    {
        sources = new AudioSource[PoolSize];

        // Standalone test scenes may not have an OptionsMenuUI.
        if (configuredMixer == null)
            ConfigureMixer(Resources.Load<AudioMixer>("GameAudio"));

        for (int i = 0; i < PoolSize; i++)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.outputAudioMixerGroup = configuredSfxGroup;
            sources[i] = source;
        }
    }

    private void PlayInternal(AudioClip clip, float volume, float pitchVariation)
    {
        if (configuredSfxGroup == null && !warnedMissingGroup)
        {
            warnedMissingGroup = true;
            Debug.LogWarning("[SoundPlayer] No SFX mixer group found. " +
                             "Assign GameAudio in OptionsMenuUI or use Resources/GameAudio.", this);
        }

        AudioSource source = sources[nextIndex];
        nextIndex = (nextIndex + 1) % PoolSize;

        source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        source.PlayOneShot(clip, volume);
    }
}