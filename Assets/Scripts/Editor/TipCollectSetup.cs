using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > Tip Box > Create Tip Collect UI
///
/// Run with GameplayScene open. Then save the scene.
/// 1. Makes the art in Assets/Art/UI/TipBox sprites.
/// 2. Builds "TipCollect" (window) and "FakeAd" (ad stand-in) under the scene Canvas.
/// 3. In the CashDesk prefab, adds under TipBox: TipCollectZone (walk-in circle),
///    CoinTarget and TipLabel (waiting tips above the box).
/// Running it again rebuilds the UI and leaves existing prefab objects alone.
/// </summary>
public static class TipCollectSetup
{
    private const string ArtFolder = "Assets/Art/UI/TipBox";
    private const string PanelArt = ArtFolder + "/TipCollectPanel.png";
    private const string AdIconArt = ArtFolder + "/TipAdIcon.png";
    private const string CashDeskPrefab = "Assets/Prefabs/Stands/CashDesk.prefab";
    private const string FontFolder = "Assets/Art/Font";

    // Folder names with Turkish letters, written with escapes so the code stays ASCII.
    private const string UpgradeArt = "Assets/Art/UI/Geli\u015ftirme_sekmesi (tip_f\u0131r\u0131nlar)/";
    private const string GreenButtonArt = UpgradeArt + "GelistirmeUIYesilButon.png";
    private const string MintButtonArt = UpgradeArt + "GelistirmeUIMaviButon.png";
    private const string TipBoxIconArt = UpgradeArt + "TipBoxIcon.png";
    private const string CloseArt = "Assets/Art/UI/Options_sekmesi/Options_X_Button.png";
    private const string CoinArt = "Assets/Art/UI/Envanter/Envanter_coin.png";

    private static readonly Color Brown = new Color32(129, 74, 43, 255);

    [MenuItem("Tools/Tip Box/Create Tip Collect UI")]
    private static void Create()
    {
        if (!EditorUtility.DisplayDialog("Create Tip Collect UI",
                "Builds the tip window and the fake ad in the OPEN scene's Canvas,\n" +
                "and adds the walk-in circle to the CashDesk prefab.\n\n" +
                "Open GameplayScene first and commit your work.", "Create", "Cancel"))
            return;

        PrepareSprite(PanelArt);
        PrepareSprite(AdIconArt);

        BusinessUpgradeUI upgradeUI = Object.FindAnyObjectByType<BusinessUpgradeUI>(FindObjectsInactive.Include);
        Canvas canvas = upgradeUI != null ? upgradeUI.GetComponentInParent<Canvas>(true) : null;

        if (canvas == null)
        {
            EditorUtility.DisplayDialog("Create Tip Collect UI",
                "No Canvas with BusinessUpgradeUI in the open scene. Open GameplayScene.", "OK");
            return;
        }

        canvas = canvas.rootCanvas;
        TMP_FontAsset font = FindFont();

        RemoveOld(canvas.transform, "TipCollect");
        RemoveOld(canvas.transform, "FakeAd");

        BuildTipWindow(canvas.transform, upgradeUI, font);
        BuildFakeAd(canvas.transform, font);

        string prefabResult = SetupCashDeskPrefab(font);

        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);

