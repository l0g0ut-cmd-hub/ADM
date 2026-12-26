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
    public class FilmDirector : MonoBehaviour
    {
        static string Arg(string n, string def = null)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == n) return a[i + 1];
            return def;
        }
        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        static int ArgI(string n, int def) { var s = Arg(n); return s == null ? def : (int)F(s); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Early() { if (Arg("-film") != null) { AdmClock.Film = true; Time.captureDeltaTime = 1f / ArgI("-fps", 60); } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (Arg("-film") != null) new GameObject("Film").AddComponent<FilmDirector>(); }

        // ------------------------------------------------------------------ сценарий
        class Cue { public float t; public string[] a; public string rest; }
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

        // ------------------------------------------------------------------ движение узлов
        class Move { public Vector3 spinAxis; public float spin; public bool scale, world; public Transform t; public Vector3 p0, p1; public Quaternion r0, r1; public float at, dur; public Action done; public AdmComponent c; }
        readonly List<Move> _moves = new List<Move>();
        class Turn { public float at, dur, a0, a1; }
        Turn _ring; float _ringAng;
        class Tap { public Transform t; public Vector3 home; public float at, travel; }
        readonly List<Tap> _taps = new List<Tap>();
        class Typing { public string key, text; public float at, dur; }
        readonly List<Typing> _typing = new List<Typing>();
        static float Ease(float u) { u = Mathf.Clamp01(u); return u * u * u * (u * (u * 6f - 15f) + 10f); }

        // ------------------------------------------------------------------ состояние
        AdmMachine _m; Camera _c; DisplayScreen _lcd; RigelDriver _rd; MaiApp _mai; ActForm _act;
        RenderTexture _rt, _small, _maiRt, _actRt, _depth; Texture2D _px, _pz; FileStream _out; byte[] _buf, _bufz;
        int _w, _h, _fps, _from, _to, _step, _f, _pre; const int Warm = 40; float _end, _now; bool _bad;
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

        /// <summary>Маршрут фигуры — плавная кривая вместо ломаной.</summary>
        static Vector3[] Smooth(Vector3[] p)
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

        void Update()
        {
            _f++; _now = _f / (float)_fps; AdmClock.FilmNow = _now + 100f;   // до нуля — разгон: люди уже идут к первому кадру
            if (_f < -_pre) return;
            while (_next < _cues.Count && _cues[_next].t <= _now + 1e-4f)
            {
                var q = _cues[_next++];
                try { Run(q); } catch (Exception e) { _bad = true; Debug.LogError($"FILM ошибка в команде «{q.t} {string.Join(" ", q.a)}»: {e}"); }
            }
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
            foreach (var y in _typing) if (_act != null) _act.FilmSet(y.key, y.text.Substring(0, Mathf.Clamp(Mathf.FloorToInt((_now - y.at) / y.dur * y.text.Length), 0, y.text.Length)));
            if (_cur.Count > 0) _curPos = CursorAt(_now);
            if (_mai != null) Pointer();
        }

        sealed class Glow { public Material m; public Color c, e0; public float at, per; public int n; }
        readonly List<Glow> _glows = new List<Glow>();

        Vector2 CursorAt(float t)
        {
            if (t <= _cur[0].t) return new Vector2(_cur[0].v[0], _cur[0].v[1]);
            for (int i = 0; i < _cur.Count - 1; i++)
                if (t < _cur[i + 1].t) { float k = Ease((t - _cur[i].t) / (_cur[i + 1].t - _cur[i].t)); return Vector2.Lerp(new Vector2(_cur[i].v[0], _cur[i].v[1]), new Vector2(_cur[i + 1].v[0], _cur[i + 1].v[1]), k); }
            var l = _cur[_cur.Count - 1]; return new Vector2(l.v[0], l.v[1]);
        }

        void LateUpdate()
        {
            var r = _path[Mathf.Clamp(_f, 0, _path.Length - 1)];
            _c.transform.SetPositionAndRotation(new Vector3(r[0], r[1], r[2]), Quaternion.Euler(r[4], r[3], 0f)); _c.fieldOfView = r[5];
        }

        // ------------------------------------------------------------------ команды
        WomanWalker Who(string n)
        {
            foreach (var w in FindObjectsByType<WomanWalker>(FindObjectsSortMode.None)) if ((w is CollectorWalker) == (n == "collector")) return w;
            throw new Exception("нет фигуры " + n);
        }

        void StartMove(AdmComponent c, float dur)
        {
            c.TargetPose(out var p, out var r); c.enabled = false; _moves.RemoveAll(x => x.c == c);
            _moves.Add(new Move { c = c, t = c.transform, p0 = c.transform.localPosition, r0 = c.transform.localRotation, p1 = p, r1 = r, at = _now, dur = dur });
        }

        void Run(Cue q)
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
                    foreach (var t in All(a[2])) foreach (var r in t.GetComponentsInChildren<Renderer>(true)) { var m = r.material; var c = new Color(F(a[3]), F(a[4]), F(a[5])); m.color = c; m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * F(a[6])); }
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
                        { var m = t.material; bool on = a[3] == "1"; m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", !on ? Color.black : a[2] == "G" ? new Color(0.1f, 1.6f, 0.25f) : new Color(1.8f, 0.1f, 0.05f)); if (on) m.color = a[2] == "G" ? new Color(0.3f, 1f, 0.4f) : new Color(1f, 0.3f, 0.25f); }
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
                case "mai": _mai = MaiApp.FilmOpen(_m); MakeMai(); break;
                case "usb": MaiCables.SetUsb((int)F(a[2])); break;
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
                case "glow":              // glow объект яркость — яркость собственного свечения экрана
                    foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.name == a[2] && r.material.HasProperty("_EmissionColor")) r.material.SetColor("_EmissionColor", new Color(F(a[3]), F(a[3]), F(a[3])));
                    break;
                case "ambient": RenderSettings.ambientSkyColor *= F(a[2]); RenderSettings.ambientEquatorColor *= F(a[2]); RenderSettings.ambientGroundColor *= F(a[2]); break;
                case "reflect": RenderSettings.reflectionIntensity = F(a[2]); break;
                case "shadow": QualitySettings.shadowDistance = F(a[2]); QualitySettings.shadowCascades = (int)F(a[3]); break;
                case "spot":              // spot имя x y z цель x y z дальность угол яркость r g b тень
                {
                    var g = new GameObject(a[2]); var l = g.AddComponent<Light>(); var p = new Vector3(F(a[3]), F(a[4]), F(a[5]));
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
                default: throw new Exception("неизвестная команда");
            }
        }

        // ------------------------------------------------------------------ реквизит
        class Hold { public Transform t; public Vector3 home, d; public float at, hold; }
        readonly List<Hold> _hold = new List<Hold>();
        readonly Dictionary<string, List<Transform>> _names = new Dictionary<string, List<Transform>>();
        List<Transform> All(string n)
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
        void Sheet(string name, string what, float x, float y, float z, float ex, float ey, float ez)
        {
            var g = new GameObject(name); g.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(ex, ey, ez)); var mat = TerminalPaper.Sheet(what, out float mm); const int N = 40; float L = mm * 0.001f, w = 0.0285f, c = 0.10f * L;
            var v = new Vector3[(N + 1) * 4]; var uv = new Vector2[v.Length]; var t = new int[N * 12];
            for (int i = 0; i <= N; i++) { float f = i / (float)N, h = f - 0.5f; for (int k = 0; k < 4; k++) { v[i * 4 + k] = new Vector3(k % 2 == 0 ? -w : w, h * L, -c * (0.25f - h * h)); uv[i * 4 + k] = k < 2 ? new Vector2(k, f) : new Vector2(0.01f, 0.5f); } }
            for (int i = 0; i < N; i++) { int b = i * 4, o = i * 12; t[o] = b; t[o + 1] = b + 4; t[o + 2] = b + 1; t[o + 3] = b + 1; t[o + 4] = b + 4; t[o + 5] = b + 5; t[o + 6] = b + 2; t[o + 7] = b + 3; t[o + 8] = b + 6; t[o + 9] = b + 3; t[o + 10] = b + 7; t[o + 11] = b + 6; }
            var m = new Mesh { vertices = v, uv = uv, triangles = t }; m.RecalculateNormals(); g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }
        Transform Obj(string n)   // узел АДМ сам держит своё место — в съёмке его ведём мы
        {
            var t = All(n)[0]; var c = t.GetComponent<AdmComponent>(); if (c != null) c.enabled = false; return t;
        }
        Move AddMove(Transform t, Vector3 p, Quaternion r, float dur)
        {
            _moves.RemoveAll(x => x.t == t); var m = new Move { t = t, p0 = t.localPosition, r0 = t.localRotation, p1 = p, r1 = r, at = _now, dur = Mathf.Max(dur, 0.001f) }; _moves.Add(m); return m;
        }

        Camera _pc; RenderTexture _prt; Material _pm; Light _pl; float _flash = -9f;
        void PhoneOn()
        {
            if (_pc != null) return;
            var ph = Obj("fp_phone"); _prt = Rt(828, 1050); var g = new GameObject("PhoneCam"); g.transform.SetParent(ph, false); g.transform.localPosition = new Vector3(0, 0, 0.0060f);
            _pc = g.AddComponent<Camera>(); _pc.CopyFrom(_c); g.transform.localPosition = new Vector3(0, 0, 0.0060f); g.transform.localRotation = Quaternion.identity; _pc.targetTexture = _prt; _pc.enabled = false; _pc.nearClipPlane = 0.015f; _pc.fieldOfView = 44f; _pc.aspect = 828f / 1050f; _pc.depthTextureMode = DepthTextureMode.None; _pc.RemoveAllCommandBuffers();
            foreach (var r in Obj("fp_phonescreen").GetComponentsInChildren<Renderer>(true)) { _pm = r.material; _pm.color = Color.black; _pm.SetFloat("_Glossiness", 0f); _pm.SetFloat("_SpecularHighlights", 0f); _pm.SetFloat("_GlossyReflections", 0f); _pm.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); _pm.EnableKeyword("_GLOSSYREFLECTIONS_OFF"); _pm.EnableKeyword("_EMISSION"); _pm.SetTexture("_EmissionMap", _prt); _pm.SetColor("_EmissionColor", Color.white * 0.95f); }
            var l = new GameObject("PhoneFlash"); l.transform.SetParent(g.transform, false); _pl = l.AddComponent<Light>(); _pl.type = LightType.Spot; _pl.spotAngle = 95f; _pl.range = 1.6f; _pl.intensity = 0f; _pl.color = new Color(1f, 0.98f, 0.94f); _pl.renderMode = LightRenderMode.ForcePixel; _pl.shadows = LightShadows.None;
        }
        void PhoneTick()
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

        void Push(Transform t, float travel) { foreach (var x in _taps) if (x.t == t) return; _taps.Add(new Tap { t = t, home = t.localPosition, at = _now, travel = travel }); }

        // ------------------------------------------------------------------ окно MAI и бланк — в текстуры 3D-сцены
        static RenderTexture Rt(int w, int h) => new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { useMipMap = true, autoGenerateMips = true, anisoLevel = 9, filterMode = FilterMode.Trilinear };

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
