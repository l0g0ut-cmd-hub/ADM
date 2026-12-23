using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Adm.EditorTools
{
    /// <summary>
    /// Настройка проекта без ручных шагов (по образцу Bee-game): при первом открытии собирает сцену
    /// и выставляет Player Settings под Android (альбомная ориентация, IL2CPP, ARM64, API 26+).
    /// </summary>
    [InitializeOnLoad]
    public static class AdmProjectSetup
    {
        const string AppId = "com.l0g0ut.admtrainer";

        static AdmProjectSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode) return;
                if (!File.Exists(AdmV5Builder.ScenePath)) Setup();
            };
        }

        [MenuItem("ADM/Setup Project", priority = 0)]
        public static void Setup()
        {
            ConfigurePlayer();
            var sb = new System.Text.StringBuilder();
            AdmV5Builder.Build(sb);
            Debug.Log(sb.ToString());
            AssetDatabase.SaveAssets();
            Debug.Log("[ADM] Проект настроен. Жми Play.");
        }

        public static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "l0g0ut";
            PlayerSettings.productName = "ADM Trainer";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.runInBackground = false;

            var android = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, AppId);
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Minimal); // Low: UnityLinker падал (segfault) на сборках glTFast/Burst
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.renderOutsideSafeArea = false;
            PlayerSettings.Android.optimizedFramePacing = true;   // кадры выходят ровно, без рывков
            PlayerSettings.Android.useCustomKeystore = false; // debug-ключ: APK ставится на телефон как есть
            EditorUserBuildSettings.androidBuildType = AndroidBuildType.Release;
            EditorUserBuildSettings.buildAppBundle = false;
            ForceLegacyInputManager();
        }

        /// <summary>Ввод через классический Input: переключаем Active Input Handling на Input Manager (Old).</summary>
        static void ForceLegacyInputManager()
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) { Debug.LogWarning("[ADM] ProjectSettings.asset не найден"); return; }
            var so = new SerializedObject(assets[0]);
            SerializedProperty p = so.FindProperty("activeInputHandler");
            if (p == null) { Debug.LogWarning("[ADM] activeInputHandler не найден"); return; }
            if (p.intValue != 0)
            {
                p.intValue = 0; // 0 = Input Manager (Old), 1 = Input System, 2 = Both
                so.ApplyModifiedProperties();
                AssetDatabase.SaveAssets();
                Debug.Log("[ADM] Active Input Handling → Input Manager (Old)");
            }
        }
    }
}
