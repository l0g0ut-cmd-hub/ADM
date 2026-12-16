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
        public Vector3[] path =
        {
            new Vector3(-1.95f, 0, -1.85f), new Vector3(-1.95f, 0, -0.15f),
            new Vector3(-1.35f, 0, -0.15f), new Vector3(-1.35f, 0, -1.85f),
        };
        int _next = 1;
        Animator _animator;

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
