using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UpgradeType = ComradeUpgradeData.UpgradeType;

[RequireComponent(typeof(InteractionZone))]
public class ComradeUpgradeZone : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private InteractionZone zone;
    [SerializeField] private ComradeUpgrade upgrade;
    [SerializeField] private UpgradeType upgradeType;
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

    private float accumulator, nextCoinTime, displayedFill;
    private bool purchasedThisVisit;
    private int lastLevel = -1;

    private void Awake()
    {
        if (zone == null) zone = GetComponent<InteractionZone>();
        if (upgrade == null) upgrade = GetComponentInParent<ComradeUpgrade>();
    }

    private void Update()
    {
        if (upgrade == null || zone == null) return;
        if (SaveManager.Instance != null && !SaveManager.Instance.IsLoaded) return;
        UpdatePayment();
        RefreshUI();
    }

    private void UpdatePayment()
    {
        if (!zone.IsPlayerInside)
        {
            accumulator = 0f;
            purchasedThisVisit = false;
            return;
        }
        if (requireReentry && purchasedThisVisit) return;
        var player = zone.Player;
        if (!upgrade.HasValidUpgrade(upgradeType) || player == null || player.GetCount(upgrade.MoneyItem) <= 0)
        {
            accumulator = 0f;
            return;
        }
        accumulator += upgrade.GetCost(upgradeType) / Mathf.Max(0.1f, fillDuration) * Time.deltaTime;
        int requested = Mathf.FloorToInt(accumulator);
        if (requested <= 0) return;
        accumulator -= requested;
        int previousLevel = upgrade.GetLevel(upgradeType);
        int paid = upgrade.PayUpgrade(upgradeType, requested, transform.position);
        if (paid > 0 && Time.time >= nextCoinTime)
        {
            nextCoinTime = Time.time + coinInterval;
            if (itemVisualPrefab != null)
                ItemFlyer.Spawn(itemVisualPrefab, upgrade.MoneyItem, player.transform.position + Vector3.up * 0.6f,
                    transform, Vector3.zero, 0.3f, 0.8f, flyingSortingOrder, 0.5f);
            SoundPlayer.Play(payTickSFX, 0.6f, 0.1f);
        }
        if (upgrade.GetLevel(upgradeType) != previousLevel)
        {
            accumulator = 0f;
            purchasedThisVisit = true;
        }
    }

    private void RefreshUI()
    {
        int level = upgrade.GetLevel(upgradeType);
        bool maxed = upgrade.IsMaxed(upgradeType);
        bool locked = upgrade.IsLocked(upgradeType);
        float target = upgrade.GetPaymentProgress01(upgradeType);
        displayedFill = level != lastLevel ? target : Mathf.MoveTowards(displayedFill, target, fillSmoothing * Time.deltaTime);
        lastLevel = level;
        if (fillImage != null) fillImage.fillAmount = displayedFill;
        SetText(costLabel, maxed ? "MAX" : locked ? "LOCKED" : !upgrade.HasValidUpgrade(upgradeType) ? "N/A" : upgrade.GetRemainingCost(upgradeType).ToString());
        SetText(titleLabel, upgradeType.ToString());
        SetText(levelLabel, $"Lv. {level}/{upgrade.GetUnlockedLevelLimit(upgradeType)}");
        string current = $"+{upgrade.GetBonus(upgradeType):0.##}";
        SetText(valueLabel, maxed || locked ? current : $"{current} → +{upgrade.GetNextBonus(upgradeType):0.##}");
    }

    private static void SetText(TMP_Text label, string value)
    {
        if (label != null && label.text != value) label.text = value;
    }

    private void OnDisable()
    {
        accumulator = 0f;
        nextCoinTime = 0f;
        purchasedThisVisit = false;
    }
}
