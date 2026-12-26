using UnityEngine;

namespace Adm
{
    /// <summary>Выбор узла тапом или кликом: короткое нажатие без перетаскивания.</summary>
    public class Selector : MonoBehaviour
    {
        public Camera cam;
        public float maxTapMove = 12f;
        public float maxTapTime = 0.35f;
        public Color highlight = new Color(0.35f, 0.6f, 1f);

        public AdmComponent Current { get; private set; }

        Vector2 _downPos;
        float _downTime;
        bool _down;
        Renderer[] _lit;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock _mpb;

        void Awake()
        {
            if (cam == null) cam = Camera.main;
            _mpb = new MaterialPropertyBlock();
        }

        void Update()
        {
            bool pressed, released;
            Vector2 pos;

            if (Input.touchCount > 0)
            {
                var t = Input.GetTouch(0);
                pos = t.position;
                pressed = t.phase == TouchPhase.Began;
                released = t.phase == TouchPhase.Ended;
                if (Input.touchCount > 1) _down = false; // щипок — не тап
            }
            else
            {
                pos = Input.mousePosition;
                pressed = Input.GetMouseButtonDown(0);
                released = Input.GetMouseButtonUp(0);
            }

            if (PnrMode.Active) { _down = false; return; }   // в режиме ПНР нажатия разбирает он сам
            if (pressed) { _down = true; _downPos = pos; _downTime = Time.unscaledTime; }
            if (released && _down)
            {
                _down = false;
                bool isTap = (pos - _downPos).magnitude < maxTapMove && Time.unscaledTime - _downTime < maxTapTime;
                if (isTap && !DebugHud.IsPointerOverHud(pos)) Pick(pos);
            }
        }

        void Pick(Vector2 screenPos)
        {
            var ray = cam.ScreenPointToRay(screenPos);
            AdmComponent hit = null;
            if (TerminalLink.Tap(ray)) return;   // клавиши терминала и чек в щели
            var hits = Physics.RaycastAll(ray, 20f);
            if (hits.Length > 0)
            {
                System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
                // ноутбук на столе — открывает MAI
                if (hits[0].collider.GetComponentInParent<LaptopTarget>() != null) { MaiApp.Open(); return; }
                // акт выполненных работ на столе — камера наезжает на лист, открывается бланк
                if (hits[0].collider.GetComponentInParent<PaperTarget>() != null) { ActForm.Open(); return; }
                // клавиши панели управления нажимаются сразу, выбор узла не меняется; кнопка в пределах 2 см
                // за первой поверхностью тоже считается нажатой (тонкие наклейки, кромки панели)
                foreach (var h in hits)
                {
                    if (h.distance > hits[0].distance + 0.02f) break;
                    var btn = h.collider.GetComponent<PanelButton>();
                    if (btn != null) { btn.Press(); return; }
                }
                hit = hits[0].collider.GetComponentInParent<AdmComponent>();
            }
            Select(hit);
        }

        public void Select(AdmComponent c)
        {
            SetHighlight(false);
            Current = c;
            SetHighlight(true);
            AdmEvents.RaiseSelected(c);
        }

        void SetHighlight(bool on)
        {
            if (!on && _lit != null)
            {
                foreach (var r in _lit) if (r != null) r.SetPropertyBlock(null);
                _lit = null;
                if (DisplayScreen.Instance != null) DisplayScreen.Instance.Refresh(); // вернуть картинку ЖК после подсветки
            }
            if (on && Current != null)
            {
                _lit = Current.GetComponentsInChildren<Renderer>();
                foreach (var r in _lit)
                {
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(EmissionId, highlight * 0.16f);
                    r.SetPropertyBlock(_mpb);
                }
            }
        }
    }
}
