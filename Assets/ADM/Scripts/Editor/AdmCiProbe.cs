using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Adm.EditorTools
{
    /// <summary>
    /// Проверки в CI без запуска игры:
    ///  1) логика — каждая неисправность из каталога проходится по своей эталонной процедуре;
    ///  2) кадры сцены с нескольких ракурсов и в разных состояниях (build/shots).
    /// Строки отчёта начинаются с PROBE| и попадают в build/probe.txt (ветка apk-latest).
    /// </summary>
    public static class AdmCiProbe
    {
        public static int RunLogic(StringBuilder log)
        {
            int failed = 0;
            var machine = UnityEngine.Object.FindAnyObjectByType<AdmMachine>();
            if (machine == null) { log.Append("PROBE|logic|FAIL нет AdmMachine в сцене\n"); return 1; }
            machine.bootSeconds = 0f;
            machine.Init();
            var fm = machine.faults;

            FaultDefinition resolved = null;
            Action<FaultDefinition> onResolved = f => resolved = f;
            AdmEvents.FaultResolved += onResolved;
            try
            {
                foreach (var f in fm.catalog)
                {
                    resolved = null;
                    machine.ResetAll();
                    machine.SetPowerImmediate(true);
                    fm.Inject(f);
                    var err = new List<string>();
                    if (machine.State != MachineState.Error) err.Add("после внедрения машина не в ошибке: " + machine.State);

                    if (f.procedure == null) err.Add("нет процедуры");
                    else
                    {
                        int i = 0;
                        foreach (var s in f.procedure.steps)
                        {
                            i++;
                            var c = machine.Get(s.componentId);
                            if (c == null) { err.Add($"шаг {i}: нет узла {s.componentId}"); break; }
                            var r = machine.Perform(c, s.action);
                            if (!r.Success && !s.optional) { err.Add($"шаг {i} {s.action}→{s.componentId}: {r.Message}"); break; }
                        }
                    }
                    if (resolved != f) err.Add($"не устранена; дисплей «{machine.DisplayCode} {machine.DisplayText}»");
                    if (machine.State != MachineState.Idle) err.Add("итоговое состояние " + machine.State);

                    if (err.Count == 0) log.Append($"PROBE|logic|OK {f.id} ({f.displayCode})\n");
                    else { failed++; log.Append($"PROBE|logic|FAIL {f.id}: {string.Join("; ", err)}\n"); }
                }

                // Отрицательная проверка: снятие валидатора под напряжением должно считаться нарушением ТБ
                machine.ResetAll();
                machine.SetPowerImmediate(true);
                var door = machine.Get("service_door");
                var val = machine.Get("validator");
                if (door != null && val != null)
                {
                    machine.Perform(door, ActionType.Unlock);
                    machine.Perform(door, ActionType.Open);
                    var r = machine.Perform(val, ActionType.Disconnect);
                    if (r.SafetyViolation) log.Append("PROBE|logic|OK ТБ: отключение под напряжением запрещено\n");
                    else { failed++; log.Append("PROBE|logic|FAIL ТБ не сработала: " + r.Message + "\n"); }
                }
            }
            finally
            {
                AdmEvents.FaultResolved -= onResolved;
                machine.ResetAll();
            }
            log.Append($"PROBE|logic|итог: провалов {failed}\n");
            return failed;
        }

        public static void Shots(string dir, StringBuilder log)
        {
            Directory.CreateDirectory(dir);
            var orbit = UnityEngine.Object.FindAnyObjectByType<OrbitCamera>();
            var machine = UnityEngine.Object.FindAnyObjectByType<AdmMachine>();
            if (orbit == null || machine == null) { log.Append("PROBE|shots|нет камеры или машины\n"); return; }
            var cam = orbit.GetComponent<Camera>();
            machine.Init();

            Shot(cam, orbit, dir, "01_front", 15, 15, 1.5f, log);
            Shot(cam, orbit, dir, "02_side", 70, 20, 1.5f, log);
            Shot(cam, orbit, dir, "03_back", 200, 20, 1.5f, log);
            Shot(cam, orbit, dir, "04_top", 20, 60, 1.4f, log);

            // Открытые двери и извлечённые узлы — позы ставим напрямую (Update в редакторе не идёт)
            foreach (var c in machine.Components)
            {
                var d = c.definition;
                if (d == null) continue;
                if (d.openable) c.transform.localRotation *= Quaternion.AngleAxis(c.openAngle, c.hingeAxis);
            }
            Shot(cam, orbit, dir, "05_doors_open", 25, 18, 1.4f, log);
            foreach (var c in machine.Components)
                if (c.definition != null && c.definition.removable) c.transform.localPosition += c.removedOffset;
            Shot(cam, orbit, dir, "06_parts_out", 35, 22, 1.8f, log);
        }

        static void Shot(Camera cam, OrbitCamera o, string dir, string name, float yaw, float pitch, float dist, StringBuilder log)
        {
            o.yaw = yaw; o.pitch = pitch; o.distance = dist;
            o.Apply();
            const int w = 1280, h = 720;
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 4 };
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            log.Append("PROBE|shots|" + name + "\n");
        }

        /// <summary>Вернуть сцену в сохранённое состояние после проверок.</summary>
        public static void ReloadScene() =>
            EditorSceneManager.OpenScene(PlaceholderSceneBuilder.ScenePath, OpenSceneMode.Single);
    }
}
