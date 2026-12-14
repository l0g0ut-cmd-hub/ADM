using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Adm.EditorTools
{
    /// <summary>
    /// Импорт неисправностей из базы знаний docs/kb/faults.json в ассеты FaultDefinition.
    /// Блок sim каждой причины превращается в эффекты модели. Чего модель пока не умеет — причина
    /// пропускается и попадает в отчёт (build/probe.txt в CI), а не подменяется молча.
    /// </summary>
    public static class KbImporter
    {
        public const string OutDir = "Assets/ADM/Data/Faults";

        public static string KbDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../docs/kb"));

        static readonly Dictionary<string, string> Alias = new Dictionary<string, string>
        {
            { "service_latch", "sens_service_zone" },
            { "sens_end_plate", "end_plate" },
            { "validator.ST2", "validator" },
            { "validator.switches", "validator" },
        };

        [MenuItem("ADM/Import Knowledge Base", priority = 5)]
        public static void ImportMenu()
        {
            var sb = new StringBuilder();
            var ids = new HashSet<string>(AdmV5Builder.ComponentIds());
            var list = Import(ids, sb);
            Debug.Log($"[ADM] Импортировано неисправностей: {list.Count}\n{sb}");
        }

        public static List<FaultDefinition> Import(HashSet<string> knownIds, StringBuilder report)
        {
            var path = Path.Combine(KbDir, "faults.json");
            var root = (Dictionary<string, object>)MiniJson.Parse(File.ReadAllText(path));
            var common = root.O("common");

            if (AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.DeleteAsset(OutDir);
            Directory.CreateDirectory(OutDir);
            AssetDatabase.Refresh();

            var result = new List<FaultDefinition>();
            int causesOk = 0, causesSkipped = 0;
            foreach (Dictionary<string, object> f in root.A("faults"))
            {
                var def = ScriptableObject.CreateInstance<FaultDefinition>();
                def.id = f.S("id");
                def.title = f.S("title");
                def.group = f.S("group");
                def.collectorRequired = f.B("collector_required");
                foreach (var s in Strs(f.A("screen"))) def.screen.Add(s);
                foreach (var s in Strs(f.A("tools"))) def.tools.Add(s);
                foreach (var s in Strs(f.A("docs"))) def.docs.Add(s);
                foreach (var s in StepTexts(f.A("diagnose"), common)) def.diagnoseSteps.Add(s);
                foreach (var s in StepTexts(f.A("after"), common)) def.afterSteps.Add(s);
                var codes = f.O("codes");
                def.blockCode = FirstInt(codes, "block");
                int? vsCode = codes != null && codes.ContainsKey("validator_state") ? FirstInt(codes, "validator_state") : (int?)null;

                foreach (Dictionary<string, object> c in f.A("causes"))
                {
                    var cause = new FaultCause { id = c.S("id"), title = c.S("title") };
                    foreach (var s in StepTexts(c.A("fix"), common)) cause.fixSteps.Add(s);
                    foreach (var p in Strs(c.A("parts"))) cause.parts.Add(p);
                    string why = BuildEffects(c, cause, knownIds, vsCode);
                    if (why != null) { causesSkipped++; report.Append($"PROBE|kb|skip {def.id}/{cause.id}: {why}\n"); continue; }
                    def.causes.Add(cause);
                    causesOk++;
                }
                if (def.causes.Count == 0) { report.Append($"PROBE|kb|skip fault {def.id}: нет поддерживаемых причин\n"); continue; }
                AssetDatabase.CreateAsset(def, $"{OutDir}/FLT_{def.id}.asset");
                result.Add(def);
            }
            AssetDatabase.SaveAssets();
            report.Append($"PROBE|kb|импорт: неисправностей {result.Count}, причин {causesOk}, пропущено причин {causesSkipped}\n");
            return result;
        }

        /// <summary>Заполнить эффекты причины. Возвращает текст «почему не поддержано» или null.</summary>
        static string BuildEffects(Dictionary<string, object> c, FaultCause cause, HashSet<string> known, int? vsCode)
        {
            var sim = c.O("sim");
            if (sim == null) return "нет блока sim";
            var fx = cause.effects;

            var comp = sim.O("component");
            if (comp != null)
                foreach (var kv in comp)
                {
                    var id = Map(kv.Key);
                    if (!known.Contains(id)) return $"узел {kv.Key} не смоделирован";
                    var cond = ParseCondition(Convert.ToString(kv.Value, CultureInfo.InvariantCulture));
                    if (cond == null) return $"состояние {kv.Value} не поддерживается";
                    fx.Add(new CauseEffect { kind = EffectKind.Condition, target = id, condition = cond.Value });
                }

            var stuck = sim.O("sensor_stuck");
            if (stuck != null)
                foreach (var kv in stuck)
                {
                    var id = Map(kv.Key);
                    if (!known.Contains(id)) return $"датчик {kv.Key} не смоделирован";
                    fx.Add(new CauseEffect
                    {
                        kind = EffectKind.SensorStuck, target = id, stuckValue = Convert.ToInt32(kv.Value, CultureInfo.InvariantCulture),
                        condition = sim.ContainsKey("adjustable") ? ComponentCondition.Misaligned : ComponentCondition.Damaged
                    });
                }

            foreach (var key in new[] { "cable", "board_input" })
            {
                var lines = sim.O(key);
                if (lines == null) continue;
                foreach (var kv in lines)
                {
                    var st = ParseLine(Convert.ToString(kv.Value, CultureInfo.InvariantCulture));
                    if (st == null) return $"линия {kv.Key}={kv.Value} не поддерживается";
                    if (kv.Key.StartsWith("display.") || kv.Key.StartsWith("DF-PI")) return $"линия {kv.Key} не смоделирована";
                    fx.Add(new CauseEffect { kind = EffectKind.Line, target = kv.Key, line = st.Value });
                }
            }

            var meas = sim.O("measure");
            if (meas != null)
                foreach (var kv in meas)
                {
                    var target = Map(kv.Key);
                    if (kv.Value is Dictionary<string, object> vals)
                    {
                        foreach (var v in vals)
                        {
                            fx.Add(Ov($"measure.{target}.{v.Key}", Num(v.Value), "fix:" + target.Split('.')[0]));
                            if (target == "mainboard" && v.Key == "XP11" && Convert.ToDouble(v.Value, CultureInfo.InvariantCulture) < 1)
                                fx.Add(new CauseEffect { kind = EffectKind.Line, target = "XP11", line = LineState.Dead });
                        }
                    }
                    else
                    {
                        if (target.StartsWith("mainboard.") && Convert.ToDouble(kv.Value, CultureInfo.InvariantCulture) < 1)
                        {
                            fx.Add(new CauseEffect { kind = EffectKind.Line, target = target.Substring(10), line = LineState.Dead });
                            fx.Add(Ov("measure." + target, Num(kv.Value), "fix:mainboard"));
                        }
                        else fx.Add(Ov("measure." + target, Num(kv.Value), "fix:" + target.Split('.')[0]));
                    }
                }

            bool hasPhysical() => fx.Any(e => e.kind != EffectKind.Override);
            bool onValidator() => fx.Any(e => (e.kind == EffectKind.Condition) && e.target == "validator");

            var selftest = sim.S("selftest");
            bool lineOnValidator = fx.Any(e => e.kind == EffectKind.Line && e.target == "XP21");
            if (selftest != null && !lineOnValidator)
            {
                fx.Add(Ov("selftest", selftest, selftest == "70" ? "calibrate" : "fix:validator"));
                if (selftest != "70" && !hasPhysical())
                    fx.Add(new CauseEffect { kind = EffectKind.Condition, target = "validator", condition = ComponentCondition.Damaged });
            }
            var vsens = sim.O("validator_sensors");
            if (vsens != null) foreach (var kv in vsens) fx.Add(Ov(kv.Key, Num(kv.Value), "fix:validator"));

            if (sim.ContainsKey("validator_state"))
            {
                bool cycle = sim.S("clears_on") == "power_cycle";
                fx.Add(Ov("validator_state", sim.S("validator_state"), cycle ? "power_cycle" : "fix:validator"));
                if (!cycle && !onValidator())
                    fx.Add(new CauseEffect { kind = EffectKind.Condition, target = "validator", condition = ComponentCondition.Damaged });
            }
            else if (vsCode.HasValue)
            {
                // Симптом неисправности — код состояния валидатора из инструкции
                var t = fx.FirstOrDefault(e => e.kind == EffectKind.Condition &&
                    (e.target == "validator" || e.target == "pedestal" || e.target == "carriage" || e.target == "validator_rear_cover"));
                if (t != null) fx.Add(Ov("validator_state", vsCode.Value.ToString(CultureInfo.InvariantCulture), "fix:" + t.target));
            }

            if (sim.ContainsKey("block")) fx.Add(Ov("block", sim.S("block"), null));
            var flash = sim.A("flash");
            if (flash != null) fx.Add(Ov("flash", string.Join(",", flash.Select(x => Convert.ToString(x, CultureInfo.InvariantCulture))), null));

            // Причина без физического эффекта: состояние узла выводим из первого ремонтного шага
            if (!hasPhysical())
            {
                foreach (Dictionary<string, object> step in (c.A("fix") ?? new List<object>()).OfType<Dictionary<string, object>>())
                {
                    ComponentCondition? cond = null;
                    switch (step.S("a"))
                    {
                        case "replace": cond = ComponentCondition.Damaged; break;
                        case "adjust": cond = ComponentCondition.Misaligned; break;
                        case "clean": cond = ComponentCondition.Dirty; break;
                        case "clear_jam": cond = ComponentCondition.Jammed; break;
                    }
                    if (cond == null) continue;
                    var id = Map(step.S("t"));
                    if (!known.Contains(id)) return $"узел {step.S("t")} не смоделирован";
                    fx.Add(new CauseEffect { kind = EffectKind.Condition, target = id, condition = cond.Value });
                    break;
                }
            }
            if (fx.Count == 0) return "нет эффектов";
            return null;
        }

        static CauseEffect Ov(string key, string value, string clearOn) =>
            new CauseEffect { kind = EffectKind.Override, key = key, value = value, target = clearOn };

        static string Num(object v) => v is double d ? d.ToString("0.##", CultureInfo.GetCultureInfo("ru-RU")) : Convert.ToString(v, CultureInfo.InvariantCulture);

        static string Map(string id) => id != null && Alias.TryGetValue(id, out var m) ? m : id;

        static ComponentCondition? ParseCondition(string s)
        {
            switch (s)
            {
                case "Ok": return ComponentCondition.Ok;
                case "Jammed": return ComponentCondition.Jammed;
                case "Dirty": return ComponentCondition.Dirty;
                case "Damaged": case "Dead": return ComponentCondition.Damaged;
                case "Misaligned": case "switches_usb": return ComponentCondition.Misaligned;
            }
            return null;
        }

        static LineState? ParseLine(string s)
        {
            switch (s)
            {
                case "broken": return LineState.Broken;
                case "loose": return LineState.Loose;
                case "unplugged": return LineState.Unplugged;
                case "dead": return LineState.Dead;
            }
            return null;
        }

        static int FirstInt(Dictionary<string, object> d, string k)
        {
            if (d == null || !d.TryGetValue(k, out var v) || v == null) return 0;
            if (v is List<object> l) v = l.Count > 0 ? l[0] : null;
            if (v is double x) return (int)x;
            return 0;
        }

        static IEnumerable<string> Strs(List<object> l)
        {
            if (l == null) yield break;
            foreach (var x in l) if (x is string s) yield return s;
        }

        static readonly Dictionary<string, string> CommonText = new Dictionary<string, string>
        {
            { "common.power_cycle_off", "Выключите АДМ кнопкой на ИБП" },
            { "common.power_cycle_on", "Включите АДМ кнопкой на ИБП, дождитесь «ГОТОВ К РАБОТЕ»" },
            { "common.jam_paperwork", "Замятые банкноты — через сервисное внесение; акт устранения замятия" },
            { "common.start", "Карта сервиса, выдвинуть сервисную зону, снять логи" },
        };

        static IEnumerable<string> StepTexts(List<object> l, Dictionary<string, object> common)
        {
            if (l == null) yield break;
            foreach (var x in l)
            {
                if (x is string s) { yield return CommonText.TryGetValue(s, out var t) ? t : s; continue; }
                if (x is Dictionary<string, object> d && d.S("text") != null) yield return d.S("text");
            }
        }
    }
}
