using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Recording
///   Add Recording Shortcuts To Scene - adds the RecordingShortcuts object (F1-F8, H, K).
///   New Game (Delete Save)           - the next Play starts from the very beginning.
/// </summary>
public static class RecordingMenu
{
    [MenuItem("Tools/Recording/Add Recording Shortcuts To Scene")]
    private static void AddShortcuts()
    {
        RecordingShortcuts shortcuts = Object.FindAnyObjectByType<RecordingShortcuts>(FindObjectsInactive.Include);
        if (shortcuts == null)
        {
            GameObject go = new GameObject("RecordingShortcuts");
            Undo.RegisterCreatedObjectUndo(go, "Add RecordingShortcuts");
            shortcuts = go.AddComponent<RecordingShortcuts>();
        }

        EditorSceneManager.MarkSceneDirty(shortcuts.gameObject.scene);
        Selection.activeGameObject = shortcuts.gameObject;
        EditorUtility.DisplayDialog("Recording Shortcuts",
            "Added. Save the scene.\n\nIn Play mode:\n" +
            "F1 +1000 money   F2 finish quest group   F3 open waiting zones   F4 mixer\n" +
            "F5 Kitchen ready   F6 Croissant gate   F7 Everything open   F8 fill stands\n" +
            "T tip box window   G fail ad setup   H hide UI   K slow motion", "OK");
    }

    [MenuItem("Tools/Recording/New Game (Delete Save)")]
    private static void NewGame()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("New Game", "Stop Play mode first.", "OK");
            return;
        }

        SaveManager.DeleteSaveFiles();
        Debug.Log("[Recording] Save deleted. The next Play starts a new game.");
    }
}
