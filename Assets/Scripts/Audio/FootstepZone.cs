using System.Collections.Generic;
using UnityEngine;

public enum FootstepSurface
{
    Grass,
    Parquet
}

/// <summary>
/// An area with its own footstep sound (for example the kitchen parquet).
/// Outside every zone the player walks on grass.
///
/// The BoxCollider2D is only used for its shape: it is turned off at runtime,
/// so it never blocks anything or touches other triggers.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class FootstepZone : MonoBehaviour
{
    [SerializeField] private FootstepSurface surface = FootstepSurface.Parquet;

    [Tooltip("When zones overlap, the higher priority wins.")]
    [SerializeField] private int priority;

    private static readonly List<FootstepZone> Zones = new List<FootstepZone>();

    private Rect area;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Zones.Clear();
    }

    /// <summary>The surface at a world point (Grass when no zone covers it).</summary>
    public static FootstepSurface GetSurfaceAt(Vector2 point)
    {
        FootstepZone best = null;

        foreach (FootstepZone zone in Zones)
        {
            if (zone == null || !zone.area.Contains(point))
                continue;

            if (best == null || zone.priority > best.priority)
                best = zone;
        }

        return best != null ? best.surface : FootstepSurface.Grass;
    }

    private void OnEnable()
    {
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        area = GetWorldRect(box);
        box.enabled = false;

        if (!Zones.Contains(this))
            Zones.Add(this);
    }

    private void OnDisable()
    {
        Zones.Remove(this);
    }

    private Rect GetWorldRect(BoxCollider2D box)
    {
        Vector3 scale = transform.lossyScale;
        Vector2 size = new Vector2(Mathf.Abs(box.size.x * scale.x), Mathf.Abs(box.size.y * scale.y));
        Vector2 center = transform.TransformPoint(box.offset);
        return new Rect(center - size * 0.5f, size);
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        if (box == null)
            return;

        Rect r = Application.isPlaying ? area : GetWorldRect(box);
        Gizmos.color = surface == FootstepSurface.Parquet
            ? new Color(0.8f, 0.5f, 0.2f, 0.6f)
            : new Color(0.3f, 0.8f, 0.3f, 0.6f);
        Gizmos.DrawWireCube(r.center, r.size);
    }
#endif
}
