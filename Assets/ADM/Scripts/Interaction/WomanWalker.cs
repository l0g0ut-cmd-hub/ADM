using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Фигура в комнате: медленно ходит по петле вдоль окна (не перекрывает обзор АДМ). Анимация из модели Meshy
    /// («Walking_Woman», на месте) зациклена; перемещение и повороты — здесь, скорость подогнана под темп шага.
    /// </summary>
    public class WomanWalker : MonoBehaviour
    {
        public string clipName = "Walking_Woman";
        public float animSpeed = 0.65f;     // заметно медленнее исходной походки
        public float moveSpeed = 0.6f;      // м/с при animSpeed 0.65 (шаг без скольжения)
        public float turnSpeed = 140f;      // °/с
        // Петля через обе комнаты: вдоль окна → перед АДМ на безопасном расстоянии (зона открывания двери сейфа ≈0.5 м) →
        // дверной проём (x 2.5, z −1.5) → соседний кабинет → обратно. Мебель, кабели за АДМ и растения обходятся.
        public Vector3[] path =
        {
            new Vector3(-1.9f, 0, -0.5f), new Vector3(-1.9f, 0, -2.4f), new Vector3(1.5f, 0, -2.0f), new Vector3(2.5f, 0, -1.5f),
            new Vector3(4.2f, 0, -1.2f), new Vector3(6.1f, 0, -1.7f), new Vector3(6.0f, 0, -2.45f), new Vector3(4.0f, 0, -2.6f),
            new Vector3(3.1f, 0, -1.6f), new Vector3(2.5f, 0, -1.5f), new Vector3(1.2f, 0, -1.35f), new Vector3(-1.3f, 0, -1.5f),
            new Vector3(-1.3f, 0, -0.5f),
        };
        int _next = 1;
        Animator _animator;
        // Посадка на пол постоянно: раз в 3 кадра запекается текущая поза и самая низкая точка сетки (опорная нога)
        // опускается на пол; смещение сглаживается. Разовая подгонка по первым кадрам не покрывала весь цикл шага.
        int _frame;
        Mesh _bake;
        SkinnedMeshRenderer _smr;

        void LateUpdate()
        {
            if (_smr == null) { _smr = GetComponentInChildren<SkinnedMeshRenderer>(); if (_smr == null || transform.childCount == 0) return; }
            if (++_frame % 3 != 0) return;
            if (_bake == null) _bake = new Mesh();
            _smr.BakeMesh(_bake, true);
            var m = Matrix4x4.TRS(_smr.transform.position, _smr.transform.rotation, Vector3.one);
            float low = float.MaxValue;
            var verts = _bake.vertices;
            for (int i = 0; i < verts.Length; i += 2) { float y = m.MultiplyPoint3x4(verts[i]).y; if (y < low) low = y; }
            float err = low - (transform.position.y + 0.002f);
            if (Mathf.Abs(err) > 0.3f) return;
            float step = Mathf.Clamp(err, -0.01f, 0.01f);
            transform.GetChild(0).position -= Vector3.up * step;
        }

        void OnDestroy() { if (_bake != null) Destroy(_bake); }

        void Update()
        {
            // клип из glTF может быть без флага «Loop Time» — зацикливаем вручную
            if (_animator != null)
            {
                var st = _animator.GetCurrentAnimatorStateInfo(0);
                if (st.normalizedTime >= 1f) _animator.Play(st.fullPathHash, 0, st.normalizedTime % 1f);
            }
            var target = path[_next];
            var pos = transform.position;
            var to = target - pos; to.y = 0;
            if (to.magnitude < 0.08f) { _next = (_next + 1) % path.Length; return; }
            var want = Quaternion.LookRotation(to.normalized);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * Time.deltaTime);
            // на развороте шаг короче — меньше «скольжения»
            float align = Mathf.Clamp01(Vector3.Dot(transform.forward, to.normalized));
            transform.position = pos + transform.forward * moveSpeed * Mathf.Lerp(0.35f, 1f, align) * Time.deltaTime;
        }
    }
}
