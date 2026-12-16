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
        public float animSpeed = 0.8f;      // медленнее исходной походки
        public float moveSpeed = 0.75f;     // м/с при animSpeed 0.8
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
        // посадка на пол: у скелетной модели габариты считаются по A-позе, поэтому подошвы «висели». Первые кадры
        // ходьбы запекается поза и ищется самая низкая точка сетки — модель опускается ровно до пола.
        int _groundFrame;
        float _lowest = float.MaxValue;
        Mesh _bake;

        void Start()
        {
            transform.position = path[0];
            transform.rotation = Quaternion.LookRotation(path[1] - path[0]);
            _animator = GetComponentInChildren<Animator>();
            if (_animator != null) { _animator.speed = animSpeed; return; }
            var anim = GetComponentInChildren<Animation>();
            if (anim == null) return;
            AnimationClip clip = null;
            foreach (AnimationState st in anim)
                if (clip == null || st.clip.name.Contains(clipName)) clip = st.clip;
            if (clip == null) return;
            anim.wrapMode = WrapMode.Loop;
            anim[clip.name].wrapMode = WrapMode.Loop;
            anim[clip.name].speed = animSpeed;
            anim.Play(clip.name);
        }

        void LateUpdate()
        {
            if (_groundFrame > 45) return;
            _groundFrame++;
            var smr = GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr == null || _groundFrame < 3) return;
            if (_bake == null) _bake = new Mesh();
            smr.BakeMesh(_bake, true);
            var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            foreach (var v in _bake.vertices) { float y = m.MultiplyPoint3x4(v).y - transform.position.y; if (y < _lowest) _lowest = y; }
            if (_groundFrame == 45 && transform.childCount > 0 && Mathf.Abs(_lowest) < 0.5f)
            {
                transform.GetChild(0).position -= Vector3.up * _lowest;
                Destroy(_bake);
            }
        }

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
