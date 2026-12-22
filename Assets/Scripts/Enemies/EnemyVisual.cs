using UnityEngine;

/// <summary>
/// Enemy visuals: left/right flip, visual scale, hit flash, hit splash,
/// panic look (placeholder) and death effects.
/// Only this child is scaled, so health, speed and collider never change.
///
/// Put this on the "Visual" child of the enemy prefab.
///
/// Animation (optional): an Animator on this object with a Bool parameter "IsPanicking".
/// The walk animation is paused on its current frame while the enemy stands still.
/// </summary>
public class EnemyVisual : MonoBehaviour
{
    [Header("References (auto-filled if empty)")]
    [SerializeField] private Enemy enemy;
    [SerializeField] private EnemyMotor motor;

    [Tooltip("Sprites that flash when hit. Empty = every sprite under this object.")]
    [SerializeField] private SpriteRenderer[] flashRenderers;

    [Tooltip("OFF when the art faces left.")]
    [SerializeField] private bool spriteDrawnFacingRight = true;

    [Header("Animation (optional)")]
    [Tooltip("Auto-filled from this object.")]
    [SerializeField] private Animator animator;

    [Tooltip("Pause the walk animation while the enemy stands still (there is no idle animation).")]
    [SerializeField] private bool pauseAnimationWhenStill = true;

    [Header("Panic (placeholder until the real animation)")]
    [Tooltip("Shown only while panicking, e.g. a red '!' above the head.")]
    [SerializeField] private GameObject panicIndicator;

    [Tooltip("Side-to-side wobble while panicking (degrees). 0 = off.")]
    [SerializeField] private float panicWobbleAngle = 12f;

    [SerializeField] private float panicWobbleSpeed = 25f;

    private static readonly int IsPanickingHash = Animator.StringToHash("IsPanicking");
    private bool hasPanicParameter;

    private float facing = 1f;
    private float scale = 1f;
    private float flashTimer;
    private Color[] originalColors;

    private void Awake()
    {
        if (enemy == null)
            enemy = GetComponentInParent<Enemy>();

        if (motor == null)
            motor = GetComponentInParent<EnemyMotor>();

        if (enemy != null && enemy.Data != null)
            scale = enemy.Data.visualScale;

        if (animator == null)
            animator = GetComponent<Animator>();

        hasPanicParameter = false;
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.nameHash == IsPanickingHash)
                    hasPanicParameter = true;
            }
        }

        if (flashRenderers == null || flashRenderers.Length == 0)
            flashRenderers = GetComponentsInChildren<SpriteRenderer>(true);

        // Remember the real colors once, so overlapping flashes never lose them.
        originalColors = new Color[flashRenderers.Length];
        for (int i = 0; i < flashRenderers.Length; i++)
            originalColors[i] = flashRenderers[i] != null ? flashRenderers[i].color : Color.white;

        if (panicIndicator != null)
            panicIndicator.SetActive(false);

        Apply();
    }

    private void OnEnable()
    {
        if (enemy != null)
            enemy.Damaged += OnDamaged;
    }

    private void OnDisable()
    {
        if (enemy != null)
            enemy.Damaged -= OnDamaged;
    }

    private void LateUpdate()
    {
        if (motor != null)
        {
            // Only flip when clearly moving left or right.
            float vx = motor.Velocity.x;
            if (Mathf.Abs(vx) > 0.05f)
                facing = vx > 0f ? 1f : -1f;
        }

        Apply();
        UpdateFlash();
        UpdatePanicLook();
        UpdateAnimator();
    }

    private void UpdateAnimator()
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        bool panicking = enemy != null && enemy.IsPanicking;

        if (hasPanicParameter)
            animator.SetBool(IsPanickingHash, panicking);

        bool moving = motor == null || motor.Velocity.sqrMagnitude > 0.0025f;
        animator.speed = pauseAnimationWhenStill && !moving && !panicking ? 0f : 1f;
    }

    private void Apply()
    {
        float sign = spriteDrawnFacingRight ? facing : -facing;
        transform.localScale = new Vector3(scale * sign, scale, 1f);
    }

    // ---------------------------------------------------------------- Hit

    private void OnDamaged(Enemy damagedEnemy)
    {
        EnemyData data = damagedEnemy.Data;
        if (data == null)
            return;

        StartFlash(data);
        Vector3 point = EffectPoint;
        VfxSpawner.Spawn(data.hitVFX, point, data.vfxColor, data.vfxScale);
        SoundPlayer.PlayAt(data.hitSFX, point, data.hitSFXVolume, 0.1f);
    }

    private void StartFlash(EnemyData data)
    {
        if (data.damageFlashDuration <= 0f)
            return;

        flashTimer = data.damageFlashDuration;

        foreach (SpriteRenderer spriteRenderer in flashRenderers)
        {
            if (spriteRenderer != null)
                spriteRenderer.color = data.damageFlashColor;
        }
    }

    private void UpdateFlash()
    {
        if (flashTimer <= 0f)
            return;

        flashTimer -= Time.deltaTime;
        if (flashTimer > 0f)
            return;

        for (int i = 0; i < flashRenderers.Length; i++)
        {
            if (flashRenderers[i] != null)
                flashRenderers[i].color = originalColors[i];
        }
    }

    // ---------------------------------------------------------------- Panic

    private void UpdatePanicLook()
    {
        bool panicking = enemy != null && enemy.IsPanicking;

        if (panicIndicator != null && panicIndicator.activeSelf != panicking)
            panicIndicator.SetActive(panicking);

        float angle = panicking && panicWobbleAngle > 0f
            ? Mathf.Sin(Time.time * panicWobbleSpeed) * panicWobbleAngle
            : 0f;

        transform.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    // ---------------------------------------------------------------- Death

    /// <summary>Plays the death effect and sound using this enemy's data.</summary>
    public void PlayDeathEffects()
    {
        if (enemy == null || enemy.Data == null)
            return;

        EnemyData data = enemy.Data;

        Vector3 point = EffectPoint;
        VfxSpawner.Spawn(data.deathVFX, point, data.vfxColor, data.vfxScale);
        SoundPlayer.PlayAt(data.deathSFX, point, data.deathSFXVolume, 0.05f);
    }

    /// <summary>
    /// Middle of the visible enemy picture. The picture's pivot can be far from the
    /// drawing (bottom of a big canvas), so effects use the drawn area instead.
    /// </summary>
    private Vector3 EffectPoint
    {
        get
        {
            SpriteRenderer body = GetComponent<SpriteRenderer>();

            if (body != null && body.enabled && body.sprite != null)
            {
                // The enemy drawings sit in the middle of their canvas.
                Bounds b = body.bounds;
                if (b.size.sqrMagnitude > 0f)
                    return new Vector3(b.center.x, b.center.y, transform.position.z);
            }

            return transform.position;
        }
    }
}