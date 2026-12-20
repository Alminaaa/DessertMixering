using UnityEngine;

/// <summary>
/// The playable area of the map.
/// - The camera never shows anything outside it (also during camera focus moves).
/// - The player cannot walk out of it (PlayerBoundsLimiter).
///
/// Size it with the BoxCollider2D: "Edit Collider" in the Inspector, or Offset / Size.
/// The collider is only used as a shape: it is turned off when the game starts,
/// so it never blocks or triggers anything.
///
/// Put this on an empty scene object named MapBounds (only one in the scene).
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class MapBounds : MonoBehaviour
{
    public static MapBounds Instance { get; private set; }

    /// <summary>The playable area in world space (Z is ignored).</summary>
    public Rect Area { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;

        BoxCollider2D box = GetComponent<BoxCollider2D>();
        Area = ComputeArea(box);

        // Only a shape: no physics at runtime.
        box.enabled = false;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Reset()
    {
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(30f, 40f);
    }

    /// <summary>The point moved inside the area, keeping "margin" world units from each edge.</summary>
    public Vector2 Clamp(Vector2 point, float marginX, float marginY)
    {
        return new Vector2(
            ClampAxis(point.x, Area.xMin + marginX, Area.xMax - marginX),
            ClampAxis(point.y, Area.yMin + marginY, Area.yMax - marginY));
    }

    /// <summary>Like Mathf.Clamp, but uses the middle when the range is too small.</summary>
    private static float ClampAxis(float value, float min, float max)
    {
        return min > max ? (min + max) * 0.5f : Mathf.Clamp(value, min, max);
    }

    private static Rect ComputeArea(BoxCollider2D box)
    {
        Transform t = box.transform;
        Vector2 center = t.TransformPoint(box.offset);
        Vector2 size = Vector2.Scale(box.size, new Vector2(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.y)));
        return new Rect(center - size * 0.5f, size);
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        BoxCollider2D box = GetComponent<BoxCollider2D>();

        if (box == null)
            return;

        Rect area = Application.isPlaying ? Area : ComputeArea(box);
        Gizmos.color = new Color(1f, 0.6f, 0f, 1f);
        Gizmos.DrawWireCube(area.center, area.size);
    }
#endif
}
