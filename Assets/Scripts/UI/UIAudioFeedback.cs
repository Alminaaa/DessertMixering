using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Plays one SFX for actual menu transitions, including zone-opened upgrades.
/// Attach to the persistent Canvas root, not to a panel that gets hidden.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
[DefaultExecutionOrder(1000)]
public class UIAudioFeedback : MonoBehaviour
{
    [Serializable]
    public class ButtonSound
    {
        [Tooltip("Hierarchy path for identifying this button.")]
        public string name;
        public Button button;
        [Tooltip("Leave empty to use the matching default sound.")]
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
        public bool mute;
    }

    [Header("Audio Clips")]
    [SerializeField] private AudioClip openSound;
    [SerializeField] private AudioClip closeSound;
    [SerializeField] private AudioClip confirmSound;
    [SerializeField, Range(0f, 1f)] private float volume = 1f;

    [Header("Default Button Sounds")]
    [SerializeField] private AudioClip clickSound;
    [SerializeField] private AudioClip plusSound;
    [SerializeField] private AudioClip minusSound;
    [SerializeField] private AudioClip upgradeSound;

    [Header("Individual Sound Volumes")]
    [SerializeField, Range(0f, 1f)] private float openVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float closeVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float confirmVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float clickVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float plusVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float minusVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float upgradeVolume = 1f;

    [Header("Per-Button Sounds (optional)")]
    [SerializeField] private List<ButtonSound> buttonSounds = new List<ButtonSound>();

    [Header("Optional Overrides (auto-linked on the supplied Canvas)")]
    [SerializeField] private GameObject optionsPanel;
    [SerializeField] private GameObject mapPanel;
    [SerializeField] private GameObject comradePanel;
    [SerializeField] private GameObject upgradePanel;
    [SerializeField] private GameObject questPanel;
    [SerializeField] private Button confirmButton;

