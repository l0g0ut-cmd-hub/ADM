using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Экземпляр реального узла в сцене. Хранит состояние и проверяет,
    /// допустимо ли действие с учётом доступа, питания и разъёмов.
    /// </summary>
    public class AdmComponent : MonoBehaviour
    {
        public ComponentDefinition definition;

        [Header("Визуал")]
        [Tooltip("Ось шарнира (локальная) для дверей и крышек")]
        public Vector3 hingeAxis = Vector3.up;
        public float openAngle = -100f;
        [Tooltip("Смещение (локальное) при снятии узла")]
        public Vector3 removedOffset = new Vector3(0f, 0f, 0.6f);
        public float animSpeed = 6f;

        public bool Installed { get; private set; } = true;
        public bool IsOpen { get; private set; }
        public bool IsLocked { get; private set; }
        public ComponentCondition Condition { get; private set; } = ComponentCondition.Ok;

        readonly Dictionary<string, bool> _connectors = new Dictionary<string, bool>();
        public IReadOnlyDictionary<string, bool> Connectors => _connectors;

        public string Id => definition != null ? definition.id : name;
        public string DisplayName => definition != null && !string.IsNullOrEmpty(definition.displayName) ? definition.displayName : name;

        AdmMachine _machine;
        Vector3 _homePos;
        Quaternion _homeRot;
        bool _homeCaptured;

        bool _inited;

        void Awake() => Init();

        public void Init()
        {
            if (_inited) return;
            _inited = true;
            CaptureHome();
            ResetToDefault();
        }

        void CaptureHome()
        {
            if (_homeCaptured) return;
            _homePos = transform.localPosition;
            _homeRot = transform.localRotation;
            _homeCaptured = true;
        }

        public void Bind(AdmMachine machine) => _machine = machine;

        /// <summary>Исходное исправное состояние: всё установлено, закрыто и подключено.</summary>
        public void ResetToDefault()
        {
            CaptureHome();
            Installed = true;
            IsOpen = false;
            IsLocked = definition != null && definition.lockable;
            Condition = ComponentCondition.Ok;
            _connectors.Clear();
            if (definition != null)
                foreach (var c in definition.connectors) _connectors[c] = true;
        }

        public bool AllConnected()
        {
            foreach (var kv in _connectors) if (!kv.Value) return false;
            return true;
        }

        public bool AnyConnected()
        {
            foreach (var kv in _connectors) if (kv.Value) return true;
            return false;
        }

        /// <summary>Принудительная установка состояния (для неисправностей).</summary>
        public void ApplySpec(ComponentStateSpec s)
        {
            if (s.setCondition) Condition = s.condition;
            if (s.setInstalled) Installed = s.installed;
            if (s.setOpen) { IsOpen = s.isOpen; if (IsOpen) IsLocked = false; }
            if (s.setConnector && _connectors.ContainsKey(s.connector)) _connectors[s.connector] = s.connectorConnected;
        }

        public bool Matches(ComponentStateSpec s)
        {
            if (s.setCondition && Condition != s.condition) return false;
            if (s.setInstalled && Installed != s.installed) return false;
            if (s.setOpen && IsOpen != s.isOpen) return false;
            if (s.setConnector && (!_connectors.TryGetValue(s.connector, out var v) || v != s.connectorConnected)) return false;
            return true;
        }

        /// <summary>Какие действия имеет смысл показать пользователю для этого узла.</summary>
        public List<ActionType> AvailableActions()
        {
            var list = new List<ActionType> { ActionType.Inspect };
            var d = definition;
            if (d == null) return list;
            if (d.lockable) list.Add(IsLocked ? ActionType.Unlock : ActionType.Lock);
            if (d.openable) list.Add(IsOpen ? ActionType.Close : ActionType.Open);
            if (_connectors.Count > 0) list.Add(AnyConnected() ? ActionType.Disconnect : ActionType.Connect);
            if (d.removable) list.Add(Installed ? ActionType.Remove : ActionType.Install);
            if (d.removable && !Installed) list.Add(ActionType.Replace);
            if (d.cleanable) list.Add(ActionType.Clean);
            bool isSystem = Id == AdmMachine.PowerSwitchId || Id == AdmMachine.ControllerId;
            if (!d.openable && !d.lockable && !isSystem) list.Add(ActionType.ClearJam);
            if (Id == AdmMachine.PowerSwitchId) { list.Add(ActionType.PowerOn); list.Add(ActionType.PowerOff); }
            if (Id == AdmMachine.ControllerId) { list.Add(ActionType.Reset); list.Add(ActionType.Test); }
            return list;
        }

        /// <summary>Выполнить действие. Вызывается только через AdmMachine.Perform.</summary>
        internal ActionResult Apply(ActionType a)
        {
            var d = definition;
            if (a == ActionType.Inspect) return ActionResult.Ok(InspectText());

            // Системные действия
            switch (a)
            {
                case ActionType.PowerOn:
                case ActionType.PowerOff:
                case ActionType.Reset:
                case ActionType.Test:
                    return _machine.HandleSystemAction(this, a);
            }

            if (d == null) return ActionResult.Fail("Узел не описан");

            var access = CheckAccess();
            if (!access.Success) return access;

            switch (a)
            {
                case ActionType.Unlock:
                    if (!d.lockable) return ActionResult.Fail("Нет замка");
                    if (!IsLocked) return ActionResult.Fail("Уже открыт");
                    IsLocked = false; return ActionResult.Ok("Замок открыт");

                case ActionType.Lock:
                    if (!d.lockable) return ActionResult.Fail("Нет замка");
                    if (IsOpen) return ActionResult.Fail("Сначала закройте");
                    if (IsLocked) return ActionResult.Fail("Уже заперт");
                    IsLocked = true; return ActionResult.Ok("Заперто");

                case ActionType.Open:
                    if (!d.openable) return ActionResult.Fail("Не открывается");
                    if (IsLocked) return ActionResult.Fail("Заперто");
                    if (IsOpen) return ActionResult.Fail("Уже открыто");
                    IsOpen = true; return ActionResult.Ok("Открыто");

                case ActionType.Close:
                    if (!d.openable) return ActionResult.Fail("Не закрывается");
                    if (!IsOpen) return ActionResult.Fail("Уже закрыто");
                    IsOpen = false; return ActionResult.Ok("Закрыто");

                case ActionType.Disconnect:
                    if (_connectors.Count == 0) return ActionResult.Fail("Нет разъёмов");
                    if (d.requiresPowerOff && _machine.Powered) return ActionResult.Unsafe("Нельзя отключать под напряжением");
                    foreach (var k in new List<string>(_connectors.Keys)) _connectors[k] = false;
                    return ActionResult.Ok("Разъёмы отключены");

                case ActionType.Connect:
                    if (_connectors.Count == 0) return ActionResult.Fail("Нет разъёмов");
                    if (!Installed) return ActionResult.Fail("Сначала установите узел");
                    if (d.requiresPowerOff && _machine.Powered) return ActionResult.Unsafe("Нельзя подключать под напряжением");
                    foreach (var k in new List<string>(_connectors.Keys)) _connectors[k] = true;
                    return ActionResult.Ok("Разъёмы подключены");

                case ActionType.Remove:
                    if (!d.removable) return ActionResult.Fail("Не снимается");
                    if (!Installed) return ActionResult.Fail("Уже снят");
                    if (d.requiresPowerOff && _machine.Powered) return ActionResult.Unsafe("Снятие под напряжением запрещено");
                    if (AnyConnected()) return ActionResult.Fail("Сначала отключите разъёмы");
                    Installed = false; return ActionResult.Ok("Снят");

                case ActionType.Install:
                    if (!d.removable) return ActionResult.Fail("Не устанавливается");
                    if (Installed) return ActionResult.Fail("Уже установлен");
                    if (d.requiresPowerOff && _machine.Powered) return ActionResult.Unsafe("Установка под напряжением запрещена");
                    Installed = true; return ActionResult.Ok("Установлен");

                case ActionType.Replace:
                    if (!d.removable) return ActionResult.Fail("Не заменяется");
                    if (Installed) return ActionResult.Fail("Сначала снимите узел");
                    Condition = ComponentCondition.Ok; return ActionResult.Ok("Заменён на исправный");

                case ActionType.Clean:
                    if (!d.cleanable) return ActionResult.Fail("Чистка не предусмотрена");
                    if (Condition == ComponentCondition.Dirty) { Condition = ComponentCondition.Ok; return ActionResult.Ok("Очищено"); }
                    return ActionResult.Ok("Загрязнений нет");

                case ActionType.ClearJam:
                    if (Condition == ComponentCondition.Jammed) { Condition = ComponentCondition.Ok; return ActionResult.Ok("Замятие устранено"); }
                    return ActionResult.Fail("Замятия нет");
            }
            return ActionResult.Fail("Действие недоступно");
        }

        ActionResult CheckAccess()
        {
            var d = definition;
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
            var s = $"{DisplayName}\nСостояние: {ConditionRu(Condition)}";
            if (definition != null && (definition.removable)) s += Installed ? ", установлен" : ", снят";
            if (definition != null && definition.openable) s += IsOpen ? ", открыт" : ", закрыт";
            if (definition != null && definition.lockable) s += IsLocked ? ", заперт" : "";
            if (_connectors.Count > 0) s += AllConnected() ? ", разъёмы подключены" : ", разъёмы отключены";
            return s;
        }

        public static string ConditionRu(ComponentCondition c)
        {
            switch (c)
            {
                case ComponentCondition.Ok: return "исправен";
                case ComponentCondition.Dirty: return "загрязнён";
                case ComponentCondition.Jammed: return "замятие";
                case ComponentCondition.Damaged: return "повреждён";
                case ComponentCondition.Misaligned: return "смещён";
            }
            return c.ToString();
        }

        void Update()
        {
            if (!_homeCaptured) return;
            var targetRot = IsOpen ? _homeRot * Quaternion.AngleAxis(openAngle, hingeAxis) : _homeRot;
            var targetPos = Installed ? _homePos : _homePos + removedOffset;
            float t = 1f - Mathf.Exp(-animSpeed * Time.deltaTime);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRot, t);
            transform.localPosition = Vector3.Lerp(transform.localPosition, targetPos, t);
        }
    }
}
