using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor menu for testing the save system: Tools > Save.
/// This file is inside an "Editor" folder, so it is never included in phone builds.
/// </summary>
public static class SaveMenu
{
    [MenuItem("Tools/Save/Delete Save File")]
    private static void DeleteSaveFile()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Delete Save File",
                "Stop Play mode first. Otherwise the game saves again when Play stops.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Delete Save File",
                "Delete the save file? The next Play starts a new game.", "Delete", "Cancel"))
            return;

        SaveManager.DeleteSaveFiles();
        Debug.Log("[Save] Save file deleted. The next Play starts a new game.");
    }

    [MenuItem("Tools/Save/Open Save Folder")]
    private static void OpenSaveFolder()
    {
        EditorUtility.RevealInFinder(Application.persistentDataPath);
    }
}
