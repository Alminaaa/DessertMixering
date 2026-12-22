using System;
using UnityEngine;

/// <summary>Presentation only. A pooled mixer switches art according to its assigned area.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(MixerComrade), typeof(ComradeMotor))]
public class MixerComradeVisual : MonoBehaviour
{
    [Serializable]
    public class DirectionFrames
    {
        public Sprite[] down;
        public Sprite[] up;
        public Sprite[] right;
    }

    [Header("Existing Visual child")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [Header("Area artwork (swap sets to change character mapping)")]
    [SerializeField] private DirectionFrames puding = new DirectionFrames();
    [SerializeField] private DirectionFrames sutlac = new DirectionFrames();
    [Header("Playback")]
    [SerializeField, Min(1f)] private float walkFramesPerSecond = 8f;
    [SerializeField, Min(0f)] private float movementThreshold = 0.05f;
    [SerializeField, Min(0)] private int idleFrameIndex = 1;

    private MixerComrade mixer;
    private ComradeMotor motor;
    private ComradeSave areaMap;
    private EnemyArea lastArea;
    private bool useSutlac;
    private bool warnedUnknownArea;
    private Vector2 facing = Vector2.down;
    private float walkClock;
    private bool wasWalking;
    private int lastDirection = -1;

    private void Awake()
    {
        mixer = GetComponent<MixerComrade>();
        motor = GetComponent<ComradeMotor>();
        areaMap = GetComponentInParent<ComradeSave>(true);
        if (spriteRenderer == null)
        {
            Transform visual = transform.Find("Visual");
            if (visual != null) spriteRenderer = visual.GetComponent<SpriteRenderer>();
        }
        if (spriteRenderer == null)
        {
            Debug.LogError("[MixerComradeVisual] Visual SpriteRenderer missing.", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        lastArea = null;
        warnedUnknownArea = false;
        facing = Vector2.down;
        walkClock = 0f;
        wasWalking = false;
        lastDirection = -1;
    }

    private void LateUpdate()
    {
        if (mixer == null || motor == null || spriteRenderer == null) return;
        UpdateAppearance();

        Vector2 velocity = motor.Velocity;
        bool walking = Time.timeScale > 0f && motor.IsMoving &&
                       velocity.sqrMagnitude > movementThreshold * movementThreshold;
        if (walking)
            facing = velocity.normalized;
        else if (mixer.IsAttacking && mixer.CurrentTarget != null)
        {
            Vector2 toTarget = (Vector2)(mixer.CurrentTarget.transform.position - transform.position);
            if (toTarget.sqrMagnitude > 0.0001f) facing = toTarget.normalized;
        }

        int direction = Mathf.Abs(facing.x) > Mathf.Abs(facing.y)
            ? (facing.x < 0f ? 3 : 2)
            : (facing.y > 0f ? 1 : 0);
        DirectionFrames set = useSutlac ? sutlac : puding;
        if (set == null) return;
        Sprite[] frames = direction == 0 ? set.down : direction == 1 ? set.up : set.right;
        if (frames == null || frames.Length == 0) return;

        if (!wasWalking || !walking || direction != lastDirection) walkClock = 0f;
        int frame = walking
            ? Mathf.FloorToInt(walkClock * walkFramesPerSecond) % frames.Length
            : Mathf.Clamp(idleFrameIndex, 0, frames.Length - 1);
        if (frames[frame] != null) spriteRenderer.sprite = frames[frame];
        spriteRenderer.flipX = direction == 3;
        if (walking) walkClock = Mathf.Repeat(walkClock + Time.deltaTime, frames.Length / Mathf.Max(1f, walkFramesPerSecond));
        wasWalking = walking;
        lastDirection = direction;
    }

    private void UpdateAppearance()
    {
        EnemyArea area = mixer.AssignedArea;
        // Keep the last assigned style while a removed worker delivers remaining cargo.
        if (area == null)
        {
            lastArea = null;
            return;
        }
        if (area == lastArea) return;
        if (areaMap == null) areaMap = GetComponentInParent<ComradeSave>(true);
        if (areaMap != null)
        {
            if (area == areaMap.FindArea("area_puding"))
            {
                useSutlac = false;
                lastArea = area;
                warnedUnknownArea = false;
                walkClock = 0f;
                return;
            }
            if (area == areaMap.FindArea("area_sutlac"))
            {
                useSutlac = true;
                lastArea = area;
                warnedUnknownArea = false;
                walkClock = 0f;
                return;
            }
        }
        if (!warnedUnknownArea)
        {
            Debug.LogWarning("[MixerComradeVisual] Area identity not mapped. Check ComradeSave area_puding / area_sutlac.", this);
            warnedUnknownArea = true;
        }
    }
}
