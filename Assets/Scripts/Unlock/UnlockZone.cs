
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A paid area that opens something (a stand, a new region...).
///
/// - While hidden, nothing of it is visible.
/// - When visible, it shows the remaining cost and fills from bottom to top.
/// - While the player stands inside, money pours into it. Paying can stop at any time;
///   the paid amount is kept (e.g. 120 of 200 paid -> shows 80, bar 60% full).
/// - When fully paid, the targets appear, this zone disappears and the next zones are revealed
///   (the camera shows the first of them).
///
/// The targets can stay active in the editor: the zone hides them when the game starts.
/// Everything is saved.
///
/// Put this on the root of the unlock zone, together with a BoxCollider2D.
/// </summary>
[RequireComponent(typeof(InteractionZone))]
public class UnlockZone : MonoBehaviour, ISaveable
{
    public enum State
    {
        Hidden,   // Not shown yet
        Visible,  // Shown, waiting for money
        Unlocked  // Paid: targets are open, zone is gone
    }

    [Header("Cost")]
    [Min(1)] public int cost = 100;

    [Tooltip("The money item (Money).")]
    [SerializeField] private ItemData moneyItem;

    [Header("What Opens")]
    [Tooltip("Objects shown when this zone is paid (e.g. a stand). Hidden until then.")]
    [SerializeField] private List<GameObject> unlockTargets = new List<GameObject>();

    [Tooltip("Zones revealed when this one is paid. The camera shows the first one.")]
    [SerializeField] private List<UnlockZone> nextZones = new List<UnlockZone>();

    [Header("Start")]
    [Tooltip("ON: visible when a new game starts (the first zone). OFF: revealed by another zone.")]
    [SerializeField] private bool visibleAtStart;

    [Tooltip("Move the camera here when this zone appears (also at the start of a new game).")]
    [SerializeField] private bool focusCameraWhenRevealed = true;

    [Header("Payment")]
    [Tooltip("Seconds to pay the full cost, whatever the amount.")]
    [Min(0.1f)] public float fillDuration = 1.5f;

    [Tooltip("A coin visual flies every this many seconds while paying.")]
    [SerializeField, Min(0.02f)] private float coinInterval = 0.06f;

    [SerializeField] private SpriteRenderer itemVisualPrefab;
    [SerializeField] private int flyingSortingOrder = 20;

    [Header("UI")]
    [Tooltip("Image with Image Type = Filled, Fill Method = Vertical, Fill Origin = Bottom.")]
    [SerializeField] private Image fillImage;

    [Tooltip("Shows the remaining cost.")]
    [SerializeField] private TMP_Text costLabel;

    [Tooltip("How fast the bar catches up (per second).")]
    [SerializeField, Min(0.1f)] private float fillSmoothing = 3f;

    [Header("Effects")]
    [SerializeField] private AudioClip payTickSFX;
    [SerializeField] private AudioClip unlockSFX;
    [SerializeField] private ParticleSystem unlockVFX;
    [SerializeField] private Color unlockVFXColor = Color.white;

    [Header("Save")]
    [Tooltip("Unique name for the save file. Every unlock zone needs a different one.")]
    [SerializeField] private string saveId = "unlock_zone";

    public State CurrentState { get; private set; } = State.Hidden;

    /// <summary>Fired when the zone is fully paid during play (not when a save is loaded).</summary>
    public event System.Action<UnlockZone> Unlocked;

    /// <summary>The unique save name. Quest tasks use it to find this zone.</summary>
    public string SaveId => saveId;

    public int Paid { get; private set; }

    public int Remaining => Mathf.Max(0, cost - Paid);

    public float Progress01 =>
        cost > 0
            ? Mathf.Clamp01((float)Paid / cost)
            : 1f;

    private InteractionZone zone;

    private float payAccumulator;
    private float coinTimer;
    private float displayedFill;

    private int lastShownRemaining = -1;

    private void Awake()
    {
        zone = GetComponent<InteractionZone>();

        if (moneyItem == null)
        {
            Debug.LogError(
                $"[UnlockZone] {name}: Money Item is not set.",
                this);
        }
    }

    private void Update()
    {
        if (CurrentState != State.Visible)
            return;

        // A saved partial payment can cover the entire cost after balancing.
        // Complete only during gameplay, after all saveables have been loaded.
        if (SaveManager.Instance != null &&
            !SaveManager.Instance.IsLoaded)
            return;

        if (Remaining == 0)
        {
            Unlock();
            return;
        }

        UpdatePayment(Time.deltaTime);

        if (CurrentState == State.Visible)
            UpdateUI(Time.deltaTime, false);
    }

    // ---------------------------------------------------------------- Payment

    private void UpdatePayment(float dt)
    {
        if (zone == null ||
            !zone.IsPlayerInside ||
            moneyItem == null)
        {
            payAccumulator = 0f;
            return;
        }

        PlayerInventory player = zone.Player;

        if (player == null)
            return;

        int money = player.GetCount(moneyItem);

        if (money <= 0)
        {
            payAccumulator = 0f;
            return;
        }

        // The full cost always takes about "fillDuration" seconds.
        payAccumulator +=
            cost / Mathf.Max(0.1f, fillDuration) * dt;

        int amount = Mathf.FloorToInt(payAccumulator);

        if (amount <= 0)
            return;

        payAccumulator -= amount;

        amount = Mathf.Min(amount, Remaining, money);

        if (amount <= 0 ||
            !player.TryRemove(moneyItem, amount))
            return;

        Paid += amount;

        SaveManager.MarkDirty();

        SpawnCoin(player);

        if (Paid >= cost)
            Unlock();
    }

