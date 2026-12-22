using UnityEngine;

/// <summary>
/// Footstep sounds for the player. A step plays every Step Distance walked,
/// so steps get faster when the player is faster. The sound depends on the
/// FootstepZone under the player (Grass outside every zone).
/// Put it on the Player (next to PlayerMovement).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerFootsteps : MonoBehaviour
{
    [Header("Sounds (one is picked at random each step)")]
    [SerializeField] private AudioClip[] grassSteps;
    [SerializeField] private AudioClip[] parquetSteps;

    [SerializeField, Range(0f, 1f)] private float grassVolume = 0.5f;
    [SerializeField, Range(0f, 1f)] private float parquetVolume = 0.5f;
    [SerializeField, Range(0f, 0.3f)] private float pitchVariation = 0.08f;

    [Header("Rhythm")]
    [Tooltip("World units walked between two steps.")]
    [SerializeField, Min(0.1f)] private float stepDistance = 0.9f;

    [Tooltip("Slower than this (units per second) counts as standing.")]
    [SerializeField, Min(0f)] private float minSpeed = 0.5f;

    private Rigidbody2D rb;
    private PlayerMovement movement;
    private float walked;
    private int lastIndex = -1;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        movement = GetComponent<PlayerMovement>();
    }

    private void Update()
    {
        // No steps while jumping over obstacles or when the game is paused.
        if (Time.deltaTime <= 0f || (movement != null && movement.ControlLocked))
        {
            walked = 0f;
            return;
        }

        float speed = rb.linearVelocity.magnitude;

        if (speed < minSpeed)
        {
            // The first step comes soon after starting to walk again.
            walked = stepDistance * 0.6f;
            return;
        }

        walked += speed * Time.deltaTime;

        if (walked < stepDistance)
            return;

        walked -= stepDistance;
        PlayStep();
    }

    private void PlayStep()
    {
        bool parquet = FootstepZone.GetSurfaceAt(transform.position) == FootstepSurface.Parquet;
        AudioClip[] clips = parquet ? parquetSteps : grassSteps;

        if (clips == null || clips.Length == 0)
            return;

        // Avoid the same clip twice in a row when there are several.
        int index = Random.Range(0, clips.Length);
        if (clips.Length > 1 && index == lastIndex)
            index = (index + 1) % clips.Length;
        lastIndex = index;

        SoundPlayer.Play(clips[index], parquet ? parquetVolume : grassVolume, pitchVariation);
    }
}
