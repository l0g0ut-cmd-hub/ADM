using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Режим «ПНР ГПБ»: АДМ стоит как у клиента до ПНР, инженер делает всё сам, по пунктам инструкции.
    /// Шаги и движения — Resources/Pnr/steps.txt (tools/film/pnr_app.py из сценария ролика). Перед каждым действием время
    /// сценария останавливается и ждёт тапа по нужному предмету или кнопки на панели. Каждый шаг начинается с полного
    /// восстановления сцены, поэтому переходить можно на любой.
    /// </summary>
    public class PnrMode : CueRunner
    {
        public static PnrMode Instance { get; private set; }
        public static bool Active { get; private set; }

        sealed class Gate { public float t, cam; public string[] on; public string label, kind; }
        sealed class Step { public string name, section, text; public readonly List<Cue> setup = new List<Cue>(), cues = new List<Cue>(); public readonly List<Gate> gates = new List<Gate>(); public readonly List<float[]> cam = new List<float[]>(); public float end; }
        const float CamHz = 10f;
        readonly List<Step> _steps = new List<Step>();
        static readonly string[] Props = { "fp_coil", "fp_key", "fp_tie", "fp_box1", "fp_box2", "fp_tbox", "fp_handR", "fp_handL", "fp_pinchR", "fp_pinchL", "fp_finger", "fp_driver", "fp_mark", "fp_row", "fp_phone", "fp_bill", "fp_note", "fp_stopscrew" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { Active = false; if (!AdmClock.Film && Resources.Load<TextAsset>("Pnr/steps") != null) new GameObject("PnrMode").AddComponent<PnrMode>(); }

        // ------------------------------------------------------------------ для панели
        public int Index { get; private set; }
        public int Count => _steps.Count;
        public int Mistakes { get; private set; }
        public bool Hint = true;
        public string Section => Cur.section;
        public string Text => Cur.text;
        public string Note { get; private set; } = "";
        public string Label => _phase == Ph.Wait ? Cur.gates[_g].label : "";
        public readonly List<(string, int)> Sections = new List<(string, int)>();
        Step Cur => _steps[Index];

        // ------------------------------------------------------------------ состояние
        enum Ph { Off, Setup, Play, Wait, Outside, End }
        // _ct — время сценария, _kt — камеры: на остановке она доезжает до нужного вида
        Ph _phase; float _ct, _kt, _fade; int _next, _g; string _typed; bool _fill; int _maiDone; bool _snapped;
        OrbitCamera _orbit; Vector3 _p0; Quaternion _r0; float _f0, _blend, _baseFov; bool _free;
        Vector2 _down; float _downAt; bool _press;

        void Awake()
        {
            Instance = this; Step s = null;
            foreach (var l in Resources.Load<TextAsset>("Pnr/steps").text.Split('\n'))
            {
                if (l.Length < 2) continue; string r = l.Substring(1).TrimEnd('\r');
                switch (l[0])
                {
                    case '@': { var a = r.Split('|'); s = new Step { name = a[0], section = a[1], text = a[2] }; if (_steps.Count == 0 || _steps[_steps.Count - 1].section != s.section) Sections.Add((s.section, _steps.Count)); _steps.Add(s); break; }
                    case '!': { var a = r.Split('|'); s.gates.Add(new Gate { t = F(a[0]), cam = F(a[4]), on = a[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries), label = a[2], kind = a[3] }); break; }
                    case 'S': case 'C': { var a = r.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); int k = r.IndexOf(a[1], StringComparison.Ordinal) + a[1].Length; (l[0] == 'S' ? s.setup : s.cues).Add(new Cue { t = F(a[0]), a = a, rest = r.Substring(k).Trim() }); break; }
                    case 'E': s.end = F(r); break;
                    case 'P': s.cam.Add(Array.ConvertAll(r.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), F)); break;
                }
            }
        }

        IEnumerator Start()
        {
            _m = FindAnyObjectByType<AdmMachine>(); _rd = FindAnyObjectByType<RigelDriver>(); _orbit = FindAnyObjectByType<OrbitCamera>(); _c = Camera.main; _baseFov = _c.fieldOfView;
            yield return null; yield return null; yield return null;
            MaiCables.SetUsb(0); Snapshot(); ShowProps(false);
        }

        // ------------------------------------------------------------------ исходная сцена
        struct Pose { public Transform t, parent; public Vector3 p, s; public Quaternion r; public bool on; }
        readonly List<Pose> _poses = new List<Pose>(); readonly List<(Renderer, bool)> _rends = new List<(Renderer, bool)>(); readonly List<(Behaviour, bool)> _behs = new List<(Behaviour, bool)>();
        readonly Dictionary<Material, (Color, Color)> _mats = new Dictionary<Material, (Color, Color)>();
        protected override void Touch(Material m) { if (!_mats.ContainsKey(m)) _mats[m] = (m.color, m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black); }

        void Snapshot()
        {
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t != transform && t != _c.transform && t.GetComponentInParent<WomanWalker>(true) == null) _poses.Add(new Pose { t = t, parent = t.parent, p = t.localPosition, r = t.localRotation, s = t.localScale, on = t.gameObject.activeSelf });
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) _rends.Add((r, r.forceRenderingOff));
            foreach (var b in FindObjectsByType<AdmComponent>(FindObjectsInactive.Include, FindObjectsSortMode.None)) _behs.Add((b, b.enabled));
            foreach (var b in FindObjectsByType<PanelButton>(FindObjectsInactive.Include, FindObjectsSortMode.None)) _behs.Add((b, b.enabled));
            _snapped = true;
        }

        void ShowProps(bool on) { foreach (var n in Props) try { foreach (var t in All(n)) t.gameObject.SetActive(on); } catch (Exception) { Debug.LogWarning("PNR: нет реквизита " + n); } }

        void Restore()
        {
            foreach (var g in _glows) g.m.SetColor("_EmissionColor", g.e0);
            _glows.Clear(); _moves.Clear(); _taps.Clear(); _hold.Clear(); _ring = null; _ringAng = 0f; _flash = -9f;
            foreach (var o in _made) if (o != null) DestroyImmediate(o);
            _made.Clear(); _names.Clear();
            foreach (var q in _poses) { if (q.t == null) continue; if (q.t.parent != q.parent) q.t.SetParent(q.parent, false); q.t.localPosition = q.p; q.t.localRotation = q.r; q.t.localScale = q.s; if (q.t.gameObject.activeSelf != q.on) q.t.gameObject.SetActive(q.on); }
            foreach (var (r, off) in _rends) if (r != null) r.forceRenderingOff = off;
            foreach (var (b, on) in _behs) if (b != null) b.enabled = on;
            foreach (var kv in _mats) { kv.Key.color = kv.Value.Item1; kv.Key.SetColor("_EmissionColor", kv.Value.Item2); }
            foreach (var se in FindObjectsByType<AdmSensor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) se.ClearFault();
            if (_rd != null) { _rd.enabled = false; _rd.Drive(0f); }
            _m.DismissCollector(); _m.ResetAll(); _m.PowerOnImmediate(); MaiCables.SetUsb(0);
            if (WomanWalker.Instance != null && WomanWalker.Instance.AtSafeOrComing) WomanWalker.Instance.Toggle();
            var ts = TerminalScreen.Instance; if (ts != null) { ts.Power(true); ts.Cash = true; ts.Home(); TerminalPaper.For(ts).Tear(); }
        }

        // ------------------------------------------------------------------ управление
        public void Enter() { if (!_snapped || _steps.Count == 0) return; Active = true; Mistakes = 0; _m.faults?.Clear(); Go(0); }

        public void Exit()
        {
            Restore(); ShowProps(false); if (_rd != null) _rd.enabled = true;
            Active = false; _phase = Ph.Off; _fade = 0f; Note = ""; _c.fieldOfView = _baseFov; _orbit.enabled = true; _orbit.ResetView();
        }

        public void Go(int i)
        {
            if (!Active || i < 0 || i >= _steps.Count) return;
            Index = i; Restore(); _p0 = _c.transform.position; _phase = Ph.Setup; _now = -0.9f; _ct = _kt = 0f; _next = 0; _g = 0; _fill = false; _typed = null; Note = ""; _fade = 1f; _free = false; _orbit.enabled = false; _blend = 1f;
        }

        /// <summary>Сделать ожидаемое действие; typed — клавиша, которую нажал инженер (null — кнопкой на панели).</summary>
        public void Do(string typed)
        {
            if (_phase != Ph.Wait) return; var g = Cur.gates[_g]; Note = "";
            if (g.kind == "mai") { MaiApp.PlugBoard(); _maiDone = MaiApp.ScenarioDone; _phase = Ph.Outside; MaiApp.Open(); return; }
            if (g.kind == "act") { _phase = Ph.Outside; ActForm.Open(); return; }
            _typed = typed; if (typed == null && g.kind == "digit") _fill = true;
            Pass();
        }
        void Pass()
        {
            _g++; _phase = Ph.Play;
            if (_free) { _free = false; _orbit.enabled = false; _p0 = _c.transform.position; _r0 = _c.transform.rotation; _f0 = _c.fieldOfView; _blend = 0f; }
        }

        // ------------------------------------------------------------------ кадр
        void Update()
        {
            if (!Active) return; float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (_phase == Ph.Setup)
            {
                _now += 0.1f; var l = Cur.setup; while (_next < l.Count && l[_next].t <= _now + 1e-4f) Try(l[_next++]);
                Tick(); if (_now >= 0f) { _now = 0f; _next = 0; _phase = Ph.Play; }
                return;
            }
            _fade = Mathf.MoveTowards(_fade, 0f, dt / 0.35f); _now += dt;
            if (_phase == Ph.Outside)
            {
                bool mai = Cur.gates[_g].kind == "mai"; if (mai ? MaiApp.IsOpen : ActForm.IsOpen) return;
                if (!mai || MaiApp.ScenarioDone > _maiDone) Pass(); else { _phase = Ph.Wait; Note = "Сценарий ещё не загружен. Откройте MAI и доведите загрузку до окна об успешном завершении."; }
                return;
            }
            var st = Cur;
            if (_phase == Ph.Play)
            {
                bool stop = _g < st.gates.Count; float lim = stop ? st.gates[_g].t : st.end; _ct = Mathf.Min(_ct + dt, lim);
                while (_next < st.cues.Count && (st.cues[_next].t < _ct || !stop && st.cues[_next].t <= _ct)) Try(st.cues[_next++]);
                if (_ct >= lim)
                {
                    if (stop) { if (_fill && st.gates[_g].kind == "digit") { _typed = null; _g++; } else { _fill = false; _phase = Ph.Wait; } }
                    else if (Index + 1 < _steps.Count) { Tick(); Go(Index + 1); return; }
                    else _phase = Ph.End;
                }
            }
            Tick(); Touches();
        }

        void Try(Cue q)
        {
            try
            {
                if (q.a[1] == "tkey" && q.a[2] == "*") { q = new Cue { t = q.t, a = new[] { q.a[0], "tkey", _typed ?? "1" }, rest = _typed ?? "1" }; _typed = null; }
                Run(q);
            }
            catch (Exception e) { _bad = true; Debug.LogError($"PNR {Cur.name}: «{q.t} {string.Join(" ", q.a, 1, q.a.Length - 1)}»: {e.Message}"); }
        }

        void LateUpdate()
        {
            if (!Active || _phase == Ph.Outside || _phase == Ph.Setup) return;
            if (_pc != null && _pc.transform.position.y > -1f && Time.frameCount % 2 == 0 && _c.enabled) _pc.Render();
            if (_free) return;
            var cam = Cur.cam; _kt = Mathf.Max(_kt, _ct); float want = _phase == Ph.Wait ? Mathf.Max(_kt, Cur.gates[_g].cam) : _kt; _kt = Mathf.MoveTowards(_kt, want, Mathf.Min(Time.unscaledDeltaTime, 0.1f) * 1.5f); float k = Mathf.Clamp(_kt * CamHz, 0f, cam.Count - 1f); int i = Mathf.Min((int)k, cam.Count - 1), j = Mathf.Min(i + 1, cam.Count - 1); k -= i; var a = cam[i]; var b = cam[j];
            float V(int n) => Mathf.Lerp(a[n], b[n], k);
            var p = new Vector3(V(0), V(1), V(2)); float yaw = Mathf.LerpAngle(a[3], b[3], k), pit = V(4), fov = V(5); var r = Quaternion.Euler(pit, yaw, 0f);
            _blend = Mathf.MoveTowards(_blend, 1f, Mathf.Min(Time.unscaledDeltaTime, 0.1f) / 0.6f); float e = Ease(_blend);
            _c.transform.SetPositionAndRotation(Vector3.Lerp(_p0, p, e), Quaternion.Slerp(_r0, r, e)); _c.fieldOfView = Mathf.Lerp(_f0, fov, e);
            // ждём инженера: камера в его руках
            if ((_phase == Ph.Wait || _phase == Ph.End) && _blend >= 1f && _kt >= want) { _orbit.SetPose(p, yaw, pit, V(6)); _orbit.enabled = true; _free = true; }
        }

        // ------------------------------------------------------------------ касания
        void Touches()
        {
            bool dn, up; Vector2 pos;
            if (Input.touchCount > 0) { var t = Input.GetTouch(0); pos = t.position; dn = t.phase == TouchPhase.Began; up = t.phase == TouchPhase.Ended; if (Input.touchCount > 1) _press = false; }
            else { pos = Input.mousePosition; dn = Input.GetMouseButtonDown(0); up = Input.GetMouseButtonUp(0); }
            if (dn) { _press = true; _down = pos; _downAt = Time.unscaledTime; }
            if (!up || !_press) return; _press = false;
            if ((pos - _down).magnitude > Mathf.Max(12f, Screen.height * 0.02f) || Time.unscaledTime - _downAt > 0.45f || _phase != Ph.Wait || DebugHud.IsPointerOverHud(pos)) return;
            var g = Cur.gates[_g]; var ray = _c.ScreenPointToRay(pos); if (g.on.Length == 0) return;
            if (g.kind == "tkey" || g.kind == "digit")
            {
                var k = TerminalLink.KeyAt(ray, 0.013f); if (k == null) return; string n = TerminalLink.KeyName(k, ray), want = g.on[0].Substring(5);
                if (want == "*" ? n.Length == 1 && char.IsDigit(n[0]) : n == want) Do(n); else Wrong(); return;
            }
            if (g.kind == "panel")
            {
                PanelButton best = null; float bd = 0.014f;
                foreach (var b in _m.GetComponentsInChildren<PanelButton>()) { var d = b.transform.position - ray.origin; float al = Vector3.Dot(d, ray.direction), q = (d - ray.direction * al).magnitude; if (al > 0f && q < bd) { bd = q; best = b; } }
                if (best == null) return; if ("key:" + best.key == g.on[0]) Do(null); else Wrong(); return;
            }
            if (Frame(out var f)) { float m = Screen.height * 0.02f; f.xMin -= m; f.xMax += m; f.yMin -= m; f.yMax += m; if (f.Contains(new Vector2(pos.x, Screen.height - pos.y))) { Do(null); return; } }
            Wrong();
        }
        void Wrong() { Mistakes++; Hint = true; Note = "Не то. Нужный предмет в рамке: " + Cur.gates[_g].label.ToLowerInvariant(); }

        /// <summary>Прямоугольник на экране (точки GUI, верх — 0) вокруг того, что нужно нажать.</summary>
        public bool Frame(out Rect r)
        {
            r = default; if (_phase != Ph.Wait) return false; float x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f;
            foreach (var n in Cur.gates[_g].on)
                foreach (var t in Targets(n))
                    foreach (var q in t.GetComponentsInChildren<Renderer>())
                    {
                        if (q.forceRenderingOff || !q.enabled) continue; var b = q.localBounds; var mt = q.transform;
                        for (int i = 0; i < 8; i++)
                        {
                            var w = mt.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))); var s = _c.WorldToScreenPoint(w); if (s.z < 0.02f) continue;
                            x0 = Mathf.Min(x0, s.x); x1 = Mathf.Max(x1, s.x); y0 = Mathf.Min(y0, Screen.height - s.y); y1 = Mathf.Max(y1, Screen.height - s.y);
                        }
                    }
            if (x1 < x0) return false; float e = Screen.height * 0.012f, mn = Screen.height * 0.07f; x0 -= e; x1 += e; y0 -= e; y1 += e;
            if (x1 - x0 < mn) { float c = (x0 + x1) / 2f; x0 = c - mn / 2f; x1 = c + mn / 2f; } if (y1 - y0 < mn) { float c = (y0 + y1) / 2f; y0 = c - mn / 2f; y1 = c + mn / 2f; }
            x0 = Mathf.Max(x0, 2f); y0 = Mathf.Max(y0, 2f); x1 = Mathf.Min(x1, Screen.width - 2f); y1 = Mathf.Min(y1, Screen.height - 2f); if (x1 - x0 < 8f || y1 - y0 < 8f) return false;
            r = Rect.MinMaxRect(x0, y0, x1, y1); return true;
        }

        IEnumerable<Transform> Targets(string n)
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

        void OnGUI()
        {
            if (!Active || _fade <= 0f || MaiApp.IsOpen || ActForm.IsOpen) return;
            GUI.depth = 5; GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0.05f, 0.06f, 0.07f, _fade), 0, 0);
        }

