using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Adm.EditorTools
{
    /// <summary>
    /// Процедурные меши для сцены АДМ: скруглённый параллелепипед (корпуса, панели, кнопки),
    /// призма по профилю (лицевые панели головы со скосами), тор (кольцо кодового замка).
    /// Меши сохраняются ассетами в Assets/ADM/Meshes. UV — в метрах × UvPerMeter, чтобы
    /// текстура порошковой краски и плитки имела одинаковый масштаб на всех деталях.
    /// </summary>
    public static class AdmMeshKit
    {
        public const string MeshDir = "Assets/ADM/Meshes";
        const float UvPerMeter = 10f;
        static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        public static void Reset()
        {
            Cache.Clear();
            if (AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.DeleteAsset(MeshDir);
            AssetDatabase.CreateFolder("Assets/ADM", "Meshes");
        }

        static Mesh Save(string key, Mesh m)
        {
            m.name = key;
            m.RecalculateBounds();
            m.RecalculateTangents();
            AssetDatabase.CreateAsset(m, $"{MeshDir}/{key}.asset");
            Cache[key] = m;
            return m;
        }

        // ------------------------------------------------------------------ сборщик
        class B
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();
            public int Add(Vector3 p, Vector3 nn, Vector2 u) { v.Add(p); n.Add(nn); uv.Add(u); return v.Count - 1; }
            /// <summary>Треугольник лицевой стороной к out (в Unity лицевая — по часовой при взгляде снаружи).</summary>
            public void Tri(int a, int b, int c, Vector3 outward)
            {
                var cr = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                if (Vector3.Dot(cr, outward) >= 0) { t.Add(a); t.Add(b); t.Add(c); }
                else { t.Add(a); t.Add(c); t.Add(b); }
            }
            public void Quad(int a, int b, int c, int d, Vector3 outward) { Tri(a, b, c, outward); Tri(a, c, d, outward); }
            public Mesh Build()
            {
                var m = new Mesh();
                if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
                return m;
            }
        }

        // ------------------------------------------------------------------ скруглённый параллелепипед
        public static Mesh RoundedBox(Vector3 size, float r, int seg = 3)
        {
            var h = size * 0.5f;
            r = Mathf.Min(Mathf.Max(r, 0.0001f), Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.98f);
            string key = string.Format(System.Globalization.CultureInfo.InvariantCulture, "rb_{0:0.#}x{1:0.#}x{2:0.#}_r{3:0.##}", size.x * 1000, size.y * 1000, size.z * 1000, r * 1000);
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var b = new B();
            var inner = h - Vector3.one * r;
            float[] Axis(float half, float inn)
            {
                var list = new List<float>();
                for (int k = 0; k <= seg; k++) list.Add(-half + r * k / seg);
                for (int k = 0; k <= seg; k++) list.Add(inn + r * k / seg);
                return list.ToArray();
            }
            var ax = new[] { Axis(h.x, inner.x), Axis(h.y, inner.y), Axis(h.z, inner.z) };
            for (int axis = 0; axis < 3; axis++)
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    int ua = (axis + 1) % 3, va = (axis + 2) % 3;
                    var U = ax[ua]; var V = ax[va];
                    var face = Vector3.zero; face[axis] = sgn;
                    var idx = new int[U.Length, V.Length];
                    for (int i = 0; i < U.Length; i++)
                        for (int j = 0; j < V.Length; j++)
                        {
                            var p = Vector3.zero; p[axis] = sgn * h[axis]; p[ua] = U[i]; p[va] = V[j];
                            var c = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                            var d = p - c;
                            var nn = d.sqrMagnitude < 1e-12f ? face : d.normalized;
                            var pos = c + nn * r;
                            idx[i, j] = b.Add(pos, nn, new Vector2(pos[ua], pos[va]) * UvPerMeter);
                        }
                    for (int i = 0; i < U.Length - 1; i++)
                        for (int j = 0; j < V.Length - 1; j++)
                            b.Quad(idx[i, j], idx[i + 1, j], idx[i + 1, j + 1], idx[i, j + 1], face);
                }
            return Save(key, b.Build());
        }

        // ------------------------------------------------------------------ призма по профилю (Z,Y), выпуклый профиль
        public static Mesh Prism(string key, Vector2[] zy, float width, float chamfer = 0.0015f)
        {
            key = "pr_" + key;
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var b = new B();
            float hw = width / 2f;
            var cen = Vector2.zero; foreach (var p in zy) cen += p; cen /= zy.Length;
            // боковые грани (жёсткие рёбра), с узкой фаской по торцам
            for (int i = 0; i < zy.Length; i++)
            {
                var p0 = zy[i]; var p1 = zy[(i + 1) % zy.Length];
                var e = (p1 - p0); var nn2 = new Vector2(e.y, -e.x).normalized;
                if (Vector2.Dot(nn2, (p0 + p1) * 0.5f - cen) < 0) nn2 = -nn2;
                var nn = new Vector3(0, nn2.y, nn2.x);
                float len = e.magnitude, u0 = 0;
                int a = b.Add(new Vector3(-hw + chamfer, p0.y, p0.x), nn, new Vector2(u0, -hw) * UvPerMeter);
                int c = b.Add(new Vector3(-hw + chamfer, p1.y, p1.x), nn, new Vector2(len, -hw) * UvPerMeter);
                int d = b.Add(new Vector3(hw - chamfer, p1.y, p1.x), nn, new Vector2(len, hw) * UvPerMeter);
                int f = b.Add(new Vector3(hw - chamfer, p0.y, p0.x), nn, new Vector2(u0, hw) * UvPerMeter);
                b.Quad(a, c, d, f, nn);
                // фаски к торцам
                foreach (int s in new[] { -1, 1 })
                {
                    var cn = (nn + Vector3.right * s).normalized;
                    var inset0 = p0 + (cen - p0).normalized * chamfer;
                    var inset1 = p1 + (cen - p1).normalized * chamfer;
                    int q0 = b.Add(new Vector3(s * (hw - chamfer), p0.y, p0.x), cn, new Vector2(0, 0));
                    int q1 = b.Add(new Vector3(s * (hw - chamfer), p1.y, p1.x), cn, new Vector2(len, 0) * UvPerMeter);
                    int q2 = b.Add(new Vector3(s * hw, inset1.y, inset1.x), cn, new Vector2(len, chamfer) * UvPerMeter);
                    int q3 = b.Add(new Vector3(s * hw, inset0.y, inset0.x), cn, new Vector2(0, chamfer) * UvPerMeter);
                    b.Quad(q0, q1, q2, q3, cn);
                }
            }
            // торцы (веер, профиль выпуклый), сдвинутые внутрь на фаску
            foreach (int s in new[] { -1, 1 })
            {
                var nn = Vector3.right * s;
                int c0 = b.Add(new Vector3(s * hw, cen.y, cen.x), nn, new Vector2(cen.x, cen.y) * UvPerMeter);
                var ids = new int[zy.Length];
                for (int i = 0; i < zy.Length; i++)
                {
                    var p = zy[i] + (cen - zy[i]).normalized * chamfer;
                    ids[i] = b.Add(new Vector3(s * hw, p.y, p.x), nn, new Vector2(p.x, p.y) * UvPerMeter);
                }
                for (int i = 0; i < zy.Length; i++) b.Tri(c0, ids[i], ids[(i + 1) % zy.Length], nn);
            }
            return Save(key, b.Build());
        }

        // ------------------------------------------------------------------ тор в плоскости XY (ось — Z)
        public static Mesh Torus(float R, float rr, int segU = 48, int segV = 16)
        {
            string key = $"torus_{R * 1000:0.#}_{rr * 1000:0.##}";
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var b = new B();
            var idx = new int[segU + 1, segV + 1];
            for (int i = 0; i <= segU; i++)
                for (int j = 0; j <= segV; j++)
                {
                    float u = i * Mathf.PI * 2 / segU, v = j * Mathf.PI * 2 / segV;
                    var dir = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0);
                    var nn = dir * Mathf.Cos(v) + Vector3.forward * Mathf.Sin(v);
                    var p = dir * R + nn * rr;
                    idx[i, j] = b.Add(p, nn, new Vector2(i / (float)segU, j / (float)segV));
                }
            for (int i = 0; i < segU; i++)
                for (int j = 0; j < segV; j++)
                {
                    var a = idx[i, j]; var c = idx[i + 1, j + 1];
                    var outward = (b.n[a] + b.n[c]).normalized;
                    b.Quad(a, idx[i + 1, j], c, idx[i, j + 1], outward);
                }
            return Save(key, b.Build());
        }

        // ------------------------------------------------------------------ диск-полоска (кольцо-фланец) в плоскости XY, лицом в −Z
        public static Mesh Disc(float rOuter, float rInner, int seg = 64)
        {
            string key = $"disc_{rOuter * 1000:0.#}_{rInner * 1000:0.#}";
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var b = new B();
            var nn = Vector3.back;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg;
                var d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1));
                int p0 = b.Add(d0 * rInner, nn, new Vector2(0.5f, 0.5f) + (Vector2)d0 * (0.5f * rInner / rOuter));
                int p1 = b.Add(d0 * rOuter, nn, new Vector2(0.5f, 0.5f) + (Vector2)d0 * 0.5f);
                int p2 = b.Add(d1 * rOuter, nn, new Vector2(0.5f, 0.5f) + (Vector2)d1 * 0.5f);
                int p3 = b.Add(d1 * rInner, nn, new Vector2(0.5f, 0.5f) + (Vector2)d1 * (0.5f * rInner / rOuter));
                b.Quad(p0, p1, p2, p3, nn);
            }
            return Save(key, b.Build());
        }
    }
}
