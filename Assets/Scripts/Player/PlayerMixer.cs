using UnityEngine;

/// <summary>
/// Mixer visuals and sound only: visibility, pointing direction, spinning and the motor sound.
/// All values come from PlayerAttack, so the visuals can never change gameplay.
///
/// Put this on the root object of the Player.
/// </summary>
[RequireComponent(typeof(PlayerAttack))]
public class PlayerMixer : MonoBehaviour
{
    [Header("References (auto-filled if empty)")]
    [SerializeField] private PlayerAttack attack;

    [Header("Mixer Objects")]
    [Tooltip("The mixer root. Best as a child of Visual, so it rises with the jump. Its pivot is the hand.")]
    [SerializeField] private Transform mixer;

    [Tooltip("Optional: the part that spins (placeholder). Leave empty when using an Animator.")]
    [SerializeField] private Transform spinner;

    [Tooltip("Optional: plays the mixer animations. With a Bool parameter 'IsAttacking' it switches " +
             "between Idle and Attack; without it, one animation's speed follows the spin (0 = stopped).")]
    [SerializeField] private Animator animator;

    [Tooltip("Spin above this value plays the Attack animation (0 to 1).")]
    [SerializeField, Range(0.01f, 1f)] private float attackAnimThreshold = 0.05f;

    [Tooltip("Attack animation speed while the mixer winds up or down (at full spin it is 1).")]
    [SerializeField, Range(0.1f, 1f)] private float minAttackAnimSpeed = 0.4f;

    [Tooltip("All sprites of the mixer, used to draw it in front of or behind the character.")]
    [SerializeField] private SpriteRenderer[] renderers;

    [Header("Holding")]
    [Tooltip("Hand position when facing RIGHT, relative to the mixer's parent (Visual). " +
             "Facing left uses the mirrored point (x becomes -x). The mixer stays on this point; only its angle changes.")]
    [SerializeField] private Vector2 handOffset = new Vector2(0.2f, -0.1f);

    [Tooltip("Extra push of the mixer toward the aim (0 = the mixer never moves, only turns).")]
    [SerializeField] private float holdDistance = 0f;

    [Tooltip("The mixer changes hands only when the aim is clearly left or right (stops flicker when aiming straight up or down).")]
    [SerializeField, Range(0f, 0.5f)] private float sideSwitchThreshold = 0.15f;

    [Tooltip("How far the mixer can tilt up or down from straight sideways (degrees). " +
             "Lower = it stays more beside the character when enemies are above or below. 90 = free.")]
    [SerializeField, Range(0f, 90f)] private float maxTiltAngle = 45f;

    [Tooltip("Flip the mixer when pointing left, so it is never upside down.")]
    [SerializeField] private bool flipWhenPointingLeft = true;

    [Header("Art Direction")]
    [Tooltip("The object with the mixer picture (e.g. MixerSprite). Empty = the first renderer's object.")]
    [SerializeField] private Transform artTransform;

    [Tooltip("Which way the mixer points in the drawing, in degrees: 0 = right, 45 = up-right, 90 = up. " +
             "The picture is turned by this much, so in the game it points exactly where the player aims.")]
    [SerializeField] private float artAngle = 45f;

    [Tooltip("Where the picture's center sits, measured from the hand: X = along the aim line, " +
             "Y = to the side. The picture always lies on the aim line, also when turning left. " +
             "(0, 0) = taken once from the picture's position in the scene.")]
    [SerializeField] private Vector2 artOffset = Vector2.zero;

    [Header("Sorting")]
    [SerializeField] private int frontSortingOrder = 1;
    [SerializeField] private int behindSortingOrder = -1;

    [Header("Spin (placeholder)")]
    [Tooltip("Spinner rotation at full speed, degrees per second.")]
    [SerializeField] private float maxSpinSpeed = 1440f;

    [Header("Motor Sound")]
    [Tooltip("A looping AudioSource on a child of the Player (NOT on the Player root, NOT on the mixer).")]
    [SerializeField] private AudioSource motorSource;

    [SerializeField, Range(0f, 1f)] private float maxVolume = 0.8f;

    [Tooltip("Pitch when the mixer is almost stopped. The sound winds down together with the spin.")]
    [SerializeField, Range(0.1f, 1f)] private float minPitch = 0.5f;

    private static readonly int IsAttackingHash = Animator.StringToHash("IsAttacking");
    private float side = 1f;
    private bool hasAttackParameter;

