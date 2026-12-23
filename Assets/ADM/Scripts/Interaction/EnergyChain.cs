using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Кабель-цепь (energy chain) между корпусом головы и выдвижной зоной — по фото и видео головы без крышки (22.12):
    /// цепь лежит плашмя широкой буквой U, пластины звеньев горизонтальны. Неподвижная ветвь (x1) идёт от закреплённого
    /// конца назад до петли, подвижная (x2) — от петли вперёд к концу на зоне. Длина цепи постоянна, поэтому петля
    /// проходит половину хода зоны. Когда петля упирается в неподвижный конец (зона выдвинута до упора), цепь не
    /// растягивается: петля сплющивается (полуэллипс той же длины), как на видео. Звенья — дочерние объекты по порядку.
    /// Все координаты — в системе корня АДМ (родитель этой цепи).
    /// </summary>
    [ExecuteAlways]
    public class EnergyChain : MonoBehaviour
    {
        public Transform drawer;      // выдвижная зона (только сдвиг)
        public float x1, x2;          // неподвижная и подвижная ветви
        public float zA;              // шарнир неподвижного конца
        public float attachZ;         // шарнир подвижного конца относительно зоны (по Z)
        public float drawerScale = 1f; // ход зоны → единицы цепи (цепь лежит в группе с масштабом)
        public float y;               // высота оси цепи
        public float straight;        // длина прямых участков в сумме при полукруглой петле (L − πR)
        public float pitch = 0.0345f;
        public float minLoopH = 0.04f; // наименьшая высота сплющенной петли

        static readonly List<EnergyChain> All = new List<EnergyChain>();
        float _lastZB = float.NaN;
        readonly float[] _arcS = new float[65];

        void OnEnable() { All.Add(this); _lastZB = float.NaN; Refresh(); }
        void OnDisable() => All.Remove(this);
        void LateUpdate()
        {
            if (drawer == null) return;
            float zB = drawer.localPosition.z * drawerScale + attachZ;
            if (zB != _lastZB) Refresh();   // цепь двигается только вместе с зоной
        }
        public static void RefreshAll() { foreach (var c in All) { c._lastZB = float.NaN; c.Refresh(); } }

        /// <summary>Длина полуэллипса с полуосями a (поперёк) и b (вдоль), по Рамануджану.</summary>
        static float HalfEllipse(float a, float b)
        {
            return Mathf.PI * 0.5f * (3f * (a + b) - Mathf.Sqrt((3f * a + b) * (a + 3f * b)));
        }

        public void Refresh()
        {
            if (drawer == null) return;
            float zB = drawer.localPosition.z * drawerScale + attachZ;
            _lastZB = zB;
            float R = Mathf.Abs(x2 - x1) / 2f, xc = (x1 + x2) / 2f, sgn = Mathf.Sign(x2 - x1);
            float L = straight + Mathf.PI * R;
            float zb = (straight + zA + zB) / 2f;   // положение петли при полукруглой петле
            float b = R;                              // высота петли (вдоль Z)
            if (zb < zA)
            {
                // петля упёрлась в неподвижный конец — сплющивается
                zb = zA;
                float E = L - (zA - zB);
                float lo = minLoopH, hi = R;
                if (HalfEllipse(R, lo) >= E) b = lo;
                else
                {
                    for (int k = 0; k < 24; k++) { float m = (lo + hi) * 0.5f; if (HalfEllipse(R, m) < E) lo = m; else hi = m; }
                    b = (lo + hi) * 0.5f;
                }
            }
            float run1 = Mathf.Max(0f, zb - zA), run2 = Mathf.Max(0f, zb - zB);
            // таблица длины дуги по углу (полуэллипс: x = xc − sgn·R·cos t, z = zb + b·sin t)
            int N = _arcS.Length - 1;
            _arcS[0] = 0f;
            Vector2 prev = new Vector2(-R, 0f);
            for (int k = 1; k <= N; k++)
            {
                float t = Mathf.PI * k / N;
                var p = new Vector2(-R * Mathf.Cos(t), b * Mathf.Sin(t));
                _arcS[k] = _arcS[k - 1] + Vector2.Distance(p, prev);
                prev = p;
            }
            float arc = _arcS[N];
            int n = transform.childCount;
            for (int i = 0; i < n; i++)
            {
                float s = (i + 0.5f) * pitch;
                Vector3 p, tg;
                if (s <= run1) { p = new Vector3(x1, y, zA + s); tg = Vector3.forward; }
                else if (s <= run1 + arc)
                {
                    float u = s - run1;
                    int k = 1;
                    while (k < N && _arcS[k] < u) k++;
                    float f = Mathf.InverseLerp(_arcS[k - 1], _arcS[k], u);
                    float t = Mathf.PI * (k - 1 + f) / N;
                    p = new Vector3(xc - sgn * R * Mathf.Cos(t), y, zb + b * Mathf.Sin(t));
                    tg = new Vector3(sgn * R * Mathf.Sin(t), 0, b * Mathf.Cos(t)).normalized;
                }
                else { float u = s - run1 - arc; p = new Vector3(x2, y, zb - u); tg = Vector3.back; }
                var c = transform.GetChild(i);
                bool on = s <= run1 + arc + run2 + pitch * 0.5f;
                if (c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
                c.localPosition = p;
                c.localRotation = Quaternion.LookRotation(tg, Vector3.up);
            }
        }
    }
}
