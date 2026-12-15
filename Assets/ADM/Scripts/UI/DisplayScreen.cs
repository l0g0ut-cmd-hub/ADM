using UnityEngine;

namespace Adm
{
    /// <summary>
    /// ЖК-экран блока дисплея на 3D-модели: строки прошивки рисуются точечным шрифтом в текстуру
    /// (LcdRenderer), она же показывается в интерфейсе.
    /// </summary>
    public class DisplayScreen : MonoBehaviour
    {
        public AdmMachine machine;
        public TextMesh text;          // устарело: оставлено для совместимости старых сцен
        public Renderer backlight;     // квад экрана (UV 0..1)
        float _next;
        Texture2D _tex;
        MaterialPropertyBlock _mpb;
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        public static DisplayScreen Instance { get; private set; }
        public Texture2D Texture { get { if (_tex == null) Refresh(); return _tex; } }

        void OnEnable() { Instance = this; }

        void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.2f;
            Refresh();
        }

        /// <summary>Перерисовать экран по текущему состоянию прошивки (вызывается и из редактора для кадров).</summary>
        public void Refresh()
        {
            if (Instance == null) Instance = this;
            if (_tex == null) _tex = LcdRenderer.Create();
            if (text != null) text.text = "";
            string[] lines = machine != null ? machine.DisplayLines() : null;
            bool on = false;
            if (lines != null) foreach (var l in lines) if (!string.IsNullOrEmpty(l)) { on = true; break; }
            LcdRenderer.Render(_tex, lines, on, machine != null && machine.Menu.ShowQr ? ClientMenu.Qr : null);
            if (backlight != null)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                backlight.GetPropertyBlock(_mpb);
                _mpb.SetTexture(MainTexId, _tex);
                _mpb.SetTexture(EmissionMapId, _tex);
                _mpb.SetColor(ColorId, Color.white);
                _mpb.SetColor(EmissionId, on ? new Color(0.22f, 0.22f, 0.22f) : Color.black);
                backlight.SetPropertyBlock(_mpb);
            }
        }
    }
}
