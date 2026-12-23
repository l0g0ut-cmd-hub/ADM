using UnityEngine;

namespace Adm
{
    /// <summary>
    /// «Приблизить»: камера плавно наезжает на плоский узел (дисплей с кнопками) и встаёт напротив него; кнопки панели
    /// при этом нажимаются как обычно. «Отдалить» — так же плавно обратно, на прежнее место.
    /// </summary>
    public class CameraFocus : MonoBehaviour
    {
        public static CameraFocus Instance { get; private set; }
        public static bool Active => Instance != null && (Instance._on || Instance._fly != 0);
        public static bool Busy => Instance != null && Instance._fly != 0;

        bool _on; int _fly; float _t;
        Vector3 _p0, _p1; Quaternion _r0, _r1;
        OrbitCamera _orbit;
        const float FlyTime = 0.9f;

        /// <summary>Наехать на узел: центр, нормаль лицевой стороны (к зрителю), «верх», размер кадра (м).</summary>
        public static void Focus(Vector3 center, Vector3 normal, Vector3 up, Vector2 size)
        {
            if (Instance == null) Instance = new GameObject("CameraFocus").AddComponent<CameraFocus>();
            var cam = Camera.main; if (cam == null || Instance._fly != 0 || Instance._on) return;
            if (Vector3.Dot(normal, cam.transform.position - center) < 0) normal = -normal;
            float vf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float d = Mathf.Max(size.y * 0.5f / vf, size.x * 0.5f / (vf * cam.aspect));
            Instance._p0 = cam.transform.position; Instance._r0 = cam.transform.rotation;
            Instance._p1 = center + normal.normalized * d;
            Instance._r1 = Quaternion.LookRotation(-normal, up);
            Instance._orbit = cam.GetComponent<OrbitCamera>();
            if (Instance._orbit != null) Instance._orbit.enabled = false;
            Instance._fly = 1; Instance._t = 0;
        }

        public static void Back()
        {
            if (Instance == null || !Instance._on || Instance._fly != 0) return;
            Instance._on = false; Instance._fly = -1; Instance._t = 0;
        }

        void Update()
        {
            if (_fly == 0) return;
            var cam = Camera.main; if (cam == null) { _fly = 0; return; }
            _t += Time.unscaledDeltaTime / FlyTime;
            float u = Mathf.Clamp01(_t), k = u * u * u * (u * (u * 6f - 15f) + 10f);
            if (_fly < 0) k = 1f - k;
            cam.transform.SetPositionAndRotation(Vector3.Lerp(_p0, _p1, k), Quaternion.Slerp(_r0, _r1, k));
            if (_t < 1f) return;
            if (_fly > 0) _on = true;
            else { cam.transform.SetPositionAndRotation(_p0, _r0); if (_orbit != null) _orbit.enabled = true; }
            _fly = 0;
        }

        GUIStyle _btn;
        void OnGUI()
        {
            if (!_on || MaiApp.IsOpen || ActForm.IsOpen) return;
            if (_btn == null)
            {
                var bg = new Texture2D(1, 1); bg.SetPixel(0, 0, new Color(0.16f, 0.4f, 0.75f)); bg.Apply();
                _btn = new GUIStyle(GUI.skin.button) { fontSize = 13, fontStyle = FontStyle.Bold, normal = { background = bg, textColor = Color.white }, hover = { background = bg, textColor = Color.white } };
            }
            float s = Mathf.Clamp(Screen.height / 400f, 0.75f, 4f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float W = Screen.width / s, H = Screen.height / s;
            if (GUI.Button(BackRect(W, H), "Отдалить", _btn)) Back();
        }

        /// <summary>Прямоугольник кнопки «Отдалить» в пикселях экрана (чтобы касание не ушло в сцену).</summary>
        public static bool OverButton(Vector2 screenPos)
        {
            if (Instance == null || !Instance._on) return false;
            float s = Mathf.Clamp(Screen.height / 400f, 0.75f, 4f);
            float W = Screen.width / s, H = Screen.height / s;
            var gui = new Vector2(screenPos.x, Screen.height - screenPos.y) / s;
            return BackRect(W, H).Contains(gui);
        }

        /// <summary>Место кнопки: слева внизу, в стороне от кнопок аппарата; на узком экране, где сбоку места нет, — над ними.</summary>
        static Rect BackRect(float W, float H) =>
            W * 0.5f - H * 0.42f > 226f ? new Rect(8, H - 42, 210, 34) : new Rect((W - 150) / 2f, H - 98, 150, 26);
    }
}
