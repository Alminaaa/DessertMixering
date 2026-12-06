using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One customer. Walks along a route given by its CustomerLine, waits in the queue,
/// buys a dessert, pays at the cash desk and leaves (or leaves angry without a dessert).
///
/// Customers have no physics: they never push or block the player or each other.
///
/// Put this on the root of the customer prefab.
/// </summary>
public class Customer : MonoBehaviour
{
    public enum State
    {
        WalkingToQueue, // Coming in, or moving forward in the queue
        Waiting,        // Standing at its queue spot
        Leaving         // Walking out (with or without a dessert)
    }

    [Header("Movement")]
    [SerializeField, Min(0.1f)] private float walkSpeed = 2.5f;

    [Tooltip("Speed after buying (customers hurry away with their dessert).")]
    [SerializeField, Min(0.1f)] private float runSpeed = 3.5f;

    [Header("Visuals (optional)")]
    [Tooltip("Main sprite, flipped to face the walking direction.")]
    [SerializeField] private SpriteRenderer body;

    [SerializeField] private bool spriteDrawnFacingRight = true;

    [Tooltip("Shown above the head while carrying a dessert.")]
    [SerializeField] private SpriteRenderer carryVisual;

    [Tooltip("Shown when the customer leaves angry.")]
    [SerializeField] private GameObject angryIndicator;

    public State CurrentState { get; private set; } = State.WalkingToQueue;

    /// <summary>Seconds this customer waited while the counter was empty.</summary>
    public float WaitWithoutDessert { get; set; }

    public bool IsAngry { get; private set; }
    public ItemData CarriedItem { get; private set; }

    private readonly List<Vector3> route = new List<Vector3>();
    private int routeIndex;
    private float speed;

    private void Awake()
    {
        speed = walkSpeed;

        if (carryVisual != null)
            carryVisual.gameObject.SetActive(false);

        if (angryIndicator != null)
            angryIndicator.SetActive(false);
    }

    /// <summary>Starts walking along the route. The last point is the queue spot.</summary>
    public void Begin(List<Vector3> path)
    {
        route.Clear();
        route.AddRange(path);
        routeIndex = 0;
        speed = walkSpeed;
        CurrentState = State.WalkingToQueue;
    }

    /// <summary>The queue moved: walk to the new spot.</summary>
    public void MoveToSlot(Vector3 slot)
    {
        if (CurrentState == State.Leaving)
            return;

        if (CurrentState == State.WalkingToQueue && route.Count > 0)
        {
            // Still on the way: only the final destination changes.
            route[route.Count - 1] = slot;
            return;
        }

        route.Clear();
        route.Add(slot);
        routeIndex = 0;
        speed = walkSpeed;
        CurrentState = State.WalkingToQueue;
    }

    /// <summary>Walks out along the route, then disappears.</summary>
    public void Leave(List<Vector3> exitRoute, bool angry)
    {
        IsAngry = angry;
        CurrentState = State.Leaving;

        route.Clear();
        route.AddRange(exitRoute);
        routeIndex = 0;
        speed = angry ? walkSpeed : runSpeed;

        if (angryIndicator != null)
            angryIndicator.SetActive(angry);
    }

    /// <summary>The customer now owns this dessert (set at the moment of buying).</summary>
    public void GiveItem(ItemData item)
    {
        CarriedItem = item;
    }

    /// <summary>Leaves the current line and walks (running) to a spot in another line, e.g. the cash desk.</summary>
    public void JoinQueue(Vector3 slot)
    {
        route.Clear();
        route.Add(slot);
        routeIndex = 0;
        speed = runSpeed;
        CurrentState = State.WalkingToQueue;
    }

    /// <summary>The bought dessert arrived: show it above the head.</summary>
    public void ShowCarried(ItemData item)
    {
        CarriedItem = item;

        if (carryVisual == null || item == null)
            return;

        ItemFlyer.ApplyItemLook(carryVisual, item);
        carryVisual.gameObject.SetActive(true);
    }

    private void Update()
    {
        if (routeIndex >= route.Count)
            return;

        Vector3 target = route[routeIndex];
        target.z = transform.position.z;

        Vector3 position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
        UpdateFacing(position.x - transform.position.x);
        transform.position = position;

        if ((position - target).sqrMagnitude > 0.0001f)
            return;

        routeIndex++;

        if (routeIndex < route.Count)
            return;

        // Reached the end of the route.
        if (CurrentState == State.Leaving)
            Destroy(gameObject);
        else
            CurrentState = State.Waiting;
    }

    private void UpdateFacing(float deltaX)
    {
        if (body == null || Mathf.Abs(deltaX) < 0.0001f)
            return;

        bool movingRight = deltaX > 0f;
        body.flipX = spriteDrawnFacingRight ? !movingRight : movingRight;
    }
}
