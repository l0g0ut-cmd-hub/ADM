using UnityEngine;

namespace Adm
{
    /// <summary>ЖК-экран блока дисплея на 3D-модели: выводит строки прошивки в TextMesh.</summary>
    public class DisplayScreen : MonoBehaviour
    {
        public AdmMachine machine;
        public TextMesh text;
        public Renderer backlight;
        public Color onColor = new Color(0.80f, 0.92f, 0.98f);
        public Color offColor = new Color(0.10f, 0.12f, 0.12f);
        float _next;
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock _mpb;

        void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.2f;
            Refresh();
        }

        /// <summary>Перерисовать экран по текущему состоянию прошивки (вызывается и из редактора для кадров).</summary>
        public void Refresh()
        {
            if (machine == null || text == null) return;
            var lines = machine.DisplayLines();
            bool on = false;
            foreach (var l in lines) if (!string.IsNullOrEmpty(l)) { on = true; break; }
            text.text = string.Join("\n", lines);
            if (backlight != null)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                backlight.GetPropertyBlock(_mpb);
                var c = on ? onColor : offColor;
                _mpb.SetColor(ColorId, c);
                _mpb.SetColor(EmissionId, on ? c * 0.6f : Color.black);
                backlight.SetPropertyBlock(_mpb);
            }
        }
    }
}
