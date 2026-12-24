using UnityEngine;

namespace Adm
{
    /// <summary>Частота кадров. Без явного значения Unity на Android держит не больше 30 кадров/с, и вращение камеры идёт рывками.</summary>
    static class FrameRate
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Apply()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            new GameObject("Frame Pace").AddComponent<FramePace>();
#else
            if (Application.isMobilePlatform) Application.targetFrameRate = 60;
#endif
        }
    }
}
