using UnityEngine;

/// <summary>
/// Keeps the player inside MapBounds. Walking against the edge simply stops there.
/// Does nothing if there is no MapBounds in the scene.
///
/// Put this on the Player (next to PlayerMovement).
/// </summary>
[DefaultExecutionOrder(200)]
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerBoundsLimiter : MonoBehaviour
{
    [Tooltip("How far the player's pivot stays from the edge (world units), so the body does not stick out.")]
    [SerializeField, Min(0f)] private float edgePadding = 0.4f;

    private Rigidbody2D rb;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    private void FixedUpdate()
    {
        MapBounds bounds = MapBounds.Instance;

        if (bounds == null)
            return;

        Vector2 position = rb.position;
        Vector2 clamped = bounds.Clamp(position, edgePadding, edgePadding);

        if (clamped == position)
            return;

        rb.position = clamped;

        // Stop only the part of the movement that pushes out of the map, so the player still slides along the edge.
        Vector2 velocity = rb.linearVelocity;

        if (!Mathf.Approximately(clamped.x, position.x))
            velocity.x = 0f;

        if (!Mathf.Approximately(clamped.y, position.y))
            velocity.y = 0f;

        rb.linearVelocity = velocity;
    }
}
