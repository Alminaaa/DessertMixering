using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Keeps parts of the kitchen closed until a quest group is finished.
///
/// - Objects in "Show Objects" are hidden until then (e.g. the tip box).
///   They can stay active in the editor: the gate hides them when the game starts.
/// - Unlock zones in "Reveal Zones" appear when the group is finished
///   (e.g. the cashier unlock zone). Turn their "Visible At Start" OFF.
/// - When it opens during play, the camera shows the first zone (or the first object).
///
/// Put this on an empty scene object that stays active (not on the hidden objects).
/// </summary>
public class QuestGate : MonoBehaviour
{
    [Tooltip("Opens when this quest group is finished.")]
    [SerializeField] private QuestGroup requiredGroup;

    [Tooltip("Hidden until the group is finished.")]
    [SerializeField] private List<GameObject> showObjects = new List<GameObject>();

    [Tooltip("Revealed when the group is finished. Their 'Visible At Start' must be OFF.")]
    [SerializeField] private List<UnlockZone> revealZones = new List<UnlockZone>();

    [Tooltip("Move the camera to what opened when it opens during play.")]
    [SerializeField] private bool focusCameraWhenOpened = true;

    public bool IsOpen { get; private set; }

    private void Awake()
    {
        if (requiredGroup == null)
            Debug.LogError($"[QuestGate] {name}: Required Group is not set.", this);

        SaveManager.Loaded += OnGameLoaded;
    }

    private void OnDestroy()
    {
        SaveManager.Loaded -= OnGameLoaded;

        if (QuestManager.Instance != null)
            QuestManager.Instance.GroupCompleted -= OnGroupCompleted;
    }

    private void OnGameLoaded()
    {
        QuestManager quests = QuestManager.Instance;

        if (quests == null)
        {
            Debug.LogWarning($"[QuestGate] {name}: No QuestManager in the scene. The gate stays open.", this);
            Open(false);
            return;
        }

        quests.GroupCompleted -= OnGroupCompleted;
        quests.GroupCompleted += OnGroupCompleted;

        if (quests.IsGroupCompleted(requiredGroup))
            Open(false);
        else
            Close();
    }

    private void OnGroupCompleted(QuestGroup group, int newLevel)
    {
        if (!IsOpen && group == requiredGroup)
            Open(true);
    }

    private void Close()
    {
        IsOpen = false;

        foreach (GameObject target in showObjects)
        {
            if (target != null)
                target.SetActive(false);
        }

        foreach (UnlockZone zone in revealZones)
        {
            if (zone != null && zone.CurrentState != UnlockZone.State.Hidden)
                Debug.LogWarning($"[QuestGate] {name}: Zone '{zone.name}' is already visible. Turn its 'Visible At Start' OFF.", zone);
        }
    }

    private void Open(bool duringPlay)
    {
        IsOpen = true;
        bool focused = false;

#if UNITY_EDITOR
        if (duringPlay)
            Debug.Log($"[QuestGate] {name} opened (camera: {(CameraDirector.Instance != null ? "found" : "MISSING")}).", this);
#endif

        foreach (UnlockZone zone in revealZones)
        {
            if (zone == null || zone.CurrentState != UnlockZone.State.Hidden)
                continue;

            bool focus = duringPlay && focusCameraWhenOpened && !focused;
            zone.Reveal(false);

            // The gate moves the camera itself, so it does not depend on the zone's own camera setting.
            if (focus && CameraDirector.Instance != null)
            {
                CameraDirector.Instance.Focus(zone.transform.position);
                focused = true;
            }
        }

        foreach (GameObject target in showObjects)
        {
            if (target == null)
                continue;

            target.SetActive(true);

            if (duringPlay && focusCameraWhenOpened && !focused && CameraDirector.Instance != null)
            {
                CameraDirector.Instance.Focus(target.transform.position);
                focused = true;
            }
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;

        foreach (GameObject target in showObjects)
        {
            if (target != null)
                Gizmos.DrawLine(transform.position, target.transform.position);
        }

        foreach (UnlockZone zone in revealZones)
        {
            if (zone != null)
                Gizmos.DrawLine(transform.position, zone.transform.position);
        }
    }
#endif
}
