using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Кассир. Ждёт в соседнем кабинете за стеной (из комнаты с АДМ её не видно), стоит спокойно. По кнопке
    /// «Вызвать кассира» идёт через проём к АДМ и встаёт справа от сейфа; «Кассир уходит» — возвращается за стену.
    /// Походка — клип модели Meshy «Walking_Woman» (на месте), перемещение и повороты — здесь. Поза стоя: кадр походки
    /// со сведёнными ступнями, а ноги выпрямлены в позу привязки скелета (bind pose) — без «шага».
    /// </summary>
    public class WomanWalker : MonoBehaviour
    {
        public string clipName = "Walking_Woman";
        public float animSpeed = 0.65f;     // заметно медленнее исходной походки
        public float moveSpeed = 0.6f;      // м/с при animSpeed 0.65 (шаг без скольжения)
        public float turnSpeed = 140f;      // °/с
        // Петля через обе комнаты: вдоль окна → перед АДМ на безопасном расстоянии (зона открывания двери сейфа ≈0.5 м) →
        // дверной проём (x 2.5, z −1.5) → соседний кабинет → обратно. Мебель, кабели за АДМ и растения обходятся.
        // Обычно кассир ходит по соседнему кабинету. По кнопке «Вызвать кассира» идёт через проём к АДМ и встаёт справа
        // от сейфа (дверь сейфа на левых петлях открывается влево — справа она не мешает); «Кассир уходит» — обратно.
        // место ожидания: соседний кабинет, за глухой частью перегородки (x 2.5, z > −0.7) — из проёма не видно
        public Vector3 waitSpot = new Vector3(2.85f, 0, 0.25f);
        public Vector3 waitFace = new Vector3(2.85f, 0, -1.0f);
        public Vector3[] path => new[] { waitSpot };
        public Vector3[] toSafe = { new Vector3(3.0f, 0, -1.2f), new Vector3(2.5f, 0, -1.5f), new Vector3(1.2f, 0, -1.3f), new Vector3(0.75f, 0, -0.45f), new Vector3(0.62f, 0, 0.02f) };
        public Vector3[] toOffice = { new Vector3(0.9f, 0, -0.6f), new Vector3(1.4f, 0, -1.35f), new Vector3(2.5f, 0, -1.5f), new Vector3(3.0f, 0, -1.2f), new Vector3(2.85f, 0, 0.25f) };
        public Vector3 faceTarget = new Vector3(0f, 0, 0.6f); // центр АДМ

        public enum Mode { Office, Coming, AtSafe, Leaving }
        public Mode State { get; private set; } = Mode.Office;
        public bool AtSafeOrComing => State == Mode.Coming || State == Mode.AtSafe;
        public static WomanWalker Instance { get; private set; }
        Vector3[] _route;
        int _ri;
        float _idleTime = -1f;

        void Awake()
        {
            Instance = this;
            // старт — стоит в соседнем кабинете за стеной
            transform.position = waitSpot;
            var f = waitFace - waitSpot; f.y = 0;
            transform.rotation = Quaternion.LookRotation(f.normalized);
            _needFreeze = true;
        }

        bool _needFreeze, _standing;
        Transform[] _legBones;
        Quaternion[] _legRest;

        /// <summary>Ноги (бедро, голень, стопа, носок) — локальные повороты позы привязки из bindposes сетки.</summary>
        void CaptureLegRest()
        {
            if (_legBones != null || _smr == null) return;
            var bones = _smr.bones; var bp = _smr.sharedMesh != null ? _smr.sharedMesh.bindposes : null;
            if (bones == null || bp == null || bp.Length != bones.Length) { _legBones = new Transform[0]; _legRest = new Quaternion[0]; return; }
            var list = new System.Collections.Generic.List<Transform>(); var rest = new System.Collections.Generic.List<Quaternion>();
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i];
                if (b == null) continue;
                string n = b.name;
                if (!(n.EndsWith("UpLeg") || n.EndsWith("Leg") || n.EndsWith("Foot") || n.EndsWith("ToeBase"))) continue;
                int pi = System.Array.IndexOf(bones, b.parent);
                if (pi < 0) continue;
                var parentBind = bp[pi].inverse; var childBind = bp[i].inverse;
                var local = parentBind.inverse * childBind;
                list.Add(b); rest.Add(local.rotation);
            }
            _legBones = list.ToArray(); _legRest = rest.ToArray();
        }

        /// <summary>Кнопка HUD: позвать кассира к сейфу или отпустить обратно.</summary>
        public string Toggle()
        {
            if (AtSafeOrComing) { Go(Mode.Leaving, toOffice); return "Кассир уходит в соседний кабинет"; }
            Go(Mode.Coming, toSafe); return "Кассир идёт к АДМ";
        }

        void Go(Mode m, Vector3[] route)
        {
            State = m; _route = route; _ri = 0; _standing = false;
            if (_animator != null) _animator.speed = animSpeed;
            // начинаем с ближайшей точки маршрута, чтобы не возвращаться назад
            float best = float.MaxValue;
            for (int i = 0; i < route.Length; i++)
            {
                float d = (route[i] - transform.position).sqrMagnitude;
                if (d < best) { best = d; _ri = i; }
            }
            if (_ri < route.Length - 1 && (route[_ri + 1] - transform.position).sqrMagnitude < (route[_ri + 1] - route[_ri]).sqrMagnitude) _ri++;
        }

        /// <summary>Поза стоя: из кадров походки выбирается тот, где ступни ближе всего друг к другу.</summary>
        void FreezeStanding()
        {
            if (_animator == null) return;
            if (_idleTime < 0f && _smr != null)
            {
                var hash = _animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
                var mesh = new Mesh();
                float bestSpread = float.MaxValue;
                for (int k = 0; k < 24; k++)
                {
                    float t = k / 24f;
                    _animator.Play(hash, 0, t); _animator.Update(0f);
                    _smr.BakeMesh(mesh, true);
                    var v = mesh.vertices;
                    var m = Matrix4x4.TRS(_smr.transform.position, _smr.transform.rotation, Vector3.one);
                    float low = float.MaxValue;
                    for (int i = 0; i < v.Length; i += 3) low = Mathf.Min(low, m.MultiplyPoint3x4(v[i]).y);
                    float mn = float.MaxValue, mx = float.MinValue;
                    for (int i = 0; i < v.Length; i += 3)
                    {
                        var p = m.MultiplyPoint3x4(v[i]);
                        if (p.y > low + 0.12f) continue;
                        float f = Vector3.Dot(p - transform.position, transform.forward);
                        mn = Mathf.Min(mn, f); mx = Mathf.Max(mx, f);
                    }
                    if (mx - mn < bestSpread) { bestSpread = mx - mn; _idleTime = t; }
                }
                Destroy(mesh);
            }
            var h = _animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
            _animator.Play(h, 0, Mathf.Max(0f, _idleTime));
            _animator.Update(0f);
            _animator.speed = 0f;
            _standing = true;
        }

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
            // стоя — ноги прямые (поза привязки) поверх кадра походки; посадка на пол ниже учитывает эту позу
            if (_standing)
            {
                CaptureLegRest();
                for (int i = 0; i < _legBones.Length; i++) _legBones[i].localRotation = _legRest[i];
            }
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
            if (_animator == null) { _animator = GetComponentInChildren<Animator>(); if (_animator != null) _animator.speed = animSpeed; }
            if (_needFreeze && _animator != null && _smr != null) { _needFreeze = false; FreezeStanding(); }
            if (State == Mode.Office) return; // ждёт за стеной, не ходит
            if (State == Mode.AtSafe)
            {
                var f = faceTarget - transform.position; f.y = 0;
                if (f.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(f), turnSpeed * Time.deltaTime);
                return;
            }
            // клип из glTF может быть без флага «Loop Time» — зацикливаем вручную
            if (_animator != null)
            {
                var st = _animator.GetCurrentAnimatorStateInfo(0);
                if (st.normalizedTime >= 1f) _animator.Play(st.fullPathHash, 0, st.normalizedTime % 1f);
            }
            bool routed = State == Mode.Coming || State == Mode.Leaving;
            if (!routed) return;
            var target = _route[_ri];
            var pos = transform.position;
            var to = target - pos; to.y = 0;
            if (to.magnitude < 0.08f)
            {
                if (++_ri < _route.Length) return;
                if (State == Mode.Coming)
                {
                    State = Mode.AtSafe;
                    var f = faceTarget - transform.position; f.y = 0;
                    transform.rotation = Quaternion.LookRotation(f.normalized);
                    FreezeStanding();
                }
                else
                {
                    State = Mode.Office; _next = 0;
                    var f = waitFace - transform.position; f.y = 0;
                    transform.rotation = Quaternion.LookRotation(f.normalized);
                    FreezeStanding();
                }
                return;
            }
            var want = Quaternion.LookRotation(to.normalized);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * Time.deltaTime);
            // на развороте шаг короче — меньше «скольжения»
            float align = Mathf.Clamp01(Vector3.Dot(transform.forward, to.normalized));
            transform.position = pos + transform.forward * moveSpeed * Mathf.Lerp(0.35f, 1f, align) * Time.deltaTime;
        }
    }
}
