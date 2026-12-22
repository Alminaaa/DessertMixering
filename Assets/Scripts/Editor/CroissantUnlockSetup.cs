using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Croissant > Setup Croissant Unlocks
///
/// Run with GameplayScene open. Then save the scene.
/// After quest group C (Gate_Sutlac) the croissant content opens in order:
///   1. UnlockCroissantArea (200): removes the barrier in front of the croissant pen.
///   2. UnlockSutlac (400): opens the croissant oven.
///   3. UnlockCounterSutlac (200): opens the croissant stand.
/// Also makes "CroissantGate" (barrier + UnlockBlocker) in the gap of the croissant pen.
/// Running it again updates the same objects.
/// </summary>
public static class CroissantUnlockSetup
{
    private const string BarrierArt = "Assets/Art/Environment/Unlock/CroissantBarrier.png";
    private const float BarrierPixelsPerUnit = 400f;

    private const string AreaSaveId = "unlock_croissant_area";
    private const string OvenSaveId = "unlock_sutlac";
    private const string CounterSaveId = "unlock_counter_sutlac";
    private const string OvenPudingSaveId = "unlock_oven_puding";
    private const string CounterPudingSaveId = "unlock_counter_puding";

    private const int AreaCost = 200;
    private const int OvenCost = 400;
    private const int CounterCost = 200;

