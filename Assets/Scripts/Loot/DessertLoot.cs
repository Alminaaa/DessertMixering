
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Collectible dessert dropped by a defeated enemy.
/// Supports both player and comrade collection.
/// </summary>
public class DessertLoot : MonoBehaviour
{
    public enum State
    {
        Grounded,
        Flying,
        Collected
    }

    [Header("Item")]
    [SerializeField] private ItemData item;

    [SerializeField, Min(1)]
    private int amount = 1;

    [Header("Pickup")]
    [SerializeField, Min(0.1f)]
    private float pickupRange = 0.8f;

    [SerializeField, Min(0.01f)]
    private float pickupDelay = 0.2f;

    [Header("Fly Animation")]
    [SerializeField, Min(0.01f)]
    private float flyDuration = 0.3f;

    [SerializeField, Min(0f)]
    private float flyHeight = 0.25f;

    [SerializeField]
    private Vector2 targetOffset =
        new Vector2(0f, 0.2f);

    [Header("Audio")]
    [SerializeField] private AudioClip pickupSFX;

    [SerializeField, Range(0f, 1f)]
    private float pickupSFXVolume = 1f;

    public State CurrentState { get; private set; }

    public ItemData Item => item;

    public int Amount => amount;

    public bool CanBeCollected =>
        isActiveAndEnabled &&
        CurrentState == State.Grounded &&
        pickupTimer >= pickupDelay &&
        item != null &&
        amount > 0;

    private static readonly List<DessertLoot> activeLoot =
        new List<DessertLoot>();

    public static IReadOnlyList<DessertLoot> All =>
        activeLoot;

    private PlayerInventory inventory;
    private Transform player;

    private Vector3 flyStartPosition;
    private Vector3 originalScale;

    private float flyTimer;
    private float pickupTimer;

    // ------------------------------------------------ Initialization

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        activeLoot.Clear();
    }

    private void Awake()
    {
        originalScale = transform.localScale;

        CurrentState = State.Grounded;
    }

    private void OnEnable()
    {
        if (!activeLoot.Contains(this))
            activeLoot.Add(this);
    }

    private void OnDisable()
    {
        activeLoot.Remove(this);
    }

    private void Start()
    {
        inventory = PlayerInventory.Instance;

        if (inventory != null)
            player = inventory.transform;

        if (item == null)
        {
            Debug.LogWarning(
                $"[DessertLoot] {name} has no item assigned.",
                this);
        }
    }

    private void Update()
    {
        switch (CurrentState)
        {
            case State.Grounded:

                pickupTimer += Time.deltaTime;

                if (player == null)
                {
                    inventory = PlayerInventory.Instance;

                    if (inventory != null)
                        player = inventory.transform;
                }

                if (player != null)
                    CheckPickupRange();

                break;

            case State.Flying:

                if (player != null)
                    UpdateFlyAnimation();
                else
                    Destroy(gameObject);

                break;
        }
    }

    // ------------------------------------------------ Player collection

    private void CheckPickupRange()
    {
        if (!CanBeCollected ||
            inventory == null)
        {
            return;
        }

        Vector2 direction =
            (Vector2)player.position -
            (Vector2)transform.position;

        if (direction.sqrMagnitude >
            pickupRange * pickupRange)
        {
            return;
        }

        // Reserve inventory space before flying.
        if (!inventory.TryReserve(item, amount))
            return;

        EnterFlying();
    }

    private void EnterFlying()
    {
        CurrentState = State.Flying;

        flyTimer = 0f;

        flyStartPosition = transform.position;
    }

    private void UpdateFlyAnimation()
    {
        flyTimer += Time.deltaTime;

        float t = Mathf.Clamp01(
            flyTimer / Mathf.Max(0.01f, flyDuration));

        float easedT = t * t;

        Vector3 targetPosition =
            player.position +
            (Vector3)targetOffset;

        targetPosition.z = flyStartPosition.z;

        Vector3 position = Vector3.Lerp(
            flyStartPosition,
            targetPosition,
            easedT);

        position.y +=
            Mathf.Sin(t * Mathf.PI) *
            flyHeight;

        transform.position = position;

        transform.localScale =
            originalScale *
            Mathf.Lerp(1f, 0.25f, t);

        if (t >= 1f)
            EnterCollected();
    }

    private void EnterCollected()
    {
        if (CurrentState != State.Flying)
            return;

        CurrentState = State.Collected;

        inventory.CommitReservation(item, amount);

        // Preserve the existing quest tracking.
        GameStats.Record(
            StatKeys.Collected,
            amount,
            item);

        SoundPlayer.Play(
            pickupSFX,
            pickupSFXVolume,
            0.05f);

        Destroy(gameObject);
    }

    // ------------------------------------------------ Comrade collection

    /// <summary>
    /// Transfers loot into a comrade inventory.
    /// Only grounded loot can be collected.
    /// Returns the amount actually collected.
    /// </summary>
    public int TryCollectByComrade(
        ComradeInventory targetInventory)
    {
        if (!CanBeCollected ||
            targetInventory == null)
        {
            return 0;
        }

        int collected = targetInventory.Add(
            item,
            amount);

        if (collected <= 0)
            return 0;

        amount -= collected;

        // Mark consumed loot immediately, before
        // Unity destroys the object at frame end.
        if (amount <= 0)
        {
            CurrentState = State.Collected;

            Destroy(gameObject);
        }

        GameStats.Record(
            StatKeys.Collected,
            collected,
            item);

        SaveManager.MarkDirty();

        SoundPlayer.Play(
            pickupSFX,
            pickupSFXVolume,
            0.05f);

        return collected;
    }

    private void OnDestroy()
    {
        activeLoot.Remove(this);

        // Release reserved player inventory space
        // if this loot is destroyed mid-flight.
        if (CurrentState == State.Flying &&
            inventory != null)
        {
            inventory.CancelReservation(
                item,
                amount);
        }
    }

#if UNITY_EDITOR

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;

        Gizmos.DrawWireSphere(
            transform.position,
            pickupRange);
    }

#endif
}
