using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Adm.EditorTools
{
    /// <summary>
    /// Проверки в CI без запуска игры (строки PROBE| в build/probe.txt, ветка apk-latest):
    ///  1) экран исправной машины и сервисного режима;
    ///  2) каждая причина каждой неисправности: симптом на экране → ремонт по правилам (доступ, питание,
    ///     инкассатор) → «ГОТОВ К РАБОТЕ» и событие «устранено»;
    ///  3) отрицательные проверки ТБ;
    ///  4) кадры сцены.
    /// </summary>
    public static class AdmCiProbe
    {
        static AdmMachine M;
        static FaultManager F;
        static StringBuilder L;
        static List<string> _fails;
        static int _unsafe;

        static AdmComponent C(string id) => M.Get(id);

        static ActionResult Do(string id, ActionType a, bool expectOk = true)
        {
            var c = C(id);
            if (c == null) { _fails?.Add($"нет узла {id}"); return ActionResult.Fail("нет узла"); }
            var r = M.Perform(c, a);
            M.Tick(0.05f);
            if (r.SafetyViolation) _unsafe++;
            if (expectOk && !r.Success) _fails?.Add($"{a}→{id}: {r.Message}");
            return r;
        }

        static string Screen()
        {
            var l = M.DisplayLines();
            return string.Join(" / ", l.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()));
        }

        public static int RunLogic(StringBuilder log)
        {
            L = log;
            M = UnityEngine.Object.FindAnyObjectByType<AdmMachine>();
            if (M == null) { L.Append("PROBE|logic|FAIL нет AdmMachine в сцене\n"); return 1; }
            F = M.faults != null ? M.faults : M.GetComponent<FaultManager>();
            M.faults = F;
            if (F != null) F.machine = M;
            M.bootSeconds = 0f;
            L.Append($"PROBE|logic|каталог: {(F == null ? -1 : F.catalog.Count)}, пустых ссылок {(F == null ? 0 : F.catalog.Count(x => x == null))}\n");
            if (F != null) F.catalog.RemoveAll(x => x == null);
            M.Init();

            // ---- экраны
            M.ResetAll(); M.PowerOnImmediate();
            L.Append("PROBE|screen|исправна: " + Screen() + $" | маска {M.Mask:X4} флаги {M.InitFlags()}\n");
            Do("terminal", ActionType.AuthService);
            L.Append("PROBE|screen|после карты инженера: " + Screen() + "\n");
            Do("service_drawer", ActionType.Unlock); Do("service_drawer", ActionType.Open); Do("psu", ActionType.Open, false);
            M.Tick(0.1f);
            L.Append("PROBE|screen|сервисный режим: " + string.Join(" | ", M.DisplayLines()) + "\n");
            Do("psu", ActionType.Close, false); Do("service_drawer", ActionType.Close);
            L.Append("PROBE|screen|после выхода: " + Screen() + "\n");

            // ---- неисправности
            int total = 0, failed = 0, noSymptom = 0;
            FaultDefinition resolved = null;
            Action<FaultDefinition, FaultCause> onRes = (f, c) => resolved = f;
            AdmEvents.FaultResolved += onRes;
            try
            {
                foreach (var f in F.catalog)
                    for (int i = 0; i < f.causes.Count; i++)
                    {
                        total++;
                        _fails = new List<string>(); _unsafe = 0; resolved = null;
                        M.ResetAll(); M.PowerOnImmediate();
                        var cause = F.Inject(f, i);
                        M.Tick(0.05f);
                        string symptom = Screen();
                        bool hasSymptom = !M.IsReady;
                        if (!hasSymptom) noSymptom++;
                        try { Solve(f, cause); }
                        catch (Exception e) { _fails.Add("исключение: " + e.Message); }
                        F.CheckResolved();
                        if (!M.IsReady) _fails.Add("не «ГОТОВ К РАБОТЕ»: " + Screen() + $" (код {M.StateCode}, блок {M.Block}, маска {M.Mask:X4})");
                        if (resolved != f) _fails.Add("событие «устранено» не пришло");
                        if (_unsafe > 0) _fails.Add($"нарушений ТБ при эталонном ремонте: {_unsafe}");
                        string tag = _fails.Count == 0 ? "OK  " : "FAIL";
                        if (_fails.Count > 0) failed++;
                        L.Append($"PROBE|fault|{tag} {f.id}/{cause.id} | симптом: {(hasSymptom ? (string.IsNullOrEmpty(symptom) ? "экран погас, код " + M.StateCode : symptom) : "НЕТ (машина готова)")}");
                        if (_fails.Count > 0) L.Append(" | " + string.Join("; ", _fails));
                        L.Append("\n");
                    }
            }
            finally { AdmEvents.FaultResolved -= onRes; _fails = null; }

            // ---- отрицательные проверки ТБ
            M.ResetAll(); M.PowerOnImmediate();
            Do("terminal", ActionType.AuthService); Do("service_drawer", ActionType.Unlock); Do("service_drawer", ActionType.Open); Do("psu", ActionType.Open, false); M.Tick(0.1f);
            var r1 = M.Perform(C("mainboard"), ActionType.Replace);
            L.Append($"PROBE|safety|{(r1.SafetyViolation ? "OK  " : "FAIL")} замена платы под напряжением: {r1.Message}\n");
            Do("ups", ActionType.PowerOff);
            var r2 = M.Perform(C("cr2032"), ActionType.Replace);
            L.Append($"PROBE|safety|{(r2.SafetyViolation ? "OK  " : "FAIL")} CR2032 на обесточенной плате: {r2.Message}\n");
            M.ResetAll(); M.PowerOnImmediate();
            Do("service_drawer", ActionType.Unlock); Do("service_drawer", ActionType.Open); Do("psu", ActionType.Open, false); M.Tick(0.1f);
            L.Append($"PROBE|safety|{(M.Block == 6 ? "OK  " : "FAIL")} зона без карты → {Screen()}\n");
            M.ResetAll(); M.PowerOnImmediate();
            var r3 = M.Perform(C("safe_door"), ActionType.Unlock);
            L.Append($"PROBE|safety|{(!r3.Success ? "OK  " : "FAIL")} сейф без инкассатора: {r3.Message}\n");

            failed += ArcusReceipt();
            failed += Walkers();
            M.ResetAll();
            L.Append($"PROBE|logic|итог: причин {total}, провалов {failed}, без видимого симптома {noSymptom}\n");
            return failed;
        }

        static int ArcusReceipt()
        {
            // Контрольная сумма из строки [09] на Resources/Receipts/R_keys.png.
            const string file = "204117_5B7E1C.bin";
            string[] valid = { "5B7E1C", "5b7e1c", "5B 7E 1C 00", "5b7e1c00", " 5В 7Е 1С ", file };
            string[] invalid = { "", "09", "5B7E", "5B7E1C01", "4A 11 C2 00", "204117" };
            var errors = valid.Where(v => MaiApp.ResolveArcusFile(v, true) != file)
                .Concat(valid.Concat(new[] { "5B7E", "204117", "5b 7e" }).Where(v => !MaiApp.ArcusMatches(v).Contains(file))
                    .Select(v => $"нет файла в списке для «{v}»"))
                .Concat(invalid.Where(v => MaiApp.ResolveArcusFile(v, true) != null))
                .Concat(new[] { "", "  ", "_", ".bin", "ZZZZ" }.Where(v => MaiApp.ArcusMatches(v).Length > 0).Select(v => "список без совпадения: «" + v + "»")).ToArray();
            L.Append(errors.Length == 0 ? "PROBE|mai|OK Arcus [09]\n"
                : $"PROBE|mai|FAIL Arcus [09]: {string.Join(", ", errors)}\n");
            return errors.Length;
        }

        /// <summary>Кассир и инкассатор вызваны одновременно: не сближаются ближе 0,5 м по пути, оба доходят до своих
        /// мест (разных), потом оба уходят. Возвращает число провалов.</summary>
        static int Walkers()
        {
            var all = UnityEngine.Object.FindObjectsByType<Adm.WomanWalker>(FindObjectsSortMode.None);
            var woman = all.FirstOrDefault(w => w.GetType() == typeof(Adm.WomanWalker));
            var col = all.OfType<Adm.CollectorWalker>().FirstOrDefault();
            if (woman == null || col == null) { L.Append($"PROBE|walk|пропуск: кассир {woman != null}, инкассатор {col != null}\n"); return 0; }
            Adm.WomanWalker.All.Clear(); Adm.WomanWalker.All.Add(woman); Adm.WomanWalker.All.Add(col);
            col.machine = M;
            int fails = 0;
            M.ResetAll(); M.PowerOnImmediate();
            woman.ResetToOffice(); col.ResetToOffice();
            float Run(System.Func<bool> done)
            {
                float min = float.MaxValue;
                for (int i = 0; i < 6000 && !done(); i++)
                {
                    woman.Step(0.02f); col.Step(0.02f);
                    var d = woman.transform.position - col.transform.position; d.y = 0;
                    min = Mathf.Min(min, d.magnitude);
                }
                return min;
            }
            woman.Toggle(); Do("terminal", ActionType.CallCollector, false);
            float m1 = Run(() => woman.State == Adm.WomanWalker.Mode.AtSafe && col.State == Adm.WomanWalker.Mode.AtSafe);
            var gap = woman.transform.position - col.transform.position; gap.y = 0;
            bool ok1 = woman.State == Adm.WomanWalker.Mode.AtSafe && col.State == Adm.WomanWalker.Mode.AtSafe && m1 >= 0.5f && gap.magnitude >= 0.6f;
            L.Append($"PROBE|walk|{(ok1 ? "OK  " : "FAIL")} вызваны оба: кассир {woman.State}, инкассатор {col.State}, мин. расстояние {m1:F2} м, между местами {gap.magnitude:F2} м\n");
            M.ResetAll(); woman.Toggle();
            float m2 = Run(() => woman.State == Adm.WomanWalker.Mode.Office && col.State == Adm.WomanWalker.Mode.Office);
            bool ok2 = woman.State == Adm.WomanWalker.Mode.Office && col.State == Adm.WomanWalker.Mode.Office && m2 >= 0.5f;
            L.Append($"PROBE|walk|{(ok2 ? "OK  " : "FAIL")} уходят оба: кассир {woman.State}, инкассатор {col.State}, мин. расстояние {m2:F2} м\n");
            if (!ok1) fails++; if (!ok2) fails++;
            woman.ResetToOffice(); col.ResetToOffice();
            return fails;
        }

        // ------------------------------------------------------------------ эталонный ремонт

        static readonly List<string> _removed = new List<string>();

        static void Solve(FaultDefinition f, FaultCause cause)
        {
            _removed.Clear();
            bool needSafe = f.collectorRequired || cause.effects.Any(e => IsSafe(e.target));
            bool needCalibrate = cause.effects.Any(e => e.kind == EffectKind.Override && e.target == "calibrate");
            bool needCycle = cause.effects.Any(e => e.kind == EffectKind.Override && e.target == "power_cycle");
            bool keepPower = cause.effects.Any(e => e.target == "cr2032");

            Do("terminal", ActionType.AuthService);
            Do("service_drawer", ActionType.Unlock);
            Do("service_drawer", ActionType.Open); Do("psu", ActionType.Open, false);
            M.Tick(0.1f);
            Do("validator_drawer", ActionType.Open);
            if (needSafe)
            {
                Do("terminal", ActionType.CallCollector, false);
                if (C("krona").Condition != ComponentCondition.Ok) Do("safe_keypad", ActionType.Connect);
                bool encBad = C("encryption_board").Condition != ComponentCondition.Ok;
                if (!encBad) { Do("safe_door", ActionType.Unlock); Do("safe_door", ActionType.Open); }
                else { M.Perform(C("safe_door"), ActionType.Unlock); C("safe_door").ForceLocked(false); Do("safe_door", ActionType.Open); }
            }
            if (!keepPower) Do("ups", ActionType.PowerOff);

            foreach (var e in cause.effects)
            {
                switch (e.kind)
                {
                    case EffectKind.Condition:
                    case EffectKind.SensorStuck:
                        Repair(e.target, e.condition);
                        break;
                    case EffectKind.Line:
                        if (e.line == LineState.Broken) Repair(e.target == "J1" ? "ups_cable" : e.target == "XP11" ? "df_pi_06" : "main_cable", ComponentCondition.Damaged, forceReplace: true);
                        else if (e.line == LineState.Dead) Repair("mainboard", ComponentCondition.Damaged, forceReplace: true);
                        else if (e.target == "XP21") Do("validator", ActionType.Connect);
                        else Do("mainboard", ActionType.Connect);
                        break;
                }
            }

            for (int i = _removed.Count - 1; i >= 0; i--)
            {
                Do(_removed[i], ActionType.Install);
                if (_removed[i] == "validator") Do("validator", ActionType.Connect);
            }

            if (!M.Powered) Do("ups", ActionType.PowerOn);
            else if (needCycle) { Do("ups", ActionType.PowerOff); Do("ups", ActionType.PowerOn); }
            M.Tick(0.1f);
            if (M.Mode != FirmwareMode.Service) { Do("terminal", ActionType.AuthService); M.Tick(0.1f); }
            if (needCalibrate)
            {
                for (int g = 0; g < 20 && M.ServiceScreen != 5; g++) Do("mainboard", ActionType.BoardPlus);
                if (M.ServiceScreen != 5) _fails.Add("не удалось перейти на экран КАЛИБРОВКА, режим " + M.Mode);
                Do("mainboard", ActionType.BoardSet);
                for (int g = 0; g < 20 && M.ServiceScreen != 1; g++) Do("mainboard", ActionType.BoardPlus);
            }

            Do("validator_drawer", ActionType.Close);
            if (needSafe)
            {
                if (C("safe_door").IsOpen) Do("safe_door", ActionType.Close);
                if (!C("safe_door").IsLocked) Do("safe_door", ActionType.Lock);
            }
            Do("psu", ActionType.Close, false); Do("service_drawer", ActionType.Close);
            Do("service_drawer", ActionType.Lock);
            M.Tick(0.1f);
            if (M.Block == 6 || M.Block == 11) { Do("terminal", ActionType.AuthService); M.Tick(6f); }
            M.Tick(0.1f);
        }

        static bool IsSafe(string id)
        {
            var c = id != null ? M.Get(id) : null;
            return c != null && c.definition != null && c.definition.zone == AdmZone.Safe;
        }

        /// <summary>Доступ к узлу (снять то, что мешает) и ремонт по состоянию.</summary>
        static void Repair(string id, ComponentCondition cond, bool forceReplace = false)
        {
            var c = C(id);
            if (c == null) { _fails.Add("нет узла " + id); return; }
            foreach (var r in c.definition.requiresRemoved) RemoveChain(r);
            if (forceReplace) cond = ComponentCondition.Damaged;
            switch (cond)
            {
                case ComponentCondition.Jammed: Do(id, ActionType.ClearJam); break;
                case ComponentCondition.Dirty: Do(id, ActionType.Clean); break;
                case ComponentCondition.Misaligned: Do(id, ActionType.Adjust); break;
                case ComponentCondition.Damaged:
                    if (c.definition.removable && c.Installed) RemoveChain(id);
                    Do(id, ActionType.Replace);
                    break;
            }
        }

        static void RemoveChain(string id)
        {
            var c = C(id);
            if (c == null || !c.Installed) return;
            foreach (var r in c.definition.requiresRemoved) RemoveChain(r);
            if (id == "validator" && M.GetLine("XP21") != LineState.Unplugged) Do("validator", ActionType.Disconnect);
            Do(id, ActionType.Remove);
            _removed.Add(id);
        }

        // ------------------------------------------------------------------ кадры

        // Сторож кадров: сборка 106 повисла на рендере кадра (≈1 ч 45 мин без вывода, отмена по таймауту). Каждый кадр пишет
        // в лог начало и конец; если прогресса нет 6 минут — сторож сохраняет probe.txt и метку и завершает процесс (APK к этому
        // времени уже собран — см. AdmCiBuild), чтобы общая лицензия Unity не простаивала.
        static long _progressTicks;
        static volatile string _phase = "";
        static System.Threading.Thread _watchdog;
        static void Progress(string phase)
        {
            _phase = phase;
            System.Threading.Interlocked.Exchange(ref _progressTicks, DateTime.UtcNow.Ticks);
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "PROBE|progress|{0:HH:mm:ss} {1}", DateTime.UtcNow, phase);
        }
        static void StartWatchdog(string buildDir, StringBuilder log)
        {
            if (_watchdog != null) return;
            Progress("start");
            _watchdog = new System.Threading.Thread(() =>
            {
                while (true)
                {
                    System.Threading.Thread.Sleep(5000);
                    long t = System.Threading.Interlocked.Read(ref _progressTicks);
                    if (t == 0 || DateTime.UtcNow.Ticks - t < TimeSpan.FromMinutes(6).Ticks) continue;
                    string msg = "PROBE|watchdog|нет прогресса 6 мин, застряли на: " + _phase;
                    try { File.WriteAllText(Path.Combine(buildDir, "probe_watchdog.txt"), msg + "\n"); } catch { }
                    try { File.WriteAllText(Path.Combine(buildDir, "probe.txt"), log.ToString() + msg + "\n"); } catch { }
                    try { Console.Error.WriteLine(msg); Console.Out.WriteLine(msg); Console.Out.Flush(); } catch { }
                    System.Diagnostics.Process.GetCurrentProcess().Kill();
                }
            }) { IsBackground = true, Name = "AdmProbeWatchdog" };
            _watchdog.Start();
        }

        public static void Shots(string dir, StringBuilder log)
        {
            Directory.CreateDirectory(dir);
            StartWatchdog(Path.GetDirectoryName(dir), log);
            var orbit = UnityEngine.Object.FindAnyObjectByType<OrbitCamera>();
            M = UnityEngine.Object.FindAnyObjectByType<AdmMachine>();
            if (orbit == null || M == null) { log.Append("PROBE|shots|нет камеры или машины\n"); return; }
            var cam = orbit.GetComponent<Camera>();
            M.Init();
            M.ResetAll(); M.bootSeconds = 0f; M.PowerOnImmediate();
            Pose();
            Shot(cam, orbit, dir, "01_front", 0, 8, 1.5f, log);
            Shot(cam, orbit, dir, "02_three_quarter", 30, 22, 1.5f, log);
            Shot(cam, orbit, dir, "03_side", 85, 15, 1.6f, log);
            Shot(cam, orbit, dir, "04_back", 200, 20, 1.6f, log);
            Shot(cam, orbit, dir, "05_display_close", 5, 10, 0.32f, log, new Vector3(0.19f, 0.61f, -0.35f));
            // ракурс фото панели зоны валидатора (спереди сверху ≈40°) — сверка кармана, ручки, скосов и углов 1:1
            {   // камеры самих фото v5 (решены вместе с размерами панелей по 4 снимкам): рендер накладывается на фото один в один
                ShotAt(cam, dir, "F1_photo_pax", new Vector3(0.1637f, 1.3004f, -0.9867f), new Vector3(-0.1012f, -0.6817f, 0.7246f), new Vector3(-0.0320f, 0.7302f, 0.6825f), 66.79f, 1050, 1400, log);
                ShotAt(cam, dir, "F2_photo_receipt", new Vector3(0.0220f, 0.8191f, -0.8092f), new Vector3(-0.0660f, -0.5725f, 0.8172f), new Vector3(0.0062f, 0.8187f, 0.5741f), 67.78f, 1050, 1400, log);
                ShotAt(cam, dir, "F6_photo_above", new Vector3(-0.3903f, 1.1441f, -0.1693f), new Vector3(0.4613f, -0.8815f, 0.1011f), new Vector3(0.8854f, 0.4646f, 0.0108f), 73.48f, 1050, 1400, log);   // v5_top_view
                ShotAt(cam, dir, "F3_photo_door", new Vector3(0.5088f, 1.002f, -0.7536f), new Vector3(-0.2689f, -0.8718f, 0.4094f), new Vector3(-0.2878f, 0.4784f, 0.8297f), 67.64f, 1050, 1400, log);
            }
            PhotoTwins(cam, orbit, dir, log);   // раньше остальных: кадр 14 вешал съёмку, и начинку было не проверить
            Shot(cam, orbit, dir, "11_head_close", 18, 18, 0.85f, log, new Vector3(0.0f, 0.60f, -0.36f));
            Shot(cam, orbit, dir, "13_head_front", 0, 0, 0.75f, log, new Vector3(0.0f, 0.61f, -0.36f));
            Shot(cam, orbit, dir, "15_room", 150, 14, 3.5f, log);
            Shot(cam, orbit, dir, "33_picture", 0, 12, 1.9f, log, new Vector3(0f, 1.2f, 0.5f));
            var xt = GameObject.Find("XmasTree");
            if (xt != null)
            {
                var tg0 = orbit.target != null ? orbit.target.position : Vector3.zero;
                Shot(cam, orbit, dir, "46_xmas_tree", 18, 8, 3.0f, log, xt.transform.position + new Vector3(-0.6f, 0.95f, 0) - tg0);
                Shot(cam, orbit, dir, "47_xmas_gifts", 10, 28, 1.3f, log, xt.transform.position + new Vector3(-0.2f, 0.2f, -0.35f) - tg0);
            }
            {   // терминал: кадр кнопки «Приблизить терминал»; снизу — крышка отсека SIM как на ЗИП T-07004 и наклейка под ней
                var tm = C("terminal").transform; Vector3 TP(float x, float y, float z) => M.transform.InverseTransformPoint(tm.TransformPoint(new Vector3(x, y, z))); Vector3 TD(float x, float y, float z) => M.transform.InverseTransformDirection(tm.TransformDirection(new Vector3(x, y, z)));
                ShotAt(cam, dir, "36_term_zoom", TP(0, 0.047f + 0.244f, -0.002f - 0.0545f), TD(0, -0.976f, 0.218f), TD(0, 0.218f, 0.976f), 40.8f, 1600, 900, log);
                var home = tm.localPosition; var comp = C("terminal"); comp.enabled = false; tm.localPosition = home + Vector3.up * 0.60f;
                ShotAt(cam, dir, "36_term_bottom", TP(0, -0.240f, -0.045f), TD(0, 1f, 0), TD(0, 0, 1f), 30f, 900, 1100, log);
                var bc = tm.Find("ict_backcover"); if (bc != null) bc.gameObject.SetActive(false);
                ShotAt(cam, dir, "36_term_label", TP(0, -0.170f, -0.052f), TD(0, 1f, 0), TD(0, 0, 1f), 30f, 900, 900, log);
                if (bc != null) bc.gameObject.SetActive(true); tm.localPosition = home; comp.enabled = true;
            }
            Shot(cam, orbit, dir, "16_top_terminal_card", 25, 50, 0.6f, log, new Vector3(0.07f, 0.68f, 0.03f));
            M.PressPanel("play");
            Shot(cam, orbit, dir, "17_menu_deposit", 5, 10, 0.32f, log, new Vector3(0.19f, 0.60f, -0.35f));
            M.PressPanel("play"); M.PressPanel("note"); M.PressPanel("note");
            Shot(cam, orbit, dir, "18_menu_depositing", 5, 10, 0.32f, log, new Vector3(0.19f, 0.60f, -0.35f));
            M.Menu.Reset(); M.PressPanel("left");
            Shot(cam, orbit, dir, "19_menu_ident_qr", 5, 10, 0.32f, log, new Vector3(0.19f, 0.60f, -0.35f));
            M.Menu.Reset(); M.PressPanel("right"); M.PressPanel("right");
            Shot(cam, orbit, dir, "20_menu_collection", 5, 10, 0.32f, log, new Vector3(0.19f, 0.60f, -0.35f));
            M.Menu.HardReset();
            Shot(cam, orbit, dir, "12_lock_close", 12, 6, 0.42f, log, new Vector3(0.05f, 0.30f, -0.26f));
            ShotAt(cam, dir, "K1_lock_front", new Vector3(0.0583f, 0.2718f, -0.62f), Vector3.forward, Vector3.up, 26f, 900, 900, log);
            C("safe_handle").ForceOpen(true); Pose();
            ShotAt(cam, dir, "K2_lock_bail_up", new Vector3(0.0583f, 0.52f, -0.60f), new Vector3(0f, -0.70f, 0.71f), new Vector3(0f, 0.71f, 0.70f), 26f, 900, 720, log);   // как safe_keypad_closeup
            C("safe_door").ForceLocked(false); Pose();
            foreach (var rdr in UnityEngine.Object.FindObjectsByType<RigelDriver>(FindObjectsSortMode.None)) rdr.Snap();
            ShotAt(cam, dir, "K3_lock_turned", new Vector3(0.0583f, 0.52f, -0.60f), new Vector3(0f, -0.70f, 0.71f), new Vector3(0f, 0.71f, 0.70f), 26f, 900, 720, log);
            C("safe_door").ForceLocked(true); C("safe_handle").ForceOpen(false); Pose();
            foreach (var rdr in UnityEngine.Object.FindObjectsByType<RigelDriver>(FindObjectsSortMode.None)) rdr.Snap();
            Shot(cam, orbit, dir, "21_hinge_top", -35, 4, 0.3f, log, new Vector3(-0.2275f, 0.43f, -0.237f));
            Shot(cam, orbit, dir, "22_hinge_bottom", -35, 4, 0.3f, log, new Vector3(-0.2275f, 0.10f, -0.237f));
            Shot(cam, orbit, dir, "23_niche", -62, 28, 0.36f, log, new Vector3(0.2215f, 0.615f, -0.07f));
            {
                // кассир вызвана к сейфу: ставим в точку ожидания, лицом к АДМ
                var wk = UnityEngine.Object.FindObjectsByType<WomanWalker>(FindObjectsSortMode.None).FirstOrDefault(w => w.GetType() == typeof(WomanWalker));
                var cwk = UnityEngine.Object.FindAnyObjectByType<CollectorWalker>();
                Vector3 keepC = Vector3.zero; Quaternion keepCR = Quaternion.identity;
                Vector3 keep = Vector3.zero; Quaternion keepR = Quaternion.identity;
                if (wk != null)
                {
                    keep = wk.transform.position; keepR = wk.transform.rotation;
                    var st = wk.toSafe[wk.toSafe.Length - 1];
                    wk.transform.SetPositionAndRotation(st, Quaternion.LookRotation(new Vector3(wk.faceTarget.x - st.x, 0, wk.faceTarget.z - st.z)));
                    wk.PoseStandingNow();
                }
                Shot(cam, orbit, dir, "24_woman_at_safe", -25, 4, 1.6f, log, new Vector3(0.62f, 0.85f, -0.58f));
                Shot(cam, orbit, dir, "25_woman_at_safe_b", 60, 2, 1.2f, log, new Vector3(0.62f, 0.4f, -0.58f));
                if (wk != null) wk.transform.SetPositionAndRotation(keep, keepR);
                if (cwk != null)
                {
                    keepC = cwk.transform.position; keepCR = cwk.transform.rotation;
                    var st = cwk.toSafe[cwk.toSafe.Length - 1];
                    cwk.transform.SetPositionAndRotation(st, Quaternion.LookRotation(new Vector3(cwk.faceTarget.x - st.x, 0, cwk.faceTarget.z - st.z)));
                    cwk.PoseStandingNow();
                    if (wk != null)
                    {
                        var sw = wk.toSafe[wk.toSafe.Length - 1];
                        wk.transform.SetPositionAndRotation(sw, Quaternion.LookRotation(new Vector3(wk.faceTarget.x - sw.x, 0, wk.faceTarget.z - sw.z)));
                    }
                    Shot(cam, orbit, dir, "48_collector_at_safe", -15, 10, 2.8f, log, new Vector3(-0.1f, 0.6f, -0.5f));
                    Shot(cam, orbit, dir, "49_collector_close", 200, 4, 1.4f, log, cwk.transform.position + new Vector3(0, 0.8f, 0) - (orbit.target != null ? orbit.target.position : Vector3.zero));
                    if (wk != null) wk.transform.SetPositionAndRotation(keep, keepR);
                    cwk.transform.SetPositionAndRotation(keepC, keepCR);
                }
            }
            var rmax = orbit.roomMax; orbit.roomMax = new Vector3(6.83f, 2.9f, 1.23f);
            Shot(cam, orbit, dir, "26_office", 200, 18, 2.4f, log, new Vector3(4.75f, 0.9f, -0.9f));
            Shot(cam, orbit, dir, "27_rooms", 160, 22, 3.2f, log, new Vector3(1.8f, 0.9f, -0.9f));
            orbit.roomMax = rmax;

            C("service_drawer").ForceOpen(true); C("psu").ForceOpen(true); C("validator_drawer").ForceOpen(true); Pose();
            Shot(cam, orbit, dir, "06_drawers_open", 25, 35, 1.5f, log);
            Shot(cam, orbit, dir, "07_service_zone_top", 0, 70, 1.1f, log);
            // мелочи крупно и с разных сторон: сверху деталь может совпадать с фото, а сбоку выглядеть ерундой (замечания заказчика 24.12)
            Near(cam, dir, "N01_board_user", "mainboard", new Vector3(-0.01f, 0.01f, 0.03f), new Vector3(-0.35f, 0.85f, -0.45f), 0.30f, 45f, log);
            Near(cam, dir, "N02_board_top", "mainboard", new Vector3(-0.01f, 0.01f, 0f), new Vector3(0f, 1f, -0.02f), 0.34f, 45f, log);
            Near(cam, dir, "N03_board_left", "mainboard", new Vector3(-0.05f, 0.01f, 0f), new Vector3(-0.75f, 0.60f, 0.15f), 0.24f, 50f, log);
            Near(cam, dir, "N04_board_front", "mainboard", new Vector3(-0.02f, 0.01f, -0.04f), new Vector3(0.10f, 0.70f, -0.75f), 0.26f, 50f, log);
            Near(cam, dir, "N07_uzo_right", "uzo", new Vector3(0f, 0f, -0.04f), new Vector3(0.75f, 0.45f, -0.75f), 0.26f, 45f, log);
            Near(cam, dir, "N08_uzo_front", "uzo", new Vector3(-0.01f, 0f, -0.04f), new Vector3(-0.15f, 0.45f, -0.9f), 0.22f, 45f, log);
            Near(cam, dir, "N09_valbox_left", "validator_drawer", new Vector3(0.033f, 0.09f, -0.02f), new Vector3(-0.55f, 0.75f, -0.45f), 0.22f, 45f, log);
            Near(cam, dir, "N10_valbox_right", "validator_drawer", new Vector3(0.033f, 0.09f, -0.02f), new Vector3(0.80f, 0.55f, -0.35f), 0.22f, 45f, log);
            Shot(cam, orbit, dir, "30_service_psu_open", 15, 55, 0.6f, log, new Vector3(-0.12f, 0.6f, -0.3f));
            C("psu").ForceOpen(false); Pose();
            Near(cam, dir, "N05_usb_left", "usb_ext", Vector3.zero, new Vector3(-0.70f, 0.60f, -0.45f), 0.18f, 45f, log);
            Near(cam, dir, "N06_usb_front", "usb_ext", Vector3.zero, new Vector3(-0.10f, 0.25f, -1f), 0.16f, 45f, log);
            Near(cam, dir, "N11_gofra_tie", "usb_ext", new Vector3(0.012f, 0f, 0.125f), new Vector3(-0.35f, 0.80f, -0.50f), 0.17f, 45f, log);
            Near(cam, dir, "N12_gofra_tie_side", "usb_ext", new Vector3(0.012f, 0f, 0.125f), new Vector3(0.10f, 0.65f, 0.75f), 0.17f, 45f, log);
            Near(cam, dir, "N13_service_left", "usb_ext", new Vector3(0.03f, 0f, 0.08f), new Vector3(-0.80f, 0.55f, -0.25f), 0.42f, 45f, log);
            Shot(cam, orbit, dir, "31_service_psu_closed", 15, 55, 0.6f, log, new Vector3(-0.12f, 0.6f, -0.3f));
            log.Append("PROBE|scene|провод терминала: " + AdmV5Builder._termJoin + "\n");
            Shot(cam, orbit, dir, "36_term_cable", -60, 35, 0.3f, log, new Vector3(0.19f, 0.69f, 0.06f));
            Shot(cam, orbit, dir, "36_term_cord_top", -20, 70, 0.34f, log, new Vector3(0.165f, 0.69f, 0.06f));
            Shot(cam, orbit, dir, "36_term_cord_rear", 200, 35, 0.3f, log, new Vector3(0.15f, 0.69f, 0.11f));
            Adm.MaiCables.Ensure(); // смотанный USB на столе
            Shot(cam, orbit, dir, "37_laptop_mai", 8, 22, 0.75f, log, new Vector3(-0.92f, 0.85f, 0.32f));
            Shot(cam, orbit, dir, "38_desk_near_adm", 20, 18, 2.2f, log, new Vector3(-0.5f, 0.6f, 0.1f));
            Shot(cam, orbit, dir, "34_ups_close", 160, 40, 0.42f, log, new Vector3(-0.12f, 0.62f, -0.56f));
            Shot(cam, orbit, dir, "35_psu_close", 200, 55, 0.36f, log, new Vector3(-0.12f, 0.6f, -0.33f));
            C("top_cover").ForceInstalled(false); C("validator_drawer").ForceOpen(true); C("service_drawer").ForceOpen(true); Pose();
            Shot(cam, orbit, dir, "40_head_nocover_open", 180, 70, 0.75f, log, new Vector3(0f, 0.68f, -0.1f));
            C("psu").ForceOpen(false); C("validator_drawer").ForceOpen(false); C("service_drawer").ForceOpen(false); Pose();
            Shot(cam, orbit, dir, "39_head_nocover_closed", 180, 70, 0.75f, log, new Vector3(0f, 0.68f, 0f));
            Shot(cam, orbit, dir, "41_cover_lifted", 30, 25, 1.3f, log, new Vector3(0f, 0.75f, 0.1f));
            {   // кабель-цепи сверху без крышки — ракурс как на фото коллеги заказчика (22.12): спереди сверху, задняя стенка вверху
                var hide = new List<GameObject>();
                foreach (var nm in new[] { "top_cover", "terminal", "EngineerCard" })
                {
                    var go = GameObject.Find(nm);
                    if (go != null && go.activeSelf) { go.SetActive(false); hide.Add(go); }
                }
                void ChainLog(string state)
                {
                    foreach (var ch in UnityEngine.Object.FindObjectsByType<Adm.EnergyChain>(FindObjectsSortMode.None))
                    {
                        float apex = float.MinValue, front = float.MaxValue; int on = 0;
                        foreach (Transform l in ch.transform)
                        {
                            if (!l.gameObject.activeSelf) continue;
                            on++; apex = Mathf.Max(apex, l.localPosition.z); front = Mathf.Min(front, l.localPosition.z);
                        }
                        log.Append($"PROBE|chain|{ch.name} {state}: звеньев {on}/{ch.transform.childCount}, шаг {ch.pitch * 1000f:F1} мм, петля до z={apex:F3}, передний край z={front:F3}\n");
                    }
                }
                ChainLog("задвинуты");
                Shot(cam, orbit, dir, "51_chains_closed", 0, 72, 0.9f, log, new Vector3(0f, 0.68f, -0.03f));
                Shot(cam, orbit, dir, "S10_chain_loop", 8, 38, 0.20f, log, new Vector3(-0.034f, 0.626f, -0.105f));   // петля проводов у концевиков, ракурс скрина заказчика 26.12
                Shot(cam, orbit, dir, "S12_niche_plate", -28, 26, 0.26f, log, new Vector3(0.2185f, 0.640f, 0.075f));   // стенка ниши с винтом-рукояткой
                Shot(cam, orbit, dir, "S11_chain_loop_low", -20, 20, 0.18f, log, new Vector3(-0.034f, 0.626f, -0.105f));
                C("service_drawer").ForceOpen(true); Pose(); ChainLog("сервисная выдвинута");
                Shot(cam, orbit, dir, "52_chains_service_open", 0, 72, 1.05f, log, new Vector3(0f, 0.68f, -0.12f));
                C("service_drawer").ForceOpen(false); C("validator_drawer").ForceOpen(true); Pose(); ChainLog("валидатор выдвинут");
                Shot(cam, orbit, dir, "53_chains_validator_open", 0, 72, 1.05f, log, new Vector3(0f, 0.68f, -0.12f));
                C("service_drawer").ForceOpen(true); Pose();
                Shot(cam, orbit, dir, "54_chains_both_open", 0, 72, 1.05f, log, new Vector3(0f, 0.68f, -0.12f));
                C("service_drawer").ForceOpen(false); C("validator_drawer").ForceOpen(false); Pose();
                Shot(cam, orbit, dir, "56_uzo_box", -20, 45, 0.45f, log, new Vector3(0.19f, 0.62f, -0.2f));
                Shot(cam, orbit, dir, "57_head_rear", 0, 42, 0.42f, log, new Vector3(0.07f, 0.6f, 0.16f));
                C("service_drawer").ForceOpen(true); Pose();
                Shot(cam, orbit, dir, "58_service_rear", 0, 55, 0.42f, log, new Vector3(-0.12f, 0.6f, -0.24f));
                C("service_drawer").ForceOpen(false); Pose();
                foreach (var go in hide) go.SetActive(true);
            }
            C("safe_door").ForceOpen(true); C("safe_door").ForceLocked(false); Pose();
            Shot(cam, orbit, dir, "08_safe_open", 20, 15, 1.4f, log);
            Shot(cam, orbit, dir, "09_safe_inside", 10, 5, 0.9f, log, new Vector3(0.0f, 0.3f, -0.1f));
            Shot(cam, orbit, dir, "28_door_inside", -90, 12, 0.75f, log, new Vector3(-0.26f, 0.27f, -0.44f));
            C("top_cover").ForceInstalled(true); Pose();
            {   // ракурсы фото v5_safe_open_door_bolts и safe_door_bolts: камеры решены относительно двери
                var dt = C("safe_door").transform; var mr = M.transform;
                Vector3 LP(Vector3 v) => mr.InverseTransformPoint(dt.TransformPoint(v)); Vector3 LD(Vector3 v) => mr.InverseTransformDirection(dt.TransformDirection(v));
                ShotAt(cam, dir, "S1_like_safe_open", LP(new Vector3(0.8049f, 0.4498f, 0.4642f)), LD(new Vector3(-0.8401f, -0.4192f, -0.3442f)), LD(new Vector3(-0.3873f, 0.9079f, -0.1603f)), 76.05f, 1050, 1400, log);
                ShotAt(cam, dir, "S2_like_door_bolts", LP(new Vector3(0.6105f, 0.3695f, 0.2364f)), LD(new Vector3(-0.5931f, -0.7149f, -0.3703f)), LD(new Vector3(-0.6270f, 0.6986f, -0.3446f)), 66.42f, 1050, 1400, log);
            }
            // двойники фото safe_open_bag и bag_installed_spare_left
            C("top_cover").ForceInstalled(false); Pose();
            // камеры S3–S5 и S7 решены вместе по четырём фото сейфа (рамка, притвор, дно, рельсы, рама мешка)
            ShotAt(cam, dir, "S3_like_safe_open_bag", new Vector3(-0.0194f, 0.5704f, -0.7499f), new Vector3(0.0274f, -0.4116f, 0.9109f), new Vector3(0.0270f, 0.9113f, 0.4109f), 70.70f, 788, 1400, log);
            ShotAt(cam, dir, "S4_like_bag_front", new Vector3(0.0987f, 0.4357f, -0.6039f), new Vector3(-0.0364f, -0.3034f, 0.9522f), new Vector3(0.0550f, 0.9508f, 0.3050f), 67.66f, 1050, 1400, log);
            ShotAt(cam, dir, "S7_like_bag_box", new Vector3(0.0909f, 0.4798f, -0.6797f), new Vector3(-0.2665f, -0.3989f, 0.8774f), new Vector3(-0.0538f, 0.9151f, 0.3996f), 73.36f, 1050, 1400, log);
            Shot(cam, orbit, dir, "S6_spare_bag", -12, 38, 0.62f, log, new Vector3(-0.13f, 0.20f, -0.16f));
            Shot(cam, orbit, dir, "29_bag_rails", 20, 8, 0.75f, log, new Vector3(0.03f, 0.3f, -0.05f));
            C("bag").ForceInstalled(false); Pose();
            {   // двойник фото safe_open_no_bag: ни мешков, ни заглушек
                var off = new List<GameObject>(); foreach (var tr in M.GetComponentsInChildren<Transform>()) if (tr.name == "SpareBag" || tr.name.StartsWith("anchor_plug_")) off.Add(tr.gameObject);
                C("bag").gameObject.SetActive(false); foreach (var go in off) go.SetActive(false);
                ShotAt(cam, dir, "S5_like_safe_no_bag", new Vector3(0.1211f, 0.6544f, -0.8943f), new Vector3(-0.2931f, -0.7006f, 0.6506f), new Vector3(-0.0822f, 0.6964f, 0.7129f), 70.01f, 1050, 1400, log);
                foreach (var go in off) go.SetActive(true);
                C("bag").gameObject.SetActive(true);
            }
            Shot(cam, orbit, dir, "32_rails_no_bag", 20, -5, 0.7f, log, new Vector3(0.03f, 0.42f, -0.05f));
            // тот же ракурс, что третье фото заказчика 26.12: 198 мм до стенки, глаз на высоте датчика, наклон вниз 18,6°
            ShotAt(cam, dir, "S13_bag_sensor_like_photo", new Vector3(0.0735f, 0.5105f, -0.1550f), new Vector3(0f, -0.3190f, 0.9478f), new Vector3(0f, 0.9478f, 0.3190f), 80.8f, 1200, 1600, log);
            C("bag").ForceInstalled(true); Pose();
            C("validator").ForceInstalled(false); C("bag").ForceInstalled(false); C("door_cover").ForceInstalled(false); Pose();
            Shot(cam, orbit, dir, "10_parts_out", 35, 25, 1.9f, log);
            {   // снятый мешок сверху: вид как на фото заказчика (зелёная плита, проём с красной окантовкой, полоса с наклейкой)
                var bt = C("bag").transform; var tgb = orbit.target != null ? orbit.target.position : Vector3.zero;
                Shot(cam, orbit, dir, "50_bag_top", 0, 80, 0.7f, log, bt.position - tgb + new Vector3(0, 0.05f, 0.05f));
                Shot(cam, orbit, dir, "59_bag_removed_side", 62, 12, 1.0f, log, bt.position - tgb + new Vector3(0, -0.15f, 0.05f));
                Shot(cam, orbit, dir, "59_bag_removed_low", -40, -8, 0.8f, log, bt.position - tgb + new Vector3(0, -0.05f, 0.05f));
            }
            // валидатор снят: вблизи закрытый и с откинутой крышкой тракта; задняя панель
            var vt = C("validator").transform; var tg = orbit.target != null ? orbit.target.position : Vector3.zero;
            Shot(cam, orbit, dir, "42_validator_closed", 35, 25, 0.55f, log, vt.position - tg);
            C("validator_lid").ForceOpen(true); Pose();
            Shot(cam, orbit, dir, "43_validator_open", 70, 35, 0.6f, log, vt.position - tg + new Vector3(0, 0.05f, 0));
            Shot(cam, orbit, dir, "44_validator_rear", 200, 32, 0.45f, log, vt.position - tg);   // 15° — камера уходила под крышку головы
            C("validator_lid").ForceOpen(false); Pose();
            // крышку тракта открывают и не снимая валидатор — в выдвинутой зоне (так кассиры устраняют замятия)
            C("validator").ForceInstalled(true); C("validator_drawer").ForceOpen(true); C("top_cover").ForceInstalled(true); C("validator_lid").ForceOpen(true); Pose();
            Shot(cam, orbit, dir, "45_lid_in_place", 55, 25, 1.0f, log, C("validator").transform.position - tg);
            C("validator_lid").ForceOpen(false); Pose();
            // передний край крышки над выдвинутыми зонами — ракурсы заказчика 24.12 и фото v5_top_zones_full_out
            C("service_drawer").ForceOpen(true); Pose();
            Near(cam, dir, "N14_lid_right", "top_cover", new Vector3(0.15f, 0f, -0.24f), new Vector3(0.30f, 0.62f, -0.62f), 0.38f, 45f, log);
            Near(cam, dir, "N15_lid_left", "top_cover", new Vector3(-0.17f, 0f, -0.24f), new Vector3(0.20f, 0.62f, -0.70f), 0.34f, 45f, log);
            Near(cam, dir, "N16_lid_mid", "top_cover", new Vector3(-0.03f, 0f, -0.24f), new Vector3(0.05f, 0.75f, -0.62f), 0.26f, 45f, log);
            {   // двойник фото v5_top_zones_full_out (повёрнуто на 180°): крышка на месте, обе зоны выдвинуты; камера решена по обеим панелям, шильдику и винту крышки (≈3 пикселя из 1440)
                C("service_drawer").ForceOpen(false); C("validator_drawer").ForceOpen(false); Pose();
                C("service_drawer").transform.localPosition += Vector3.back * 0.4215f; C("validator_drawer").transform.localPosition += Vector3.back * 0.3364f; Adm.EnergyChain.RefreshAll();
                var hid = new List<GameObject>(); foreach (var nm in new[] { "terminal", "EngineerCard" }) { var go = GameObject.Find(nm); if (go != null && go.activeSelf) { go.SetActive(false); hid.Add(go); } }
                ShotAt(cam, dir, "T0_like_zones_full_out", new Vector3(0.1537f, 1.1335f, -0.5855f), new Vector3(-0.1953f, -0.9741f, 0.1137f), new Vector3(0.0846f, 0.0988f, 0.9915f), 68.39f, 1080, 1440, log);
                foreach (var go in hid) go.SetActive(true);
                C("service_drawer").ForceOpen(false); C("validator_drawer").ForceOpen(false); Pose(); C("validator_drawer").ForceOpen(true); Pose();
            }
            Near(cam, dir, "N17_lid_corner_closed", "top_cover", new Vector3(-0.22f, 0f, -0.22f), new Vector3(-0.75f, 0.60f, 0.10f), 0.30f, 45f, log);
            C("validator_drawer").ForceOpen(false); Pose();
            Shot(cam, orbit, dir, "14_right_side", -78, 16, 1.0f, log, new Vector3(0.22f, 0.52f, 0.05f));
            // кадр 55_chains_side убран: рендер этого ракурса стабильно виснет (сборки 106 и 108), цепи видны на 51–54 и T1–T4
        }

        const float InKz = 0.9452f;   // масштаб глубины начинки (AdmV5Builder.InKz): ходы зон на видео сняты в прежнем масштабе

        /// <summary>Двойники кадров видео 22.12 и фото сверху 21.12: крышка снята, камеры решены по самим снимкам.</summary>
        static void PhotoTwins(Camera cam, OrbitCamera orbit, string dir, StringBuilder log)
        {
            C("top_cover").ForceInstalled(false); Pose();
            var hide = new List<GameObject>();
            foreach (var nm in new[] { "top_cover", "terminal", "EngineerCard" })
            {
                var go = GameObject.Find(nm);
                if (go != null && go.activeSelf) { go.SetActive(false); hide.Add(go); }
            }
            // камеры всех двойников решены вместе по семи снимкам (≈40 общих точек, средняя ошибка 0,8 пикселя, 23.12)
            C("validator_drawer").transform.localPosition += Vector3.back * 0.0030f;   // на видео зона валидатора не дожата: её панель на 3 мм впереди сервисной
            ShotAt(cam, dir, "T1_closed_like_video", new Vector3(-0.0140f, 1.3472f, -0.2329f), new Vector3(0.0128f, -0.9657f, 0.2592f), new Vector3(-0.0542f, 0.2581f, 0.9646f), 62.74f, 720, 1280, log);
            C("validator_drawer").ForceOpen(false); Pose();   // камера кадра видео 2 с
            // крупно сверху: задний блок валидатора с рамкой, язык крышки с ячейками, позади — шпилька заземления и знак (видео 2 с)
            Shot(cam, orbit, dir, "P2_val_rear_closed", 0, 78, 0.30f, log, new Vector3(0.075f, 0.6f, 0.0f));
            // ракурсы видео 22.12 — поза камеры решена по углам обода головы на кадрах 2 с и 14,5 с (4,5 с — поза кадра 2 с) (f≈1000 px, 720×1280,
            // поворот кадра — перед внизу); положение ящиков — как на соответствующем кадре видео
            {
                void VidState(float sv, float vv)
                {
                    C("service_drawer").ForceOpen(false); C("validator_drawer").ForceOpen(false); Pose();
                    C("service_drawer").transform.localPosition += Vector3.back * (InKz * sv);
                    C("validator_drawer").transform.localPosition += Vector3.back * (InKz * vv);   // ходы — по самим кадрам
                    Adm.EnergyChain.RefreshAll();
                }
                VidState(0.186f, 0.0032f); ShotAt(cam, dir, "V045_like_video_4_5s", new Vector3(0.0051f, 1.3584f, -0.3156f), new Vector3(-0.0737f, -0.9692f, 0.2348f), new Vector3(-0.0783f, 0.2403f, 0.9675f), 62.74f, 720, 1280, log);
                // 6,5 с и 11 с — своя поза камеры (оператор подносит телефон ближе): решена по ободу головы, левому краю поперечины,
                // верху закрытой панели валидатора (6,5 с) и по правым углам обода с линиями заднего края и поперечины (11 с)
                VidState(0.4488f, 0.0032f); ShotAt(cam, dir, "V065_like_video_6_5s", new Vector3(0.0336f, 1.3229f, -0.3819f), new Vector3(-0.1172f, -0.9732f, 0.1980f), new Vector3(-0.0428f, 0.2042f, 0.9780f), 62.74f, 720, 1280, log);
                VidState(0.446f, 0.2082f); ShotAt(cam, dir, "V11_like_video_11s", new Vector3(0.0926f, 1.2534f, -0.3177f), new Vector3(-0.0142f, -0.9533f, 0.3017f), new Vector3(-0.1130f, 0.3013f, 0.9468f), 62.74f, 720, 1280, log);
                VidState(0.4455f, 0.3470f); ShotAt(cam, dir, "V145_like_video_14_5s", new Vector3(0.1473f, 1.3946f, -0.4935f), new Vector3(-0.1121f, -0.9388f, 0.3256f), new Vector3(-0.0832f, 0.3354f, 0.9384f), 62.74f, 720, 1280, log);
            {   // двойник фото замятия (v5_carriage_jam_banknote): камера решена в осях пьедестала
                var pt = C("pedestal").transform; var mr2 = M.transform; Vector3 JP(Vector3 q) => mr2.InverseTransformPoint(pt.TransformPoint(q)); Vector3 JD(Vector3 q) => mr2.InverseTransformDirection(pt.TransformDirection(q));
                VidState(0f, 0.3239f);
                ShotAt(cam, dir, "J1_like_jam", JP(new Vector3(0.0035f, 0.1986f, -0.0190f)), JD(new Vector3(-0.0203f, -0.8789f, 0.4766f)), JD(new Vector3(-0.0276f, 0.4770f, 0.8784f)), 44.85f, 1400, 1400, log);
            }
                C("service_drawer").ForceOpen(false); C("validator_drawer").ForceOpen(false); Pose();
            }
            C("validator_drawer").ForceOpen(true); Pose();
            {   // левый бок валидатора при выдвинутой зоне: надпись, вырез, боковина с винтами, рельс (сверять с каталогом T-06767)
                Vector3 vf = new Vector3(0.33f, -0.17f, 0.02f).normalized; ShotAt(cam, dir, "P9_validator_left", new Vector3(-0.320f, 0.790f, -0.520f), vf, Vector3.up, 40f, 1400, 900, log);
            }
            C("service_drawer").transform.localPosition += Vector3.back * (0.2910f * InKz); Adm.EnergyChain.RefreshAll();
            ShotAt(cam, dir, "T2_like_photo_top", new Vector3(0.0526f, 1.3147f, -0.1969f), new Vector3(-0.0766f, -0.9712f, 0.2254f), new Vector3(0.0088f, 0.2254f, 0.9742f), 76.55f, 787, 1400, log);   // камера фото 21.12
            // крупно сверху: пьедестал с пломбой, каретка, концевик, шпилька и знак при выдвинутой зоне (фото 1)
            Shot(cam, orbit, dir, "P3_pedestal_open", 0, 78, 0.34f, log, new Vector3(0.075f, 0.58f, -0.02f));
            {   // винты пьедестала в пазах: сверху и косо спереди (без верхней плиты валидатора над ними)
                var pt = C("pedestal").transform; var hidV = C("validator_drawer").gameObject; hidV.SetActive(false);
                Vector3 PP(float x, float y, float z) => M.transform.InverseTransformPoint(pt.TransformPoint(new Vector3(x, y, z))); Vector3 PD(float x, float y, float z) => new Vector3(x, y, z).normalized;
                ShotAt(cam, dir, "P7_pedestal_bolts_front", PP(0.0f, 0.13f, -0.150f), PD(0f, -0.88f, 0.47f), PD(0f, 0.47f, 0.88f), 50f, 1200, 900, log);
                // двойник фото v5_validator_pos_sensor_chains (камера решена по 16 точкам, ошибка до 1 мм; фото обрезано — оно занимает левый верхний квадрат 1400×1400)
                ShotAt(cam, dir, "V5S_like_sensor_chains", new Vector3(0.0590f, 0.7670f, -0.1145f), new Vector3(-0.0083f, -0.9316f, 0.3634f), new Vector3(-0.0081f, 0.3635f, 0.9316f), 74.24f, 1454, 1640, log);
                { Vector3 cf = new Vector3(0f, -0.72f, 0.69f); ShotAt(cam, dir, "C1_chain_inner", new Vector3(0.045f, 0.730f, -0.050f), cf, new Vector3(0f, 0.69f, 0.72f), 52f, 1400, 900, log); }
                ShotAt(cam, dir, "P8_pedestal_bolts_top", PP(0.0f, 0.30f, 0.0f), PD(0f, -1f, 0f), PD(0f, 0f, 1f), 46f, 900, 1200, log);
                hidV.SetActive(true);
            }
            // вырез у каретки и зелёная шестерня: вид слева-сверху; затем пьедестал снят, валидатор на месте
            Shot(cam, orbit, dir, "P4_gears_left", 62, 48, 0.24f, log, new Vector3(0.03f, 0.58f, -0.06f));
            Shot(cam, orbit, dir, "P6_magicbox_right", -55, 38, 0.30f, log, new Vector3(0.085f, 0.61f, 0.14f));
            C("pedestal").ForceInstalled(false); Pose();
            Shot(cam, orbit, dir, "P5_pedestal_removed", 50, 30, 0.75f, log, new Vector3(0.06f, 0.70f, -0.12f));
            {   // каретка снятого пьедестала: сбоку как v5_pedestal_gears_side, спереди-снизу и сзади как ЗИП T-07002
                var ct = C("carriage").transform; var hidV = C("validator_drawer").gameObject; hidV.SetActive(false);
                void Car(string n, Vector3 eye, Vector3 at, Vector3 up, float fov)
                {
                    Vector3 W(Vector3 q) => M.transform.InverseTransformPoint(ct.TransformPoint(q * 0.001f));
                    ShotAt(cam, dir, n, W(eye), (W(at) - W(eye)).normalized, up, fov, 1100, 900, log);
                }
                Car("P10_carriage_side", new Vector3(-280f, -12f, -57f), new Vector3(0f, -3f, -66f), Vector3.forward, 30f);
                Car("P11_carriage_front", new Vector3(-170f, -110f, -185f), new Vector3(-3f, -16f, 0f), Vector3.up, 27f);
                Car("P13_carriage_slot", new Vector3(-60f, -210f, -110f), new Vector3(0f, -38f, -2f), Vector3.forward, 30f);   // выход щели над мешком
                Car("P12_carriage_rear", new Vector3(-130f, -90f, 230f), new Vector3(0f, -18f, 0f), Vector3.up, 25f);
                hidV.SetActive(true);
            }
            C("pedestal").ForceInstalled(true); Pose();
            ShotAt(cam, dir, "T3_like_photo_uzo", new Vector3(0.2619f, 0.9189f, -0.6017f), new Vector3(-0.17f, -0.62f, 0.77f), Vector3.up, 62f, 720, 1280, log);
            // фото 21.12 (12:22): зона валидатора выдвинута на 326 мм, сервисная — на 418; камера решена по голове, панелям и крышке ИБП
            C("validator_drawer").ForceOpen(false); C("service_drawer").ForceOpen(false); Pose();
            C("service_drawer").transform.localPosition += Vector3.back * (0.4450f * InKz); C("validator_drawer").transform.localPosition += Vector3.back * (0.3470f * InKz); Adm.EnergyChain.RefreshAll();
            ShotAt(cam, dir, "T4_like_photo_service", new Vector3(-0.1068f, 1.1284f, -0.5705f), new Vector3(0.0298f, -0.9986f, 0.0435f), new Vector3(-0.0009f, 0.0435f, 0.9991f), 70.94f, 787, 1400, log);
            { Vector3 df = new Vector3(-0.30f, -0.80f, 0.52f).normalized; ShotAt(cam, dir, "N18_deck_slope", new Vector3(0.010f, 0.760f, -0.590f), df, Vector3.up, 46f, 1200, 900, log); }   // скат у БП с двумя овальными отверстиями
            C("validator_drawer").ForceOpen(false); C("service_drawer").ForceOpen(true); Pose();
            // фото 2: обе зоны выдвинуты до конца — лапку поднимали, потом она легла обратно
            C("service_drawer").ForceOpen(true); C("validator_drawer").ForceOpen(true); C("zone_pawl").ForceOpen(true); Pose(); C("zone_pawl").ForceOpen(false); Pose();
            ShotAt(cam, dir, "F4_photo_top", new Vector3(-0.1068f, 1.1284f, -0.5705f), new Vector3(0.0298f, -0.9986f, 0.0435f), new Vector3(-0.0009f, 0.0435f, 0.9991f), 70.94f, 787, 1400, log);
            ShotAt(cam, dir, "F7_psu_terminals_front", new Vector3(-0.131f, 0.887f, -0.7465f), new Vector3(0f, -0.72f, 0.69f), Vector3.up, 20f, 1280, 720, log);   // как каталог T-06175: спереди сверху
            ShotAt(cam, dir, "F8_psu_terminals_top", new Vector3(-0.131f, 1.032f, -0.595f), new Vector3(0f, -0.98f, 0.20f), Vector3.forward, 18f, 1280, 720, log);
            Shot(cam, orbit, dir, "F5_ups_terminals", 180, 55, 0.24f, log, new Vector3(-0.17f, 0.62f, -0.47f));
            C("zone_pawl").ForceOpen(true); Pose();
            ShotAt(cam, dir, "F9_pawl_lifted", new Vector3(-0.17f, 0.80f, -0.56f), new Vector3(0.50f, -0.55f, 0.67f), Vector3.up, 34f, 1280, 720, log);
            C("zone_pawl").ForceOpen(false); Pose();
            ShotAt(cam, dir, "F9_pawl_down", new Vector3(-0.17f, 0.80f, -0.56f), new Vector3(0.50f, -0.55f, 0.67f), Vector3.up, 34f, 1280, 720, log);
            C("service_drawer").ForceOpen(false); C("validator_drawer").ForceOpen(false); Pose();
            foreach (var go in hide) go.SetActive(true);
            C("top_cover").ForceInstalled(true); Pose();
        }

        static void Pose() { foreach (var c in M.Components) c.SnapPose(); Adm.EnergyChain.RefreshAll(); foreach (var fc in M.GetComponentsInChildren<Adm.FlexConduit>(true)) fc.Rebuild(); }

        /// <summary>Крупный кадр у узла: точка — узел плюс сдвиг, from — откуда смотрим, dist — метры.</summary>
        static void Near(Camera cam, string dir, string name, string id, Vector3 off, Vector3 from, float dist, float fov, StringBuilder log)
        {
            var p = M.transform.InverseTransformPoint(C(id).transform.position) + off; from.Normalize();
            ShotAt(cam, dir, name, p + from * dist, -from, Vector3.up, fov, 1280, 860, log);
        }

        /// <summary>Кадр-двойник фото: камера ставится прямо (позиция и направление в системе АДМ, вертикальный угол обзора, размер).</summary>
        static void ShotAt(Camera cam, string dir, string name, Vector3 pos, Vector3 fwd, Vector3 up, float vfov, int w, int h, StringBuilder log)
        {
            var root = M.transform;
            var keepPos = cam.transform.position; var keepRot = cam.transform.rotation; float keepFov = cam.fieldOfView; float keepNear = cam.nearClipPlane;
            cam.transform.SetPositionAndRotation(root.TransformPoint(pos), Quaternion.LookRotation(root.TransformDirection(fwd), root.TransformDirection(up)));
            cam.fieldOfView = vfov; cam.nearClipPlane = 0.02f;
            Progress("кадр " + name);
            foreach (var ds in UnityEngine.Object.FindObjectsByType<DisplayScreen>(FindObjectsSortMode.None)) ds.Refresh();
            var rt = new RenderTexture(w * 3 / 2, h * 3 / 2, 24);
            var prevTarget = cam.targetTexture; var prevActive = RenderTexture.active;
            cam.targetTexture = rt; cam.Render(); var shr = Shrink(rt, w, h); RenderTexture.active = shr;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            cam.targetTexture = prevTarget; RenderTexture.active = prevActive;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex); RenderTexture.ReleaseTemporary(shr); rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            cam.transform.SetPositionAndRotation(keepPos, keepRot); cam.fieldOfView = keepFov; cam.nearClipPlane = keepNear;
            log.Append("PROBE|shots|" + name + "\n");
            Progress("готов " + name);
        }

        /// <summary>Сглаживание уменьшением: MSAA на программном рендере раннера подвешивал отдельные ракурсы (14, 55).</summary>
        static RenderTexture Shrink(RenderTexture rt, int w, int h)
        {
            var d = RenderTexture.GetTemporary(w, h, 0);
            rt.filterMode = FilterMode.Bilinear;
            Graphics.Blit(rt, d);
            return d;
        }

        static void Shot(Camera cam, OrbitCamera o, string dir, string name, float yaw, float pitch, float dist, StringBuilder log, Vector3? offset = null)
        {
            var prevOffset = o.targetOffset;
            if (offset.HasValue) o.targetOffset = offset.Value;
            o.yaw = yaw; o.pitch = pitch; o.distance = dist;
            o.Apply();
            o.targetOffset = prevOffset;
            Progress("кадр " + name);
            foreach (var ds in UnityEngine.Object.FindObjectsByType<DisplayScreen>(FindObjectsSortMode.None)) ds.Refresh();
            foreach (var rd in UnityEngine.Object.FindObjectsByType<RigelDriver>(FindObjectsSortMode.None)) rd.Snap();
            const int w = 1280, h = 720;
            var rt = new RenderTexture(w * 3 / 2, h * 3 / 2, 24);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            var shr = Shrink(rt, w, h); RenderTexture.active = shr;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            RenderTexture.ReleaseTemporary(shr); rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            log.Append("PROBE|shots|" + name + "\n");
            Progress("готов " + name);
        }

        public static void ReloadScene() =>
            EditorSceneManager.OpenScene(AdmV5Builder.ScenePath, OpenSceneMode.Single);
    }
}