    [MenuItem("Tools/Croissant/Setup Croissant Unlocks")]
    private static void Setup()
    {
        if (!EditorUtility.DisplayDialog("Setup Croissant Unlocks",
                "Changes the croissant unlocks in the OPEN scene:\n" +
                "area 200 -> oven 400 -> stand 200, plus the barrier.\n\n" +
                "Open GameplayScene first and commit your work.", "Setup", "Cancel"))
            return;

        PrepareBarrierSprite();

        var report = new List<string>();
        var zones = new Dictionary<string, UnlockZone>();
        foreach (UnlockZone z in Object.FindObjectsByType<UnlockZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            zones[z.SaveId] = z;

        if (!zones.TryGetValue(OvenSaveId, out UnlockZone oven))
        {
            EditorUtility.DisplayDialog("Setup Croissant Unlocks", "UnlockSutlac (unlock_sutlac) not found.", "OK");
            return;
        }

        var ovenSo = new SerializedObject(oven);
        GameObject ovenStand = FindTarget(ovenSo, "Oven");
        GameObject counterStand = FindTarget(ovenSo, "Counter");

        // Existing saves: keep the counter if it already moved to its own zone.
        zones.TryGetValue(CounterSaveId, out UnlockZone counter);
        if (counterStand == null && counter != null)
            counterStand = FindTarget(new SerializedObject(counter), "Counter");

        if (ovenStand == null || counterStand == null)
        {
            EditorUtility.DisplayDialog("Setup Croissant Unlocks",
                "Could not find Oven_Sutlac and Counter_Sutlac in UnlockSutlac's targets.", "OK");
            return;
        }

        // 3. Counter zone (copy of the oven zone so it has the same look)
        if (counter == null)
        {
            counter = Duplicate(oven, "UnlockCounterSutlac");
            report.Add("Made UnlockCounterSutlac");
        }

        // 1. Area zone
        if (!zones.TryGetValue(AreaSaveId, out UnlockZone area))
        {
            area = Duplicate(oven, "UnlockCroissantArea");
            report.Add("Made UnlockCroissantArea");
        }

        // Places: same distance from the stand as the donut zones.
        PlaceLike(oven.transform, ovenStand.transform, zones, OvenPudingSaveId, "Oven");
        PlaceLike(counter.transform, counterStand.transform, zones, CounterPudingSaveId, "Counter");

        // Croissant pen and its gap
        EnemyArea pen = FindPen();
        Bounds penBounds = pen != null ? GetPenBounds(pen) : new Bounds(new Vector3(-2.1f, 23.6f), new Vector3(7f, 6f));
        Vector3 gap = FindGap(penBounds, out List<VaultableObstacle> penFences, out float gapWidth);

        Undo.RecordObject(area.transform, "Place area zone");
        area.transform.position = new Vector3(gap.x, gap.y - 1.3f, 0f);

        SetZone(area, AreaSaveId, AreaCost, new List<GameObject>(), new List<UnlockZone> { oven });
        SetZone(oven, OvenSaveId, OvenCost, new List<GameObject> { ovenStand }, new List<UnlockZone> { counter });
        SetZone(counter, CounterSaveId, CounterCost, new List<GameObject> { counterStand }, new List<UnlockZone>());

        // Quest gate C now reveals the area zone first.
        QuestGate gate = FindGate("Gate_Sutlac");
        if (gate != null)
        {
            var gso = new SerializedObject(gate);
            SerializedProperty reveal = gso.FindProperty("revealZones");
            reveal.arraySize = 1;
            reveal.GetArrayElementAtIndex(0).objectReferenceValue = area;
            gso.ApplyModifiedProperties();
            report.Add("Gate_Sutlac reveals UnlockCroissantArea");
        }
        else
        {
            report.Add("Gate_Sutlac NOT FOUND: set its Reveal Zones to UnlockCroissantArea by hand");
        }

        // Barrier
        BuildBarrier(area, gap, gapWidth, penFences);
        report.Add($"CroissantGate at ({gap.x:0.00}, {gap.y:0.00}), {penFences.Count} pen fences locked");

        EditorSceneManager.MarkSceneDirty(oven.gameObject.scene);
        Selection.activeGameObject = area.gameObject;

        EditorUtility.DisplayDialog("Setup Croissant Unlocks",
            string.Join("\n", report) + "\n\nCheck the places in the Scene view, then save (Ctrl+S).", "OK");
    }

    // ---------------------------------------------------------------- Zones

    private static GameObject FindTarget(SerializedObject zoneSo, string nameContains)
    {
        SerializedProperty list = zoneSo.FindProperty("unlockTargets");
        for (int i = 0; i < list.arraySize; i++)
        {
            var go = list.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
            if (go != null && go.name.Contains(nameContains))
                return go;
        }
        return null;
    }

    private static UnlockZone Duplicate(UnlockZone source, string newName)
    {
        GameObject copy = Object.Instantiate(source.gameObject, source.transform.parent);
        copy.name = newName;
        Undo.RegisterCreatedObjectUndo(copy, "Duplicate unlock zone");
        return copy.GetComponent<UnlockZone>();
    }

    private static void PlaceLike(Transform zone, Transform stand, Dictionary<string, UnlockZone> zones,
        string referenceId, string standName)
    {
        if (!zones.TryGetValue(referenceId, out UnlockZone reference))
            return;

        GameObject refStand = FindTarget(new SerializedObject(reference), standName);
        if (refStand == null)
            return;

        Vector3 offset = reference.transform.position - refStand.transform.position;
        Undo.RecordObject(zone, "Place unlock zone");
        zone.position = stand.position + offset;
    }

    private static void SetZone(UnlockZone zone, string saveId, int cost, List<GameObject> targets, List<UnlockZone> next)
    {
        var so = new SerializedObject(zone);
        so.FindProperty("saveId").stringValue = saveId;
        so.FindProperty("cost").intValue = cost;
        so.FindProperty("visibleAtStart").boolValue = false;

        SerializedProperty t = so.FindProperty("unlockTargets");
        t.arraySize = targets.Count;
        for (int i = 0; i < targets.Count; i++)
            t.GetArrayElementAtIndex(i).objectReferenceValue = targets[i];

        SerializedProperty n = so.FindProperty("nextZones");
        n.arraySize = next.Count;
        for (int i = 0; i < next.Count; i++)
            n.GetArrayElementAtIndex(i).objectReferenceValue = next[i];

        so.ApplyModifiedProperties();
    }

    private static QuestGate FindGate(string name)
    {
        foreach (QuestGate g in Object.FindObjectsByType<QuestGate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (g.name == name)
                return g;
        return null;
    }

    // ---------------------------------------------------------------- Pen and gap

    private static EnemyArea FindPen()
    {
        foreach (EnemyArea a in Object.FindObjectsByType<EnemyArea>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (a.name.Contains("Kruvasan") || a.name.Contains("Croissant") || a.name.Contains("Sutlac"))
                return a;
        return null;
    }

    private static Bounds GetPenBounds(EnemyArea pen)
    {
        var box = pen.GetComponent<BoxCollider2D>();
        if (box == null)
            return new Bounds(pen.transform.position, Vector3.one * 6f);

        Vector3 center = pen.transform.TransformPoint(box.offset);
        Vector3 size = Vector3.Scale(box.size, pen.transform.lossyScale);
        return new Bounds(center, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), 1f));
    }

    /// <summary>
    /// Finds the opening in the bottom fence line of the pen and the fences around the pen.
    /// </summary>
    private static Vector3 FindGap(Bounds pen, out List<VaultableObstacle> fences, out float gapWidth)
    {
        fences = new List<VaultableObstacle>();
        Bounds around = pen;
        around.Expand(new Vector3(1.6f, 2.4f, 0f));

        var bottom = new List<Bounds>();
        float bottomY = float.MaxValue;

        foreach (VaultableObstacle v in Object.FindObjectsByType<VaultableObstacle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Collider2D col = v.GetComponent<Collider2D>();
            if (col == null)
                continue;

            Bounds b = col.bounds;
            if (!around.Intersects(b))
                continue;

            fences.Add(v);

            bool horizontal = b.size.x >= b.size.y;
            if (horizontal && b.center.y < pen.center.y)
            {
                bottom.Add(b);
                bottomY = Mathf.Min(bottomY, b.center.y);
            }
        }

        // Widest empty space along the bottom line, inside the pen's width.
        var pieces = bottom.FindAll(b => Mathf.Abs(b.center.y - bottomY) < 0.5f);
        pieces.Sort((a, b) => a.min.x.CompareTo(b.min.x));

        float left = around.min.x;
        float bestStart = pen.center.x - 1.2f;
        float bestWidth = 0f;
        float cursor = left;

        foreach (Bounds b in pieces)
        {
            if (b.min.x - cursor > bestWidth && b.min.x > around.min.x && cursor < around.max.x)
            {
                bestWidth = b.min.x - cursor;
                bestStart = cursor;
            }
            cursor = Mathf.Max(cursor, b.max.x);
        }

        if (pieces.Count == 0 || bestWidth <= 0.3f || bestWidth > pen.size.x)
        {
            gapWidth = 2.4f;
            return new Vector3(pen.center.x, pieces.Count > 0 ? bottomY : pen.min.y, 0f);
        }

        gapWidth = bestWidth;
        return new Vector3(bestStart + bestWidth * 0.5f, bottomY, 0f);
    }

    // ---------------------------------------------------------------- Barrier

    private static void BuildBarrier(UnlockZone area, Vector3 gap, float gapWidth, List<VaultableObstacle> fences)
    {
        GameObject root = GameObject.Find("CroissantGate");
        if (root == null)
        {
            root = new GameObject("CroissantGate");
            Undo.RegisterCreatedObjectUndo(root, "Create CroissantGate");
        }

        root.transform.position = gap;

        Transform barrierT = root.transform.Find("Barrier");
        GameObject barrier;
        if (barrierT == null)
        {
            barrier = new GameObject("Barrier");
            barrier.transform.SetParent(root.transform, false);
            barrier.AddComponent<SpriteRenderer>();
            barrier.AddComponent<BoxCollider2D>();
        }
        else
        {
            barrier = barrierT.gameObject;
        }

        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(BarrierArt);
        SpriteRenderer sr = barrier.GetComponent<SpriteRenderer>();
        sr.sprite = sprite;

        // Make the drawing a bit wider than the gap so it overlaps the fence ends.
        float artWidth = sprite != null ? sprite.bounds.size.x : 2.6f;
        float scale = Mathf.Clamp((gapWidth + 0.5f) / Mathf.Max(0.01f, artWidth), 0.3f, 3f);
        barrier.transform.localScale = new Vector3(scale, scale, 1f);
        // Lined up with the fence pieces next to the gap.
        barrier.transform.localPosition = new Vector3(0f, 0.05f, 0f);

        BoxCollider2D box = barrier.GetComponent<BoxCollider2D>();
        box.isTrigger = false;
        float artHeight = sprite != null ? sprite.bounds.size.y : 1.1f;
        box.size = new Vector2(artWidth, artHeight * 0.8f);
        box.offset = Vector2.zero;

        UnlockBlocker blocker = root.GetComponent<UnlockBlocker>();
        if (blocker == null)
            blocker = Undo.AddComponent<UnlockBlocker>(root);

        var so = new SerializedObject(blocker);
        so.FindProperty("zone").objectReferenceValue = area;
        so.FindProperty("barrier").objectReferenceValue = barrier;
        SerializedProperty list = so.FindProperty("lockedFences");
        list.arraySize = fences.Count;
        for (int i = 0; i < fences.Count; i++)
            list.GetArrayElementAtIndex(i).objectReferenceValue = fences[i];
        so.ApplyModifiedProperties();
    }

    private static void PrepareBarrierSprite()
    {
        var importer = AssetImporter.GetAtPath(BarrierArt) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning("[CroissantUnlockSetup] Missing art: " + BarrierArt);
            return;
        }

        if (importer.textureType == TextureImporterType.Sprite &&
            importer.spriteImportMode == SpriteImportMode.Single &&
            Mathf.Approximately(importer.spritePixelsPerUnit, BarrierPixelsPerUnit))
            return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = BarrierPixelsPerUnit;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
    }
}
