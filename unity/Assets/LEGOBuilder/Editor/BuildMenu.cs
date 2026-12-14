using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LEGOBuilder.App.EditorTools
{
    /// <summary>
    /// 빌드: 메뉴 LEGOBuilder › Build 또는 명령줄
    ///   Unity.exe -batchmode -quit -projectPath unity -executeMethod LEGOBuilder.App.EditorTools.BuildMenu.BuildWindows
    /// 출력: unity/Builds/Windows/LEGOBuilder.exe · unity/Builds/Android/LEGOBuilder.apk (저장소에 넣지 않음)
    /// </summary>
    public static class BuildMenu
    {
        [MenuItem("LEGOBuilder/Build/Windows")]
        public static void BuildWindows() =>
            Build(BuildTarget.StandaloneWindows64, Path.Combine("Builds", "Windows", "LEGOBuilder.exe"));

        [MenuItem("LEGOBuilder/Build/Android (APK)")]
        public static void BuildAndroid()
        {
            EditorUserBuildSettings.buildAppBundle = false;
            Build(BuildTarget.Android, Path.Combine("Builds", "Android", "LEGOBuilder.apk"));
        }

        static void Build(BuildTarget target, string output)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var report = BuildPipeline.BuildPlayer(scenes, output, target, BuildOptions.None);
            var s = report.summary;
            Debug.Log($"BUILD {target}: {s.result}, {s.totalSize / (1024 * 1024)} MB, {s.totalErrors} errors → {output}");
            if (Application.isBatchMode && s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
