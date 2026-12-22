using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > Loading > Create Loading Scene
///
/// Makes Assets/Scenes/LoadingScene.unity with the loading canvas and puts it
/// first in the build scene list. No other scene is changed.
/// After running it, drag the pictures into Background, Bar and Bar > Fill.
/// </summary>
public static class LoadingSceneSetup
{
    private const string ScenePath = "Assets/Scenes/LoadingScene.unity";
    private const string FontFolder = "Assets/Art/Font";

    [MenuItem("Tools/Loading/Create Loading Scene")]
    private static void Create()
    {
        if (File.Exists(ScenePath) &&
            !EditorUtility.DisplayDialog("Create Loading Scene",
                ScenePath + " already exists. Make it again from zero?", "Replace", "Cancel"))
        {
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Camera
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        camGo.transform.position = new Vector3(0f, 0f, -10f);

        // Canvas
        var canvasGo = new GameObject("LoadingCanvas", typeof(RectTransform));
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        var group = canvasGo.AddComponent<CanvasGroup>();
        var screen = canvasGo.AddComponent<LoadingScreen>();

        // Background: covers the whole screen (also outside the safe area)
        var bg = NewUI("Background", canvasGo.transform);
        bg.anchorMin = bg.anchorMax = new Vector2(0.5f, 0.5f);
        bg.sizeDelta = new Vector2(1080f, 1920f);
        bg.gameObject.AddComponent<Image>();
        var bgFit = bg.gameObject.AddComponent<AspectRatioFitter>();
        bgFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        bgFit.aspectRatio = 1080f / 1920f;
        bg.gameObject.AddComponent<SpriteAspectFitter>();

        // Safe area
        var safe = NewUI("SafeArea", canvasGo.transform);
        Stretch(safe);
        safe.gameObject.AddComponent<SafeArea>();

        // Bar
        var bar = NewUI("Bar", safe);
        bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 0.18f);
        bar.sizeDelta = new Vector2(900f, 306f);
        var barImage = bar.gameObject.AddComponent<Image>();
        barImage.raycastTarget = false;
        var barFit = bar.gameObject.AddComponent<AspectRatioFitter>();
        barFit.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;
        barFit.aspectRatio = 900f / 306f;
        bar.gameObject.AddComponent<SpriteAspectFitter>();
        bar.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var loadingBar = bar.gameObject.AddComponent<LoadingBar>();

        var fill = NewUI("Fill", bar);
        Stretch(fill);
        var fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.raycastTarget = false;

        var tail = NewUI("Tail", bar);
        Stretch(tail);
        var tailImage = tail.gameObject.AddComponent<Image>();
        tailImage.raycastTarget = false;
        tailImage.enabled = false;

        // Text
        var textRect = NewUI("LoadingText", safe);
        textRect.anchorMin = textRect.anchorMax = new Vector2(0.5f, 0.18f);
        textRect.anchoredPosition = new Vector2(0f, -140f);
        textRect.sizeDelta = new Vector2(800f, 100f);
        var text = textRect.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = "Loading...";
        text.fontSize = 60f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;
        TMP_FontAsset font = FindFont();
        if (font != null)
            text.font = font;

        // Wire references
        var so = new SerializedObject(screen);
        so.FindProperty("bar").objectReferenceValue = loadingBar;
        so.FindProperty("loadingText").objectReferenceValue = text;
        so.FindProperty("canvasGroup").objectReferenceValue = group;
        so.ApplyModifiedPropertiesWithoutUndo();

        var barSo = new SerializedObject(loadingBar);
        barSo.FindProperty("fill").objectReferenceValue = fillImage;
        barSo.FindProperty("tail").objectReferenceValue = tailImage;
        barSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuildFirst(ScenePath);

        Selection.activeGameObject = bg.gameObject;
        EditorUtility.DisplayDialog("Create Loading Scene",
            "LoadingScene was made and put first in the build list.\n\n" +
            "Now drag the pictures:\n" +
            "- Background picture > LoadingCanvas/Background\n" +
            "- Empty bar picture > SafeArea/Bar\n" +
            "- Milk picture > SafeArea/Bar/Fill\n\n" +
            "Then save the scene (Ctrl+S).", "OK");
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

    private static void AddToBuildFirst(string path)
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        scenes.RemoveAll(s => s.path == path);
        scenes.Insert(0, new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
