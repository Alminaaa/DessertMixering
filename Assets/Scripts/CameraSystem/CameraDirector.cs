using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shows the player a place in the world: the camera slides there, waits, and slides back.
/// While this happens the player cannot move.
/// Several requests in a row are shown one after another, then the camera returns once.
///
/// Usage:
///   CameraDirector.Instance.Focus(position);                       // default speed
///   CameraDirector.Instance.Focus(position, 1f, 2f, 0.15f);        // slow, 2 s hold, 15% zoom in
///
/// Put this on the Main Camera (next to CameraFollow).
/// </summary>
[RequireComponent(typeof(CameraFollow))]
public class CameraDirector : MonoBehaviour
{
    [Tooltip("Seconds to slide to the point (and back to the player).")]
    [Min(0.05f)] public float moveDuration = 0.5f;

    [Tooltip("Seconds the camera stays on the point.")]
    [Min(0f)] public float holdDuration = 1f;

    public static CameraDirector Instance { get; private set; }

    /// <summary>While true, Focus calls are ignored (recording shortcuts open many things at once).</summary>
    public static bool Suppressed { get; set; }

    /// <summary>True while the camera is showing something (player controls are locked).</summary>
    public bool IsFocusing { get; private set; }

    private struct Request
    {
        public Vector3 point;
        public float move;
        public float hold;
        public float zoom;
    }

    private CameraFollow follow;
    private Camera cam;
    private PlayerMovement playerMovement;
    private readonly Queue<Request> pending = new Queue<Request>();
    private float normalSize;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;
        follow = GetComponent<CameraFollow>();
        cam = GetComponent<Camera>();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>Slides the camera to this world position for a moment (default timing, no zoom).</summary>
    public void Focus(Vector3 worldPosition)
    {
        Focus(worldPosition, moveDuration, holdDuration, 0f);
    }

    /// <summary>
    /// Slides the camera to this world position.
    /// zoomIn: 0 = no zoom, 0.15 = 15% closer.
    /// </summary>
    public void Focus(Vector3 worldPosition, float move, float hold, float zoomIn)
    {
        if (Suppressed)
            return;

        pending.Enqueue(new Request
        {
            point = worldPosition,
            move = Mathf.Max(0.05f, move),
            hold = Mathf.Max(0f, hold),
            zoom = Mathf.Clamp(zoomIn, 0f, 0.9f)
        });

        if (!IsFocusing && isActiveAndEnabled)
            StartCoroutine(FocusRoutine());
    }

    private IEnumerator FocusRoutine()
    {
        IsFocusing = true;
        SetPlayerLocked(true);
        follow.enabled = false;

        if (cam != null)
            normalSize = cam.orthographicSize;

        float lastMove = moveDuration;

        while (pending.Count > 0)
        {
            Request request = pending.Dequeue();
            lastMove = request.move;

            float size = normalSize * (1f - request.zoom);

            // Never show anything outside the map, even near its edges.
            Vector3 point = follow.ClampPosition(request.point, size);

            yield return Slide(point, size, request.move);
            yield return new WaitForSeconds(request.hold);
        }

        // Back to the player (who could not move in the meantime).
        yield return Slide(follow.DesiredPosition, normalSize, lastMove);

        Finish();
    }

    private IEnumerator Slide(Vector3 to, float toSize, float duration)
    {
        Vector3 from = transform.position;
        float fromSize = cam != null ? cam.orthographicSize : 0f;
        to.z = from.z;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            t = t * t * (3f - 2f * t); // ease in and out

            float size = cam != null ? Mathf.Lerp(fromSize, toSize, t) : 0f;

            if (cam != null)
                cam.orthographicSize = size;

            // Clamp every frame: while the zoom changes, a point between start and end
            // could show a bit of the outside of the map.
            transform.position = follow.ClampPosition(Vector3.Lerp(from, to, t), size);

            yield return null;
        }

        if (cam != null)
            cam.orthographicSize = toSize;

        transform.position = follow.ClampPosition(to, toSize);
    }

    private void Finish()
    {
        if (cam != null && normalSize > 0f)
            cam.orthographicSize = normalSize;

        follow.enabled = true;
        follow.SnapToTarget();
        SetPlayerLocked(false);
        IsFocusing = false;
    }

    private void SetPlayerLocked(bool locked)
    {
        if (playerMovement == null)
            playerMovement = FindFirstObjectByType<PlayerMovement>();

        if (playerMovement != null)
            playerMovement.InputLocked = locked;
    }

    private void OnDisable()
    {
        // Never leave the player locked if the camera is turned off mid-focus.
        if (!IsFocusing)
            return;

        pending.Clear();
        Finish();
    }
}
