using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Loads the game when the scene starts and saves it:
/// - a few seconds after something changed (auto save)
/// - when the app goes to the background (important on phones)
/// - when the app is closed
///
/// The file is written safely: first to a temporary file, the old file is kept as a backup.
/// If the save file is broken, the backup is used.
///
/// Put this on a "SaveManager" object in the scene (only one).
/// </summary>
[DefaultExecutionOrder(-100)]
public class SaveManager : MonoBehaviour
{
    [Tooltip("List of every item in the game. Used to turn saved ids back into items.")]
    [SerializeField] private ItemDatabase itemDatabase;

    [Tooltip("After a change, the game is saved within this many seconds.")]
    [SerializeField, Min(1f)] private float autoSaveInterval = 5f;

    [Tooltip("OFF: in the editor every Play starts a new game and the save file is never touched.")]
    [SerializeField] private bool useSaveInEditor = true;

    private const string FileName = "save.json";

    public static SaveManager Instance { get; private set; }

    public static string SavePath => Path.Combine(Application.persistentDataPath, FileName);
    private static string TempPath => SavePath + ".tmp";
    private static string BackupPath => SavePath + ".bak";

    public ItemDatabase Items => itemDatabase;

    /// <summary>True after the game has been loaded (or a new game was started).</summary>
    public bool IsLoaded { get; private set; }

    /// <summary>
    /// Fired once, right after every saveable was loaded (or a new game was started).
    /// Use it for work that needs everything loaded, e.g. quests applying level limits.
    /// Subscribe in Awake.
    /// </summary>
    public static event Action Loaded;

    private bool IsSavingEnabled => !Application.isEditor || useSaveInEditor;

    private readonly List<ISaveable> saveables = new List<ISaveable>();
    private bool isDirty;
    private float dirtyTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        Loaded = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[Save] There is more than one SaveManager in the scene. This one is disabled.", this);
            enabled = false;
            return;
        }

        Instance = this;

        if (itemDatabase == null)
            Debug.LogError("[Save] No Item Database assigned. Saved items cannot be loaded.", this);
    }

    private void Start()
    {
        CollectSaveables();
        LoadOrStartNewGame();
        IsLoaded = true;
        Loaded?.Invoke();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // ---------------------------------------------------------------- Public

    /// <summary>Call this whenever something worth saving changed. Saving happens a bit later.</summary>
    public static void MarkDirty()
    {
        if (Instance != null)
            Instance.isDirty = true;
    }

    /// <summary>Writes the save file immediately.</summary>
    public void SaveNow()
    {
        if (!IsLoaded || !IsSavingEnabled)
            return;

        SaveData data = new SaveData
        {
            savedAtUtc = DateTime.UtcNow.ToString("o")
        };

        foreach (ISaveable saveable in saveables)
        {
            if (saveable != null)
                saveable.WriteTo(data);
        }

        if (WriteFile(data))
        {
            isDirty = false;
            dirtyTimer = 0f;
        }
    }

    /// <summary>Deletes the save file and its backup (used by the editor menu).</summary>
    public static void DeleteSaveFiles()
    {
        TryDelete(SavePath);
        TryDelete(TempPath);
        TryDelete(BackupPath);
    }

    // ---------------------------------------------------------------- Unity events

    private void Update()
    {
        if (!isDirty || !IsLoaded)
            return;

        dirtyTimer += Time.unscaledDeltaTime;

        if (dirtyTimer >= autoSaveInterval)
            SaveNow();
    }

    private void OnApplicationPause(bool paused)
    {
        // Phones can kill a paused app at any time without calling OnApplicationQuit.
        if (paused)
            SaveNow();
    }

    private void OnApplicationQuit()
    {
        SaveNow();
    }

    // ---------------------------------------------------------------- Load

    private void CollectSaveables()
    {
        saveables.Clear();

        MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (MonoBehaviour behaviour in behaviours)
        {
            if (behaviour is ISaveable saveable)
                saveables.Add(saveable);
        }
    }

    private void LoadOrStartNewGame()
    {
        SaveData data = IsSavingEnabled ? ReadSave() : null;

        if (data == null)
        {
            foreach (ISaveable saveable in saveables)
                saveable.OnNewGame();

            Log("New game started.");

            // Write the first save soon, so the starting state is kept.
            MarkDirty();
            return;
        }

        foreach (ISaveable saveable in saveables)
            saveable.LoadFrom(data);

        Log($"Game loaded (saved at {data.savedAtUtc}).");
    }

    private SaveData ReadSave()
    {
        SaveData data = ReadFile(SavePath);
        if (data != null)
            return data;

        data = ReadFile(BackupPath);
        if (data != null)
            Debug.LogWarning("[Save] The save file was missing or broken. The backup was loaded.");

        return data;
    }

    private static SaveData ReadFile(string path)
    {
        if (!File.Exists(path))
            return null;

        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
                return null;

            return JsonUtility.FromJson<SaveData>(json);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Save] Could not read {path}: {e.Message}");
            return null;
        }
    }

    // ---------------------------------------------------------------- Write

    private bool WriteFile(SaveData data)
    {
        try
        {
            string json = JsonUtility.ToJson(data, true);

            // 1. Write everything to a temporary file first.
            File.WriteAllText(TempPath, json);

            // 2. Keep the previous save as a backup.
            if (File.Exists(SavePath))
            {
                File.Copy(SavePath, BackupPath, true);
                File.Delete(SavePath);
            }

            // 3. Only now the temporary file becomes the real save.
            File.Move(TempPath, SavePath);

            Log("Saved.");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[Save] Could not write the save file: {e.Message}");
            return false;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Save] Could not delete {path}: {e.Message}");
        }
    }

    private void Log(string message)
    {
#if UNITY_EDITOR
        Debug.Log($"[Save] {message}", this);
#endif
    }

#if UNITY_EDITOR
    [ContextMenu("Save Now")]
    private void EditorSaveNow()
    {
        if (Application.isPlaying)
            SaveNow();
    }
#endif
}
