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

                // Сначала APK (из сохранённой сцены), потом проверка логики и кадры: если рендер кадров зависнет (сборка 106),
                // APK уже лежит в build/Android и уходит в релиз, а сторож кадров завершит процесс (AdmCiProbe.StartWatchdog).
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
                probe.Append($"PROBE|build|APK {sum.result}, {sum.totalSize / 1048576} МБ, {sum.totalTime.TotalMinutes:F1} мин\n");

                AdmCiProbe.ReloadScene();
                try { AdmCiProbe.RunLogic(probe); } catch (Exception e) { probe.Append("PROBE|logic|fatal " + e + "\n"); }
                try { AdmCiProbe.Shots(Path.Combine(buildDir, "shots"), probe); } catch (Exception e) { probe.Append("PROBE|shots|fatal " + e + "\n"); }
                File.WriteAllText(Path.Combine(buildDir, "probe.txt"), probe.ToString());
                Debug.Log(probe.ToString());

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
                Debug.LogError("ADM: исключение в сборке: " + e.ToString().Replace("\n", " | "));
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// Сборка под Windows x64 (Mono — IL2CPP для Windows на Linux-сервере собрать нельзя): та же сцена, окно 1600×900
        /// с изменяемым размером. Управление мышью: ЛКМ — выбор/нажатие, ПКМ — вращение, СКМ — сдвиг, колесо — приближение.
        /// </summary>
        public static void BuildWindows()
        {
            var probe = new StringBuilder();
            string buildDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../build"));
            Directory.CreateDirectory(buildDir);
            try
            {
                string path = "build/Windows/ADMTrainer.exe";
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                AdmProjectSetup.ConfigurePlayer();
                var win = UnityEditor.Build.NamedBuildTarget.Standalone;
                PlayerSettings.SetScriptingBackend(win, ScriptingImplementation.Mono2x);
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.defaultScreenWidth = 1600;
                PlayerSettings.defaultScreenHeight = 900;
                PlayerSettings.resizableWindow = true;
                PlayerSettings.runInBackground = true;
                ApplyVersion(probe);
                AdmV5Builder.Build(probe);
                AdmCiProbe.ReloadScene();
                File.WriteAllText(Path.Combine(buildDir, "probe.txt"), probe.ToString());

                var opts = new BuildPlayerOptions
                {
                    scenes = new[] { AdmV5Builder.ScenePath },
                    locationPathName = path,
                    target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = BuildOptions.None,
                };
                BuildSummary sum = BuildPipeline.BuildPlayer(opts).summary;
                Debug.Log($"ADM Windows: результат={sum.result}, ошибок={sum.totalErrors}, размер={sum.totalSize} байт");
                if (sum.result == BuildResult.Succeeded) { Debug.Log("Build succeeded!"); EditorApplication.Exit(0); }
                else { Debug.LogError("ADM: сборка Windows не удалась: " + sum.result); EditorApplication.Exit(2); }
            }
            catch (Exception e)
            {
                probe.Append("PROBE|build|fatal " + e + "\n");
                File.WriteAllText(Path.Combine(buildDir, "probe.txt"), probe.ToString());
                Debug.LogError("ADM: исключение в сборке Windows: " + e.ToString().Replace("\n", " | "));
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Программа для съёмки ролика (Linux, Mono): та же сцена и логика + FilmDirector (определение ADM_FILM).</summary>
        public static void BuildFilm()
        {
            var probe = new StringBuilder();
            string buildDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../build"));
            Directory.CreateDirectory(buildDir);
            try
            {
                string path = "build/Film/ADMFilm.x86_64";
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                AdmProjectSetup.ConfigurePlayer();
                PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLCore });
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.defaultScreenWidth = 1920; PlayerSettings.defaultScreenHeight = 1080;
                PlayerSettings.resizableWindow = false; PlayerSettings.runInBackground = true;
                AdmV5Builder.Film = true;
                // без сжатия текстур: программный рендер распаковывает BC7 на каждую выборку — это 80 % времени кадра
                { var op = typeof(EditorUserBuildSettings).GetProperty("overrideTextureCompression"); op.SetValue(null, Enum.Parse(op.PropertyType, "ForceUncompressed")); }
                EditorUserBuildSettings.overrideMaxTextureSize = 4096;
                AssetDatabase.Refresh();
                AdmV5Builder.Build(probe);
                var formats = new System.Collections.Generic.Dictionary<string, int>();
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/ADM" }))
                    foreach (var o in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)))
                        if (o is Texture2D tx) { string k = tx.format.ToString(); formats.TryGetValue(k, out int c); formats[k] = c + 1; if (k.StartsWith("BC") || k.StartsWith("DXT")) Debug.Log($"ADM Film: сжата {k} {tx.width} {AssetDatabase.GetAssetPath(tx)} {tx.name}"); }
                foreach (var kv in formats) Debug.Log($"ADM Film: текстур {kv.Key}: {kv.Value}");
                AdmCiProbe.ReloadScene();
                File.WriteAllText(Path.Combine(buildDir, "probe.txt"), probe.ToString());
                BuildSummary sum = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { AdmV5Builder.ScenePath }, locationPathName = path, target = BuildTarget.StandaloneLinux64,
                    targetGroup = BuildTargetGroup.Standalone, options = BuildOptions.None, extraScriptingDefines = new[] { "ADM_FILM" },
                }).summary;
                Debug.Log($"ADM Film: результат={sum.result}, ошибок={sum.totalErrors}, размер={sum.totalSize} байт");
                if (sum.result == BuildResult.Succeeded) { Debug.Log("Build succeeded!"); EditorApplication.Exit(0); }
                else { Debug.LogError("ADM: сборка для ролика не удалась: " + sum.result); EditorApplication.Exit(2); }
            }
            catch (Exception e)
            {
                probe.Append("PROBE|build|fatal " + e + "\n");
                File.WriteAllText(Path.Combine(buildDir, "probe.txt"), probe.ToString());
                Debug.LogError("ADM: исключение в сборке для ролика: " + e.ToString().Replace("\n", " | "));
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// Браузерная версия (WebGL): тот же сценарий и логика, сжатие Brotli с распаковкой в браузере (работает на
        /// любом статическом хостинге без настройки заголовков). Текстуры кассира для WebGL — 2048 (см. ConfigureHiRes).
        /// </summary>
        public static void BuildWebGL()
        {
            var probe = new StringBuilder();
            string buildDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../build"));
            Directory.CreateDirectory(buildDir);
            try
            {
                string path = "build/WebGL";
                Directory.CreateDirectory(Path.GetFullPath(path));
                AdmProjectSetup.ConfigurePlayer();
                // текстуры внутри GLB (растения, мебель, терминал) импортируются 4096+ — для браузера ограничиваем 2048
                EditorUserBuildSettings.overrideMaxTextureSize = 2048;
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
                PlayerSettings.WebGL.decompressionFallback = true;
                PlayerSettings.WebGL.dataCaching = true;
                PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
                PlayerSettings.WebGL.nameFilesAsHashes = false;
                PlayerSettings.WebGL.template = "APPLICATION:Default";
                PlayerSettings.defaultWebScreenWidth = 1600;
                PlayerSettings.defaultWebScreenHeight = 900;
                PlayerSettings.runInBackground = true;
                ApplyVersion(probe);
                AdmV5Builder.Build(probe);
                AdmCiProbe.ReloadScene();
                File.WriteAllText(Path.Combine(buildDir, "probe.txt"), probe.ToString());
                var opts = new BuildPlayerOptions
                {
                    scenes = new[] { AdmV5Builder.ScenePath },
                    locationPathName = path,
                    target = BuildTarget.WebGL,
                    targetGroup = BuildTargetGroup.WebGL,
                    options = BuildOptions.None,
                };
                BuildSummary sum = BuildPipeline.BuildPlayer(opts).summary;
                Debug.Log($"ADM WebGL: результат={sum.result}, ошибок={sum.totalErrors}, размер={sum.totalSize} байт");
                if (sum.result == BuildResult.Succeeded) { Debug.Log("Build succeeded!"); EditorApplication.Exit(0); }
                else { Debug.LogError("ADM: сборка WebGL не удалась: " + sum.result); EditorApplication.Exit(2); }
            }
            catch (Exception e)
            {
                probe.Append("PROBE|build|fatal " + e + "\n");
                File.WriteAllText(Path.Combine(buildDir, "probe.txt"), probe.ToString());
                Debug.LogError("ADM: исключение в сборке WebGL: " + e.ToString().Replace("\n", " | "));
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
