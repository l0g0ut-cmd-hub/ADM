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
        public float minDistance = 0.35f;
        public float maxDistance = 4f;
        public float yaw = 25f;
        public float pitch = 20f;
        public float minPitch = -10f;
        public float maxPitch = 85f;
        public float rotateSpeed = 0.25f;
        public float panSpeed = 0.0015f;
        public float zoomSpeed = 0.0025f;

        Vector3 _pan;
        float _prevPinch = -1f;
        Vector2 _prevMid;
        Vector3 _prevMouse;

        void Awake()
        {
            _prevMouse = Input.mousePosition;
        }

        void LateUpdate()
        {
            if (Input.touchCount > 0) HandleTouch(); else { _prevPinch = -1f; HandleMouse(); }
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            distance = Mathf.Clamp(distance, minDistance, maxDistance);
            Apply();
        }

        public void Apply()
        {
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            var pivot = (target != null ? target.position : Vector3.zero) + targetOffset + _pan;
            transform.SetPositionAndRotation(pivot - rot * Vector3.forward * distance, rot);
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
                if (t.phase == TouchPhase.Moved)
                {
                    yaw += t.deltaPosition.x * rotateSpeed;
                    pitch -= t.deltaPosition.y * rotateSpeed;
                }
                return;
            }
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

        void Pan(Vector2 screenDelta)
        {
            _pan -= (transform.right * screenDelta.x + transform.up * screenDelta.y) * panSpeed * distance;
            _pan = Vector3.ClampMagnitude(_pan, 1.5f);
        }

        public void ResetView()
        {
            _pan = Vector3.zero;
            distance = 1.6f; yaw = 25f; pitch = 20f;
        }
    }
}