    private void SpawnCoin(PlayerInventory player)
    {
        coinTimer -= Time.deltaTime;

        if (coinTimer > 0f)
            return;

        coinTimer = coinInterval;

        Vector3 landing =
            transform.position +
            (Vector3)(Random.insideUnitCircle * 0.3f);

        ItemFlyer.Spawn(
            itemVisualPrefab,
            moneyItem,
            player.transform.position + Vector3.up * 0.6f,
            null,
            landing,
            0.3f,
            0.8f,
            flyingSortingOrder,
            0.5f);

        SoundPlayer.Play(payTickSFX, 0.6f, 0.1f);
    }

    // ---------------------------------------------------------------- State changes

    /// <summary>
    /// Makes this zone appear.
    /// With "focus", the camera shows it.
    /// </summary>
    /// <summary>
    /// False when the zone sits under a turned off object (e.g. TestObjects).
    /// The camera never shows such a zone, because the player cannot see it.
    /// </summary>
    private bool IsParentActive => transform.parent == null || transform.parent.gameObject.activeInHierarchy;

    public void Reveal(bool focus)
    {
        if (CurrentState != State.Hidden)
            return;

        CurrentState = State.Visible;

        ApplyState();

        SaveManager.MarkDirty();

        if (focus &&
            focusCameraWhenRevealed &&
            IsParentActive &&
            CameraDirector.Instance != null)
        {
            CameraDirector.Instance.Focus(transform.position);
        }
    }

    /// <summary>Recording / test helper: opens this zone at once without paying.</summary>
    public void ForceUnlock()
    {
        if (CurrentState == State.Unlocked)
            return;

        if (CurrentState == State.Hidden)
            Reveal(false);

        Unlock();
    }

    private void Unlock()
    {
        if (CurrentState != State.Visible)
            return;

        CurrentState = State.Unlocked;

        Paid = Mathf.Max(0, cost);

        SoundPlayer.Play(unlockSFX);

        VfxSpawner.Spawn(
            unlockVFX,
            transform.position,
            unlockVFXColor);

        // Reveal the next zones before hiding this one.
        // The camera shows the first.
        for (int i = 0; i < nextZones.Count; i++)
        {
            if (nextZones[i] != null)
                nextZones[i].Reveal(i == 0);
        }

        SaveManager.MarkDirty();

        ApplyState();

        Unlocked?.Invoke(this);
    }

    /// <summary>
    /// Shows or hides this zone and its targets
    /// to match the current state.
    /// </summary>
    private void ApplyState()
    {
        foreach (GameObject target in unlockTargets)
        {
            if (target != null)
            {
                target.SetActive(
                    CurrentState == State.Unlocked);
            }
        }

        if (CurrentState == State.Visible)
        {
            payAccumulator = 0f;

            UpdateUI(0f, true);
        }

        gameObject.SetActive(
            CurrentState == State.Visible);
    }

    // ---------------------------------------------------------------- UI

    private void UpdateUI(float dt, bool instant)
    {
        float target = Progress01;

        displayedFill = instant
            ? target
            : Mathf.MoveTowards(
                displayedFill,
                target,
                fillSmoothing * dt);

        if (fillImage != null)
            fillImage.fillAmount = displayedFill;

        if (costLabel != null &&
            lastShownRemaining != Remaining)
        {
            lastShownRemaining = Remaining;

            costLabel.text = Remaining.ToString();
        }
    }

    // ---------------------------------------------------------------- Save / Load

    public void OnNewGame()
    {
        Paid = 0;

        CurrentState = visibleAtStart
            ? State.Visible
            : State.Hidden;

        ApplyState();

        if (visibleAtStart &&
            focusCameraWhenRevealed &&
            IsParentActive &&
            CameraDirector.Instance != null)
        {
            CameraDirector.Instance.Focus(transform.position);
        }
    }

    public void WriteTo(SaveData data)
    {
        data.unlockZones.Add(new SaveData.UnlockZoneState
        {
            id = saveId,
            state = (int)CurrentState,
            paid = Paid
        });
    }

    public void LoadFrom(SaveData data)
    {
        Paid = 0;

        CurrentState = visibleAtStart
            ? State.Visible
            : State.Hidden;

        if (data.unlockZones != null)
        {
            foreach (SaveData.UnlockZoneState saved in data.unlockZones)
            {
                if (saved == null || saved.id != saveId)
                    continue;

                CurrentState =
                    (State)Mathf.Clamp(saved.state, 0, 2);

                Paid = CurrentState == State.Unlocked
                    ? Mathf.Max(0, cost)
                    : Mathf.Clamp(
                        saved.paid,
                        0,
                        Mathf.Max(0, cost));

                break;
            }
        }

        lastShownRemaining = -1;
        payAccumulator = 0f;
        coinTimer = 0f;

        ApplyState();
    }

#if UNITY_EDITOR

    // Shows which zones come next (yellow lines).
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;

        foreach (UnlockZone next in nextZones)
        {
            if (next != null)
            {
                Gizmos.DrawLine(
                    transform.position,
                    next.transform.position);
            }
        }

        Gizmos.color = Color.green;

        foreach (GameObject target in unlockTargets)
        {
            if (target != null)
            {
                Gizmos.DrawLine(
                    transform.position,
                    target.transform.position);
            }
        }
    }

#endif
}
