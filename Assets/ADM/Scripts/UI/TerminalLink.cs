using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Терминал в обычном режиме: клавиши нажимаются тапом, меню из сервисного режима АДМ открывается на его экране,
    /// чеки печатаются и отрываются тапом. В режиме «ПНР ГПБ» терминал ведёт PnrMode, здесь остаются только клавиши.
    /// </summary>
    public class TerminalLink : MonoBehaviour
    {
        static TerminalLink _i;
        AdmMachine _m; string _menu; bool _power = true, _comm; float _menuAt; int _rn = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (!AdmClock.Film && _i == null) _i = new GameObject("TerminalLink").AddComponent<TerminalLink>(); }

        void Start() { _m = FindAnyObjectByType<AdmMachine>(); if (TerminalScreen.Instance != null) TerminalScreen.Instance.OnPrint = Receipt; }
        void OnEnable() => AdmEvents.ActionPerformed += OnAction;
        void OnDisable() => AdmEvents.ActionPerformed -= OnAction;

        /// <summary>Напечатать чек со скоростью терминала.</summary>
        public static void Receipt(string what)
        {
            if (PnrMode.Active || TerminalScreen.Instance == null) return;
            TerminalPaper.Sheet(what, out float mm); TerminalPaper.For(TerminalScreen.Instance).Print(what, 0f, mm / 38f);
        }

        void OnAction(AdmComponent c, ActionType a, ActionResult r)
        {
            if (!PnrMode.Active && r.Success && a == ActionType.BoardSet && _m != null && _m.Mode == FirmwareMode.Service && _m.ServiceScreen == 3) Receipt("settings");
        }

        void Update()
        {
            var ts = TerminalScreen.Instance; if (_m == null || ts == null || PnrMode.Active) return;
            if (_m.Powered != _power) { _power = _m.Powered; ts.Power(_power); }
            var cm = _m.Menu.State == ClientMenu.Sub.CommDone; if (cm && !_comm) Receipt("comm"); _comm = cm;
            // чек внесения нарисован на одну купюру 500 — печатаем, только когда он совпадает с внесённым
            if (_rn < 0) _rn = _m.Menu.ReceiptNo; if (_m.Menu.ReceiptNo != _rn) { _rn = _m.Menu.ReceiptNo; if (_m.Menu.LastDepositCount == 1 && _m.Menu.LastDepositSum == 500) Receipt("deposit"); }
            if (_m.TerminalMenu != _menu)
            {
                _menu = _m.TerminalMenu; _menuAt = Time.unscaledTime;
                if (_menu == "МЕНЮ АДМИНИСТРАТОРА") ts.AdminMenu(); else if (_menu == "ЧТЕНИЕ КРИПТОГРАММЫ") ts.Crypto(); else if (_menu == null && _power) ts.Home();
            }
            // с клавиатуры терминала вышли из меню — АДМ снова видит терминал
            else if (_menu != null && (_menu == "МЕНЮ АДМИНИСТРАТОРА" || _menu == "ЧТЕНИЕ КРИПТОГРАММЫ") && ts.Idle && Time.unscaledTime - _menuAt > 0.5f)
            { _m.Perform(_m.Get(AdmMachine.TerminalId), ActionType.TerminalRed); _menu = _m.TerminalMenu; }
        }

        /// <summary>Клавиша терминала под лучом: та, мимо центра которой он проходит ближе всего.</summary>
        public static Transform KeyAt(Ray ray, float max = 0.0085f)
        {
            var ts = TerminalScreen.Instance; if (ts == null) return null; Transform best = null; float bd = max;
            foreach (Transform t in ts.transform)
            {
                if (!t.name.StartsWith("TKey_")) continue; var d = t.position - ray.origin; float al = Vector3.Dot(d, ray.direction); if (al < 0f) continue;
                float q = (d - ray.direction * al).magnitude; if (q < bd) { bd = q; best = t; }
            }
            return best;
        }
        /// <summary>Клавиша F2/F3 — одна качающаяся: левая половина F2, правая F3.</summary>
        public static string KeyName(Transform t, Ray ray)
        {
            string k = t.name.Substring(5); if (k != "f23") return k;
            var p = ray.origin + ray.direction * Vector3.Dot(t.position - ray.origin, ray.direction); return TerminalScreen.Instance.transform.InverseTransformPoint(p).x < TerminalScreen.Instance.transform.InverseTransformPoint(t.position).x ? "f2" : "f3";
        }

        public static bool Tap(Ray ray)
        {
            var ts = TerminalScreen.Instance; if (ts == null) return false;
            if (!Physics.Raycast(ray, out var hit, 20f) || hit.collider.GetComponentInParent<TerminalScreen>() == null && hit.distance < Vector3.Distance(ray.origin, ts.transform.position) - 0.15f) return false;
            var paper = ts.GetComponentInChildren<TerminalPaper>(); if (paper != null && paper.Length > 20f && paper.GetComponent<MeshRenderer>().bounds.IntersectRay(ray)) { paper.Tear(); return true; }
            if (hit.collider.GetComponentInParent<TerminalScreen>() == null || hit.distance > 0.9f) return false;
            var k = KeyAt(ray); if (k == null) return false; ts.Press(KeyName(k, ray)); return true;
        }
    }
}
