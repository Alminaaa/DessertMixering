using System;
using UnityEngine;

/// <summary>
/// The mixer lying on the ground at the start of the game.
/// Until it is picked up the player has no mixer and cannot attack.
/// Walking onto it gives the mixer to the player. Saved.
///
/// Without a MixerPickup in the scene the player keeps the mixer (as before).
/// Put this on the mixer object (with a SpriteRenderer for the look).
/// </summary>
public class MixerPickup : MonoBehaviour, ISaveable
{
    [Tooltip("How close the player has to come to pick it up (world units).")]
    [SerializeField, Min(0.1f)] private float pickupRadius = 0.7f;

    [Header("Effects (Optional)")]
    [SerializeField] private AudioClip pickupSFX;
    [SerializeField] private ParticleSystem pickupVFX;
    [SerializeField] private Color pickupVFXColor = Color.white;

    /// <summary>Saves before this version had no mixer flag: those players already have the mixer.</summary>
    private const int FirstVersionWithMixerFlag = 8;

    public bool IsPicked { get; private set; }

    /// <summary>The player picked up the mixer (not fired when a save is loaded).</summary>
    public event Action Picked;

    private void Update()
    {
        if (IsPicked || (SaveManager.Instance != null && !SaveManager.Instance.IsLoaded))
            return;

        PlayerInventory player = PlayerInventory.Instance;

        if (player == null)
            return;

        Vector2 offset = player.transform.position - transform.position;

        if (offset.sqrMagnitude <= pickupRadius * pickupRadius)
            Pick();
    }

    /// <summary>Recording / test helper: gives the mixer without walking to it.</summary>
    public void ForcePick()
    {
        if (!IsPicked)
            Pick();
    }

    private void Pick()
    {
        IsPicked = true;
        SetPlayerMixer(true);

        SoundPlayer.Play(pickupSFX);
        VfxSpawner.Spawn(pickupVFX, transform.position, pickupVFXColor);
        SaveManager.MarkDirty();

        Picked?.Invoke();
        gameObject.SetActive(false);
    }

    private void Apply()
    {
        SetPlayerMixer(IsPicked);
        gameObject.SetActive(!IsPicked);
    }

    private static void SetPlayerMixer(bool hasMixer)
    {
        PlayerAttack attack = FindFirstObjectByType<PlayerAttack>();

        if (attack != null)
            attack.SetHasMixer(hasMixer);
    }

    // ---------------------------------------------------------------- Save / Load

    public void OnNewGame()
    {
        IsPicked = false;
        Apply();
    }

    public void WriteTo(SaveData data)
    {
        data.mixerPicked = IsPicked;
    }

    public void LoadFrom(SaveData data)
    {
        IsPicked = data.mixerPicked || data.version < FirstVersionWithMixerFlag;
        Apply();
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, pickupRadius);
    }
#endif
}
