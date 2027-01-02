using System;
using System.Collections.Generic;
using UnityEngine;

namespace Adm
{

    /// <summary>
    /// Провода ноутбука в сцене: USB (A-B) лежит смотанным у ноутбука или идёт к главной плате (XP13) / к валидатору;
    /// LAN клиента идёт от розетки на стене к АДМ или, вынутый из АДМ, к ноутбуку (тогда у АДМ пропадает сеть).
    /// Провода строятся на лету по положениям узлов (ящики могут выдвигаться) и обновляются, пока подключены.
    /// </summary>
    public static class MaiCables
    {
        static GameObject _usbCoil, _usbLine, _lanLine, _lanPlugPc, _usbPlugA, _usbPlugB;
        static int _usbTo;
        public static bool LanOnLaptop { get; private set; }
        static LineState _xp6Before = LineState.Ok;
        static Material _black, _blue, _grey;

        static readonly Dictionary<string, Transform> _found = new Dictionary<string, Transform>();
        static Transform Find(string name)
        {
            if (_found.TryGetValue(name, out var c) && c != null) return c;
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                if (t.name == name && t.gameObject.scene.IsValid()) { _found[name] = t; return t; }
            return null;
        }

        static Material Mat(ref Material m, Color c)
        {
            if (m != null) return m;
            m = new Material(Shader.Find("Standard")); m.color = c; m.SetFloat("_Glossiness", 0.35f); return m;
        }

        static Transform Laptop() { var l = UnityEngine.Object.FindAnyObjectByType<LaptopTarget>(); return l != null ? l.transform : null; }
        static Vector3 LapPort(float z) { var l = Laptop(); return l == null ? Vector3.zero : l.TransformPoint(new Vector3(0.166f, 0.009f, z)); }

        public static void Ensure()
        {
            if (_usbCoil != null || Laptop() == null) return;
            var l = Laptop();
            _usbCoil = new GameObject("USB_Coil");
            _usbCoil.transform.SetParent(l, false);
            // кабель USB A–B (≈1,5 м) свободно уложен на столе справа от ноутбука: две широкие петли и концы со штекерами
            Vector3 L(float x, float z, float y = 0f) => l.TransformPoint(new Vector3(x, 0.0024f + y, z));
            var ctrl = new[] {
                L(0.235f, -0.075f, 0.002f), L(0.270f, -0.095f, 0.0005f), L(0.335f, -0.10f), L(0.395f, -0.06f), L(0.405f, 0.02f), L(0.365f, 0.075f), L(0.295f, 0.08f),
                L(0.250f, 0.035f, 0.0045f), L(0.260f, -0.04f, 0.0045f), L(0.325f, -0.08f, 0.0045f), L(0.380f, -0.04f, 0.0045f), L(0.385f, 0.035f, 0.0045f),
                L(0.345f, 0.09f), L(0.305f, 0.125f, 0.001f), L(0.275f, 0.15f, 0.0056f) }; // концы чуть приподняты: корпуса штекеров лежат на столе
            var pts = Spline(ctrl, 10);
            Tube(_usbCoil, pts, 0.0022f, CableMat());
            UsbPlug(_usbCoil.transform, pts[0], (pts[0] - pts[2]).normalized, l.up, false);
            UsbPlug(_usbCoil.transform, pts[pts.Count - 1], (pts[pts.Count - 1] - pts[pts.Count - 3]).normalized, l.up, true);
        }

        static Material _metal;
        static Material CableMat() => Mat(ref _grey, new Color(0.13f, 0.13f, 0.14f));
        static Material MetalMat()
        {
            if (_metal != null) return _metal;
            _metal = new Material(Shader.Find("Standard")); _metal.color = new Color(0.78f, 0.79f, 0.8f);
            _metal.SetFloat("_Metallic", 0.9f); _metal.SetFloat("_Glossiness", 0.75f); return _metal;
        }

        static GameObject Cube(Transform parent, Vector3 pos, Vector3 size, Material m, Vector3 euler = default)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var col = g.GetComponent<Collider>();
            if (Application.isPlaying) UnityEngine.Object.Destroy(col); else UnityEngine.Object.DestroyImmediate(col);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(euler); g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        /// <summary>
        /// Штекер на конце кабеля: cableEnd — где кончается провод, dir — направление «в разъём».
        /// USB-A: плоский литой корпус 16×8 мм и плоская металлическая вилка 12×4,5 мм с пластиковым язычком.
        /// USB-B: почти квадратный корпус 16×13 мм и вилка 12×11 мм со скошенными верхними углами.
        /// </summary>
        static void UsbPlug(Transform parent, Vector3 cableEnd, Vector3 dir, Vector3 up, bool typeB)
        {
            var g = new GameObject(typeB ? "USB_B" : "USB_A").transform;
            g.SetParent(parent, true);
            g.position = cableEnd;
            up = Vector3.ProjectOnPlane(up, dir); if (up.sqrMagnitude < 1e-6f) up = Vector3.up;
            g.rotation = Quaternion.LookRotation(dir, up);
            var black = Mat(ref _black, new Color(0.06f, 0.06f, 0.065f));
            // утолщение-«хвостик» на выходе провода
            var sr = new List<Vector3>(); for (int i = 0; i <= 6; i++) sr.Add(g.TransformPoint(new Vector3(0, 0, i * 0.002f)));
            var srg = new GameObject("Strain"); srg.transform.SetParent(g, true);
            TubeTaper(srg, sr, 0.0026f, 0.0042f, black);
            // корпус: A — плоский 16×8 мм, B — почти квадратный 16×15 мм и короче
            float h = typeB ? 0.015f : 0.0085f, bl = typeB ? 0.022f : 0.026f, z1 = 0.012f + bl;
            Cube(g, new Vector3(0, 0, 0.012f + bl / 2f), new Vector3(0.016f, h, bl), black);
            Cube(g, new Vector3(0, 0, z1 + 0.0006f), new Vector3(0.0145f, h * 0.88f, 0.0012f), black); // уступ к металлу
            z1 += 0.0012f;
            if (!typeB)
            {
                // вилка USB-A: плоская металлическая гильза 12×4,5 мм, внутри пластиковый язычок
                var shell = new[] { new Vector2(-0.006f, -0.00225f), new Vector2(0.006f, -0.00225f), new Vector2(0.006f, 0.00225f), new Vector2(-0.006f, 0.00225f) };
                Prism(g, "ShellA", shell, z1, z1 + 0.012f, MetalMat());
                Prism(g, "TongueA", new[] { new Vector2(-0.0052f, -0.0002f), new Vector2(0.0052f, -0.0002f), new Vector2(0.0052f, 0.0016f), new Vector2(-0.0052f, 0.0016f) }, z1 + 0.011f, z1 + 0.0122f, black);
                Cube(g, new Vector3(-0.003f, 0.00228f, z1 + 0.008f), new Vector3(0.002f, 0.0002f, 0.002f), black);  // окошки фиксаторов
                Cube(g, new Vector3(0.003f, 0.00228f, z1 + 0.008f), new Vector3(0.002f, 0.0002f, 0.002f), black);
            }
            else
            {
                // вилка USB-B: гильза 12×11 мм со скошенными верхними углами, внутри — чёрная вставка с пазом
                float c = 0.0028f;
                var shell = new[] { new Vector2(-0.006f, -0.0055f), new Vector2(0.006f, -0.0055f), new Vector2(0.006f, 0.0055f - c), new Vector2(0.006f - c, 0.0055f), new Vector2(-0.006f + c, 0.0055f), new Vector2(-0.006f, 0.0055f - c) };
                Prism(g, "ShellB", shell, z1, z1 + 0.009f, MetalMat());
                var ins = new[] { new Vector2(-0.0052f, -0.0047f), new Vector2(0.0052f, -0.0047f), new Vector2(0.0052f, 0.0047f - c), new Vector2(0.0052f - c, 0.0047f), new Vector2(-0.0052f + c, 0.0047f), new Vector2(-0.0052f, 0.0047f - c) };
                Prism(g, "InsertB", ins, z1 + 0.0085f, z1 + 0.0092f, black);
                Prism(g, "SlotB", new[] { new Vector2(-0.0034f, -0.0022f), new Vector2(0.0034f, -0.0022f), new Vector2(0.0034f, 0.0022f), new Vector2(-0.0034f, 0.0022f) }, z1 + 0.0091f, z1 + 0.0094f, MetalMat());
            }
            // значок USB на корпусе — светлый, сверху
            Cube(g, new Vector3(0, h / 2f + 0.0001f, 0.012f + bl * 0.55f), new Vector3(0.0012f, 0.0002f, 0.007f), Mat(ref _grey2, new Color(0.6f, 0.6f, 0.62f)));
            Cube(g, new Vector3(0, h / 2f + 0.0001f, 0.012f + bl * 0.45f), new Vector3(0.0045f, 0.0002f, 0.001f), _grey2);
        }

        /// <summary>Призма: выпуклый контур в плоскости XY (против часовой), вытянутый по Z от z0 до z1, с торцами.</summary>
        static void Prism(Transform parent, string name, Vector2[] poly, float z0, float z1, Material m)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var v = new List<Vector3>(); var tri = new List<int>(); int n = poly.Length;
            for (int i = 0; i < n; i++)
            {
                var p0 = poly[i]; var p1 = poly[(i + 1) % n]; int b0 = v.Count;
                v.Add(new Vector3(p0.x, p0.y, z0)); v.Add(new Vector3(p1.x, p1.y, z0)); v.Add(new Vector3(p1.x, p1.y, z1)); v.Add(new Vector3(p0.x, p0.y, z1));
                tri.AddRange(new[] { b0, b0 + 2, b0 + 1, b0, b0 + 3, b0 + 2 });
            }
            int f0 = v.Count; foreach (var p in poly) v.Add(new Vector3(p.x, p.y, z0));
            int f1 = v.Count; foreach (var p in poly) v.Add(new Vector3(p.x, p.y, z1));
            for (int i = 1; i < n - 1; i++) { tri.AddRange(new[] { f0, f0 + i, f0 + i + 1 }); tri.AddRange(new[] { f1, f1 + i + 1, f1 + i }); }
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = m;
        }
        static Material _grey2;

        static void TubeTaper(GameObject go, List<Vector3> pts, float r0, float r1, Material m)
        {
            const int S = 16;
            var v = new List<Vector3>(); var tri = new List<int>();
            var d = (pts[pts.Count - 1] - pts[0]).normalized;
            var n = Vector3.Cross(d, Vector3.up); if (n.sqrMagnitude < 1e-6f) n = Vector3.Cross(d, Vector3.right); n.Normalize();
            var b = Vector3.Cross(d, n);
            for (int i = 0; i < pts.Count; i++)
            {
                float r = Mathf.Lerp(r0, r1, i / (float)(pts.Count - 1));
                for (int k = 0; k < S; k++) { float a = k / (float)S * Mathf.PI * 2f; v.Add(go.transform.InverseTransformPoint(pts[i] + (n * Mathf.Cos(a) + b * Mathf.Sin(a)) * r)); }
            }
            for (int i = 0; i < pts.Count - 1; i++)
                for (int k = 0; k < S; k++)
                {
                    int a0 = i * S + k, a1 = i * S + (k + 1) % S, b0 = a0 + S, b1 = a1 + S;
                    tri.Add(a0); tri.Add(b0); tri.Add(a1); tri.Add(a1); tri.Add(b0); tri.Add(b1);
                }
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals();
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = m;
        }

        public static void SetUsb(int to)
        {
            Ensure();
            _usbTo = to;
            if (_usbCoil != null) _usbCoil.SetActive(to == 0);
            Rebuild();
        }

        public static void SetLan(bool toLaptop, AdmMachine m)
        {
            Ensure();
            LanOnLaptop = toLaptop;
            foreach (var n in new[] { "LanCable", "EthPlug" }) { var t = Find(n); if (t != null) t.gameObject.SetActive(!toLaptop); }
            if (m != null)
            {
                if (toLaptop) { _xp6Before = m.GetLine("XP6"); m.SetLine("XP6", LineState.Unplugged); }
                else m.SetLine("XP6", _xp6Before);
                m.Evaluate();
            }
            Rebuild();
        }

        /// <summary>Пересобрать подключённые провода (зона могла выдвинуться/задвинуться).</summary>
        public static void Rebuild()
        {
            if (_usbLine != null) UnityEngine.Object.Destroy(_usbLine);
            if (_lanLine != null) UnityEngine.Object.Destroy(_lanLine);
            if (Laptop() == null) return;
            if (_usbTo != 0)
            {
                var a = LapPort(-0.03f);
                Transform t = _usbTo == 1 ? Find("usb_ext") : Find("validator");
                if (t == null) return;
                var lr = Laptop().right;                       // порт на правом боку ноутбука: штекер A входит по −right
                var aEnd = a + lr * 0.0405f;                   // провод выходит из корпуса штекера
                const float edgeX = -0.485f, topY = 0.7545f;   // правый край стола и столешница (провод лежит на ней, а не проходит сквозь)
                Vector3 b, bDir, bEnd; var ctrl = new List<Vector3> { aEnd, aEnd + lr * 0.03f };
                if (_usbTo == 1)
                {
                    // гнездо удлинителя USB главной платы: в скобе у левой рельсы, лицом к двери (заказчик, 24.12)
                    b = t.TransformPoint(new Vector3(0, 0, -0.0142f)); bDir = t.forward; bEnd = b - bDir * 0.0352f;
                    float dz = b.z - a.z;
                    ctrl.Add(new Vector3(Mathf.Lerp(a.x, edgeX, 0.45f), topY, a.z - 0.02f));
                    ctrl.Add(new Vector3(edgeX - 0.02f, topY, a.z + dz * 0.14f));
                    ctrl.Add(new Vector3(-0.400f, 0.690f, a.z + dz * 0.42f));
                    ctrl.Add(new Vector3(b.x - 0.098f, b.y + 0.030f, a.z + dz * 0.80f));
                    // петля перед разъёмом: сбоку зоны, разворот и прямо в гнездо
                    ctrl.Add(b + new Vector3(-0.066f, 0.034f, -0.062f)); ctrl.Add(b + new Vector3(-0.034f, 0.024f, -0.104f)); ctrl.Add(b + new Vector3(-0.004f, 0.005f, -0.078f));
                }
                else
                {
                    b = t.TransformPoint(new Vector3(-0.06f, 0.03f, 0.05f)); float dz = b.z - a.z;
                    var mid3 = b + new Vector3(0, 0.06f, -0.05f); bDir = (b - mid3).normalized; bEnd = b - bDir * 0.05f;
                    ctrl.Add(new Vector3(Mathf.Lerp(a.x, edgeX, 0.45f), topY, a.z + 0.02f));
                    ctrl.Add(new Vector3(edgeX - 0.02f, topY, a.z + dz * 0.12f));
                    ctrl.Add(new Vector3(-0.365f, 0.690f, a.z + dz * 0.38f));
                    ctrl.Add(new Vector3(-0.245f, 0.700f, a.z + dz * 0.68f)); ctrl.Add(mid3);
                }
                ctrl.Add(bEnd);
                _usbLine = new GameObject("USB_Line");
                var path = Spline(ctrl.ToArray(), 12);
                Tube(_usbLine, path, 0.0022f, CableMat());
                UsbPlug(_usbLine.transform, aEnd, -lr, Vector3.up, false);
                UsbPlug(_usbLine.transform, bEnd, bDir, Vector3.up, true);
            }
            if (LanOnLaptop)
            {
                var jack = Find("LanPlug"); var a = LapPort(0.04f);
                if (jack == null) return;
                var w = jack.position;
                var floorY = 0.006f;
                var p = new[] {
                    w, w + new Vector3(0, -0.05f, -0.01f), new Vector3(w.x, floorY, w.z - 0.03f), new Vector3(0.0f, floorY, w.z - 0.03f),
                    new Vector3(a.x + 0.1f, floorY, w.z - 0.05f), new Vector3(a.x + 0.12f, a.y - 0.25f, a.z + 0.25f),
                    new Vector3(a.x + 0.08f, a.y + 0.01f, a.z + 0.12f), a + new Vector3(0.03f, 0, 0) };
                _lanLine = new GameObject("LAN_ToLaptop");
                Tube(_lanLine, Spline(p, 10), 0.0028f, Mat(ref _blue, new Color(0.2f, 0.35f, 0.65f)));
                Plug(_lanLine, a + new Vector3(0.012f, 0, 0), new Vector3(0.024f, 0.014f, 0.016f));
            }
        }

