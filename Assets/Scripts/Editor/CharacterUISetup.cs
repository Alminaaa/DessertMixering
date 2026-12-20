using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > Character > Create Character Upgrade UI
///
/// Builds the character screen under Canvas > SafeArea with every reference connected,
/// and connects the bottom menu's CharacterButton to open it (if it is found).
/// Colors and sizes are placeholders. Ctrl+Z removes what it created.
/// </summary>
public static class CharacterUISetup
{
    private static readonly Color TextDark = new Color(0.22f, 0.16f, 0.1f, 1f);
    private static readonly Color WindowColor = new Color(0.99f, 0.95f, 0.86f, 1f);
    private static readonly Color RowColor = new Color(1f, 1f, 1f, 0.95f);

    private static readonly (CharacterProgress.StatType type, string name)[] Stats =
    {
        (CharacterProgress.StatType.Capacity, "Max Capacity"),
        (CharacterProgress.StatType.AttackPower, "Attack Power"),
        (CharacterProgress.StatType.AttackSpeed, "Attack Speed"),
        (CharacterProgress.StatType.MoveSpeed, "Move Speed")
    };

    [MenuItem("Tools/Character/Create Character Upgrade UI")]
    private static void Create()
    {
        SafeArea safeArea = Object.FindFirstObjectByType<SafeArea>(FindObjectsInactive.Include);

        if (safeArea == null)
        {
            EditorUtility.DisplayDialog("Create Character Upgrade UI", "No SafeArea found in the open scene. Open GameplayScene first.", "OK");
            return;
        }

        Transform parent = safeArea.transform;

        if (parent.Find("CharacterUpgrade") != null)
        {
            EditorUtility.DisplayDialog("Create Character Upgrade UI", "CharacterUpgrade already exists under SafeArea. Delete it first to build again.", "OK");
            return;
        }

        RectTransform root = Stretch("CharacterUpgrade", parent, Vector2.zero, Vector2.zero);
        RectTransform panel = Stretch("Panel", root, Vector2.zero, Vector2.zero);

        RectTransform dimRect = Stretch("Dim", panel, new Vector2(-600f, -600f), new Vector2(600f, 600f));
        Image dim = AddImage(dimRect, new Color(0f, 0f, 0f, 0.55f), true);
        Button closeArea = dimRect.gameObject.AddComponent<Button>();
        closeArea.transition = Selectable.Transition.None;
        closeArea.targetGraphic = dim;

        RectTransform window = Centered("Window", panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 1150f));
        AddImage(window, WindowColor, true);

        RectTransform titleRect = TopBand("Title", window, 30f, 110f, 40f, 140f);
        AddText(titleRect, "Character", 52f, TextAlignmentOptions.MidlineLeft, TextDark, true);

        RectTransform shardsRect = TopBand("Shards", window, 110f, 170f, 40f, 40f);
        TextMeshProUGUI shards = AddText(shardsRect, "Shards: 0", 36f, TextAlignmentOptions.MidlineLeft, new Color(0.45f, 0.25f, 0.65f, 1f), true);

        RectTransform closeRect = Centered("CloseButton", window, new Vector2(1f, 1f), new Vector2(-70f, -70f), new Vector2(90f, 90f));
        Image closeImage = AddImage(closeRect, new Color(0.85f, 0.3f, 0.3f, 1f), true);
        Button closeButton = closeRect.gameObject.AddComponent<Button>();
        closeButton.targetGraphic = closeImage;
        AddText(Stretch("Label", closeRect, Vector2.zero, Vector2.zero), "X", 44f, TextAlignmentOptions.Center, Color.white, true);

        CharacterUpgradeUI ui = root.gameObject.AddComponent<CharacterUpgradeUI>();
        SerializedObject serialized = new SerializedObject(ui);
        SetRef(serialized, "panel", panel.gameObject);
        SetRef(serialized, "closeButton", closeButton);
        SetRef(serialized, "closeArea", closeArea);
        SetRef(serialized, "shardsText", shards);

        SerializedProperty rows = serialized.FindProperty("rows");
        rows.arraySize = Stats.Length;

