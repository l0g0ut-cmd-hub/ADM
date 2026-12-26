#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Adm.EditorTools
{
    /// <summary>
    /// Ingenico iCT220 185×82×63 мм: форма, стекло, экран и клавиши по видео заказчика 26.12 (меню «Настройки») и фото ЗИП T-06037 с линейкой.
    /// Координаты корпуса, мм: x вправо от середины, s от переднего края к задней стенке, y вверх от стола.
    /// </summary>
    public static partial class AdmV5Builder
    {
        static readonly float[] IcS = { 0, 2, 6, 12, 30, 60, 80, 92, 107, 128, 148, 158, 168, 174, 180, 184, 185 };
        static readonly float[] IcH = { 19, 23, 26.6f, 29.2f, 34.8f, 44.2f, 50.3f, 53.4f, 56.2f, 59.6f, 62.2f, 62.6f, 60.6f, 56.6f, 49f, 40f, 35f };
        static readonly float[] IbS = { 0, 3, 8, 16, 26, 45, 80, 110, 130, 144, 152, 160, 172, 180, 185 };
        static readonly float[] IbH = { 8, 3.6f, 0.9f, 0, 1.2f, 7, 13, 15, 12.5f, 6, 1.6f, 0, 0.8f, 5, 14 };
        static readonly float[] IwS = { 0, 3, 10, 50, 90, 150, 174, 182, 185 };
        static readonly float[] IwH = { 33, 35.6f, 37.4f, 39f, 40f, 40.2f, 39.4f, 37f, 34.5f };

        /// <summary>Гладкая кривая без выбросов через опорные точки (Фрич — Карлсон).</summary>
        static float Mono(float[] x, float[] y, float t)
        {
            int n = x.Length; if (t <= x[0]) return y[0]; if (t >= x[n - 1]) return y[n - 1];
            int k = 0; while (t > x[k + 1]) k++;
            float D(int i) => (y[i + 1] - y[i]) / (x[i + 1] - x[i]);
            float M(int i) { if (i == 0) return D(0); if (i == n - 1) return D(n - 2); float a = D(i - 1), b = D(i); if (a * b <= 0) return 0; float h0 = x[i] - x[i - 1], h1 = x[i + 1] - x[i], w1 = 2 * h1 + h0, w2 = h1 + 2 * h0; return (w1 + w2) / (w1 / a + w2 / b); }
            float h = x[k + 1] - x[k], u = (t - x[k]) / h, u2 = u * u, u3 = u2 * u;
            return (2 * u3 - 3 * u2 + 1) * y[k] + (u3 - 2 * u2 + u) * h * M(k) + (3 * u2 - 2 * u3) * y[k + 1] + (u3 - u2) * h * M(k + 1);
        }
        static float IH(float s) => Mono(IcS, IcH, s);
        static float IB(float s) => Mono(IbS, IbH, s);
        static float IW(float s) => Mono(IwS, IwH, s);
        static float IR(float s) => Mathf.Min(5.6f, (IH(s) - IB(s)) * 0.42f);
        /// <summary>Верхняя поверхность: плоская с лёгкой выпуклостью, к бокам скруглена.</summary>
        static float ITop(float x, float s)
        {
            float w = IW(s), r = IR(s), ax = Mathf.Abs(x), h = IH(s) + 0.5f * (1 - (x / w) * (x / w)); if (ax <= w - r) return h;
            float d = Mathf.Min(ax - (w - r), r); return h - (r - Mathf.Sqrt(Mathf.Max(0, r * r - d * d)));
        }
        /// <summary>Дно ниши под нижней крышкой: площадка наклейки, полка, отсек SIM; 0 — ниши нет.</summary>
        static float BayY(float s) => s > TcA && s < TcB ? (s < BulgeS ? PortY + 0.6f : 21f) : s < 7f || s > 71f ? IB(s) : s < 44f ? 4.6f + (s - 7f) * 0.19f : s < 49.5f ? IB(s) + 2.6f : IB(s) + 7.4f;
        static Vector3 IP(float x, float y, float s) => new Vector3(x, y, s - 92.5f) * 0.001f;

        /// <summary>Сетка вершин [ряд, столбец] лицевой стороной к out0 (направление от поверхности в вершине 0).</summary>
        static Mesh IcGrid(string key, Vector3[,] p, Vector2[,] uv, bool ring, Vector3 refIn, bool caps = false)
        {
            int R = p.GetLength(0), C = p.GetLength(1); var v = new List<Vector3>(); var t = new List<int>(); var u = new List<Vector2>();
            for (int i = 0; i < R; i++) for (int j = 0; j < C; j++) { v.Add(p[i, j]); u.Add(uv != null ? uv[i, j] : new Vector2(p[i, j].x * 20f, p[i, j].z * 20f)); }
            int cc = ring ? C : C - 1;
            for (int i = 0; i < R - 1; i++) for (int j = 0; j < cc; j++) { int a = i * C + j, b = i * C + (j + 1) % C, c = a + C, d = b + C; t.Add(a); t.Add(b); t.Add(c); t.Add(b); t.Add(d); t.Add(c); }
            if (caps)
                foreach (int i in new[] { 0, R - 1 })
                {
                    int s0 = v.Count; var m = Vector3.zero; for (int j = 0; j < C; j++) { v.Add(p[i, j]); u.Add(Vector2.zero); m += p[i, j]; } v.Add(m / C); u.Add(Vector2.zero);
                    for (int j = 0; j < C; j++) { int a = s0 + j, b = s0 + (j + 1) % C; if (i == 0) { t.Add(b); t.Add(a); t.Add(s0 + C); } else { t.Add(a); t.Add(b); t.Add(s0 + C); } }
                }
            // сторона: объём (или нормаль к опорной точке) должен получиться наружу
            float sum = 0; for (int k = 0; k < t.Count; k += 3) { var n = Vector3.Cross(v[t[k + 1]] - v[t[k]], v[t[k + 2]] - v[t[k]]); sum += Vector3.Dot(n, (v[t[k]] + v[t[k + 1]] + v[t[k + 2]]) / 3f - refIn); }
            if (sum < 0) for (int k = 0; k < t.Count; k += 3) { int q = t[k + 1]; t[k + 1] = t[k + 2]; t[k + 2] = q; }
            var me = new Mesh(); me.SetVertices(v); me.SetUVs(0, u); me.SetTriangles(t, 0); me.RecalculateNormals(); return AdmMeshKit.Save(key, me);
        }

        /// <summary>Накладка по верхней поверхности: x −X…X, s от lo(x) до hi, подъём dy; края опущены вниз, чтобы не было щели сбоку.</summary>
        static Mesh IcPatch(string key, float X, Func<float, float> lo, float hi, float dy, int nx, int ns, Rect uvr, float skirt = 0.5f)
        {
            var p = new Vector3[ns + 3, nx + 3]; var uv = new Vector2[ns + 3, nx + 3];
            for (int i = 0; i < ns + 3; i++)
                for (int j = 0; j < nx + 3; j++)
                {
                    float x = Mathf.Lerp(-X, X, Mathf.Clamp01((j - 1f) / nx)), s = Mathf.Lerp(lo(x), hi, Mathf.Clamp01((i - 1f) / ns)); bool e = i == 0 || j == 0 || i == ns + 2 || j == nx + 2;
                    p[i, j] = IP(x, ITop(x, s) + (e ? dy - skirt : dy), s); uv[i, j] = new Vector2((x - uvr.xMin) / uvr.width, (s - uvr.yMin) / uvr.height);
                }
            return IcGrid(key, p, uv, false, new Vector3(0, -10, 0));
        }

        static Vector2[] RoundPoly(Vector2[] p, float[] r, int seg = 5)
        {
            var o = new List<Vector2>(); int n = p.Length;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = p[(i + n - 1) % n], b = p[i], c = p[(i + 1) % n], u = (a - b).normalized, v = (c - b).normalized; float ang = Mathf.Acos(Mathf.Clamp(Vector2.Dot(u, v), -1, 1)), q = r[i % r.Length] / Mathf.Tan(ang / 2f);
                q = Mathf.Min(q, 0.49f * Mathf.Min((a - b).magnitude, (c - b).magnitude)); float rr = q * Mathf.Tan(ang / 2f); var m = b + (u + v).normalized * (rr / Mathf.Sin(ang / 2f)); Vector2 s0 = b + u * q - m, s1 = b + v * q - m;
                float A0 = Mathf.Atan2(s0.y, s0.x), dA = Mathf.DeltaAngle(A0 * Mathf.Rad2Deg, Mathf.Atan2(s1.y, s1.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                for (int k = 0; k <= seg; k++) { float th = A0 + dA * k / seg; o.Add(m + new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * rr); }
            }
            return o.ToArray();
        }
        static Vector2[] RRect(float w, float h, float r) => RoundPoly(new[] { new Vector2(-w / 2, -h / 2), new Vector2(w / 2, -h / 2), new Vector2(w / 2, h / 2), new Vector2(-w / 2, h / 2) }, new[] { r });

        /// <summary>Клавиша: выпуклый контур (мм, x–z) от y0 до y1 с фаской bev сверху; uv — по контуру через map.</summary>
        static Mesh Slab(string key, Vector2[] c, float y0, float y1, float bev, Func<Vector2, Vector2> map = null)
        {
            var had = AdmMeshKit.Get(key); if (had != null) return had;
            int n = c.Length; var ctr = Vector2.zero; foreach (var q in c) ctr += q; ctr /= n;
            Vector2 In(Vector2 q) { var d = q - ctr; return ctr + d * (1f - bev / Mathf.Max(d.magnitude, 0.01f)); }
            var v = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>(); Vector2 U(Vector2 q) => map != null ? map(q) : q * 0.05f; Vector3 V(Vector2 q, float y) => new Vector3(q.x, y, q.y) * 0.001f;
            void Ring(Vector2[] a, float ya, Vector2[] b, float yb)
            {
                int s = v.Count; for (int i = 0; i < n; i++) { v.Add(V(a[i], ya)); u.Add(U(a[i])); v.Add(V(b[i], yb)); u.Add(U(b[i])); }
                for (int i = 0; i < n; i++) { int p = s + 2 * i, q = s + 2 * ((i + 1) % n); t.Add(p); t.Add(p + 1); t.Add(q); t.Add(q); t.Add(p + 1); t.Add(q + 1); }
            }
            var inn = Array.ConvertAll(c, In); Ring(c, y0, c, y1 - bev * 0.7f); if (bev > 0) Ring(c, y1 - bev * 0.7f, inn, y1);
            int s2 = v.Count; foreach (var q in inn) { v.Add(V(q, y1)); u.Add(U(q)); } v.Add(V(ctr, y1)); u.Add(U(ctr)); for (int i = 0; i < n; i++) { t.Add(s2 + i); t.Add(s2 + n); t.Add(s2 + (i + 1) % n); }
            for (int k = 0; k < t.Count; k += 3) { var nn = Vector3.Cross(v[t[k + 1]] - v[t[k]], v[t[k + 2]] - v[t[k]]); var m = (v[t[k]] + v[t[k + 1]] + v[t[k + 2]]) / 3f - V(ctr, y0 - 1f); if (Vector3.Dot(nn, m) < 0) { int q = t[k + 1]; t[k + 1] = t[k + 2]; t[k + 2] = q; } }
            var me = new Mesh(); me.SetVertices(v); me.SetUVs(0, u); me.SetTriangles(t, 0); me.RecalculateNormals(); return AdmMeshKit.Save(key, me);
        }

        static void BuildIct220(Transform tt)
        {
            var no = Quaternion.identity; var o = Vector3.zero;
            // корпус
            var ss = new List<float> { 0, 0.6f, 1.4f, 2.6f, 4, 6, 8, 10, 12.5f, 15, 18 }; for (float s = 22; s <= 168; s += 4) ss.Add(s); ss.AddRange(new[] { 6.99f, 7.01f, 43.99f, 44.01f, 49.49f, 49.51f, 70.99f, 71.01f, TcA - 0.01f, TcA + 0.01f, BulgeS - 0.02f, BulgeS + 0.02f, TcB - 0.01f, TcB + 0.01f }); ss.AddRange(new[] { 170f, 172, 174, 176, 178, 180, 181.5f, 183, 184, 184.6f, 185 });
            ss.Sort(); var ring = new List<Vector3[]>();
            foreach (var s in ss)
            {
                float h = IH(s), b = IB(s), w = IW(s), r = IR(s), wl = w - 2.4f, rl = Mathf.Min(4f, (h - b) * 0.3f), bx = Mathf.Min(s > 90f ? TcW : 29.5f, wl - rl - 0.06f); var q = new List<Vector2> { new Vector2(0, BayY(s)), new Vector2(bx, BayY(s)), new Vector2(bx + 0.02f, b), new Vector2(wl - rl, b) };
                for (int k = 1; k <= 5; k++) { float a = (-90f + 18f * k) * Mathf.Deg2Rad; q.Add(new Vector2(wl - rl + Mathf.Cos(a) * rl, b + rl + Mathf.Sin(a) * rl)); }
                for (int k = 1; k <= 3; k++) { float f = k / 4f; q.Add(new Vector2(Mathf.Lerp(wl, w, Mathf.Sin(f * Mathf.PI / 2f)), Mathf.Lerp(b + rl, h - r, f))); }
                for (int k = 0; k <= 9; k++) { float a = 10f * k * Mathf.Deg2Rad, x = w - r + Mathf.Cos(a) * r; q.Add(new Vector2(x, ITop(x, s))); }
                for (int k = 1; k <= 8; k++) { float x = (w - r) * (1 - k / 8f); q.Add(new Vector2(x, ITop(x, s))); }
                int m = q.Count; for (int k = m - 2; k > 0; k--) q.Add(new Vector2(-q[k].x, q[k].y));
                ring.Add(q.ConvertAll(z => IP(z.x, z.y, s)).ToArray());
            }
            var P = new Vector3[ring.Count, ring[0].Length]; for (int i = 0; i < ring.Count; i++) for (int j = 0; j < ring[0].Length; j++) P[i, j] = ring[i][j];
            MeshObj(tt, "Body", IcGrid("ict_body", P, null, true, IP(0, 26, 92), true), o, no, "IctBody", false);
            // дуга нижнего края стекла со скруглёнными углами
            float Lo(float x) { float ax = Mathf.Abs(x), y = 82.9f + 2.4f * (x / 30f) * (x / 30f); if (ax > 29.6f) { float d = Mathf.Min(ax - 29.6f, 5.79f); y += 5.8f - Mathf.Sqrt(5.8f * 5.8f - d * d); } return y; }
            var g = MeshObj(tt, "Glass", IcPatch("ict_glass", 35.4f, Lo, 168.2f, 0.25f, 48, 44, Rect.MinMaxRect(-36f, 82f, 36f, 168.5f)), o, no, "IctBody", false); g.GetComponent<Renderer>().sharedMaterial = TexMat("T_IctGlass", false, 0.90f);
            // крышка принтера: чёрный глянец; перед ней щель и прозрачная отрывная кромка
            MeshObj(tt, "PaperLid", IcPatch("ict_lid", 35.4f, x => 170.6f, 184.3f, 0.25f, 40, 14, new Rect(-36, 168, 72, 18)), o, no, "IctGloss", false);
            MeshObj(tt, "PaperSlot", IcPatch("ict_slot", 34f, x => 169.0f, 170.7f, 0.06f, 30, 2, new Rect(-36, 168, 72, 18), 0.3f), o, no, "Rubber", false);
            MeshObj(tt, "TearBar", IcPatch("ict_tear", 33.6f, x => 168.35f, 169.05f, 0.75f, 30, 2, new Rect(-36, 168, 72, 18), 0.8f), o, no, "IctTear", false);
            // экран: подсвеченная область 64,4×38,8 мм (видео), точки 16 знаков × 4 строки
            var lcd = MeshObj(tt, "TermLcd", IcPatch("ict_lcd", 32.2f, x => 108.4f, 147.2f, 0.36f, 24, 14, new Rect(-32.2f, 108.4f, 64.4f, 38.8f), 0.12f), o, no, "IctBody", false);
            lcd.GetComponent<Renderer>().sharedMaterial = TexMat("T_IctLcd", false, 0.86f);
            // считыватель магнитной полосы вдоль правого борта: наружная стенка и дно прорези
            Vector3[,] Rail(float x0, float x1, float top, float bot)
            {
                const int N = 44; var p = new Vector3[N, 8];
                for (int i = 0; i < N; i++)
                {
                    float s = Mathf.Lerp(21f, 166f, i / (N - 1f)), e = Mathf.Clamp01(Mathf.Min(s - 21f, 166f - s) / 9f); e = Mathf.Sqrt(1 - (1 - e) * (1 - e)); float w = IW(s), a = w - 2f + (x0 + 2f) * e, b = w - 1.6f + (x1 + 1.6f) * e, h = IH(s), t = h - top - 4f * (1 - e), q = Mathf.Max(IB(s) + 1f, h - bot), c = Mathf.Min(0.9f, (b - a) * 0.4f);
                    var z = new[] { new Vector2(a + c, q), new Vector2(b - c, q), new Vector2(b, q + c), new Vector2(b, t - c), new Vector2(b - c, t), new Vector2(a + c, t), new Vector2(a, t - c), new Vector2(a, q + c) }; for (int j = 0; j < 8; j++) p[i, j] = IP(z[j].x, z[j].y, s);
                }
                return p;
            }
            MeshObj(tt, "SwipeWall", IcGrid("ict_rail", Rail(1.5f, 4.4f, 7f, 25f), null, true, IP(42, 34, 92), true), o, no, "IctBody", false);
            MeshObj(tt, "SwipeFloor", IcGrid("ict_railf", Rail(-1f, 2.2f, 17f, 24.6f), null, true, IP(40, 30, 92), true), o, no, "Rubber", false);
            // щель для чиповой карты в переднем торце
            Box(tt, "ChipSlot", IP(0, 13.2f, 1.0f), new Vector3(0.0585f, 0.0026f, 0.0030f), "Rubber", false, 0.0006f); Box(tt, "ChipLip", IP(0, 11.2f, 0.6f), new Vector3(0.0600f, 0.0012f, 0.0030f), "IctGloss", false, 0.0005f);

            // --- под нижней крышкой (фото заказчика 26.12): наклейка с серийным номером, выше полка microSD/GPRS и отсек SIM-карт
            Box(tt, "BayScrewL", IP(32.4f, IB(27f) + 0.2f, 27f), new Vector3(0.0036f, 0.0012f, 0.0036f), "Zinc", false, 0.0004f); Box(tt, "BayScrewR", IP(-32.4f, IB(27f) + 0.2f, 27f), new Vector3(0.0036f, 0.0012f, 0.0036f), "Zinc", false, 0.0004f);
            {
                var lb = Decal(tt, "SnLabel", IP(4.8f, BayY(25.4f) - 0.25f, 25.4f), new Vector2(0.0430f, 0.0350f), "T_IctLabel", Quaternion.LookRotation(new Vector3(0, 1f, -(BayY(40f) - BayY(10f)) / 30f), new Vector3(0, (BayY(40f) - BayY(10f)) / 30f, 1f))); lb.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Box(tt, "SimLatch", IP(-16f, BayY(66f) - 2.2f, 66.6f), new Vector3(0.0220f, 0.0036f, 0.0044f), "TermGrey", false, 0.0005f); Box(tt, "SimSquare", IP(1.8f, BayY(58f) - 0.5f, 58f), new Vector3(0.0062f, 0.0012f, 0.0064f), "IctBody", false, 0.0006f); Box(tt, "Warranty", IP(10.4f, BayY(56f) - 0.2f, 56f), new Vector3(0.0068f, 0.0003f, 0.0098f), "PcbBlack", false, 0.0006f);
                for (int i = 0; i < 3; i++) { Box(tt, "SimPin", IP(16.4f, BayY(57f) - 0.8f, 54.6f + i * 2.5f), new Vector3(0.0022f, 0.0014f, 0.0013f), "Brass", false, 0.0003f); Box(tt, "SimPin", IP(-12.4f, BayY(60f) - 0.8f, 57.2f + i * 2.5f), new Vector3(0.0022f, 0.0014f, 0.0013f), "Brass", false, 0.0003f); }
                Cyl(tt, "SimScrew", IP(-10.2f, BayY(53f) - 0.7f, 53f), new Vector3(0.0038f, 0.0007f, 0.0038f), "Zinc");
                // глянцевая панель над отсеком и сама крышка заподлицо с дном
                Mesh Low(string key, float X, float s0, float s1, float dy, int nx, int ns) { var q = new Vector3[ns + 1, nx + 1]; for (int i = 0; i <= ns; i++) for (int j = 0; j <= nx; j++) { float s = Mathf.Lerp(s0, s1, i / (float)ns); q[i, j] = IP(Mathf.Lerp(-X, X, j / (float)nx), IB(s) + dy, s); } return IcGrid(key, q, null, false, IP(0, 60f, (s0 + s1) / 2f)); }
                MeshObj(tt, "UnderPanel", Low("ict_under", 33f, 72.6f, 103f, -0.15f, 4, 24), o, no, "IctGloss", false);
                var cv = Group(tt, "ict_backcover"); MeshObj(cv, "Out", Low("ict_cover", 29.3f, 7.2f, 70.8f, 0.05f, 4, 40), o, no, "IctBody", false);
                var ci = new Vector3[41, 5]; for (int i = 0; i <= 40; i++) for (int j = 0; j <= 4; j++) { float s = Mathf.Lerp(7.2f, 70.8f, i / 40f); ci[i, j] = IP(Mathf.Lerp(-29.3f, 29.3f, j / 4f), IB(s) + 1.3f, s); } MeshObj(cv, "In", IcGrid("ict_cover_in", ci, null, false, IP(0, -60f, 39f)), o, no, "IctBody", false);
                foreach (float sx in new[] { -1f, 1f }) { var ce = new Vector3[41, 2]; for (int i = 0; i <= 40; i++) { float s = Mathf.Lerp(7.2f, 70.8f, i / 40f); ce[i, 0] = IP(sx * 29.3f, IB(s) + 0.05f, s); ce[i, 1] = IP(sx * 29.3f, IB(s) + 1.3f, s); } MeshObj(cv, "Edge", IcGrid(sx < 0 ? "ict_cover_el" : "ict_cover_er", ce, null, false, IP(0, 5f, 39f)), o, no, "IctBody", false); }
                foreach (float s in new[] { 7.2f, 70.8f }) Box(cv, "End", IP(0, IB(s) + 0.68f, s), new Vector3(0.0586f, 0.00125f, 0.0004f), "IctBody", false, 0f);
            }

            BuildIctPorts(tt);

            // клавиши
            Transform Key(string name, float x, float s, float ang)
            {
                var k = new GameObject("TKey_" + name).transform; k.SetParent(tt, false); k.localPosition = IP(x, ITop(x, s), s);
                var up = new Vector3(0, 1f, -(ITop(0, s + 3) - ITop(0, s - 3)) / 6f).normalized; k.localRotation = Quaternion.LookRotation(Vector3.Cross(Vector3.right, up), up) * Quaternion.Euler(0, ang, 0); return k;
            }
            string[] nm = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "F", "0", "dot", "R", "Y", "G" }; float[] rows = { 73f, 59f, 45f, 31f, 16.4f }, tilt = { 4.2f, 3.8f, 3.4f, 3f, 2.4f };
            for (int i = 0; i < 15; i++)
            {
                int r = i / 3, c = i % 3 - 1; bool col = r == 4; float w = col ? 17.2f : 18f, h = col ? 11.2f : 10.4f; var k = Key(nm[i], c * (col ? 22.2f : 23f), rows[r] - (c == 0 ? 1.0f : 0f), -c * tilt[r]); int cell = i;
                MeshObj(k, "Glow", Slab(col ? "ict_keyc" : "ict_key", RRect(w, h, 2.3f), -1.0f, 1.9f, 0.45f), o, no, col ? "IctGlowC" : "IctGlow", false);
                Vector2 Uv(Vector2 q) => new Vector2((cell % 4 + 0.5f + q.x / 18f) / 4f, 1f - (cell / 4 + 0.5f - q.y / 10.4f) / 6f);
                var cap = MeshObj(k, "Cap", Slab("ict_cap" + i, RRect(w - (col ? 0.9f : 1.9f), h - (col ? 0.9f : 1.9f), 1.7f), 1.5f, 2.15f, 0.25f, Uv), o, no, "IctBody", false); cap.GetComponent<Renderer>().sharedMaterial = TexMat("T_IctKeys", false, 0.45f);
            }
            // F1, F2/F3 одной клавишей, F4 — серебристые на стекле
            void Soft(string name, float x, float s, Vector2[] p, float[] rr, params (Vector2[] c, bool dark)[] marks)
            {
                var k = Key(name, x, s, 0); for (int i = 0; i < p.Length; i++) p[i] -= new Vector2(x, s); MeshObj(k, "Glow", Slab("ict_soft_" + name, RoundPoly(p, rr), -0.6f, 1.5f, 0.45f), o, no, "IctSilver", false); int n = 0;
                foreach (var m in marks) { for (int i = 0; i < m.c.Length; i++) m.c[i] -= new Vector2(x, s); MeshObj(k, "Mark", Slab("ict_mark_" + name + n++, m.c, 1.2f, m.dark ? 1.56f : 1.53f, 0f), o, no, m.dark ? "IctMark" : "IctSilverLt", false); }
            }
            Vector2 V(float x, float s) => new Vector2(x, s); Vector2[] Bar(float x, float s) => new[] { V(x - 3.5f, s - 0.45f), V(x + 3.5f, s - 0.45f), V(x + 3.5f, s + 0.45f), V(x - 3.5f, s + 0.45f) };
            Soft("f1", -25f, 91.3f, new[] { V(-31.6f, 87.6f), V(-17f, 86.6f), V(-21f, 95.8f), V(-31.8f, 95.8f) }, new[] { 2.2f, 0.7f, 2.6f, 1.6f }, (Bar(-25.7f, 91.6f), true));
            Soft("f23", 0.4f, 91f, new[] { V(-12.0f, 86.0f), V(16.8f, 86.4f), V(13.4f, 96.0f), V(-16.4f, 95.9f) }, new[] { 2.4f, 0.7f, 2.6f, 0.8f }, (new[] { V(-3.2f, 86.8f), V(0.2f, 86.8f), V(5.8f, 95.3f), V(2.4f, 95.3f) }, false),
                (new[] { V(-8.0f, 87.9f), V(-5.6f, 90.9f), V(-10.4f, 90.9f) }, true), (new[] { V(6.4f, 91.0f), V(11.0f, 91.0f), V(8.7f, 94.2f) }, true));
            Soft("f4", 25f, 91.5f, new[] { V(20.8f, 87.4f), V(31.8f, 88.2f), V(32.2f, 96.2f), V(17.4f, 96.0f) }, new[] { 2.4f, 2.6f, 1.6f, 0.8f }, (Bar(25.7f, 92.2f), true));
            var scr = tt.gameObject.AddComponent<TerminalScreen>(); scr.lcd = lcd.GetComponent<Renderer>();
        }
    }
}
#endif
