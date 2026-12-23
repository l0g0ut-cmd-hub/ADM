using UnityEngine;

namespace Adm
{
    /// <summary>Частота кадров. Без явного значения Unity на Android держит не больше 30 кадров/с, и вращение камеры идёт рывками.</summary>
    static class FrameRate
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Apply()
        {
            if (Application.isMobilePlatform) Application.targetFrameRate = 60;
        }
    }
}
