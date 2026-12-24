using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Экземпляр реального узла в сцене: ящик, дверь, датчик, плата, валидатор…
    /// Хранит физическое состояние и проверяет доступ, питание и порядок работ.
    /// Логику машины (коды, экран) ведёт AdmMachine.
    /// </summary>
    public class AdmComponent : MonoBehaviour
    {
        public ComponentDefinition definition;

        [Header("Визуал")]
        public MotionKind motion = MotionKind.None;
        [Tooltip("Hinge: локальная ось шарнира. Slide: локальное направление выдвижения")]
        public Vector3 axis = Vector3.up;
        [Tooltip("Hinge: угол открытия, °. Slide: ход, м")]
        public float amount = 100f;
        [Tooltip("Смещение (локальное) при снятии узла")]
        public Vector3 removedOffset = new Vector3(0f, 0.25f, 0f);
        /// <summary>Сначала вынуть по горизонтали и только потом опустить (мешок — через порог сейфа на пол); обратно — сперва поднять.</summary>
        public bool dropAtEnd;
        public float animSpeed = 6f;
        [Header("Промежуточный упор")]
        [Tooltip("Slide: узел-лапка, который держит выдвижную зону на первом упоре. Лапку подняли — зона выходит на полный ход")]
        public AdmComponent stopRelease;
        public float stopAmount;
        bool _pastStop;
        /// <summary>Ход выдвижения сейчас: до первого упора или полный (лапку поднимали, пока зона открыта).</summary>
        float Travel
        {
            get
            {
                if (stopRelease == null) return amount;
                if (!IsOpen) _pastStop = false; else if (stopRelease.IsOpen) _pastStop = true;
                return _pastStop ? amount : stopAmount;
            }
        }

        public bool Installed { get; private set; } = true;
        public bool IsOpen { get; private set; }
        public bool IsLocked { get; private set; }
        public ComponentCondition Condition { get; private set; } = ComponentCondition.Ok;

        public string Id => definition != null ? definition.id : name;
        public string DisplayName => definition != null && !string.IsNullOrEmpty(definition.displayName) ? definition.displayName : name;
        public AdmSensor Sensor { get; private set; }

        AdmMachine _machine;
        Vector3 _homePos;
        Quaternion _homeRot;
        bool _inited;

        void Awake() => Init();

        public void Init()
        {
            if (_inited) return;
            _inited = true;
            _homePos = transform.localPosition;
            _homeRot = transform.localRotation;
            Sensor = GetComponent<AdmSensor>();
            ResetToDefault();
        }

        public void Bind(AdmMachine machine) => _machine = machine;

        /// <summary>Исправное штатное состояние: всё установлено, закрыто, заперто.</summary>
        public void ResetToDefault()
        {
            Installed = true;
            IsOpen = false;
            IsLocked = definition != null && definition.lockable;
            Condition = ComponentCondition.Ok;
            if (Sensor != null) Sensor.ClearFault();
        }

        public void SetCondition(ComponentCondition c) => Condition = c;
        public void ForceInstalled(bool v) => Installed = v;
        public void ForceOpen(bool v) { IsOpen = v; if (v) IsLocked = false; }
        public void ForceLocked(bool v) => IsLocked = v;

        /// <summary>Действия, которые имеет смысл показать для узла.</summary>
        public List<ActionType> AvailableActions()
        {
            var list = new List<ActionType> { ActionType.Inspect };
            var d = definition;
            if (d == null) return list;
            if (d.lockable) list.Add(IsLocked ? ActionType.Unlock : ActionType.Lock);
            if (d.openable) list.Add(IsOpen ? ActionType.Close : ActionType.Open);
            if (d.removable) list.Add(Installed ? ActionType.Remove : ActionType.Install);
            if (d.measurable) list.Add(ActionType.Measure);
            if (d.adjustable) list.Add(ActionType.Adjust);
            if (d.cleanable) list.Add(ActionType.Clean);
            if (d.replaceable) list.Add(ActionType.Replace);
            if (_machine != null) list.AddRange(_machine.ExtraActions(this));
            return list;
        }

        /// <summary>Выполнить действие. Вызывается только через AdmMachine.Perform.</summary>
        internal ActionResult Apply(ActionType a)
        {
            var d = definition;
            if (a == ActionType.Inspect) return ActionResult.Ok(InspectText());

            var sys = _machine.HandleSystemAction(this, a);
            if (sys.HasValue) return sys.Value;
            if (d == null) return ActionResult.Fail("Узел не описан");

            var access = CheckAccess();
            if (!access.Success) return access;
            var blocker = _machine.Blocker(this, a);
            if (blocker != null) return ActionResult.Fail(blocker);

            bool powerWork = a == ActionType.Remove || a == ActionType.Install || a == ActionType.Replace
                             || a == ActionType.Connect || a == ActionType.Disconnect || a == ActionType.Adjust;
            if (powerWork && d.requiresPowerOff && _machine.Powered)
                return ActionResult.Unsafe($"«{DisplayName}»: работы только при выключенной АДМ");

            switch (a)
            {
                case ActionType.Unlock:
                    if (!d.lockable) return ActionResult.Fail("Нет замка");
                    if (!IsLocked) return ActionResult.Fail("Уже не заперто");
                    if (d.requiresCollector && !_machine.CollectorPresent)
                        return ActionResult.Fail("Замок сейфа открывает инкассатор кодом. Вызовите инкассатора");
                    IsLocked = false; return ActionResult.Ok("Отперто");

                case ActionType.Lock:
                    if (!d.lockable) return ActionResult.Fail("Нет замка");
                    if (IsLocked) return ActionResult.Fail("Уже заперто");
                    if (IsOpen)
                    {
                        // Замок сейфа закрывается поворотом рукоятки против часовой без кода (руководство PS 310/E31, п. 3.2):
                        // при ОТКРЫТОЙ двери ригели просто выдвигаются — типовая ошибка инженера, дверь уже не закрыть.
                        if (Id != AdmMachine.SafeDoorId) return ActionResult.Fail("Сначала закройте");
                        IsLocked = true;
                        return ActionResult.Ok("Рукоятка повёрнута против часовой при ОТКРЫТОЙ двери: ригели выдвинуты! Дверь не закроется. Убрать ригели можно только вводом кода замка — вызывайте инкассаторов");
                    }
                    IsLocked = true; return ActionResult.Ok("Заперто");

                case ActionType.Open:
                    if (!d.openable) return ActionResult.Fail("Не открывается");
                    if (IsLocked) return ActionResult.Fail("Заперто");
                    if (IsOpen) return ActionResult.Fail("Уже открыто");
                    IsOpen = true; return ActionResult.Ok(motion == MotionKind.Slide ? "Выдвинуто" : "Открыто");

                case ActionType.Close:
                    if (!d.openable) return ActionResult.Fail("Не закрывается");
                    if (!IsOpen) return ActionResult.Fail("Уже закрыто");
                    if (IsLocked && Id == AdmMachine.SafeDoorId)
                        return ActionResult.Fail("Дверь не закрывается: ригели выдвинуты и упираются в раму. Нужен код замка (инкассатор)");
                    IsOpen = false; if (stopRelease != null) stopRelease.ForceOpen(false);   // зона вошла — лапка легла на место
                    return ActionResult.Ok(motion == MotionKind.Slide ? "Задвинуто" : "Закрыто");

                case ActionType.Remove:
                    if (!d.removable) return ActionResult.Fail("Не снимается");
                    if (!Installed) return ActionResult.Fail("Уже снят");
                    Installed = false; return ActionResult.Ok("Снят");

                case ActionType.Install:
                    if (!d.removable) return ActionResult.Fail("Не устанавливается");
                    if (Installed) return ActionResult.Fail("Уже установлен");
                    Installed = true; return ActionResult.Ok("Установлен");

                case ActionType.Replace:
                {
                    if (!d.replaceable) return ActionResult.Fail("Замена не предусмотрена");
                    if (d.removable && Installed) return ActionResult.Fail("Сначала снимите узел");
                    bool wasFaulty = Condition != ComponentCondition.Ok || (Sensor != null && Sensor.Stuck);
                    Condition = ComponentCondition.Ok;
                    if (Sensor != null) Sensor.ClearFault();
                    _machine.OnReplaced(this);
                    AdmEvents.RaisePartReplaced(this, wasFaulty);
                    if (d.requiresPowerOn && !_machine.Powered)
                        return ActionResult.DoneUnsafe("Заменено НА ОБЕСТОЧЕННОЙ плате — запрещено: потеря резервной памяти");
                    var pn = string.IsNullOrEmpty(d.partNumber) ? "" : $" ({d.partNumber})";
                    return ActionResult.Ok($"Заменён на исправный из ЗИП{pn}");
                }

                case ActionType.Adjust:
                    if (!d.adjustable) return ActionResult.Fail("Регулировка не предусмотрена");
                    _machine.OnRepaired(this);
                    if (Condition == ComponentCondition.Misaligned) { Condition = ComponentCondition.Ok; if (Sensor != null) Sensor.ClearFault(); return ActionResult.Ok("Отрегулировано"); }
                    return ActionResult.Ok("Положение в норме, регулировка не требовалась");

                case ActionType.Clean:
                    if (!d.cleanable) return ActionResult.Fail("Чистка не предусмотрена");
                    _machine.OnRepaired(this);
                    if (Condition == ComponentCondition.Dirty) { Condition = ComponentCondition.Ok; return ActionResult.Ok("Очищено"); }
                    return ActionResult.Ok("Загрязнений нет");

                case ActionType.ClearJam:
                    if (Id == "bag" || Id == "bag_shutter")
                    {   // в самом мешке замятия не устраняют: его расправляют, а затвор доводят до упора
                        bool bag = Id == "bag", was = Condition == ComponentCondition.Jammed;
                        if (was) { Condition = ComponentCondition.Ok; _machine.OnRepaired(this); }
                        return ActionResult.Ok(bag ? (was ? "Ткань мешка расправлена, шторка открыта полностью" : "Мешок и так расправлен")
                                                   : (was ? "Затвор доведён до упора, ходит свободно" : "Затвор и так стоит до упора"));
                    }
                    if (Condition == ComponentCondition.Jammed) { Condition = ComponentCondition.Ok; _machine.OnRepaired(this); return ActionResult.Ok("Замятие устранено, банкноты извлечены"); }
                    return ActionResult.Fail("Замятия здесь нет");

                case ActionType.Measure:
                case ActionType.Ring:
                    return ActionResult.Ok(_machine.Measure(this, a));

                case ActionType.Connect:
                case ActionType.Disconnect:
                    return _machine.HandleLines(this, a);
            }
            return ActionResult.Fail("Действие недоступно");
        }

        ActionResult CheckAccess()
        {
            var d = definition;
            if (d.requiresCollector && !_machine.CollectorPresent && Id != "safe_door")
                return ActionResult.Fail("Нужен доступ к сейфу: вызовите инкассатора");
            foreach (var id in d.requiresOpen)
            {
                var c = _machine.Get(id);
                if (c != null && !c.IsOpen) return ActionResult.Fail($"Нет доступа: откройте «{c.DisplayName}»");
            }
            foreach (var id in d.requiresRemoved)
            {
                var c = _machine.Get(id);
                if (c != null && c.Installed) return ActionResult.Fail($"Нет доступа: снимите «{c.DisplayName}»");
            }
            return ActionResult.Ok();
        }

        string InspectText()
        {
            var s = DisplayName;
            if (definition != null && !string.IsNullOrEmpty(definition.partNumber)) s += $"  [{definition.partNumber}]";
            s += "\n";
            var d = definition;
            if (d != null && d.removable) s += Installed ? "установлен; " : "снят; ";
            if (d != null && d.openable) s += IsOpen ? (motion == MotionKind.Slide ? "выдвинут; " : "открыт; ") : "закрыт; ";
            if (d != null && d.lockable) s += IsLocked ? "заперт; " : "не заперт; ";
            s += VisualHint();
            if (d != null && !string.IsNullOrEmpty(d.description)) s += "\n" + d.description;
            return s;
        }

        /// <summary>Что видно глазами. Скрытые неисправности (датчик, кабель) осмотром не находятся.</summary>
        string VisualHint()
        {
            switch (Condition)
            {
                case ComponentCondition.Jammed: return Id == "bag" ? "ткань не расправлена" : Id == "bag_shutter" ? "затвор задвинут наполовину" : "видна замятая банкнота";
                case ComponentCondition.Dirty: return "заметно загрязнение";
                case ComponentCondition.Damaged: return Sensor != null ? "внешних повреждений не видно" : "есть признаки повреждения";
                case ComponentCondition.Misaligned: return Sensor != null ? "внешних повреждений не видно" : "положение нарушено";
            }
            return "внешних повреждений не видно";
        }

        void Update()
        {
            if (!_inited) return;
            var rot = _homeRot;
            var pos = _homePos;
            if (IsOpen && motion == MotionKind.Hinge) rot = _homeRot * Quaternion.AngleAxis(amount, axis);
            if (IsOpen && motion == MotionKind.Slide) pos += axis.normalized * Travel;
            if (!Installed) pos += removedOffset;
            if (dropAtEnd && removedOffset.y < 0f)
            {
                var cur = transform.localPosition; float full = new Vector2(removedOffset.x, removedOffset.z).magnitude;
                float left = new Vector2(pos.x - cur.x, pos.z - cur.z).magnitude;
                if (!Installed && left > 0.12f * full) pos.y = _homePos.y + removedOffset.y * 0.2f;
                else if (Installed && left > 0.5f * full && cur.y < _homePos.y + removedOffset.y * 0.25f) { pos.x = cur.x; pos.z = cur.z; }
            }
            if ((transform.localPosition - pos).sqrMagnitude > 1e-7f || Quaternion.Angle(transform.localRotation, rot) > 0.05f) FramePace.Wake();
            float t = 1f - Mathf.Exp(-animSpeed * Time.deltaTime);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, rot, t);
            transform.localPosition = Vector3.Lerp(transform.localPosition, pos, t);
            if (stopRelease == null) return;
            if (!IsOpen) _pastStop = false;
            // лапку держат рукой, только пока зона проходит упор; дальше она падает под своим весом (заказчик, 23.12)
            if (stopRelease.IsOpen && (!IsOpen || _pastStop && (transform.localPosition - pos).magnitude < 0.006f)) stopRelease.ForceOpen(false);
        }

        /// <summary>Мгновенно поставить в текущую позу (для кадров в CI).</summary>
        public void SnapPose()
        {
            TargetPose(out var pos, out var rot);
            transform.localRotation = rot; transform.localPosition = pos;
        }

        /// <summary>Поза, к которой узел идёт сейчас: открыт, снят или на месте.</summary>
        public void TargetPose(out Vector3 pos, out Quaternion rot)
        {
            rot = _homeRot; pos = _homePos;
            if (IsOpen && motion == MotionKind.Hinge) rot = _homeRot * Quaternion.AngleAxis(amount, axis);
            if (IsOpen && motion == MotionKind.Slide) pos += axis.normalized * Travel;
            if (!Installed) pos += removedOffset;
        }

        public static string ConditionRu(ComponentCondition c)
        {
            switch (c)
            {
                case ComponentCondition.Ok: return "исправен";
                case ComponentCondition.Dirty: return "загрязнён";
                case ComponentCondition.Jammed: return "замятие";
                case ComponentCondition.Damaged: return "неисправен";
                case ComponentCondition.Misaligned: return "не отрегулирован";
            }
            return c.ToString();
        }
    }
}
