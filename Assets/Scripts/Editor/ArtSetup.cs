using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > Art > Apply Ready Art
///
/// Connects the art that is already in Assets/Art:
/// - Desserts: Puding becomes Donut, Sutlac becomes Croissant (shown names, item icons, enemy names,
///   quest texts and quest icons). File names and save ids stay the same, so saves keep working.
/// - Counters get the right art (Donut counter for the first dessert), the storage uses Depo,
///   the tip box and the loot get their art. World sprites keep the width they had before.
/// - Quest list, quest entry, claim button, quest button and character screen get their UI art.
///
/// Prefab files are changed directly: commit your work first, so it can be undone.
/// The open scene (GameplayScene) is changed too: save it afterwards (Ctrl+S).
/// Running it again is safe.
/// </summary>
public static class ArtSetup
{
    private const string ItemFolder = "Assets/Data/Items/";
    private const string EnemyFolder = "Assets/Data/Enemies/";
    private const string QuestFolder = "Assets/Data/Quests";

    // Non-ASCII letters in the art file names are written as escapes.
    private const string IconOvenUpgrade = "F\u0131r\u0131n Gel\u0131s\u0131rmeIcon";
    private const string IconCashierUpgrade = "KasaGel\u0131st\u0131rmeIcon";
    private const string IconTipUpgrade = "TipBoxGel\u0131st\u0131rmeIcon";

    private static readonly List<string> report = new List<string>();

    [MenuItem("Tools/Art/Apply Ready Art")]
    private static void Apply()
    {
        if (!EditorUtility.DisplayDialog("Apply Ready Art",
                "This changes item, enemy and quest data, several prefabs and the open scene.\n\n" +
                "Commit your work first so it can be undone. Continue?", "Apply", "Cancel"))
        {
            return;
        }

        report.Clear();

        ApplyDesserts();
        ApplyQuests();
        ApplyWorldPrefabs();
        ApplyQuestEntryPrefab();
        ApplySceneUI();

        AssetDatabase.SaveAssets();

        foreach (string line in report)
            Debug.Log("[ArtSetup] " + line);

        Debug.Log($"[ArtSetup] Done ({report.Count} changes). Save the scene with Ctrl+S.");
    }

    // ---------------------------------------------------------------- Desserts

    private static void ApplyDesserts()
    {
        SetItem("Puding_Raw", "Raw Donut", "Envanter_donut_raw");
        SetItem("Puding_Cooked", "Donut", "Envanter_donut_cooked");
        SetItem("Sutlac_Raw", "Raw Croissant", "Envanter_kruvasan_raw");
        SetItem("Sutlac_Cooked", "Croissant", "Envanter_Kruvasan_cooked");

        SetEnemyName("Puding_Data", "Donut");
        SetEnemyName("Sutlac_Data", "Croissant");
    }

    private static void SetItem(string file, string displayName, string iconName)
    {
        ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(ItemFolder + file + ".asset");

        if (item == null)
        {
            report.Add("MISSING item " + file);
            return;
        }

        Sprite icon = FindSprite(iconName);
        item.displayName = displayName;

        if (icon != null)
            item.icon = icon;

        EditorUtility.SetDirty(item);
        report.Add($"Item {file}: '{displayName}', icon {(icon != null ? icon.name : "NOT FOUND")}");
    }

    private static void SetEnemyName(string file, string enemyName)
    {
        EnemyData data = AssetDatabase.LoadAssetAtPath<EnemyData>(EnemyFolder + file + ".asset");

        if (data == null)
        {
            report.Add("MISSING enemy data " + file);
            return;
        }

        data.enemyName = enemyName;
        EditorUtility.SetDirty(data);
        report.Add($"Enemy {file}: '{enemyName}'");
    }

    // ---------------------------------------------------------------- Quests

    private static void ApplyQuests()
    {
        QuestDatabase database = AssetDatabase.LoadAssetAtPath<QuestDatabase>(QuestFolder + "/QuestDatabase.asset");

        if (database == null)
        {
            report.Add("MISSING QuestDatabase");
            return;
        }

        if (database.regionName == "Pudding Kitchen")
            database.regionName = "Donut Kitchen";

        EditorUtility.SetDirty(database);

        Sprite sell = FindSprite("SatisUI");
        Sprite donut = FindSprite("Donut_ui");
        Sprite croissant = FindSprite("Kruvasan_ui");
        Sprite oven = FindSprite(IconOvenUpgrade);
        Sprite tip = FindSprite(IconTipUpgrade);
        Sprite cashier = FindSprite(IconCashierUpgrade);

        int count = 0;

        foreach (QuestGroup group in database.groups)
        {
            if (group == null || group.tasks == null)
                continue;

            foreach (QuestTask task in group.tasks)
            {
                task.description = RenameDesserts(task.description);

                bool isCroissant = task.item != null && task.item.name.StartsWith("Sutlac");

                switch (task.goal)
                {
                    case QuestGoal.Sell:
                    case QuestGoal.EarnMoney:
                    case QuestGoal.SpendMoney:
                        task.icon = sell;
                        break;

                    case QuestGoal.Collect:
                    case QuestGoal.Bake:
                    case QuestGoal.PlaceOnCounter:
                        task.icon = isCroissant ? croissant : donut;
                        break;

                    case QuestGoal.BuyPriceUpgrades:
                    case QuestGoal.ReachPriceLevel:
                        task.icon = oven;
                        break;

                    case QuestGoal.BuyTipUpgrades:
                    case QuestGoal.ReachTipLevel:
                        task.icon = tip;
                        break;

                    case QuestGoal.BuyCashierUpgrades:
                    case QuestGoal.ReachCashierLevel:
                        task.icon = cashier;
                        break;
                }

                count++;
            }

            EditorUtility.SetDirty(group);
        }

        report.Add($"Quests: {count} tasks renamed and given icons, region '{database.regionName}'");
    }

