using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > UI > Apply Game Font To All Texts
///
/// Uses the TextMeshPro font asset in Assets/Art/Font for every text:
/// - Sets it as the TextMeshPro default font (texts made later, also by code, use it).
/// - Puts it on every TextMeshPro text in all prefabs under Assets/Prefabs.
/// - Puts it on every TextMeshPro text in the open scene (save the scene afterwards).
///
/// First make the font asset: right click the .otf/.ttf > Create > TextMeshPro > Font Asset.
/// Prefab files are changed directly: commit your work first.
/// </summary>
public static class FontSetup
{
    private const string FontFolder = "Assets/Art/Font";

    [MenuItem("Tools/UI/Apply Game Font To All Texts")]
    private static void Apply()
    {
        TMP_FontAsset font = FindFontAsset();

        if (font == null)
        {
            EditorUtility.DisplayDialog("Apply Game Font",
                "No TextMeshPro font asset found in " + FontFolder + ".\n\n" +
                "Right click the font file > Create > TextMeshPro > Font Asset, then try again.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Apply Game Font",
                $"Use '{font.name}' for every text in all prefabs and the open scene?\n\n" +
                "Commit your work first so it can be undone.", "Apply", "Cancel"))
        {
            return;
        }

        SetDefaultFont(font);

        int prefabTexts = 0;
        int prefabCount = 0;

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject root = PrefabUtility.LoadPrefabContents(path);

            try
            {
                int changed = ApplyTo(root.GetComponentsInChildren<TMP_Text>(true), font, false);

                if (changed > 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    prefabTexts += changed;
                    prefabCount++;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        TMP_Text[] sceneTexts = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int sceneChanged = ApplyTo(sceneTexts, font, true);

        if (sceneChanged > 0)
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        AssetDatabase.SaveAssets();

        Debug.Log($"[FontSetup] '{font.name}' set as default and applied to {prefabTexts} texts in {prefabCount} prefabs " +
                  $"and {sceneChanged} texts in the scene. Save the scene with Ctrl+S.");
    }

    private static int ApplyTo(TMP_Text[] texts, TMP_FontAsset font, bool recordUndo)
    {
        int changed = 0;

        foreach (TMP_Text text in texts)
        {
            if (text == null || text.font == font)
                continue;

            if (recordUndo)
                Undo.RecordObject(text, "Apply Game Font");

            // The new font's own material is used, so outline settings made on the old material are reset.
            text.font = font;
            text.fontSharedMaterial = font.material;
            EditorUtility.SetDirty(text);
            changed++;
        }

        return changed;
    }

    private static void SetDefaultFont(TMP_FontAsset font)
    {
        TMP_Settings settings = Resources.Load<TMP_Settings>("TMP Settings");

        if (settings == null)
        {
            Debug.LogWarning("[FontSetup] TMP Settings not found: the default font was not changed.");
            return;
        }

        SerializedObject serialized = new SerializedObject(settings);
        SerializedProperty property = serialized.FindProperty("m_defaultFontAsset");

        if (property == null)
        {
            Debug.LogWarning("[FontSetup] Default font field not found in TMP Settings.");
            return;
        }

        property.objectReferenceValue = font;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(settings);
    }

    private static TMP_FontAsset FindFontAsset()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { FontFolder }))
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));

            if (font != null)
                return font;
        }

        return null;
    }
}
