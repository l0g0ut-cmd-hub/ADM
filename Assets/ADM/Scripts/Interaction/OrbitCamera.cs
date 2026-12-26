using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Камера-орбита вокруг машины (классический Input, как в остальных проектах).
    /// ПК: ПКМ — вращение, СКМ — сдвиг, колесо — масштаб.
    /// Тач: один палец — вращение, два пальца — щипок и сдвиг.
    /// </summary>
    public class OrbitCamera : MonoBehaviour
    {
        public Transform target;
        public Vector3 targetOffset = new Vector3(0f, 0.35f, 0f);
        public float distance = 1.6f;
        public float minDistance = 0.12f;
        [Tooltip("Ближе этого к поверхности камера не подъезжает при «проезде» приближением")]
        public float surfaceGap = 0.05f;
        public float maxDistance = 4f;
        public float yaw = 25f;
        public float pitch = 20f;
        public float minPitch = -10f;
        public float maxPitch = 85f;
        public float rotateSpeed = 0.25f;
        public float panSpeed = 0.0015f;
        public float zoomSpeed = 0.0025f;
        [Tooltip("Внутренний объём помещения: камера не выходит за стены, пол и потолок")]
        public Vector3 roomMin = new Vector3(-2.83f, 0.08f, -3.03f);
        public Vector3 roomMax = new Vector3(2.33f, 2.9f, 1.23f);

        Vector3 _pan;
        float _prevPinch = -1f;
        Vector2 _prevMid;
        Vector3 _prevMouse;
        Vector2 _prevTouch;
        int _touchId = -1;

        void Awake()
        {
            _prevMouse = Input.mousePosition;
        }

        void LateUpdate()
        {
            if (MaiApp.IsOpen || ActForm.IsOpen) { _prevPinch = -1f; Apply(); return; }
            if (CameraFocus.Active) { _prevPinch = -1f; return; } // наезд на дисплей — камера стоит // открыт MAI — камера стоит
            if (Input.touchCount > 0) HandleTouch(); else { _prevPinch = -1f; _touchId = -1; HandleMouse(); }
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            if (distance < minDistance) DollyForward((minDistance - distance) * 4f);
            distance = Mathf.Clamp(distance, minDistance, maxDistance);
            Apply();
        }

        public void Apply()
        {
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            var pivot = (target != null ? target.position : Vector3.zero) + targetOffset + _pan;
            pivot = Vector3.Max(roomMin, Vector3.Min(roomMax, pivot));
            // отодвигаем камеру от точки обзора, но не дальше стен помещения
            var back = -(rot * Vector3.forward);
            float t = distance;
            for (int i = 0; i < 3; i++)
            {
                if (back[i] > 1e-4f) t = Mathf.Min(t, (roomMax[i] - pivot[i]) / back[i]);
                else if (back[i] < -1e-4f) t = Mathf.Min(t, (roomMin[i] - pivot[i]) / back[i]);
            }
            t = Mathf.Max(t, 0.05f);
            transform.SetPositionAndRotation(pivot + back * t, rot);
        }

        void HandleMouse()
        {
            var mp = Input.mousePosition;
            Vector2 d = mp - _prevMouse;
            _prevMouse = mp;
            if (Input.GetMouseButton(1)) { yaw += d.x * rotateSpeed; pitch -= d.y * rotateSpeed; }
            if (Input.GetMouseButton(2)) Pan(d);
            float s = Input.mouseScrollDelta.y;
            if (Mathf.Abs(s) > 0.01f) distance *= 1f - Mathf.Sign(s) * 0.1f;
        }

        void HandleTouch()
        {
            if (Input.touchCount == 1)
            {
                _prevPinch = -1f;
                var t = Input.GetTouch(0);
                // сдвиг считаем сами по положению пальца: в браузере Touch.deltaPosition по вертикали приходит с обратным знаком
                Vector2 d = t.position - _prevTouch; bool same = t.fingerId == _touchId && t.phase != TouchPhase.Began;
                _prevTouch = t.position; _touchId = t.fingerId;
                if (same) { yaw += d.x * rotateSpeed; pitch -= d.y * rotateSpeed; }
                return;
            }
            _touchId = -1;
            var p0 = Input.GetTouch(0).position;
            var p1 = Input.GetTouch(1).position;
            float pinch = Vector2.Distance(p0, p1);
            var mid = (p0 + p1) * 0.5f;
            if (_prevPinch > 0f)
            {
                distance -= (pinch - _prevPinch) * zoomSpeed * distance;
                Pan(mid - _prevMid);
            }
            _prevPinch = pinch;
            _prevMid = mid;
        }

        /// <summary>Приближение дальше минимальной дистанции: точка обзора едет вперёд вместе с камерой,
        /// пока перед камерой не останется surfaceGap до поверхности (сейф, дверь, деталь).</summary>
        void DollyForward(float step)
        {
            var fwd = transform.forward;
            float room = step;
            if (Physics.Raycast(transform.position, fwd, out var hit, step + surfaceGap, ~0, QueryTriggerInteraction.Ignore))
                room = Mathf.Max(0f, hit.distance - surfaceGap);
            if (room <= 0f) return;
            _pan += fwd * room;
            _pan = Vector3.ClampMagnitude(_pan, 2.5f);
        }

        void Pan(Vector2 screenDelta)
        {
            _pan -= (transform.right * screenDelta.x + transform.up * screenDelta.y) * panSpeed * Mathf.Max(distance, 0.3f);
            _pan = Vector3.ClampMagnitude(_pan, 2.5f);
        }

        /// <summary>Встать в заданную точку и крутиться вокруг того, что в focus метрах перед камерой.</summary>
        public void SetPose(Vector3 pos, float yw, float pt, float focus)
        {
            yaw = yw; pitch = pt; distance = Mathf.Clamp(focus, minDistance, maxDistance);
            _pan = pos + Quaternion.Euler(pt, yw, 0f) * Vector3.forward * distance - (target != null ? target.position : Vector3.zero) - targetOffset;
        }

        public void ResetView()
        {
            _pan = Vector3.zero;
            distance = 1.6f; yaw = 25f; pitch = 20f;
        }
    }
}