    private void Awake()
    {
        if (attack == null)
            attack = GetComponent<PlayerAttack>();

        if (animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.nameHash == IsAttackingHash)
                    hasAttackParameter = true;
            }
        }

        if (artTransform == null && renderers != null && renderers.Length > 0 && renderers[0] != null)
            artTransform = renderers[0].transform;

        // Old setups placed the picture diagonally (e.g. 0.52, 0.48). Keep its distance but put it on the aim line.
        if (artOffset == Vector2.zero && artTransform != null && artTransform != mixer)
            artOffset = new Vector2(((Vector2)artTransform.localPosition).magnitude, 0f);

        if (mixer != null)
            mixer.gameObject.SetActive(false);

        if (motorSource != null)
        {
            motorSource.playOnAwake = false;
            motorSource.loop = true;
            motorSource.spatialBlend = 0f;
            motorSource.Stop();
        }
    }

    private void LateUpdate()
    {
        if (attack == null || mixer == null)
            return;

        float spin = attack.MixerSpin01;
        UpdateSound(spin);

        bool visible = attack.MixerVisible;
        if (mixer.gameObject.activeSelf != visible)
            mixer.gameObject.SetActive(visible);

        if (!visible)
            return;

        UpdatePose(attack.AimDirection);
        UpdateSpin(spin);
    }

    private void UpdatePose(Vector2 direction)
    {
        // Right hand or left hand: change only when the aim is clearly on the other side.
        if (direction.x > sideSwitchThreshold)
            side = 1f;
        else if (direction.x < -sideSwitchThreshold)
            side = -1f;

        mixer.localPosition = new Vector3(
            handOffset.x * side + direction.x * holdDistance,
            handOffset.y + direction.y * holdDistance,
            mixer.localPosition.z);

        // Tilt toward the aim, but stay beside the character (no pointing straight up or down).
        float aimAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        float sideAngle = side > 0f ? 0f : 180f;
        float tilt = Mathf.Clamp(Mathf.DeltaAngle(sideAngle, aimAngle), -maxTiltAngle, maxTiltAngle);
        mixer.localRotation = Quaternion.Euler(0f, 0f, sideAngle + tilt);

        // The picture is turned so the drawn mixer lies along the aim line.
        if (artTransform == null && renderers != null && renderers.Length > 0 && renderers[0] != null)
            artTransform = renderers[0].transform;

        if (artTransform != null && artTransform != mixer)
        {
            artTransform.localRotation = Quaternion.Euler(0f, 0f, -artAngle);
            artTransform.localPosition = new Vector3(artOffset.x, artOffset.y, artTransform.localPosition.z);
        }

        // Pointing left: mirror across the aim line (not the picture), so a tilted drawing stays on the line.
        bool flip = flipWhenPointingLeft && side < 0f;
        Vector3 scale = mixer.localScale;
        scale.y = Mathf.Abs(scale.y) * (flip ? -1f : 1f);
        mixer.localScale = scale;

        if (renderers == null)
            return;

        // Pointing up = the mixer is behind the character's body.
        int order = direction.y > 0.3f ? behindSortingOrder : frontSortingOrder;

        foreach (SpriteRenderer spriteRenderer in renderers)
        {
            if (spriteRenderer == null)
                continue;

            spriteRenderer.sortingOrder = order;
            spriteRenderer.flipY = false;
        }
    }

    private void UpdateSpin(float spin)
    {
        if (spinner != null && spin > 0f)
            spinner.Rotate(0f, 0f, -maxSpinSpeed * spin * Time.deltaTime, Space.Self);

        if (animator == null || !animator.isActiveAndEnabled)
            return;

        if (hasAttackParameter)
        {
            // Idle while holding the mixer, Attack while it spins (slower while winding up or down).
            bool attacking = spin > attackAnimThreshold;
            animator.SetBool(IsAttackingHash, attacking);
            animator.speed = attacking ? Mathf.Lerp(minAttackAnimSpeed, 1f, spin) : 1f;
        }
        else
        {
            animator.speed = spin;
        }
    }

    private void UpdateSound(float spin)
    {
        if (motorSource == null)
            return;

        if (spin > 0.001f)
        {
            if (!motorSource.isPlaying)
                motorSource.Play();

            motorSource.volume = maxVolume * spin;
            motorSource.pitch = Mathf.Lerp(minPitch, 1f, spin);
        }
        else if (motorSource.isPlaying)
        {
            motorSource.Stop();
        }
    }
}