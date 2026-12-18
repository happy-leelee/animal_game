using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
internal static class IntroSequenceAssetInstaller
{
    private const string Root = "Assets/Resources/IntroSequence";
    private const string TitlePath = Root + "/TitleArtwork_wide.png";
    private const string BuzzPath = Root + "/start_buzz.mp3";
    private const string SettingsPath = Root + "/IntroSequenceSettings.asset";
    private static bool queued;

    static IntroSequenceAssetInstaller()
    {
        EditorApplication.delayCall += Install;
    }

    private static void Install()
    {
        if (queued) return;
        queued = true;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            queued = false;
            EditorApplication.delayCall += Install;
            return;
        }

        EnsureFolder("Assets/Resources", "IntroSequence");
        CopyIfMissing("/Users/yeryounglee/Downloads/KakaoTalk_Photo_2026-12-15-19-34-41.png", Root + "/TitleArtwork.png");
        CopyIfMissing("/Users/yeryounglee/Downloads/start_buzz.mp3", BuzzPath);
        AssetDatabase.Refresh();

        TextureImporter textureImporter = AssetImporter.GetAtPath(TitlePath) as TextureImporter;
        if (textureImporter != null && textureImporter.textureType != TextureImporterType.Sprite)
        {
            textureImporter.textureType = TextureImporterType.Sprite;
            textureImporter.spriteImportMode = SpriteImportMode.Single;
            textureImporter.alphaIsTransparency = true;
            textureImporter.SaveAndReimport();
        }

        IntroSequenceSettings settings = AssetDatabase.LoadAssetAtPath<IntroSequenceSettings>(SettingsPath);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<IntroSequenceSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
        }
        settings.titleArtwork = AssetDatabase.LoadAssetAtPath<Sprite>(TitlePath);
        settings.startBuzz = AssetDatabase.LoadAssetAtPath<AudioClip>(BuzzPath);
        settings.introFont = Resources.Load<Font>("FieldEvidenceBook/Pretendard-SemiBold");
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
        Debug.Log("Intro sequence settings and supplied title/audio assets are ready in Resources/IntroSequence.");
    }

    private static void CopyIfMissing(string source, string destination)
    {
        if (File.Exists(destination) || !File.Exists(source)) return;
        File.Copy(source, destination);
    }

    private static void EnsureFolder(string parent, string child)
    {
        string path = parent + "/" + child;
        if (AssetDatabase.IsValidFolder(path)) return;
        if (Directory.Exists(path)) { AssetDatabase.Refresh(); return; }
        AssetDatabase.CreateFolder(parent, child);
    }
}
