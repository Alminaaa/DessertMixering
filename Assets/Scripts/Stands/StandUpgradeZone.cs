
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A reusable paid upgrade area.
///
/// While the player stands inside, currency is
/// gradually transferred into the next upgrade.
///
/// Partial payments are stored by StandUpgrade.
/// </summary>
[RequireComponent(typeof(InteractionZone))]
public class StandUpgradeZone : MonoBehaviour
{
    [Header("References (auto-filled if empty)")]
    [SerializeField] private InteractionZone zone;
    [SerializeField] private StandUpgrade standUpgrade;

    [Header("Upgrade Type")]
    [SerializeField]
    private StandUpgrade.UpgradeType upgradeType =
        StandUpgrade.UpgradeType.BakingSpeed;

    [Header("Payment")]
    [Tooltip("Seconds required to pay the full upgrade cost.")]
    [SerializeField, Min(0.1f)]
    private float fillDuration = 2f;

    [Tooltip("Player must leave before buying another level.")]
    [SerializeField]
    private bool requireReentry = true;

    [Header("UI")]
    [SerializeField] private Image fillImage;
    [SerializeField] private TMP_Text costLabel;
    [SerializeField] private TMP_Text titleLabel;
    [SerializeField] private TMP_Text levelLabel;
    [SerializeField] private TMP_Text valueLabel;

    [SerializeField, Min(0.1f)]
    private float fillSmoothing = 3f;

    [Header("Payment Visuals (Optional)")]
    [SerializeField]
    private SpriteRenderer itemVisualPrefab;

    [SerializeField, Min(0.02f)]
    private float coinInterval = 0.06f;

    [SerializeField]
    private int flyingSortingOrder = 20;

    [SerializeField] private AudioClip payTickSFX;

    public StandUpgrade Stand => standUpgrade;

    public StandUpgrade.UpgradeType Type => upgradeType;

    public bool IsPlayerInside =>
        zone != null && zone.IsPlayerInside;

    private float payAccumulator;
    private float coinTimer;
    private float displayedFill;

    private bool purchasedThisVisit;

    private int lastDisplayedLevel = -1;

    private void Awake()
    {
        if (zone == null)
            zone = GetComponent<InteractionZone>();

        if (standUpgrade == null)
        {
            standUpgrade =
                GetComponentInParent<StandUpgrade>();
        }

        if (standUpgrade == null)
        {
            Debug.LogError(
                $"[StandUpgradeZone] {name}: " +
                "No StandUpgrade found.",
                this);
        }
    }

    private void Start()
    {
        RefreshUI(true);
    }

    private void Update()
    {
        if (standUpgrade == null || zone == null)
            return;

        UpdatePayment(Time.deltaTime);

        RefreshUI(false);
    }

    // ------------------------------------------------ Payment

    private void UpdatePayment(float dt)
    {
        if (!IsPlayerInside)
        {
            payAccumulator = 0f;
            purchasedThisVisit = false;
            return;
        }

        if (requireReentry && purchasedThisVisit)
            return;

        if (!standUpgrade.IsUpgradeValid(upgradeType))
        {
            payAccumulator = 0f;
            return;
        }

        PlayerInventory player = zone.Player;

        if (player == null)
            return;

        ItemData currency =
            standUpgrade.GetRequiredItem(upgradeType);

        int cost =
            standUpgrade.GetCost(upgradeType);

        int remaining =
            standUpgrade.GetRemainingCost(upgradeType);

        int previousLevel =
            standUpgrade.GetLevel(upgradeType);

        // Handle fully prepaid or free upgrades.
        if (remaining == 0)
        {
            payAccumulator += dt;

            if (payAccumulator < fillDuration)
                return;

            standUpgrade.PayUpgrade(upgradeType, 0);

            HandleCompletion(previousLevel);

            return;
        }

        if (currency == null ||
            player.GetCount(currency) <= 0)
        {
            payAccumulator = 0f;
            return;
        }

        // Same payment-rate logic as UnlockZone.
        float rate =
            cost / Mathf.Max(0.1f, fillDuration);

        payAccumulator += rate * dt;

        int requestedAmount =
            Mathf.FloorToInt(payAccumulator);

        if (requestedAmount <= 0)
            return;

        payAccumulator -= requestedAmount;

        int amountPaid = standUpgrade.PayUpgrade(
            upgradeType,
            requestedAmount);

        if (amountPaid > 0)
        {
            SpawnPaymentVisual(player, currency, dt);
        }

        HandleCompletion(previousLevel);
    }

