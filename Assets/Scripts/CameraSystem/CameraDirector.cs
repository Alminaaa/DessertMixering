using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shows the player a place in the world: the camera slides there, waits, and slides back.
/// While this happens the player cannot move.
/// Several requests in a row are shown one after another, then the camera returns once.
///
/// Usage: CameraDirector.Instance.Focus(position);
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

    /// <summary>True while the camera is showing something (player controls are locked).</summary>
    public bool IsFocusing { get; private set; }

    private CameraFollow follow;
    private PlayerMovement playerMovement;
    private readonly Queue<Vector3> pending = new Queue<Vector3>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;
        follow = GetComponent<CameraFollow>();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>Slides the camera to this world position for a moment.</summary>
    public void Focus(Vector3 worldPosition)
    {
        pending.Enqueue(worldPosition);

        if (!IsFocusing && isActiveAndEnabled)
            StartCoroutine(FocusRoutine());
    }

    private IEnumerator FocusRoutine()
    {
        IsFocusing = true;
        SetPlayerLocked(true);
        follow.enabled = false;

        while (pending.Count > 0)
        {
            Vector3 point = pending.Dequeue();
            point.z = transform.position.z;

            yield return Slide(point);
            yield return new WaitForSeconds(holdDuration);
        }

        // Back to the player (who could not move in the meantime).
        yield return Slide(follow.DesiredPosition);

        Finish();
    }

    private IEnumerator Slide(Vector3 to)
    {
        Vector3 from = transform.position;
        to.z = from.z;

        float elapsed = 0f;
        while (elapsed < moveDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / moveDuration);
            t = t * t * (3f - 2f * t); // ease in and out

            transform.position = Vector3.Lerp(from, to, t);
            yield return null;
        }

        transform.position = to;
    }

    private void Finish()
    {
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
