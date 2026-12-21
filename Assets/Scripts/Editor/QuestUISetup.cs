using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > Quests > Create Quest UI
///
/// Builds the quest button and the quest list under Canvas > SafeArea, and the
/// QuestEntry prefab (Assets/Prefabs/UI), with every reference connected.
/// Colors and sizes are placeholders: change them freely afterwards.
/// Ctrl+Z removes what it created in the scene.
/// </summary>
public static class QuestUISetup
{
    private const string PrefabFolder = "Assets/Prefabs/UI";
    private const string EntryPrefabPath = PrefabFolder + "/QuestEntry.prefab";

    private static readonly Color TextDark = new Color(0.22f, 0.16f, 0.1f, 1f);
    private static readonly Color WindowColor = new Color(0.99f, 0.95f, 0.86f, 1f);
    private static readonly Color EntryColor = new Color(1f, 1f, 1f, 0.95f);
    private static readonly Color HintColor = new Color(0.25f, 0.55f, 0.95f, 1f);
    private static readonly Color DoneColor = new Color(0.22f, 0.68f, 0.3f, 1f);

    [MenuItem("Tools/Quests/Rebuild Quest Entry Prefab")]
    private static void RebuildEntryPrefab()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(EntryPrefabPath) != null &&
            !EditorUtility.DisplayDialog("Rebuild Quest Entry Prefab",
                "QuestEntry.prefab will be built again with the new layout (progress bar + claim button). " +
                "Changes you made inside the prefab will be lost. Continue?", "Rebuild", "Cancel"))
        {
            return;
        }

        // Saving to the same path keeps the prefab's id, so the quest list stays connected.
        BuildEntryPrefab();
        Debug.Log("[QuestUISetup] QuestEntry.prefab rebuilt.");
    }

    [MenuItem("Tools/Quests/Fix Quest UI Layout")]
    private static void FixLayout()
    {
        if (!EditorUtility.DisplayDialog("Fix Quest UI Layout",
                "Places the texts, icons and buttons of the quest list, quest entry and quest button " +
                "inside the quest art (Task_bg, Task_kutucuk), so nothing overlaps.\n\n" +
                "QuestEntry.prefab and the open scene are changed. Commit first. Continue?", "Fix", "Cancel"))
        {
            return;
        }

        FixEntryPrefab();
        FixSceneQuestUI();
        Debug.Log("[QuestUISetup] Quest UI layout fixed. Save the scene (Ctrl+S).");
    }

    // Numbers below come from the art: Task_kutucuk is 1080x300 with its inner box at x 65-1010, y 60-240
    // and the icon slot at x 88-232. Task_bg is 1080x1106 with its paper starting under the top band (y 245).

    private static void FixEntryPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(EntryPrefabPath);

        try
        {
            RectTransform rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(900f, 250f);

            LayoutElement layout = root.GetComponent<LayoutElement>();
            if (layout != null)
            {
                layout.minHeight = 250f;
                layout.preferredHeight = 250f;
            }

            // Icon in the slot on the left of the box.
            Place(root.transform, "Icon", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(81f, -52f), new Vector2(185f, 52f));

            // Texts and bar in the middle, buttons on the right.
            Place(root.transform, "Description", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(205f, -122f), new Vector2(-250f, -62f));
            Place(root.transform, "Reward", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(205f, -152f), new Vector2(-250f, -122f));
            Place(root.transform, "ProgressBar", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(205f, 58f), new Vector2(-250f, 92f));
            Place(root.transform, "HintButton", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-235f, -122f), new Vector2(-70f, -62f));
            Place(root.transform, "ClaimButton", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-235f, 56f), new Vector2(-70f, 124f));

            ShrinkTexts(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, EntryPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void FixSceneQuestUI()
    {
        QuestListUI list = Object.FindFirstObjectByType<QuestListUI>(FindObjectsInactive.Include);

        if (list != null)
        {
            SerializedProperty panelProperty = new SerializedObject(list).FindProperty("panel");
            GameObject panel = panelProperty != null ? panelProperty.objectReferenceValue as GameObject : null;
            Transform window = panel != null ? panel.transform.Find("Window") : null;

            if (window != null)
            {
                // Same shape as the art (1080x1106), so the clipboard is not stretched.
                RectTransform windowRect = (RectTransform)window;
                Undo.RecordObject(windowRect, "Fix Quest UI Layout");
                windowRect.sizeDelta = new Vector2(960f, 983f);

                // Title and count under the top band, list on the paper.
                Place(window, "Region", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(45f, -272f), new Vector2(-45f, -212f));
                Place(window, "Total", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(45f, -315f), new Vector2(-45f, -272f));
                Place(window, "Scroll", Vector2.zero, Vector2.one, new Vector2(25f, 45f), new Vector2(-25f, -325f));
                ShrinkTexts(window);
            }
            else
            {
                Debug.LogWarning("[QuestUISetup] Quest list Window not found.");
            }
        }

        QuestButtonUI button = Object.FindFirstObjectByType<QuestButtonUI>(FindObjectsInactive.Include);

        if (button != null)
        {
            // Same shape as the box art (3.6 : 1), icon in its slot.
            RectTransform rect = (RectTransform)button.transform;
            Undo.RecordObject(rect, "Fix Quest UI Layout");
            rect.sizeDelta = new Vector2(560f, 156f);

            Place(button.transform, "Icon", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(50f, -36f), new Vector2(122f, 36f));
            Place(button.transform, "Description", Vector2.zero, Vector2.one, new Vector2(132f, 36f), new Vector2(-140f, -36f));
            Place(button.transform, "Progress", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-140f, 36f), new Vector2(-40f, -36f));
            ShrinkTexts(button.transform);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    private static void Place(Transform root, string childPath, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        Transform child = root.Find(childPath);

        if (child == null)
        {
            Debug.LogWarning($"[QuestUISetup] '{childPath}' not found under {root.name}.");
            return;
        }

        RectTransform rect = (RectTransform)child;
        Undo.RecordObject(rect, "Fix Quest UI Layout");
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }

    /// <summary>Lets every text shrink until it fits its box (no text goes over another).</summary>
    private static void ShrinkTexts(Transform root)
    {
        foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
        {
            Undo.RecordObject(text, "Fix Quest UI Layout");
            text.enableAutoSizing = true;
            text.fontSizeMin = 12f;
            text.fontSizeMax = Mathf.Max(text.fontSizeMax, text.fontSize);
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.margin = Vector4.zero;
        }
    }

    [MenuItem("Tools/Quests/Create Quest UI")]
    private static void Create()
    {
        SafeArea safeArea = Object.FindFirstObjectByType<SafeArea>(FindObjectsInactive.Include);

        if (safeArea == null)
        {
            EditorUtility.DisplayDialog("Create Quest UI", "No SafeArea found in the open scene. Open GameplayScene first.", "OK");
            return;
        }

        Transform parent = safeArea.transform;

        if (parent.Find("QuestButton") != null || parent.Find("QuestList") != null)
        {
            EditorUtility.DisplayDialog("Create Quest UI", "QuestButton or QuestList already exists under SafeArea. Delete them first to build again.", "OK");
            return;
        }

        LevelBarUI levelBar = Object.FindFirstObjectByType<LevelBarUI>(FindObjectsInactive.Include);

        if (levelBar == null)
            Debug.LogWarning("[QuestUISetup] No LevelBarUI found: the flying star will have no target.");

        QuestEntryUI entryPrefab = GetOrCreateEntryPrefab();

        QuestListUI list = CreateList(parent, entryPrefab);
        QuestButtonUI button = CreateButton(parent, list, levelBar);

        // The list must be drawn on top of everything.
        list.transform.SetAsLastSibling();

        Undo.RegisterCreatedObjectUndo(button.gameObject, "Create Quest UI");
        Undo.RegisterCreatedObjectUndo(list.gameObject, "Create Quest UI");

        EditorSceneManager.MarkSceneDirty(safeArea.gameObject.scene);
        Selection.activeGameObject = button.gameObject;

        Debug.Log("[QuestUISetup] Quest button, quest list and QuestEntry prefab are ready. Save the scene (Ctrl+S).");
    }

    // ---------------------------------------------------------------- Quest button

    private static QuestButtonUI CreateButton(Transform parent, QuestListUI list, LevelBarUI levelBar)
    {
        RectTransform root = Centered("QuestButton", parent, new Vector2(0.5f, 0f), new Vector2(0f, 230f), new Vector2(720f, 120f));
        Image background = AddImage(root, new Color(0.25f, 0.25f, 0.28f, 0.92f), true);
        Button button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = background;

        Image icon = AddImage(Centered("Icon", root, new Vector2(0f, 0.5f), new Vector2(70f, 0f), new Vector2(84f, 84f)), Color.white, false);

        TextMeshProUGUI description = AddText(
            Stretch("Description", root, new Vector2(130f, 10f), new Vector2(-170f, -10f)),
            "Task", 34f, TextAlignmentOptions.MidlineLeft, Color.white, true);

        RectTransform progressRect = Stretch("Progress", root, new Vector2(0f, 10f), new Vector2(-20f, -10f));
        progressRect.anchorMin = new Vector2(1f, 0f);
        progressRect.offsetMin = new Vector2(-160f, 10f);
        TextMeshProUGUI progress = AddText(progressRect, "0/0", 36f, TextAlignmentOptions.MidlineRight, Color.white, true);

        QuestButtonUI ui = root.gameObject.AddComponent<QuestButtonUI>();
        Set(ui, "button", button);
        Set(ui, "background", background);
        Set(ui, "icon", icon);
        Set(ui, "descriptionText", description);
        Set(ui, "progressText", progress);
        Set(ui, "questList", list);
        Set(ui, "levelBar", levelBar);
        return ui;
    }

    // ---------------------------------------------------------------- Quest list

    private static QuestListUI CreateList(Transform parent, QuestEntryUI entryPrefab)
    {
        RectTransform root = Stretch("QuestList", parent, Vector2.zero, Vector2.zero);
        RectTransform panel = Stretch("Panel", root, Vector2.zero, Vector2.zero);

        // Dark background, a bit larger than the safe area so it covers the notch area too.
        RectTransform dimRect = Stretch("Dim", panel, new Vector2(-600f, -600f), new Vector2(600f, 600f));
        Image dim = AddImage(dimRect, new Color(0f, 0f, 0f, 0.55f), true);
        Button closeArea = dimRect.gameObject.AddComponent<Button>();
        closeArea.transition = Selectable.Transition.None;
        closeArea.targetGraphic = dim;

        RectTransform window = Centered("Window", panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 1300f));
        AddImage(window, WindowColor, true);

        RectTransform regionRect = Stretch("Region", window, new Vector2(40f, -110f), new Vector2(-40f, -30f));
        regionRect.anchorMin = new Vector2(0f, 1f);
        regionRect.offsetMin = new Vector2(40f, -110f);
        regionRect.offsetMax = new Vector2(-40f, -30f);
        TextMeshProUGUI region = AddText(regionRect, "Region", 48f, TextAlignmentOptions.MidlineLeft, TextDark, true);

        RectTransform totalRect = Stretch("Total", window, Vector2.zero, Vector2.zero);
        totalRect.anchorMin = new Vector2(0f, 1f);
        totalRect.offsetMin = new Vector2(40f, -160f);
        totalRect.offsetMax = new Vector2(-40f, -110f);
        TextMeshProUGUI total = AddText(totalRect, "0/0", 32f, TextAlignmentOptions.MidlineLeft, TextDark, false);

        RectTransform scrollRectTransform = Stretch("Scroll", window, new Vector2(20f, 20f), new Vector2(-20f, -180f));
        ScrollRect scroll = scrollRectTransform.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 30f;

        RectTransform viewport = Stretch("Viewport", scrollRectTransform, Vector2.zero, Vector2.zero);
        AddImage(viewport, new Color(1f, 1f, 1f, 0f), true); // Catches drags between the entries.
        viewport.gameObject.AddComponent<RectMask2D>();

        RectTransform content = Stretch("Content", viewport, Vector2.zero, Vector2.zero);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = Vector2.zero;
        content.offsetMax = Vector2.zero;

        VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(10, 10, 10, 10);
        layout.spacing = 14f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewport;
        scroll.content = content;

        QuestListUI ui = root.gameObject.AddComponent<QuestListUI>();
        Set(ui, "panel", panel.gameObject);
        Set(ui, "closeArea", closeArea);
        Set(ui, "regionText", region);
        Set(ui, "totalText", total);
        Set(ui, "content", content);
        Set(ui, "entryPrefab", entryPrefab);
        Set(ui, "scrollRect", scroll);

        panel.gameObject.SetActive(false);
        return ui;
    }

    // ---------------------------------------------------------------- Entry prefab

    private static QuestEntryUI GetOrCreateEntryPrefab()
    {
        QuestEntryUI existing = AssetDatabase.LoadAssetAtPath<QuestEntryUI>(EntryPrefabPath);
        return existing != null ? existing : BuildEntryPrefab();
    }

    private static QuestEntryUI BuildEntryPrefab()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
            AssetDatabase.CreateFolder("Assets", "Prefabs");

        if (!AssetDatabase.IsValidFolder(PrefabFolder))
            AssetDatabase.CreateFolder("Assets/Prefabs", "UI");

        GameObject rootObject = new GameObject("QuestEntry", typeof(RectTransform));
        rootObject.layer = 5;
        RectTransform root = (RectTransform)rootObject.transform;
        root.sizeDelta = new Vector2(900f, 170f);

        AddImage(root, EntryColor, true);
        CanvasGroup group = rootObject.AddComponent<CanvasGroup>();
        LayoutElement element = rootObject.AddComponent<LayoutElement>();
        element.minHeight = 170f;
        element.preferredHeight = 170f;

        Image icon = AddImage(Centered("Icon", root, new Vector2(0f, 0.5f), new Vector2(75f, 0f), new Vector2(100f, 100f)), Color.white, false);

        // Description (top) and reward (middle).
        RectTransform descriptionRect = Stretch("Description", root, Vector2.zero, Vector2.zero);
        descriptionRect.anchorMin = new Vector2(0f, 1f);
        descriptionRect.offsetMin = new Vector2(140f, -62f);
        descriptionRect.offsetMax = new Vector2(-200f, -12f);
        TextMeshProUGUI description = AddText(descriptionRect, "Task", 34f, TextAlignmentOptions.MidlineLeft, TextDark, true);

        RectTransform rewardRect = Stretch("Reward", root, Vector2.zero, Vector2.zero);
        rewardRect.anchorMin = new Vector2(0f, 1f);
        rewardRect.offsetMin = new Vector2(140f, -100f);
        rewardRect.offsetMax = new Vector2(-200f, -64f);
        TextMeshProUGUI reward = AddText(rewardRect, "+1 star", 24f, TextAlignmentOptions.MidlineLeft, new Color(0.5f, 0.38f, 0.2f, 1f), false);

        // Progress bar (bottom) with the numbers on it.
        RectTransform barRect = Stretch("ProgressBar", root, Vector2.zero, Vector2.zero);
        barRect.anchorMax = new Vector2(1f, 0f);
        barRect.offsetMin = new Vector2(140f, 20f);
        barRect.offsetMax = new Vector2(-200f, 56f);
        AddImage(barRect, new Color(0.85f, 0.8f, 0.72f, 1f), false);

        RectTransform fillRect = Stretch("Fill", barRect, Vector2.zero, Vector2.zero);
        AddImage(fillRect, new Color(1f, 0.79f, 0.24f, 1f), false);

        TextMeshProUGUI progress = AddText(Stretch("ProgressText", barRect, Vector2.zero, Vector2.zero),
            "0/0", 24f, TextAlignmentOptions.Center, TextDark, true);

        // Claim button (right, bottom) and hint button (right, top).
        RectTransform claimRect = Stretch("ClaimButton", root, Vector2.zero, Vector2.zero);
        claimRect.anchorMin = new Vector2(1f, 0f);
        claimRect.anchorMax = new Vector2(1f, 0f);
        claimRect.offsetMin = new Vector2(-180f, 18f);
        claimRect.offsetMax = new Vector2(-20f, 88f);
        Image claimImage = AddImage(claimRect, new Color(0.6f, 0.6f, 0.6f, 1f), true);
        Button claimButton = claimRect.gameObject.AddComponent<Button>();
        claimButton.targetGraphic = claimImage;
        TextMeshProUGUI claimText = AddText(Stretch("Label", claimRect, Vector2.zero, Vector2.zero),
            "Claim", 28f, TextAlignmentOptions.Center, Color.white, true);

        RectTransform hintRect = Stretch("HintButton", root, Vector2.zero, Vector2.zero);
        hintRect.anchorMin = new Vector2(1f, 1f);
        hintRect.anchorMax = new Vector2(1f, 1f);
        hintRect.offsetMin = new Vector2(-180f, -72f);
        hintRect.offsetMax = new Vector2(-20f, -14f);
        Image hintImage = AddImage(hintRect, HintColor, true);
        Button hintButton = hintRect.gameObject.AddComponent<Button>();
        hintButton.targetGraphic = hintImage;
        AddText(Stretch("Label", hintRect, Vector2.zero, Vector2.zero), "Hint", 26f, TextAlignmentOptions.Center, Color.white, true);

        QuestEntryUI ui = rootObject.AddComponent<QuestEntryUI>();
        Set(ui, "icon", icon);
        Set(ui, "descriptionText", description);
        Set(ui, "rewardText", reward);
        Set(ui, "progressText", progress);
        Set(ui, "progressFill", fillRect);
        Set(ui, "claimButton", claimButton);
        Set(ui, "claimButtonImage", claimImage);
        Set(ui, "claimButtonText", claimText);
        Set(ui, "hintButton", hintButton);
        Set(ui, "canvasGroup", group);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(rootObject, EntryPrefabPath);
        Object.DestroyImmediate(rootObject);

        return prefab.GetComponent<QuestEntryUI>();
    }

    // ---------------------------------------------------------------- Helpers

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = 5; // UI
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    /// <summary>Fills the parent, with offsets from its edges.</summary>
    private static RectTransform Stretch(string name, Transform parent, Vector2 offsetMin, Vector2 offsetMax)
    {
        RectTransform rect = NewRect(name, parent);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        return rect;
    }

    /// <summary>Fixed size, placed at one anchor point of the parent.</summary>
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

    private static void Set(Object target, string field, Object value)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(field);

        if (property == null)
        {
            Debug.LogError($"[QuestUISetup] Field '{field}' not found on {target.GetType().Name}.");
            return;
        }

        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
