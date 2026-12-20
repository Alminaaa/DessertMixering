using UnityEngine;

/// <summary>
/// Keeps the target in the center of the screen.
/// The camera never shows anything outside the map:
/// - With a MapBounds in the scene, the visible screen stays inside its area
///   (works on every screen size, and while zoomed).
/// - Without MapBounds, the manual limits below are used (camera center limits).
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;

    [Tooltip("0 = camera is locked exactly on the target. Small values like 0.1 give a soft follow.")]
    [SerializeField] private float smoothTime = 0f;

    [Tooltip("Shift the view, e.g. (0, 1) shows a bit more above the player.")]
    [SerializeField] private Vector2 offset = Vector2.zero;

    [Header("Camera Bounds")]
    [Tooltip("The playable area. Empty = the MapBounds in the scene is found by itself.")]
    [SerializeField] private MapBounds mapBounds;

    [Tooltip("Used only when there is no MapBounds: limits for the camera center.")]
    [SerializeField] private float minHorizontal = -14.87f;
    [SerializeField] private float maxHorizontal = -1f;
    [SerializeField] private float minVertical = 5.4f;
    [SerializeField] private float maxVertical = 34f;

    private Vector3 velocity;
    private Camera cam;

    /// <summary>Where the camera wants to be right now (centered on the target, inside the map).</summary>
    public Vector3 DesiredPosition => target != null ? GetDesiredPosition() : transform.position;

    private void Awake()
    {
        cam = GetComponent<Camera>();
    }

    public void SetTarget(Transform newTarget, bool snap = true)
    {
        target = newTarget;
        if (snap)
            SnapToTarget();
    }

    public void SnapToTarget()
    {
        if (target == null)
            return;

        transform.position = GetDesiredPosition();
        velocity = Vector3.zero;
    }

    private void Start()
    {
        SnapToTarget();
    }

    private void LateUpdate()
    {
        // LateUpdate runs after the player has moved this frame, so there is no jitter.
        if (target == null)
            return;

        Vector3 desired = GetDesiredPosition();

        transform.position = smoothTime <= 0f
            ? desired
            : Vector3.SmoothDamp(transform.position, desired, ref velocity, smoothTime);
    }

    private Vector3 GetDesiredPosition()
    {
        Vector3 targetPosition = target.position;
        Vector3 desired = new Vector3(targetPosition.x + offset.x, targetPosition.y + offset.y, transform.position.z);
        return ClampPosition(desired, cam != null ? cam.orthographicSize : 0f);
    }

    /// <summary>
    /// Moves a camera position so the screen stays inside the map.
    /// orthographicSize: the camera size at that moment (smaller while zoomed in).
    /// </summary>
    public Vector3 ClampPosition(Vector3 position, float orthographicSize)
    {
        if (mapBounds == null)
            mapBounds = MapBounds.Instance;

        if (mapBounds != null && cam != null)
        {
            float halfHeight = orthographicSize;
            float halfWidth = orthographicSize * cam.aspect;
            Vector2 clamped = mapBounds.Clamp(position, halfWidth, halfHeight);
            return new Vector3(clamped.x, clamped.y, position.z);
        }

        // Fallback: manual center limits.
        return new Vector3(
            Mathf.Clamp(position.x, minHorizontal, maxHorizontal),
            Mathf.Clamp(position.y, minVertical, maxVertical),
            position.z);
    }
}
