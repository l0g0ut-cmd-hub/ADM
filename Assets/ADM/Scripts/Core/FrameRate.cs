using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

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

    /// <summary>
    /// Веб-версия на слабых машинах (заказчик, 24.12: HP EliteBook 725 G2 «захлёбывается»). Меряет время кадра и, если выходит меньше 25 кадров/с,
    /// по ступеням снижает качество: дальность и чёткость теней, тени совсем, разрешение. Обратно не поднимает, чтобы картинка не прыгала.
    /// Пока ничего не движется и никто не трогает мышь или экран, рисуется каждый шестой кадр. На быстрой машине ступень остаётся нулевой.
    /// </summary>
    public class FramePace : MonoBehaviour
    {
        const float Slow = 1f / 25f, VerySlow = 1f / 12f; const int Last = 4, IdleInterval = 6;
        static FramePace _me;
        int _level, _n; float _sum, _awake, _measureFrom; bool _wasFull;
        Vector3 _mouse, _camPos; Quaternion _camRot; Transform _cam; Transform[] _walkers; Vector3[] _was;

        /// <summary>Что-то движется: ближайшую секунду рисовать все кадры.</summary>
        public static void Wake() { if (_me != null) _me._awake = Mathf.Max(_me._awake, Time.unscaledTime + 1.2f); }

        void Awake() { _me = this; DontDestroyOnLoad(gameObject); _awake = Time.unscaledTime + 14f; _measureFrom = Time.unscaledTime + 2.5f; }

        void Start()
        {
            var w = new System.Collections.Generic.List<Transform>();
            foreach (var x in FindObjectsByType<WomanWalker>(FindObjectsInactive.Include, FindObjectsSortMode.None)) w.Add(x.transform);   // инкассатор — тоже WomanWalker
            _walkers = w.ToArray(); _was = new Vector3[_walkers.Length];
        }

        void Update()
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            if (Input.anyKey || Input.touchCount > 0 || Input.mouseScrollDelta.sqrMagnitude > 0f || (Input.mousePosition - _mouse).sqrMagnitude > 1f) Wake();
            _mouse = Input.mousePosition;
            if (_cam == null && Camera.main != null) _cam = Camera.main.transform;
            if (_cam != null)
            {
                if ((_cam.position - _camPos).sqrMagnitude > 1e-9f || Quaternion.Angle(_cam.rotation, _camRot) > 0.01f) Wake();
                _camPos = _cam.position; _camRot = _cam.rotation;
            }
            for (int i = 0; i < _walkers.Length; i++)
            {
                if (_walkers[i] == null) continue;
                var p = _walkers[i].position; if (_walkers[i].gameObject.activeInHierarchy && (p - _was[i]).sqrMagnitude > 1e-8f) Wake(); _was[i] = p;
            }

            bool full = now < _awake; OnDemandRendering.renderFrameInterval = full ? 1 : IdleInterval;
            // время кадра считаем, только когда рисуется каждый кадр; разовые задержки (вкладка была в фоне, загрузка) не в счёт
            if (full && _wasFull && now > _measureFrom && dt < 0.7f && Application.isFocused) { _sum += dt; _n++; } else if (!full) { _sum = 0f; _n = 0; }
            _wasFull = full;
            if (_sum < 2.2f || _n < 8) return;
            float avg = _sum / _n; _sum = 0f; _n = 0;
            if (avg > Slow && _level < Last) Set(Mathf.Min(Last, _level + (avg > VerySlow ? 2 : 1)), avg);
        }

        void Set(int level, float avg)
        {
            _level = level; _measureFrom = Time.unscaledTime + 1.2f;
            if (level >= 1) { QualitySettings.shadowDistance = 3f; QualitySettings.shadowResolution = UnityEngine.ShadowResolution.Medium; QualitySettings.pixelLightCount = 1; }
            if (level >= 2)
            {
                QualitySettings.shadows = UnityEngine.ShadowQuality.Disable;
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.name == "Window Sun") l.enabled = false;   // без теней солнце светило бы сквозь стены
            }
            if (level >= 3) { QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable; PixelScale(0.8f); }
            if (level >= 4) { QualitySettings.pixelLightCount = 0; PixelScale(0.62f); }
            Debug.Log($"ADM качество: ступень {level}, кадр был {avg * 1000f:0} мс");
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void AdmPixelScale(float k);
        static void PixelScale(float k) => AdmPixelScale(k);
#else
        static void PixelScale(float k) { }
#endif
    }
}
