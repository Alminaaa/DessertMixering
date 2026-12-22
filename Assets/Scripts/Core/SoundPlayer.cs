using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Plays short sound effects. Created automatically the first time it is used. No setup needed.
///
/// Usage:
///   SoundPlayer.Play(clip, volume, pitchVariation);            2D, always full volume (UI, pickups)
///   SoundPlayer.PlayAt(clip, position, volume, pitchVariation); from a place in the world:
///       full volume near the camera, quieter further away, silent past SpatialMaxDistance.
/// </summary>
public class SoundPlayer : MonoBehaviour
{
    private const int PoolSize = 12;
    private const int SpatialPoolSize = 10;

    /// <summary>Full volume inside this distance (world units). Set by SpatialAudioSettings.</summary>
    public static float SpatialMinDistance = 3f;

    /// <summary>Silent beyond this distance (world units). Set by SpatialAudioSettings.</summary>
    public static float SpatialMaxDistance = 12f;

    private static SoundPlayer instance;
    private static bool isQuitting;
    private static AudioMixer configuredMixer;
    private static AudioMixerGroup configuredSfxGroup;
    private static bool warnedMissingGroup;

    private AudioSource[] sources;
    private int nextIndex;
    private AudioSource[] spatialSources;
    private int nextSpatialIndex;
    private AudioListener listener;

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

        if (spatialSources == null) return;
        foreach (AudioSource source in spatialSources)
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

    /// <summary>
    /// Plays a sound once from a world position. Louder when the camera is close.
    /// </summary>
    public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f, float pitchVariation = 0f)
    {
        if (clip == null || isQuitting)
            return;

        if (instance == null)
            CreateInstance();

        instance.PlayAtInternal(clip, position, volume, pitchVariation);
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

        // Each world sound needs its own object so it can sit at the sound's position.
        spatialSources = new AudioSource[SpatialPoolSize];

        for (int i = 0; i < SpatialPoolSize; i++)
        {
            GameObject child = new GameObject("Spatial" + i);
            child.transform.SetParent(transform, false);

            AudioSource source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.outputAudioMixerGroup = configuredSfxGroup;
            spatialSources[i] = source;
        }
    }

    private void PlayAtInternal(AudioClip clip, Vector3 position, float volume, float pitchVariation)
    {
        if (listener == null || !listener.isActiveAndEnabled)
            listener = FindAnyObjectByType<AudioListener>();

        // The camera stands back on the z axis. Put the sound at the listener's depth
        // so only the distance on the map counts.
        if (listener != null)
            position.z = listener.transform.position.z;

        AudioSource source = spatialSources[nextSpatialIndex];
        nextSpatialIndex = (nextSpatialIndex + 1) % SpatialPoolSize;

        source.minDistance = Mathf.Max(0.01f, SpatialMinDistance);
        source.maxDistance = Mathf.Max(source.minDistance + 0.01f, SpatialMaxDistance);
        source.transform.position = position;
        source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        source.PlayOneShot(clip, volume);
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