    private void HandleCompletion(int previousLevel)
    {
        int newLevel =
            standUpgrade.GetLevel(upgradeType);

        if (newLevel == previousLevel)
            return;

        purchasedThisVisit = true;

        payAccumulator = 0f;
        coinTimer = 0f;

        RefreshUI(true);
    }

    // ------------------------------------------------ Payment visuals

    private void SpawnPaymentVisual(
        PlayerInventory player,
        ItemData currency,
        float dt)
    {
        if (Time.time < coinTimer)
            return;

        coinTimer = Time.time + coinInterval;

        if (itemVisualPrefab != null)
        {
            ItemFlyer.Spawn(
                itemVisualPrefab,
                currency,
                player.transform.position +
                    Vector3.up * 0.6f,
                transform,
                Vector3.zero,
                0.3f,
                0.8f,
                flyingSortingOrder,
                0.5f);
        }

        SoundPlayer.Play(payTickSFX, 0.6f, 0.1f);
    }

    // ------------------------------------------------ UI

    private void RefreshUI(bool instant)
    {
        if (standUpgrade == null)
            return;

        int level =
            standUpgrade.GetLevel(upgradeType);

        int maxLevel =
            standUpgrade.GetMaxLevel(upgradeType);

        bool maxed =
            standUpgrade.IsMaxed(upgradeType);

        int remaining =
            standUpgrade.GetRemainingCost(upgradeType);

        float target =
            standUpgrade.GetPaymentProgress01(upgradeType);

        if (instant || lastDisplayedLevel != level)
        {
            displayedFill = target;
        }
        else
        {
            displayedFill = Mathf.MoveTowards(
                displayedFill,
                target,
                fillSmoothing * Time.deltaTime);
        }

        lastDisplayedLevel = level;

        if (fillImage != null)
            fillImage.fillAmount = displayedFill;

        if (costLabel != null)
        {
            string costText = maxed
                ? "MAX"
                : remaining.ToString();

            SetText(costLabel, costText);
        }

        if (titleLabel != null)
            SetText(titleLabel, GetUpgradeTitle());

        if (levelLabel != null)
        {
            SetText(
                levelLabel,
                $"Lv. {level}/{maxLevel}");
        }

        if (valueLabel != null)
            SetText(valueLabel, GetValueText(maxed));
    }

    private static void SetText(TMP_Text label, string value)
    {
        if (label.text != value)
            label.text = value;
    }

    private string GetUpgradeTitle()
    {
        switch (upgradeType)
        {
            case StandUpgrade.UpgradeType.ProductPrice:
                return "PRICE";

            case StandUpgrade.UpgradeType.BakingSpeed:
                return "BAKING";

            case StandUpgrade.UpgradeType.PermanentProfit:
                return "PROFIT";

            default:
                return "UPGRADE";
        }
    }

    private string GetValueText(bool maxed)
    {
        switch (upgradeType)
        {
            case StandUpgrade.UpgradeType.ProductPrice:
                return maxed
                    ? standUpgrade.CurrentSellPrice.ToString()
                    : $"{standUpgrade.CurrentSellPrice} → " +
                      $"{standUpgrade.NextSellPrice}";

            case StandUpgrade.UpgradeType.BakingSpeed:
                return maxed
                    ? $"{standUpgrade.CurrentBakeTime:F1}s"
                    : $"{standUpgrade.CurrentBakeTime:F1}s → " +
                      $"{standUpgrade.NextBakeTime:F1}s";

            case StandUpgrade.UpgradeType.PermanentProfit:
                return maxed
                    ? $"x{standUpgrade.CurrentProfitMultiplier:F1}"
                    : $"x{standUpgrade.CurrentProfitMultiplier:F1} → " +
                      $"x{standUpgrade.NextProfitMultiplier:F1}";

            default:
                return string.Empty;
        }
    }

    private void OnDisable()
    {
        payAccumulator = 0f;
        coinTimer = 0f;
        purchasedThisVisit = false;
    }
}
