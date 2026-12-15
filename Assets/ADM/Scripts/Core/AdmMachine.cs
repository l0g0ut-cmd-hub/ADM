using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Виртуальная главная плата ADM MAIN 1.4 (АДМ версии 5) — прошивка тренажёра.
    /// Каждый такт собирает 16-битную маску датчиков (docs/kb/sensors.json) и по ней, режиму и блокировке
    /// вычисляет код состояния АДМ, ошибки И, состояние валидатора и текст экрана (docs/kb/codes.json,
    /// service_menu.json). Все действия пользователя идут через Perform().
    /// </summary>
    public class AdmMachine : MonoBehaviour
    {
        // id узлов сцены, на которые опирается прошивка
        public const string UpsId = "ups", BoardId = "mainboard", CableId = "main_cable", ValidatorId = "validator",
            ServiceDrawerId = "service_drawer", ValidatorDrawerId = "validator_drawer", SafeDoorId = "safe_door",
            KeypadId = "safe_keypad", KronaId = "krona", TerminalId = "terminal", DisplayId = "display_module",
            PsuId = "psu", PedestalId = "pedestal", CarriageId = "carriage";

        public FaultManager faults;
        /// <summary>Клиентское меню панели управления (кнопки ▶ ■ « » и клавиатура).</summary>
        public readonly ClientMenu Menu = new ClientMenu();
        public float bootSeconds = 2f;
        public float servicePendingSeconds = 5f;
        public string firmwareVersion = "33.103.145";
        public string validatorVersion = "97.8.8";

        public FirmwareMode Mode { get; private set; } = FirmwareMode.Off;
        public bool Powered { get; private set; }
        public bool CollectorPresent { get; private set; }
        public int Block { get; private set; }
        public int AutoEnd { get; private set; }
        public int Mask { get; private set; }
        public int LastMask { get; private set; }
        public int StateCode { get; private set; }
        public int SafeError { get; private set; }
        public int ValidatorState { get; private set; } = 4;
        public string Selftest { get; private set; } = "00";
        public int ServiceScreen { get; private set; } = 1;
        public string LastMessage { get; private set; } = "";

        readonly Dictionary<string, AdmComponent> _components = new Dictionary<string, AdmComponent>();
        readonly List<AdmSensor> _sensors = new List<AdmSensor>();
        readonly Dictionary<string, LineState> _lines = new Dictionary<string, LineState>();
        readonly Dictionary<string, string> _overrides = new Dictionary<string, string>();
        readonly Dictionary<string, string> _overrideClearOn = new Dictionary<string, string>();
        public IEnumerable<AdmComponent> Components => _components.Values;
        public IReadOnlyDictionary<string, LineState> Lines => _lines;

        float _timer;
        float _buttonFlash;
        int _buttonBits;
        bool _inited;
        bool _backupPower;
        bool _collectorOpenedSafe;
        string[] _flashResult;

        // ---------------------------------------------------------------- регистрация

        void Awake() => Init();

        public void Init()
        {
            if (_inited) return;
            _inited = true;
            if (faults == null) faults = GetComponent<FaultManager>();
            foreach (var c in GetComponentsInChildren<AdmComponent>(true))
            {
                c.Init();
                if (_components.ContainsKey(c.Id)) { Debug.LogError($"[ADM] Дублирующийся id узла: {c.Id}", c); continue; }
                _components[c.Id] = c;
                c.Bind(this);
                if (c.Sensor != null) _sensors.Add(c.Sensor);
            }
        }

        public AdmComponent Get(string id) => id != null && _components.TryGetValue(id, out var c) ? c : null;

        // ---------------------------------------------------------------- линии и переопределения

        public bool LineOk(string line)
        {
            if (string.IsNullOrEmpty(line)) return true;
            if (_lines.TryGetValue(line, out var s) && s != LineState.Ok) return false;
            int dot = line.IndexOf('.');
            if (dot > 0 && _lines.TryGetValue(line.Substring(0, dot), out var s2) && s2 != LineState.Ok) return false;
            return true;
        }

        public LineState GetLine(string line) => _lines.TryGetValue(line, out var s) ? s : LineState.Ok;
        public void SetLine(string line, LineState s) { if (s == LineState.Ok) _lines.Remove(line); else _lines[line] = s; }

        public void SetOverride(string key, string value, string clearOn = null)
        {
            _overrides[key] = value;
            if (!string.IsNullOrEmpty(clearOn)) _overrideClearOn[key] = clearOn;
            if (key == "block" && int.TryParse(value, out var b)) Block = b;
        }

        public bool HasOverride(string key) => _overrides.ContainsKey(key);
        public void ClearOverride(string key) { _overrides.Remove(key); _overrideClearOn.Remove(key); }
        string Ov(string key, string def) => _overrides.TryGetValue(key, out var v) ? v : def;

        void ClearOverridesOn(string evt)
        {
            var keys = new List<string>();
            foreach (var kv in _overrideClearOn) if (kv.Value == evt) keys.Add(kv.Key);
            foreach (var k in keys) ClearOverride(k);
        }

        /// <summary>Исправная машина: всё закрыто, заперто, подключено; питание выключено.</summary>
        public void ResetAll()
        {
            foreach (var c in _components.Values) c.ResetToDefault();
            _lines.Clear(); _overrides.Clear(); _overrideClearOn.Clear();
            Powered = false; CollectorPresent = false; _collectorOpenedSafe = false; Block = 0; AutoEnd = 0; ServiceScreen = 1;
            _flashResult = null; _timer = 0f; _backupPower = false; _serviceSession = false;
            Menu.HardReset();
            SetMode(FirmwareMode.Off);
            Evaluate();
        }

        /// <summary>Включить и сразу загрузиться (начало сценария).</summary>
        public void PowerOnImmediate()
        {
            Powered = true;
            FinishBoot();
        }

        public void SetBlock(int code) => Block = code;

        // ---------------------------------------------------------------- такт прошивки

        void Update() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            if (_buttonFlash > 0f) { _buttonFlash -= dt; if (_buttonFlash <= 0f) _buttonBits = 0; }
            Menu.Tick(dt);
            if (Menu.State != ClientMenu.Sub.None && !MenuAvailable && !(Mode == FirmwareMode.Collection && Menu.CollectionViaMenu)) Menu.Reset(); // неисправность или режим сменились посреди операции
            if (Mode == FirmwareMode.Booting)
            {
                _timer -= dt;
                if (_timer <= 0f) FinishBoot();
            }
            else if (Mode == FirmwareMode.Deposit)
            {
                // Ожидание открытия сервисной зоны после авторизации картой сервиса (5 с)
                _timer -= dt;
                Evaluate();
                if (ServiceZoneOpen) SetMode(FirmwareMode.Service);
                else if (_timer <= 0f) SetMode(FirmwareMode.Ready);
            }
            Evaluate();
        }

        // Сервисная сессия переживает перезагрузку по питанию (зона так и осталась открытой).
        // Допущение тренажёра: в инструкциях после выключения/включения повторная авторизация не упоминается.
        bool _serviceSession;

        void FinishBoot()
        {
            SetMode(FirmwareMode.Ready);
            Evaluate();
            if (ServiceZoneOpen && _serviceSession) SetMode(FirmwareMode.Service);
            else if (ServiceZoneOpen && Block == 0) Block = 6;
            Evaluate();
        }

        bool MenuAvailable => Powered && Mode == FirmwareMode.Ready && (StateCode == 1 || StateCode == -3);

        /// <summary>
        /// Нажатие клавиши панели управления на 3D-модели: play/stop/left/right (биты 0–3 маски), up/down, 0–9.
        /// В режиме работы — клиентское меню; в сервисном режиме экраном управляют кнопки платы SW2–SW4.
        /// </summary>
        public ActionResult PressPanel(string key)
        {
            ActionResult r;
            var disp = Get(DisplayId);
            if (!Powered || Mode == FirmwareMode.Off) r = ActionResult.Fail("Экран не горит: АДМ выключена");
            else if (disp != null && (disp.Condition == ComponentCondition.Damaged || !LineOk("XP15"))) r = ActionResult.Fail("Кнопки и экран не реагируют");
            else
            {
                int bit = key == "play" ? 0 : key == "stop" ? 1 : key == "left" ? 2 : key == "right" ? 3 : -1;
                if (bit >= 0) { _buttonBits = 1 << bit; _buttonFlash = 0.3f; }
                if (key == "note") { var vd = Get(ValidatorDrawerId); return vd != null ? Perform(vd, ActionType.InsertBanknote) : ActionResult.Fail("Нет купюроприёмника"); }
                if (Mode == FirmwareMode.Booting) r = ActionResult.Ok("Идёт загрузка");
                else if (MenuAvailable || (Mode == FirmwareMode.Collection && Menu.CollectionViaMenu)) r = ActionResult.Ok(Menu.Press(key, this, StateCode == 1));
                else if (Mode == FirmwareMode.Service || Mode == FirmwareMode.Deposit) r = ActionResult.Ok("В сервисном режиме экраны листаются кнопками платы SW2/SW3");
                else r = ActionResult.Ok("Меню недоступно: на экране сообщение об ошибке");
            }
            LastMessage = r.Message;
            Evaluate();
            AdmEvents.RaisePanel(key, r.Message);
            return r;
        }

        public bool SafeClosedAndLocked { get { var d = Get(SafeDoorId); return d != null && !d.IsOpen && d.IsLocked; } }

        /// <summary>Инкассатор нажал ■ после смены мешка и закрытия двери (п. 5.11): «Сверка итогов», ГОТОВ К РАБОТЕ.</summary>
        public void FinishCollection()
        {
            CollectorPresent = false; _collectorOpenedSafe = false;
            if (Mode == FirmwareMode.Collection) SetMode(FirmwareMode.Ready);
            Evaluate();
        }

        /// <summary>Режим «ПЕРЕЗАГРУЗКА» клиентского меню: программная перезагрузка АДМ.</summary>
        public string RebootFromMenu()
        {
            Menu.OnPowerCycle();
            SetMode(FirmwareMode.Booting); _timer = 6f;
            return "АДМ перезагружается";
        }

        /// <summary>Вход в сервис по паролю с клавиатуры АДМ (аналог карты инженера на терминале).</summary>
        public string AuthServiceByPassword()
        {
            if (Block == 6 || Block == 11) Block = 0;
            if (ServiceZoneOpen) { SetMode(FirmwareMode.Service); return "Пароль принят. Сервисный режим"; }
            SetMode(FirmwareMode.Deposit); _timer = servicePendingSeconds;
            return "Пароль принят. ОТКРОЙТЕ ЗОНУ СЕРВИСА (5 с)";
        }

        bool Bit(int n) => (Mask & (1 << n)) != 0;
        public bool BitOf(int n) => Bit(n);
        public bool ServiceZoneOpen => Powered && !Bit(6);

        public void Evaluate()
        {
            int m = 0;
            foreach (var s in _sensors)
                if (s.Read(this) == 1) m |= 1 << s.bit;
            m |= _buttonBits;
            if (m != Mask) LastMask = Mask;
            Mask = m;
            if (!Powered || Mode == FirmwareMode.Off || Mode == FirmwareMode.Booting) { StateCode = 0; return; }

            ValidatorState = ComputeValidatorState(out var st);
            Selftest = st;

            // Ошибки датчиков сейфа (группа И): противоречивые показания
            bool lockClosed = Bit(9), doorClosed = Bit(4), bagIn = Bit(5);
            int err = 0;
            if (lockClosed && !doorClosed) err += 10;                          // ригели выдвинуты, а дверь «открыта»
            if (lockClosed && doorClosed && !bagIn && !CollectorPresent) err += 20; // сейф заперт, а мешка «нет»
            SafeError = err;

            // Сервисная зона открыта без авторизации → блокировка 6
            if (Mode == FirmwareMode.Ready && ServiceZoneOpen && Block == 0) Block = 6;

            // Закрыли сервисную зону — выход из сервисного режима
            if (Mode == FirmwareMode.Service && !ServiceZoneOpen) ExitService();

            // Инкассатор уходит, когда сейф был открыт, а затем закрыт и заперт
            var door = Get(SafeDoorId);
            if (CollectorPresent && door != null && door.IsOpen) _collectorOpenedSafe = true;
            // (инкассация через меню АДМ завершается кнопкой ■ — п. 5.11, см. FinishCollection)
            if (CollectorPresent && _collectorOpenedSafe && !Menu.CollectionViaMenu && door != null && door.IsLocked && !door.IsOpen)
            {
                CollectorPresent = false;
                _collectorOpenedSafe = false;
                Menu.CollectionDone(); // мешок сменён — счётчик «печать внесения» с нуля
                if (Mode == FirmwareMode.Collection) SetMode(FirmwareMode.Ready);
            }

            StateCode = ComputeStateCode();
        }

        int ComputeValidatorState(out string selftest)
        {
            selftest = Ov("selftest", "00");
            var v = Get(ValidatorId);
            if (v == null || !v.Installed || !LineOk("XP21")) return -5;
            if (_overrides.TryGetValue("validator_state", out var vs) && int.TryParse(vs, out var n)) return n;
            if (v.Condition == ComponentCondition.Jammed) return -2;
            var rc = Get("validator_rear_cover");
            if (rc != null && rc.Condition != ComponentCondition.Ok) return -2;
            var ped = Get(PedestalId); var car = Get(CarriageId);
            if ((ped != null && ped.Condition == ComponentCondition.Jammed) || (car != null && car.Condition == ComponentCondition.Jammed)) return -3;
            if (v.Condition == ComponentCondition.Misaligned) { selftest = Ov("selftest", "5F"); return -1; }
            if (v.Condition == ComponentCondition.Damaged) { selftest = Ov("selftest", "78"); return -1; }
            if (HasOverride("selftest")) return -1;
            return 4;
        }

        bool UpsReady
        {
            get { var u = Get(UpsId); return u != null && u.Condition == ComponentCondition.Ok && LineOk("J1"); }
        }

        bool TerminalReady
        {
            get { var t = Get(TerminalId); return LineOk("XP11") && LineOk("J2") && (t == null || t.Condition == ComponentCondition.Ok); }
        }

        int ComputeStateCode()
        {
            switch (Mode)
            {
                case FirmwareMode.Service: return 4;
                case FirmwareMode.Collection: return 5;
            }
            if (Block != 0) return -15;
            if (!UpsReady) return -2;
            var disp = Get(DisplayId);
            if ((disp != null && disp.Condition == ComponentCondition.Damaged) || !LineOk("XP15")) return -22;
            if (!Bit(10)) return -5;
            if (!Bit(4)) return -6;
            if (!Bit(9)) return -8;
            if (!Bit(5)) return -9;
            if (Bit(11)) return -10;
            if (Bit(7)) return -11;
            if (ValidatorState != 4) return -4;
            if (!TerminalReady) return -3;
            return 1;
        }

        public bool IsReady => Powered && Mode == FirmwareMode.Ready && StateCode == 1 && SafeError == 0;

        void SetMode(FirmwareMode m)
        {
            if (Mode == m) return;
            if (m == FirmwareMode.Service) _serviceSession = true;
            if (m == FirmwareMode.Ready && Mode == FirmwareMode.Service) _serviceSession = false;
            Mode = m;
            if (m == FirmwareMode.Service) ServiceScreen = 1;
            AdmEvents.RaiseMode(m);
        }

        void ExitService()
        {
            SetMode(FirmwareMode.Ready);
            if (Block != 0 && Block != 6 && Block != 11 && faults != null && faults.ReadyToUnblock()) Block = 0;
        }

        // ---------------------------------------------------------------- действия

        public ActionResult Perform(AdmComponent c, ActionType a)
        {
            var r = c.Apply(a);
            if (!string.IsNullOrEmpty(r.Message)) LastMessage = r.Message;
            Evaluate();
            AdmEvents.RaiseAction(c, a, r);
            if (faults != null) faults.CheckResolved();
            return r;
        }

        /// <summary>Действия, которые есть только у отдельных узлов.</summary>
        public List<ActionType> ExtraActions(AdmComponent c)
        {
            var l = new List<ActionType>();
            switch (c.Id)
            {
                case UpsId: l.Add(Powered ? ActionType.PowerOff : ActionType.PowerOn); break;
                case TerminalId:
                    if (Menu.AwaitingCollector) l.Add(ActionType.AuthCollector);
                    l.Add(ActionType.AuthService); if (!CollectorPresent) l.Add(ActionType.CallCollector); break;
                case ValidatorDrawerId: if (Menu.Depositing) l.Add(ActionType.InsertBanknote); break;
                case BoardId: l.Add(ActionType.BoardPlus); l.Add(ActionType.BoardMinus); l.Add(ActionType.BoardSet); l.Add(ActionType.Connect); break;
                case CableId: l.Add(ActionType.Ring); break;
                case ValidatorId: l.Add(ActionType.ClearJam); l.Add(GetLine("XP21") == LineState.Unplugged ? ActionType.Connect : ActionType.Disconnect); break;
                case PedestalId: case CarriageId: case "bag": case "bag_shutter": l.Add(ActionType.ClearJam); break;
                case KeypadId: l.Add(ActionType.Connect); break;
            }
            return l;
        }

        public static string ActionLabel(AdmComponent c, ActionType a)
        {
            if (c != null)
            {
                if (c.Id == KeypadId && a == ActionType.Connect) return "Резервное питание («Крона» к разъёму)";
                if (c.Id == BoardId && a == ActionType.Connect) return "Переподключить разъёмы платы";
                if (c.Id == ValidatorId && a == ActionType.Connect) return "Подключить кабель валидатора";
                if (c.Id == ValidatorId && a == ActionType.Disconnect) return "Отсоединить кабель валидатора";
                if (c.Id == ValidatorId && a == ActionType.Adjust) return "Переключатели: 1-OFF 2-ON 3-OFF 4-ON";
                if (c.Id == "bag_shutter" && a == ActionType.ClearJam) return "Расправить мешок, открыть шторку";
                if (c.motion == MotionKind.Slide && a == ActionType.Open) return "Выдвинуть";
                if (c.motion == MotionKind.Slide && a == ActionType.Close) return "Задвинуть";
            }
            return ActionRu(a);
        }

        /// <summary>Системные действия. null — пусть обрабатывает сам узел.</summary>
        internal ActionResult? HandleSystemAction(AdmComponent c, ActionType a)
        {
            switch (a)
            {
                case ActionType.PowerOn:
                {
                    if (Powered) return ActionResult.Fail("Уже включено");
                    Powered = true;
                    Menu.OnPowerCycle();
                    ClearOverridesOn("power_cycle");
                    if (bootSeconds <= 0f) FinishBoot();
                    else { SetMode(FirmwareMode.Booting); _timer = bootSeconds; }
                    return ActionResult.Ok("ИБП: горят жёлтый и зелёный. Загрузка…");
                }

                case ActionType.PowerOff:
                    if (!Powered) return ActionResult.Fail("Уже выключено");
                    Powered = false;
                    SetMode(FirmwareMode.Off);
                    return ActionResult.Ok("АДМ выключена, на ИБП горит жёлтый");

                case ActionType.AuthService:
                    if (!Powered || Mode == FirmwareMode.Off || Mode == FirmwareMode.Booting) return ActionResult.Fail("АДМ выключена");
                    if (Block == 6 || Block == 11) Block = 0;
                    if (ServiceZoneOpen) { SetMode(FirmwareMode.Service); return ActionResult.Ok("Сервисный режим"); }
                    SetMode(FirmwareMode.Deposit); _timer = servicePendingSeconds;
                    return ActionResult.Ok("Карта инженера вставлена в терминал, ПИН введён. ОТКРОЙТЕ ЗОНУ СЕРВИСА (5 с)");

                case ActionType.AuthCashier:
                    if (!Menu.AwaitingCashier) return ActionResult.Fail("АДМ не ждёт авторизации кассира: нажмите ▶ на экране «ГОТОВ К РАБОТЕ»");
                    Menu.CashierAuthorized();
                    return ActionResult.Ok("Карта кассира вставлена, ПИН введён. Вносите банкноты по одной");

                case ActionType.InsertBanknote:
                {
                    if (!Menu.Depositing) return ActionResult.Fail("Внесение не начато");
                    var vd = Get(ValidatorDrawerId);
                    if (vd != null && vd.IsOpen) return ActionResult.Fail("Купюроприёмник выдвинут — банкнота не принята");
                    if (ValidatorState != 4) return ActionResult.Fail("Банкнота возвращена: валидатор не готов (" + ValidatorState + ")");
                    Menu.InsertNote(out int note);
                    return ActionResult.Ok($"Банкнота {note} руб. принята. Всего {Menu.Count} шт. на {Menu.Sum} руб.");
                }

                case ActionType.CallCollector:
                case ActionType.AuthCollector:
                    if (CollectorPresent) return ActionResult.Fail("Инкассатор уже на месте");
                    bool viaMenu = Menu.AwaitingCollector;
                    CollectorPresent = true;
                    Menu.Reset();
                    if (Mode == FirmwareMode.Ready) SetMode(FirmwareMode.Collection);
                    if (viaMenu && a == ActionType.AuthCollector)
                    {
                        Menu.CollectorConfirmed();
                        return ActionResult.Ok("ПИН-код инкассатора принят: «Инкассатор подтвержден. Разблокировка замка». Терминал печатает предчек");
                    }
                    return ActionResult.Ok("Инкассатор авторизовался и готов ввести код замка сейфа");

                case ActionType.BoardPlus:
                case ActionType.BoardMinus:
                case ActionType.BoardSet:
                    if (c.Id != BoardId) return null;
                    var sd = Get(ServiceDrawerId);
                    if (sd != null && !sd.IsOpen) return ActionResult.Fail("Нет доступа: выдвиньте сервисную зону");
                    return BoardButton(a);

                case ActionType.Unlock when c.Id == SafeDoorId:
                {
                    if (!CollectorPresent) return ActionResult.Fail("Замок сейфа открывает инкассатор кодом. Вызовите инкассатора");
                    if (Menu.LockStillBlocked) return ActionResult.Fail("На экране «Разблокировка замка» — вводить ПИН на замке сейфа нельзя. Дождитесь «Откр. замок сейфа»");
                    var k = Get(KronaId);
                    bool kronaDead = k != null && k.Condition == ComponentCondition.Damaged;
                    if (kronaDead && !_backupPower)
                        return ActionResult.Fail("Клавиатура замка не реагирует: нет питания. Подайте резервное питание через разъём клавиатуры");
                    var enc = Get("encryption_board");
                    if (enc != null && enc.Condition == ComponentCondition.Damaged)
                        return ActionResult.Fail("Код введён: [R]-- красный, замок не открывается через плату шифрования");
                    _backupPower = false;
                    return null;
                }

                case ActionType.Lock when c.Id == SafeDoorId:
                {
                    var lk = Get("safe_lock");
                    if (lk != null && lk.Condition == ComponentCondition.Damaged && !c.IsOpen)
                        return ActionResult.Fail("Ручка повёрнута, но ригели не фиксируются: замок открывается без кода");
                    if (c.Condition == ComponentCondition.Dirty && !c.IsOpen)
                        return ActionResult.Fail("Ручка не доворачивается: ригель во что-то упирается в проёме");
                    return null;
                }

                case ActionType.Connect when c.Id == KeypadId:
                    _backupPower = true;
                    return ActionResult.Ok("Свежая «Крона» прижата к разъёму резервного питания: можно набирать код");
            }
            return null;
        }

        /// <summary>Препятствие для действия: текст причины или null.</summary>
        internal string Blocker(AdmComponent c, ActionType a)
        {
            if (a == ActionType.Close && (c.Id == ServiceDrawerId || c.Id == SafeDoorId || c.Id == ValidatorDrawerId))
            {
                foreach (var x in _components.Values)
                    if (x.definition != null && x.definition.removable && !x.Installed && x.Id != "bag"
                        && (x.definition.requiresOpen.Contains(c.Id) || x.definition.zone == ZoneOf(c.Id)))
                        return $"Сначала установите «{x.DisplayName}»";
            }
            if (a == ActionType.Remove && c.Id == ValidatorId && GetLine("XP21") != LineState.Unplugged)
                return "Сначала отсоедините кабель валидатора [XP1]";
            if (a == ActionType.Lock && c.Id == SafeDoorId && !CollectorPresent)
                return "Замок сейфа закрывает инкассатор";
            return null;
        }

        static AdmZone ZoneOf(string id)
        {
            switch (id)
            {
                case ServiceDrawerId: return AdmZone.ServiceDrawer;
                case ValidatorDrawerId: return AdmZone.ValidatorDrawer;
                case SafeDoorId: return AdmZone.Safe;
            }
            return AdmZone.External;
        }

        internal ActionResult HandleLines(AdmComponent c, ActionType a)
        {
            if (c.Id == BoardId && a == ActionType.Connect)
            {
                var fixedList = new List<string>();
                foreach (var kv in new List<KeyValuePair<string, LineState>>(_lines))
                    if (kv.Value == LineState.Loose || (kv.Value == LineState.Unplugged && kv.Key != "XP21")) { _lines.Remove(kv.Key); fixedList.Add(kv.Key); }
                return ActionResult.Ok(fixedList.Count == 0 ? "Разъёмы вынуты и вставлены обратно — все сидели плотно"
                                                            : "Переподключено, был плохой контакт: " + string.Join(", ", fixedList));
            }
            if (c.Id == ValidatorId)
            {
                if (a == ActionType.Disconnect)
                {
                    if (GetLine("XP21") == LineState.Unplugged) return ActionResult.Fail("Уже отсоединён");
                    _lines["XP21"] = LineState.Unplugged; return ActionResult.Ok("Кабель валидатора отсоединён");
                }
                if (GetLine("XP21") == LineState.Broken) return ActionResult.Fail("Кабель повреждён — нужна замена главного шлейфа");
                _lines.Remove("XP21"); return ActionResult.Ok("Кабель валидатора подключён");
            }
            return ActionResult.Fail("Разъёмов нет");
        }

        internal void OnReplaced(AdmComponent c)
        {
            if (c.Id == BoardId)
            {
                foreach (var kv in new List<KeyValuePair<string, LineState>>(_lines)) if (kv.Value == LineState.Dead) _lines.Remove(kv.Key);
                _flashResult = null;
            }
            if (c.Id == CableId)
                foreach (var kv in new List<KeyValuePair<string, LineState>>(_lines)) if (kv.Value == LineState.Broken) _lines.Remove(kv.Key);
            if (c.Id == ValidatorId) { ClearOverride("selftest"); ClearOverride("validator_state"); }
            if (c.Id == "ups_cable") _lines.Remove("J1");
            if (c.Id == "df_pi_06") _lines.Remove("XP11");
            OnRepaired(c);
        }

        /// <summary>Ремонтное действие над узлом (замена, регулировка, чистка, устранение замятия).</summary>
        internal void OnRepaired(AdmComponent c)
        {
            ClearOverridesOn("fix:" + c.Id);
        }

        // ---------------------------------------------------------------- мультиметр

        internal string Measure(AdmComponent c, ActionType a)
        {
            if (a == ActionType.Ring && c.Id == CableId)
            {
                var broken = new List<string>();
                foreach (var kv in _lines) if (kv.Value == LineState.Broken) broken.Add(kv.Key);
                return broken.Count == 0 ? "Прозвонка шлейфа: все проводники звонятся" : "Прозвонка шлейфа: нет связи на " + string.Join(", ", broken);
            }
            if (c.Sensor != null && c.Id != "end_plate")
            {
                var s = c.Condition == ComponentCondition.Damaged
                    ? "Концевик при нажатии: НЕТ замыкания — датчик неисправен"
                    : "Концевик при нажатии: замыкание есть — датчик исправен";
                if (c.Condition == ComponentCondition.Misaligned) s += ". В рабочем положении корпус не дожимает концевик: кронштейн смещён";
                return s;
            }
            switch (c.Id)
            {
                case "end_plate":
                {
                    string open = Ov("measure.end_plate.open", c.Condition == ComponentCondition.Damaged ? "0,5" : "0,45");
                    string blocked = Ov("measure.end_plate.blocked", c.Condition == ComponentCondition.Damaged ? "0,6" : "2,8");
                    return $"[PHOTO]: открытый {open} В (норма 0,2–0,7), перекрыт чековой лентой {blocked} В (норма больше 2)";
                }
                case PsuId:
                    return $"БП T-120D: 5 В → {Ov("measure.psu.5V", "5,05")}; 12 В → {Ov("measure.psu.12V", "12,10")}; 24 В → {Ov("measure.psu.24V", "24,00")}  (нормы 4,9–5,2 / 11–14,5 / 22–24,9)";
                case UpsId:
                    return $"ИБП: AC INPUT {Ov("measure.ups.in", "228")} В, AC OUTPUT {(Powered ? Ov("measure.ups.out", "228") : "0")} В (норма 207–253)";
                case "cr2032":
                    return $"CR2032: {Ov("measure.cr2032", "3,05")} В (менять при меньше 2,5 В, только на включённой плате)";
                case KronaId:
                    return c.Condition == ComponentCondition.Damaged ? "«Крона»: 6,2 В — разряжена (рабочая 9 В)" : "«Крона»: 9,3 В — в норме";
                case BoardId:
                    return $"XP11 (8V): {(Powered ? Ov("measure.mainboard.XP11", "8,1") : "0")} В; 3,3 В логики: {(Powered ? "3,31" : "0")} В";
            }
            return "Замер для этого узла не предусмотрен";
        }

        // ---------------------------------------------------------------- кнопки платы и экран

        public static readonly string[] ScreenTitles =
        {
            "", "ГЛАВНЫЙ ЭКРАН", "ПАРАМЕТРЫ СВЯЗИ", "ПЕЧАТЬ НАСТРОЕК", "СЕРВИСНОЕ ВНЕСЕНИЕ", "КАЛИБРОВКА",
            "БЛОКИРОВКА НА ВНЕСЕНИЕ", "МЕНЮ СТ. КАССИРА В ТЕР.", "МЕНЮ АДМИНА В ТЕР.", "ЧТЕНИЕ КРИПТОГРАММЫ",
            "СЕССИЯ TMC", "ТЕСТОВЫЙ РЕЖИМ ВАЛИДАТОРА", "СИНХРОНИЗАЦИЯ ВРЕМЕНИ", "ТЕСТ ФЛЕШ ПАМЯТИ",
            "МЕНЮ КАССИРА В ТЕР.", "АКТИВАЦИЯ ЗАМКА СЕЙФА"
        };

        ActionResult BoardButton(ActionType a)
        {
            if (!Powered) return ActionResult.Fail("Нет питания");
            int bit = a == ActionType.BoardPlus ? 13 : a == ActionType.BoardMinus ? 14 : 15;
            _buttonBits = 1 << bit;
            _buttonFlash = 0.4f;
            if (Mode != FirmwareMode.Service) return ActionResult.Ok($"Кнопка нажата (бит {bit})");
            int n = ScreenTitles.Length - 1;
            if (a == ActionType.BoardPlus) { ServiceScreen = ServiceScreen % n + 1; _flashResult = null; return ActionResult.Ok(ScreenTitles[ServiceScreen]); }
            if (a == ActionType.BoardMinus) { ServiceScreen = (ServiceScreen + n - 2) % n + 1; _flashResult = null; return ActionResult.Ok(ScreenTitles[ServiceScreen]); }

            switch (ServiceScreen)
            {
                case 3: return ActionResult.Ok("Чек с настройками АДМ напечатан");
                case 4: return ActionResult.Ok(ValidatorState == 4 ? "Сервисное внесение: держите «старт», валидатор 4 → 5, внесите, SET — чек" : "Активация валидатора невозможна: состояние " + ValidatorState);
                case 5:
                    if (ValidatorState != 4 && Selftest != "70") return ActionResult.Fail("Калибровка не выполнена: состояние валидатора " + ValidatorState);
                    ClearOverridesOn("calibrate");
                    return ActionResult.Ok("Калибровка ST1, ST2, END, UV выполнена");
                case 6: Block = 11; return ActionResult.Ok("АДМ переведена в ЗАБЛОКИРОВАНО 11");
                case 11:
                    if (ValidatorState != 4) return ActionResult.Fail("Валидатор не в состоянии 4");
                    SetOverride("validator_state", "-5", "power_cycle");
                    return ActionResult.Ok("Валидатор в USB-режиме (-5). Возврат — перезагрузка по питанию");
                case 13:
                    _flashResult = Ov("flash", "2322,678,0,3000,2205").Split(',');
                    return ActionResult.Ok("Тест флеш-памяти завершён (D2 мигал)");
                default: return ActionResult.Ok("Выполнено");
            }
        }

        /// <summary>Строки ЖК-экрана (8 строк) — как на фото реальной АДМ в docs/kb/reference.</summary>
        public string[] DisplayLines()
        {
            var l = new string[8];
            for (int i = 0; i < 8; i++) l[i] = "";
            Menu.ClearQr(); // QR рисуется, только если ниже экран заполняет меню «ИДЕНТИФИКАТОР АДМ»
            var disp = Get(DisplayId);
            if (!Powered || Mode == FirmwareMode.Off) return l;
            if (disp != null && (disp.Condition == ComponentCondition.Damaged || !LineOk("XP15"))) return l;
            if (Mode == FirmwareMode.Booting) { l[3] = "   ЗАГРУЗКА..."; return l; }
            if (Mode == FirmwareMode.Service || Mode == FirmwareMode.Deposit) return ServiceLines(Mode == FirmwareMode.Deposit);

            // Как на фото реальной АДМ v5: в строке 1 справа «EM» (есть сеть, есть мониторинг)
            // как на видео с реальной АДМ: «33.103.140,97.61,34EM» (ПО АДМ, ПО валидатора, …, EM — есть сеть и мониторинг)
            l[0] = firmwareVersion + ",97.61,34" + (LineOk("XP6") ? "EM" : "");
            if (Mode == FirmwareMode.Collection) { if (!Menu.FillCollection(l)) l[2] = "РЕЖИМ ИНКАССАЦИИ"; return l; }
            if (StateCode == -15)
            {
                l[2] = "ЗАБЛОКИРОВАНО: " + Block;
                l[3] = (Block == 1 || Block == 7 || Block == 15 || Block == 16) ? "ВЫЗОВИТЕ ИНКАССАТОРОВ" : "ОБРАТИТЕСЬ В СЕРВИС";
                return l;
            }
            if (SafeError > 0) { l[2] = "ДАТЧИК! И" + SafeError.ToString("000"); return l; }
            switch (StateCode)
            {
                case 1: Menu.Fill(l, this, null); break;
                case -2: l[2] = "ИБП НЕ ГОТОВ"; break;
                case -3: Menu.Fill(l, this, "ТЕРМИНАЛ НЕ ГОТОВ"); break;
                case -5:
                    if (Menu.Unfinished) l[2] = "ЗАКРОЙТЕ БЛОК ПРИЕМА!";   // выдвинули купюроприёмник посреди внесения
                    else l[2] = "ОТК. ЗОНА ВАЛИДАТОРА";
                    break;
                case -6: l[2] = "ОТК. ЗОНА СЕЙФА"; break;
                case -8: l[2] = "ОТК. ЗАМОК СЕЙФА"; break;
                case -9: l[2] = "ОТСУТСТВУЕТ МЕШОК"; break;
                case -10: l[2] = "МЕШОК ОТКРЫТ"; l[3] = "НЕ ДО КОНЦА"; break;
                case -11: l[2] = "ЗАМЯТИЕ В МЕШКЕ"; l[3] = "ОБРАТИТЕСЬ В СЕРВИС"; break;
                case -4:
                    if (ValidatorState == -2) l[2] = "ЗАМЯТИЕ БАНКНОТЫ: -2";
                    else if (ValidatorState == -4) l[2] = "-4 ОБНАРУЖЕН ФИШИНГ";
                    else if (ValidatorState == -5) { l[2] = "-5 ПОТЕРЯ СВЯЗИ"; l[3] = "С В-ОМ"; }
                    else l[2] = "ВАЛИДАТОР НЕ ГОТОВ " + ValidatorState;
                    break;
            }
            return l;
        }

        string[] ServiceLines(bool pending)
        {
            var l = new string[8];
            for (int i = 0; i < 8; i++) l[i] = "";
            string b2 = $"В2: {Ov("ST1", "159")}, {Ov("ST2", "161")}, {Ov("END", "224")}, {Ov("UV", "86")}";
            if (pending || ServiceScreen == 1)
            {
                l[0] = $"А 4 И{SafeError:000} {LastMask:X4} {AutoEnd} {Block}{(UpsReady ? "" : " ИБП!")}";
                l[1] = $"В {ValidatorState} {Selftest}";
                l[2] = "Т 0           F 0";
                l[3] = Bin(Mask);
                l[4] = $"{ValidatorState} {Selftest} 0 3 VB={Ov("measure.cr2032", "3,05").Replace(',', '.')}";
                l[5] = "M1: -7, 5, 1, 21, 10";
                l[6] = $"M2: 1, 5, 0, 2, 3, {InitFlags()}";
                if (pending || !ServiceZoneOpen) l[7] = "ОТКРОЙТЕ ЗОНУ СЕРВИСА";
                else if (!UpsReady) l[7] = "ЗАМЕНИТЕ БАТАРЕЮ ИБП!";
                else if (ValidatorState == 4) l[7] = b2;
                return l;
            }
            l[0] = ScreenTitles[ServiceScreen];
            switch (ServiceScreen)
            {
                case 2: l[1] = "2: 5.200.48.157 : 17888"; l[2] = "M1: -7, 5, 1, 21, 10"; l[3] = "M2: 1, 5, 0, 2, 3, " + InitFlags(); break;
                case 3: l[2] = "АРКУС: 08D7B4"; l[3] = "С.Н: 2600000151313"; l[4] = "500"; l[5] = "498, 10"; break;
                case 4: l[2] = ValidatorState == 4 ? "РАЗРЕШЕНО" : "ЗАПРЕЩЕНО!"; l[4] = $"{ValidatorState} {Selftest} 0 3 0"; break;
                case 5: l[4] = $"{ValidatorState} {Selftest} 0 3 0"; l[5] = b2; l[7] = "УДЕРЖИВАЙТЕ СЕТ 10 СЕК."; return l;
                case 6: l[2] = "ПЕРЕВОД АДМ В СОСТОЯНИЕ"; l[3] = "ЗАБЛОКИРОВАНО 11"; break;
                case 11: l[4] = $"{ValidatorState} {Selftest} 0 3 0"; break;
                case 12: l[3] = System.DateTime.Now.ToString("dd.MM.yy HH:mm:ss", CultureInfo.InvariantCulture); break;
                case 13: l[4] = _flashResult != null ? string.Join(", ", _flashResult) : "0, 0, 0, 0, 1"; break;
                case 15: l[2] = "СОСТ. ЗАМКА 00"; break;
            }
            if (ServiceScreen > 2) l[7] = "УДЕРЖИВАЙТЕ СЕТ 3 СЕК.";
            return l;
        }

        static string Bin(int v)
        {
            var sb = new StringBuilder();
            for (int i = 15; i >= 0; i--) { sb.Append(((v >> i) & 1) == 1 ? '1' : '0'); if (i % 4 == 0 && i > 0) sb.Append(' '); }
            return sb.ToString();
        }

        /// <summary>Флаги инициализации (строка M2, поле 6) — docs/kb/codes.json → init_flags.</summary>
        public int InitFlags()
        {
            int f = 0;
            var d = Get(DisplayId);
            if (d != null && d.Condition == ComponentCondition.Damaged) f |= 0x0001;
            if (!UpsReady) f |= 0x0004;
            if (ValidatorState != 4) f |= 0x0008;
            if (!Bit(4)) f |= 0x0010;
            if (!Bit(10)) f |= 0x0020;
            if (!Bit(6)) f |= 0x0040;
            if (!Bit(5)) f |= 0x0080;
            if (!Bit(9)) f |= 0x0100;
            if (!TerminalReady) f |= 0x0200;
            return f;
        }

        public static string ActionRu(ActionType a)
        {
            switch (a)
            {
                case ActionType.Inspect: return "Осмотреть";
                case ActionType.Open: return "Открыть";
                case ActionType.Close: return "Закрыть";
                case ActionType.Unlock: return "Отпереть";
                case ActionType.Lock: return "Запереть";
                case ActionType.Remove: return "Снять";
                case ActionType.Install: return "Установить";
                case ActionType.Clean: return "Почистить";
                case ActionType.ClearJam: return "Устранить замятие";
                case ActionType.Replace: return "Заменить из ЗИП";
                case ActionType.Adjust: return "Отрегулировать";
                case ActionType.Connect: return "Подключить";
                case ActionType.Disconnect: return "Отсоединить";
                case ActionType.PowerOn: return "Включить АДМ (кнопка ИБП)";
                case ActionType.PowerOff: return "Выключить АДМ (кнопка ИБП)";
                case ActionType.Measure: return "Мультиметр: замер";
                case ActionType.Ring: return "Мультиметр: прозвонка";
                case ActionType.AuthService: return "Карта инженера + ПИН";
                case ActionType.AuthCollector: return "Карта инкассатора";
                case ActionType.CallCollector: return "Вызвать инкассатора";
                case ActionType.BoardPlus: return "SW2 «+»";
                case ActionType.BoardMinus: return "SW3 «–»";
                case ActionType.BoardSet: return "SW4 «SET» (удерживать)";
                case ActionType.AuthCashier: return "Карта кассира + ПИН";
                case ActionType.InsertBanknote: return "Внести банкноту";
            }
            return a.ToString();
        }
    }
}
