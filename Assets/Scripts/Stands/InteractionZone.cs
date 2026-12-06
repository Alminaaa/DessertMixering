using System;
using UnityEngine;

/// <summary>
/// An invisible area that knows whether the player is standing in it.
/// Used by every stand (oven, counter, cash desk, upgrade circles).
///
/// Works by checking the player's position every frame, so it never misses the player
/// (also while jumping). The collider is only used for its shape: it never blocks anything.
///
/// Put this on a child object with a BoxCollider2D or CircleCollider2D.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class InteractionZone : MonoBehaviour
{
    public bool IsPlayerInside { get; private set; }

    /// <summary>How long the player has been inside without leaving (seconds).</summary>
    public float TimeInside { get; private set; }

    /// <summary>The player's inventory, or null when nobody is inside.</summary>
    public PlayerInventory Player => IsPlayerInside ? PlayerInventory.Instance : null;

    public event Action PlayerEntered;
    public event Action PlayerExited;

    private Collider2D zoneCollider;

    private void Awake()
    {
        zoneCollider = GetComponent<Collider2D>();
        zoneCollider.isTrigger = true;
    }

    private void Update()
    {
        PlayerInventory player = PlayerInventory.Instance;
        bool inside = player != null && zoneCollider.OverlapPoint(player.transform.position);

        if (inside)
            TimeInside += Time.deltaTime;
        else
            TimeInside = 0f;

        if (inside == IsPlayerInside)
            return;

        IsPlayerInside = inside;

        if (inside)
            PlayerEntered?.Invoke();
        else
            PlayerExited?.Invoke();
    }

    private void OnDisable()
    {
        if (IsPlayerInside)
            PlayerExited?.Invoke();

        IsPlayerInside = false;
        TimeInside = 0f;
    }

#if UNITY_EDITOR
    // Draws the zone in the Scene view: cyan, or green while the player is inside.
    private void OnDrawGizmos()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col == null)
            return;

        Bounds b = col.bounds;
        Gizmos.color = IsPlayerInside ? new Color(0f, 1f, 0f, 0.35f) : new Color(0f, 1f, 1f, 0.2f);

        if (col is CircleCollider2D)
            Gizmos.DrawWireSphere(b.center, b.extents.x);
        else
            Gizmos.DrawCube(b.center, b.size);
    }
#endif
}
