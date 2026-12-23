using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Кабель-цепь (energy chain) между корпусом головы и выдвижной зоной — по фото и видео головы без крышки (22.12):
    /// цепь лежит плашмя широкой буквой U, пластины звеньев горизонтальны. Неподвижная ветвь (x1) идёт от закреплённого
    /// конца назад до петли, подвижная (x2) — от петли вперёд к концу на зоне. Длина цепи постоянна, поэтому петля
    /// проходит половину хода зоны. Когда зона выдвинута до упора, цепь не
    /// растягивается: петля сжимается, а подвижная ветвь идёт наклонно (фото сверху 21.12). Звенья — дочерние объекты по порядку.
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
        public float length;          // длина цепи между шарнирами концевиков — постоянна
        public float pitch = 0.0369f;
        public float loopR;           // радиус петли, 0 — половина расстояния между ветвями; меньше — подвижная ветвь идёт наклонно
        public float minLoopR = 0.022f;
        public float tightR, tightFrom, tightTo;   // к концу хода петля стягивается до tightR (положения подвижного конца по Z); 0 — не стягивается
        // формы цепи в конце хода, снятые с видео и фото: для каждого положения подвижного конца keyZ — 15 шарниров (x, z) подряд. С tightFrom форма плавно переходит в них
        public float[] keyZ; public Vector2[] keyP;
        public Vector2[] homeP; public float homeZ, homeTo;   // форма цепи при задвинутой зоне (снята с видео): от homeTo до homeZ плавно переходит в неё
        public bool flip;             // скруглённые концы звеньев смотрят к неподвижному концу (цепь валидатора)

        static readonly List<EnergyChain> All = new List<EnergyChain>();
        float _lastZB = float.NaN;

        void OnEnable() { All.Add(this); _lastZB = float.NaN; Refresh(); }
        void OnDisable() => All.Remove(this);
        void LateUpdate()
        {
            if (drawer == null) return;
            float zB = drawer.localPosition.z * drawerScale + attachZ;
            if (zB != _lastZB) Refresh();   // цепь двигается только вместе с зоной
        }
        public static void RefreshAll() { foreach (var c in All) { c._lastZB = float.NaN; c.Refresh(); } WallPress.RefreshAll(); SlideMiddle.RefreshAll(); GapCover.RefreshAll(); }

        /// <summary>Выход с дуги радиуса r (центр (r, zb), вход снизу) по касательной к точке (w, zB): угол дуги и длина прямой.</summary>
        static bool Exit(float a, float b, float r, out float t, out float run)
        {
            t = Mathf.PI; run = 0f;
            float rho = Mathf.Sqrt(a * a + b * b);
            if (rho < r) return false;
            float psi = Mathf.Atan2(b, -a), d = Mathf.Acos(Mathf.Clamp(r / rho, -1f, 1f)); bool ok = false;
            for (int s = -1; s <= 1; s += 2)
            {
                float q = Mathf.Repeat(psi + s * d, 2f * Mathf.PI);
                float l = (a + r * Mathf.Cos(q)) * Mathf.Sin(q) + (b - r * Mathf.Sin(q)) * Mathf.Cos(q);
                if (l >= -1e-6f && q < 1.6f * Mathf.PI && (!ok || q < t)) { t = q; run = Mathf.Max(0f, l); ok = true; }
            }
            return ok;
        }

        /// <summary>Длина пути: прямая от zA до zb, дуга r, прямая до (w, zB).</summary>
        public static float PathLength(float zA, float zb, float r, float w, float zB)
            => Exit(w - r, zB - zb, r, out var t, out var run) ? zb - zA + r * t + run : zb - zA + Mathf.PI * r;

        /// <summary>Середина и направление звена i в снятой форме k; хвост цепи сдвинут вслед за подвижным концом.</summary>
        Vector3 KeyLink(int k, int i, int n, float zB, out Vector3 dir)
        {
            float dz = zB - keyZ[k]; Vector2 P(int j) { float w = j / (float)n; var q = keyP[k * (n + 1) + j]; q.y += dz * w * w; return q; }
            var a = P(i); var b = P(i + 1); dir = new Vector3(b.x - a.x, 0f, b.y - a.y).normalized;
            return new Vector3((a.x + b.x) * 0.5f, y, (a.y + b.y) * 0.5f);
        }

        public void Refresh()
        {
            if (drawer == null) return;
            float zB = drawer.localPosition.z * drawerScale + attachZ;
            _lastZB = zB;
            float w = Mathf.Abs(x2 - x1), sgn = Mathf.Sign(x2 - x1), r = loopR > 0f ? Mathf.Min(loopR, w / 2f) : w / 2f, zb = zA;
            if (tightR > 0f) r = Mathf.Lerp(r, tightR, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(tightFrom, tightTo, zB)));
            if (PathLength(zA, zA, r, w, zB) > length)
            {   // зона вытянута до упора: петля сжимается
                float lo = minLoopR, hi = r;
                for (int k = 0; k < 24; k++) { float m = (lo + hi) * 0.5f; if (PathLength(zA, zA, m, w, zB) > length) hi = m; else lo = m; }
                r = lo;
            }
            else
            {
                float lo = zA, hi = zA + 0.5f;
                for (int k = 0; k < 24; k++) { float m = (lo + hi) * 0.5f; if (PathLength(zA, m, r, w, zB) > length) hi = m; else lo = m; }
                zb = lo;
            }
            Exit(w - r, zB - zb, r, out float te, out float run2);
            float run1 = zb - zA, arc = r * te;
            int n = transform.childCount;
            for (int i = 0; i < n; i++)
            {
                float s = (i + 0.5f) * pitch;
                float u, v, tu, tv;
                if (s <= run1) { u = 0f; v = zA + s; tu = 0f; tv = 1f; }
                else
                {
                    float t = Mathf.Min((s - run1) / r, te), q = Mathf.Max(0f, s - run1 - arc);
                    tu = Mathf.Sin(t); tv = Mathf.Cos(t);
                    u = r - r * Mathf.Cos(t) + q * tu; v = zb + r * Mathf.Sin(t) + q * tv;
                }
                var p = new Vector3(x1 + sgn * u, y, v); var tg = new Vector3(sgn * tu, 0f, tv);
                if (keyZ != null && keyZ.Length > 0 && zB < tightFrom)
                {
                    var q0 = KeyLink(0, i, n, zB, out var d0);
                    if (zB > keyZ[0] || keyZ.Length < 2)
                    {
                        float k01 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(tightFrom, keyZ[0], zB));
                        p = Vector3.Lerp(p, q0, k01); tg = Vector3.Slerp(tg.normalized, d0, k01);
                    }
                    else
                    {
                        var q1 = KeyLink(1, i, n, zB, out var d1); float k01 = Mathf.InverseLerp(keyZ[0], keyZ[1], zB);
                        p = Vector3.Lerp(q0, q1, k01); tg = Vector3.Slerp(d0, d1, k01);
                    }
                }
                if (homeP != null && homeP.Length == n + 1 && zB > homeTo)
                {
                    float kh = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(homeTo, homeZ, zB)), dzh = zB - homeZ;
                    Vector2 H(int j) { float wj = j / (float)n; var qh = homeP[j]; qh.y += dzh * wj * wj; return qh; }
                    var ha = H(i); var hb = H(i + 1);
                    p = Vector3.Lerp(p, new Vector3((ha.x + hb.x) * 0.5f, y, (ha.y + hb.y) * 0.5f), kh); tg = Vector3.Slerp(tg.normalized, new Vector3(hb.x - ha.x, 0f, hb.y - ha.y).normalized, kh);
                }
                var c = transform.GetChild(i);
                bool on = s <= run1 + arc + run2 + pitch * 0.5f || (keyZ != null && keyZ.Length > 0 && zB < tightFrom);
                if (c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
                c.localPosition = p;
                c.localRotation = Quaternion.LookRotation(flip ? -tg : tg, Vector3.up);
            }
        }
    }
}
