#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Adm.EditorTools
{
    /// <summary>
    /// iCT220 с тыльной стороны под верхней крышкой и конец меджикбокса — по фото заказчика 26.12: порты, канавки и паз под резиновый блок,
    /// сам блок с гребёнкой и четыре вывода: телефонный, 8V, Ethernet, COM (mini-USB). Система координат — как у корпуса терминала (AdmIct220.cs).
    /// </summary>
    public static partial class AdmV5Builder
    {
        const float TcA = 94.6f, TcB = 179f, TcW = 32f, PortY = 26f, BulgeS = 139f;      // проём под верхней крышкой и дно с портами

        const float ComX0 = -30.4f, ComX1 = -20.0f, ComS0 = 119.0f, ComS1 = 127.2f;

        static float Smooth01(float a, float b, float x) { if (a > b) return 1f - Smooth01(b, a, x); float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

        /// <summary>Высота поверхности под верхней крышкой: площадка портов, вал с пазом слева и тремя канавками справа.</summary>
        static float TopBay(float x, float s)
        {
            if (s < BulgeS) return x > ComX0 && x < ComX1 && s > ComS0 && s < ComS1 ? PortY + 3.4f : PortY;   // окно COM: в глубине плата
            float r = 24f, y = 4f + r - Mathf.Sqrt(Mathf.Max(0, r * r - (s - 159f) * (s - 159f)));
            foreach (float gx in new[] { -10.0f, -17.6f, -25.2f })
            {
                float d = Mathf.Abs(x - gx); if (d < 2.9f) y += Mathf.Sqrt(2.9f * 2.9f - d * d) * 1.05f * Smooth01(143f, 149f, s) * (1 - Smooth01(169f, 176f, s));
            }
            // паз под блок: у задней стенки уже, к портам расширяется (фото)
            float f = Smooth01(164f, 146f, s); if (x > Mathf.Lerp(-2.6f, -6.6f, f) && x < Mathf.Lerp(22.4f, 25.6f, f) && s > 140.2f && s < 178.4f) y = Mathf.Max(y, 12.6f);
            return y;
        }

        static void BuildIctPorts(Transform tt)
        {
            var id = Quaternion.identity; var o = Vector3.zero; var up = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            // дно проёма
            var sx = new List<float>(); for (float x = -TcW; x <= TcW + 0.01f; x += 0.8f) sx.Add(x); sx.AddRange(new[] { -6.21f, -6.19f, 24.79f, 24.81f, ComX0 - 0.01f, ComX0 + 0.01f, ComX1 - 0.01f, ComX1 + 0.01f }); sx.Sort();
            var ss = new List<float>(); for (float s = TcA; s <= TcB; s += 1.1f) ss.Add(s); ss.AddRange(new[] { TcB, BulgeS - 0.01f, BulgeS + 0.01f, 140.19f, 140.21f, 178.39f, 178.41f, ComS0 - 0.01f, ComS0 + 0.01f, ComS1 - 0.01f, ComS1 + 0.01f }); ss.Sort();
            var p = new Vector3[ss.Count, sx.Count]; for (int i = 0; i < ss.Count; i++) for (int j = 0; j < sx.Count; j++) p[i, j] = IP(sx[j], TopBay(sx[j], ss[i]), ss[i]);
            MeshObj(tt, "TopBay", IcGrid("ict_topbay", p, null, false, IP(0, 70f, 137f)), o, id, "IctBody", false);
            // коробочка на дне: h мм над дном к зрителю
            GameObject B(string n, float x, float s, float w, float l, float h, string m, float y0 = PortY, float e = 0f) => Box(tt, n, IP(x, y0 - h / 2f, s), new Vector3(w, h, l) * 0.001f, m, false, e * 0.001f);
            void Rj(float x, float s)
            {
                B("RjFrame", x, s, 11.8f, 13.6f, 0.7f, "PlasticBlack", PortY, 0.3f); B("RjHole", x, s + 1.2f, 9.9f, 7.2f, 0.75f, "Void"); B("RjHole", x, s - 3.4f, 6.4f, 2.6f, 0.75f, "Void"); B("RjHole", x, s - 5.2f, 3.6f, 1.4f, 0.75f, "Void");
                for (int k = 0; k < 6; k++) B("RjPin", x + (k - 2.5f) * 1.02f, s + 3.0f, 0.35f, 3.2f, 0.85f, "Brass");
            }
            Rj(23.6f, 107.4f); Rj(-25.6f, 107.8f);
            // 8V: срезанный с боков стакан, внутри центральный штырь
            Cyl(tt, "DcCup", IP(12.4f, PortY - 0.6f, 109f), new Vector3(0.0128f, 0.0006f, 0.0128f), "PlasticBlack"); Cyl(tt, "DcHole", IP(12.4f, PortY - 0.75f, 109f), new Vector3(0.0066f, 0.0005f, 0.0066f), "Zinc"); Cyl(tt, "DcHole2", IP(12.4f, PortY - 0.80f, 109f), new Vector3(0.0056f, 0.0005f, 0.0056f), "Void"); Cyl(tt, "DcPin", IP(12.4f, PortY - 0.9f, 109f), new Vector3(0.0019f, 0.0006f, 0.0019f), "Zinc");
            // USB SLAVE (B), USB HOST (A), COM (mini-USB на зелёной плате), COM 2 под заглушкой
            B("UsbB", -4.4f, 110f, 10.8f, 11.6f, 0.8f, "Zinc", PortY, 0.2f); B("UsbB1", -4.4f, 110f, 8.2f, 8.4f, 0.85f, "Void"); B("UsbB2", -4.4f, 110f, 3.0f, 5.4f, 0.95f, "PlasticBlack");
            B("UsbA", -16.0f, 107.8f, 6.8f, 14f, 0.8f, "Zinc", PortY, 0.2f); B("UsbA1", -16.0f, 107.8f, 5.2f, 12.2f, 0.85f, "Void"); B("UsbA2", -15.4f, 107.8f, 2.4f, 11.4f, 0.95f, "White");
float cy = PortY + 3.4f; B("ComPcb", -25.2f, 123.1f, 10.2f, 8.0f, 0.5f, "PcbGreen", cy); for (int k = 0; k < 6; k++) B("ComPad", -22.6f - k * 1.0f, 126.0f, 0.5f, 0.9f, 0.6f, "Zinc", cy);
            B("ComUsb", -25.2f, 122.0f, 7.9f, 4.0f, 3.2f, "Zinc", cy, 0.3f); B("ComUsb1", -25.2f, 122.0f, 6.9f, 3.0f, 3.25f, "Void", cy); B("ComUsb2", -25.2f, 122.2f, 5.0f, 0.8f, 3.3f, "PlasticBlack", cy);
            B("Com2", 1.4f, 100.2f, 12.6f, 5.4f, 0.5f, "Rubber", PortY, 0.2f); B("Com2Lid", 1.4f, 100.0f, 10.4f, 3.8f, 0.9f, "IctBody", PortY, 0.3f);
            // чёрный глянцевый валик над портами
            B("Roller", -2f, 129f, 29.6f, 13.4f, 6.5f, "IctGloss", PortY, 3.2f);
            MeshObj(tt, "Slider", Slab("ict_slider", RRect(7.6f, 15.5f, 3.7f), -0.45f, 0.45f, 0.4f), IP(20.6f, PortY, 127.6f), Quaternion.Euler(0, 0, 180f), "IctBody", false);   // заслонка над телефонным портом
            // защёлки крышки и белые язычки в канавках и окнах вала
            foreach (float x in new[] { 19.4f, 1f, -18f }) B("Hook", x, 96.4f, 3.0f, 2.2f, 1.6f, "Void");
            foreach (float gx in new[] { -10.0f, -17.6f, -25.2f }) B("Tab", gx, 158.4f, 4.8f, 3.4f, 1.0f, "White", TopBay(gx, 158.4f) + 0.6f, 0.4f);
            foreach (var q in new[] { new Vector2(27.6f, 169f), new Vector2(-29.2f, 169f) }) B("Win", q.x, q.y, 4.4f, 4.8f, 0.8f, "White", TopBay(q.x, q.y) + 0.3f, 0.2f);
            var lb = Decal(tt, "PortNames", IP(0, PortY - 0.12f, 112f), new Vector2(0.0640f, 0.0340f), "T_IctPorts", up, true); lb.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // --- верхняя крышка: снаружи продолжает корпус
            var cv = Group(tt, "ict_topcover"); const int nc = 60; float A = TcA + 0.2f, Z = TcB - 0.1f, X = TcW - 0.2f; float S(int i) => Mathf.Lerp(A, Z, i / (float)nc);
            Vector3[,] G(float dy) { var q = new Vector3[nc + 1, 9]; for (int i = 0; i <= nc; i++) for (int j = 0; j <= 8; j++) q[i, j] = IP(Mathf.Lerp(-X, X, j / 8f), IB(S(i)) + dy, S(i)); return q; }
            MeshObj(cv, "Out", IcGrid("ict_tcover", G(0.05f), null, false, IP(0, 60f, 137f)), o, id, "IctBody", false); MeshObj(cv, "In", IcGrid("ict_tcover_in", G(1.4f), null, false, IP(0, -60f, 137f)), o, id, "IctBody", false);
            foreach (float k in new[] { -1f, 1f }) { var e = new Vector3[nc + 1, 2]; for (int i = 0; i <= nc; i++) { e[i, 0] = IP(k * X, IB(S(i)) + 0.05f, S(i)); e[i, 1] = IP(k * X, IB(S(i)) + 1.4f, S(i)); } MeshObj(cv, "Edge", IcGrid(k < 0 ? "ict_tcover_el" : "ict_tcover_er", e, null, false, IP(0, 5f, 137f)), o, id, "IctBody", false); }
            foreach (float s in new[] { A, Z }) Box(cv, "End", IP(0, IB(s) + 0.72f, s), new Vector3(2f * X, 1.35f, 0.4f) * 0.001f, "IctBody", false, 0f);
// у края со стороны середины терминала две прорези под ногти, на валу две круглые серые ножки
            foreach (float k in new[] { -1f, 1f })
            {
                var sl = Group(cv, "Slot"); sl.localPosition = IP(k * 18.5f, IB(98.4f) - 0.02f, 98.4f); sl.localRotation = Quaternion.Euler(0, 0, 180f);
                MeshObj(sl, "Rim", Slab("ict_slot_rim", RRect(14.6f, 4.6f, 2.2f), -0.2f, 0.45f, 0.35f), o, id, "IctBody", false); MeshObj(sl, "Hole", Slab("ict_slot_hole", RRect(12.4f, 2.6f, 1.25f), -0.2f, 0.50f, 0f), o, id, "Void", false);
                Cyl(cv, "Pad", IP(k * 26.0f, IB(160f) - 0.35f, 160f), new Vector3(0.0082f, 0.0008f, 0.0082f), "TermGrey");
            }
            if (Film) BuildMboxTail(tt);
        }

        /// <summary>Конец меджикбокса: блок с гребёнкой, хвостовик и четыре вывода (каждый — своя группа с осью в месте выхода из блока).</summary>
        static void BuildMboxTail(Transform tt)
        {
            var id = Quaternion.identity; var g = Group(tt, "fp_mb4"); g.localPosition = new Vector3(0, -3f, 0); const string M = "PlasticBlack";
            // блок: контур по фото, низ (к зрителю) выпуклый
            var bl = Group(g, "Block"); bl.localPosition = IP(9.8f, 0, 158f); bl.localRotation = Quaternion.Euler(0, 0, 180f);
            var c = RoundPoly(new[] { new Vector2(-15.4f, -16.6f), new Vector2(15.4f, -16.6f), new Vector2(15.0f, -11.5f), new Vector2(11.9f, -1f), new Vector2(11.7f, 17.6f), new Vector2(-11.7f, 17.6f), new Vector2(-11.9f, -1f), new Vector2(-15.0f, -11.5f) }, new[] { 1.2f, 1.2f, 5f, 6f, 1.6f, 1.6f, 6f, 5f }, 6);
            MeshObj(bl, "Body", Slab("mb_block", c, -12.4f, -4.0f, 1.3f), Vector3.zero, id, M, false);
            foreach (var q in new[] { new Vector2(-9f, -11f), new Vector2(0f, -12f), new Vector2(9f, -11f) }) Cyl(bl, "Dimple", new Vector3(q.x, -3.98f, q.y) * 0.001f, new Vector3(0.0016f, 0.0002f, 0.0016f), "Void");
// два ушка у хвостовика: прорези, которыми блок держится за язычки в пазу
            foreach (float k in new[] { -1f, 1f })
            {
                MeshObj(bl, "EarRim", Slab("mb_ear_rim", RRect(4.4f, 8.4f, 1.0f), -0.6f, 0.45f, 0.3f), new Vector3(k * 8.6f, -4.0f, 11.6f) * 0.001f, id, M, false); MeshObj(bl, "Ear", Slab("mb_ear", RRect(2.4f, 6.2f, 0.5f), -0.6f, 0.50f, 0f), new Vector3(k * 8.6f, -4.0f, 11.6f) * 0.001f, id, "Void", false);
                Box(bl, "EarTab", new Vector3(k * 8.6f, -3.9f, 10.2f) * 0.001f, new Vector3(0.0018f, 0.0012f, 0.0022f), "White", false, 0.0002f);
            }
            // гребёнка: три прутка и две перемычки
            int n = 0; foreach (float gx in new[] { -10.0f, -17.6f, -25.2f }) MeshObj(g, "Bar", AdmMeshKit.Tube("mb_bar" + n++, new[] { IP(gx, 5.6f, 147.6f), IP(gx, 4.6f, 149f), IP(gx, 4.2f, 158f), IP(gx, 4.9f, 167f), IP(gx, 6.1f, 169f) }, 0.0024f, 14, 6), Vector3.zero, id, M, false);
            MeshObj(g, "Bar", AdmMeshKit.Tube("mb_bar3", new[] { IP(-2.4f, 5.4f, 158.4f), IP(-2.4f, 4.6f, 160f), IP(-2.4f, 4.7f, 167f), IP(-2.4f, 6.2f, 173f) }, 0.0024f, 14, 6), Vector3.zero, id, M, false);   // четвёртый — на кромке блока
            foreach (float s in new[] { 154.0f, 162.4f }) Box(g, "Strip", IP(-13.6f, 4.6f, s), new Vector3(0.0235f, 0.0021f, s < 158f ? 0.0044f : 0.0026f), M, false, 0.0005f);
            // хвостовик с рёбрами, выход у задней стенки и витой шнур
            MeshObj(g, "BootCore", AdmMeshKit.Tube("mb_boot", new[] { IP(9f, 8.4f, 172f), IP(8.6f, 9.4f, 179f), IP(8f, 13.2f, 186f), IP(7.4f, 14.6f, 197f), IP(7f, 14f, 208f) }, 0.0033f, 14, 8), Vector3.zero, id, M, false);
            for (int k = 0; k < 5; k++) Box(g, "BootRib", IP(8f - k * 0.15f, 13.4f + Mathf.Min(k, 3) * 0.35f, 187f + k * 4.2f), new Vector3(0.0092f, 0.0084f, 0.0030f), M, false, 0.0010f);
            var path = new List<Vector3>(); path.AddRange(Smooth(new[] { IP(7f, 14f, 206f), IP(6.5f, 12.5f, 220f), IP(6f, 10f, 232f), IP(5.2f, 10f, 240f) }, 8));
            const int turns = 26, per = 18; for (int k = 0; k <= turns * per; k++) { float a = k / (float)per * 2f * Mathf.PI, s = 240f + k / (float)per * 5.2f, sag = 0.0016f * (s - 240f) * (s - 240f); path.Add(IP(5.2f + 4.8f * Mathf.Sin(a), 10f + sag + 4.8f * (1 - Mathf.Cos(a)), s)); }
            MeshObj(g, "Cord", AdmMeshKit.Tube("mb_cord", path.ToArray(), 0.0024f, 10, 1), Vector3.zero, id, M, false);
            // выводы: 1 — телефонный, 2 — 8V, 3 — Ethernet, 4 — COM
            Lead(g, 1, 19.5f, 23.6f, 108.6f, 1f, "rj"); Lead(g, 2, 12.6f, 12.4f, 109f, 0f, "dc"); Lead(g, 3, 5.8f, -25.6f, 109f, 3.4f, "rj"); Lead(g, 4, -1.4f, -25.2f, 122.0f, 0f, "mini");
        }

        static void Lead(Transform g, int k, float xe, float xt, float st, float low, string kind)
        {
            var id = Quaternion.identity; var pv = Group(g, "mb_l" + k); var o = IP(xe, 8.6f, 142f); pv.localPosition = o; float dx = xt - xe, ds = st - 142f;
            Vector3 L(float x, float y, float s) => IP(x, y, s) - o;
            var w = Smooth(new[] { L(xe, 8.2f, 146f), L(xe, 8.6f, 141f), L(xe + dx * 0.12f, 12.4f + low * 0.3f, 142f + ds * 0.24f), L(xe + dx * 0.55f, 16.2f + low, 142f + ds * 0.62f), L(xe + dx * 0.93f, 16.4f + low * 0.4f, 142f + ds * 0.93f), L(xt, 18.4f, st), L(xt, 23.4f, st) }, 8);
            MeshObj(pv, "Wire", AdmMeshKit.Tube("mb_wire" + k, w, 0.0018f, 12, 2), Vector3.zero, id, "PlasticBlack", false); var c = L(xt, 0, st);
            void P(string n, float y0, float y1, float a, float b, string m, float e, float ox = 0, float os = 0) => Box(pv, n, c + new Vector3(ox, (y0 + y1) / 2f, os) * 0.001f, new Vector3(a, y1 - y0, b) * 0.001f, m, false, e * 0.001f);
            if (kind == "rj")
            {
                P("Plug", 21.4f, 34.6f, 9.6f, 6.6f, "PlasticClear", 0.4f); P("PlugCore", 21.3f, 30f, 6.4f, 2.6f, "PlasticBlack", 0.3f); P("PlugLatch", 24f, 33.5f, 3.2f, 1.0f, "PlasticClear", 0.2f, 0, -4.0f);
                for (int i = 0; i < 6; i++) P("PlugPin", 29.5f, 34.7f, 0.42f, 0.5f, "Brass", 0f, (i - 2.5f) * 1.02f, 3.2f);
            }
            else if (kind == "dc")
            {
                Cyl(pv, "DcBody", c + new Vector3(0, 0.0215f, 0), new Vector3(0.0088f, 0.0070f, 0.0088f), "PlasticBlack"); for (int i = 0; i < 3; i++) Cyl(pv, "DcRib", c + new Vector3(0, 0.0172f + i * 0.0019f, 0), new Vector3(0.0066f + i * 0.0010f, 0.0010f, 0.0066f + i * 0.0010f), "PlasticBlack");
                Cyl(pv, "DcTip", c + new Vector3(0, 0.0300f, 0), new Vector3(0.0054f, 0.0095f, 0.0054f), "Chrome"); Cyl(pv, "DcTipHole", c + new Vector3(0, 0.03480f, 0), new Vector3(0.0026f, 0.0002f, 0.0026f), "Void");
            }
            else { P("MiniBody", 18.2f, 26.0f, 9.0f, 5.4f, "PlasticBlack", 0.7f); P("MiniStep", 16.8f, 18.4f, 6.2f, 4.4f, "PlasticBlack", 0.5f); P("MiniTip", 25.8f, 32.4f, 6.6f, 2.8f, "Zinc", 0.3f); }
        }
    }
}
#endif
