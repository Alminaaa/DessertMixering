using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>World-space payment area for the next product price level.</summary>
[RequireComponent(typeof(InteractionZone))]
public class StandUpgradeZone : MonoBehaviour
{
    [Header("References (auto-filled if empty)")]
    [SerializeField] private InteractionZone zone;
    [SerializeField] private StandUpgrade standUpgrade;
    [Header("Payment")]
    [SerializeField, Min(0.1f)] private float fillDuration = 2f;
    [SerializeField] private bool requireReentry = true;
    [Header("UI")]
    [SerializeField] private Image fillImage;
    [SerializeField] private TMP_Text costLabel;
    [SerializeField] private TMP_Text titleLabel;
    [SerializeField] private TMP_Text levelLabel;
    [SerializeField] private TMP_Text valueLabel;
    [SerializeField, Min(0.1f)] private float fillSmoothing = 3f;
    [Header("Payment Visuals (Optional)")]
    [SerializeField] private SpriteRenderer itemVisualPrefab;
    [SerializeField, Min(0.02f)] private float coinInterval = 0.06f;
    [SerializeField] private int flyingSortingOrder = 20;
    [SerializeField] private AudioClip payTickSFX;

    public StandUpgrade Stand => standUpgrade;
    public bool IsPlayerInside => zone != null && zone.IsPlayerInside;
    private float payAccumulator;
    private float nextCoinTime;
    private float displayedFill;
    private bool purchasedThisVisit;
    private int lastDisplayedLevel = -1;

    private void Awake()
    {
        if (zone == null) zone = GetComponent<InteractionZone>();
        if (standUpgrade == null) standUpgrade = GetComponentInParent<StandUpgrade>();
        if (standUpgrade == null) Debug.LogError($"[StandUpgradeZone] {name}: Missing StandUpgrade.", this);
    }

    private void Start() => RefreshUI(true);

    private void Update()
    {
        if (standUpgrade == null || zone == null) return;
        UpdatePayment(Time.deltaTime);
        RefreshUI(false);
    }

    private void UpdatePayment(float dt)
    {
        if (!IsPlayerInside)
        {
            payAccumulator = 0f;
            purchasedThisVisit = false;
            return;
        }
        if (requireReentry && purchasedThisVisit) return;
        if (!standUpgrade.HasValidUpgrade || zone.Player == null)
        {
            payAccumulator = 0f;
            return;
        }

        var player = zone.Player;
        int previousLevel = standUpgrade.PriceLevel;
        float duration = Mathf.Max(0.1f, fillDuration);
        if (standUpgrade.RemainingCost == 0)
        {
            // Free or fully prepaid upgrades still require a hold.
            payAccumulator += dt;
            if (payAccumulator < duration) return;
            standUpgrade.PayUpgrade(0);
        }
        else
        {
            if (player.GetCount(standUpgrade.MoneyItem) <= 0)
            {
                payAccumulator = 0f;
                return;
            }
            payAccumulator += standUpgrade.NextPriceUpgradeCost / duration * dt;
            int requested = Mathf.FloorToInt(payAccumulator);
            if (requested <= 0) return;
            payAccumulator -= requested;
            int paid = standUpgrade.PayUpgrade(requested);
            if (paid > 0) SpawnPaymentVisual(player);
        }

        if (standUpgrade.PriceLevel != previousLevel)
        {
            purchasedThisVisit = true;
            payAccumulator = 0f;
            RefreshUI(true);
        }
    }

    private void SpawnPaymentVisual(PlayerInventory player)
    {
        if (Time.time < nextCoinTime) return;
        nextCoinTime = Time.time + coinInterval;
        ItemFlyer.Spawn(itemVisualPrefab, standUpgrade.MoneyItem,
            player.transform.position + Vector3.up * 0.6f,
            transform, Vector3.zero, 0.3f, 0.8f, flyingSortingOrder, 0.5f);
        SoundPlayer.Play(payTickSFX, 0.6f, 0.1f);
    }

    private void RefreshUI(bool instant)
    {
        if (standUpgrade == null) return;
        int level = standUpgrade.PriceLevel;
        bool maxed = standUpgrade.IsPriceMaxed;
        float target = standUpgrade.PaymentProgress01;
        displayedFill = instant || lastDisplayedLevel != level ? target : Mathf.MoveTowards(displayedFill, target, fillSmoothing * Time.deltaTime);
        lastDisplayedLevel = level;
        if (fillImage != null) fillImage.fillAmount = displayedFill;
        SetText(costLabel, maxed ? "MAX" : !standUpgrade.HasValidUpgrade ? "LOCKED" : standUpgrade.RemainingCost.ToString());
        SetText(titleLabel, "PRICE");
        SetText(levelLabel, $"Lv. {level}/{standUpgrade.MaxPriceLevel}");
        SetText(valueLabel, maxed ? standUpgrade.CurrentSellPrice.ToString() : $"{standUpgrade.CurrentSellPrice} → {standUpgrade.NextSellPrice}");
    }

    private static void SetText(TMP_Text label, string value)
    {
        if (label != null && label.text != value) label.text = value;
    }

    private void OnDisable()
    {
        payAccumulator = 0f;
        nextCoinTime = 0f;
        purchasedThisVisit = false;
    }
}
