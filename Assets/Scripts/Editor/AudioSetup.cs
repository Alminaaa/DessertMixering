using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Tools > Audio > Setup Gameplay Audio
///
/// Run with GameplayScene open. Then save the scene.
/// - Makes a "GameAudio" object: MusicPlayer (GameplayMusic, Music group) + SpatialAudioSettings.
/// - Sets GameplayMusic to stream (Vorbis) so the big wav does not sit in memory.
/// - Adds PlayerFootsteps to the Player with the StepOnGrass / StepOnWooden clips.
/// - Makes "FootstepZone_Parquet" over the kitchen floor sprite (Yer_0).
/// Running it again updates the same objects.
/// </summary>
public static class AudioSetup
{
    private const string FloorObjectName = "Yer_0";

    [MenuItem("Tools/Audio/Setup Gameplay Audio")]
    private static void Setup()
    {
        if (!EditorUtility.DisplayDialog("Setup Gameplay Audio",
                "Adds music, footsteps and the parquet zone to the OPEN scene.\n" +
                "Open GameplayScene first. Save the scene afterwards.", "Setup", "Cancel"))
            return;

        List<string> report = new List<string>();

        AudioClip music = FindClip("GameplayMusic");
        AudioMixer mixer = FindMixer("GameAudio");

        // Music + spatial settings
        GameObject audioGo = GameObject.Find("GameAudio");
        if (audioGo == null)
        {
            audioGo = new GameObject("GameAudio");
            Undo.RegisterCreatedObjectUndo(audioGo, "Create GameAudio");
        }

        if (audioGo.GetComponent<AudioSource>() == null)
            Undo.AddComponent<AudioSource>(audioGo);

        MusicPlayer musicPlayer = audioGo.GetComponent<MusicPlayer>();
        if (musicPlayer == null)
            musicPlayer = Undo.AddComponent<MusicPlayer>(audioGo);

        if (audioGo.GetComponent<SpatialAudioSettings>() == null)
            Undo.AddComponent<SpatialAudioSettings>(audioGo);

        var mso = new SerializedObject(musicPlayer);
        mso.FindProperty("music").objectReferenceValue = music;
        mso.FindProperty("mixer").objectReferenceValue = mixer;
        mso.ApplyModifiedProperties();

        report.Add(music != null ? "Music: GameplayMusic" : "Music: GameplayMusic NOT FOUND");
        report.Add(mixer != null ? "Mixer: GameAudio" : "Mixer: GameAudio NOT FOUND");

        if (music != null)
            SetMusicImport(music);

        // Footsteps
        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>(FindObjectsInactive.Include);
        if (player != null)
        {
            PlayerFootsteps steps = player.GetComponent<PlayerFootsteps>();
            if (steps == null)
                steps = Undo.AddComponent<PlayerFootsteps>(player.gameObject);

            var grass = FindClips("StepOnGrass");
            var wood = FindClips("StepOnWooden");

            var sso = new SerializedObject(steps);
            SetArray(sso.FindProperty("grassSteps"), grass);
            SetArray(sso.FindProperty("parquetSteps"), wood);
            sso.ApplyModifiedProperties();

            report.Add($"Footsteps on Player: {grass.Count} grass, {wood.Count} parquet clips");
        }
        else
        {
            report.Add("Player (PlayerMovement) NOT FOUND");
        }

        // Parquet zone over the kitchen floor
        GameObject floor = GameObject.Find(FloorObjectName);
        SpriteRenderer floorRenderer = floor != null ? floor.GetComponent<SpriteRenderer>() : null;

        if (floorRenderer != null)
        {
            GameObject zoneGo = GameObject.Find("FootstepZone_Parquet");
            if (zoneGo == null)
            {
                zoneGo = new GameObject("FootstepZone_Parquet");
                Undo.RegisterCreatedObjectUndo(zoneGo, "Create Footstep Zone");
                zoneGo.AddComponent<BoxCollider2D>();
                zoneGo.AddComponent<FootstepZone>();
            }

            Bounds b = floorRenderer.bounds;
            Undo.RecordObject(zoneGo.transform, "Place Footstep Zone");
            zoneGo.transform.position = new Vector3(b.center.x, b.center.y, 0f);
            zoneGo.transform.rotation = Quaternion.identity;
            zoneGo.transform.localScale = Vector3.one;

            BoxCollider2D box = zoneGo.GetComponent<BoxCollider2D>();
            Undo.RecordObject(box, "Size Footstep Zone");
            box.isTrigger = true;
            box.offset = Vector2.zero;
            box.size = new Vector2(b.size.x, b.size.y);

            report.Add("FootstepZone_Parquet placed over " + FloorObjectName);
        }
        else
        {
            report.Add(FloorObjectName + " NOT FOUND: make FootstepZone_Parquet by hand");
        }

        EditorSceneManager.MarkSceneDirty(audioGo.scene);
        Selection.activeGameObject = audioGo;

        EditorUtility.DisplayDialog("Setup Gameplay Audio", string.Join("\n", report) +
            "\n\nSave the scene (Ctrl+S).", "OK");
    }

    private static void SetMusicImport(AudioClip clip)
    {
        string path = AssetDatabase.GetAssetPath(clip);
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null)
            return;

        AudioImporterSampleSettings s = importer.defaultSampleSettings;
        if (s.loadType == AudioClipLoadType.Streaming && s.compressionFormat == AudioCompressionFormat.Vorbis)
            return;

        s.loadType = AudioClipLoadType.Streaming;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = 0.6f;
        importer.defaultSampleSettings = s;
        importer.SaveAndReimport();
    }

    private static void SetArray(SerializedProperty prop, List<AudioClip> clips)
    {
        prop.arraySize = clips.Count;
        for (int i = 0; i < clips.Count; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
    }

    private static AudioClip FindClip(string exactName)
    {
        foreach (AudioClip c in FindClips(exactName))
            if (c.name == exactName)
                return c;
        return null;
    }

    /// <summary>All clips whose file name starts with the prefix, sorted by name.</summary>
    private static List<AudioClip> FindClips(string prefix)
    {
        var list = new List<AudioClip>();
        foreach (string guid in AssetDatabase.FindAssets(prefix + " t:AudioClip"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!Path.GetFileNameWithoutExtension(path).StartsWith(prefix))
                continue;

            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null && !list.Contains(clip))
                list.Add(clip);
        }

        list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        return list;
    }

    private static AudioMixer FindMixer(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets(name + " t:AudioMixer"))
        {
            AudioMixer m = AssetDatabase.LoadAssetAtPath<AudioMixer>(AssetDatabase.GUIDToAssetPath(guid));
            if (m != null && m.name == name)
                return m;
        }
        return null;
    }
}
