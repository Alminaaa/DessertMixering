using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Plays the background music in a loop through the mixer's "Music" group,
/// so the Music slider in Options controls it.
/// Put it on one object in the gameplay scene (made by Tools/Audio/Setup Gameplay Audio).
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class MusicPlayer : MonoBehaviour
{
    [SerializeField] private AudioClip music;
    [SerializeField] private AudioMixer mixer;
    [SerializeField, Range(0f, 1f)] private float volume = 0.6f;

    [Tooltip("Seconds to fade in when the game starts.")]
    [SerializeField, Min(0f)] private float fadeInDuration = 1.5f;

    private AudioSource source;
    private float fadeTimer;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;

        if (mixer != null)
        {
            AudioMixerGroup[] groups = mixer.FindMatchingGroups("Music");
            if (groups.Length > 0)
                source.outputAudioMixerGroup = groups[0];
            else
                Debug.LogWarning("[MusicPlayer] The mixer has no 'Music' group.", this);
        }
        else
        {
            Debug.LogWarning("[MusicPlayer] Mixer is not set: the Music slider will not change the music.", this);
        }
    }

    private void Start()
    {
        if (music == null)
            return;

        source.clip = music;
        source.volume = fadeInDuration > 0f ? 0f : volume;
        fadeTimer = 0f;
        source.Play();
    }

    private void Update()
    {
        if (fadeInDuration <= 0f || fadeTimer >= fadeInDuration)
            return;

        // Unscaled: menus pause the game but the music keeps fading in.
        fadeTimer += Time.unscaledDeltaTime;
        source.volume = volume * Mathf.Clamp01(fadeTimer / fadeInDuration);
    }
}
