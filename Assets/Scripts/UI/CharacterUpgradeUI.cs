using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Character screen: shows the level shards and the four permanent upgrades
/// (max capacity, attack power, attack speed, move speed). One tap on a row's button spends shards.
/// Opened by the Character button of the bottom menu; closed with X or a tap outside the window.
///
/// Put this on the CharacterUpgrade object under Canvas > SafeArea (stays active).
/// The Panel child is shown and hidden. Tools > Character > Create Character Upgrade UI builds it.
/// </summary>
public class CharacterUpgradeUI : MonoBehaviour
{
    [Serializable]
    public class Row
    {
        public CharacterProgress.StatType type;
        public TMP_Text nameText;
        public TMP_Text levelText;
        public TMP_Text valueText;
        public Button upgradeButton;
        public Image upgradeButtonImage;
        public TMP_Text upgradeButtonText;
    }

    [Header("References")]
    [Tooltip("Dark background + window. Hidden while closed.")]
    [SerializeField] private GameObject panel;

    [Tooltip("The button that opens this screen (bottom menu > Character).")]
    [SerializeField] private Button openButton;

    [SerializeField] private Button closeButton;

    [Tooltip("Full screen dark background. Tapping it closes the screen.")]
    [SerializeField] private Button closeArea;

    [SerializeField] private TMP_Text shardsText;

    [SerializeField] private List<Row> rows = new List<Row>();

    [Header("Look")]
    [SerializeField] private Color readyColor = new Color(0.22f, 0.68f, 0.3f, 1f);
    [SerializeField] private Color lockedColor = new Color(0.6f, 0.6f, 0.6f, 1f);

    [Header("Effects (Optional)")]
    [SerializeField] private AudioClip openSFX;

    public bool IsOpen => panel != null && panel.activeSelf;

    private CharacterProgress progress;

    private void Awake()
    {
        if (panel == null)
            Debug.LogError($"[CharacterUpgradeUI] {name}: Panel is not set.", this);

        if (openButton != null)
            openButton.onClick.AddListener(Open);

        if (closeButton != null)
            closeButton.onClick.AddListener(Close);

        if (closeArea != null)
            closeArea.onClick.AddListener(Close);

        foreach (Row row in rows)
        {
            CharacterProgress.StatType type = row.type;

            if (row.upgradeButton != null)
                row.upgradeButton.onClick.AddListener(() => OnUpgrade(type));
        }

        if (panel != null)
            panel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (progress != null)
            progress.Changed -= Refresh;
    }

    public void Open()
    {
        if (panel == null)
            return;

        if (progress == null)
        {
            progress = CharacterProgress.Instance;

            if (progress == null)
            {
                Debug.LogWarning("[CharacterUpgradeUI] No CharacterProgress on the Player.", this);
                return;
            }

            progress.Changed += Refresh;
        }

        panel.SetActive(true);
        SoundPlayer.Play(openSFX);
        Refresh();
    }

    public void Close()
    {
        if (panel != null)
            panel.SetActive(false);
    }

    private void OnUpgrade(CharacterProgress.StatType type)
    {
        if (progress != null)
            progress.Upgrade(type);
    }

    private void Refresh()
    {
        if (progress == null || !IsOpen)
            return;

        if (shardsText != null)
            shardsText.text = $"Shards: {progress.Shards}";

        foreach (Row row in rows)
        {
            CharacterProgress.StatTrack track = progress.GetTrack(row.type);

            if (track == null)
                continue;

            int level = progress.GetLevel(row.type);
            bool maxed = progress.IsMaxed(row.type);
            bool canUpgrade = progress.CanUpgrade(row.type);

            if (row.nameText != null)
                row.nameText.text = track.displayName;

            if (row.levelText != null)
                row.levelText.text = $"Lv {level}/{track.maxLevel}";

            if (row.valueText != null)
            {
                string current = progress.GetValueText(row.type, level);
                row.valueText.text = maxed ? current : $"{current} > {progress.GetValueText(row.type, level + 1)}";
            }

            if (row.upgradeButton != null)
                row.upgradeButton.interactable = canUpgrade;

            if (row.upgradeButtonImage != null)
                row.upgradeButtonImage.color = canUpgrade ? readyColor : lockedColor;

            if (row.upgradeButtonText != null)
                row.upgradeButtonText.text = maxed ? "MAX" : $"Upgrade ({track.shardCost})";
        }
    }
}
