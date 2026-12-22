using UnityEditor;
using UnityEngine;

public static class MixerVisualSetup
{
    private const string FrameRoot =
    "Assets/Art/Characters/Comrades/Frames/";


    [MenuItem("Sweet Mixering/Setup Selected Mixer Prefab")]
    private static void Setup()
    {
        GameObject selected = Selection.activeObject as GameObject;
        if (selected == null || !PrefabUtility.IsPartOfPrefabAsset(selected) ||
            selected.GetComponent<MixerComrade>() == null)
        {
            EditorUtility.DisplayDialog("Mixer setup",
                "Select the original MixerComrade_01 prefab asset in the Project window (not a scene instance).", "OK");
            return;
        }
        string path = AssetDatabase.GetAssetPath(selected);
        if (!path.EndsWith(".prefab"))
        {
            EditorUtility.DisplayDialog("Mixer setup", "Select a .prefab asset.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Mixer setup",
             "Update the selected mixer prefab's visual only? Existing gameplay components, IDs and references are retained.", "Update", "Cancel")) return;

        Sprite[][] cat = LoadSet("Cat", 300f);
        Sprite[][] deer = LoadSet("Deer", 310f);
        if (cat == null || deer == null) return;

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Transform visual = root.transform.Find("Visual");
            SpriteRenderer sr = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
            if (sr == null)
            {
                Debug.LogError("[Mixer setup] Existing Visual/SpriteRenderer not found. Prefab left unchanged.");
                return;
            }

            MixerComradeVisual animator = root.GetComponent<MixerComradeVisual>();
            if (animator == null) animator = root.AddComponent<MixerComradeVisual>();
            SerializedObject so = new SerializedObject(animator);
            so.FindProperty("spriteRenderer").objectReferenceValue = sr;
            AssignSet(so.FindProperty("puding"), cat);
            AssignSet(so.FindProperty("sutlac"), deer);
            so.FindProperty("walkFramesPerSecond").floatValue = 8f;
            so.FindProperty("idleFrameIndex").intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Move only the render child: physics, root scale, CarryPoint and gameplay references stay intact.
            visual.localPosition = new Vector3(0f, -0.28f, visual.localPosition.z);
            visual.localScale = Vector3.one;
            sr.color = Color.white;
            sr.sprite = cat[0][1];
            sr.flipX = false;
            sr.flipY = false;
            sr.enabled = true;
            visual.gameObject.SetActive(true);
            Transform oldPlaceholder = visual.Find("MixerVisual");
            if (oldPlaceholder != null) oldPlaceholder.gameObject.SetActive(false);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log("[Mixer setup] Updated " + path +
                      ". Cat = Puding, Deer = Sutlac. All instances inherit the visual component.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static Sprite[][] LoadSet(string species, float ppu)
    {
        string[] dirs = { "Down", "Up", "Right" };
        Sprite[][] result = new Sprite[3][];
        for (int d = 0; d < dirs.Length; d++)
        {
            result[d] = new Sprite[4];
            for (int f = 0; f < 4; f++)
            {
                string path = FrameRoot + species + "/" + dirs[d] + "/" + (f + 1) + ".png";
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    Debug.LogError("[Mixer setup] Missing frame: " + path);
                    return null;
                }
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = ppu;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = 512;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                TextureImporterSettings settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
                settings.spritePivot = new Vector2(0.5f, 0f);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();

                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null)
                {
                    Debug.LogError("[Mixer setup] Sprite import failed: " + path);
                    return null;
                }
                result[d][f] = sprite;
            }
        }
        return result;
    }

    private static void AssignSet(SerializedProperty set, Sprite[][] frames)
    {
        string[] names = { "down", "up", "right" };
        for (int i = 0; i < names.Length; i++)
        {
            SerializedProperty list = set.FindPropertyRelative(names[i]);
            list.arraySize = frames[i].Length;
            for (int j = 0; j < frames[i].Length; j++)
                list.GetArrayElementAtIndex(j).objectReferenceValue = frames[i][j];
        }
    }
}