        EditorUtility.DisplayDialog("Create Tip Collect UI",
            "TipCollect and FakeAd were made under " + canvas.name + ".\n" + prefabResult +
            "\n\nSave the scene (Ctrl+S).", "OK");
    }

    // ---------------------------------------------------------------- Tip window

    private static void BuildTipWindow(Transform canvas, BusinessUpgradeUI upgradeUI, TMP_FontAsset font)
    {
        RectTransform root = NewUI("TipCollect", canvas);
        Stretch(root);
        TipCollectUI ui = root.gameObject.AddComponent<TipCollectUI>();

        RectTransform panel = NewUI("Panel", root);
        Stretch(panel);

        Image dim = NewUI("Dim", panel).gameObject.AddComponent<Image>();
        Stretch(dim.rectTransform);
        dim.color = new Color(0f, 0f, 0f, 0.6f);

        RectTransform window = NewUI("Window", panel);
        window.sizeDelta = new Vector2(900f, 720f);
        Image windowImage = window.gameObject.AddComponent<Image>();
        windowImage.sprite = LoadSprite(PanelArt);
        windowImage.preserveAspect = true;

        Img("Icon", window, LoadSprite(TipBoxIconArt), new Vector2(-280f, 185f), new Vector2(200f, 180f));
        Text("Title", window, font, "Tip Box", 84f, new Vector2(70f, 190f), new Vector2(460f, 120f), Brown);

        Img("Coin", window, LoadSprite(CoinArt), new Vector2(-170f, -30f), new Vector2(100f, 100f));
        TMP_Text amount = Text("Amount", window, font, "0", 96f, new Vector2(60f, -30f), new Vector2(360f, 130f), Brown);

        Button collect = MakeButton("CollectButton", window, LoadSprite(GreenButtonArt),
            new Vector2(-200f, -228f), new Vector2(340f, 190f), font, "Collect\n0", out TMP_Text collectText);

        Button twice = MakeButton("DoubleButton", window, LoadSprite(MintButtonArt),
            new Vector2(200f, -228f), new Vector2(340f, 190f), font, "x2\n0", out TMP_Text doubleText);

        Img("AdIcon", twice.transform, LoadSprite(AdIconArt), new Vector2(140f, 70f), new Vector2(130f, 130f));

        Button close = MakeButton("CloseButton", window, LoadSprite(CloseArt),
            new Vector2(415f, 300f), new Vector2(120f, 120f), font, "", out _);

        var so = new SerializedObject(ui);
        so.FindProperty("panel").objectReferenceValue = panel.gameObject;
        so.FindProperty("amountText").objectReferenceValue = amount;
        so.FindProperty("collectButton").objectReferenceValue = collect;
        so.FindProperty("collectButtonText").objectReferenceValue = collectText;
        so.FindProperty("doubleButton").objectReferenceValue = twice;
        so.FindProperty("doubleButtonText").objectReferenceValue = doubleText;
        so.FindProperty("closeButton").objectReferenceValue = close;
        so.FindProperty("collectSFX").objectReferenceValue = FindClipStartingWith("Gold");

        // Same joystick object the upgrade window hides.
        var upgradeSo = new SerializedObject(upgradeUI);
        SerializedProperty joystick = upgradeSo.FindProperty("joystickArea");
        if (joystick != null)
            so.FindProperty("joystickArea").objectReferenceValue = joystick.objectReferenceValue;

        so.ApplyModifiedPropertiesWithoutUndo();

        panel.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- Fake ad

    private static void BuildFakeAd(Transform canvas, TMP_FontAsset font)
    {
        RectTransform root = NewUI("FakeAd", canvas);
        Stretch(root);
        FakeAdPanel ad = root.gameObject.AddComponent<FakeAdPanel>();

        RectTransform panel = NewUI("Panel", root);
        Stretch(panel);

        Image dark = NewUI("Dark", panel).gameObject.AddComponent<Image>();
        Stretch(dark.rectTransform);
        dark.color = new Color(0f, 0f, 0f, 0.85f);

        Text("AdText", panel, font, "AD", 260f, new Vector2(0f, 120f), new Vector2(900f, 320f), Color.white);
        Text("SubText", panel, font, "Your reward is on the way", 52f, new Vector2(0f, -60f),
            new Vector2(900f, 100f), new Color(1f, 1f, 1f, 0.8f));
        TMP_Text countdown = Text("Countdown", panel, font, "2", 70f, new Vector2(0f, -170f),
            new Vector2(600f, 110f), new Color(1f, 0.9f, 0.6f, 1f));

        Button close = MakeButton("CloseButton", panel, LoadSprite(CloseArt),
            Vector2.zero, new Vector2(130f, 130f), font, "", out _);
        RectTransform closeRect = (RectTransform)close.transform;
        closeRect.anchorMin = closeRect.anchorMax = new Vector2(1f, 1f);
        closeRect.anchoredPosition = new Vector2(-110f, -170f);

        var so = new SerializedObject(ad);
        so.FindProperty("panel").objectReferenceValue = panel.gameObject;
        so.FindProperty("closeButton").objectReferenceValue = close;
        so.FindProperty("countdownText").objectReferenceValue = countdown;
        so.ApplyModifiedPropertiesWithoutUndo();

        panel.gameObject.SetActive(false);
        root.SetAsLastSibling();
    }

    // ---------------------------------------------------------------- CashDesk prefab

    private static string SetupCashDeskPrefab(TMP_FontAsset font)
    {
        if (!File.Exists(CashDeskPrefab))
            return "CashDesk prefab NOT FOUND at " + CashDeskPrefab;

        GameObject root = PrefabUtility.LoadPrefabContents(CashDeskPrefab);

        try
        {
            TipBox tipBox = root.GetComponentInChildren<TipBox>(true);
            if (tipBox == null)
                return "No TipBox in the CashDesk prefab.";

            Transform box = tipBox.transform;
            Transform visual = box.Find("Visual");
            Vector3 boxPoint = visual != null ? visual.localPosition : Vector3.zero;

            // Walk-in circle in front of the box
            if (box.GetComponentInChildren<TipCollectZone>(true) == null)
            {
                GameObject zone = new GameObject("TipCollectZone");
                zone.transform.SetParent(box, false);
                zone.transform.localPosition = boxPoint + new Vector3(0f, -0.95f, 0f);
                zone.transform.localScale = Vector3.one * 0.9f;

                CircleCollider2D circle = zone.AddComponent<CircleCollider2D>();
                circle.radius = 0.6f;
                circle.isTrigger = true;
                zone.AddComponent<InteractionZone>();
                zone.AddComponent<TipCollectZone>();

                // Same ring look as the payment circle, if there is one.
                Transform ring = root.transform.Find("PayZone/Ring");
                if (ring != null)
                {
                    GameObject ringCopy = Object.Instantiate(ring.gameObject, zone.transform, false);
                    ringCopy.name = "Ring";
                }
            }

            Transform coinTarget = box.Find("CoinTarget");
            if (coinTarget == null)
            {
                coinTarget = new GameObject("CoinTarget").transform;
                coinTarget.SetParent(box, false);
                coinTarget.localPosition = boxPoint + new Vector3(0f, 0.3f, 0f);
            }

            Transform labelTransform = box.Find("TipLabel");
            TextMeshPro label;
            if (labelTransform == null)
            {
                GameObject labelGo = new GameObject("TipLabel", typeof(RectTransform));
                labelGo.transform.SetParent(box, false);
                labelGo.transform.localPosition = boxPoint + new Vector3(0f, 1.1f, 0f);
                label = labelGo.AddComponent<TextMeshPro>();
                ((RectTransform)labelGo.transform).sizeDelta = new Vector2(3f, 1f);
                label.text = "0";
                label.fontSize = 5f;
                label.alignment = TextAlignmentOptions.Center;
                label.color = new Color(1f, 0.92f, 0.55f, 1f);
                label.sortingOrder = 60;
                if (font != null)
                    label.font = font;
            }
            else
            {
                label = labelTransform.GetComponent<TextMeshPro>();
            }

            var so = new SerializedObject(tipBox);
            so.FindProperty("coinTarget").objectReferenceValue = coinTarget;
            so.FindProperty("storedLabel").objectReferenceValue = label;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, CashDeskPrefab);
            return "CashDesk prefab: TipCollectZone, CoinTarget and TipLabel are ready.";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ---------------------------------------------------------------- Helpers

    private static void RemoveOld(Transform canvas, string name)
    {
        Transform old = canvas.Find(name);
        if (old != null)
            Object.DestroyImmediate(old.gameObject);
    }

    private static RectTransform NewUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Image Img(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size)
    {
        RectTransform rect = NewUI(name, parent);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private static TMP_Text Text(string name, Transform parent, TMP_FontAsset font, string value,
        float size, Vector2 pos, Vector2 box, Color color)
    {
        RectTransform rect = NewUI(name, parent);
        rect.anchoredPosition = pos;
        rect.sizeDelta = box;
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null)
            text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private static Button MakeButton(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size,
        TMP_FontAsset font, string label, out TMP_Text labelText)
    {
        RectTransform rect = NewUI(name, parent);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        labelText = null;
        if (!string.IsNullOrEmpty(label))
        {
            labelText = Text("Label", rect, font, label, 50f, new Vector2(0f, 4f), size * 0.85f, Brown);
            labelText.lineSpacing = -20f;
        }

        return button;
    }

    private static Sprite LoadSprite(string path)
    {
        Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
        if (sprite == null)
            Debug.LogWarning("[TipCollectSetup] Sprite not found: " + path);
        return sprite;
    }

    private static void PrepareSprite(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning("[TipCollectSetup] Missing art: " + path);
            return;
        }

        if (importer.textureType == TextureImporterType.Sprite &&
            importer.spriteImportMode == SpriteImportMode.Single)
            return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
    }

    private static AudioClip FindClipStartingWith(string prefix)
    {
        foreach (string guid in AssetDatabase.FindAssets(prefix + " t:AudioClip"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(path).StartsWith(prefix))
                return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        return null;
    }

    private static TMP_FontAsset FindFont()
    {
        if (AssetDatabase.IsValidFolder(FontFolder))
        {
            foreach (string guid in AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { FontFolder }))
            {
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (font != null)
                    return font;
            }
        }
        return TMP_Settings.defaultFontAsset;
    }
}
