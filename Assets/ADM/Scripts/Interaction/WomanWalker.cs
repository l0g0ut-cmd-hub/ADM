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
        public Vector3 waitSpot = new Vector3(3.05f, 0, 0.25f);   // ≥0,5 м от перегородки: руки в стойке отведены и не проходят сквозь стену
        public Vector3 waitFace = new Vector3(3.05f, 0, -1.0f);
        public Vector3[] path => new[] { waitSpot };
        public Vector3[] toSafe = { new Vector3(3.0f, 0, -1.2f), new Vector3(2.5f, 0, -1.5f), new Vector3(1.2f, 0, -1.3f), new Vector3(0.75f, 0, -0.45f), new Vector3(0.62f, 0, 0.02f) };
        public Vector3[] toOffice = { new Vector3(0.9f, 0, -0.6f), new Vector3(1.4f, 0, -1.35f), new Vector3(2.5f, 0, -1.5f), new Vector3(3.0f, 0, -1.2f), new Vector3(3.05f, 0, 0.25f) };
        public Vector3 faceTarget = new Vector3(0f, 0, 0.6f); // центр АДМ

        // Расхождение фигур (кассир и инкассатор): идущий останавливается, если впереди ближе personalSpace другая
        // фигура, которая стоит или имеет больший приоритет (инкассатор — 1, кассир — 0: кассир уступает).
        public int priority = 0;
        public float personalSpace = 0.8f;
        public static readonly System.Collections.Generic.List<WomanWalker> All = new System.Collections.Generic.List<WomanWalker>();
        public bool Moving { get; private set; }
        public bool Yielding { get; private set; }
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        bool BlockedAhead(Vector3 dir)
        {
            foreach (var o in All)
            {
                if (o == null || o == this || !o.isActiveAndEnabled) continue;
                var d = o.transform.position - transform.position; d.y = 0;
                float dist = d.magnitude;
                if (dist > personalSpace || dist < 1e-3f) continue;
                if (Vector3.Dot(dir, d / dist) < 0.35f) continue;            // не впереди
                if (!o.Moving || o.Yielding || o.priority > priority) return true;
                // впереди идёт в ту же сторону — держим дистанцию, а не наступаем на пятки (даже с приоритетом)
                if (Vector3.Dot(o.transform.forward, dir) > 0.3f) return true;
            }
            return false;
        }

        public enum Mode { Office, Coming, AtSafe, Leaving }
        public Mode State { get; private set; } = Mode.Office;
        public bool AtSafeOrComing => State == Mode.Coming || State == Mode.AtSafe;
        public static WomanWalker Instance { get; private set; }
        Vector3[] _route;
        int _ri;
        float _idleTime = -1f;

        protected virtual void Awake()
        {
            if (GetType() == typeof(WomanWalker)) Instance = this;
            // старт — стоит в соседнем кабинете за стеной
            transform.position = waitSpot;
            var f = waitFace - waitSpot; f.y = 0;
            transform.rotation = Quaternion.LookRotation(f.normalized);
            _needFreeze = true;
        }

        bool _needFreeze, _standing;

        Transform[] _bones;
        Quaternion[] _bindRot;   // повороты костей в позе привязки, в пространстве сетки
        Transform _armL, _foreL, _armR, _foreR;

        /// <summary>Позы привязки всех костей из bindposes сетки (A-поза модели Meshy: прямо, руки в стороны).</summary>
        void CaptureBind()
        {
            if (_bones != null || _smr == null) return;
            var bones = _smr.bones; var bp = _smr.sharedMesh != null ? _smr.sharedMesh.bindposes : null;
            if (bones == null || bp == null || bp.Length != bones.Length) { _bones = new Transform[0]; _bindRot = new Quaternion[0]; return; }
            _bones = bones; _bindRot = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++) _bindRot[i] = bp[i].inverse.rotation;
            foreach (var t in bones)
            {
                if (t == null) continue;
                if (t.name.EndsWith("LeftArm")) _armL = t; else if (t.name.EndsWith("LeftForeArm")) _foreL = t;
                else if (t.name.EndsWith("RightArm")) _armR = t; else if (t.name.EndsWith("RightForeArm")) _foreR = t;
            }
        }

        /// <summary>Спокойная стойка: поза привязки (ноги прямые, корпус ровно), руки опущены вдоль тела.</summary>
        void ApplyStanding()
        {
            CaptureBind();
            var root = _smr.transform.rotation;
            for (int i = 0; i < _bones.Length; i++) if (_bones[i] != null) _bones[i].rotation = root * _bindRot[i];
            LowerArm(_armL, _foreL, -transform.right);
            LowerArm(_armR, _foreR, transform.right);
        }

        void LowerArm(Transform arm, Transform fore, Vector3 outward)
        {
            if (arm == null || fore == null) return;
            var dir = (fore.position - arm.position).normalized;
            var target = (-transform.up + outward * 0.30f + transform.forward * 0.03f).normalized;   // у модели широкие бёдра: при 0.14 кисти уходили в бёдра
            arm.rotation = Quaternion.FromToRotation(dir, target) * arm.rotation;
            // локоть чуть согнут вперёд — естественнее, чем «палкой»
            var hand = fore.childCount > 0 ? fore.GetChild(0) : null;
            if (hand != null)
            {
                var fd = (hand.position - fore.position).normalized;
                var ft = (-transform.up + outward * 0.30f + transform.forward * 0.16f).normalized;
                fore.rotation = Quaternion.FromToRotation(fd, ft) * fore.rotation;
            }
        }

        /// <summary>Кнопка HUD: позвать кассира к сейфу или отпустить обратно.</summary>
        public string Toggle()
        {
            if (AtSafeOrComing) { Go(Mode.Leaving, toOffice); return "Кассир уходит в соседний кабинет"; }
            Go(Mode.Coming, toSafe); return "Кассир идёт к АДМ";
        }

        /// <summary>Мгновенно вернуть на место ожидания (для проверки в редакторе).</summary>
        public void ResetToOffice()
        {
            State = Mode.Office; Moving = Yielding = false;
            transform.position = waitSpot;
            var f = waitFace - waitSpot; f.y = 0;
            if (f.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(f.normalized);
        }

        protected void Go(Mode m, Vector3[] route)
        {
            if (_standing) { StartBlend(); _ramp = 0f; }
            State = m; _route = route; _ri = 0; _standing = false;
            if (_animator != null) { _animator.enabled = true; _animator.speed = animSpeed; }
            // начинаем с ближайшей точки маршрута, чтобы не возвращаться назад
            float best = float.MaxValue;
            for (int i = 0; i < route.Length; i++)
            {
                float d = (route[i] - transform.position).sqrMagnitude;
                if (d < best) { best = d; _ri = i; }
            }
            if (_ri < route.Length - 1 && (route[_ri + 1] - transform.position).sqrMagnitude < (route[_ri + 1] - route[_ri]).sqrMagnitude) _ri++;
        }

        /// <summary>Остановиться и встать: аниматор выключается, позу задаёт ApplyStanding; посадка на пол — сразу.</summary>
        void FreezeStanding()
        {
            if (_smr != null && State != Mode.Office) StartBlend();
            if (_animator != null) _animator.enabled = false;
            _standing = true;
            _settle = 30;
        }
        int _settle;

        // Переход «идёт ↔ стоит»: поза меняется плавно за BlendTime, без рывка
        const float BlendTime = 0.45f;
        Quaternion[] _from; float _blend = 1f, _ramp = 1f;
        void StartBlend()
        {
            CaptureBind(); if (_bones == null || _bones.Length == 0) return;
            if (_from == null) _from = new Quaternion[_bones.Length];
            for (int i = 0; i < _bones.Length; i++) if (_bones[i] != null) _from[i] = _bones[i].localRotation;
            _blend = 0f;
        }
        void ApplyBlend()
        {
            if (_blend >= 1f || _from == null) return;
            _blend = Mathf.Min(1f, _blend + Time.deltaTime / BlendTime);
            float k = _blend * _blend * (3f - 2f * _blend);
            for (int i = 0; i < _bones.Length; i++) if (_bones[i] != null) _bones[i].localRotation = Quaternion.Slerp(_from[i], _bones[i].localRotation, k);
            if (_standing) _settle = Mathf.Max(_settle, 4);
        }

        /// <summary>Для проверочных кадров (редактор): сразу встать и опустить на пол.</summary>
        public void PoseStandingNow()
        {
            if (_smr == null) _smr = GetComponentInChildren<SkinnedMeshRenderer>();
            if (_smr == null || transform.childCount == 0) return;
            var an = GetComponentInChildren<Animator>(); if (an != null) an.enabled = false;
            ApplyStanding();
            var mesh = new Mesh();
            for (int it = 0; it < 3; it++)
            {
                _smr.BakeMesh(mesh, true);
                var m = Matrix4x4.TRS(_smr.transform.position, _smr.transform.rotation, Vector3.one);
                float low = float.MaxValue;
                foreach (var v in mesh.vertices) low = Mathf.Min(low, m.MultiplyPoint3x4(v).y);
                transform.GetChild(0).position -= Vector3.up * (low - (transform.position.y + 0.002f));
            }
            DestroyImmediate(mesh);
        }

        int _next = 1;
        Animator _animator;
        // Посадка на пол постоянно: раз в 3 кадра запекается текущая поза и самая низкая точка сетки (опорная нога)
        // опускается на пол; смещение сглаживается. Разовая подгонка по первым кадрам не покрывала весь цикл шага.
        int _frame;
        Mesh _bake;
        SkinnedMeshRenderer _smr;

        // Посадка на пол без запекания сетки каждые 3 кадра (30 тыс. вершин + выделение памяти → просадка FPS, особенно
        // при двух идущих фигурах). Сетка запекается только в стойке (несколько кадров); там же запоминается, на сколько
        // подошва ниже костей стоп. При ходьбе низ = самая низкая кость стопы/носка + эта поправка.
        Transform[] _feet;
        float _footOffset; bool _footOffsetOk;
        readonly System.Collections.Generic.List<Vector3> _vbuf = new System.Collections.Generic.List<Vector3>();

        float FeetLow()
        {
            if (_feet == null)
            {
                var l = new System.Collections.Generic.List<Transform>();
                if (_smr.bones != null)
                    foreach (var b in _smr.bones)
                        if (b != null && (b.name.EndsWith("LeftFoot") || b.name.EndsWith("RightFoot") || b.name.EndsWith("LeftToeBase") || b.name.EndsWith("RightToeBase")))
                            l.Add(b);
                _feet = l.ToArray();
            }
            if (_feet.Length == 0) return float.NaN;
            float low = float.MaxValue;
            foreach (var b in _feet) if (b.position.y < low) low = b.position.y;
            return low;
        }

        float BakedLow()
        {
            if (_bake == null) _bake = new Mesh();
            _smr.BakeMesh(_bake, true);
            var m = Matrix4x4.TRS(_smr.transform.position, _smr.transform.rotation, Vector3.one);
            _bake.GetVertices(_vbuf);
            float low = float.MaxValue;
            for (int i = 0; i < _vbuf.Count; i++) { float y = m.MultiplyPoint3x4(_vbuf[i]).y; if (y < low) low = y; }
            return low;
        }

        void LateUpdate()
        {
            if (_smr == null) { _smr = GetComponentInChildren<SkinnedMeshRenderer>(); if (_smr == null || transform.childCount == 0) return; }
            // стоя — ноги прямые (поза привязки) поверх кадра походки; посадка на пол ниже учитывает эту позу
            if (_standing) ApplyStanding();
            ApplyBlend();
            bool settle = _standing && _settle > 0;
            float low;
            if (settle)
            {
                _settle--;
                low = BakedLow();
                float fl = FeetLow();
                if (!float.IsNaN(fl) && !_footOffsetOk) { _footOffset = low - fl; _footOffsetOk = true; }
            }
            else
            {
                if (_standing) return;                       // стоит — поза не меняется
                float fl = FeetLow();
                if (float.IsNaN(fl) || !_footOffsetOk) { if (++_frame % 3 != 0) return; low = BakedLow(); }
                else low = fl + _footOffset;
            }
            float err = low - (transform.position.y + 0.002f);
            if (!settle && Mathf.Abs(err) > 0.3f) return;
            float step = settle ? err : Mathf.Clamp(err, -0.01f, 0.01f);
            transform.GetChild(0).position -= Vector3.up * step;
            if (settle && Mathf.Abs(err) < 0.0005f) _settle = 0;   // сел точно — дальше не запекаем
        }

        void OnDestroy() { if (_bake != null) Destroy(_bake); }

        void Update() => Step(Time.deltaTime);

        /// <summary>Шаг поведения на dt секунд (Update; проверка в редакторе зовёт напрямую).</summary>
        public virtual void Step(float dt)
        {
            Moving = false;
            if (_animator == null) { _animator = GetComponentInChildren<Animator>(); if (_animator != null) _animator.speed = animSpeed; }
            if (_needFreeze && _animator != null && _smr != null) { _needFreeze = false; FreezeStanding(); }
            if (State == Mode.Office) return; // ждёт за стеной, не ходит
            if (State == Mode.AtSafe)
            {
                var f = faceTarget - transform.position; f.y = 0;
                if (f.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(f), turnSpeed * dt);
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
                    State = Mode.AtSafe;   // лицом к АДМ поворачивается уже стоя (ветка AtSafe), без скачка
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
            // впереди другая фигура — стоим на месте (походка на паузе), пока путь не освободится
            if (BlockedAhead(to.normalized))
            {
                if (!Yielding && _animator != null) _animator.speed = 0f;
                Yielding = true; return;
            }
            if (Yielding && _animator != null) _animator.speed = animSpeed;
            Yielding = false; Moving = true;
            var want = Quaternion.LookRotation(to.normalized);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * dt);
            // на развороте шаг короче — меньше «скольжения»
            float align = Mathf.Clamp01(Vector3.Dot(transform.forward, to.normalized));
            // разгон с места и торможение у цели; шаг замедляется вместе с движением
            _ramp = Mathf.MoveTowards(_ramp, 1f, dt / 0.5f);
            float left = _ri == _route.Length - 1 ? to.magnitude : 1f, k = Mathf.Min(Mathf.Lerp(0.3f, 1f, _ramp), Mathf.Clamp(left / 0.3f, 0.4f, 1f));
            if (_animator != null) _animator.speed = animSpeed * k;
            transform.position = pos + transform.forward * moveSpeed * k * Mathf.Lerp(0.35f, 1f, align) * dt;
        }
    }
}
