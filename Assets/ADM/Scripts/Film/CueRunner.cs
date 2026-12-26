using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace Adm
{
    /// <summary>
    /// Исполнитель команд сценария: двигает предметы и узлы сцены по времени _now. Общий для съёмки ролика (FilmDirector)
    /// и для учебного режима «ПНР ГПБ» (PnrMode) — движения в них одни и те же.
    /// </summary>
    public class CueRunner : MonoBehaviour
    {
        protected class Cue { public float t; public string[] a; public string rest; }
        protected static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        protected AdmMachine _m; protected Camera _c; protected RigelDriver _rd; protected float _now; protected bool _bad;
        protected readonly List<GameObject> _made = new List<GameObject>();   // созданное сценарием: чеки в руках, подсветка
        /// <summary>Материал сейчас перекрасят.</summary>
        protected virtual void Touch(Material m) { }

        // ------------------------------------------------------------------ движение узлов
        protected class Move { public Vector3 spinAxis; public float spin; public bool scale, world; public Transform t; public Vector3 p0, p1; public Quaternion r0, r1; public float at, dur; public Action done; public AdmComponent c; }
        protected readonly List<Move> _moves = new List<Move>();
        protected class Turn { public float at, dur, a0, a1; }
        protected Turn _ring; protected float _ringAng;
        protected class Tap { public Transform t; public Vector3 home; public float at, travel; }
        protected readonly List<Tap> _taps = new List<Tap>();

        protected static float Ease(float u) { u = Mathf.Clamp01(u); return u * u * u * (u * (u * 6f - 15f) + 10f); }


        protected sealed class Glow { public Material m; public Color c, e0; public float at, per; public int n; }
        protected readonly List<Glow> _glows = new List<Glow>();


        /// <summary>Маршрут фигуры — плавная кривая вместо ломаной.</summary>
        protected static Vector3[] Smooth(Vector3[] p)
        {
            var r = new List<Vector3>();
            for (int i = 0; i < p.Length - 1; i++)
            {
                Vector3 a = p[Mathf.Max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Mathf.Min(p.Length - 1, i + 2)];
                int n = Mathf.Max(2, Mathf.CeilToInt((c - b).magnitude / 0.12f));
                for (int k = 0; k < n; k++)
                {
                    float u = k / (float)n;
                    r.Add(0.5f * (2f * b + (c - a) * u + (2f * a - 5f * b + 4f * c - d) * u * u + (3f * b - a - 3f * c + d) * u * u * u));
                }
            }
            r.Add(p[p.Length - 1]); return r.ToArray();
        }


        protected WomanWalker Who(string n)
        {
            foreach (var w in FindObjectsByType<WomanWalker>(FindObjectsSortMode.None)) if ((w is CollectorWalker) == (n == "collector")) return w;
            throw new Exception("нет фигуры " + n);
        }

        protected void StartMove(AdmComponent c, float dur)
        {
            c.TargetPose(out var p, out var r); c.enabled = false; _moves.RemoveAll(x => x.c == c);
            _moves.Add(new Move { c = c, t = c.transform, p0 = c.transform.localPosition, r0 = c.transform.localRotation, p1 = p, r1 = r, at = _now, dur = dur });
        }


        protected void Run(Cue q)
        {
            var a = q.a; // a[0] — время, a[1] — команда
            switch (a[1])
            {
                case "do": case "move":   // move узел действие длительность — с плавным ходом; do — без движения
                {
                    var c = _m.Get(a[2]) ?? throw new Exception("нет узла " + a[2]);
                    var act = (ActionType)Enum.Parse(typeof(ActionType), a[3]); var r = _m.Perform(c, act);
                    Debug.Log($"FILM {_now:0.00} {a[2]} {a[3]}: {(r.Success ? "ок" : "ОТКАЗ")} {r.Message}"); if (!r.Success) _bad = true;
                    if (a[1] == "move") StartMove(c, F(a[4]));
                    break;
                }
                case "force":             // force узел open|close|remove|install длительность — только движение, без проверок прошивки
                {
                    var c = _m.Get(a[2]) ?? throw new Exception("нет узла " + a[2]);
                    if (a[3] == "open" || a[3] == "close") c.ForceOpen(a[3] == "open"); else if (a[3] == "lock" || a[3] == "unlock") { c.ForceLocked(a[3] == "lock"); break; } else c.ForceInstalled(a[3] == "install");
                    StartMove(c, F(a[4])); break;
                }
                // --- реквизит: любой предмет сцены по имени
                case "put": { var t = Obj(a[2]); t.position = new Vector3(F(a[3]), F(a[4]), F(a[5])); t.rotation = Quaternion.Euler(F(a[6]), F(a[7]), F(a[8])); break; }   // место и поворот в мире
                case "putat": { var t = Obj(a[2]); var o = Obj(a[3]); t.SetPositionAndRotation(o.TransformPoint(new Vector3(F(a[4]), F(a[5]), F(a[6]))), o.rotation * Quaternion.Euler(F(a[7]), F(a[8]), F(a[9]))); break; }
                case "parent": Obj(a[2]).SetParent(a[3] == "none" ? null : Obj(a[3]), true); break;
                case "go":                // go имя x y z ex ey ez длительность — плавно в точку мира
                {
                    var t = Obj(a[2]); var par = t.parent; Vector3 w = new Vector3(F(a[3]), F(a[4]), F(a[5])); var q0 = Quaternion.Euler(F(a[6]), F(a[7]), F(a[8]));
                    AddMove(t, par != null ? par.InverseTransformPoint(w) : w, par != null ? Quaternion.Inverse(par.rotation) * q0 : q0, F(a[9])); break;
                }
                case "by":                // by имя dx dy dz ex ey ez длительность — сдвиг и доворот в своих осях родителя
                {
                    var t = Obj(a[2]); AddMove(t, t.localPosition + new Vector3(F(a[3]), F(a[4]), F(a[5])), t.localRotation * Quaternion.Euler(F(a[6]), F(a[7]), F(a[8])), F(a[9])); break;
                }
                case "screw":             // screw имя ось(x|y|z) ход_вдоль_оси градусы длительность — вывернуть или завернуть
                {
                    var t = Obj(a[2]); var axv = a[3] == "x" ? Vector3.right : a[3] == "y" ? Vector3.up : Vector3.forward; var m = AddMove(t, t.localPosition + t.localRotation * axv * F(a[4]), t.localRotation, F(a[6])); m.spin = F(a[5]); m.spinAxis = axv; break;
                }
                case "scale": { var t = Obj(a[2]); var m = AddMove(t, new Vector3(F(a[3]), F(a[4]), F(a[5])), t.localRotation, F(a[6])); m.scale = true; m.p0 = t.localScale; break; }
                case "press": foreach (var t in All(a[2])) { _hold.RemoveAll(h => h.t == t); _hold.Add(new Hold { t = t, home = t.localPosition, d = new Vector3(F(a[3]), F(a[4]), F(a[5])), at = _now, hold = F(a[6]) }); } break;   // нажать и отпустить
                case "vis": foreach (var t in All(a[2])) foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = a[3] == "0"; break;
                case "col":               // col объект r g b свечение — лампочки ИБП и т. п.
                    foreach (var t in All(a[2])) foreach (var r in t.GetComponentsInChildren<Renderer>(true)) { var m = r.material; Touch(m); var c = new Color(F(a[3]), F(a[4]), F(a[5])); m.color = c; m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * F(a[6])); }
                    break;
                case "flash":             // flash объект r g b период раз — болт или деталь мигает мягким свечением
                    foreach (var t in All(a[2])) foreach (var r in t.GetComponentsInChildren<Renderer>(true)) { var m = r.material; m.EnableKeyword("_EMISSION"); _glows.Add(new Glow { m = m, c = new Color(F(a[3]), F(a[4]), F(a[5])), e0 = m.GetColor("_EmissionColor"), at = _now, per = F(a[6]), n = (int)F(a[7]) }); }
                    break;
                case "sens":              // sens датчик 0|1|free — палец на концевике: прошивка видит нажатие
                {
                    var se = _m.Get(a[2]).GetComponent<AdmSensor>(); if (a[3] == "free") se.ClearFault(); else se.SetStuck((int)F(a[3])); _m.Evaluate(); break;
                }
                case "over": _m.SetOverride(a[2], a[3]); _m.Evaluate(); break;   // over ключ значение — например validator_state -2: замятие
                case "line": _m.SetLine(a[2], (LineState)Enum.Parse(typeof(LineState), a[3])); _m.Evaluate(); break;
                case "sets": { var fi = typeof(AdmMachine).GetField(a[2], BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance); fi.SetValue(_m, Convert.ChangeType(a[3], fi.FieldType, CultureInfo.InvariantCulture)); break; }
                case "phone":             // phone x y z  цель x y z  длительность: телефон плавно встаёт в точку и смотрит на цель; phone off
                {
                    var t = Obj("fp_phone"); if (a[2] == "off") { t.position = new Vector3(0, -3f, 0); break; }
                    var w = new Vector3(F(a[2]), F(a[3]), F(a[4])); var tg = new Vector3(F(a[5]), F(a[6]), F(a[7])); float d = F(a[8]); PhoneOn();
                    var q0 = Quaternion.LookRotation(tg - w, Mathf.Abs((tg - w).normalized.y) > 0.92f ? Vector3.forward : Vector3.up); var par = t.parent;
                    if (d <= 0f) t.SetPositionAndRotation(w, q0); else AddMove(t, par.InverseTransformPoint(w), Quaternion.Inverse(par.rotation) * q0, d); break;
                }
                case "where": foreach (var t in All(a[2])) Debug.Log(FormattableString.Invariant($"FILM {_now:0.00} где {a[2]}: {t.position.x:0.0000} {t.position.y:0.0000} {t.position.z:0.0000} поворот {t.eulerAngles.x:0.0} {t.eulerAngles.y:0.0} {t.eulerAngles.z:0.0}")); break;
                case "tkey": TerminalScreen.Instance.Press(a[2]); break;    // tkey клавиша — нажать клавишу терминала
                case "term":              // term off|on|boot|home|cash 0/1|admin|settings|pin|ask заголовок|say текст — экран терминала
                {
                    var ts = TerminalScreen.Instance; string v = a.Length > 3 ? q.rest.Substring(a[2].Length).Trim() : "";
                    switch (a[2])
                    {
                        case "off": ts.Power(false); break; case "on": ts.Power(true); break; case "boot": ts.Boot(); break; case "home": ts.Home(); break; case "cash": ts.Cash = v == "1"; ts.Home(); break;
                        case "admin": ts.AdminMenu(); break; case "settings": ts.OpenSettings(); break; case "cashpass": ts.CashPassword(); break; case "crypto": ts.Crypto(); break; case "pin": ts.AskPin(ts.Home); break; case "ask": ts.Ask(v, 16, ts.Home); break; case "say": ts.Say(v, 0, null); break;
                    }
                    break;
                }
                case "paper":             // paper чек мм секунды | paper off — печать чека терминалом
                    if (a[2] == "off") TerminalPaper.For(TerminalScreen.Instance).Tear(); else TerminalPaper.For(TerminalScreen.Instance).Print(a[2], F(a[3]), F(a[4])); break;
                case "sheet": Sheet(a[2], a[3], F(a[4]), F(a[5]), F(a[6]), F(a[7]), F(a[8]), F(a[9])); break;   // sheet имя чек x y z ex ey ez — оторванный чек в кадре
                case "snap": _flash = _now; break;   // снимок: вспышка телефона и моргание экрана
                case "offset": _m.Get(a[2]).removedOffset = new Vector3(F(a[3]), F(a[4]), F(a[5])); break;
                case "shift":             // shift узел x y z длительность — увести снятый узел дальше
                {
                    var c = _m.Get(a[2]); c.removedOffset = new Vector3(F(a[3]), F(a[4]), F(a[5])); StartMove(c, F(a[6])); break;
                }
                case "show": case "hide": foreach (var r in _m.Get(a[2]).GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = a[1] == "hide"; break;
                case "key": foreach (var b in _m.GetComponentsInChildren<PanelButton>(true)) if (b.key == a[2]) { _m.PressPanel(a[2]); if (b.cap != null) { b.enabled = false; Push(b.cap, b.travel); } break; } Debug.Log($"FILM {_now:0.00} клавиша {a[2]}: {_m.LastMessage}"); break;
                case "lockkey":
                    foreach (var t in _m.Get("safe_keypad").GetComponentsInChildren<Transform>(true)) if (t.name == "Key_" + a[2] || t.name == "KeyLabel_" + a[2]) Push(t, 0.0011f);
                    break;
                case "led":               // led G|R 0|1 — индикатор замка
                    foreach (var t in _m.Get("safe_keypad").GetComponentsInChildren<Renderer>(true)) if (t.name == "Led_" + a[2])
                        { var m = t.material; Touch(m); bool on = a[3] == "1"; m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", !on ? Color.black : a[2] == "G" ? new Color(0.1f, 1.6f, 0.25f) : new Color(1.8f, 0.1f, 0.05f)); if (on) m.color = a[2] == "G" ? new Color(0.3f, 1f, 0.4f) : new Color(1f, 0.3f, 0.25f); }
                    break;
                case "bail": { var c = _m.Get("safe_handle"); c.ForceOpen(a[2] == "open"); StartMove(c, F(a[3])); break; }
                case "ring": _ring = new Turn { at = _now, dur = F(a[3]), a0 = _ringAng, a1 = a[2] == "open" ? _rd.ringOpen : a[2] == "close" ? 0f : -F(a[2]) }; break;   // ring open|close|градусы от «заперто» (26 — упёрлась в вкрученный транспортный болт)
                case "walk":              // walk cashier|collector come|leave
                {
                    var w = Who(a[2]);
                    if (w is CollectorWalker) { if (a[3] == "come") _m.Perform(_m.Get(AdmMachine.TerminalId), ActionType.CallCollector); else _m.DismissCollector(); }
                    else if (w.AtSafeOrComing != (a[3] == "come")) w.Toggle();
                    break;
                }
                case "pace": { var w = Who(a[2]); w.moveSpeed = F(a[3]); w.animSpeed = F(a[4]); if (a.Length > 5) w.turnSpeed = F(a[5]); break; }
                case "warp": { var w = Who(a[2]); w.transform.position = new Vector3(F(a[3]), w.transform.position.y, F(a[4])); w.transform.rotation = Quaternion.Euler(0, F(a[5]), 0); break; }
                case "route":             // route фигура safe|office x z x z …
                {
                    var w = Who(a[2]); var l = new List<Vector3>(); for (int i = 4; i + 1 < a.Length; i += 2) l.Add(new Vector3(F(a[i]), 0, F(a[i + 1])));
                    if (a[3] == "safe") w.toSafe = Smooth(l.ToArray()); else w.toOffice = Smooth(l.ToArray()); break;
                }
                case "face": { var w = Who(a[2]); w.faceTarget = new Vector3(F(a[3]), 0, F(a[4])); break; }
                case "screen": _m.GetType().GetProperty("ServiceScreen").SetValue(_m, (int)F(a[2])); break;
                case "menu": _m.Menu.Tick(F(a[2])); break;     // ускорить ожидание (печать чека и т. п.)
                case "usb": MaiCables.SetUsb((int)F(a[2])); break;
                case "glow":              // glow объект яркость — яркость собственного свечения экрана
                    foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.name == a[2] && r.material.HasProperty("_EmissionColor")) r.material.SetColor("_EmissionColor", new Color(F(a[3]), F(a[3]), F(a[3])));
                    break;
                case "ambient": RenderSettings.ambientSkyColor *= F(a[2]); RenderSettings.ambientEquatorColor *= F(a[2]); RenderSettings.ambientGroundColor *= F(a[2]); break;
                case "reflect": RenderSettings.reflectionIntensity = F(a[2]); break;
                case "shadow": QualitySettings.shadowDistance = F(a[2]); QualitySettings.shadowCascades = (int)F(a[3]); break;
                case "spot":              // spot имя x y z цель x y z дальность угол яркость r g b тень
                {
                    var g = new GameObject(a[2]); _made.Add(g); var l = g.AddComponent<Light>(); var p = new Vector3(F(a[3]), F(a[4]), F(a[5]));
                    g.transform.SetPositionAndRotation(p, Quaternion.LookRotation(new Vector3(F(a[6]), F(a[7]), F(a[8])) - p)); l.type = LightType.Spot;
                    l.range = F(a[9]); l.spotAngle = F(a[10]); l.innerSpotAngle = l.spotAngle * 0.5f; l.intensity = F(a[11]); l.color = new Color(F(a[12]), F(a[13]), F(a[14])); l.renderMode = LightRenderMode.ForcePixel;
                    float sh = F(a[15]); l.shadows = sh > 0f ? LightShadows.Soft : LightShadows.None; l.shadowStrength = sh; l.shadowResolution = LightShadowResolution.VeryHigh; l.shadowBias = 0.01f; l.shadowNormalBias = 0.15f; l.shadowNearPlane = 0.2f;
                    break;
                }
                case "aniso": QualitySettings.anisotropicFiltering = (AnisotropicFiltering)(int)F(a[2]); break;   // 0 нет, 1 по настройке текстуры, 2 везде
                case "lightmode": foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.name.Replace(" ", "") == a[2]) l.renderMode = a[3] == "vertex" ? LightRenderMode.ForceVertex : LightRenderMode.ForcePixel; break;
                case "shadowres": foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.name.Replace(" ", "") == a[2]) l.shadowCustomResolution = (int)F(a[3]); break;
                case "mip": foreach (var t in Resources.FindObjectsOfTypeAll<Texture2D>()) if (t.name.Contains(a[2])) t.anisoLevel = (int)F(a[3]); break;
                case "bias": foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.name.Replace(" ", "") == a[2]) { l.shadowBias = F(a[3]); l.shadowNormalBias = F(a[4]); } break;
                case "off": foreach (var t in Resources.FindObjectsOfTypeAll<Transform>()) if (t.name == a[2] && t.gameObject.scene.IsValid()) foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true; break;
                case "light": foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.name.Replace(" ", "") == a[2]) l.intensity = F(a[3]); break;
                default: Extra(q); break;
            }
        }

        /// <summary>Команды, которые понимает только наследник.</summary>
        protected virtual void Extra(Cue q) => throw new Exception("неизвестная команда");


        // ------------------------------------------------------------------ реквизит
        protected class Hold { public Transform t; public Vector3 home, d; public float at, hold; }
        protected readonly List<Hold> _hold = new List<Hold>();
        protected readonly Dictionary<string, List<Transform>> _names = new Dictionary<string, List<Transform>>();
        protected List<Transform> All(string n)
        {
            if (_names.TryGetValue(n, out var l)) return l;
            // имя или путь «узел/деталь»: деталь ищется внутри узла
            l = new List<Transform>(); int sl = n.IndexOf('/'); string own = sl < 0 ? null : n.Substring(0, sl), nm = sl < 0 ? n : n.Substring(sl + 1);
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (t.name != nm || !t.gameObject.scene.IsValid()) continue;
                if (own != null) { var q = t.parent; while (q != null && q.name != own) q = q.parent; if (q == null) continue; }
                l.Add(t);
            }
            if (l.Count == 0) throw new Exception("нет предмета " + n); return _names[n] = l;
        }
        /// <summary>Оторванный чек: ширина по X, верх чека по +Y, лицом в −Z, слегка выгнут после рулона.</summary>
        protected void Sheet(string name, string what, float x, float y, float z, float ex, float ey, float ez)
        {
            var g = new GameObject(name); _made.Add(g); g.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(ex, ey, ez)); var mat = TerminalPaper.Sheet(what, out float mm); const int N = 40; float L = mm * 0.001f, w = 0.0285f, c = 0.10f * L;
            var v = new Vector3[(N + 1) * 4]; var uv = new Vector2[v.Length]; var t = new int[N * 12];
            for (int i = 0; i <= N; i++) { float f = i / (float)N, h = f - 0.5f; for (int k = 0; k < 4; k++) { v[i * 4 + k] = new Vector3(k % 2 == 0 ? -w : w, h * L, -c * (0.25f - h * h)); uv[i * 4 + k] = k < 2 ? new Vector2(k, f) : new Vector2(0.01f, 0.5f); } }
            for (int i = 0; i < N; i++) { int b = i * 4, o = i * 12; t[o] = b; t[o + 1] = b + 4; t[o + 2] = b + 1; t[o + 3] = b + 1; t[o + 4] = b + 4; t[o + 5] = b + 5; t[o + 6] = b + 2; t[o + 7] = b + 3; t[o + 8] = b + 6; t[o + 9] = b + 3; t[o + 10] = b + 7; t[o + 11] = b + 6; }
            var m = new Mesh { vertices = v, uv = uv, triangles = t }; m.RecalculateNormals(); g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }
        protected Transform Obj(string n)   // узел АДМ сам держит своё место — в съёмке его ведём мы
        {
            var t = All(n)[0]; var c = t.GetComponent<AdmComponent>(); if (c != null) c.enabled = false; return t;
        }
        protected Move AddMove(Transform t, Vector3 p, Quaternion r, float dur)
        {
            _moves.RemoveAll(x => x.t == t); var m = new Move { t = t, p0 = t.localPosition, r0 = t.localRotation, p1 = p, r1 = r, at = _now, dur = Mathf.Max(dur, 0.001f) }; _moves.Add(m); return m;
        }

        protected Camera _pc; RenderTexture _prt; Material _pm; Light _pl; protected float _flash = -9f;
        protected void PhoneOn()
        {
            if (_pc != null) return;
            var ph = Obj("fp_phone"); _prt = Rt(828, 1050); var g = new GameObject("PhoneCam"); g.transform.SetParent(ph, false); g.transform.localPosition = new Vector3(0, 0, 0.0060f);
            _pc = g.AddComponent<Camera>(); _pc.CopyFrom(_c); g.transform.localPosition = new Vector3(0, 0, 0.0060f); g.transform.localRotation = Quaternion.identity; _pc.targetTexture = _prt; _pc.enabled = false; _pc.nearClipPlane = 0.015f; _pc.fieldOfView = 44f; _pc.aspect = 828f / 1050f; _pc.depthTextureMode = DepthTextureMode.None; _pc.RemoveAllCommandBuffers();
            foreach (var r in Obj("fp_phonescreen").GetComponentsInChildren<Renderer>(true)) { _pm = r.material; _pm.color = Color.black; _pm.SetFloat("_Glossiness", 0f); _pm.SetFloat("_SpecularHighlights", 0f); _pm.SetFloat("_GlossyReflections", 0f); _pm.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); _pm.EnableKeyword("_GLOSSYREFLECTIONS_OFF"); _pm.EnableKeyword("_EMISSION"); _pm.SetTexture("_EmissionMap", _prt); _pm.SetColor("_EmissionColor", Color.white * 0.95f); }
            var l = new GameObject("PhoneFlash"); l.transform.SetParent(g.transform, false); _pl = l.AddComponent<Light>(); _pl.type = LightType.Spot; _pl.spotAngle = 95f; _pl.range = 1.6f; _pl.intensity = 0f; _pl.color = new Color(1f, 0.98f, 0.94f); _pl.renderMode = LightRenderMode.ForcePixel; _pl.shadows = LightShadows.None;
        }
        protected void PhoneTick()
        {
            for (int i = _hold.Count - 1; i >= 0; i--)
            {
                var h = _hold[i]; float u = _now - h.at, k = u < 0.28f ? Ease(u / 0.28f) : u < 0.28f + h.hold ? 1f : 1f - Ease((u - 0.28f - h.hold) / 0.28f);
                h.t.localPosition = h.home + h.d * k; if (u >= h.hold + 0.56f) { h.t.localPosition = h.home; _hold.RemoveAt(i); }
            }
            if (_pc == null) return;
            float f = _now - _flash; _pl.intensity = f < 0f || f > 0.30f ? 0f : 3.2f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(f / 0.30f));
            // затвор: экран на миг белеет и показывает снятый кадр
            float w = f >= 0f && f < 0.34f ? Mathf.Sin(Mathf.PI * f / 0.34f) : 0f; _pm.SetColor("_EmissionColor", Color.white * (0.95f + 1.6f * w));
        }

        protected void Push(Transform t, float travel) { foreach (var x in _taps) if (x.t == t) return; _taps.Add(new Tap { t = t, home = t.localPosition, at = _now, travel = travel }); }


        protected static RenderTexture Rt(int w, int h) => new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { useMipMap = true, autoGenerateMips = true, anisoLevel = 9, filterMode = FilterMode.Trilinear };

        /// <summary>Кадр всех движений по времени _now.</summary>
        protected void Tick()
        {
            for (int i = _moves.Count - 1; i >= 0; i--)
            {
                var v = _moves[i]; float u = (_now - v.at) / v.dur, k = Ease(u);
                if (v.scale) v.t.localScale = Vector3.LerpUnclamped(v.p0, v.p1, k);
                else
                {
                    v.t.localPosition = Vector3.LerpUnclamped(v.p0, v.p1, k);
                    v.t.localRotation = v.spin != 0f ? v.r0 * Quaternion.AngleAxis(v.spin * k, v.spinAxis) : Quaternion.Slerp(v.r0, v.r1, k);
                }
                if (u >= 1f) { _moves.RemoveAt(i); v.done?.Invoke(); }
            }
            PhoneTick();
            for (int i = _glows.Count - 1; i >= 0; i--) { var v = _glows[i]; float u = (_now - v.at) / v.per; bool end = u >= v.n; v.m.SetColor("_EmissionColor", end ? v.e0 : v.e0 + v.c * (0.5f - 0.5f * Mathf.Cos(u * 2f * Mathf.PI))); if (end) _glows.RemoveAt(i); }
            if (_ring != null) { _ringAng = Mathf.Lerp(_ring.a0, _ring.a1, Ease((_now - _ring.at) / _ring.dur)); _rd.Drive(_ringAng); }
            for (int i = _taps.Count - 1; i >= 0; i--)
            {
                var v = _taps[i]; float u = (_now - v.at) / 0.3f;
                v.t.localPosition = v.home + new Vector3(0, 0, v.travel * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u)));
                if (u >= 1f) { v.t.localPosition = v.home; _taps.RemoveAt(i); }
            }
        }

        /// <summary>Прямоугольник на кадре W×H вокруг предметов (верх кадра — 0). «LCD:строка,с,по» — знаки на экране АДМ.</summary>
        protected bool Project(string[] names, float W, float H, out float x0, out float y0, out float x1, out float y1)
        {
            float ax = 1e9f, ay = 1e9f, bx = -1e9f, by = -1e9f; float ty = Mathf.Tan(_c.fieldOfView * Mathf.Deg2Rad / 2f), tx = ty * W / H; var ct = _c.transform;
            void Pt(Vector3 w)
            {
                var s = ct.InverseTransformPoint(w); if (s.z < 0.02f) return; float X = (s.x / s.z / tx + 1f) * W / 2f, Y = (1f - s.y / s.z / ty) * H / 2f;
                ax = Mathf.Min(ax, X); bx = Mathf.Max(bx, X); ay = Mathf.Min(ay, Y); by = Mathf.Max(by, Y);
            }
            foreach (var n0 in names)
            {
                if (n0.StartsWith("ROW:"))   // ROW:лента_с_по_слева_справа — кусок чека в долях от верха и левого края
                {
                    var a = n0.Substring(4).Split('/'); var mf = All(a[0])[0].GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue; var vs = mf.sharedMesh.vertices; var uv = mf.sharedMesh.uv;
                    foreach (var v in new[] { 1f - F(a[1]), 1f - (F(a[1]) + F(a[2])) / 2f, 1f - F(a[2]) })
                        for (int i = 0; i + 5 < vs.Length; i += 4)
                        {
                            float p = uv[i].y, q = uv[i + 4].y; if ((v - p) * (v - q) > 0f || p == q) continue; float k = (v - p) / (q - p); Vector3 l = Vector3.Lerp(vs[i], vs[i + 4], k), r = Vector3.Lerp(vs[i + 1], vs[i + 5], k);
                            Pt(mf.transform.TransformPoint(Vector3.Lerp(l, r, F(a[3])))); Pt(mf.transform.TransformPoint(Vector3.Lerp(l, r, F(a[4])))); break;
                        }
                    continue;
                }
                string n = n0; float u0 = 0, u1 = 1, v0 = 0, v1 = 1; bool part = n.StartsWith("LCD:");
                if (part) { var a = n.Substring(4).Split('_'); u0 = F(a[1]) / 21f; u1 = (F(a[2]) + 1) / 21f; v1 = 1f - F(a[0]) / 8f; v0 = v1 - 1f / 8f; n = "LCD"; }
                foreach (var t in Targets(n))
                    foreach (var q in t.GetComponentsInChildren<Renderer>())
                    {
                        if (q.forceRenderingOff || !q.enabled) continue; var b = q.localBounds; var mt = q.transform;
                        if (part) { if (q.transform != t) continue; for (int i = 0; i < 4; i++) Pt(mt.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3(((i & 1) == 0 ? u0 : u1) * 2 - 1, ((i & 2) == 0 ? v0 : v1) * 2 - 1, 0)))); continue; }
                        for (int i = 0; i < 8; i++) Pt(mt.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
                    }
            }
            x0 = ax; y0 = ay; x1 = bx; y1 = by; return bx > ax;
        }

        protected IEnumerable<Transform> Targets(string n)
        {
            if (n.StartsWith("key:")) { foreach (var b in _m.GetComponentsInChildren<PanelButton>()) if (b.key == n.Substring(4)) yield return b.cap != null ? b.cap : b.transform; yield break; }
            if (n == "TKey_*") { foreach (Transform t in TerminalScreen.Instance.transform) if (t.name.Length == 6 && t.name.StartsWith("TKey_") && char.IsDigit(t.name[5])) yield return t; yield break; }
            if (n == "TKey_f2" || n == "TKey_f3") n = "TKey_f23";
            if (n == "LCD") { if (DisplayScreen.Instance != null) yield return DisplayScreen.Instance.transform; yield break; }
            // штекеры кабеля USB: A — у ноутбука, B — у контроллера
            if (n == "USB_A" || n == "USB_B")
            {
                var u = GameObject.Find("USB_Line"); if (u == null) yield break;
                foreach (var q in u.GetComponentsInChildren<Renderer>()) if (q.gameObject != u && (q.bounds.center.x < -0.5f) == (n == "USB_A")) yield return q.transform;
                yield break;
            }
            var c = _m.Get(n); if (c != null) { yield return c.transform; yield break; }
            List<Transform> l = null; try { l = All(n); } catch (Exception) { }
            if (l != null) foreach (var t in l) if (t != null) yield return t;
        }
    }
}