#if ADM_FILM
        /// <summary>Самопроверка в программе съёмки: -pnrtest папка [-pnrfrom n -pnrto n] — пройти шаги кнопкой, снимок на каждой остановке.</summary>
        public static string TestDir() { var a = Environment.GetCommandLineArgs(); for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-pnrtest") return a[i + 1]; return null; }
        static int Arg(string n, int d) { var a = Environment.GetCommandLineArgs(); for (int i = 0; i < a.Length - 1; i++) if (a[i] == n) return int.Parse(a[i + 1]); return d; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void TestBoot() { if (TestDir() != null && Instance != null) Instance.StartCoroutine(Instance.Test(TestDir())); }
        static IEnumerator Shot(string path)
        {
            yield return new WaitForEndOfFrame(); int w = Screen.width, h = Screen.height; var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            var b = t.GetRawTextureData(); using (var f = System.IO.File.Create(path)) { var hd = System.Text.Encoding.ASCII.GetBytes($"P6 {w} {h} 255\n"); f.Write(hd, 0, hd.Length); for (int y = h - 1; y >= 0; y--) f.Write(b, y * w * 3, w * 3); }
            Destroy(t);
        }
        IEnumerator Test(string dir)
        {
            Application.runInBackground = true; QualitySettings.vSyncCount = 0; Time.captureDeltaTime = 0.1f; int from = Arg("-pnrfrom", 0), to = Mathf.Min(Arg("-pnrto", 999), Count - 1); bool pics = Arg("-pics", 1) == 1;
            while (!_snapped) yield return null; yield return null; if (from == 0 && pics) yield return Shot(dir + "/std.ppm"); yield return null; yield return null; Enter(); if (from > 0) Go(from); int last = -1, lg = -1, guard = 0;
            while (Index <= to && guard++ < 2000000)
            {
                yield return null; _c.enabled = _phase == Ph.Wait && _free || _phase == Ph.Outside; if (_phase != Ph.Wait || !_free) { if (_phase == Ph.End) break; if (guard > 200000) { Debug.LogError("PNR завис на " + Cur.name + " " + _phase); break; } continue; }
                guard = 0; var g = Cur.gates[_g];
                if (g.on.Length > 0 && !Frame(out _)) Debug.LogWarning($"PNR {Index} {Cur.name}: предмет «{string.Join(",", g.on)}» не виден на остановке {_g}");
                if (pics && !(g.kind == "digit" && last == Index && lg == _g - 1)) { for (int i = 0; i < 2; i++) yield return null; yield return Shot($"{dir}/{Index:00}_{_g}_{Cur.name}.ppm"); }
                last = Index; lg = _g; if (g.kind == "mai" || g.kind == "act") Pass(); else Do(null);
            }
            Debug.Log($"PNR проверка закончена: {(_bad ? "БЫЛИ ОШИБКИ" : "без ошибок")}"); Application.Quit();
        }
#endif
    }
}