        static void Plug(GameObject parent, Vector3 at, Vector3 size)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent.transform, true);
            g.transform.position = at; g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = Mat(ref _black, new Color(0.08f, 0.08f, 0.09f));
        }

        static List<Vector3> Spline(Vector3[] p, int per)
        {
            var o = new List<Vector3>();
            for (int i = 0; i < p.Length - 1; i++)
            {
                Vector3 p0 = p[Mathf.Max(0, i - 1)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(p.Length - 1, i + 2)];
                for (int k = 0; k < per; k++)
                {
                    float t = k / (float)per, t2 = t * t, t3 = t2 * t;
                    o.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            o.Add(p[p.Length - 1]);
            return o;
        }

        static void Tube(GameObject go, List<Vector3> pts, float r, Material m)
        {
            const int S = 12;
            var v = new List<Vector3>(); var tri = new List<int>();
            Vector3 prevN = Vector3.up;
            for (int i = 0; i < pts.Count; i++)
            {
                var d = (i < pts.Count - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]).normalized;
                // параллельный перенос рамки: без перекручивания сечения (раньше рамка «переворачивалась» и труба выглядела цепочкой)
                var n = prevN - d * Vector3.Dot(prevN, d); if (n.sqrMagnitude < 1e-6f) n = Vector3.Cross(d, Vector3.right);
                n.Normalize(); var b = Vector3.Cross(d, n); prevN = n;
                for (int k = 0; k < S; k++) { float a = k / (float)S * Mathf.PI * 2f; v.Add(go.transform.InverseTransformPoint(pts[i] + (n * Mathf.Cos(a) + b * Mathf.Sin(a)) * r)); }
            }
            for (int i = 0; i < pts.Count - 1; i++)
                for (int k = 0; k < S; k++)
                {
                    int a0 = i * S + k, a1 = i * S + (k + 1) % S, b0 = a0 + S, b1 = a1 + S;
                    tri.Add(a0); tri.Add(b0); tri.Add(a1); tri.Add(a1); tri.Add(b0); tri.Add(b1);
                }
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
        }

        static float _next;
        public static void Tick()
        {
            if ((_usbTo == 0 && !LanOnLaptop) || AdmClock.Now < _next) return;
            _next = AdmClock.Now + 0.25f;
            Rebuild();
        }
    }

    /// <summary>
    /// Moniron ADM Inspector (MAI) на ноутбуке инженера — повторение программы по «Инструкции по работе с MAI» (в. 1.16):
    /// меню «Прошивка / Компоненты / Диагностика / ?», поле параметров с кнопками «Выполнить» / «Отмена», поле вывода хода
    /// команды, сообщения с кодами возвратов (разд. 2) и ошибки калибровки бумагой (разд. 3). Команды работают с моделью
    /// АДМ тренажёра: нужен USB-кабель к главной плате (открыта сервисная зона, АДМ включена) или к валидатору (USB-режим −5).
    /// </summary>
    public class MaiApp : MonoBehaviour
    {
        public static MaiApp Instance { get; private set; }
        public static bool IsOpen => Instance != null && (Instance._open || Instance._fly != 0);

        public AdmMachine machine;
        bool _open;
        bool _running;              // MAI запущен (иначе на ноутбуке рабочий стол)
        Texture2D _wall, _scrDesk, _scrMai;

        enum Usb { None, Board, Validator }
        Usb _usb = Usb.None;

        // ---- команды
        enum Cmd
        {
            None, Scenario, Bootloader, Controller, Validator, Display,
            WriteSn, AccessPoint, Config, Cards, Arcus, Network, BindValidator, ReadSn, VirtPrinter,
            ValUsbMode, ValSensors, ValCalibSensors, ValCalibPaper, ValFwDirect, ValInfo,
            ReadLogs, StaticIp, DynamicIp, CommTest, About, Docs
        }
        Cmd _cmd = Cmd.None;
        int _menu = -1; // раскрытое меню: 0 Прошивка, 1 Компоненты, 2 Диагностика, 3 ?

        // параметры
        int _sel;                    // выбранный пункт выпадающего списка
        bool _dropOpen;
        string _snInput = "", _tf1 = "", _tf2 = "", _tf3 = "", _tf4 = "", _tf5 = "", _arcus = "";
        bool _chkMon = true, _chkTms = true, _chkPc = true, _chkGw = true;

        // вывод
        readonly List<string> _out = new List<string>();
        Vector2 _outScroll, _descScroll;
        readonly Queue<(float at, Action act)> _queue = new Queue<(float, Action)>();
        float _t0;
        bool Busy => _queue.Count > 0;

        // модальное сообщение
        string _msg, _msgTitle; bool _msgAskSn; Action _onOk; Action<string> _onSn;

        // калибровка бумагой
        int _calStage; // 0 нет, 1 ждём одинарный, 2 ждём двойной, 9 готово
        int _calStep; float _calPct; string _calRes = ""; bool _in1, _in2;

        // качество приёма
        bool _showQuality;

        GUIStyle _win, _txt, _txtSmall, _menuBtn, _item, _itemSel, _btn, _btnDis, _field, _outBox, _mono, _title, _hdr;
        float _s = 1f;

        void Awake() { Instance = this; }

        /// <summary>Кабель USB уже воткнут в контроллер (режим «ПНР ГПБ»).</summary>
        internal static void PlugBoard()
        {
            if (Instance == null) Instance = new GameObject("MAI").AddComponent<MaiApp>();
            Instance._usb = Usb.Board; MaiCables.SetUsb(1);
        }

        public static void Open()
        {
            if (Instance == null)
            {
                var go = new GameObject("MAI");
                Instance = go.AddComponent<MaiApp>();
            }
            if (Instance.machine == null) Instance.machine = FindAnyObjectByType<AdmMachine>();
            if (Instance._open || Instance._fly != 0 || ActForm.IsOpen || CameraFocus.Active) return;
            Instance.StartFly(1);
        }

        // ------------------------------------------------------------------ влёт камеры в экран ноутбука и вылет обратно
        // Открытие: камера плавно подлетает к экрану, пока он не заполнит кадр, затем проступает рабочий стол.
        // «Отойти»: рабочий стол гаснет, камера плавно отлетает от экрана назад на прежнее место.
        int _fly;                    // 0 нет, 1 влёт, −1 вылет
        float _flyT, _fadeIn = 1f;
        const float FlyInTime = 0.9f, FlyOutTime = 0.9f;   // плавно (разгон и торможение), но не медленно
        Vector3 _camPos0, _scrPos; Quaternion _camRot0, _scrRot;
        OrbitCamera _orbit;

        bool ScreenPose(Camera cam, out Vector3 pos, out Quaternion rot)
        {
            pos = default; rot = default;
            var lap = FindAnyObjectByType<LaptopTarget>(); if (lap == null) return false;
            Transform scr = null;
            foreach (var r in lap.GetComponentsInChildren<Renderer>(true)) if (r.name == "Screen") { scr = r.transform; break; }
            if (scr == null) return false;
            var n = -scr.forward;                                       // квад смотрит в −Z локально
            if (Vector3.Dot(n, cam.transform.position - scr.position) < 0) n = -n;
            float h = scr.lossyScale.y, w = scr.lossyScale.x;
            float vf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float d = Mathf.Max(h * 0.5f / vf, w * 0.5f / (vf * cam.aspect)) * 0.92f; // экран чуть больше кадра — край ноутбука не виден
            pos = scr.position + n * d;
            rot = Quaternion.LookRotation(-n, scr.up);
            return true;
        }

        void StartFly(int dir)
        {
            var cam = Camera.main;
            if (cam == null || !ScreenPose(cam, out var sp, out var sr))
            {
                _open = dir > 0; _fly = 0; _fadeIn = 1f; return;
            }
            _scrPos = sp; _scrRot = sr;
            if (dir > 0)
            {
                _camPos0 = cam.transform.position; _camRot0 = cam.transform.rotation;
                _orbit = cam.GetComponent<OrbitCamera>();
                if (_orbit != null) _orbit.enabled = false;
            }
            _fly = dir; _flyT = 0f;
        }

        /// <summary>Отойти от ноутбука: окно закрывается, камера вылетает из экрана обратно в комнату.</summary>
        void Leave() { _start = false; _open = false; StartFly(-1); }

        void FlyTick()
        {
            if (_fly == 0) { if (_open && _fadeIn < 1f) _fadeIn = Mathf.Min(1f, _fadeIn + AdmClock.Dt / 0.3f); return; }
            var cam = Camera.main; if (cam == null) { _fly = 0; return; }
            _flyT += AdmClock.Dt / (_fly > 0 ? FlyInTime : FlyOutTime);
            float u = Mathf.Clamp01(_flyT), k = u * u * u * (u * (u * 6f - 15f) + 10f);   // smootherstep: мягкий старт и мягкая остановка
            if (_fly < 0) k = 1f - k;
            // путь чуть дугой: в середине камера выше прямой — «влетает» сверху-спереди, а не проходит сквозь стол
            var p = Vector3.Lerp(_camPos0, _scrPos, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.04f;
            cam.transform.SetPositionAndRotation(p, Quaternion.Slerp(_camRot0, _scrRot, k));
            if (_flyT < 1f) return;
            if (_fly > 0) { _open = true; _fadeIn = 0f; }
            else { cam.transform.SetPositionAndRotation(_camPos0, _camRot0); if (_orbit != null) _orbit.enabled = true; }
            _fly = 0;
        }

        /// <summary>Сменить картинку на экране 3D-ноутбука: рабочий стол или окно MAI.</summary>
        void UpdateLaptopScreen()
        {
            if (AdmClock.Film) return;   // экран ноутбука показывает живое окно
            if (_scrDesk == null) { _scrDesk = Resources.Load<Texture2D>("LaptopDesktop"); _scrMai = Resources.Load<Texture2D>("LaptopMai"); }
            var lap = FindAnyObjectByType<LaptopTarget>(); if (lap == null) return;
            var tex = _running ? _scrMai : _scrDesk; if (tex == null) return;
            foreach (var r in lap.GetComponentsInChildren<Renderer>(true))
                if (r.name == "Screen") { var m = r.material; m.mainTexture = tex; if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", tex); }
        }

        void Launch()
        {
            _start = false;
            if (_running) return;
            _splashUntil = AdmClock.Now + 1.6f;
            Later(1.6f, () => { _running = true; UpdateLaptopScreen(); });
        }
        void Quit() { _running = false; _menu = -1; _msg = null; UpdateLaptopScreen(); }

        // ------------------------------------------------------------------ рабочий стол Windows
        readonly Dictionary<string, Texture2D> _ic = new Dictionary<string, Texture2D>();
        Texture2D Ic(string n)
        {
            if (!_ic.TryGetValue(n, out var t)) { t = Resources.Load<Texture2D>("Desktop/" + n); _ic[n] = t; }
            return t;
        }
        bool _start;                // открыт «Пуск»
        string _selIcon;            // выделенный значок на столе
        float _splashUntil;         // заставка MAI при запуске
        string _toastTitle, _toastText; float _toastUntil;

        /// <summary>Уведомление Windows в правом нижнем углу.</summary>
        public static void Toast(string title, string text)
        {
            if (Instance == null) return;
            Instance._toastTitle = title; Instance._toastText = text; Instance._toastUntil = AdmClock.Now + 4f;
        }

        void Fill(Rect r, Color c, float rad = 0) => GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, rad);
        void Img(Rect r, string n) { var t = Ic(n); if (t != null) GUI.DrawTexture(r, t, ScaleMode.ScaleToFit, true); }

        void NotInSim(string app) => Toast(app, "В тренажёре на ноутбуке работает только MAI");

        bool DeskIcon(Rect r, string icon, string label)
        {
            bool hov = r.Contains(Event.current.mousePosition);
            if (_selIcon == label) Fill(r, new Color(0.55f, 0.75f, 1f, 0.28f), 4);
            else if (hov) Fill(r, new Color(1, 1, 1, 0.12f), 4);
            Img(new Rect(r.x + (r.width - 40) / 2, r.y + 4, 40, 40), icon);
            var st = new GUIStyle(_txtSmall) { alignment = TextAnchor.UpperCenter, wordWrap = true, normal = { textColor = Color.white } };
            GUI.Label(new Rect(r.x + 1, r.y + 1 + 46, r.width, 30), label, new GUIStyle(st) { normal = { textColor = new Color(0, 0, 0, 0.6f) } });
            GUI.Label(new Rect(r.x, r.y + 46, r.width, 30), label, st);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { _start = false; _selIcon = label; return true; }
            return false;
        }

        bool TaskBtn(Rect r, string icon, bool active = false)
        {
            if (r.Contains(Event.current.mousePosition)) Fill(r, new Color(1, 1, 1, 0.1f), 4);
            Img(new Rect(r.x + 6, r.y + 6, r.width - 12, r.height - 12), icon);
            if (active) Fill(new Rect(r.x + r.width / 2 - 7, r.yMax - 3, 14, 3), new Color(0.45f, 0.75f, 1f), 1.5f);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        void DrawDesktop(float W, float H)
        {
            if (_wall == null) _wall = Resources.Load<Texture2D>("LaptopWallpaper");
            if (_wall != null) GUI.DrawTexture(new Rect(0, 0, W, H), _wall, ScaleMode.ScaleAndCrop);
            else Fill(new Rect(0, 0, W, H), new Color(0.06f, 0.15f, 0.35f));
            float th = 40;
            // клик по пустому месту снимает выделение и закрывает «Пуск»
            if (Event.current.type == EventType.MouseDown && Event.current.mousePosition.y < H - th && !StartRect(W, H, th).Contains(Event.current.mousePosition)) { _selIcon = null; _start = false; }

            // значки рабочего стола (столбиком слева, как в Windows)
            float x = 6, y = 8, cw = 76, ch = 80;
            if (DeskIcon(new Rect(x, y, cw, ch), "thispc", "Этот компьютер") && _dbl()) NotInSim("Этот компьютер"); y += ch + 4;
            if (DeskIcon(new Rect(x, y, cw, ch), "recycle", "Корзина") && _dbl()) NotInSim("Корзина"); y += ch + 4;
            if (DeskIcon(new Rect(x, y, cw, ch), "documents", "Документы") && _dbl()) NotInSim("Документы"); y += ch + 4;
            if (DeskIcon(new Rect(x, y, cw, ch), "mai", "MAI")) Launch(); // на телефоне — одного касания достаточно

            // панель задач
            Fill(new Rect(0, H - th, W, th), new Color(0.11f, 0.12f, 0.15f, 0.97f));
            Fill(new Rect(0, H - th, W, 1), new Color(1, 1, 1, 0.08f));
            float bw = 36, gx = W / 2f - (bw * 5 + 120) / 2f, by = H - th + 2;
            if (TaskBtn(new Rect(gx, by, bw, bw), "start", _start)) _start = !_start; gx += bw;
            // строка поиска
            var sr = new Rect(gx + 4, by + 5, 116, 26);
            Fill(sr, new Color(1, 1, 1, sr.Contains(Event.current.mousePosition) ? 0.16f : 0.1f), 13);
            Img(new Rect(sr.x + 8, sr.y + 6, 14, 14), "search");
            GUI.Label(new Rect(sr.x + 28, sr.y + 3, 80, 20), "Поиск", new GUIStyle(_txtSmall) { normal = { textColor = new Color(1, 1, 1, 0.7f) } });
            if (GUI.Button(sr, GUIContent.none, GUIStyle.none)) _start = true;
            gx += 124;
            if (TaskBtn(new Rect(gx, by, bw, bw), "folder")) NotInSim("Проводник"); gx += bw;
            if (TaskBtn(new Rect(gx, by, bw, bw), "browser")) NotInSim("Браузер"); gx += bw;
            if (TaskBtn(new Rect(gx, by, bw, bw), "settings")) NotInSim("Параметры"); gx += bw;
            if (TaskBtn(new Rect(gx, by, bw, bw), "mai", _running)) Launch();

            // трей: язык, USB, сеть, звук, батарея, часы
            var tw = new GUIStyle(_txtSmall) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            float tx = W - 96;
            GUI.Label(new Rect(tx, H - th, 92, th / 2 + 2), AdmClock.Date.ToString("HH:mm"), new GUIStyle(tw) { alignment = TextAnchor.LowerRight });
            GUI.Label(new Rect(tx, H - th / 2 - 1, 92, th / 2), AdmClock.Date.ToString("dd.MM.yyyy"), new GUIStyle(tw) { alignment = TextAnchor.UpperRight });
            tx -= 26; Img(new Rect(tx, H - th + 12, 16, 16), "battery");
            tx -= 22; Img(new Rect(tx, H - th + 12, 16, 16), "volume");
            tx -= 22; Img(new Rect(tx, H - th + 12, 16, 16), MaiCables.LanOnLaptop ? "net_on" : "net_off");
            if (GUI.Button(new Rect(tx - 2, H - th + 6, 20, 28), GUIContent.none, GUIStyle.none))
                Toast("Сеть", MaiCables.LanOnLaptop ? "Ethernet: подключено (кабель LAN клиента)" : "Нет подключения к Интернету: сетевой кабель не подключён");
            if (_usb != Usb.None) { tx -= 22; Img(new Rect(tx, H - th + 12, 16, 16), "usb"); }
            tx -= 34; GUI.Label(new Rect(tx, H - th, 32, th), "РУС", tw);

            if (_start) DrawStart(W, H, th);

            // подключения (вне Windows: это действия инженера руками) и выход
            if (AdmClock.Film) return;   // в ролике на экране только сам рабочий стол
            DrawWires(new Rect(W - 236, 44, 228, 152));
            if (GUI.Button(new Rect(W - 236, 8, 228, 28), "← Отойти от ноутбука", _btn)) Leave();
        }

        // двойной тап по значку (как двойной клик в Windows)
        float _lastTap; string _lastTapIcon;
        bool _dbl()
        {
            bool d = _lastTapIcon == _selIcon && AdmClock.Now - _lastTap < 0.45f;
            _lastTap = AdmClock.Now; _lastTapIcon = _selIcon; return d;
        }

        Rect StartRect(float W, float H, float th) => new Rect(W / 2f - 210, H - th - 400, 420, 392);

        void DrawStart(float W, float H, float th)
        {
            var r = StartRect(W, H, th);
            Fill(new Rect(r.x + 2, r.y + 3, r.width, r.height), new Color(0, 0, 0, 0.35f), 8);
            Fill(r, new Color(0.17f, 0.18f, 0.22f, 0.98f), 8);
            var sr = new Rect(r.x + 20, r.y + 16, r.width - 40, 28);
            Fill(sr, new Color(0.24f, 0.25f, 0.3f), 14); Img(new Rect(sr.x + 10, sr.y + 7, 14, 14), "search");
            GUI.Label(new Rect(sr.x + 32, sr.y + 4, 200, 20), "Поиск приложений, параметров и документов", new GUIStyle(_txtSmall) { normal = { textColor = new Color(1, 1, 1, 0.6f) } });
            var h = new GUIStyle(_txt) { fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            GUI.Label(new Rect(r.x + 30, r.y + 56, 200, 20), "Закреплено", h);
            string[,] apps = { { "mai", "MAI" }, { "folder", "Проводник" }, { "settings", "Параметры" }, { "browser", "Браузер" }, { "notepad", "Блокнот" }, { "calc", "Калькулятор" }, { "cmd", "Командная строка" }, { "documents", "Документы" } };
            var lbl = new GUIStyle(_txtSmall) { alignment = TextAnchor.UpperCenter, wordWrap = true, normal = { textColor = Color.white } };
            for (int i = 0; i < apps.GetLength(0); i++)
            {
                var c = new Rect(r.x + 22 + (i % 4) * 94, r.y + 84 + (i / 4) * 86, 90, 82);
                if (c.Contains(Event.current.mousePosition)) Fill(c, new Color(1, 1, 1, 0.08f), 6);
                Img(new Rect(c.x + 27, c.y + 8, 36, 36), apps[i, 0]);
                GUI.Label(new Rect(c.x, c.y + 48, c.width, 30), apps[i, 1], lbl);
                if (GUI.Button(c, GUIContent.none, GUIStyle.none)) { _start = false; if (apps[i, 0] == "mai") Launch(); else NotInSim(apps[i, 1]); }
            }
            Fill(new Rect(r.x, r.yMax - 52, r.width, 1), new Color(1, 1, 1, 0.08f));
            Fill(new Rect(r.x + 30, r.yMax - 40, 28, 28), new Color(0.35f, 0.5f, 0.75f), 14);
            GUI.Label(new Rect(r.x + 30, r.yMax - 40, 28, 28), "И", new GUIStyle(h) { alignment = TextAnchor.MiddleCenter });
            GUI.Label(new Rect(r.x + 66, r.yMax - 40, 200, 28), "Инженер", new GUIStyle(_txt) { alignment = TextAnchor.MiddleLeft, normal = { textColor = Color.white } });
            var pw = new Rect(r.xMax - 52, r.yMax - 44, 34, 34);
            if (pw.Contains(Event.current.mousePosition)) Fill(pw, new Color(1, 1, 1, 0.1f), 6);
            Img(new Rect(pw.x + 8, pw.y + 8, 18, 18), "power");
            if (GUI.Button(pw, GUIContent.none, GUIStyle.none)) Leave();   // «питание» — отойти от ноутбука
        }

        void DrawToast(float W, float H)
        {
            if (_toastTitle == null || AdmClock.Now > _toastUntil) return;
            var r = new Rect(W - 330, H - 40 - 92, 318, 84);
            Fill(new Rect(r.x + 2, r.y + 3, r.width, r.height), new Color(0, 0, 0, 0.35f), 8);
            Fill(r, new Color(0.17f, 0.18f, 0.22f, 0.98f), 8);
            Img(new Rect(r.x + 14, r.y + 14, 22, 22), "mai");
            GUI.Label(new Rect(r.x + 46, r.y + 10, r.width - 56, 22), _toastTitle, new GUIStyle(_txt) { fontStyle = FontStyle.Bold, normal = { textColor = Color.white } });
            GUI.Label(new Rect(r.x + 46, r.y + 32, r.width - 56, 48), _toastText, new GUIStyle(_txtSmall) { wordWrap = true, normal = { textColor = new Color(1, 1, 1, 0.85f) } });
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) _toastUntil = 0;
        }

        void DrawSplash(float W, float H)
        {
            var t = Ic("mai_splash"); if (t == null) return;
            float w = Mathf.Min(W * 0.6f, 480), hh = w * t.height / t.width;
            var r = new Rect((W - w) / 2, (H - hh) / 2, w, hh);
            Fill(new Rect(r.x + 4, r.y + 6, w, hh), new Color(0, 0, 0, 0.4f), 2);
            GUI.DrawTexture(r, t, ScaleMode.StretchToFill);
        }

        void Update()
        {
            MaiCables.Tick();
            FlyTick();
            if (!_open) return;
            UpdTick();
            float t = AdmClock.Now;
            while (_queue.Count > 0 && _queue.Peek().at <= t) _queue.Dequeue().act();
        }

        // ------------------------------------------------------------------ подключение и проверки

        string UsbName => _usb == Usb.Board ? "USB: главная плата АДМ (XP13)" : _usb == Usb.Validator ? "USB: валидатор" : "USB: не подключено";

        string TryPlug(Usb to)
        {
            var before = _usb;
            var r = TryPlugInner(to);
            if (_usb != before && _usb != Usb.None) Toast("Устройство USB подключено", _usb == Usb.Board ? "Moniron ADM — главная плата (XP13)" : "Moniron ADM — валидатор (USB-режим)");
            MaiCables.SetUsb(_usb == Usb.Board ? 1 : _usb == Usb.Validator ? 2 : 0);
            return r;
        }

        string TryPlugInner(Usb to)
        {
            if (to == Usb.None) { _usb = Usb.None; return "Кабель USB отключён от АДМ и лежит у ноутбука"; }
            if (machine == null) return "Нет АДМ";
            if (to == Usb.Board)
            {
                var sd = machine.Get(AdmMachine.ServiceDrawerId);
                if (sd != null && !sd.IsOpen) return "Сначала откройте сервисную зону (карта инженера или ключ) — удлинитель USB главной платы у левой рельсы";
                var mb = machine.Get(AdmMachine.BoardId);
                if (mb != null && !mb.Installed) return "Главная плата снята — подключаться некуда";
                _usb = Usb.Board; return "Кабель USB (A-B) подключён к удлинителю USB главной платы (у левой рельсы)";
            }
            var vd = machine.Get(AdmMachine.ValidatorDrawerId);
            if (vd != null && !vd.IsOpen) return "Сначала выдвиньте зону валидатора — разъём USB на валидаторе";
            _usb = Usb.Validator; return "Кабель USB (A-B) подключён к валидатору";
        }

        /// <summary>Связь с главной платой по USB: кабель, питание, исправная плата.</summary>
        bool BoardLink(out string err)
        {
            err = null;
            var mb = machine != null ? machine.Get(AdmMachine.BoardId) : null;
            if (_usb != Usb.Board) err = "Error -1. Ошибка связи USB или системная ошибка. Подключите ПК кабелем USB (A-B) к главной плате АДМ (Компоненты → подключение внизу окна).";
            else if (!machine.Powered) err = "Error -1. Ошибка связи USB. АДМ выключена: включите питание кнопкой на ИБП.";
            else if (mb == null || !mb.Installed || mb.Condition == ComponentCondition.Damaged) err = "Error -4. Ошибка передачи данных. Переподключите кабель USB, перезагрузите АДМ и ПК.";
            return err == null;
        }

        /// <summary>Связь с валидатором по USB: кабель к валидатору и валидатор в USB-режиме (состояние −5).</summary>
        bool ValidatorLink(out string err)
        {
            err = null;
            var v = machine != null ? machine.Get(AdmMachine.ValidatorId) : null;
            if (_usb != Usb.Validator) err = "USB ERROR connect device. Подключите ПК кабелем USB (A-B) к валидатору.";
            else if (!machine.Powered) err = "USB ERROR connect device. АДМ выключена — у валидатора нет питания.";
            else if (machine.OverrideOr("validator_state", "") != "-5" && machine.ValidatorState != -5)
                err = "USB ERROR connect device. Валидатор не в USB-режиме: сервисный режим → «Тестовый режим валидатора», состояние 4, держать SET до сигнала (станет −5) — или переключатели №1-ON, №2-ON, №3-ON, №4-OFF.";
            else if (v == null || !v.Installed) err = "ERROR connect device. Валидатор не установлен.";
            return err == null;
        }

        bool ValidatorOkForBoard(out string err)
        {
            err = null;
            if (machine.ValidatorState == -5 && machine.OverrideOr("validator_state", "") != "-5")
                err = "Error -14. Ошибка связи между платой АДМ и валидатором. Проверьте кабель валидатора (XP21) и переключатели валидатора.";
            return err == null;
        }

        // ------------------------------------------------------------------ выполнение

        void Log(string s) { _out.Add(s); if (_out.Count > 500) _out.RemoveRange(0, _out.Count - 500); _outScroll.y = 1e6f; }
        void Head(string s) { Log("======"); Log(s); Log("======"); Log(""); }
        float _rate = 1f;                   // съёмка: загрузка идёт быстрее
        void Later(float dt, Action a) { _t0 = Mathf.Max(_t0, AdmClock.Now) + dt * _rate; _queue.Enqueue((_t0, a)); }
        void LaterLog(float dt, string s) => Later(dt, () => Log(s));
        void Box(string title, string text) => Dlg(title, text, 0, null, "ОК");
        /// <summary>Сообщение Windows: icon 0 — нет, 1 — «i», 2 — ошибка; кнопки слева направо, act получает номер нажатой.</summary>
        void Dlg(string title, string text, int icon, Action<int> act, params string[] btns) { _msgTitle = title; _msg = text; _msgIcon = icon; _msgBtns = btns; _onBtn = act; _onOk = null; _onSn = null; _msgAskSn = false; }
        int _msgIcon; string[] _msgBtns = { "ОК" }; Action<int> _onBtn;
        void AskSn(string title, string text, Action<string> onSn) { _msgTitle = title; _msg = text; _onSn = onSn; _onOk = null; _onBtn = null; _msgIcon = 0; _msgBtns = new[] { "ОК" }; _msgAskSn = true; _snInput = ""; }
        void Fail(string err) { Log(err); Box("Ошибка", err); }
        void Done(float dt, string code) => Later(dt, () => { Log(code); Box("Moniron ADM Inspector", code); });

        // ---- окна сценария по видео заказчика 26.12: 1 — серийный номер, 2 — ключ Arcus, 3 — сетевые параметры
        int _ask, _net = -1; string _sn1 = "", _sn2 = ""; bool _netOpen, _arcOpen; float _arcScroll;
        string[] _arcMatches;
        const string Res = @"C:\Users\user\AppData\Roaming\Moniron ADM Inspector\resources\firmwares\";
        const string TrainKey = "204117_5B7E1C.bin";       // учебный ключ: контрольная сумма из ячейки [09] чека терминала
        static readonly string[] Nets = { "Параметры сети DHCP.yaml", "Параметры сети Proxy мониторинг.yaml", "Параметры сети Интернет с телефона DHCP.yaml", "Параметры сети Магнит.yaml", "Свободные параметры сети.yaml" };
        static string[] _keys;
        /// <summary>Файлы ключей: вид имён как в MAI, сами номера и контрольные суммы вымышлены.</summary>
        static string[] Keys()
        {
            if (_keys != null) return _keys;
            var r = new System.Random(6); var l = new List<string> { TrainKey }; int n = 191000;
            for (int i = 0; i < 90; i++) { n += r.Next(7, 420); l.Add($"{n}_{r.Next(0x100000, 0xFFFFFF):X6}.bin"); }
            l.Sort(StringComparer.Ordinal); return _keys = l.ToArray();
        }
        static string ArcusText(string input)
        {
            // На русской клавиатуре буквы с чека легко набрать кириллицей.
            string text = string.Concat(input.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
            text = text.Replace('А', 'A').Replace('В', 'B').Replace('С', 'C').Replace('Е', 'E');
            return text.Length == 8 && text.EndsWith("00", StringComparison.Ordinal) ? text.Substring(0, 6) : text;
        }

        public static string[] ArcusMatches(string input)
        {
            string query = ArcusText(input ?? "");
            return Array.FindAll(Keys(), file => file.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        void SetArcusList(bool open, bool all = false)
        {
            _arcMatches = !open ? null : all ? Keys() : ArcusMatches(_arcus);
            _arcOpen = _arcMatches != null && _arcMatches.Length > 0;
            _arcScroll = 0;
        }

        // На чеке Ingenico после трёх байтов контрольной суммы печатается ещё «00».
        // В журнал MAI всегда записываем имя файла из каталога, даже при вводе с чека.
        public static string ResolveArcusFile(string input, bool pnr)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;
            string value = ArcusText(input);
            string suffix = value.Length == 6 ? "_" + value + ".bin" : null;
            foreach (string file in Keys())
            {
                if (pnr && file != TrainKey) continue;
                if (file.Equals(value, StringComparison.OrdinalIgnoreCase) ||
                    (suffix != null && file.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))) return file;
            }
            return null;
        }
        static string Sn13(string v) { v = v.Trim(); return v.Length == 13 ? v : "26" + v.PadLeft(11, '0'); }
        static bool SnOk(string v) { v = v.Trim(); return v.Length > 0 && System.Linq.Enumerable.All(v, char.IsDigit) && (v.Length <= 11 || v.Length == 13 && v.StartsWith("26")); }
        static bool IpOk(string v) { var o = v.Trim().Split('.'); if (o.Length != 4) return false; foreach (var x in o) if (!int.TryParse(x, out int n) || n < 0 || n > 255) return false; return true; }
        string ArcusFile => ResolveArcusFile(_arcus, PnrMode.Active);
        bool AskOk => _ask == 1 ? SnOk(_sn1) && _sn1.Trim() == _sn2.Trim() : _ask == 2 ? ArcusFile != null : IpOk(_tf1) && IpOk(_tf2) && IpOk(_tf3) && IpOk(_tf4) && IpOk(_tf5);

        void AskFrom(int k)
        {
            var sc = ScnTable[Mathf.Clamp(_sel, 0, ScnTable.Length - 1)];
            if (k == 2 && !(sc.Bank == "Газпромбанк" && sc.Term == "Ingenico")) k = 3;                    // у остальных банков ключ задан в сценарии
            if (k == 3 && !(sc.Name.Contains("Универсальный") || sc.Net == Stat || sc.Name.Contains("Ароматный"))) k = 4;
            _ask = k > 3 ? 0 : k; SetArcusList(false); _netOpen = false;
            if (_ask == 3) { _net = -1; _tf1 = _tf2 = _tf3 = _tf4 = _tf5 = ""; }
            if (k == 1) Head("set adm serial"); else if (k == 2) Head("Arcus keys"); else if (k == 3) Head("Static IP");
            else { Log("======"); Log($"STARTED AT {AdmClock.Date:dd.MM.yyyy HH:mm:ss}"); Log("======"); Log(""); RunScenario(); }
        }
        void AskNext()
        {
            if (!AskOk) return;
            EndField();
            if (_ask == 1) { Log("ADM Serial number: " + Sn13(_sn1)); Log("ADM Serial number repeat: " + Sn13(_sn2)); AskFrom(2); }
            else if (_ask == 2) { Log("Arcus Key binary: " + Res + @"ArcusKeys\" + ArcusFile); AskFrom(3); }
            else
            {
                if (_net >= 0) Log($"Predefined values: IP address:{_tf1};mask:{_tf2};IP router:{_tf3};DNS1:{_tf4};DNS2:{_tf5}");
                foreach (var (a, b) in new[] { ("IP address: //IP", _tf1), ("mask: //mask", _tf2), ("IP router: //router IP", _tf3), ("DNS1: //DNS 1", _tf4), ("DNS2: //DNS 2", _tf5) }) { Log(a); Log(b.Trim()); }
                AskFrom(4);
            }
        }

        void Px(Rect q, Color c) => GUI.DrawTexture(q, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, 0);
        GUIStyle _bare; string _caret = "";
        // IMGUI может повторно использовать идентификатор поля Arcus для IP.
        // На Android результат ввода принадлежит только открывшему клавиатуру полю.
#if UNITY_ANDROID && !UNITY_EDITOR
        TouchScreenKeyboard _keyboard;
        string _keyboardField;
#endif
        void EndField()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_keyboard != null) _keyboard.active = false;
            _keyboard = null;
            _keyboardField = null;
#endif
            GUI.FocusControl(null);
        }
        /// <summary>Съёмка: параметры уже введены, сразу ход загрузки.</summary>
        void FilmRun() { _sn1 = _sn2 = ClientMenu.SerialNumber; _arcus = TrainKey; _tf1 = "192.168.1.50"; _tf2 = "255.255.255.0"; _tf3 = "192.168.1.1"; _tf4 = _tf5 = "0.0.0.0"; _t0 = AdmClock.Now; _rate = 0.5f; AskFrom(4); }
        /// <summary>Поле ввода MAI: розовое с красной рамкой, пока значение не подходит, потом белое.</summary>
        string Fld(Rect q, string v, string id, bool ok)
        {
            Px(q, ok ? new Color(0.55f, 0.72f, 0.86f) : new Color(0.86f, 0.22f, 0.28f)); Px(new Rect(q.x + 1, q.y + 1, q.width - 2, q.height - 2), ok ? Color.white : new Color(1f, 0.79f, 0.85f));
            _bare ??= new GUIStyle(_txt) { wordWrap = false, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(3, 3, 0, 0), margin = new RectOffset() };
            if (AdmClock.Film)   // съёмка: текст «печатается» сценарием, каретка в конце набранного
            {
                if (GUI.Button(q, GUIContent.none, GUIStyle.none)) _caret = id; GUI.Label(new Rect(q.x + 1, q.y + 1, q.width - 2, q.height - 2), v ?? "", _bare);
                if (_caret == id && Mathf.Repeat(AdmClock.Now, 1.06f) < 0.6f) Px(new Rect(q.x + 5 + (string.IsNullOrEmpty(v) ? 0 : _bare.CalcSize(new GUIContent(v)).x - 6), q.y + 4, 1, q.height - 8), new Color(0.1f, 0.1f, 0.12f));
                return v ?? "";
            }
            var inner = new Rect(q.x + 1, q.y + 1, q.width - 2, q.height - 2);
#if UNITY_ANDROID && !UNITY_EDITOR
            if (TouchScreenKeyboard.isSupported && !TouchScreenKeyboard.isInPlaceEditingAllowed)
            {
                if (_keyboard != null && _keyboardField == id)
                {
                    v = _keyboard.text ?? "";
                    if (_keyboard.status != TouchScreenKeyboard.Status.Visible) EndField();
                }
                if (GUI.Button(inner, v ?? "", _bare) && _keyboardField != id)
                {
                    EndField();
                    _keyboard = TouchScreenKeyboard.Open(v ?? "", TouchScreenKeyboardType.Default, false);
                    _keyboardField = _keyboard != null ? id : null;
                }
                return v ?? "";
            }
#endif
            return WebText.Field(inner, v ?? "", _bare, id);
        }
        /// <summary>Рамка дочернего окна с заголовком; возвращает нажатие на крестик.</summary>
        bool Child(Rect r, string title)
        {
            Px(new Rect(r.x + 4, r.y + 5, r.width, r.height), new Color(0, 0, 0, 0.20f)); Px(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), new Color(0.42f, 0.42f, 0.45f)); Px(r, Color.white);
            Img(new Rect(r.x + 5, r.y + 4, 16, 15), "mai"); GUI.BeginClip(new Rect(r.x + 26, r.y + 1, r.width - 128, 22)); GUI.Label(new Rect(0, 1, 900, 20), title, _title); GUI.EndClip();
            Px(new Rect(r.xMax - 82, r.y + 11.5f, 10, 1), new Color(0.2f, 0.2f, 0.22f)); GUI.DrawTexture(new Rect(r.xMax - 56, r.y + 5, 13, 13), _gBox); GUI.DrawTexture(new Rect(r.xMax - 25, r.y + 4, 15, 15), _gClose);
            return GUI.Button(new Rect(r.xMax - 32, r.y, 32, 22), GUIContent.none, GUIStyle.none);
        }
        const float PopRow = 18f;
        bool _popDragged;
        float _popDownY;
        /// <summary>Выпадающий список под полем; возвращает выбранную строку или −2.</summary>
        int PopList(Rect f, string[] it, bool blank, ref float scroll, float H)
        {
            const float rh = PopRow; int n = it.Length + (blank ? 1 : 0), res = -2; float h = Mathf.Min(n * rh, Mathf.Floor((H - f.yMax - 6) / rh) * rh), max = Mathf.Max(0, n * rh - h); var q = new Rect(f.x, f.yMax, f.width, h + 2);
            Px(new Rect(q.x + 3, q.y + 4, q.width, q.height), new Color(0, 0, 0, 0.18f)); Px(q, new Color(0.55f, 0.55f, 0.58f)); q = new Rect(q.x + 1, q.y + 1, q.width - 2, h); Px(q, Color.white);
            if (Event.current.type == EventType.ScrollWheel && q.Contains(Event.current.mousePosition)) { scroll += Event.current.delta.y * rh; Event.current.Use(); }
            var e = Event.current;
            if (e.type == EventType.MouseDown) { _popDownY = e.mousePosition.y; _popDragged = false; }
            if (e.type == EventType.MouseDrag && max > 0 && q.Contains(e.mousePosition))
            {
                if (Mathf.Abs(e.mousePosition.y - _popDownY) > 6) _popDragged = true;
                if (_popDragged) scroll -= e.delta.y;
            }
            scroll = Mathf.Clamp(scroll, 0, max); GUI.BeginClip(q); var mp = Event.current.mousePosition;
            for (int i = 0; i < n; i++)
            {
                var b = new Rect(0, i * rh - scroll, q.width - (max > 0 ? 14 : 0), rh); if (b.yMax < 0 || b.y > h) continue;
                if (b.Contains(mp)) { Px(b, new Color(0.62f, 0.85f, 0.95f)); Px(new Rect(b.x + 1, b.y + 1, b.width - 2, b.height - 2), new Color(0.85f, 0.94f, 0.98f)); }
                int k = blank ? i - 1 : i; if (k >= 0) GUI.Label(new Rect(4, b.y - 1, b.width - 6, rh + 2), it[k], _title);
                if (GUI.Button(b, GUIContent.none, GUIStyle.none) && !_popDragged) res = k;
            }
            if (max > 0) { Px(new Rect(q.width - 14, 0, 14, h), new Color(0.94f, 0.94f, 0.94f)); float th = Mathf.Max(20, h * h / (n * rh)); Px(new Rect(q.width - 13, (h - th) * scroll / max, 12, th), new Color(0.76f, 0.76f, 0.76f)); }
            GUI.EndClip(); return res;
        }

        void DrawAsk(float W, float H)
        {
            string[] txt = _ask == 1 ? new[] { "Данная команда позволяет записать в плату АДМ серийный номер и выбрать тип АДМ.", "Введите серийный номер, выберите тип АДМ и нажмите кнопку \"Выполнить\"", "ВНИМАНИЕ! Серийный номер считывать с панели следующего образца:" }
                : _ask == 2 ? new[] { "Данная команда позволяет загрузить ключ АДМ (Arcus).", "Контрольная сумма ключа в ПО Ingenico находится в ячейке \"09\" в меню: Настройки - Пин-пад - CD ключей.", "Контрольная сумма ключа в ПО Inversum находится в ячейке \"ETK\" в меню: Настройки системы - Ключи - Контрольные суммы.", "Контрольная сумма ключа в PAX находится в ячейке \"TEMK\" в меню: Параметры - Контрольные суммы ключей.", "Введите контрольную сумму ключа АДМ (Arcus) и нажмите кнопку \"Выполнить\"" }
                : new[] { "Данная команда позволяет загрузить сетевые параметры АДМ.", "Параметры сетевых настроек см. в заявке.", "DNS вводятся как \"0.0.0.0\".", "Для запуска нажмите кнопку \"Выполнить\"", "", "Введите (IP, Маску, Шлюз) или выберите предустановленные значения из списка и нажмите кнопку \"Выполнить\"" };
            if (_ask == 2 && PnrMode.Active)
                txt = new[] { "Загрузка ключа АДМ (Arcus)", "Найдите строку «Ключ[09] CD» на чеке Ingenico.",
                    "Введите шесть символов контрольной суммы или все четыре пары с чека.",
                    "Пробелы и регистр букв не важны. Можно выбрать файл из списка.",
                    "Когда поле станет белым, нажмите «Выполнить»." };
            var st = new GUIStyle(_txt) { wordWrap = false }; float w = 0; foreach (var l in txt) w = Mathf.Max(w, st.CalcSize(new GUIContent(l)).x); w += 18;
            float h = _ask == 1 ? 454 : _ask == 2 ? 184 : 454; var r = new Rect(Mathf.Round((W - w) / 2), _ask == 2 ? 70 : Mathf.Round((H - h) / 2), w, h);
            bool cancel = Child(r, txt[0] + (_ask == 1 || _ask == 2 && PnrMode.Active ? "" : txt[1])); float x = r.x + 8, y = r.y + 30, fw = r.width - 12;
            foreach (var l in txt) { GUI.Label(new Rect(x, y, fw, 20), l, st); y += 17; }
            Rect pop = default;
            if (_ask == 1)
            {
                y += 6; GUI.DrawTexture(new Rect(r.x + (r.width - 390) / 2, y, 390, 200), Ic("mai_plate")); y += 210; bool ok = AskOk;
                GUI.Label(new Rect(x, y, fw, 20), "Введите серийный номер АДМ с левой панели:", st); _sn1 = Fld(new Rect(r.x + 5, y + 21, r.width - 10, 22), _sn1, "mai_sn1", ok); y += 56;
                GUI.Label(new Rect(x, y, fw, 20), "Введите серийный номер АДМ с правой панели:", st); _sn2 = Fld(new Rect(r.x + 5, y + 21, r.width - 10, 22), _sn2, "mai_sn2", ok);
            }
            else if (_ask == 2)
            {
                y += 8; pop = new Rect(r.x + 5, y, r.width - 10, 23);
                var field = pop;
                if (!AdmClock.Film) field.width -= 26;
                string was = _arcus;
                _arcus = Fld(field, _arcus, "mai_arcus", AskOk);
                // При точном совпадении оставляем файл доступным для выбора.
                if (was != _arcus) SetArcusList(!string.IsNullOrWhiteSpace(_arcus));
                if (!AdmClock.Film)
                {
                    var arrow = new Rect(field.xMax, y, 26, 23);
                    Px(arrow, new Color(0.925f, 0.925f, 0.93f));
                    GUI.DrawTexture(new Rect(arrow.x + 7, y + 5, 12, 12), _gChevDown);
                    if (GUI.Button(arrow, GUIContent.none, GUIStyle.none))
                    {
                        EndField();
                        SetArcusList(!_arcOpen, all: true);
                    }
                }
            }
            else
            {
                y += 6; pop = new Rect(r.x + 5, y, r.width - 10, 22); Px(pop, new Color(0.62f, 0.64f, 0.68f)); Px(new Rect(pop.x + 1, pop.y + 1, pop.width - 2, 20), new Color(0.925f, 0.925f, 0.93f)); GUI.Label(new Rect(pop.x + 4, pop.y + 1, fw, 20), _net >= 0 ? Nets[_net] : "", _title); GUI.DrawTexture(new Rect(pop.xMax - 17, pop.y + 5, 12, 12), _gChevDown);
                if (GUI.Button(pop, GUIContent.none, GUIStyle.none)) { EndField(); _netOpen = !_netOpen; }
                y += 27;
                // Строки раскрытого списка перекрывают поля IP и маски.
                var ev = Event.current; var type = ev.type;
                var list = new Rect(pop.x, pop.yMax, pop.width, (Nets.Length + 1) * PopRow + 2);
                if (_netOpen && ev.isMouse && list.Contains(ev.mousePosition)) ev.type = EventType.Ignore;
                else if (_netOpen && type == EventType.MouseDown) _netOpen = false;
                string N(string label, string v, string id) { GUI.Label(new Rect(x, y, fw, 20), label, st); v = Fld(new Rect(r.x + 5, y + 20, r.width - 10, 22), v, id, IpOk(v ?? "")); y += 48; return v; }
                _tf1 = N("IP адрес (формат W.X.Y.Z):", _tf1, "mai_n1"); _tf2 = N("Маска подсети (формат W.X.Y.Z):", _tf2, "mai_n2"); _tf3 = N("IP маршрутизатора - Шлюз (формат W.X.Y.Z):", _tf3, "mai_n3"); _tf4 = N("DNS 1 (формат W.X.Y.Z)", _tf4, "mai_n4"); _tf5 = N("DNS 2 (формат W.X.Y.Z):", _tf5, "mai_n5");
                if (ev.type == EventType.Ignore) ev.type = type;
            }
            bool can = AskOk;
            if (MaiBtn(new Rect(r.xMax - 150, r.yMax - 28, 78, 22), "Выполнить", can)) AskNext();
            else if (MaiBtn(new Rect(r.xMax - 64, r.yMax - 28, 58, 22), "Отмена", true) || cancel) { EndField(); _ask = 0; Log("Выполнение прервано пользователем"); }
            if (_ask == 2 && _arcOpen)
            {
                var matches = AdmClock.Film ? ArcusMatches(_arcus) : _arcMatches;
                // Не перекрывать «Выполнить» и «Отмена» даже при неполной сумме.
                if (!AdmClock.Film) pop.xMax = r.xMax - 158;
                if (matches.Length > 0)
                {
                    int i = PopList(pop, matches, false, ref _arcScroll, H);
                    if (i >= 0) { EndField(); _arcus = matches[i]; SetArcusList(false); }
                }
            }
            if (_ask == 3 && _netOpen)
            {
                float z = 0; int i = PopList(pop, Nets, true, ref z, H);
                if (i > -2) { _net = i; _netOpen = false; GUI.FocusControl(null); if (i == 0 || i == 2) _tf1 = _tf2 = _tf3 = _tf4 = _tf5 = "0.0.0.0"; else if (i == 1) { _tf1 = "1.1.1.1"; _tf2 = _tf3 = _tf4 = _tf5 = "0.0.0.0"; } else { _tf1 = _tf2 = _tf3 = ""; _tf4 = _tf5 = i < 0 ? "" : "0.0.0.0"; } }
            }
        }
        /// <summary>Кнопка MAI: серая с тонкой рамкой, недоступная — бледная.</summary>
        bool MaiBtn(Rect q, string t, bool on)
        {
            bool hot = on && q.Contains(Event.current.mousePosition); Px(q, !on ? new Color(0.78f, 0.80f, 0.82f) : hot ? new Color(0.24f, 0.50f, 0.69f) : new Color(0.44f, 0.44f, 0.47f)); Px(new Rect(q.x + 1, q.y + 1, q.width - 2, q.height - 2), !on ? new Color(0.955f, 0.955f, 0.955f) : hot ? new Color(0.75f, 0.90f, 0.99f) : new Color(0.867f, 0.867f, 0.867f));
            GUI.Label(q, t, new GUIStyle(_title) { alignment = TextAnchor.MiddleCenter, padding = new RectOffset(), normal = { textColor = on ? new Color(0.1f, 0.1f, 0.12f) : new Color(0.56f, 0.56f, 0.58f) } });
            return GUI.Button(q, GUIContent.none, GUIStyle.none) && on;
        }

        void Cancel()
        {
            if (!Busy && _calStage == 0) return;
            _queue.Clear(); _calStage = 0;
            Log("Выполнение команды отменено пользователем");
        }

        void Execute()
        {
            if (Busy) return;
            _t0 = AdmClock.Now;
            string err;
            switch (_cmd)
            {
                case Cmd.Scenario:
                    {   // порядок окон — по видео заказчика 26.12: «Информация» → «Внимание 1» → СН дважды → ключ Arcus → сеть → загрузка
                        var sc = ScnTable[Mathf.Clamp(_sel, 0, ScnTable.Length - 1)]; _out.Clear();
                        Head($"Script name is \"{sc.Name.Replace(".yaml", "")}.\""); _sn1 = _sn2 = _arcus = _tf1 = _tf2 = _tf3 = _tf4 = _tf5 = ""; _net = -1;
                        if (!sc.Adm || sc.Kind == "conf_adm") { RunScenario(); break; }
                        string info = sc.Bank == "Газпромбанк" && sc.Term == "Ingenico" ? "Сценарий предназначен для АДМ с мониторингом Moniron MOST™ и терминальным ПО Ingenico, обслуживаемых Газпромбанком.\n\nКонфигурация в сценарии поддерживает функционал виртуальной карты. Включать при указании в заявке.\n\nДля включения функционала Отключение печати чека кассира отдельно загрузите нужную конфигурацию."
                            : "Сценарий предназначен для: " + sc.Name.Replace(".yaml", "") + ".";
                        Dlg("Информация", info, 1, _ => Dlg("Внимание 1", "СНИМИТЕ ЛОГИ ПЕРЕД НАЧАЛОМ СЦЕНАРИЯ!!!!\n\nНажмите 'OK' для продолжения.\nНажмите 'Отмена' для прекращения сценария.", 1, b => { if (b == 0) AskFrom(1); }, "ОК", "Отмена"), "ОК");
                    }
                    break;
                case Cmd.Bootloader:
                    if (!BoardLink(out err)) { Fail(err); return; }
                    Log("Загрузка загрузчика (bootloader) контроллера…");
                    LaterLog(1.2f, "Проверка загрузчика в главной плате АДМ");
                    Done(0.8f, "Error -11. Загрузчик (bootloader) уже загружен в главную плату АДМ. Загружается один раз!");
                    break;
                case Cmd.Controller:
                    if (!BoardLink(out err)) { Fail(err); return; }
                    Progress("Загрузка " + Files(_cmd)[_sel], 6);
                    Done(0.6f, "Code 7. Успешная загрузка ПО главной платы АДМ");
                    break;
                case Cmd.Validator:
                    if (!BoardLink(out err)) { Fail(err); return; }
                    if (!ValidatorOkForBoard(out err)) { Fail(err); return; }
                    Progress("Загрузка через главную плату: " + Files(_cmd)[_sel], 8);
                    Done(0.6f, _sel == 0 ? "Code 2. Успешная загрузка ПО валидатора. Загрузите файл Data, затем почистите датчики и откалибруйте валидатор."
                                         : "Code 14. Успешная загрузка компонентов валидатора (файл Data, загрузчика [bootloader])");
                    break;
                case Cmd.Display:
                    if (!BoardLink(out err)) { Fail(err); return; }
                    Progress("Загрузка ПО дисплея (только ADM DISPLAY 3, чёрный текстолит)", 4);
                    Done(0.5f, "Успешно");
                    break;
                case Cmd.WriteSn:
                    if (!BoardLink(out err)) { Fail(err); return; }
                    {
                        var sn = _tf1.Trim();
                        if (sn.Length != 13 || !sn.StartsWith("26") || !System.Linq.Enumerable.All(sn, char.IsDigit) && !sn.Contains("X"))
                        { Box("Некоторые параметры содержат ошибки:", "Серийный номер должен быть 13-значным числом, начинающимся с «26» и с центральным выравниванием цифрой «0» ИЛИ последними значащими цифрами (не более 11 знаков)."); return; }
                    }
                    Log($"Запись серийного номера {_tf1} (модель АДМ: {Files(_cmd)[_sel]})");
                    if (_tf1.Trim() == ClientMenu.SerialNumber) Done(1f, "Code 0. Записываемый СН и СН в плате одинаковые");
                    else Done(1f, "Error -2. СН уже записан. Записать СН можно только один раз: если СН в главной плате неправильный — замените главную плату.");
                    break;
                case Cmd.AccessPoint:
                    if (!BoardLink(out err)) { Fail(err); return; }
                    Log($"Загрузка точки доступа мониторинга Moniron MOST™: IP {_tf1}, порт {_tf2}");
                    Done(1.2f, "Code 0. Успешная загрузка точки доступа мониторинга Moniron MOST™");
                    break;
                case Cmd.Config:
                    if (!BoardLink(out err)) { Fail(err); return; }
                    Log("Загрузка конфигурации " + Files(_cmd)[_sel]);
                    Done(1.5f, "Code 0. Успешная загрузка конфигурации");
                    break;
                case Cmd.Cards:
                    if (!BoardLink(out err)) { Fail(err); return; }
                    Log("Загрузка диапазона карт " + Files(_cmd)[_sel]);
                    Done(1.2f, "Code 8. Успешная загрузка диапазона с картами");
                    break;
                case Cmd.Arcus:
                    if (!BoardLink(out err)) { Fail(err); return; }
                    if (_arcus.Replace(" ", "").Length < 6) { Fail("Error -13. Ошибка загрузки Аркус ключа: введите ключ полностью."); return; }
                    Log("Загрузка Arcus ключа…");
                    Done(1.2f, "Code 6. Успешная загрузка Arcus ключа");
                    break;
                case Cmd.Network:
                    if (!BoardLink(out err)) { Fail(err); return; }
                    Log($"Сетевые настройки АДМ: IP {_tf1}, маска {_tf2}, шлюз {_tf3}, DNS1 {_tf4}, DNS2 {_tf5}");
                    Done(1.2f, "Code 0. Успешная загрузка сетевых параметров АДМ");
                    break;
                case Cmd.BindValidator:
                    if (!BoardLink(out err)) { Fail(err); return; }
                    if (!ValidatorOkForBoard(out err)) { Fail("Error -3. Ошибка привязки валидатора: нет связи с валидатором или валидатор уже привязан. Проверьте переключатели валидатора."); return; }
                    Log("Привязка валидатора к главной плате АДМ…");
                    Done(1.5f, "Code 0. Успешная привязка валидатора");
                    break;
                case Cmd.ReadSn:
                    if (!BoardLink(out err)) { Fail(err); return; }
                    Log("Считывание серийного номера из главной платы АДМ…");
                    LaterLog(1f, $"Серийный номер {ClientMenu.SerialNumber} записан в плату.");
                    LaterLog(0.1f, "Проверьте соответствие СН с наклейками на АДМ.");
                    Done(0.3f, "Code 55. Информация считана успешно");
                    break;
                case Cmd.VirtPrinter:
                    if (!BoardLink(out err)) { Fail(err); return; }
                    Log("Чтение данных виртуального принтера (на плате АДМ удерживайте SET 5 с до сигнала)…");
                    LaterLog(1.2f, "---- Чек сервисной информации ----");
                    LaterLog(0.1f, $"Версия: {machine.firmwareVersion},{machine.validatorVersion},39");
                    LaterLog(0.1f, $"Состояние: {machine.StateCode}   Маска: {machine.Mask}   Ошибка сейфа: {machine.SafeError}");
                    LaterLog(0.1f, $"Валидатор: состояние {machine.ValidatorState}, самотест {machine.Selftest}");
                    LaterLog(0.1f, "Экран: " + string.Join(" | ", machine.DisplayLines()).Replace("  ", " ").Trim());
                    Later(0.3f, () => { Log("Code 10. Информация считана успешно"); AskSn("Виртуальный принтер", "Code 10. Информация считана успешно.\nВведите СН АДМ:", SaveVirt); });
                    break;
                case Cmd.ValSensors:
                    if (!ValidatorLink(out err)) { Fail(err); return; }
                    Log("Считывание показаний датчиков валидатора…");
                    LaterLog(0.8f, $"Old sensors: END = {Sens("END", "224")} UV = {Sens("UV", "86")} ST1/2 = {Sens("ST1", "159")}/{Sens("ST2", "161")}");
                    LaterLog(0.2f, $"Current sensors: END = {Sens("END", "224")} UV = {Sens("UV", "86")} ST1/2 = {Sens("ST1", "159")}/{Sens("ST2", "161")}");
                    LaterLog(0.1f, "Светодиоды входных датчиков признаются негодными и подлежат замене, если показания открытых датчиков меньше 30. То же — для датчиков End.");
                    Done(0.2f, "Code 0. Показания датчиков считаны успешно");
                    break;
                case Cmd.ValCalibSensors:
                    if (!ValidatorLink(out err)) { Fail(err); return; }
                    Log("Калибровка датчиков ST1, ST2, END, UV…");
                    if (SensorsBad()) Later(1.5f, () => Fail("ERROR auto work sensors. Проверьте показания датчиков (Считать показания датчиков), почистите датчики; при повторе — замените датчики, проверьте разъёмы."));
                    else Done(1.5f, "Code 0. Датчики откалиброваны успешно");
                    break;
                case Cmd.ValCalibPaper:
                    if (!ValidatorLink(out err)) { Fail(err); return; }
                    StartPaperCalibration(); break;
                case Cmd.ValFwDirect:
                    if (!ValidatorLink(out err)) { Fail(err); return; }
                    Progress("Загрузка напрямую: " + Files(_cmd)[_sel], 8);
                    Done(0.6f, _sel == 0 ? "Code 2. Успешная загрузка ПО валидатора" : "Code 14. Успешная загрузка компонентов валидатора (файл Data, загрузчика [bootloader])");
                    break;
                case Cmd.ValInfo:
                    if (!ValidatorLink(out err)) { Fail(err); return; }
                    Log("Считывание информации о валидаторе…");
                    LaterLog(0.8f, $"VAL SOFT: {machine.validatorVersion}");
                    LaterLog(0.1f, "VAL DATA: Validator_prog_Data39");
                    LaterLog(0.1f, "VAL LOADER ID: L19, CRC 150038AA");
                    LaterLog(0.1f, $"PWM: {(machine.Get(AdmMachine.ValidatorId)?.Condition == ComponentCondition.Jammed ? 2260 : 1840)}  (норма 1500…2100)");
                    LaterLog(0.1f, "Calibration version: 91");
                    LaterLog(0.1f, "Data of last calibration: " + (_calRes == "" ? "—" : AdmClock.Date.ToString("'D'yyMMdd'_T'HHmmssfff")));
                    LaterLog(0.1f, "Calibration step: " + (_calRes == "BAD" ? "255" : "133") + "   Calibration code: " + (_calRes == "BAD" ? "1" : "0"));
                    LaterLog(0.1f, "Test1 code: " + (_calRes == "BAD" ? "1" : "3") + "   Test2 code: " + (_calRes == "BAD" ? "1" : "3") + "   Bad paper code: 0");
                    LaterLog(0.1f, $"Sensors: ST1/2 = {Sens("ST1", "159")}/{Sens("ST2", "161")} END = {Sens("END", "224")} UV = {Sens("UV", "86")}");
                    Done(0.2f, "Code 0. Информация считана корректно");
                    break;
                case Cmd.ReadLogs:
                    if (!BoardLink(out err)) { Fail(err); return; }
                    Progress("Считывание лога АДМ", 5);
                    Later(0.4f, () => { Log("Code 0. Успешное считывание лога АДМ"); AskSn("Считать логи", "Code 0. Успешное считывание лога АДМ.\nВведите СН АДМ:", SaveLog); });
                    break;
                case Cmd.StaticIp:
                    Log($"Интерфейс «Ethernet»: IP {_tf1}, маска {_tf2}, шлюз {_tf3}");
                    Done(1f, "Code 0. Сетевые настройки применены успешно");
                    break;
                case Cmd.DynamicIp:
                    Log("Интерфейс «Ethernet»: получение адреса по DHCP");
                    Done(1f, "Code 0. Сетевые настройки применены успешно");
                    break;
                case Cmd.CommTest: RunCommTest(); break;
                default: break;
            }
        }

        void Progress(string what, int steps)
        {
            Log(what);
            for (int i = 1; i <= steps; i++) { int p = i * 100 / steps; LaterLog(0.35f, $"  … {p}%"); }
        }

        string Sens(string k, string def) => SensorsBad() && (k == "ST1" || k == "ST2") ? machine.OverrideOr(k, "27") : machine.OverrideOr(k, def);
        bool SensorsBad()
        {
            var v = machine.Get(AdmMachine.ValidatorId);
            if (v != null && v.Condition == ComponentCondition.Dirty) return true;
            int.TryParse(machine.OverrideOr("ST1", "159"), out int a); int.TryParse(machine.OverrideOr("ST2", "161"), out int b);
            return a < 30 || b < 30;
        }

        void SaveVirt(string sn) => Log($@"Сохранено: C:\Users\Инженер\Documents\Moniron Adm Inspector\VirtPrint\VirtPrint_{sn}_{AdmClock.Date:yyyy_MM_dd_HH_mm_ss}.admbp");
        void SaveLog(string sn)
        {
            Log($@"Сохранено: C:\Users\Инженер\Documents\Moniron Adm Inspector\ADM controller log\SN{sn}_{AdmClock.Date:yyyy_MM_dd_HH_mm_ss}.adm6");
            Log("Для анализа качества приёма купюр нажмите «Качество приёма».");
        }

        /// <summary>Шаг сценария с файлом: чтение, «Download block: …» и код возврата; без связи — «Wait open USB» и Error -4.</summary>
        void FileStep(string file, string what, int blocks, float dur, string done, Action next, Func<string> bad = null)
        {
            _t0 = AdmClock.Now; LaterLog(0.5f, $"Read file '{Res}{file}' - O'k"); LaterLog(0.2f, what);
            Later(0.6f, () =>
            {
                _t0 = AdmClock.Now;
                if (!BoardLink(out _))
                {
                    for (int i = 0; i < 27; i++) LaterLog(1f, "Wait open USB");
                    Later(1f, () => { Log("ERROR connect ADM"); StepError("Error -4. Ошибка передачи данных.\nПереподключите кабель USB, перезагрузите АДМ и ПК.\nПопробуйте снова.", () => FileStep(file, what, blocks, dur, done, next, bad), next); }); return;
                }
                string e = bad?.Invoke(); if (e != null) { StepError(e, () => FileStep(file, what, blocks, dur, done, next, bad), next); return; }
                // шапка обмена, как в журнале программы (фото заказчика 26.12)
                string vv = machine != null ? machine.validatorVersion : "97.78"; LaterLog(0.1f, "Open USB - O'k"); LaterLog(0.02f, "ADM KEY ID    = 1000A5C3"); LaterLog(0.02f, "ADM LOADER ID = 0B69FEDA"); LaterLog(0.02f, "VAL LOADER ID = 150038AA");
                LaterLog(0.02f, "ADM CRC32 = 0x474E6A95  ver = 33.103  CRC32 cards/ingenico = 0x856082A8/0x5B7E1C04"); LaterLog(0.02f, $"Validator CRC32 = 0x5302674F  ver = {vv}  data ver = 39");
                for (int i = 1; i <= blocks; i++) LaterLog(dur / blocks, "Download block: " + i.ToString("0000"));
                LaterLog(0.2f, what.Split(',')[0].Replace("...", "") + " - O'k"); Later(0.4f, () => { Code(done); next(); });
            });
        }
        void Code(string s) { Log(""); Log("======"); Log(s); Log("======"); Log(""); }
        void StepError(string e, Action again, Action next)
        {
            Log(""); Log(""); Log("======"); foreach (var l in e.Split('\n')) Log(l); Log(""); Log("======");
            Dlg("Ошибка выполнения процесса", e + "\n\nПовторить попытку выполнения?\nДа - повторить выполнение шага\nНет - продолжить выполнение сценария\nОтмена - прервать выполнение сценария", 2, b => { if (b == 0) again(); else if (b == 1) next(); }, "Да", "Нет", "Отмена");
        }

        /// <summary>Сколько сценариев загружено до конца (режим «ПНР ГПБ» ждёт этого).</summary>
        public static int ScenarioDone { get; private set; }

        void RunScenario()
        {
            var sc = ScnTable[Mathf.Clamp(_sel, 0, ScnTable.Length - 1)]; string fw = machine != null ? machine.firmwareVersion : "", vv = machine != null ? machine.validatorVersion : "";
            void End() { Dlg("", $"Сценарий \"{sc.Name.Replace(".yaml", "")}\" успешно завершён.", 0, null, "ОК"); ScenarioDone++; }
            void Tail()
            {
                _t0 = AdmClock.Now;
                if (sc.Adm && sc.Kind != "conf_adm") { Later(0.5f, () => Code("Code 0. Успешная запись СН. Записываемый СН и СН в плате одинаковые")); if (sc.Mon != null) Later(0.5f, () => Code("Code 0. Успешная загрузка точки доступа мониторинга Moniron MOST™")); }
                if (sc.Adm) Later(0.5f, () => Code("Code 0. Успешная загрузка конфигурации"));
                if (sc.Cards != null) Later(0.5f, () => Code("Code 8. Успешная загрузка диапазона с картами"));
                if (sc.Key != null) Later(0.5f, () => Code("Code 6. Успешная загрузка Arcus ключа"));
                if (sc.Adm) { Later(0.5f, () => Code("Code 0. Успешная загрузка сетевых параметров АДМ")); if (sc.Val) Later(0.5f, () => Code("Code 0. Успешная привязка валидатора")); }
                Later(0.5f, End);
            }
            string ValBad() => ValidatorOkForBoard(out _) ? null : "Error -9. Ошибка загрузки ПО валидатора.\nПопробуйте снова. Загрузите без сценария.\nПереподключите кабель USB, перезагрузите АДМ и ПК.";
            void Val2() => FileStep(@"ValidatorFirmware\Validator_prog_Data39.bin", "Download validator data...", 40, 2f, "Code 14. Успешная загрузка компонентов валидатора (файл Data, загрузчика [bootloader])", Tail, ValBad);
            void Val1() { if (sc.Val) FileStep($@"ValidatorFirmware\Validator_prog_{vv}.bin", "Download validator firmware...", 60, 3f, "Code 2. Успешная загрузка ПО валидатора", Val2, ValBad); else Tail(); }
            void Ctl() { if (sc.Adm) FileStep($@"ControllerFirmware\ADM_{fw}.bin", "Download adm firmware...", 80, 4f, "Code 7. Успешная загрузка ПО главной платы АДМ", Val1); else Val1(); }
            Log("Vers.:8.3");
            if (sc.Adm) FileStep(@"BootLoaderFirmware\ADM_L4_0B69FEDA.bin", "Download adm loader, id = 0B69FEDA...", 24, 1.6f, "Code 7. Успешная загрузка ПО главной платы АДМ", Ctl); else Ctl();
        }

        void RunCommTest()
        {
            if (!MaiCables.LanOnLaptop)
            {
                Fail("Сетевой кабель не подключён к ПК (Ethernet: среда передачи недоступна). Подключите LAN клиента к ноутбуку — кнопка внизу окна.");
                return;
            }
            // тест идёт с ноутбука через LAN клиента: проверяется сеть точки, а не АДМ (неисправность порта/провода АДМ здесь не видна)
            bool net = machine == null || machine.OverrideOr("site_network", "ok") == "ok";
            Log("Общий тест связи: открыто окно командной строки (ПК подключён к LAN клиента)");
            if (_chkMon) { LaterLog(0.8f, $"> telnet {_tf1}"); LaterLog(0.6f, net ? $"  Telnet до порта {Port(_tf1)} IP {Host(_tf1)}: порт открыт" : $"  Telnet до порта {Port(_tf1)} IP {Host(_tf1)}: порт закрыт"); }
            if (_chkTms) { LaterLog(0.6f, $"> telnet {_tf2}"); LaterLog(0.6f, net ? "  порт открыт" : "  порт закрыт"); }
            if (_chkPc) { LaterLog(0.6f, $"> telnet {_tf3}"); LaterLog(0.6f, net ? "  порт открыт" : "  порт закрыт"); }
            LaterLog(0.6f, $"> ping {Host(_tf1)}");
            LaterLog(0.8f, net ? "  Пакетов: отправлено = 4, получено = 4, потеряно = 0 (0% потерь)" : "  Превышен интервал ожидания для запроса. Пакетов: отправлено = 4, получено = 0, потеряно = 4 (100% потерь)");
            if (_chkGw) { LaterLog(0.6f, $"> ping {_tf4}"); LaterLog(0.8f, net ? "  Пакетов: отправлено = 4, получено = 4, потеряно = 0" : "  Заданный узел недоступен. Потеряно = 4 (100% потерь)"); }
            LaterLog(0.6f, "> ipconfig");
            LaterLog(0.3f, "  Адаптер Ethernet: IPv4 " + (_tf5 == "" ? "192.168.1.50" : _tf5) + "  маска 255.255.255.0  шлюз " + _tf4);
            Later(0.4f, () => { Log("Параметры сетевого интерфейса ПК возвращены в исходное состояние."); Box("Общий тест связи", net ? "С ноутбука через LAN клиента связь есть: мониторинг, TMS и ПЦ доступны. Значит сеть точки в порядке — если у АДМ нет связи, ищите причину в АДМ (разъём Ethernet, провод-«мама», XP6, сетевые настройки)." : "Нет связи и с ноутбука: Telnet порты закрыты, ping с потерей 100% — проблема в сети точки (кабель клиента, роутер, провайдер). Оформите заявку на клиента."); });
        }
        static string Host(string hp) { int i = hp.IndexOf(':'); return i > 0 ? hp.Substring(0, i) : hp; }
        static string Port(string hp) { int i = hp.IndexOf(':'); return i > 0 ? hp.Substring(i + 1) : ""; }

        void StartPaperCalibration()
        {
            _calStage = 0; _calPct = 0; _calStep = 0; _in1 = _in2 = false; _calRes = "";
            Log("Калибровка сканера (CIS) бумагой: калибровка входных датчиков…");
            if (SensorsBad()) { Later(1.5f, () => { _calRes = "BAD"; Fail("ERROR auto work sensors. Ошибка самонастройки датчиков валидатора: проверьте показания ST, UV, END, замените датчики, подвиньте CIS влево, проверьте разъёмы."); }); return; }
            Later(1.5f, () => { _in1 = _in2 = true; _calPct = 10; Log("Auto work sensors - OK"); Log("Insert SINGLE paper… (вставьте ОДНУ бумагу «1»)"); _calStage = 1; });
        }

        void FeedPaper(bool dbl)
        {
            if (_calStage != (dbl ? 2 : 1)) { Log(dbl ? "Ожидается ОДИНАРНЫЙ лист «1»" : "Ожидается ДВОЙНОЙ лист «2»+«3»"); return; }
            _calStage = 0; _calStep++;
            Log(dbl ? "Лист «2»+«3» захвачен, калибровка…" : "Лист «1» захвачен, калибровка…");
            var v = machine.Get(AdmMachine.ValidatorId);
            bool bad = v != null && (v.Condition == ComponentCondition.Damaged || v.Condition == ComponentCondition.Misaligned);
            Later(1.4f, () =>
            {
                _calPct = Mathf.Min(100, 10 + _calStep * 22.5f);
                if (_calStep >= 4)
                {
                    _calRes = bad ? "BAD" : "GOOD";
                    _calStage = 9;
                    if (bad) Fail("Test 1 / 2 calibration - BAD. Ошибка калибровки (см. разд. 3). Замена валидатора — по согласованию с ТП ПФИ.");
                    else { Log("Калибровка завершена: GOOD — сканер работает в эталонном диапазоне"); Box("Калибровка бумагой", "Калибровка завершена: GOOD.\nВключите питание и протестируйте валидатор на приём."); }
                    return;
                }
                _calStage = _calStep % 2 == 1 ? 2 : 1;
                Log(_calStage == 2 ? "Insert DOUBLE paper… (вставьте ДВОЙНУЮ бумагу «2»+«3»)" : "Insert SINGLE paper… (вставьте ОДНУ бумагу «1»)");
            });
        }

        // ------------------------------------------------------------------ данные экрана

        // Меню MAI 1.1.0.75 (по видео с рабочего ноутбука, 21.12.2026)
        sealed class MI { public string t; public Cmd c; public MI[] sub; public string doc; }
        static MI I(string t, Cmd c) => new MI { t = t, c = c };
        static MI G(string t, params MI[] sub) => new MI { t = t, sub = sub };
        static MI D(string t) => new MI { t = t, c = Cmd.Docs, doc = t };
        static MI DG(string t, params string[] docs) => new MI { t = t, sub = System.Array.ConvertAll(docs, D) };
        static readonly string[] Menus = { "Прошивка", "Компоненты", "Диагностика", "Инструкции", "?" };
        static readonly MI[][] Items =
        {
            new[] { I("Сценарии", Cmd.Scenario), I("Bootloader (загрузчик) контроллера", Cmd.Bootloader), I("Контроллер", Cmd.Controller), I("Валидатор", Cmd.Validator), I("Дисплей", Cmd.Display) },
            new[] {
                G("Контроллер АДМ", I("Записать серийный номер АДМ", Cmd.WriteSn), I("Загрузить точку доступа мониторинга", Cmd.AccessPoint), I("Загрузить конфигурацию АДМ", Cmd.Config),
                    I("Загрузить диапазон карт", Cmd.Cards), I("Загрузить ключ АДМ (Arcus)", Cmd.Arcus), I("Загрузить сетевые настройки АДМ", Cmd.Network), I("Привязать валидатор", Cmd.BindValidator),
                    I("Считать серийный номер АДМ", Cmd.ReadSn), I("Виртуальный принтер", Cmd.VirtPrinter)),
                G("Валидатор", I("Считать показания датчиков", Cmd.ValSensors), I("Откалибровать датчики", Cmd.ValCalibSensors), I("Откалибровать сканнер (CIS) бумагой", Cmd.ValCalibPaper),
                    I("Загрузить ПО валидатора напрямую", Cmd.ValFwDirect), I("Считать информацию о валидаторе", Cmd.ValInfo)) },
            new[] { I("Считать логи", Cmd.ReadLogs), I("Задать статический IP адрес в ПК", Cmd.StaticIp), I("Задать динамический IP адрес ПК (DHCP)", Cmd.DynamicIp), I("Общий тест связи", Cmd.CommTest) },
            new[] {
                DG("MAI", "Работа с MAI", "Данные по сценариям MAI"),
                DG("АДМ", "Описание сервисного режима", "Отличия АДМ с мониторингом от АДМ с Proxy мониторингом", "Коды автозавершений", "Настройка функционала \"Виртуальная карта\"",
                    "Замена главной платы АДМ", "Маркировка главной платы АДМ ver.1", "Маркировка главной платы АДМ ver.2, 3", "Диапазоны напряжений ИБП и БП", "Диагностика и замена ИБП", "Регламент профилактического обслуживания АДМ"),
                DG("Бот", "Состояния АДМ в боте АДМ ИНСПЕКТОР"),
                DG("Валидатор", "Замена входных датчиков валидатора", "Замена датчика каретки валидатора", "Замена пломбы основания валидатора", "Замятие в валидаторе", "Замятие в каретке валидатора",
                    "Сервисное внесение после устранения замятия", "Обновление валидатора напрямую"),
                DG("Валидатор - ошибки на экране АДМ", "Сообщение \"ОТК. ЗОНА ВАЛИДАТОРА\"", "Сообщение \"ВАЛИДАТОР НЕ ГОТОВ -1\"", "Сообщение \"ВАЛИДАТОР НЕ ГОТОВ -2, -3, -4\"",
                    "Сообщение \"ВАЛИДАТОР НЕ ГОТОВ 0, 1, -5\"", "Сообщение \"ВАЛИДАТОР НЕ ГОТОВ 6\""),
                DG("Дисплей", "Замена блока дисплея", "Кнопки блока дисплея не работают"),
                DG("Зона сейфа", "Демонтаж и диагностика клавиатуры замка сейфа", "Заклинило мешок не вынимается", "Замена платы шифрования", "Замок не фиксируется",
                    "Клавиатура замка не реагирует на нажатия", "Проверка замка двери сейфа и ригельной системы"),
                DG("Зона сейфа - ошибки на экране АДМ", "Сообщение \"ДАТЧИК! И010\" или \"ОТК. ЗОНА СЕЙФА\"", "Сообщение \"ДАТЧИК! И020\" или \"ОТСУТСТВУЕТ МЕШОК\"", "Сообщение \"ДАТЧИК! И030\"",
                    "Сообщение \"ДАТЧИК! И200\" или \"ОТК. ЗАМОК СЕЙФА\"", "Сообщение \"ДАТЧИК! И210\"", "Сообщение \"ДАТЧИК! И220\"", "Сообщение \"ДАТЧИК! И230\"", "Сообщение \"НЕТ СВЯЗИ С ЗАМКОМ\""),
                DG("Ошибки на экране АДМ", "Блокировки АДМ", "Сообщение \"Неизвестная карта\"", "Сообщение \"Обратиться в сервис\""),
                DG("ПНР", "ПНР Альфа Банк Ingenico", "ПНР Альфа Банк PAX", "ПНР ВТБ ФПК Ingenico", "ПНР Газпромбанк PAX", "ПНР Газпромбанк без терминала", "ПНР Сбербанк Inversum",
                    "ПНР, перемещённой с другой точки АДМ (краткая)", "ПНР, перемещённой с другой точки АДМ (на примере Магнита)", "Подготовка АДМ к демонтажу",
                    "Подключение АДМ к мониторингу MONIRON MOST™ через режим Proxy", "Выбор места установки АДМ ver 1, 2, 3 (ключ слева)", "Выбор места установки АДМ ver 4, (ключ спереди)", "Выбор места установки АДМ ver 5, (ключ спереди)"),
                DG("Связь", "Подключение АДМ к сети Интернет чрез ноутбук и телефон", "Сетевые параметры мониторинга MONIRON MOST™, банков, магазинов", "Тестирование канала связи между АДМ и банком",
                    "Проверка связи в Магнит", "Особенности настройки магазинов «Ароматный мир»", "Тестирования связи на роутере IRZ"),
                DG("Терминал", "Ingenico - описание работы терминала в составе АДМ", "Ingenico - коды ответов", "Ingenico - Откат ПО с ver.691 до ver.684 (ГПБ)", "Ingenico - замена при Alert Irruption",
                    "Ingenico - замена при FlashFull", "Ingenico - замена при Unauthorized", "Ingenico - печатается половина чека", "Ingenico - подготовка терминала (ВТБ)", "Inversum - настройка Proxy"),
                DG("Терминала - ошибки на экране", "Сообщение \"АДМ КАССИР ДА - НЕТ, АДМ ИНКАССАТОР ДА - НЕТ\"", "Сообщение \"Вставьте карту\"", "Сообщение \"Нет связи с мониторингом\"",
                    "Сообщение \"Ошибка формата данных карты\"", "Сообщение \"Ошибка шифрования протокола\""),
            },
            new[] { I("О Программе", Cmd.About) },
        };
        string _doc;          // открытая инструкция

        int _sub = -1;        // раскрытое подменю

        /// <summary>Сценарий прошивки: данные из «Scripts guide MAI» (база 0.1.0.70, канал Service, 18.01.2022).
        /// Статические адреса конкретных точек не переносим — в тренажёре они «вводятся вручную».</summary>
        sealed class Scn { public string Name, Kind, Bank, Term, Mon, Net, Key, Cards; public bool Adm = true, Val = true; }
        const string Mst = "5.200.48.157:17888", Prx = "IP 1.1.1.1, остальные 0.0.0.0 (Proxy)", Dhcp = "DHCP (все параметры 0.0.0.0)", Stat = "статический IP точки (из заявки)";
        static Scn M(string bank, string term, string point, string mon = Mst, string net = Dhcp, string key = null, string cards = null)
            => new Scn { Kind = "АДМ с мониторингом", Bank = bank, Term = term, Mon = mon, Net = net, Key = key ?? ("ключ " + bank + " (" + term + ")"), Cards = cards ?? ("диапазон карт " + bank),
                         Name = "АДМ с мониторингом - " + bank + (term != null ? " - " + term : "") + (point != null ? " - " + point : "") + ".yaml" };
        static Scn P(string bank, string term, string point)
            => new Scn { Kind = "АДМ с Proxy мониторингом", Bank = bank, Term = term, Mon = Mst, Net = Prx, Key = "ключ " + bank + " (" + term + ")", Cards = "диапазон карт " + bank,
                         Name = "АДМ с Proxy мониторингом - " + bank + " - " + term + (point != null ? " - " + point : "") + ".yaml" };
        // Список сценариев MAI 1.1.0.75 / база 1.0.1.475 (видео заказчика). Точки доступа — из инструкции MAI; ключи и диапазоны карт — по банку, имена файлов в тренажёре условные.
        static readonly Scn[] ScnTable =
        {
            new Scn { Name = "АДМ бестерминальная - Универсальный.yaml", Kind = "АДМ бестерминальная", Mon = Mst, Net = Dhcp },
            M("PayPRO (PSP) РСХБ", "Ingenico", "Карты с магнитной полосой"),
            M("PayPRO (PSP) Сбербанк", "Inversum", null, "193.104.87.208:7501"),
            M("Абсолют Банк", "Inversum", null, "91.185.92.163:17888"),
            M("Альфа-Банк", "Ingenico", "Магнит", Mst, Stat),
            M("Альфа-Банк", "Ingenico", "Универсальный"),
            M("Альфа-Банк", "PAX", "Универсальный"),
            M("ВТБ", "Ingenico", "Универсальный (Moniron6)"),
            M("Газпромбанк", "Ingenico", "Ароматный Мир", "10.1.1.1:17888"),
            M("Газпромбанк", "Ingenico", "Магнит", Mst, Stat),
            M("Газпромбанк", "Ingenico", "Универсальный"),
            M("Газпромбанк", "PAX", "Универсальный"),
            P("ВТБ", "Ingenico", "Универсальный"),
            P("ВТБ", "Ingenico", "ФПК (Moniron6 BIG)"),
            P("ВТБ", "Ingenico", "ФПК (Moniron6)"),
            P("Газпромбанк", "Ingenico", null),
            P("Перекрёсток", "Inversum", "Виртуальная карта"),
            new Scn { Name = "Сконфигурировать АДМ.yaml", Kind = "conf_adm", Val = false },
            new Scn { Name = "Сконфигурировать валидатор.yaml", Kind = "conf_val", Adm = false },
            new Scn { Name = "Сконфигурировать терминал.yaml", Kind = "conf_term", Adm = false, Val = false, Key = "ключ терминала (выбирается)", Cards = "диапазон карт (выбирается)" },
            new Scn { Name = "Тестовый терминал.yaml", Kind = "test_term", Adm = false, Val = false, Key = "ingenico_key1", Cards = "Prod_ADM_cards_TEST" },
        };
        static readonly string[] Scenarios = System.Array.ConvertAll(ScnTable, x => x.Name);
        // имена файлов конфигураций и диапазонов карт из Scripts guide MAI (CRC в тренажёре не показываем — в базе 1.0.1.475 они другие)
        static readonly string[] ConfigFiles = { "Config Prod ALFA BANK", "Config Prod GAZPROMBANK monitoring & proxy", "Config Prod GAZPROMBANK INKAHRAN not monitoring", "Config Prod PAYPRO Color magnet card",
            "Config Prod PAYPRO White chip card", "Config Prod PEREKRESTOK", "Config Prod ROSBANK", "Config Prod ROSBANK Inversum", "Config Prod VTB MULTICARTA", "Config Prod VTB MULTICARTA FPK" };
        static readonly string[] CardFiles = { "Cards Prod ADM ALFA1", "Cards Prod ADM ALFA2", "Cards Prod ADM ALFA3", "Cards Prod ADM GAZPROMBANK", "Cards Prod ADM INKAHRAN (ex FINCHER)",
            "Cards Prod ADM PAYPRO Color magnet card", "Cards Prod ADM PAYPRO White chip card", "Cards Prod ADM PEREKRESTOK Color magnet card", "Cards Prod ADM ROSBANK",
            "Cards Prod ADM VTB MULTICARTA", "Cards Prod ADM VTB MULTICARTA FPK", "Cards Prod ADM TEST" };

        string[] Files(Cmd c)
        {
            switch (c)
            {
                case Cmd.Scenario: return Scenarios;
                case Cmd.Bootloader: return new[] { "Bootloader контроллера" };
                case Cmd.Controller: return new[] { "ПО главной платы АДМ " + (machine != null ? machine.firmwareVersion : "") };
                case Cmd.Validator: case Cmd.ValFwDirect: return new[] { "ПО валидатора " + (machine != null ? machine.validatorVersion : ""), "Validator_prog_Data39.bin", "Validator_prog_Loader_L19_150038AA" };
                case Cmd.Display: return new[] { "ПО ADM DISPLAY 3" };
                case Cmd.WriteSn: return new[] { "ADM Moniron 6 с мониторингом", "ADM Moniron 6 без мониторинга" }; // модели из config.yml MAI
                case Cmd.Config: return ConfigFiles;
                case Cmd.Cards: return CardFiles;
                default: return new string[0];
            }
        }

        string Describe(Cmd c)
        {
            switch (c)
            {
                case Cmd.Scenario: return "Данная команда позволяет автоматизировать загрузку ПО в АДМ.\n\nНазвание сценария состоит из:\n1. Тип подключения АДМ (АДМ с мониторингом, АДМ с Proxy мониторингом).\n2. Наименования банка / точки.\n3. Подключаемый терминал. Ingenico, Inversum, PAX, Без терминала.\n4. Особенности подключения.\nУниверсальный – сценарий для установки на всех точках указанного в названии банка.\nАроматный Мир, Магнит, ФПК (Moniron6 BIG) и т.д. – сценарий для установки в определённых точках.\nВиртуальная карта – сценарий для установки на точках, где в терминалах прописаны виртуальные карты кассира.\n\nВыберите сценарий и нажмите кнопку \"Выполнить\"";
                case Cmd.Bootloader: return "Загрузка bootloader (загрузчика) контроллера. Загрузчик загружается в главную плату один раз! Если он уже загружен — код возврата -11.";
                case Cmd.Controller: return "Загрузка ПО главной платы АДМ.\nЕсли ПО не устанавливается: выключите питание, зажмите на главной плате SW2 «+» и SW3 «–», включите питание (горит только подсветка экрана) и обновите ПО.";
                case Cmd.Validator: return "Данная команда позволяет загрузить ПО валидатора и его компоненты (файл Data) через главную плату АДМ.\nСначала загружается ПО валидатора, затем загружается файл Data.\nВыберите ПО валидатора или файл Data и нажмите кнопку \"Выполнить\"";
                case Cmd.Display: return "Загрузка ПО дисплея через главную плату АДМ. Только для ADM DISPLAY 3 (чёрный текстолит).";
                case Cmd.WriteSn: return "Запись серийного номера (СН) в главную плату и выбор типа АДМ.\nЗаписать СН можно только один раз! Если СН записан неправильно — замена главной платы.";
                case Cmd.AccessPoint: return "Загрузка точки доступа мониторинга Moniron MOST™. По умолчанию IP 5.200.48.157, порт 17888 (PayPRO–Сбербанк: 193.104.87.208:7501; Абсолют Банк: 91.185.92.163:17888; Ароматный мир: 10.1.1.1:17888).\nЕсли на экране АДМ «НЕТ НАСТРОЕК МОНИТОРИНГА» — загрузите точку доступа.";
                case Cmd.Config: return "Загрузка файла конфигурации АДМ. В названии: ПО терминала (Ingenico / Inversum / PAX), Virtual card, Monitoring / proxy, Not monitoring, Chip / magnet card, Casher check off, No term.\nЕсли на экране АДМ «НЕТ НАСТРОЕК АДМ» — загрузите конфигурацию под банк.";
                case Cmd.Cards: return "Загрузка диапазона карт. Для работы с тестовым терминалом — Prod_ADM_cards_TEST_7B7A201.\nЕсли на экране АДМ «НЕИЗВЕСТНАЯ КАРТА» — загрузите нужные карты.";
                case Cmd.Arcus: return "Загрузка Arcus (Аркус) ключа. Если на экране терминала «Ошибка шифрования» — загрузите нужный ключ (КС: Ingenico — ячейка «09», Настройки → Пин-пад → CD ключей; Inversum — «ETK»).";
                case Cmd.Network: return "Загрузка сетевых настроек АДМ. Для DHCP все параметры 0.0.0.0. Для Proxy мониторинга: IP 1.1.1.1, остальные 0.0.0.0.";
                case Cmd.BindValidator: return "Привязка валидатора к главной плате АДМ (при замене платы или валидатора).";
                case Cmd.ReadSn: return "Считывание серийного номера из главной платы. Нужно питание главной платы (XS7 / XP7). Сверьте СН с наклейками на АДМ; при несоответствии — замена главной платы.";
                case Cmd.VirtPrinter: return "Считывание чека с сервисной информацией из главной платы (при ошибке терминала). На главной плате удерживайте «SET» 5 с до сигнала, затем «Выполнить».";
                case Cmd.ValUsbMode: return "Перевод валидатора в USB режим.\n\nЧерез сервисный режим: «Тестовый режим валидатора», состояние 4 → удерживать SET до сигнала → состояние −5. Подключите ПК к валидатору. После работ — перезагрузка АДМ по питанию.\n\nЧерез переключатели (питание выключено): работа с АДМ — №1-OFF, №2-ON, №3-OFF, №4-ON; USB — №1-ON, №2-ON, №3-ON, №4-OFF.";
                case Cmd.ValSensors: return "Считывание показаний датчиков ST1, ST2, END, UV (валидатор в USB режиме).\nST1, ST2, END — более 30 (ST ниже 50–100 — рекомендуется замена); UV — 3…200.";
                case Cmd.ValCalibSensors: return "Калибровка датчиков ST1, ST2, END, UV (валидатор в USB режиме).";
                case Cmd.ValCalibPaper: return "Калибровка сканера (CIS) бумагой при плохом приёме. Подготовьте три листа (углы срезаны, пометки «1», «2», «3»), сдвиньте сканер влево до упора, очистите тракт, ролики и стёкла. Подавайте листы по запросу: ОДИНАРНЫЙ — «1», ДВОЙНОЙ — «2» сверху «3».";
                case Cmd.ValFwDirect: return "Загрузка прошивки валидатора напрямую (валидатор в USB режиме). После прошивки — файл Data, при переходе со старого ПО — loader; затем калибровка.\n\nПоложение переключателей для работы с валидатором напрямую: 1-ON, 2-ON, 3-ON, 4-OFF.\nПоложение переключателей для работы с АДМ: 1-OFF, 2-ON, 3-OFF, 4-ON.";
                case Cmd.ValInfo: return "Информация о валидаторе: версии ПО, Data, загрузчика, скорость мотора PWM (норма 1500…2100), данные последней калибровки бумагой, показания датчиков.";
                case Cmd.ReadLogs: return "Считывание логов АДМ и анализ качества приёма купюр. После считывания введите СН АДМ — лог сохранится в файл SN…_ГГГГ_ММ_ДД_ЧЧ_мм_СС.adm6.";
                case Cmd.StaticIp: return "Задать статический IP адрес на ПК для тестирования локальной сети, к которой подключена АДМ.";
                case Cmd.DynamicIp: return "Задать динамический адрес (DHCP) на ПК для тестирования локальной сети, к которой подключена АДМ.";
                case Cmd.CommTest: return "Telnet до мониторинга MONIRON MOST™, TMS и процессингового центра; ping до мониторинга и шлюза; ipconfig. Параметры — из заявки или чеков «Тест связи» / «Печать настроек АДМ» (для Proxy — из чека «Инфо терминала»).";
                case Cmd.About: return "Moniron ADM Inspector\nВерсия 1.1.0.75";
                case Cmd.Docs: return "Инструкция «" + _doc + "»\n\nВ MAI инструкции открываются в просмотрщике PDF. Тексты инструкций в тренажёр не включены (документы для внутреннего пользования) — откройте эту инструкцию в MAI на рабочем ноутбуке.";
                default: return "Выберите команду в меню: «Прошивка», «Компоненты», «Диагностика» или «?».\n\nПеред работой: откройте сервисную зону, подключите ПК кабелем USB (A-B) к главной плате АДМ (кнопки внизу окна). ПО АДМ не ниже 31.87, валидатора — не ниже 53.34.";
            }
        }

        void Select(Cmd c, string doc = null)
        {
            if (c == Cmd.About) { _menu = -1; _sub = -1; Box("О Программе", "Moniron ADM Inspector\nВерсия: 1.1.0.75\nДата сборки: 07-06-2023 23:48:37"); return; }
            if (c == Cmd.Docs)
            {
                _menu = -1; _sub = -1;
                Box("Инструкции", "«" + doc + "»\n\nИнструкции в тренажёре не открываются.\nЧитайте их в боте «Монирон Инженер» и в настоящем приложении MAI на рабочем ноутбуке.");
                return;
            }
            _doc = doc; _sub = -1;
            _cmd = c; _sel = Files(c).Length == 1 ? 0 : -1; _dropOpen = false; _menu = -1; _descScroll = Vector2.zero; _showQuality = false;
            switch (c)
            {
                case Cmd.AccessPoint: _tf1 = "5.200.48.157"; _tf2 = "17888"; break;
                case Cmd.Network: _tf1 = "0.0.0.0"; _tf2 = "0.0.0.0"; _tf3 = "0.0.0.0"; _tf4 = "0.0.0.0"; _tf5 = "0.0.0.0"; break;
                case Cmd.WriteSn: _tf1 = ""; break;
                case Cmd.StaticIp: _tf1 = "192.168.1.50"; _tf2 = "255.255.255.0"; _tf3 = "192.168.1.1"; break;
                case Cmd.CommTest: _tf1 = "5.200.48.157:17888"; _tf2 = "195.225.38.62:51999"; _tf3 = "195.225.38.62:60672"; _tf4 = "192.168.1.1"; _tf5 = ""; break;
            }
        }

        // ------------------------------------------------------------------ интерфейс

        // Значки окна рисуем сами: в шрифте приложения нет ▾ ▸ ✓ ✕ ▣ ◉ — на телефоне они выглядели пустыми квадратиками
        static Texture2D _gChevDown, _gChevRight, _gCheck, _gClose, _gApp, _gDb, _gLic, _gBox, _gBoxOn;
        static Texture2D Glyph(int n, System.Func<float, float, float> sdf, Color c)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = 1f - (y + 0.5f) / n;                 // v: 0 сверху
                    float a = Mathf.Clamp01(0.5f - sdf(u, v) * n);
                    px[y * n + x] = new Color(c.r, c.g, c.b, c.a * a);
                }
            t.SetPixels(px); t.Apply(); return t;
        }
        static float Seg(float px, float py, float ax, float ay, float bx, float by, float w)
        {
            float dx = bx - ax, dy = by - ay, h = Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy));
            float ex = px - ax - dx * h, ey = py - ay - dy * h; return Mathf.Sqrt(ex * ex + ey * ey) - w;
        }
        static float RectD(float px, float py, float x0, float y0, float x1, float y1)
        {
            float dx = Mathf.Max(x0 - px, px - x1), dy = Mathf.Max(y0 - py, py - y1); return Mathf.Max(dx, dy);
        }
        static void Glyphs()
        {
            if (_gChevDown != null) return;
            var ink = new Color(0.2f, 0.2f, 0.22f);
            _gChevDown = Glyph(32, (u, v) => Mathf.Min(Seg(u, v, 0.25f, 0.38f, 0.5f, 0.63f, 0.035f), Seg(u, v, 0.5f, 0.63f, 0.75f, 0.38f, 0.035f)), ink);
            _gChevRight = Glyph(32, (u, v) => Mathf.Min(Seg(u, v, 0.4f, 0.25f, 0.62f, 0.5f, 0.035f), Seg(u, v, 0.62f, 0.5f, 0.4f, 0.75f, 0.035f)), ink);
            _gCheck = Glyph(32, (u, v) => Mathf.Min(Seg(u, v, 0.2f, 0.52f, 0.42f, 0.74f, 0.05f), Seg(u, v, 0.42f, 0.74f, 0.82f, 0.28f, 0.05f)), new Color(0.2f, 0.6f, 0.25f));
            _gClose = Glyph(32, (u, v) => Mathf.Min(Seg(u, v, 0.3f, 0.3f, 0.7f, 0.7f, 0.025f), Seg(u, v, 0.7f, 0.3f, 0.3f, 0.7f, 0.025f)), ink);
            _gApp = Glyph(32, (u, v) => Mathf.Min(Mathf.Abs(RectD(u, v, 0.14f, 0.2f, 0.86f, 0.66f)) - 0.035f, Mathf.Min(Seg(u, v, 0.5f, 0.66f, 0.5f, 0.8f, 0.035f), Seg(u, v, 0.32f, 0.82f, 0.68f, 0.82f, 0.04f))), ink);
            _gDb = Glyph(32, (u, v) => Mathf.Min(RectD(u, v, 0.22f, 0.18f, 0.78f, 0.34f), Mathf.Min(RectD(u, v, 0.22f, 0.42f, 0.78f, 0.58f), RectD(u, v, 0.22f, 0.66f, 0.78f, 0.82f))), ink);
            _gLic = Glyph(32, (u, v) => { float d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)); return Mathf.Min(Mathf.Abs(d - 0.32f) - 0.05f, RectD(u, v, 0.44f, 0.3f, 0.56f, 0.7f)); }, ink);
            _gBox = Glyph(32, (u, v) => Mathf.Abs(RectD(u, v, 0.12f, 0.12f, 0.88f, 0.88f)) - 0.03f, new Color(0.35f, 0.35f, 0.38f));
            _gBoxOn = Glyph(32, (u, v) => Mathf.Min(Mathf.Abs(RectD(u, v, 0.12f, 0.12f, 0.88f, 0.88f)) - 0.03f, Mathf.Min(Seg(u, v, 0.26f, 0.52f, 0.43f, 0.7f, 0.045f), Seg(u, v, 0.43f, 0.7f, 0.76f, 0.3f, 0.045f))), new Color(0.1f, 0.35f, 0.75f));
        }

        void Styles()
        {
            Glyphs();
            if (_win != null) return;
            Color ink = new Color(0.1f, 0.1f, 0.12f);
            Texture2D Px(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }
            _win = new GUIStyle { normal = { background = Px(Color.white) } };
            _txt = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, normal = { textColor = ink } };
            _txtSmall = new GUIStyle(_txt) { fontSize = 11 };
            _title = new GUIStyle(_txt) { fontSize = 12, wordWrap = false, alignment = TextAnchor.MiddleLeft };
            _hdr = new GUIStyle(_txt) { fontStyle = FontStyle.Bold, wordWrap = false, normal = { textColor = new Color(0.35f, 0.35f, 0.4f) } };
            _menuBtn = new GUIStyle(_title) { alignment = TextAnchor.MiddleCenter, padding = new RectOffset(6, 6, 0, 0), hover = { background = Px(new Color(0.8f, 0.88f, 0.98f)), textColor = ink } };
            _item = new GUIStyle(_title) { padding = new RectOffset(10, 8, 2, 2), normal = { background = Px(new Color(0.97f, 0.97f, 0.97f)), textColor = ink }, hover = { background = Px(new Color(0.8f, 0.88f, 0.98f)), textColor = ink } };
            _itemSel = new GUIStyle(_item) { normal = { background = Px(new Color(0.8f, 0.88f, 0.98f)), textColor = ink } };
            _btn = new GUIStyle(GUI.skin.button) { fontSize = 12, normal = { background = Px(new Color(0.88f, 0.88f, 0.88f)), textColor = ink }, hover = { background = Px(new Color(0.82f, 0.9f, 0.98f)), textColor = ink }, active = { background = Px(new Color(0.7f, 0.82f, 0.96f)), textColor = ink } };
            _btnDis = new GUIStyle(_btn) { normal = { background = Px(new Color(0.93f, 0.93f, 0.93f)), textColor = new Color(0.6f, 0.6f, 0.6f) } };
            _field = new GUIStyle(GUI.skin.textField) { fontSize = 12, normal = { background = Px(new Color(0.98f, 0.98f, 0.98f)), textColor = ink }, focused = { background = Px(Color.white), textColor = ink } };
            _outBox = new GUIStyle { normal = { background = Px(new Color(0.94f, 0.94f, 0.94f)) } };
            _mono = new GUIStyle(_txtSmall) { margin = new RectOffset(), padding = new RectOffset(2, 0, 0, 0), wordWrap = true };
        }

        void OnGUI() { if (!AdmClock.Film) Draw(); }

        /// <summary>Съёмка ролика: окно рисуется в текстуру экрана 3D-ноутбука, без наезда камеры.</summary>
        internal static MaiApp FilmOpen(AdmMachine m)
        {
            if (Instance == null) Instance = new GameObject("MAI").AddComponent<MaiApp>();
            Instance.machine = m; Instance._open = true; Instance._fly = 0; Instance._fadeIn = 1f; Instance._usb = Usb.Board;
            return Instance;
        }

        internal void Draw()
        {
            if (!_open) return;
            Styles();
            GUI.color = new Color(1f, 1f, 1f, _fadeIn);
            _s = Mathf.Clamp(Screen.height / 520f, 0.8f, 3.5f);
            // Дочерние окна сценария должны помещаться и на низких экранах.
            if (_running && !AdmClock.Film) _s = Mathf.Min(_s, Mathf.Min(Screen.height / 520f, Screen.width / 820f));
            GUI.matrix = Matrix4x4.Scale(new Vector3(_s, _s, 1f));
            float W = Screen.width / _s, H = Screen.height / _s;
            GUI.depth = -10;
            if (!_running)
            {
                DrawDesktop(W, H); if (_inst > 0) DrawInst(W, H);
                if (AdmClock.Now < _splashUntil) DrawSplash(W, H);
                DrawToast(W, H);
                return;
            }
            var ev = Event.current; var evT = ev.type; bool modal = _ask != 0 || _msg != null;
            if (modal && (ev.isMouse || ev.isKey || evT == EventType.ScrollWheel)) ev.type = EventType.Ignore;   // пока открыто окно запроса, нижнее не нажимается
            if (_cmd != Cmd.None) DropInput(H);
            GUI.Box(new Rect(0, 0, W, H), GUIContent.none, _win);

            // 1. заголовок и меню
            Img(new Rect(6, 3, 18, 16), "mai"); // настоящий значок MAI в заголовке окна
            GUI.Label(new Rect(28, 2, W - 140, 20), "Moniron ADM Inspector " + AppVer, _title);
            if (GUI.Button(new Rect(W - 44, 0, 44, 22), GUIContent.none, _menuBtn)) { Quit(); return; }
            GUI.DrawTexture(new Rect(W - 30, 3, 16, 16), _gClose);              // закрыть MAI → рабочий стол
            if (GUI.Button(new Rect(W - 88, 0, 44, 22), "—", _menuBtn)) { Leave(); return; }       // свернуть: отойти, MAI остаётся на экране
            float mx = 6;
            for (int i = 0; i < Menus.Length; i++)
            {
                float mw = _menuBtn.CalcSize(new GUIContent(Menus[i])).x + 4;
                if (GUI.Button(new Rect(mx, 22, mw, 20), Menus[i], _menuBtn)) { _menu = _menu == i ? -1 : i; _sub = -1; }
                mx += mw;
            }
            GUI.DrawTexture(new Rect(0, 42, W, 1), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, new Color(0.85f, 0.85f, 0.85f), 0, 0);

            float top = 48, bottomBar = AdmClock.Film ? 0 : 30;
            float split = top + (H - top - bottomBar) * 0.5f;
            if (PinScenarioControls)
            {
                float textHeight = _txt.CalcHeight(new GUIContent(Describe(_cmd)), W - 32);
                // Оставляем место для журнала, даже если описание переносится на много строк.
                split = Mathf.Clamp(top + textHeight + 12 + ScenarioControlsHeight, split, H - bottomBar - 100);
            }
            if (_cmd == Cmd.None) DrawHome(new Rect(8, top, W - 16, H - top - bottomBar - 4));
            else
            {
                // 2. поле параметров
                DrawParams(new Rect(8, top, W - 16, split - top - 4));
                // 3. поле вывода
                DrawOutput(new Rect(8, split, W - 16, H - split - bottomBar - 4));
            }
            // строка подключения
            if (!AdmClock.Film) DrawUsbBar(new Rect(0, H - bottomBar, W, bottomBar));

            if (_cmd != Cmd.None) DrawDrop(H);
            if (_menu >= 0 && Event.current.type == EventType.MouseDown && Event.current.mousePosition.y > 44 && !MenuHit(Event.current.mousePosition)) { _menu = -1; _sub = -1; }
            if (_menu >= 0) DrawMenu(_menu);
            if (modal && ev.type == EventType.Ignore) ev.type = evT;
            if (_ask != 0 && _msg == null) DrawAsk(W, H);
            if (_msg != null) DrawMsg(W, H);
            DrawToast(W, H);
        }

        Rect _menuRect, _subRect;
        bool MenuHit(Vector2 p) => _menuRect.Contains(p) || (_sub >= 0 && _subRect.Contains(p));

        void DrawMenu(int m)
        {
            float x = 6;
            for (int i = 0; i < m; i++) x += _menuBtn.CalcSize(new GUIContent(Menus[i])).x + 4;
            var its = Items[m];
            float w = 0; foreach (var it in its) w = Mathf.Max(w, _item.CalcSize(new GUIContent(it.t)).x + 26);
            float h = its.Length * 20;
            _menuRect = new Rect(x - 1, 41, w + 2, h + 2);
            GUI.Box(_menuRect, GUIContent.none, _outBox);
            for (int i = 0; i < its.Length; i++)
            {
                var r = new Rect(x, 42 + i * 20, w, 20);
                var it = its[i];
                // подменю раскрывается по наведению (мышь) или касанию (телефон)
                if (it.sub != null && Event.current.type == EventType.Repaint && r.Contains(Event.current.mousePosition) && Input.touchCount == 0) _sub = i;
                if (GUI.Button(r, it.t, _sub == i && it.sub != null ? _itemSel : _item))
                {
                    if (it.sub != null) _sub = _sub == i ? -1 : i;
                    else Select(it.c, it.doc);
                }
                if (it.sub != null) GUI.DrawTexture(new Rect(r.xMax - 16, r.y + 3, 14, 14), _gChevRight);
            }
            if (_sub >= 0 && _sub < its.Length && its[_sub].sub != null)
            {
                var sub = its[_sub].sub;
                float sw = 0; foreach (var it in sub) sw = Mathf.Max(sw, _item.CalcSize(new GUIContent(it.t)).x + 12);
                float W = Screen.width / _s, H = Screen.height / _s;
                float sx = x + w, sy = 42 + _sub * 20;
                if (sx + sw > W - 2) sx = Mathf.Max(2, W - 2 - sw);
                if (sy + sub.Length * 20 > H - 2) sy = Mathf.Max(44, H - 2 - sub.Length * 20);
                _subRect = new Rect(sx - 1, sy - 1, sw + 2, sub.Length * 20 + 2);
                GUI.Box(_subRect, GUIContent.none, _outBox);
                for (int i = 0; i < sub.Length; i++)
                    if (GUI.Button(new Rect(sx, sy + i * 20, sw, 20), sub[i].t, _item)) Select(sub[i].c, sub[i].doc);
            }
        }

        // ------------------------------------------------------------------ стартовое окно MAI 1.1.0.75: приложение, базы, лицензия
        // ---- обновление MAI по видео заказчика 26.12: старая версия 1.1.0.44 без баз → «Загрузить» → мастер установки → 1.1.0.75 ставит базы
        bool _old, _noBase;         // старая версия программы; базы ещё не загружены
        int _upd;                   // 0 — всё установлено, 1 — доступны обновления, 2 — загрузка, 3 — проверка, 4 — установка баз
        float _updT;
        int _inst;                  // мастер установки: 1 приветствие, 2 лицензия, 3 компоненты, 4 готово к установке, 5 установка, 6 завершена
        float _instT; bool _accept;
        string AppVer => _old ? "1.1.0.44" : "1.1.0.75";

        void StartOld() { _old = _noBase = true; _upd = 1; _inst = 0; _accept = false; }
        void UpdTick()
        {
            float t = AdmClock.Now;
            if (_upd == 2 && t >= _updT) { _upd = 0; _running = false; _menu = -1; _inst = 1; UpdateLaptopScreen(); }
            else if (_upd == 3 && t >= _updT) _upd = 0;
            else if (_upd == 4 && t >= _updT) { _upd = 0; _noBase = false; }
            if (_inst == 5 && t >= _instT + 4.2f) _inst = 6;
        }

        /// <summary>Рамка раздела с заголовком в разрыве верхней линии, как GroupBox в MAI.</summary>
        void Group(Rect b, string title, Texture2D icon)
        {
            var c = new Color(0.86f, 0.86f, 0.86f); float tw = _txt.CalcSize(new GUIContent(title)).x + 34;
            void L(float x, float y, float w, float h) => GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, c, 0, 0);
            L(b.x, b.y, 8, 1); L(b.x + 8 + tw, b.y, b.width - 8 - tw, 1); L(b.x, b.yMax, b.width, 1); L(b.x, b.y, 1, b.height); L(b.xMax, b.y, 1, b.height + 1);
            GUI.DrawTexture(new Rect(b.x + 13, b.y - 8, 15, 15), icon); GUI.Label(new Rect(b.x + 33, b.y - 10, 200, 20), title, new GUIStyle(_txt) { wordWrap = false });
        }

        /// <summary>Бегущая зелёная полоска ожидания.</summary>
        void Marquee(Rect r)
        {
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, new Color(0.90f, 0.90f, 0.90f), 0, 0);
            float w = r.width * 0.25f, x = r.x - w + (r.width + w) * Mathf.Repeat(AdmClock.Now / 2.0f, 1f), a = Mathf.Max(r.x, x), b = Mathf.Min(r.xMax, x + w);
            if (b > a) GUI.DrawTexture(new Rect(a, r.y, b - a, r.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, new Color(0.02f, 0.69f, 0.35f), 0, 0);
        }

        void DrawHome(Rect r)
        {
            var key = new GUIStyle(_txtSmall) { wordWrap = false }; float x = r.x + 6, w = r.width - 12, y = r.y + 14;
            void Rows(float y0, string[,] v) { for (int i = 0; i < v.GetLength(0); i++) { GUI.Label(new Rect(x + 42, y0 + i * 19, 150, 18), v[i, 0], key); GUI.Label(new Rect(x + 186, y0 + i * 19, w - 200, 18), v[i, 1], key); } }
            Group(new Rect(x, y, w, 100), "Приложение", _gApp);
            Rows(y + 16, new[,] { { "Версия:", AppVer }, { "Дата сборки:", _old ? "09-12-2021 13:56:10" : "07-06-2023 23:48:37" }, { "GIT:", _old ? "0a4e615766cf58ff111ac6ec3661ca746f596d1b" : "c664f5a8166dbedf91cd55a857ed31cc9a70f496" } });
            y += 120; Group(new Rect(x, y, w, 88), "Базы", _gDb);
            Rows(y + 16, new[,] { { "Версия:", _noBase ? "" : "1.0.1.475" }, { "Дата сборки:", _noBase ? "" : "25-11-2026 12:28:58" }, { "Обновлены из канала:", _noBase ? "Не обновлялись" : "service" } });
            y += 108; Group(new Rect(x, y, w, 100), "Лицензия", _gLic);
            GUI.DrawTexture(new Rect(x + 42, y + 20, 14, 14), _gCheck); GUI.Label(new Rect(x + 60, y + 18, 120, 20), "Действительна", key);
            bool busy = _upd > 1;
            if (GUI.Button(new Rect(x + 186, y + 17, 72, 22), "Изменить", busy ? _btnDis : _btn) && !busy) Box("Лицензия", "Лицензия выдана: service\nДействительна до: 12-12-2027 00:00:00\n\nВ тренажёре лицензия не меняется.");
            Rows(y + 52, new[,] { { "Выдана:", "service" }, { "Действительна до:", "12-12-2027 00:00:00" } });
            y += 118;
            if (busy) { GUI.Label(new Rect(x + 2, y, 300, 18), _upd == 2 ? "Загрузка обновлений..." : _upd == 3 ? "Проверка обновлений..." : "Установка обновлений...", key); Marquee(new Rect(x + 2, y + 20, w - 4, 2)); return; }
            if (_upd == 1)
            {
                GUI.DrawTexture(new Rect(x + 6, y + 2, 15, 15), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0.95f, 0.55f, 0.13f), 0, 8);
                GUI.DrawTexture(new Rect(x + 12.5f, y + 5, 2, 6), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(x + 12.5f, y + 12, 2, 2), Texture2D.whiteTexture);
                GUI.Label(new Rect(x + 26, y, 300, 18), "Доступны обновления", key);
                if (GUI.Button(new Rect(x + w - 84, y + 2, 76, 24), "Загрузить", _btn)) { _upd = 2; _updT = AdmClock.Now + 6f; }
                return;
            }
            GUI.DrawTexture(new Rect(x + 6, y + 2, 15, 15), _gCheck); GUI.Label(new Rect(x + 26, y, 300, 18), "Последние обновления установлены", key);
            if (GUI.Button(new Rect(x + w - 84, y + 2, 76, 24), "Проверить", _btn)) { _upd = 3; _updT = AdmClock.Now + 2.6f; }
        }

        /// <summary>Мастер установки MonironAdmInspector поверх рабочего стола.</summary>
        void DrawInst(float W, float H)
        {
            const float w = 500f, h = 392f; var r = new Rect((W - w) / 2f, (H - h) / 2f - 14f, w, h); var grey = new Color(0.94f, 0.94f, 0.94f); float x = r.x, y = r.y + 26;
            void T(Rect q, Color c) => GUI.DrawTexture(q, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, 0);
            T(new Rect(r.x + 5, r.y + 6, r.width, r.height), new Color(0, 0, 0, 0.22f)); T(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), new Color(0.42f, 0.42f, 0.45f)); T(r, Color.white);
            Img(new Rect(x + 6, r.y + 5, 16, 16), "inst_disc"); GUI.Label(new Rect(x + 27, r.y + 3, 300, 20), "Установка MonironAdmInspector", _title);
            GUI.Label(new Rect(r.xMax - 122, r.y + 1, 30, 22), "—", _title); GUI.DrawTexture(new Rect(r.xMax - 28, r.y + 6, 14, 14), _gClose);
            var b12 = new GUIStyle(_txt) { fontStyle = FontStyle.Bold, wordWrap = false }; var tx = new GUIStyle(_txtSmall);
            bool side = _inst == 1 || _inst == 6;
            if (side)
            {
                GUI.DrawTexture(new Rect(x, y, 166, 316), Ic("inst_banner")); T(new Rect(x + 166, y, w - 166, 316), Color.white);
                GUI.Label(new Rect(x + 182, y + 24, w - 196, 50), _inst == 1 ? "Вас приветствует мастер установки MonironAdmInspector" : "Установка MonironAdmInspector завершена", new GUIStyle(_txt) { fontSize = 16 });
                GUI.Label(new Rect(x + 182, y + 98, w - 200, 80), _inst == 1 ? "Мастер установки установит MonironAdmInspector на компьютере. Нажмите кнопку \"Далее\", чтобы продолжить, или кнопку \"Отмена\", чтобы выйти из мастера установки." : "Нажмите кнопку \"Готово\", чтобы выйти из мастера установки.", tx);
            }
            else
            {
                T(new Rect(x, y + 60, w, 256), grey); T(new Rect(x, y + 60, w, 1), new Color(0.78f, 0.78f, 0.78f)); GUI.DrawTexture(new Rect(r.xMax - 60, y + 6, 48, 48), Ic("inst_disc"));
                GUI.Label(new Rect(x + 18, y + 6, 400, 20), _inst == 2 ? "Лицензионное соглашение" : _inst == 3 ? "Выборочная установка" : _inst == 4 ? "Все готово к установке MonironAdmInspector" : "Установка MonironAdmInspector", b12);
                if (_inst == 2 || _inst == 3) GUI.Label(new Rect(x + 32, y + 28, 400, 20), _inst == 2 ? "Внимательно прочитайте следующее лицензионное соглашение" : "Укажите конфигурацию установки компонентов.", tx);
                if (_inst == 2)
                {
                    var q = new Rect(x + 26, y + 74, w - 52, 188); T(new Rect(q.x - 1, q.y - 1, q.width + 2, q.height + 2), new Color(0.5f, 0.5f, 0.5f)); T(q, Color.white); T(new Rect(q.xMax - 16, q.y, 16, q.height), grey); T(new Rect(q.xMax - 15, q.y + 16, 14, 70), new Color(0.78f, 0.78f, 0.78f));
                    GUI.Label(new Rect(q.x + 6, q.y + 6, q.width - 30, q.height - 8), "Утилита \"Moniron ADM Inspector\" (далее - утилита) разработана ООО \"ПРОФИНДУСТРИЯ-ЦЕНТР\".\n\nУтилита, и её части являются собственностью ООО \"ПРОФИНДУСТРИЯ-ЦЕНТР\".\n\nПраво пользования данной утилитой предоставляется только специалистам сервисных организаций, которые имеют договор о сервисном обслуживании с ООО \"ПРОФИНДУСТРИЯ-ЦЕНТР\".", _txt);
                    var cb = new Rect(x + 26, y + 274, 14, 14); T(cb, new Color(0.35f, 0.35f, 0.35f)); T(new Rect(cb.x + 1, cb.y + 1, 12, 12), Color.white); if (_accept) GUI.DrawTexture(new Rect(cb.x - 1, cb.y - 1, 16, 16), _gCheck);
                    GUI.Label(new Rect(cb.x + 20, cb.y - 3, 300, 20), "Я принимаю условия лицензионного соглашения", tx); if (GUI.Button(new Rect(cb.x - 4, cb.y - 6, 330, 26), GUIContent.none, GUIStyle.none)) _accept = !_accept;
                }
                else if (_inst == 3)
                {
                    GUI.Label(new Rect(x + 32, y + 72, w - 64, 36), "Для изменения параметров установки какого-либо компонента щелкните соответствующий значок в расположенном ниже дереве.", tx);
                    var q = new Rect(x + 32, y + 114, 240, 158); T(new Rect(q.x - 1, q.y - 1, q.width + 2, q.height + 2), new Color(0.5f, 0.5f, 0.5f)); T(q, Color.white); T(new Rect(q.x + 82, q.y + 3, q.width - 84, 18), new Color(0f, 0.47f, 0.84f)); T(new Rect(q.x, q.yMax - 16, q.width, 16), grey); T(new Rect(q.x + 18, q.yMax - 15, 160, 14), new Color(0.8f, 0.8f, 0.8f));
                    GUI.Label(new Rect(q.x + 18, q.y + 2, 20, 18), "+", tx); T(new Rect(q.x + 44, q.y + 4, 32, 16), new Color(0.6f, 0.6f, 0.6f)); T(new Rect(q.x + 45, q.y + 5, 30, 14), grey); T(new Rect(q.x + 48, q.y + 9, 14, 6), new Color(0.55f, 0.58f, 0.62f));
                    GUI.BeginClip(new Rect(q.x + 82, q.y + 3, q.width - 84, 18)); GUI.Label(new Rect(2, 0, 400, 18), "Исполняемые программы и компоненты", new GUIStyle(tx) { wordWrap = false, normal = { textColor = Color.white } }); GUI.EndClip();
                    GUI.Label(new Rect(x + 294, y + 124, w - 310, 60), "Без этих программ работа утилиты «ADM Inspector» невозможна", tx);
                    GUI.Label(new Rect(x + 294, y + 190, w - 310, 90), "Для компонента требуется 1743КБ на жестком диске. Выбрано подкомпонентов: 2 из 2. Для подкомпонентов требуется 4КБ на жестком диске.", tx);
                    GUI.Button(new Rect(r.xMax - 104, y + 284, 84, 22), "Обзор...", _btnDis);
                }
                else if (_inst == 4) GUI.Label(new Rect(x + 32, y + 78, w - 64, 60), "Нажмите кнопку \"Установить\", чтобы начать установку. Нажмите кнопку \"Назад\", чтобы проверить или изменить параметры установки. Нажмите кнопку \"Отмена\", чтобы выйти из мастера.", tx);
                else if (_inst == 5)
                {
                    float u = Mathf.Clamp01((AdmClock.Now - _instT) / 4.0f); GUI.Label(new Rect(x + 26, y + 84, w - 52, 20), "Подождите, пока мастер установки устанавливает MonironAdmInspector.", tx);
                    GUI.Label(new Rect(x + 26, y + 130, w - 52, 20), "Состояние:   " + (u < 0.25f ? "Проверка установки" : u < 0.8f ? "Копирование новых файлов" : "Регистрация продукта"), tx);
                    var q = new Rect(x + 26, y + 152, w - 52, 14); T(new Rect(q.x - 1, q.y - 1, q.width + 2, q.height + 2), new Color(0.7f, 0.7f, 0.7f)); T(q, new Color(0.9f, 0.9f, 0.9f)); T(new Rect(q.x, q.y, q.width * u, q.height), new Color(0.02f, 0.69f, 0.15f));
                }
            }
            // нижний ряд кнопок
            float by = y + 316; T(new Rect(x, by, w, r.yMax - by), grey); T(new Rect(x, by, w, 1), new Color(0.78f, 0.78f, 0.78f)); by += 13;
            bool B(float bx, float bw, string t, bool on, bool def = false)
            {
                var q = new Rect(x + bx, by, bw, 23); T(new Rect(q.x - 1, q.y - 1, q.width + 2, q.height + 2), def && on ? new Color(0f, 0.47f, 0.84f) : new Color(0.72f, 0.72f, 0.72f)); return GUI.Button(q, t, on ? _btn : _btnDis) && on;
            }
            if (_inst == 2) B(156, 74, "Печать", true); if (_inst == 3) { B(16, 90, "Сброс", true); B(112, 128, "Использование диска", true); }
            if (B(246, 74, "Назад", _inst >= 2 && _inst <= 4)) _inst--;
            bool can = _inst != 5 && (_inst != 2 || _accept);
            if (B(325, 78, _inst == 4 ? "Установить" : _inst == 6 ? "Готово" : "Далее", can, true))
            {
                if (_inst == 6) { _inst = 0; _old = false; _noBase = true; _running = true; _upd = 4; _updT = AdmClock.Now + 6f; UpdateLaptopScreen(); }
                else { _inst++; if (_inst == 5) _instT = AdmClock.Now; }
            }
            if (B(412, 74, "Отмена", _inst != 6) && _inst != 6) { _inst = 0; _running = true; _upd = 1; }
        }

        Rect _dropRect; float _dropScroll; bool _dropDrag; float _dropDragY, _dropDragStart;

        /// <summary>Раскрытый список ComboBox поверх окна: под полем, той же ширины, до 12 строк с прокруткой (колесо / протяжка пальцем).</summary>
        Rect DropListRect(int count, float H)
        {
            float rowH = 20, maxRows = Mathf.Min(12, count);
            float below = H - _dropRect.yMax - 4, above = _dropRect.y - 46;
            float h = Mathf.Min(maxRows * rowH, Mathf.Max(below, above)) + 2;
            float y = below >= Mathf.Min(maxRows * rowH, 120) || below >= above ? _dropRect.yMax : _dropRect.y - h;
            return new Rect(_dropRect.x, y, _dropRect.width, h);
        }

        /// <summary>Ввод для раскрытого списка — до отрисовки окна, чтобы касание не ушло в элементы под списком.</summary>
        void DropInput(float H)
        {
            if (!_dropOpen) return;
            var files = Files(_cmd); if (files.Length == 0) { _dropOpen = false; return; }
            var lr = DropListRect(files.Length + 1, H); var e = Event.current;
            float maxScroll = Mathf.Max(0, (files.Length + 1) * 20f - (lr.height - 2));
            if (e.type == EventType.ScrollWheel && lr.Contains(e.mousePosition)) { _dropScroll = Mathf.Clamp(_dropScroll + e.delta.y * 20f, 0, maxScroll); e.Use(); }
            else if (e.type == EventType.MouseDown)
            {
                if (lr.Contains(e.mousePosition)) { _dropDrag = true; _dropDragY = e.mousePosition.y; _dropDragStart = _dropScroll; e.Use(); }
                else if (!_dropRect.Contains(e.mousePosition)) { _dropOpen = false; e.Use(); }   // касание мимо — закрыть, как в Windows
            }
            else if (e.type == EventType.MouseDrag && _dropDrag) { _dropScroll = Mathf.Clamp(_dropDragStart - (e.mousePosition.y - _dropDragY), 0, maxScroll); e.Use(); }
            else if (e.type == EventType.MouseUp && _dropDrag)
            {
                _dropDrag = false;
                if (Mathf.Abs(e.mousePosition.y - _dropDragY) < 6 && lr.Contains(e.mousePosition))
                {
                    int i = Mathf.FloorToInt((e.mousePosition.y - lr.y - 1 + _dropScroll) / 20f);
                    if (i >= 0 && i <= files.Length) { _sel = i - 1; _dropOpen = false; }
                }
                e.Use();
            }
        }

        void DrawDrop(float H)
        {
            if (!_dropOpen) return;
            var files = Files(_cmd); if (files.Length == 0) return;
            var lr = DropListRect(files.Length + 1, H);
            GUI.DrawTexture(new Rect(lr.x + 2, lr.y + 3, lr.width, lr.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, 0.18f), 0, 0);
            GUI.DrawTexture(lr, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, new Color(0.48f, 0.48f, 0.48f), 0, 0);
            var inner = new Rect(lr.x + 1, lr.y + 1, lr.width - 2, lr.height - 2);
            GUI.DrawTexture(inner, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, Color.white, 0, 0);
            float maxScroll = Mathf.Max(0, (files.Length + 1) * 20f - inner.height);
            _dropScroll = Mathf.Clamp(_dropScroll, 0, maxScroll);
            GUI.BeginClip(inner);
            var mp = Event.current.mousePosition;
            for (int i = -1; i < files.Length; i++)
            {
                var r = new Rect(0, (i + 1) * 20 - _dropScroll, inner.width - (maxScroll > 0 ? 8 : 0), 20);
                if (r.yMax < 0 || r.y > inner.height) continue;
                bool hov = !_dropDrag && r.Contains(mp) && Input.touchCount == 0;
                if (i == _sel && !hov) GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, new Color(0.80f, 0.91f, 0.97f), 0, 0);
                else if (hov) { Px(r, new Color(0.62f, 0.85f, 0.95f)); Px(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), new Color(0.85f, 0.94f, 0.98f)); }
                if (i < 0) continue; var st = _title;
                GUI.Label(new Rect(r.x + 4, r.y, r.width - 6, r.height), files[i], st);
            }
            if (maxScroll > 0)   // полоса прокрутки
            {
                float th = Mathf.Max(18, inner.height * inner.height / ((files.Length + 1) * 20f));
                float ty = (inner.height - th) * (_dropScroll / maxScroll);
                GUI.DrawTexture(new Rect(inner.width - 7, 0, 7, inner.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, new Color(0.94f, 0.94f, 0.94f), 0, 0);
                GUI.DrawTexture(new Rect(inner.width - 6, ty, 5, th), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, new Color(0.65f, 0.65f, 0.65f), 0, 0);
            }
            GUI.EndClip();
        }

        bool Check(bool v, string label)
        {
            var r = GUILayoutUtility.GetRect(10, 20, GUILayout.ExpandWidth(true));
            GUI.DrawTexture(new Rect(r.x, r.y + 3, 14, 14), v ? _gBoxOn : _gBox);
            GUI.Label(new Rect(r.x + 18, r.y, r.width - 18, 20), label.Trim(), _title);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) v = !v;
            return v;
        }

        // Для ролика координаты курсора заданы в tools/film/pnr.py.
        bool PinScenarioControls => _cmd == Cmd.Scenario && !AdmClock.Film;
        const float ScenarioControlsHeight = 60f; // список 22, кнопки 24 и отступы

        void DrawParams(Rect r)
        {
            GUILayout.BeginArea(r);
            bool pin = PinScenarioControls;
            _descScroll = pin
                ? GUILayout.BeginScrollView(_descScroll, GUILayout.Height(r.height - ScenarioControlsHeight))
                : GUILayout.BeginScrollView(_descScroll);
            GUILayout.Label(Describe(_cmd), _txt);
            if (pin) GUILayout.EndScrollView();
            GUILayout.Space(6);
            bool busy = Busy || _calStage == 1 || _calStage == 2;
            var files = Files(_cmd);
            if (files.Length > 0)
            {
                // закрытый выпадающий список (ComboBox): белое поле с рамкой, текст выбранного пункта и стрелка справа;
                // сам список рисуется поверх окна в DrawDrop — как в Windows, он не раздвигает окно
                var cr = GUILayoutUtility.GetRect(10, 22, GUILayout.ExpandWidth(true));
                bool hot = cr.Contains(Event.current.mousePosition);
                var border = _sel < 0 ? new Color(0.85f, 0.25f, 0.25f) : (_dropOpen || hot ? new Color(0.0f, 0.47f, 0.84f) : new Color(0.48f, 0.48f, 0.48f));
                GUI.DrawTexture(cr, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, border, 0, 0);
                GUI.DrawTexture(new Rect(cr.x + 1, cr.y + 1, cr.width - 2, cr.height - 2), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, new Color(0.925f, 0.925f, 0.93f), 0, 0);
                if (_sel >= 0) GUI.Label(new Rect(cr.x + 5, cr.y + 2, cr.width - 30, cr.height - 2), files[Mathf.Min(_sel, files.Length - 1)], _title);
                GUI.DrawTexture(new Rect(cr.xMax - 20, cr.y + 4, 14, 14), _gChevDown);
                if (Event.current.type == EventType.Repaint) _dropRect = new Rect(r.x + cr.x, r.y + cr.y - (pin ? 0 : _descScroll.y), cr.width, cr.height);
                if (GUI.Button(cr, GUIContent.none, GUIStyle.none) && !Busy) { _dropOpen = !_dropOpen; _dropScroll = Mathf.Max(0, _sel - 3) * 20f; }
            }
            switch (_cmd)
            {
                case Cmd.WriteSn: Row("СН АДМ:", ref _tf1); break;
                case Cmd.AccessPoint: Row("IP:", ref _tf1); Row("Port:", ref _tf2); break;
                case Cmd.Arcus: Row("Ключ:", ref _arcus); break;
                case Cmd.Network: Row("IP address:", ref _tf1); Row("Mask:", ref _tf2); Row("IP router:", ref _tf3); Row("DNS1:", ref _tf4); Row("DNS2:", ref _tf5); break;
                case Cmd.StaticIp: GUILayout.Label("Интерфейс: Ethernet", _txt); Row("IP адрес:", ref _tf1); Row("Маска:", ref _tf2); Row("Шлюз:", ref _tf3); break;
                case Cmd.DynamicIp: GUILayout.Label("Интерфейс: Ethernet", _txt); break;
                case Cmd.CommTest:
                    _chkMon = Check(_chkMon, " Сервер мониторинга"); Row("IP:порт", ref _tf1);
                    _chkTms = Check(_chkTms, " Сервер TMS"); Row("IP:порт", ref _tf2);
                    _chkPc = Check(_chkPc, " Сервер ПЦ"); Row("IP:порт", ref _tf3);
                    _chkGw = Check(_chkGw, " Основной шлюз"); Row("Шлюз:", ref _tf4); Row("IP ПК:", ref _tf5);
                    break;
            }
            bool runnable = _cmd != Cmd.None && _cmd != Cmd.About && _cmd != Cmd.Docs && _cmd != Cmd.ValUsbMode && (files.Length == 0 || _sel >= 0);
            GUILayout.BeginHorizontal();
            var b1 = GUILayoutUtility.GetRect(78, 24, GUILayout.Width(78)); GUILayout.Space(8); var b2 = GUILayoutUtility.GetRect(58, 24, GUILayout.Width(58));
            if (MaiBtn(b1, "Выполнить", runnable && !busy)) Execute();
            if (MaiBtn(b2, "Отмена", busy)) Cancel();
            if (_cmd == Cmd.ReadLogs && GUILayout.Button("Качество приёма", _btn, GUILayout.Width(120), GUILayout.Height(24))) _showQuality = !_showQuality;
            GUILayout.EndHorizontal();
            if (_cmd == Cmd.ValCalibPaper) DrawCalib();
            if (_showQuality && _cmd == Cmd.ReadLogs) DrawQuality();
            if (!pin) GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void Row(string label, ref string v)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _txt, GUILayout.Width(80));
            v = WebText.Field(GUILayoutUtility.GetRect(160f, 20f, _field, GUILayout.Height(20), GUILayout.MinWidth(160), GUILayout.ExpandWidth(true)), v ?? "", _field, "mai_" + label);
            GUILayout.EndHorizontal();
        }

        void Lamp(string name, Color c)
        {
            GUILayout.BeginHorizontal(GUILayout.Width(70));
            var r = GUILayoutUtility.GetRect(14, 14, GUILayout.Width(14));
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, c, 0, 0);
            GUILayout.Label(name, _txtSmall);
            GUILayout.EndHorizontal();
        }

        void DrawCalib()
        {
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            Color off = new Color(0.8f, 0.8f, 0.8f), on = new Color(0.2f, 0.75f, 0.3f);
            Lamp("USB", _usb == Usb.Validator ? on : off); Lamp("IN1", _in1 ? on : off); Lamp("IN2", _in2 ? on : off);
            Lamp("GOOD", _calRes == "GOOD" ? on : off); Lamp("OK", _calRes == "OK" ? new Color(0.95f, 0.8f, 0.1f) : off); Lamp("BAD", _calRes == "BAD" ? new Color(0.9f, 0.2f, 0.2f) : off);
            GUILayout.EndHorizontal();
            var pr = GUILayoutUtility.GetRect(200, 12, GUILayout.ExpandWidth(true));
            GUI.DrawTexture(pr, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, off, 0, 0);
            GUI.DrawTexture(new Rect(pr.x, pr.y, pr.width * _calPct / 100f, pr.height), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, on, 0, 0);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Вставить ОДИНАРНЫЙ лист «1»", _calStage == 1 ? _btn : _btnDis, GUILayout.Height(24)) && _calStage != 0 && _calStage != 9) FeedPaper(false);
            if (GUILayout.Button("Вставить ДВОЙНОЙ «2»+«3»", _calStage == 2 ? _btn : _btnDis, GUILayout.Height(24)) && _calStage != 0 && _calStage != 9) FeedPaper(true);
            GUILayout.EndHorizontal();
        }

        void DrawQuality()
        {
            GUILayout.Space(6);
            GUILayout.Label("Качество приёма купюр (последние 50 групп)", _hdr);
            var v = machine.Get(AdmMachine.ValidatorId);
            float baseQ = v == null ? 0.9f : v.Condition == ComponentCondition.Ok ? 0.93f : v.Condition == ComponentCondition.Dirty ? 0.68f : 0.45f;
            var r = GUILayoutUtility.GetRect(300, 90, GUILayout.ExpandWidth(true));
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, new Color(0.95f, 0.95f, 0.95f), 0, 0);
            var rnd = new System.Random(7);
            float avg = 0;
            for (int i = 0; i < 50; i++)
            {
                float q = Mathf.Clamp01(baseQ + (float)(rnd.NextDouble() - 0.5) * 0.12f - (v != null && v.Condition != ComponentCondition.Ok ? i * 0.004f : 0));
                avg += q / 50f;
                float bw = r.width / 50f, bh = r.height * q;
                GUI.DrawTexture(new Rect(r.x + i * bw + 1, r.yMax - bh, bw - 2, bh), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, Q(q), 0, 0);
            }
            GUILayout.Label($"Среднее качество приёма: {avg:0.00} — " + (avg >= 0.8f ? "хорошо" : avg >= 0.6f ? "удовлетворительно" : "плохо: проверьте датчики, откалибруйте бумагой; не поможет — замена валидатора"), _txtSmall);
        }
        static Color Q(float q) => q >= 0.8f ? new Color(0.3f, 0.75f, 0.35f) : q >= 0.6f ? new Color(0.95f, 0.8f, 0.15f) : new Color(0.9f, 0.25f, 0.2f);

        void DrawOutput(Rect r)
        {
            GUI.Box(r, GUIContent.none, _outBox);
            GUILayout.BeginArea(new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8));
            _outScroll = GUILayout.BeginScrollView(_outScroll);
            foreach (var l in _out) GUILayout.Label(l, _mono);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        /// <summary>Панель проводов на рабочем столе (действия руками инженера, не часть Windows).</summary>
        void DrawWires(Rect r)
        {
            Fill(r, new Color(0.95f, 0.95f, 0.95f, 0.93f), 6);
            GUI.Label(new Rect(r.x + 8, r.y + 4, r.width - 16, 20), "Провода ноутбука", _title);
            GUI.Label(new Rect(r.x + 8, r.y + 22, r.width - 16, 18), UsbName, _txtSmall);
            float y = r.y + 42, w = (r.width - 22) / 2;
            void B(Rect b, string t, Usb u) { if (GUI.Button(b, t, _usb == u ? _btnDis : _btn)) { var m = TryPlug(u); Log(m); if (_usb != u) Toast("Подключение", m); } }
            B(new Rect(r.x + 8, y, w, 24), "USB → плата", Usb.Board);
            B(new Rect(r.x + 14 + w, y, w, 24), "USB → валидатор", Usb.Validator); y += 30;
            B(new Rect(r.x + 8, y, r.width - 16, 24), "Вынуть USB", Usb.None); y += 30;
            bool lanPc = MaiCables.LanOnLaptop;
            if (GUI.Button(new Rect(r.x + 8, y, r.width - 16, 26), lanPc ? "LAN клиента → вернуть в АДМ" : "LAN клиента → в ноутбук", _btn)) ToggleLan(lanPc);
        }

        void ToggleLan(bool lanPc)
        {
            MaiCables.SetLan(!lanPc, machine);
            var m = MaiCables.LanOnLaptop ? "Кабель LAN клиента вынут из АДМ и подключён к ноутбуку. АДМ сейчас без сети." : "Кабель LAN клиента возвращён в АДМ.";
            Log(m); Toast(MaiCables.LanOnLaptop ? "Ethernet: подключено" : "Сеть", m);
        }

        void DrawUsbBar(Rect r)
        {
            GUI.Box(r, GUIContent.none, _outBox);
            float x = r.x + 8;
            GUI.Label(new Rect(x, r.y + 5, 230, 20), UsbName, _title); x += 230;
            void B(string t, Usb u, float w) { if (GUI.Button(new Rect(x, r.y + 4, w, 22), t, _usb == u ? _btnDis : _btn)) { var m = TryPlug(u); Log(m); if (_usb != u) Box("Подключение", m); } x += w + 6; }
            B("Кабель → главная плата", Usb.Board, 170);
            B("Кабель → валидатор", Usb.Validator, 140);
            B("USB отключить", Usb.None, 100);
            x += 14;
            bool lanPc = MaiCables.LanOnLaptop;
            if (GUI.Button(new Rect(x, r.y + 4, 190, 22), lanPc ? "LAN клиента → вернуть в АДМ" : "LAN клиента → в ноутбук", _btn)) ToggleLan(lanPc);
        }

        /// <summary>Сообщение в классическом виде Windows: белое поле, серая полоса с объёмными кнопками.</summary>
        void DrawMsg(float W, float H)
        {
            var st = new GUIStyle(_txt) { wordWrap = true, fontSize = 11 }; float ix = _msgIcon > 0 ? 48 : 0, tw = 0;
            foreach (var l in _msg.Split('\n')) tw = Mathf.Max(tw, new GUIStyle(st) { wordWrap = false }.CalcSize(new GUIContent(l)).x);
            tw = Mathf.Clamp(tw + 2, _msgAskSn ? 300 : 90 * _msgBtns.Length, _msgIcon == 1 ? 300 : 330); float th = st.CalcHeight(new GUIContent(_msg), tw), w = tw + ix + 36, h = 26 + 24 + th + 20 + (_msgAskSn ? 30 : 0) + 42;
            var r = new Rect(Mathf.Round((W - w) / 2), Mathf.Round((H - h) / 2), w, h);
            Px(new Rect(r.x + 4, r.y + 5, w, h), new Color(0, 0, 0, 0.22f)); Px(new Rect(r.x - 1, r.y - 1, w + 2, h + 2), new Color(0.35f, 0.35f, 0.38f)); Px(r, Color.white); Px(new Rect(r.x, r.yMax - 42, w, 42), new Color(0.94f, 0.94f, 0.94f));
            GUI.Label(new Rect(r.x + 5, r.y + 2, w - 34, 20), _msgTitle, _title); GUI.DrawTexture(new Rect(r.xMax - 24, r.y + 5, 15, 15), _gClose);
            if (_msgIcon > 0) Img(new Rect(r.x + 16, r.y + 44, 32, 32), _msgIcon == 1 ? "dlg_info" : "dlg_err");
            GUI.Label(new Rect(r.x + 16 + ix, r.y + 46, tw + 4, th + 4), _msg, st);
            if (_msgAskSn) _snInput = Fld(new Rect(r.x + 16, r.yMax - 76, w - 32, 22), _snInput, "mai_sn", true);
            int hit = -1; float bw = 74, bx = r.xMax - 12 - _msgBtns.Length * bw - (_msgBtns.Length - 1) * 8, by = r.yMax - 32; int def = _msgBtns.Length == 3 ? 1 : 0;
            for (int i = 0; i < _msgBtns.Length; i++, bx += bw + 8)
            {
                var q = new Rect(bx, by, bw, 22); var c1 = new Color(0.41f, 0.41f, 0.41f); if (i == def) { Px(q, new Color(0.25f, 0.25f, 0.27f)); q = new Rect(q.x + 1, q.y + 1, q.width - 2, q.height - 2); }
                Px(q, c1); Px(new Rect(q.x, q.y, q.width - 1, q.height - 1), Color.white); Px(new Rect(q.x + 1, q.y + 1, q.width - 2, q.height - 2), new Color(0.63f, 0.63f, 0.63f)); Px(new Rect(q.x + 1, q.y + 1, q.width - 3, q.height - 3), new Color(0.94f, 0.94f, 0.94f));
                GUI.Label(q, _msgBtns[i], new GUIStyle(_title) { alignment = TextAnchor.MiddleCenter, padding = new RectOffset(), fontSize = 11 }); if (GUI.Button(q, GUIContent.none, GUIStyle.none)) hit = i;
            }
            if (GUI.Button(new Rect(r.xMax - 30, r.y, 30, 24), GUIContent.none, GUIStyle.none)) hit = _msgBtns.Length - 1;
            if (hit < 0) return;
            var act = _onBtn; var ok = _onOk; var onSn = _onSn; var sn = string.IsNullOrEmpty(_snInput) ? ClientMenu.SerialNumber : _snInput;
            _msg = null; _onBtn = null; _onOk = null; _onSn = null;
            if (onSn != null) onSn(sn); else if (act != null) act(hit); else ok?.Invoke();
        }
    }
}
