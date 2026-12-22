using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Keeps an area closed until an UnlockZone is paid.
/// While locked: the barrier object is shown (its collider blocks the way) and the
/// listed fences cannot be jumped over. When the zone is paid: the barrier disappears
/// and the fences can be jumped over again. Works with saved games.
///
/// Put this on an always-active parent; the barrier is a child that gets hidden.
/// </summary>
public class UnlockBlocker : MonoBehaviour
{
    [SerializeField] private UnlockZone zone;

    [Tooltip("Shown while locked (sprite + solid collider).")]
    [SerializeField] private GameObject barrier;

    [Tooltip("Fences around the locked area: no jumping over them while locked.")]
    [SerializeField] private List<VaultableObstacle> lockedFences = new List<VaultableObstacle>();

    [Header("Effects (optional)")]
    [SerializeField] private ParticleSystem openVFX;
    [SerializeField] private Color openVFXColor = Color.white;
    [SerializeField] private AudioClip openSFX;

    private void OnEnable()
    {
        if (zone != null)
            zone.Unlocked += OnUnlocked;

        SaveManager.Loaded += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        if (zone != null)
            zone.Unlocked -= OnUnlocked;

        SaveManager.Loaded -= Refresh;
    }

    private void Refresh()
    {
        Apply(zone != null && zone.CurrentState == UnlockZone.State.Unlocked);
    }

    private void OnUnlocked(UnlockZone unlocked)
    {
        if (barrier != null && barrier.activeSelf)
        {
            VfxSpawner.Spawn(openVFX, barrier.transform.position, openVFXColor);
            SoundPlayer.PlayAt(openSFX, barrier.transform.position);
        }

        Apply(true);
    }

    private void Apply(bool open)
    {
        if (barrier != null)
            barrier.SetActive(!open);

        foreach (VaultableObstacle fence in lockedFences)
        {
            if (fence != null)
                fence.enabled = open;
        }
    }
}