    private static string RenameDesserts(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        return text
            .Replace("pudding", "donut").Replace("Pudding", "Donut")
            .Replace("sutlac", "croissant").Replace("Sutlac", "Croissant");
    }

    // ---------------------------------------------------------------- World prefabs

    private static void ApplyWorldPrefabs()
    {
        // First dessert (old Puding) = Donut, second (old Sutlac) = Croissant.
        SetPrefabSprite("Assets/Prefabs/Stands/Counter_Puding.prefab", "Body", "DonutTezgah");
        SetPrefabSprite("Assets/Prefabs/Stands/Counter_Sutlac.prefab", "Body", "KruvasanTezgah");
        SetPrefabSprite("Assets/Prefabs/Interactables/Storage.prefab", "Body", "Depo");
        SetPrefabSprite("Assets/Prefabs/Stands/CashDesk.prefab", "TipBox/Visual", "TipBox");
        SetPrefabSprite("Assets/Prefabs/Loot/Loot_Puding.prefab", "", "Envanter_donut_raw");
        SetPrefabSprite("Assets/Prefabs/Loot/Loot_Sutlac.prefab", "", "Envanter_kruvasan_raw");
    }

    /// <summary>Puts a sprite on a SpriteRenderer of a prefab, keeping the width it had on screen.</summary>
    private static void SetPrefabSprite(string prefabPath, string childPath, string spriteName)
    {
        Sprite sprite = FindSprite(spriteName);

        if (sprite == null)
        {
            report.Add($"NOT FOUND sprite {spriteName} for {prefabPath}");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);

        try
        {
            Transform target = string.IsNullOrEmpty(childPath) ? root.transform : root.transform.Find(childPath);
            SpriteRenderer renderer = target != null ? target.GetComponent<SpriteRenderer>() : null;

            if (renderer == null)
            {
                report.Add($"NOT FOUND SpriteRenderer '{childPath}' in {prefabPath}");
                return;
            }

            float oldWidth = renderer.sprite != null ? renderer.sprite.bounds.size.x * Mathf.Abs(target.localScale.x) : 0f;

            renderer.sprite = sprite;
            renderer.color = Color.white;

            if (oldWidth > 0f && sprite.bounds.size.x > 0f)
            {
                float factor = oldWidth / (sprite.bounds.size.x * Mathf.Abs(target.localScale.x));
                target.localScale = new Vector3(target.localScale.x * factor, target.localScale.y * factor, target.localScale.z);
            }

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            report.Add($"{System.IO.Path.GetFileName(prefabPath)} {childPath}: {sprite.name}");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ---------------------------------------------------------------- Quest entry prefab

    private static void ApplyQuestEntryPrefab()
    {
        const string path = "Assets/Prefabs/UI/QuestEntry.prefab";

        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            report.Add("MISSING " + path);
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(path);

        try
        {
            SetImage(root.transform, "", "Task_kutucuk", false);
            SetImage(root.transform, "ProgressBar", "Task_bar_empty", false);

            Image fill = SetImage(root.transform, "ProgressBar/Fill", "Task_bar_full", false);
            if (fill != null)
            {
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            }

            Image icon = root.transform.Find("Icon") != null ? root.transform.Find("Icon").GetComponent<Image>() : null;
            if (icon != null)
                icon.preserveAspect = true;

            QuestEntryUI entry = root.GetComponent<QuestEntryUI>();
            if (entry != null)
            {
                SerializedObject serialized = new SerializedObject(entry);
                SetField(serialized, "claimLockedSprite", FindSprite("Task_button_gri"));
                SetField(serialized, "claimReadySprite", FindSprite("Task_button_yesil"));
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            LayoutElement layout = root.GetComponent<LayoutElement>();
            if (layout != null)
            {
                // The box art is wider than tall: a bit more height keeps it from looking flat.
                layout.minHeight = 200f;
                layout.preferredHeight = 200f;
            }

            PrefabUtility.SaveAsPrefabAsset(root, path);
            report.Add("QuestEntry.prefab: box, progress bar and claim button art");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ---------------------------------------------------------------- Scene UI

    private static void ApplySceneUI()
    {
        bool changed = false;

        QuestListUI list = Object.FindFirstObjectByType<QuestListUI>(FindObjectsInactive.Include);
        if (list != null)
        {
            GameObject panel = GetObjectField(list, "panel") as GameObject;
            if (panel != null && SetImage(panel.transform, "Window", "Task_bg", false) != null)
                changed = true;
        }
        else
        {
            report.Add("NOT FOUND QuestListUI in the open scene");
        }

        QuestButtonUI button = Object.FindFirstObjectByType<QuestButtonUI>(FindObjectsInactive.Include);
        if (button != null)
        {
            Image background = GetObjectField(button, "background") as Image;
            Sprite box = FindSprite("Task_kutucuk");

            if (background != null && box != null)
            {
                Undo.RecordObject(background, "Apply Ready Art");
                background.sprite = box;

                SerializedObject serialized = new SerializedObject(button);
                serialized.FindProperty("normalColor").colorValue = Color.white;
                serialized.FindProperty("completeColor").colorValue = new Color(0.7f, 1f, 0.7f, 1f);
                serialized.ApplyModifiedProperties();

                Image icon = GetObjectField(button, "icon") as Image;
                if (icon != null)
                {
                    Undo.RecordObject(icon, "Apply Ready Art");
                    icon.preserveAspect = true;
                }

                report.Add("QuestButton: box art (white when waiting, light green when ready)");
                changed = true;
            }
        }

        CharacterUpgradeUI character = Object.FindFirstObjectByType<CharacterUpgradeUI>(FindObjectsInactive.Include);
        if (character != null)
        {
            GameObject panel = GetObjectField(character, "panel") as GameObject;

            if (panel != null)
            {
                Image window = SetImage(panel.transform, "Window", "Background1", false);
                if (window != null)
                    changed = true;

                Sprite buttonSprite = FindSprite("KarakterDevButon");
                Transform windowTransform = panel.transform.Find("Window");

                if (buttonSprite != null && windowTransform != null)
                {
                    foreach (Button upgrade in windowTransform.GetComponentsInChildren<Button>(true))
                    {
                        if (upgrade.name != "UpgradeButton")
                            continue;

                        Image image = upgrade.GetComponent<Image>();
                        Undo.RecordObject(image, "Apply Ready Art");
                        image.sprite = buttonSprite;
                        image.preserveAspect = false;
                    }

                    report.Add("Character screen: background and upgrade button art (button is tinted grey when it cannot be used)");
                }
            }
        }

        if (changed)
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    // ---------------------------------------------------------------- Helpers

    private static Image SetImage(Transform root, string childPath, string spriteName, bool preserveAspect)
    {
        Transform target = string.IsNullOrEmpty(childPath) ? root : root.Find(childPath);
        Image image = target != null ? target.GetComponent<Image>() : null;
        Sprite sprite = FindSprite(spriteName);

        if (image == null || sprite == null)
        {
            report.Add($"NOT FOUND {(image == null ? "Image '" + childPath + "'" : "sprite " + spriteName)} under {root.name}");
            return null;
        }

        Undo.RecordObject(image, "Apply Ready Art");
        image.sprite = sprite;
        image.color = Color.white;
        image.preserveAspect = preserveAspect;
        report.Add($"{root.name}/{childPath}: {sprite.name}");
        return image;
    }

    private static Object GetObjectField(Object target, string field)
    {
        SerializedProperty property = new SerializedObject(target).FindProperty(field);
        return property != null ? property.objectReferenceValue : null;
    }

    private static void SetField(SerializedObject serialized, string field, Object value)
    {
        SerializedProperty property = serialized.FindProperty(field);

        if (property != null)
            property.objectReferenceValue = value;
        else
            report.Add($"NOT FOUND field {field}");
    }

    /// <summary>
    /// Finds a sprite by its file name (without extension) in Assets/Art.
    /// The copy folder Art/Environment/UI is skipped. A sliced texture gives its biggest sprite.
    /// </summary>
    private static Sprite FindSprite(string fileName)
    {
        foreach (string guid in AssetDatabase.FindAssets(fileName + " t:Texture2D", new[] { "Assets/Art" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);

            if (path.Replace('\\', '/').StartsWith("Assets/Art/Environment/UI/"))
                continue;

            if (System.IO.Path.GetFileNameWithoutExtension(path) != fileName)
                continue;

            Sprite best = null;
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is Sprite sprite && (best == null || sprite.rect.width * sprite.rect.height > best.rect.width * best.rect.height))
                    best = sprite;
            }

            if (best != null)
                return best;
        }

        return null;
    }
}
