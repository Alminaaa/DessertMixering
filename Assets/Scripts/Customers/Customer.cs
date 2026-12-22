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

    [Tooltip("Without an Animator: which way the single body picture looks.")]
    [SerializeField] private bool spriteDrawnFacingRight = true;

    [Header("Animation (optional)")]
    [Tooltip("4-direction walk on the Body. Float parameters 'MoveX' and 'MoveY'. " +
             "There is no left animation: the right one is mirrored. Standing still shows the first frame.")]
    [SerializeField] private Animator animator;

    [Tooltip("Shown above the head while carrying a dessert.")]
    [SerializeField] private SpriteRenderer carryVisual;

    [Tooltip("Shown when the customer leaves angry.")]
    [SerializeField] private GameObject angryIndicator;

    public State CurrentState { get; private set; } = State.WalkingToQueue;

    /// <summary>Seconds this customer waited while the counter was empty.</summary>
    public float WaitWithoutDessert { get; set; }

    public bool IsAngry { get; private set; }
    public ItemData CarriedItem { get; private set; }

    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveYHash = Animator.StringToHash("MoveY");

    private bool hasMoveParameters;
    private bool wasMoving = true;
    private Vector2 facingDirection = Vector2.down;

    private readonly List<Vector3> route = new List<Vector3>();
    private int routeIndex;
    private float speed;

    private void Awake()
    {
        speed = walkSpeed;

        if (animator == null && body != null)
            animator = body.GetComponent<Animator>();

        if (animator != null && animator.runtimeAnimatorController != null)
        {
            bool hasX = false;
            bool hasY = false;

            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.nameHash == MoveXHash) hasX = true;
                if (parameter.nameHash == MoveYHash) hasY = true;
            }

            hasMoveParameters = hasX && hasY;
        }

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
        {
            UpdateAnimation(false);
            return;
        }

        Vector3 target = route[routeIndex];
        target.z = transform.position.z;

        Vector3 position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
        Vector3 delta = position - transform.position;

        if (hasMoveParameters)
            UpdateDirection(delta);
        else
            UpdateFacing(delta.x);

        transform.position = position;
        UpdateAnimation(delta.sqrMagnitude > 0.0000001f);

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

    /// <summary>4 directions: down, up, right, and left as the mirrored right.</summary>
    private void UpdateDirection(Vector3 delta)
    {
        if (delta.sqrMagnitude < 0.0000001f)
            return;

        if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
            facingDirection = delta.x > 0f ? Vector2.right : Vector2.left;
        else
            facingDirection = delta.y > 0f ? Vector2.up : Vector2.down;

        bool left = facingDirection == Vector2.left;

        if (body != null)
            body.flipX = left;

        // The left walk is the right walk mirrored.
        animator.SetFloat(MoveXHash, left ? 1f : facingDirection.x);
        animator.SetFloat(MoveYHash, facingDirection.y);
    }

    /// <summary>Walking plays the animation; standing shows its first frame.</summary>
    private void UpdateAnimation(bool moving)
    {
        if (!hasMoveParameters || moving == wasMoving)
            return;

        wasMoving = moving;

        if (moving)
        {
            animator.speed = 1f;
        }
        else
        {
            animator.Play(animator.GetCurrentAnimatorStateInfo(0).shortNameHash, 0, 0f);
            animator.speed = 0f;
        }
    }

    private void UpdateFacing(float deltaX)
    {
        if (body == null || Mathf.Abs(deltaX) < 0.0001f)
            return;

        bool movingRight = deltaX > 0f;
        body.flipX = spriteDrawnFacingRight ? !movingRight : movingRight;
    }
}
