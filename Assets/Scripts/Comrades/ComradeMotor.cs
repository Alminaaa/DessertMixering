
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared physics-based movement for all comrades.
/// Moves towards a target and performs local obstacle avoidance.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class ComradeMotor : MonoBehaviour
{
    [Header("Obstacle Avoidance")]
    [SerializeField]
    private LayerMask obstacleLayers = 1;

    [SerializeField, Min(0.1f)]
    private float lookAhead = 0.6f;

    [SerializeField, Range(4, 32)]
    private int directionSamples = 16;

    [Header("Movement")]
    [SerializeField, Min(0.05f)]
    private float arrivalDistance = 0.2f;

    public bool IsMoving { get; private set; }

    public bool HasDestination { get; private set; }

    public bool HasArrived { get; private set; }

    public bool IsBlocked { get; private set; }

    public Vector2 Destination { get; private set; }

    public Vector2 Direction { get; private set; }

    public Vector2 FacingDirection { get; private set; }
        = Vector2.down;

    public Vector2 Velocity =>
        rb != null ? rb.linearVelocity : Vector2.zero;

    private Rigidbody2D rb;
    private float moveSpeed;

    private ContactFilter2D obstacleFilter;

    private readonly List<RaycastHit2D> castHits =
        new List<RaycastHit2D>(8);

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        rb.gravityScale = 0f;
        rb.freezeRotation = true;

        rb.interpolation =
            RigidbodyInterpolation2D.Interpolate;

        obstacleFilter = new ContactFilter2D();

        obstacleFilter.SetLayerMask(obstacleLayers);
        obstacleFilter.useTriggers = false;
    }

    // ------------------------------------------------ Movement API

    public void MoveTo(
        Vector2 destination,
        float speed,
        float stoppingDistance = 0.2f)
    {
        Destination = destination;

        moveSpeed = Mathf.Max(0f, speed);

        arrivalDistance =
            Mathf.Max(0.05f, stoppingDistance);

        HasDestination = true;

        HasArrived =
            Vector2.Distance(
                rb.position,
                Destination) <= arrivalDistance;
    }

    public void SetSpeed(float speed)
    {
        moveSpeed = Mathf.Max(0f, speed);
    }

    public bool IsNear(
        Vector2 position,
        float distance)
    {
        Vector2 difference =
            position - rb.position;

        return difference.sqrMagnitude <=
            distance * distance;
    }

    public void Stop()
    {
        HasDestination = false;
        HasArrived = false;
        IsBlocked = false;

        StopMovement();
    }

    private void StopMovement()
    {
        Direction = Vector2.zero;
        IsMoving = false;

        if (rb != null)
            rb.linearVelocity = Vector2.zero;
    }

    // ------------------------------------------------ Physics

    private void FixedUpdate()
    {
        if (!HasDestination || moveSpeed <= 0f)
        {
            StopMovement();
            return;
        }

        Vector2 difference =
            Destination - rb.position;

        float distance = difference.magnitude;

        if (distance <= arrivalDistance)
        {
            HasDestination = false;
            HasArrived = true;
            IsBlocked = false;

            StopMovement();
            return;
        }

        HasArrived = false;

        Vector2 desiredDirection =
            difference.normalized;

        float checkDistance = Mathf.Min(
            lookAhead,
            distance);

        Vector2 freeDirection =
            FindFreeDirection(
                desiredDirection,
                checkDistance);

        if (freeDirection == Vector2.zero)
        {
            IsBlocked = true;

            StopMovement();
            return;
        }

        IsBlocked = false;

        Direction = freeDirection;
        FacingDirection = freeDirection;

        IsMoving = true;

        // Avoid overshooting nearby destinations.
        float finalSpeed = Mathf.Min(
            moveSpeed,
            Mathf.Max(0f, distance - arrivalDistance) /
                Time.fixedDeltaTime);

        rb.linearVelocity =
            Direction * finalSpeed;
    }

    // ------------------------------------------------ Obstacle avoidance

    private Vector2 FindFreeDirection(
        Vector2 preferred,
        float checkDistance)
    {
        if (IsDirectionFree(
                preferred,
                checkDistance))
        {
            return preferred;
        }

        Vector2 bestDirection = Vector2.zero;

        float bestScore = float.NegativeInfinity;

        int samples = Mathf.Max(4, directionSamples);

        float angleStep = 360f / samples;

        float preferredAngle = Mathf.Atan2(
            preferred.y,
            preferred.x) * Mathf.Rad2Deg;

        for (int i = 0; i < samples; i++)
        {
            float angle =
                (preferredAngle + i * angleStep) *
                Mathf.Deg2Rad;

            Vector2 candidate = new Vector2(
                Mathf.Cos(angle),
                Mathf.Sin(angle));

            if (!IsDirectionFree(
                    candidate,
                    checkDistance))
            {
                continue;
            }

            // Prefer directions closer to the destination.
            float score = Vector2.Dot(
                candidate,
                preferred);

            // Prefer the current direction slightly
            // to reduce rapid direction changes.
            score += Vector2.Dot(
                candidate,
                FacingDirection) * 0.15f;

            if (score <= bestScore)
                continue;

            bestScore = score;
            bestDirection = candidate;
        }

        return bestDirection;
    }

    private bool IsDirectionFree(
        Vector2 direction,
        float distance)
    {
        castHits.Clear();

        int count = rb.Cast(
            direction,
            obstacleFilter,
            castHits,
            distance);

        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = castHits[i];

            if (hit.collider == null)
                continue;

            if (hit.rigidbody == rb)
                continue;

            if (Vector2.Dot(
                    hit.normal,
                    direction) < -0.01f)
            {
                return false;
            }
        }

        return true;
    }

    private void OnDisable()
    {
        Stop();
    }

#if UNITY_EDITOR

    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying ||
            !HasDestination)
        {
            return;
        }

        Gizmos.color = Color.cyan;

        Gizmos.DrawLine(
            transform.position,
            Destination);

        Gizmos.DrawWireSphere(
            Destination,
            arrivalDistance);

        Gizmos.color = Color.yellow;

        Gizmos.DrawLine(
            transform.position,
            transform.position +
                (Vector3)(Direction * lookAhead));
    }

#endif
}
