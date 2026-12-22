using UnityEngine;

/// <summary>
/// Distance settings for world sounds (oven, sale, cash desk, enemies).
/// Within Full Volume Distance the sound is at full volume; it gets quieter
/// with distance and is silent at Silent Distance. Distances are world units
/// measured from the camera center (the camera follows the player).
/// </summary>
public class SpatialAudioSettings : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float fullVolumeDistance = 3f;
    [SerializeField, Min(0.2f)] private float silentDistance = 12f;

    private void Awake()
    {
        Apply();
    }

    private void OnValidate()
    {
        if (silentDistance <= fullVolumeDistance)
            silentDistance = fullVolumeDistance + 0.1f;

        Apply();
    }

    private void Apply()
    {
        SoundPlayer.SpatialMinDistance = fullVolumeDistance;
        SoundPlayer.SpatialMaxDistance = silentDistance;
    }
}
