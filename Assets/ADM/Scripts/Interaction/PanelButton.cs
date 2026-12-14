using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Клавиша панели управления на 3D-модели (▶ ■ « », цифры, приёмник купюр). Тап — нажатие:
    /// клавиша утапливается на ход travel и возвращается, прошивка получает AdmMachine.PressPanel(key).
    /// </summary>
    public class PanelButton : MonoBehaviour
    {
        public AdmMachine machine;
        public string key;
        public Transform cap;           // подвижная часть (может быть пустой — тогда без анимации)
        public float travel = 0.0015f;
        Vector3 _rest;
        float _t;

        void Awake() { if (cap != null) _rest = cap.localPosition; }

        public void Press()
        {
            if (machine != null) machine.PressPanel(key);
            _t = 0.15f;
        }

        void Update()
        {
            if (cap == null) return;
            if (_t > 0f) _t -= Time.deltaTime;
            cap.localPosition = _rest + (_t > 0f ? Vector3.forward * travel : Vector3.zero);
        }
    }
}
