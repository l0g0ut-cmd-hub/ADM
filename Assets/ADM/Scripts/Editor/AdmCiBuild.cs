using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Adm.EditorTools
{
    /// <summary>
    /// Сборка для CI (GameCI): -executeMethod Adm.EditorTools.AdmCiBuild.BuildAndroid.
    /// Перед сборкой: сцена → проверка логики → кадры (build/probe.txt, build/shots).
    /// GameCI ждёт строку «Build succeeded!».
    /// </summary>
    public static class AdmCiBuild
    {
        public static void BuildAndroid()
        {
            var probe = new StringBuilder();
            string buildDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../build"));
            Directory.CreateDirectory(buildDir);
            try
            {
                string name = GetArg("-customBuildName");
                if (string.IsNullOrEmpty(name)) name = "ADMTrainer";
                string path = GetArg("-customBuildPath");
                if (string.IsNullOrEmpty(path)) path = "build/Android/" + name + ".apk";
                else if (!path.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) path = Path.Combine(path, name + ".apk");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));

                AdmProjectSetup.ConfigurePlayer();
                ApplyVersion(probe);
                AdmV5Builder.Build(probe);

                try { AdmCiProbe.RunLogic(probe); } catch (Exception e) { probe.Append("PROBE|logic|fatal " + e + "\n"); }
                try { AdmCiProbe.Shots(Path.Combine(buildDir, "shots"), probe); } catch (Exception e) { probe.Append("PROBE|shots|fatal " + e + "\n"); }
                AdmCiProbe.ReloadScene();
                File.WriteAllText(Path.Combine(buildDir, "probe.txt"), probe.ToString());
                Debug.Log(probe.ToString());

                var opts = new BuildPlayerOptions
                {
                    scenes = new[] { AdmV5Builder.ScenePath },
                    locationPathName = path,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None,
                };
                BuildReport report = BuildPipeline.BuildPlayer(opts);
                BuildSummary sum = report.summary;
                Debug.Log($"ADM: результат={sum.result}, ошибок={sum.totalErrors}, размер={sum.totalSize} байт");
                if (sum.result == BuildResult.Succeeded)
                {
                    Debug.Log("Build succeeded!");
                    EditorApplication.Exit(0);
                }
                else
                {
                    Debug.LogError("ADM: сборка не удалась: " + sum.result);
                    EditorApplication.Exit(2);
                }
            }
            catch (Exception e)
            {
                probe.Append("PROBE|build|fatal " + e + "\n");
                File.WriteAllText(Path.Combine(buildDir, "probe.txt"), probe.ToString());
                Debug.LogError("ADM: исключение в сборке: " + e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// Макет для согласования (без APK): сцена → проверка логики → кадры в build/shots. APK собирается
        /// только после согласования — отдельным запуском BuildAndroid.
        /// </summary>
        public static void Preview()
        {
            var probe = new StringBuilder();
            string buildDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../build"));
            Directory.CreateDirectory(buildDir);
            try
            {
                AdmProjectSetup.ConfigurePlayer();
                AdmV5Builder.Build(probe);
                try { AdmCiProbe.RunLogic(probe); } catch (Exception e) { probe.Append("PROBE|logic|fatal " + e + "\n"); }
                try { AdmCiProbe.Shots(Path.Combine(buildDir, "shots"), probe); } catch (Exception e) { probe.Append("PROBE|shots|fatal " + e + "\n"); }
                File.WriteAllText(Path.Combine(buildDir, "probe.txt"), probe.ToString());
                Debug.Log(probe.ToString());
                Debug.Log("Build succeeded!");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                probe.Append("PROBE|preview|fatal " + e + "\n");
                File.WriteAllText(Path.Combine(buildDir, "probe.txt"), probe.ToString());
                Debug.LogError("ADM: исключение в макете: " + e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Версия из Assets/ADM/Resources/BuildInfo.txt (его пишет CI).</summary>
        static void ApplyVersion(StringBuilder probe)
        {
            string infoPath = Path.Combine(Application.dataPath, "ADM/Resources/BuildInfo.txt");
            if (File.Exists(infoPath))
            {
                string ver = File.ReadAllText(infoPath).Trim();
                PlayerSettings.bundleVersion = ver;
                if (int.TryParse(ver.Substring(ver.LastIndexOf('.') + 1), out int code) && code > 0)
                    PlayerSettings.Android.bundleVersionCode = code;
            }
            probe.Append("PROBE|version|" + PlayerSettings.bundleVersion + " code " + PlayerSettings.Android.bundleVersionCode + "\n");
        }

        static string GetArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
