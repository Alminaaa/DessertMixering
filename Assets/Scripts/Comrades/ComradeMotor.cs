using System.Collections.Generic;
using UnityEngine;

/// <summary>Shared Rigidbody2D movement. Keeps the existing public movement API.</summary>
[RequireComponent(typeof(Rigidbody2D))]
public class ComradeMotor : MonoBehaviour
{
    [Header("Navigation")]
    [SerializeField] private LayerMask obstacleLayers = 1;
    [SerializeField] private NavigationGrid2D navigationGrid;
    [SerializeField, Min(0f)] private float obstacleClearance = 0.05f;
    [SerializeField, Min(0.1f)] private float repathInterval = 0.5f;
    [SerializeField, Min(0.05f)] private float movingTargetThreshold = 0.5f;
    [SerializeField, Min(0.2f)] private float stuckTimeout = 1.5f;
    [Header("Movement")]
    [SerializeField, Min(0.05f)] private float arrivalDistance = 0.2f;
    [Header("Runtime Info")]
    [SerializeField] private bool pathBlocked;
    [SerializeField] private int remainingWaypoints;

    public bool IsMoving { get; private set; }
    public bool HasDestination { get; private set; }
    public bool HasArrived { get; private set; }
    public bool IsBlocked { get; private set; }
    public Vector2 Destination { get; private set; }
    public Vector2 Direction { get; private set; }
    public Vector2 FacingDirection { get; private set; } = Vector2.down;
    public Vector2 Velocity => rb != null ? rb.linearVelocity : Vector2.zero;

    private Rigidbody2D rb;
    private CircleCollider2D body;
    private float moveSpeed;
    private readonly List<Vector2> path = new List<Vector2>();
    private int waypoint;
    private float nextPlanTime;
    private float stuckTimer;
    private Vector2 plannedTarget;
    private Vector2 progressPosition;
    private bool needsPlan = true;
    private bool warnedMissingGrid;

    private NavigationGrid2D Grid => navigationGrid != null ? navigationGrid : NavigationGrid2D.Instance;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        body = GetComponent<CircleCollider2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        progressPosition = rb.position;
    }

    // Conservative circle enclosing the existing body, centered on the motor origin.
    private float AgentRadius()
    {
        if (body == null) return 0.3f + obstacleClearance;
        Bounds b = body.bounds;
        return Mathf.Max(b.extents.x,b.extents.y) +
               Vector2.Distance(rb.position,(Vector2)b.center) + obstacleClearance;
    }

    public void MoveTo(Vector2 destination, float speed, float stoppingDistance = 0.2f)
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        float stop = Mathf.Max(0.05f, stoppingDistance);
        if (!HasDestination || Mathf.Abs(stop-arrivalDistance) > 0.05f)
            needsPlan = true;
        Destination = destination;
        arrivalDistance = stop;
        moveSpeed = Mathf.Max(0f,speed);
        HasDestination = true;
        HasArrived = IsNear(destination,stop);
    }
    public void SetSpeed(float speed) { moveSpeed = Mathf.Max(0f,speed); }
    public bool IsNear(Vector2 position,float distance)
    {
        Vector2 current = rb != null ? rb.position : (Vector2)transform.position;
        return (position-current).sqrMagnitude <= distance*distance;
    }
    public void Stop()
    {
        HasDestination = false; HasArrived = false;
        SetBlocked(false); ClearPath(); StopMovement();
        needsPlan = true; stuckTimer = 0f; nextPlanTime = 0f;
    }
    private void ClearPath() { path.Clear(); waypoint = 0; remainingWaypoints = 0; }
    private void SetBlocked(bool value) { IsBlocked = value; pathBlocked = value; }
    private void StopMovement()
    {
        IsMoving = false; Direction = Vector2.zero;
        if (rb != null) rb.linearVelocity = Vector2.zero;
    }
    private void FixedUpdate()
    {
        if (!HasDestination || moveSpeed <= 0f) { StopMovement(); return; }
        if (IsNear(Destination,arrivalDistance))
        {
            HasDestination = false; HasArrived = true; SetBlocked(false);
            ClearPath(); StopMovement(); needsPlan = true; stuckTimer = 0f; nextPlanTime = 0f;
            return;
        }
        HasArrived = false;
        NavigationGrid2D grid = Grid;
        if (grid == null || !grid.isActiveAndEnabled)
        {
            if (!warnedMissingGrid) { Debug.LogError("[ComradeMotor] No active NavigationGrid2D.",this); warnedMissingGrid = true; }
            SetBlocked(true); StopMovement(); return;
        }
        warnedMissingGrid = false;
        float radius = AgentRadius();
        if ((Destination-plannedTarget).sqrMagnitude >= movingTargetThreshold*movingTargetThreshold)
            needsPlan = true;
        // Track actual motion; invalidate a path that is not making progress.
        if (IsMoving)
        {
            if ((rb.position-progressPosition).sqrMagnitude >= 0.01f*0.01f)
            { progressPosition = rb.position; stuckTimer = 0f; }
            else stuckTimer += Time.fixedDeltaTime;
            if (stuckTimer >= stuckTimeout) { needsPlan = true; ClearPath(); SetBlocked(true); stuckTimer = 0f; }
        }
        if (waypoint >= path.Count) needsPlan = true;
        if (needsPlan && Time.time >= nextPlanTime)
        {
            nextPlanTime = Time.time + repathInterval;
            plannedTarget = Destination;
            waypoint = 0;
            needsPlan = !grid.TryFindPath(rb.position,Destination,arrivalDistance,radius,obstacleLayers,path);
            SetBlocked(needsPlan);
            stuckTimer = 0f; progressPosition = rb.position;
        }
        // Small waypoint tolerance, but never skip an unsafe corner.
        while (waypoint < path.Count-1 && IsNear(path[waypoint],0.035f) &&
               grid.IsSegmentClear(rb.position,path[waypoint+1],radius,obstacleLayers)) waypoint++;
        remainingWaypoints = Mathf.Max(0,path.Count-waypoint);
        if (waypoint >= path.Count) { SetBlocked(true); StopMovement(); return; }
        Vector2 delta = path[waypoint]-rb.position;
        float distance = delta.magnitude;
        if (distance <= 0.005f)
        {
            waypoint++;
            remainingWaypoints = Mathf.Max(0,path.Count-waypoint);
            if (waypoint >= path.Count) needsPlan = true;
            StopMovement(); return;
        }
        // Recheck the current segment so a newly closed gate cannot be crossed.
        if (!grid.IsSegmentClear(rb.position,path[waypoint],radius,obstacleLayers))
        {
            ClearPath(); needsPlan = true; SetBlocked(true); StopMovement(); return;
        }
        SetBlocked(false);
        Direction = delta/distance; FacingDirection = Direction; IsMoving = true;
        float speed = Mathf.Min(moveSpeed,distance/Time.fixedDeltaTime);
        rb.linearVelocity = Direction*speed;
    }
    private void OnDisable() { Stop(); }
#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying || !HasDestination) return;
        Gizmos.color = IsBlocked ? Color.red : Color.green;
        Vector3 from = transform.position;
        for (int i = waypoint; i < path.Count; i++)
        {
            Vector3 to = path[i]; Gizmos.DrawLine(from,to); Gizmos.DrawWireSphere(to,0.06f); from = to;
        }
        Gizmos.color = Color.cyan; Gizmos.DrawWireSphere(Destination,arrivalDistance);
    }
#endif
}