    private AudioSource source;
    private GameObject[] panels;
    private bool[] wasOpen;
    private bool initialized;
    private readonly Dictionary<Button, UnityAction> bindings = new Dictionary<Button, UnityAction>();
    private readonly List<Button> pendingClicks = new List<Button>();

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
    }

    private void Start()
    {
        if (optionsPanel == null)
            optionsPanel = FindPanel("SafeArea/MenuContainer/OptionsMenu/OptionsPanel");
        if (mapPanel == null)
            mapPanel = FindPanel("SafeArea/MenuContainer/WorldMap/MapPanel");
        if (comradePanel == null)
            comradePanel = FindPanel("SafeArea/MenuContainer/ComradeMenu/ComradePanel");
        if (upgradePanel == null)
            upgradePanel = FindPanel("SafeArea/MenuContainer/UpgradeMenu/UpgradePanel");
        if (questPanel == null)
            questPanel = FindPanel("SafeArea/QuestList/Panel");

        if (confirmButton == null && optionsPanel != null)
        {
            Transform button = optionsPanel.transform.Find("Window/ConfirmButton");
            if (button != null) confirmButton = button.GetComponent<Button>();
        }

        panels = new[] { optionsPanel, mapPanel, comradePanel, upgradePanel, questPanel };
        wasOpen = new bool[panels.Length];
        initialized = true;

        // All menu controllers have already had the opportunity to hide their panels.
        Snapshot();
        RefreshButtonBindings();
    }

    private GameObject FindPanel(string path)
    {
        Transform child = transform.Find(path);
        if (child == null)
            Debug.LogWarning("[UIAudioFeedback] Panel not found: " + path, this);
        return child != null ? child.gameObject : null;
    }

    private void OnEnable()
    {
        if (!initialized) return;
        Snapshot();
        RefreshButtonBindings();
    }

    private void OnDisable()
    {
        foreach (var pair in bindings)
            if (pair.Key != null) pair.Key.onClick.RemoveListener(pair.Value);

        bindings.Clear();
        pendingClicks.Clear();
    }

    // Also called after opening a panel to discover newly instantiated buttons.
    public void RefreshButtonBindings()
    {
        var removed = new List<Button>();
        foreach (var pair in bindings)
            if (pair.Key == null) removed.Add(pair.Key);
        foreach (var button in removed) bindings.Remove(button);

        foreach (Button button in GetComponentsInChildren<Button>(true))
            BindButton(button);

        BindButton(confirmButton);
        foreach (var item in buttonSounds)
            if (item != null) BindButton(item.button);
    }

    private void BindButton(Button button)
    {
        if (button == null || bindings.ContainsKey(button)) return;
        UnityAction listener = () => pendingClicks.Add(button);
        bindings.Add(button, listener);
        button.onClick.AddListener(listener);
    }

    private ButtonSound FindOverride(Button button)
    {
        foreach (var item in buttonSounds)
            if (item != null && item.button == button) return item;
        return null;
    }

    private void Snapshot()
    {
        for (int i = 0; i < panels.Length; i++)
            wasOpen[i] = panels[i] != null && panels[i].activeInHierarchy;
        pendingClicks.Clear();
    }

    private void LateUpdate()
    {
        if (!initialized) return;

        bool opened = false;
        bool closed = false;
        for (int i = 0; i < panels.Length; i++)
        {
            bool isOpen = panels[i] != null && panels[i].activeInHierarchy;

            if (isOpen != wasOpen[i])
            {
                if (isOpen) opened = true;
                else closed = true;
            }

            wasOpen[i] = isOpen;
        }

        bool transitionPlayed = false;
        foreach (var button in pendingClicks)
        {
            if (button == null) continue;
            var custom = FindOverride(button);
            float scale = custom != null ? custom.volume : 1f;

            // A per-button clip (or mute) replaces a default, including menu SFX.
            if (custom != null && (custom.mute || custom.clip != null))
            {
                if (!custom.mute) Play(custom.clip, scale);
                transitionPlayed = true;
                continue;
            }

            if (button == confirmButton || button.name == "ConfirmButton")
            {
                Play(confirmSound, confirmVolume * scale);
                transitionPlayed = true;
                continue;
            }

            if (button.name == "PlusButton")
            {
                Play(plusSound != null ? plusSound : clickSound,
                    (plusSound != null ? plusVolume : clickVolume) * scale);
                if (opened || closed) transitionPlayed = true;
                continue;
            }

            if (button.name == "MinusButton")
            {
                Play(minusSound != null ? minusSound : clickSound,
                    (minusSound != null ? minusVolume : clickVolume) * scale);
                if (opened || closed) transitionPlayed = true;
                continue;
            }

            if (button.name == "ActionButton" || button.name == "UpgradeButton")
            {
                Play(upgradeSound != null ? upgradeSound : clickSound,
                    (upgradeSound != null ? upgradeVolume : clickVolume) * scale);
                if (opened || closed) transitionPlayed = true;
                continue;
            }

            if (!transitionPlayed && (opened || closed))
            {
                Play(opened ? openSound : closeSound,
                    (opened ? openVolume : closeVolume) * scale);
                transitionPlayed = true;
            }
            else
            {
                Play(clickSound, clickVolume * scale);
            }
        }
        pendingClicks.Clear();

        // Zone-opened upgrades and other programmatic transitions still play.
        if (!transitionPlayed)
        {
            if (opened) Play(openSound, openVolume);
            else if (closed) Play(closeSound, closeVolume);
        }

        if (opened) RefreshButtonBindings();
    }

    private void Play(AudioClip clip, float clipVolume)
    {
        if (source != null && clip != null && source.isActiveAndEnabled)
            source.PlayOneShot(clip, Mathf.Clamp01(volume * clipVolume));
    }

    // Optional public setter for a future independent UI volume slider.
    public void SetUIVolume(float value)
    {
        volume = Mathf.Clamp01(value);
    }

#if UNITY_EDITOR
    [ContextMenu("Build / Refresh Button Sound Slots")]
    private void BuildButtonSoundSlots()
    {
        if (Application.isPlaying) return;
        UnityEditor.Undo.RecordObject(this, "Refresh UI Button Sound Slots");

        var refreshed = new List<ButtonSound>();
        foreach (Button button in GetComponentsInChildren<Button>(true))
        {
            ButtonSound existing = FindOverride(button);
            if (existing == null) existing = new ButtonSound { button = button };
            existing.name = RelativePath(button.transform);
            refreshed.Add(existing);
        }

        // Keep intentional assignments outside this Canvas, if any.
        foreach (var item in buttonSounds)
            if (item != null && item.button != null &&
                !item.button.transform.IsChildOf(transform) &&
                item.button.transform != transform && !refreshed.Contains(item))
                refreshed.Add(item);

        refreshed.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        buttonSounds = refreshed;
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
        Debug.Log("[UIAudioFeedback] Button sound slots: " + refreshed.Count, this);
    }

    private string RelativePath(Transform child)
    {
        return UnityEditor.AnimationUtility.CalculateTransformPath(child, transform);
    }
#endif
}
