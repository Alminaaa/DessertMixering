/// <summary>
/// Implement this on any MonoBehaviour that has something to save.
/// SaveManager finds every ISaveable in the scene automatically.
/// </summary>
public interface ISaveable
{
    /// <summary>No save file exists: set up the starting state (e.g. starting money).</summary>
    void OnNewGame();

    /// <summary>Copy this object's state into the save data.</summary>
    void WriteTo(SaveData data);

    /// <summary>Restore this object's state from the save data.</summary>
    void LoadFrom(SaveData data);
}
