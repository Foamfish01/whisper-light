using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace WhisperLight.Editor
{
    public static class WindowsRelease
    {
        [MenuItem("Whisper Light/Build Windows x64")]
        public static void Build()
        {
            const string scene = "Assets/LastLight/Scenes/LastLight.unity";
            const string folder = "Builds/Whisper-Light-Windows-x64";
            string path = Path.GetFullPath(Path.Combine(folder, "Whisper Light.exe"));
            if (!File.Exists(scene)) throw new FileNotFoundException(scene);
            Directory.CreateDirectory(folder);
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.allowFullscreenSwitch = true;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { scene }, locationPathName = path,
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.CompressWithLz4
            });
            var s = report.summary;
            Debug.Log($"[WhisperRelease] {PlayerSettings.bundleVersion} {s.result} errors={s.totalErrors} warnings={s.totalWarnings} bytes={s.totalSize}");
            if (s.result != BuildResult.Succeeded || s.totalErrors != 0)
                throw new InvalidOperationException("Windows build failed.");
            File.Copy("Distribution/Play-Desktop.cmd", Path.Combine(folder, "Play-Desktop.cmd"), true);
            File.Copy("Distribution/开始游戏.txt", Path.Combine(folder, "开始游戏.txt"), true);
            Directory.CreateDirectory(Path.Combine(folder, "Credits"));
            foreach (string name in new[] { "WenKai-OFL.txt", "XiaoWei-OFL.txt" })
                File.Copy("Assets/LastLight/" + name, Path.Combine(folder, "Credits", name), true);
            File.Copy("Distribution/模型署名.txt", Path.Combine(folder, "Credits", "模型署名.txt"), true);
            File.Copy("LICENSE", Path.Combine(folder, "Credits", "LICENSE.txt"), true);
        }
    }
}