        for (int i = 0; i < Stats.Length; i++)
        {
            float top = 200f + i * 220f;
            RectTransform rowRect = TopBand("Row_" + Stats[i].type, window, top, top + 200f, 30f, 30f);
            AddImage(rowRect, RowColor, false);

            RectTransform nameRect = Stretch("Name", rowRect, new Vector2(30f, 100f), new Vector2(-260f, -20f));
            TextMeshProUGUI nameText = AddText(nameRect, Stats[i].name, 38f, TextAlignmentOptions.MidlineLeft, TextDark, true);

            RectTransform levelRect = Stretch("Level", rowRect, new Vector2(30f, 20f), new Vector2(-520f, -110f));
            TextMeshProUGUI levelText = AddText(levelRect, "Lv 0/10", 30f, TextAlignmentOptions.MidlineLeft, new Color(0.5f, 0.38f, 0.2f, 1f), false);

            RectTransform valueRect = Stretch("Value", rowRect, new Vector2(230f, 20f), new Vector2(-260f, -110f));
            TextMeshProUGUI valueText = AddText(valueRect, "0 > 0", 30f, TextAlignmentOptions.MidlineLeft, TextDark, true);

            RectTransform buttonRect = Centered("UpgradeButton", rowRect, new Vector2(1f, 0.5f), new Vector2(-130f, 0f), new Vector2(220f, 120f));
            Image buttonImage = AddImage(buttonRect, new Color(0.6f, 0.6f, 0.6f, 1f), true);
            Button button = buttonRect.gameObject.AddComponent<Button>();
            button.targetGraphic = buttonImage;
            TextMeshProUGUI buttonText = AddText(Stretch("Label", buttonRect, new Vector2(8f, 0f), new Vector2(-8f, 0f)),
                "Upgrade (1)", 28f, TextAlignmentOptions.Center, Color.white, true);

            SerializedProperty row = rows.GetArrayElementAtIndex(i);
            row.FindPropertyRelative("type").enumValueIndex = (int)Stats[i].type;
            row.FindPropertyRelative("nameText").objectReferenceValue = nameText;
            row.FindPropertyRelative("levelText").objectReferenceValue = levelText;
            row.FindPropertyRelative("valueText").objectReferenceValue = valueText;
            row.FindPropertyRelative("upgradeButton").objectReferenceValue = button;
            row.FindPropertyRelative("upgradeButtonImage").objectReferenceValue = buttonImage;
            row.FindPropertyRelative("upgradeButtonText").objectReferenceValue = buttonText;
        }

        // Connect the bottom menu's Character button, if there is one.
        Button openButton = FindButton(safeArea.transform.root, "CharacterButton");
        SetRef(serialized, "openButton", openButton);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        if (openButton == null)
            Debug.LogWarning("[CharacterUISetup] No 'CharacterButton' with a Button found. Drag your button into Open Button by hand.");

        panel.gameObject.SetActive(false);
        root.SetAsLastSibling();

        Undo.RegisterCreatedObjectUndo(root.gameObject, "Create Character Upgrade UI");
        EditorSceneManager.MarkSceneDirty(safeArea.gameObject.scene);
        Selection.activeGameObject = root.gameObject;

        Debug.Log("[CharacterUISetup] Character screen is ready. Save the scene (Ctrl+S).");
    }

    // ---------------------------------------------------------------- Helpers

    private static Button FindButton(Transform root, string objectName)
    {
        foreach (Button button in root.GetComponentsInChildren<Button>(true))
        {
            if (button.name == objectName)
                return button;
        }

        return null;
    }

    private static void SetRef(SerializedObject serialized, string field, Object value)
    {
        SerializedProperty property = serialized.FindProperty(field);

        if (property == null)
        {
            Debug.LogError($"[CharacterUISetup] Field '{field}' not found.");
            return;
        }

        property.objectReferenceValue = value;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = 5; // UI
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static RectTransform Stretch(string name, Transform parent, Vector2 offsetMin, Vector2 offsetMax)
    {
        RectTransform rect = NewRect(name, parent);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        return rect;
    }

    /// <summary>A band across the parent, measured from its top edge.</summary>
    private static RectTransform TopBand(string name, Transform parent, float fromTop, float toTop, float left, float right)
    {
        RectTransform rect = NewRect(name, parent);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.offsetMin = new Vector2(left, -toTop);
        rect.offsetMax = new Vector2(-right, -fromTop);
        return rect;
    }

    private static RectTransform Centered(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
    {
        RectTransform rect = NewRect(name, parent);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static Image AddImage(RectTransform rect, Color color, bool raycastTarget)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycastTarget;
        return image;
    }

    private static TextMeshProUGUI AddText(RectTransform rect, string text, float size, TextAlignmentOptions alignment, Color color, bool bold)
    {
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = Mathf.Min(18f, size);
        label.fontSizeMax = size;
        label.alignment = alignment;
        label.color = color;
        label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        label.raycastTarget = false;
        return label;
    }
}
