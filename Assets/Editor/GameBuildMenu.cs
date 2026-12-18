using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Tools > Build > Windows 완성작 빌드
// 빌드 결과는 프로젝트 폴더의 Builds/해상도 에 생성됩니다.
[InitializeOnLoad]
public static class GameBuildMenu
{
    // 프로젝트 폴더에 Builds/BUILD_REQUEST 파일이 생기면 자동으로 빌드를 실행합니다.
    static double nextCheck;
    static bool webGLRequestScheduled;

    static GameBuildMenu()
    {
        EditorApplication.update += CheckBuildRequest;
    }

    static void CheckBuildRequest()
    {
        if (EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 2.0;
        string buildsDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Builds");
        string windowsTrigger = Path.Combine(buildsDir, "BUILD_REQUEST");
        string webGLTrigger = Path.Combine(buildsDir, "BUILD_WEBGL_REQUEST");
        if (File.Exists(webGLTrigger) && EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.isPlaying = false;
            return;
        }
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || BuildPipeline.isBuildingPlayer) return;

        if (File.Exists(webGLTrigger))
        {
            if (!webGLRequestScheduled)
            {
                webGLRequestScheduled = true;
                EditorApplication.delayCall += RunRequestedWebGLBuild;
            }
            return;
        }
        if (!File.Exists(windowsTrigger)) return;
        File.Delete(windowsTrigger);
        EditorApplication.delayCall += BuildWindows;
    }

    static void RunRequestedWebGLBuild()
    {
        webGLRequestScheduled = false;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || BuildPipeline.isBuildingPlayer) return;

        string buildsDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Builds");
        string webGLTrigger = Path.Combine(buildsDir, "BUILD_WEBGL_REQUEST");
        if (!File.Exists(webGLTrigger)) return;
        File.Delete(webGLTrigger);
        BuildWebGL();
    }
    [MenuItem("Tools/Build/Windows 완성작 빌드")]
    public static void BuildWindows()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string buildsDir = Path.Combine(projectRoot, "Builds");
        string statusPath = Path.Combine(buildsDir, "BUILD_STATUS.txt");
        Directory.CreateDirectory(buildsDir);
        try
        {
            File.WriteAllText(statusPath, "Windows build started: " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            string outDir = Path.Combine(buildsDir, "해상도");
            Directory.CreateDirectory(outDir);

            // Windows.Gaming.Input 초기화에서 플레이어가 멈추는 문제를 피하기 위해 XInput 사용
            PlayerSettings.windowsGamepadBackendHint = WindowsGamepadBackendHint.WindowsGamepadBackendHintXInput;

            // 실행하면 바로 전체화면 (Alt+Enter로 창 모드 전환 가능)
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.allowFullscreenSwitch = true;

            const string exeName = "해상도";
            string exePath = Path.Combine(outDir, exeName + ".exe");
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };

            Debug.Log("[GameBuildMenu] Build start: " + exePath + " scenes=" + string.Join(", ", scenes));
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary s = report.summary;
            string summary = $"Build result: {s.result}\nErrors: {s.totalErrors}\nWarnings: {s.totalWarnings}\nSizeMB: {s.totalSize / (1024 * 1024)}\nDuration: {s.totalTime}\nExecutable: {exePath}\nScenes: {string.Join(", ", scenes)}";
            File.WriteAllText(statusPath, summary);
            Debug.Log("[GameBuildMenu] " + summary.Replace("\n", " | "));

            if (s.result == BuildResult.Succeeded)
                EditorUtility.RevealInFinder(exePath);
        }
        catch (System.Exception exception)
        {
            File.WriteAllText(statusPath, "Build exception:\n" + exception);
            Debug.LogException(exception);
        }
    }

    [MenuItem("Tools/Build/WebGL itch.io 브라우저 빌드")]
    public static void BuildWebGL()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string buildsDir = Path.Combine(projectRoot, "Builds");
        string statusPath = Path.Combine(buildsDir, "WEBGL_BUILD_STATUS.txt");
        string outDir = Path.Combine(buildsDir, "해상도_최종본");
        Directory.CreateDirectory(buildsDir);
        try
        {
            PlayerSettings.productName = "해상도_최종본";
            File.WriteAllText(statusPath, "WebGL build started: " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            Directory.CreateDirectory(outDir);
            DisableUnusedAppUiWebGLPlugin();
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;

            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None,
            };

            Debug.Log("[GameBuildMenu] WebGL build start: " + outDir + " scenes=" + string.Join(", ", scenes));
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary s = report.summary;
            string summary = $"Build result: {s.result}\nErrors: {s.totalErrors}\nWarnings: {s.totalWarnings}\nSizeMB: {s.totalSize / (1024 * 1024)}\nDuration: {s.totalTime}\nOutput: {outDir}\nScenes: {string.Join(", ", scenes)}";
            File.WriteAllText(statusPath, summary);
            Debug.Log("[GameBuildMenu] " + summary.Replace("\n", " | "));
            if (s.result == BuildResult.Succeeded)
                EditorUtility.RevealInFinder(outDir);
        }
        catch (System.Exception exception)
        {
            File.WriteAllText(statusPath, "Build exception:\n" + exception);
            Debug.LogException(exception);
        }
    }

    private static void DisableUnusedAppUiWebGLPlugin()
    {
        foreach (PluginImporter importer in PluginImporter.GetAllImporters())
        {
            if (importer == null ||
                !Path.GetFileName(importer.assetPath).Equals("libAppUITextMateLib.a", System.StringComparison.OrdinalIgnoreCase))
                continue;

            Debug.Log("[GameBuildMenu] Found App UI WebGL plugin: " + importer.assetPath);
            if (importer.GetCompatibleWithPlatform(BuildTarget.WebGL))
            {
                importer.SetCompatibleWithPlatform(BuildTarget.WebGL, false);
                importer.SaveAndReimport();
                Debug.Log("[GameBuildMenu] Excluded unused App UI TextMate WebGL library: " + importer.assetPath);
            }
        }
    }
}
