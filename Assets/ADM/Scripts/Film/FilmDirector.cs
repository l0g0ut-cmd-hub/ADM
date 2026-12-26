#if ADM_FILM || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Adm
{
    /// <summary>
    /// Съёмка ролика: программа сама играет сценарий (файл tools/film/*.film) и отдаёт готовые кадры в поток rgb24.
    /// Кадры считаются с точным шагом 1/fps, сколько бы ни занял расчёт, поэтому движение ровное. Интерфейс программы
    /// выключен; окно MAI и бланк акта рисуются прямо на экране 3D-ноутбука и на листе. В APK и веб-версию не входит.
    /// Запуск: -film сценарий -out поток [-w 1920 -h 1080 -fps 60 -ss 2 -from кадр -to кадр -step n]
    /// </summary>
    [DefaultExecutionOrder(-5000)]
    public class FilmDirector : CueRunner
    {
        static string Arg(string n, string def = null)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == n) return a[i + 1];
            return def;
        }
        static int ArgI(string n, int def) { var s = Arg(n); return s == null ? def : (int)F(s); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Early() { if (Arg("-film") != null) { AdmClock.Film = true; Time.captureDeltaTime = 1f / ArgI("-fps", 60); } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (Arg("-film") != null) new GameObject("Film").AddComponent<FilmDirector>(); }

        // ------------------------------------------------------------------ сценарий
        readonly List<Cue> _cues = new List<Cue>(); int _next;

        // ------------------------------------------------------------------ камера
        // Ключи: где стоит и куда смотрит. Между ключами — кривая без перелётов (PCHIP) по месту, курсу, наклону и углу
        // обзора, затем сглаживание по времени (гаусс): ход без толчков, как со стедикама.
        class Key { public float t; public float[] v; }
        readonly List<Key> _cam = new List<Key>(); float _sigma = 0.32f; float[][] _path;

        void BuildPath()
        {
            int n = _cam.Count, N = Mathf.CeilToInt(_end * _fps) + 1; var t = new double[n]; var y = new double[6][]; for (int c = 0; c < 6; c++) y[c] = new double[n];
            for (int i = 0; i < n; i++)
            {
                var v = _cam[i].v; t[i] = _cam[i].t; for (int c = 0; c < 3; c++) y[c][i] = v[c];
                double dx = v[3] - v[0], dy = v[4] - v[1], dz = v[5] - v[2], yaw = Math.Atan2(dx, dz) * 180 / Math.PI;
                if (i > 0) { while (yaw - y[3][i - 1] > 180) yaw -= 360; while (yaw - y[3][i - 1] < -180) yaw += 360; }
                y[3][i] = yaw; y[4][i] = -Math.Atan2(dy, Math.Sqrt(dx * dx + dz * dz)) * 180 / Math.PI; y[5][i] = v[6];
            }
            int R = Mathf.CeilToInt(_sigma * 4f * _fps); var w = new double[2 * R + 1]; double sum = 0;
            for (int k = -R; k <= R; k++) { double q = k / (double)_fps / Math.Max(1e-4, _sigma); sum += w[k + R] = Math.Exp(-q * q / 2); }
            _path = new float[N][]; for (int f = 0; f < N; f++) _path[f] = new float[6];
            for (int c = 0; c < 6; c++)
            {
                var m = Slopes(t, y[c]); var raw = new double[N]; for (int f = 0; f < N; f++) raw[f] = Hermite(t, y[c], m, f / (double)_fps);
                for (int f = 0; f < N; f++) { double a = 0; for (int k = -R; k <= R; k++) a += w[k + R] * raw[Mathf.Clamp(f + k, 0, N - 1)]; _path[f][c] = (float)(a / sum); }
            }
        }
        static double[] Slopes(double[] t, double[] y)
        {
            int n = t.Length; var m = new double[n]; if (n < 2) return m;
            double H(int i) => t[i + 1] - t[i]; double D(int i) => (y[i + 1] - y[i]) / H(i);
            for (int i = 1; i < n - 1; i++)
            {
                double a = D(i - 1), b = D(i); if (a * b <= 0) continue;
                double w1 = 2 * H(i) + H(i - 1), w2 = H(i) + 2 * H(i - 1); m[i] = (w1 + w2) / (w1 / a + w2 / b);
            }
            m[0] = D(0); m[n - 1] = D(n - 2); return m;
        }
        static double Hermite(double[] t, double[] y, double[] m, double q)
        {
            int n = t.Length; if (q <= t[0]) return y[0]; if (q >= t[n - 1]) return y[n - 1];
            int i = 0; while (q > t[i + 1]) i++;
            double h = t[i + 1] - t[i], s = (q - t[i]) / h, s2 = s * s, s3 = s2 * s;
            return (2 * s3 - 3 * s2 + 1) * y[i] + (s3 - 2 * s2 + s) * h * m[i] + (-2 * s3 + 3 * s2) * y[i + 1] + (s3 - s2) * h * m[i + 1];
        }

        class Typing { public string key, text; public float at, dur; }
        readonly List<Typing> _typing = new List<Typing>();

        // ------------------------------------------------------------------ состояние
        DisplayScreen _lcd; MaiApp _mai; ActForm _act;
        RenderTexture _rt, _small, _maiRt, _actRt, _depth; Texture2D _px, _pz; FileStream _out; byte[] _buf, _bufz;
        int _w, _h, _fps, _from, _to, _step, _f, _pre; const int Warm = 40; float _end;
        readonly List<Key> _cur = new List<Key>(); Vector2 _curPos; int _click; Texture2D _arrow; Font _font;
        const int ActW = 1488, ActH = 2105;

        void Awake()
        {
            _w = ArgI("-w", 1920); _h = ArgI("-h", 1080); _fps = ArgI("-fps", 60); _step = Mathf.Max(1, ArgI("-step", 1));
            float ss = F(Arg("-ss", "2"));
            Application.runInBackground = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh; QualitySettings.shadowDistance = 9f; QualitySettings.shadowCascades = 4;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable; QualitySettings.pixelLightCount = 4;
            AdmClock.FilmDt = 1f / _fps; Time.captureDeltaTime = 1f / _fps;

            foreach (var line0 in File.ReadAllLines(Arg("-film")))
            {
                var line = line0; int hash = line.IndexOf('#'); if (hash >= 0) line = line.Substring(0, hash);
                var a = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); if (a.Length < 2) continue;
                float t = F(a[0]);
                if (a[1] == "cam") { var v = new float[7]; for (int i = 0; i < 7; i++) v[i] = F(a[2 + i]); _cam.Add(new Key { t = t, v = v }); }
                else if (a[1] == "smooth") _sigma = F(a[2]);
                else if (a[1] == "cursor") _cur.Add(new Key { t = t, v = new[] { F(a[2]), F(a[3]) } });
                else if (a[1] == "end") _end = t;
                else { int k = line.IndexOf(a[1], StringComparison.Ordinal) + a[1].Length; _cues.Add(new Cue { t = t, a = a, rest = line.Substring(k).Trim() }); }
            }
            _cam.Sort((x, y) => x.t.CompareTo(y.t)); _cur.Sort((x, y) => x.t.CompareTo(y.t));
            var ord = new List<Cue>(_cues); _cues.Clear(); foreach (var q in System.Linq.Enumerable.OrderBy(ord, x => x.t)) _cues.Add(q);
            _pre = _cues.Count > 0 && _cues[0].t < 0f ? Mathf.CeilToInt(-_cues[0].t * _fps) : 0; _f = -Warm - _pre;
            if (_end <= 0f) _end = _cam[_cam.Count - 1].t;
            var pf = Arg("-film") + ".path";      // готовая траектория по кадрам: x y z курс наклон угол
            if (File.Exists(pf)) { var l = new List<float[]>(); foreach (var q in File.ReadAllLines(pf)) { var a = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); if (a.Length >= 6) l.Add(Array.ConvertAll(a, F)); } _path = l.ToArray(); }
            else BuildPath();
            _from = ArgI("-from", 0); _to = Mathf.Min(ArgI("-to", 1 << 30), Mathf.RoundToInt(_end * _fps));

            _m = FindAnyObjectByType<AdmMachine>(); _c = Camera.main; _lcd = FindAnyObjectByType<DisplayScreen>(); _rd = FindAnyObjectByType<RigelDriver>();
            foreach (var h in FindObjectsByType<DebugHud>(FindObjectsSortMode.None)) h.enabled = false;
            foreach (var h in FindObjectsByType<Selector>(FindObjectsSortMode.None)) h.enabled = false;
            foreach (var h in FindObjectsByType<OrbitCamera>(FindObjectsSortMode.None)) h.enabled = false;
            _c.enabled = false; if (_rd != null) { _rd.enabled = false; _rd.Drive(0f); }
            _m.Init(); _m.ResetAll(); _m.PowerOnImmediate();
            foreach (var w in FindObjectsByType<WomanWalker>(FindObjectsSortMode.None)) { w.toSafe = Smooth(w.toSafe); w.toOffice = Smooth(w.toOffice); }

            _rt = new RenderTexture(Mathf.RoundToInt(_w * ss), Mathf.RoundToInt(_h * ss), 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = ArgI("-msaa", 2), filterMode = FilterMode.Bilinear };
            _small = new RenderTexture(_w, _h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            // глубина кадра — для обработки tools/film/fx.c (тени в углах, глубина резкости)
            if (ArgI("-depth", 0) == 1)
            {
                _depth = new RenderTexture(_w, _h, 0, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Point }; _pz = new Texture2D(_w, _h, TextureFormat.RFloat, false, true);
                _c.depthTextureMode = DepthTextureMode.Depth; _c.farClipPlane = 60f;
                var cb = new CommandBuffer { name = "FilmDepth" }; cb.Blit(BuiltinRenderTextureType.Depth, _depth); cb.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
                _c.AddCommandBuffer(CameraEvent.AfterForwardAlpha, cb);
            }
            _c.targetTexture = _rt; _c.aspect = (float)_w / _h; _c.allowMSAA = true;
            _px = new Texture2D(_w, _h, TextureFormat.RGB24, false); _buf = new byte[_w * _h * 3];
            _out = new FileStream(Arg("-out"), FileMode.Open, FileAccess.Write, FileShare.ReadWrite, 1 << 16);
            _font = Resources.Load<Font>("HudFont"); _arrow = Arrow();
            Debug.Log($"FILM {_w}x{_h}@{_fps} ss {ss}, кадры {_from}..{_to}, шаг {_step}, ключей камеры {_cam.Count}, команд {_cues.Count}, {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceVersion}");
            StartCoroutine(Frames());
        }

        void Update()
        {
            _f++; _now = _f / (float)_fps; AdmClock.FilmNow = _now + 100f;   // до нуля — разгон: люди уже идут к первому кадру
            if (_f < -_pre) return;
            while (_next < _cues.Count && _cues[_next].t <= _now + 1e-4f)
            {
                var q = _cues[_next++];
                try { Run(q); } catch (Exception e) { _bad = true; Debug.LogError($"FILM ошибка в команде «{q.t} {string.Join(" ", q.a)}»: {e}"); }
            }
            Tick();
            foreach (var y in _typing) if (_act != null) _act.FilmSet(y.key, y.text.Substring(0, Mathf.Clamp(Mathf.FloorToInt((_now - y.at) / y.dur * y.text.Length), 0, y.text.Length)));
            if (_cur.Count > 0) _curPos = CursorAt(_now);
            if (_mai != null) Pointer();
        }

        Vector2 CursorAt(float t)
        {
            if (t <= _cur[0].t) return new Vector2(_cur[0].v[0], _cur[0].v[1]);
            for (int i = 0; i < _cur.Count - 1; i++)
                if (t < _cur[i + 1].t) { float k = Ease((t - _cur[i].t) / (_cur[i + 1].t - _cur[i].t)); return Vector2.Lerp(new Vector2(_cur[i].v[0], _cur[i].v[1]), new Vector2(_cur[i + 1].v[0], _cur[i + 1].v[1]), k); }
            var l = _cur[_cur.Count - 1]; return new Vector2(l.v[0], l.v[1]);
        }

        // ------------------------------------------------------------------ координаты предметов на кадре: -track список -trackout файл
        string[] _trk; StreamWriter _tw;
        void Track()
        {
            if (_trk == null) { var a = Arg("-track"); _trk = a == null ? new string[0] : File.ReadAllLines(a); if (_trk.Length > 0) _tw = new StreamWriter(Arg("-trackout")); }
            foreach (var l in _trk) if (l.Length > 0) try { TrackOne(l); } catch (Exception e) { if (_f == 0) Debug.LogError("TRACK " + l + ": " + e.Message); }
            if (_f == _to - 1) _tw?.Flush();
        }

        bool Px(Vector3 w, List<Vector2> o)
        {
            float ty = Mathf.Tan(_c.fieldOfView * Mathf.Deg2Rad / 2f), tx = ty * 16f / 9f; var s = _c.transform.InverseTransformPoint(w); if (s.z < 0.015f) return false;
            o.Add(new Vector2((s.x / s.z / tx + 1f) * 960f, (1f - s.y / s.z / ty) * 540f)); return true;
        }
        void Out(string l, char k, List<Vector2> p) { var b = new System.Text.StringBuilder(); b.Append(_f).Append('|').Append(l).Append('|').Append(k).Append('|'); foreach (var q in p) b.Append(FormattableString.Invariant($"{q.x:0.0} {q.y:0.0} ")); _tw.WriteLine(b.ToString()); }
        readonly Dictionary<Mesh, (Vector3[], Vector2[], int[])> _msh = new Dictionary<Mesh, (Vector3[], Vector2[], int[])>();
        /// <summary>UV:предмет:u0:u1:v0:v1 — кусок картинки на поверхности (v сверху вниз), четыре угла. Иначе — предмет: Q — грань к камере, H — контур.</summary>
        void TrackOne(string l)
        {
            var o = new List<Vector2>();
            if (l.StartsWith("UV:"))
            {
                var a = l.Split(':'); var t = System.Linq.Enumerable.FirstOrDefault(Targets(a[1])); if (t == null || !t.gameObject.activeInHierarchy) return; var mf = t.GetComponent<MeshFilter>(); var m = mf.sharedMesh; if (m == null) return;
                if (a[1] == "TermPaper" || !_msh.TryGetValue(m, out var d)) { d = (m.vertices, m.uv, m.triangles); if (a[1] != "TermPaper") _msh[m] = d; }
                foreach (var (u, v) in new[] { (F(a[2]), F(a[4])), (F(a[3]), F(a[4])), (F(a[3]), F(a[5])), (F(a[2]), F(a[5])) })
                {
                    var q = new Vector2(u, 1f - v); bool ok = false;
                    for (int i = 0; i < d.Item3.Length && !ok; i += 3)
                    {
                        Vector2 A = d.Item2[d.Item3[i]], B = d.Item2[d.Item3[i + 1]], C = d.Item2[d.Item3[i + 2]]; float D = (B.x - A.x) * (C.y - A.y) - (C.x - A.x) * (B.y - A.y); if (Mathf.Abs(D) < 1e-9f) continue;
                        float b = ((q.x - A.x) * (C.y - A.y) - (C.x - A.x) * (q.y - A.y)) / D, c = ((B.x - A.x) * (q.y - A.y) - (q.x - A.x) * (B.y - A.y)) / D; if (b < -1e-3f || c < -1e-3f || b + c > 1.001f) continue;
                        ok = Px(t.TransformPoint(d.Item1[d.Item3[i]] * (1 - b - c) + d.Item1[d.Item3[i + 1]] * b + d.Item1[d.Item3[i + 2]] * c), o); if (!ok) return;
                    }
                    if (!ok) return;
                }
                Out(l, 'Q', o); return;
            }
            var pts = new List<Vector2>(); Transform one = null; int n = 0; Vector3 lo = Vector3.one * 1e9f, hi = -lo;
            foreach (var t in Targets(l))
            {
                n++; one = t;
                foreach (var r in t.GetComponentsInChildren<Renderer>())
                {
                    if (r.forceRenderingOff || !r.enabled) continue; var b = r.localBounds;
                    for (int i = 0; i < 8; i++) { var w = r.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))); if (!Px(w, pts)) return; var z = t.InverseTransformPoint(w); lo = Vector3.Min(lo, z); hi = Vector3.Max(hi, z); }
                }
            }
            if (pts.Count == 0) return;
            if (n == 1)
            {   // самая широкая грань габарита, повёрнутая к камере
                var e = (hi - lo) / 2f; var c = (hi + lo) / 2f; var ws = Vector3.Scale(e, one.lossyScale); ws = new Vector3(Mathf.Abs(ws.x), Mathf.Abs(ws.y), Mathf.Abs(ws.z)); int ax = 0; float best = -1f, sg = 1f; var cam = one.InverseTransformPoint(_c.transform.position) - c;
                for (int k = 0; k < 3; k++) { var nr = Vector3.zero; nr[k] = 1f; float area = ws[(k + 1) % 3] * ws[(k + 2) % 3], co = Mathf.Abs(Vector3.Dot(one.TransformDirection(nr), (_c.transform.position - one.TransformPoint(c)).normalized)); if (area * co > best) { best = area * co; ax = k; sg = cam[k] >= 0 ? 1f : -1f; } }
                int p = (ax + 1) % 3, q = (ax + 2) % 3;
                foreach (var (i, j) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) { var v = c; v[ax] += sg * e[ax]; v[p] += i * e[p]; v[q] += j * e[q]; if (!Px(one.TransformPoint(v), o)) return; }
                Out(l, 'Q', o);
            }
            // выпуклый контур
            pts.Sort((x, y) => x.x != y.x ? x.x.CompareTo(y.x) : x.y.CompareTo(y.y)); var h = new List<Vector2>(); float Cr(Vector2 x, Vector2 y, Vector2 z) => (y.x - x.x) * (z.y - x.y) - (y.y - x.y) * (z.x - x.x);
            for (int pass = 0; pass < 2; pass++) { int s0 = h.Count; foreach (var v in pts) { while (h.Count >= s0 + 2 && Cr(h[h.Count - 2], h[h.Count - 1], v) <= 0f) h.RemoveAt(h.Count - 1); h.Add(v); } h.RemoveAt(h.Count - 1); pts.Reverse(); }
            Out(l, 'H', h);
        }

        void LateUpdate()
        {
            var r = _path[Mathf.Clamp(_f, 0, _path.Length - 1)];
            _c.transform.SetPositionAndRotation(new Vector3(r[0], r[1], r[2]), Quaternion.Euler(r[4], r[3], 0f)); _c.fieldOfView = r[5];
            if (_f >= 0 && _f < _to) Track();
        }

        // ------------------------------------------------------------------ команды
        protected override void Extra(Cue q)
        {
            var a = q.a;
            switch (a[1])
            {
                case "mai": _mai = MaiApp.FilmOpen(_m); MakeMai(); break;
                case "click": _click = 2; break;   // указатель уже на месте — нажатие следующим кадром
                case "act": _act = ActForm.FilmOpen(); MakeAct(); break;
                case "type": { int sp = q.rest.IndexOf(' '), sp2 = q.rest.IndexOf(' ', sp + 1); _typing.Add(new Typing { at = _now, key = q.rest.Substring(0, sp), dur = F(q.rest.Substring(sp + 1, sp2 - sp - 1)), text = q.rest.Substring(sp2 + 1).Trim().Replace("\\n", "\n") }); break; }
                case "pick": _act.FilmPick(a[2], (int)F(a[3])); break;
                case "kind": _act.FilmKind((int)F(a[2])); break;
                case "maiset":            // maiset поле значение
                {
                    var fi = typeof(MaiApp).GetField(a[2], BindingFlags.NonPublic | BindingFlags.Instance); var ty = fi.FieldType;
                    fi.SetValue(_mai, ty.IsEnum ? Enum.Parse(ty, a[3]) : ty == typeof(string) ? (object)q.rest.Substring(a[2].Length).Trim() : Convert.ChangeType(a[3], ty, CultureInfo.InvariantCulture)); break;
                }
                case "maicall": typeof(MaiApp).GetMethod(a[2], BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null).Invoke(_mai, null); break;
                default: base.Extra(q); break;
            }
        }

        // ------------------------------------------------------------------ окно MAI и бланк — в текстуры 3D-сцены


        void MakeMai()
        {
            _maiRt = Rt(Screen.width, Screen.height);
            foreach (var r in FindAnyObjectByType<LaptopTarget>().GetComponentsInChildren<Renderer>(true))
                if (r.name == "Screen") { var m = r.material; m.mainTexture = _maiRt; m.color = new Color(0.03f, 0.03f, 0.03f); m.SetTexture("_EmissionMap", _maiRt); m.SetColor("_EmissionColor", new Color(0.84f, 0.84f, 0.84f)); m.SetFloat("_Glossiness", 0.3f); }
        }
        void MakeAct()
        {
            _actRt = Rt(ActW, ActH);
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.name == "ActPrint") r.material.mainTexture = _actRt;
        }

        void Into(RenderTexture rt, int w, int h, Action draw)
        {
            var prev = RenderTexture.active; RenderTexture.active = rt; GL.PushMatrix(); GL.LoadPixelMatrix(0, w, h, 0); GL.Clear(true, true, Color.white);
            try { draw(); } finally { GL.PopMatrix(); RenderTexture.active = prev; }
        }

        [DllImport("libX11.so.6")] static extern IntPtr XOpenDisplay(IntPtr name);
        [DllImport("libX11.so.6")] static extern IntPtr XDefaultRootWindow(IntPtr d);
        [DllImport("libX11.so.6")] static extern int XWarpPointer(IntPtr d, IntPtr src, IntPtr dst, int sx, int sy, uint sw, uint sh, int dx, int dy);
        [DllImport("libX11.so.6")] static extern int XSync(IntPtr d, int discard);
        [DllImport("libXtst.so.6")] static extern int XTestFakeButtonEvent(IntPtr d, uint button, int press, UIntPtr delay);
        IntPtr _xd; bool _down;
        float GuiScale => Mathf.Clamp(Screen.height / 520f, 0.8f, 3.5f);
        void Pointer()
        {
            if (_xd == IntPtr.Zero) _xd = XOpenDisplay(IntPtr.Zero);
            var c = _curPos * GuiScale; XWarpPointer(_xd, IntPtr.Zero, XDefaultRootWindow(_xd), 0, 0, 0, 0, Mathf.RoundToInt(c.x), Mathf.RoundToInt(c.y));
            if (_down) { XTestFakeButtonEvent(_xd, 1, 0, UIntPtr.Zero); _down = false; }
            else if (_click > 0 && --_click == 0) { XTestFakeButtonEvent(_xd, 1, 1, UIntPtr.Zero); _down = true; }
            XSync(_xd, 0);
        }

        void DrawMai() { _mai.Draw(); GUI.matrix = Matrix4x4.identity; GUI.color = Color.white; }

        void OnGUI()
        {
            var e = Event.current; if (_f < 0 || e.type == EventType.Used || e.isKey) return;
            if (_font != null) GUI.skin.font = _font;
            if (_mai != null)
            {
                if (e.type != EventType.Repaint) { if (e.type == EventType.MouseDown || e.type == EventType.MouseUp) Debug.Log($"FILM {_now:0.00} мышь {e.type} {e.mousePosition / GuiScale}"); DrawMai(); }
                else { var cur = _curPos * GuiScale; Into(_maiRt, Screen.width, Screen.height, () => { DrawMai(); GUI.DrawTexture(new Rect(cur.x, cur.y, 25f, 25f * 1.5f), _arrow); }); }
            }
            if (_act != null && (e.type == EventType.Layout || e.type == EventType.Repaint)) { if (e.type == EventType.Layout) _act.FilmDraw(ActW / 595.25f); else Into(_actRt, ActW, ActH, () => _act.FilmDraw(ActW / 595.25f)); }
        }

        /// <summary>Обычная белая стрелка мыши с чёрным контуром.</summary>
        static Texture2D Arrow()
        {
            const int W = 48, H = 72; float s = 48f / 12f;
            var p = new[] { new Vector2(0.5f, 0.5f), new Vector2(0.5f, 14.6f), new Vector2(3.9f, 11.5f), new Vector2(6.1f, 16.6f), new Vector2(8.3f, 15.7f), new Vector2(6.1f, 10.7f), new Vector2(10.6f, 10.4f) };
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    var q = new Vector2((x + 0.5f) / s, (H - y - 0.5f) / s); bool inside = false; float d = 9f;
                    for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                    {
                        if (p[i].y > q.y != p[j].y > q.y && q.x < (p[j].x - p[i].x) * (q.y - p[i].y) / (p[j].y - p[i].y) + p[i].x) inside = !inside;
                        var ab = p[j] - p[i]; d = Mathf.Min(d, (q - p[i] - ab * Mathf.Clamp01(Vector2.Dot(q - p[i], ab) / ab.sqrMagnitude)).magnitude);
                    }
                    float sd = inside ? -d : d, al = Mathf.Clamp01(0.5f - (sd - 0.45f) * s), wh = Mathf.Clamp01(0.5f - (sd + 0.45f) * s);
                    px[y * W + x] = new Color(wh, wh, wh, al);
                }
            t.SetPixels(px); t.Apply(); return t;
        }

        // ------------------------------------------------------------------ кадры
        IEnumerator Frames()
        {
            var eof = new WaitForEndOfFrame(); float t0 = Time.realtimeSinceStartup; int done = 0;
            while (true)
            {
                yield return eof;
                if (_f < 0) continue;
                if (_f >= _to) break;
                if (_lcd != null) _lcd.Refresh();
                if (_f % _fps == 0) foreach (var w in FindObjectsByType<WomanWalker>(FindObjectsSortMode.None)) Debug.Log(FormattableString.Invariant($"FILM {_now:0} {w.GetType().Name} {w.State} {w.transform.position.x:0.00} {w.transform.position.z:0.00} {w.transform.eulerAngles.y:0}"));
                if (_f < _from || (_f - _from) % _step != 0) continue;
                if (_pc != null && _pc.transform.position.y > -1f) _pc.Render();
                _c.Render(); Graphics.Blit(_rt, _small);
                RenderTexture.active = _small; _px.ReadPixels(new Rect(0, 0, _w, _h), 0, 0, false);
                _px.GetRawTextureData<byte>().CopyTo(_buf); _out.Write(_buf, 0, _buf.Length);
                if (_depth != null)
                {
                    RenderTexture.active = _depth; _pz.ReadPixels(new Rect(0, 0, _w, _h), 0, 0, false); if (_bufz == null) _bufz = new byte[_w * _h * 4];
                    _pz.GetRawTextureData<byte>().CopyTo(_bufz); _out.Write(_bufz, 0, _bufz.Length);
                }
                RenderTexture.active = null; done++;
                if (done % 20 == 1) Debug.Log($"FILM кадр {_f}, готово {done}, {(Time.realtimeSinceStartup - t0) / done:0.00} с на кадр");
            }
            _out.Flush(); _out.Close(); Debug.Log($"FILM готово {done} кадров за {Time.realtimeSinceStartup - t0:0} с" + (_bad ? ", БЫЛИ ОШИБКИ" : ""));
            Application.Quit(_bad ? 3 : 0);
        }
    }
}
#endif
