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

        /// <summary>Уже созданный меш или null: повторное сохранение под тем же именем уничтожило бы прежний.</summary>
        public static Mesh Get(string key) => Cache.TryGetValue(key, out var m) ? m : null;

        public static Mesh Save(string key, Mesh m)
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

        // ------------------------------------------------------------------ готовый меш из AdmPanelData (мм)
        public static Mesh Data(string key, float[] v, float[] n, int[] t, int back = 0)   // back: −1 — без тыльных граней у рукоятки, 1 — только они
        {
            key = "dt_" + key;
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var b = new B();
            for (int i = 0; i < v.Length; i += 3)
            {
                var p = new Vector3(v[i], v[i + 1], v[i + 2]) * 0.001f; var nn = new Vector3(n[i], n[i + 1], n[i + 2]);
                float ax = Mathf.Abs(nn.x), ay = Mathf.Abs(nn.y), az = Mathf.Abs(nn.z);
                b.Add(p, nn, (ax > ay && ax > az ? new Vector2(p.z, p.y) : ay > az ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y)) * UvPerMeter);
            }
            for (int i = 0; i < t.Length; i += 3)
            {
                var nv = b.n[t[i]] + b.n[t[i + 1]] + b.n[t[i + 2]];
                float mx = (v[t[i] * 3] + v[t[i + 1] * 3] + v[t[i + 2] * 3]) / 3f;
                if (back != 0 && back > 0 != (nv.z > 1.9f && mx < 152f && v[t[i] * 3 + 2] > 100f && v[t[i + 1] * 3 + 2] > 100f && v[t[i + 2] * 3 + 2] > 100f)) continue;
                b.Tri(t[i], t[i + 1], t[i + 2], nv);
            }
            return Save(key, b.Build());
        }

        // ------------------------------------------------------------------ скруглённый параллелепипед
        public static Mesh RoundedBox(Vector3 size, float r, int seg = 3)
        {
            var h = size * 0.5f;
            r = Mathf.Min(Mathf.Max(r, 0.0001f), Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.98f);
            string key = string.Format(System.Globalization.CultureInfo.InvariantCulture, "rb_{0:0.#}x{1:0.#}x{2:0.#}_r{3:0.##}_{4}", size.x * 1000, size.y * 1000, size.z * 1000, r * 1000, seg);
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


        /// <summary>Полоса боковой поверхности цилиндра вокруг оси Z: радиус r, от z0 до z1, углы a0…a1 в градусах (0 — вправо, 90 — вверх).</summary>
        public static Mesh ArcBand(string key, float r, float z0, float z1, float a0, float a1, int seg)
        {
            key = "ab_" + key;
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var b = new B(); int p0 = 0, p1 = 0;
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)seg) * Mathf.Deg2Rad; var n = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                int c0 = b.Add(n * r + Vector3.forward * z0, n, new Vector2(i / (float)seg, 0f)), c1 = b.Add(n * r + Vector3.forward * z1, n, new Vector2(i / (float)seg, 1f));
                if (i > 0) b.Quad(p0, c0, c1, p1, n);
                p0 = c0; p1 = c1;
            }
            return Save(key, b.Build());
        }

        /// <summary>Разбиение контура без самопересечений на треугольники («ушами»); sg — знак обхода.</summary>
        static List<int> Ears(Vector2[] poly, float sg, string key, List<int> ids = null)
        {
            if (ids == null)
            {
                ids = new List<int>(poly.Length);
                for (int i = 0; i < poly.Length; i++) ids.Add(i);
            }
            var tri = new List<int>(); int guard = 0;
            float Cr(Vector2 a, Vector2 c, Vector2 d) => ((c.x - a.x) * (d.y - a.y) - (c.y - a.y) * (d.x - a.x)) * sg;
            while (ids.Count > 3 && guard++ < 4000)
            {
                bool cut = false;
                for (int i = 0; i < ids.Count && !cut; i++)
                {
                    int i0 = ids[(i + ids.Count - 1) % ids.Count], i1 = ids[i], i2 = ids[(i + 1) % ids.Count];
                    float c = Cr(poly[i0], poly[i1], poly[i2]);
                    if (c < 0f) continue;
                    bool inside = false;
                    foreach (int j in ids)
                        if (j != i0 && j != i1 && j != i2 && Cr(poly[i0], poly[i1], poly[j]) >= 0f && Cr(poly[i1], poly[i2], poly[j]) >= 0f && Cr(poly[i2], poly[i0], poly[j]) >= 0f) { inside = true; break; }
                    if (inside && c > 1e-12f) continue;
                    if (c > 1e-12f) { tri.Add(i0); tri.Add(i1); tri.Add(i2); }
                    ids.RemoveAt(i); cut = true;
                }
                if (!cut) { Debug.LogWarning("Plate: контур не разбит — " + key); break; }
            }
            if (ids.Count == 3) tri.AddRange(ids);
            return tri;
        }

        /// <summary>Кожух из гнутого листа: лицо по контуру (X, Y) при z = 0, наружу +Z, борта вглубь на depth. round[i] — гнуть ли кромку между точками i и i+1
        /// по радиусу R, иначе она острая.</summary>
        public static Mesh Shell(string key, Vector2[] poly, bool[] round, float R, float depth, int seg = 5)
        {
            key = "sh_" + key;
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var b = new B(); int n = poly.Length;
            float area = 0f; for (int i = 0; i < n; i++) { var p = poly[i]; var q = poly[(i + 1) % n]; area += p.x * q.y - q.x * p.y; }
            float sg = area >= 0f ? 1f : -1f;
            Vector2 En(int i) { var e = poly[(i + 1) % n] - poly[i]; return (new Vector2(e.y, -e.x) * sg).normalized; }
            Vector2 Off(int i, float d)   // точка i, когда каждая гнутая кромка сдвинута внутрь на d
            {
                var a = En((i + n - 1) % n); var c = En(i); float da = round[(i + n - 1) % n] ? d : 0f, dc = round[i] ? d : 0f, det = a.x * c.y - a.y * c.x;
                if (Mathf.Abs(det) < 1e-4f) return poly[i] - c * dc;
                return poly[i] - new Vector2((da * c.y - dc * a.y) / det, (dc * a.x - da * c.x) / det);
            }
            var front = new Vector2[n]; for (int i = 0; i < n; i++) front[i] = Off(i, R);
            var fi = new int[n]; for (int i = 0; i < n; i++) fi[i] = b.Add(new Vector3(front[i].x, front[i].y, 0), Vector3.forward, front[i] * UvPerMeter);
            var tri = Ears(front, sg, key); for (int i = 0; i < tri.Count; i += 3) b.Tri(fi[tri[i]], fi[tri[i + 1]], fi[tri[i + 2]], Vector3.forward);
            float run = 0f;
            for (int i = 0; i < n; i++)
            {
                int k = (i + 1) % n; var e = En(i); var e3 = new Vector3(e.x, e.y, 0); float len = (poly[k] - poly[i]).magnitude; int p0 = -1, p1 = -1;
                for (int r = 0; r <= seg + 1; r++)
                {
                    float f = r == 0 ? 0f : (r - 1) / (float)seg * Mathf.PI / 2f, z = r == 0 ? -depth : -R * (1f - Mathf.Sin(f)), d = r == 0 ? 0f : R * (1f - Mathf.Cos(f));
                    var u0 = Off(i, d); var u1 = Off(k, d); var nn = round[i] ? e3 * Mathf.Cos(f) + Vector3.forward * Mathf.Sin(f) : e3;
                    int c0 = b.Add(new Vector3(u0.x, u0.y, z), nn, new Vector2(run, z) * UvPerMeter), c1 = b.Add(new Vector3(u1.x, u1.y, z), nn, new Vector2(run + len, z) * UvPerMeter);
                    if (r > 0) b.Quad(p0, p1, c1, c0, nn);
                    p0 = c0; p1 = c1;
                }
                run += len;
            }
            return Save(key, b.Build());
        }

        // ------------------------------------------------------------------ листовая деталь по контуру (контур может быть вогнутым)
        /// <summary>Лист по замкнутому контуру без самопересечений. axis: 'x' — контур (Z,Y), 'y' — (X,Z), 'z' — (X,Y); толщина t — вдоль axis,
        /// середина листа в нуле. Боковая грань сглаживается там, где излом контура меньше 35° (дуги), углы остаются острыми.
        /// Круглое отверстие должно лежать внутри контура, с прямой видимостью ближайшей вершины.</summary>
        public static Mesh Plate(string key, Vector2[] poly, float t, char axis, Vector2 hole = default, float holeRadius = 0f)
        {
            key = "pl_" + key;
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var b = new B(); int n = poly.Length; float h = t / 2f;
            Vector3 At(Vector2 p, float w) => axis == 'x' ? new Vector3(w, p.y, p.x) : axis == 'y' ? new Vector3(p.x, w, p.y) : new Vector3(p.x, p.y, w);
            float area = 0f; for (int i = 0; i < n; i++) { var p = poly[i]; var q = poly[(i + 1) % n]; area += p.x * q.y - q.x * p.y; }
            float sg = area >= 0f ? 1f : -1f;
            List<int> face = null;
            if (holeRadius > 0f)
            {
                // Для триангуляции идём по перемычке в обе стороны с теми же индексами.
                // Внутренний контур обходим в обратную сторону. У перемычки нет боковых граней.
                const int segments = 40;
                int bridge = 0;
                for (int i = 1; i < n; i++)
                    if ((poly[i] - hole).sqrMagnitude < (poly[bridge] - hole).sqrMagnitude) bridge = i;
                var delta = poly[bridge] - hole;
                float start = Mathf.Atan2(delta.y, delta.x);
                System.Array.Resize(ref poly, n + segments);
                face = new List<int>(poly.Length + 2);
                for (int i = 0; i <= bridge; i++) face.Add(i);
                for (int i = 0; i < segments; i++)
                {
                    float a = start - sg * 2f * Mathf.PI * i / segments;
                    poly[n + i] = hole + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * holeRadius;
                    face.Add(n + i);
                }
                face.Add(n);
                for (int i = bridge; i < n; i++) face.Add(i);
            }
            var tri = Ears(poly, sg, key, face);
            foreach (float s in new[] { -1f, 1f })
            {
                var nn = At(Vector2.zero, s); var f = new int[poly.Length];
                for (int i = 0; i < poly.Length; i++) f[i] = b.Add(At(poly[i], s * h), nn, poly[i] * UvPerMeter);
                for (int i = 0; i < tri.Count; i += 3) b.Tri(f[tri[i]], f[tri[i + 1]], f[tri[i + 2]], nn);
            }
            // Внутренняя стенка по тем же вершинам, нормали направлены в отверстие.
            for (int i = n; i < poly.Length; i++)
            {
                var p = poly[i]; var q = poly[i + 1 == poly.Length ? n : i + 1];
                var np = At((hole - p).normalized, 0); var nq = At((hole - q).normalized, 0);
                int Rim(Vector2 v, Vector3 normal, float x, float u) =>
                    b.Add(At(v, x), normal, new Vector2(u * holeRadius * 2f * Mathf.PI / (poly.Length - n), x) * UvPerMeter);
                b.Quad(Rim(p, np, -h, i - n), Rim(q, nq, -h, i + 1 - n),
                       Rim(q, nq, h, i + 1 - n), Rim(p, np, h, i - n), np + nq);
            }
            Vector2 En(int i) { var e = poly[(i + 1) % n] - poly[i]; return (new Vector2(e.y, -e.x) * sg).normalized; }
            float run = 0f;
            for (int i = 0; i < n; i++)
            {
                var p0 = poly[i]; var p1 = poly[(i + 1) % n]; var e0 = En(i); float len = (p1 - p0).magnitude; if (len < 1e-7f) continue;
                var prev = En((i + n - 1) % n); var next = En((i + 1) % n);
                var n0 = Vector2.Dot(prev, e0) > 0.82f ? (prev + e0).normalized : e0; var n1 = Vector2.Dot(next, e0) > 0.82f ? (next + e0).normalized : e0;
                int a = b.Add(At(p0, -h), At(n0, 0f), new Vector2(run, -h) * UvPerMeter), c = b.Add(At(p1, -h), At(n1, 0f), new Vector2(run + len, -h) * UvPerMeter);
                int d = b.Add(At(p1, h), At(n1, 0f), new Vector2(run + len, h) * UvPerMeter), g = b.Add(At(p0, h), At(n0, 0f), new Vector2(run, h) * UvPerMeter);
                b.Quad(a, c, d, g, At(e0, 0f)); run += len;
            }
            return Save(key, b.Build());
        }

        // ------------------------------------------------------------------ переход между двумя профилями (Z,Y) вдоль X
        /// <summary>Лофт: профиль a в плоскости x=xa, профиль b в x=xb (одинаковое число вершин, выпуклые). Жёсткие грани.</summary>
        public static Mesh Loft(string key, Vector2[] a, float xa, Vector2[] b, float xb)
        {
            key = "lo_" + key;
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var bb = new B();
            int n = a.Length;
            var cen = Vector3.zero;
            for (int i = 0; i < n; i++) cen += new Vector3(xa, a[i].y, a[i].x) + new Vector3(xb, b[i].y, b[i].x);
            cen /= 2 * n;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                var p0 = new Vector3(xa, a[i].y, a[i].x); var p1 = new Vector3(xa, a[j].y, a[j].x);
                var p2 = new Vector3(xb, b[j].y, b[j].x); var p3 = new Vector3(xb, b[i].y, b[i].x);
                var nn = Vector3.Cross(p1 - p0, p3 - p0);
                if (nn.sqrMagnitude < 1e-12f) nn = Vector3.Cross(p2 - p1, p3 - p1);
                if (nn.sqrMagnitude < 1e-12f) continue;
                nn.Normalize();
                if (Vector3.Dot(nn, (p0 + p1 + p2 + p3) * 0.25f - cen) < 0) nn = -nn;
                int q0 = bb.Add(p0, nn, new Vector2(p0.z, p0.x) * UvPerMeter), q1 = bb.Add(p1, nn, new Vector2(p1.z, p1.x) * UvPerMeter);
                int q2 = bb.Add(p2, nn, new Vector2(p2.z, p2.x) * UvPerMeter), q3 = bb.Add(p3, nn, new Vector2(p3.z, p3.x) * UvPerMeter);
                bb.Quad(q0, q1, q2, q3, nn);
            }
            foreach (var (prof, x, sgn) in new[] { (a, xa, xa < xb ? -1 : 1), (b, xb, xa < xb ? 1 : -1) })
            {
                var nn = Vector3.right * sgn;
                var c2 = Vector2.zero; foreach (var p in prof) c2 += p; c2 /= prof.Length;
                int c0 = bb.Add(new Vector3(x, c2.y, c2.x), nn, c2 * UvPerMeter);
                var ids = new int[prof.Length];
                for (int i = 0; i < prof.Length; i++) ids[i] = bb.Add(new Vector3(x, prof[i].y, prof[i].x), nn, prof[i] * UvPerMeter);
                for (int i = 0; i < prof.Length; i++) bb.Tri(c0, ids[i], ids[(i + 1) % prof.Length], nn);
            }
            return Save(key, bb.Build());
        }

        // ------------------------------------------------------------------ кабель: трубка по сглаженной ломаной (Catmull-Rom)
        public static Mesh Tube(string key, Vector3[] pts, float radius, int sides = 10, int perSeg = 8)
        {
            key = "tube_" + key;
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var path = new List<Vector3>();
            for (int i = 0; i < pts.Length - 1; i++)
            {
                var p0 = pts[Mathf.Max(i - 1, 0)]; var p1 = pts[i]; var p2 = pts[i + 1]; var p3 = pts[Mathf.Min(i + 2, pts.Length - 1)];
                for (int k = 0; k < perSeg; k++)
                {
                    float t = k / (float)perSeg, t2 = t * t, t3 = t2 * t;
                    path.Add(0.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3));
                }
            }
            path.Add(pts[pts.Length - 1]);
            var bb = new B();
            var up = Vector3.up;
            var prevN = Vector3.zero;
            var rings = new int[path.Count, sides + 1];
            float len = 0;
            for (int i = 0; i < path.Count; i++)
            {
                var tan = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                var nrm = i == 0 ? Vector3.Cross(tan, Mathf.Abs(Vector3.Dot(tan, up)) > 0.9f ? Vector3.right : up).normalized
                                 : Vector3.ProjectOnPlane(prevN, tan).normalized; // перенос рамки без скручивания
                if (nrm.sqrMagnitude < 0.5f) nrm = Vector3.Cross(tan, Mathf.Abs(Vector3.Dot(tan, up)) > 0.9f ? Vector3.right : up).normalized;
                prevN = nrm;
                var bin = Vector3.Cross(tan, nrm);
                if (i > 0) len += (path[i] - path[i - 1]).magnitude;
                for (int k = 0; k <= sides; k++)
                {
                    float ang = k * Mathf.PI * 2 / sides;
                    var d = nrm * Mathf.Cos(ang) + bin * Mathf.Sin(ang);
                    rings[i, k] = bb.Add(path[i] + d * radius, d, new Vector2(k / (float)sides, len * UvPerMeter));
                }
            }
            for (int i = 0; i < path.Count - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a0 = rings[i, k], a1 = rings[i, k + 1], b0 = rings[i + 1, k], b1 = rings[i + 1, k + 1];
                    var outward = (bb.n[a0] + bb.n[b1]).normalized;
                    bb.Quad(a0, a1, b1, b0, outward);
                }
            return Save(key, bb.Build());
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
        /// <summary>
        /// Тело вращения вокруг оси Z (лицом в −Z): профиль (r, z) от внешней задней точки через лицевую сторону к внутренней.
        /// Нормаль профиля — касательная, повёрнутая наружу; в точках профиля нормали усредняются (скругления задавать точками).
        /// </summary>
        public static Mesh Lathe(string key, Vector2[] rz, int seg = 96)
        {
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var b = new B();
            int n = rz.Length;
            var n2 = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 acc = Vector2.zero;
                if (i > 0) { var t = (rz[i] - rz[i - 1]).normalized; acc += new Vector2(-t.y, t.x); }
                if (i < n - 1) { var t = (rz[i + 1] - rz[i]).normalized; acc += new Vector2(-t.y, t.x); }
                n2[i] = acc.normalized;
            }
            var idx = new int[seg + 1, n];
            for (int k = 0; k <= seg; k++)
            {
                float a = k * Mathf.PI * 2 / seg, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                for (int i = 0; i < n; i++)
                    idx[k, i] = b.Add(new Vector3(rz[i].x * ca, rz[i].x * sa, rz[i].y), new Vector3(n2[i].x * ca, n2[i].x * sa, n2[i].y),
                                      new Vector2(k / (float)seg, i / (float)(n - 1)));
            }
            for (int k = 0; k < seg; k++)
                for (int i = 0; i < n - 1; i++)
                {
                    var o = (b.n[idx[k, i]] + b.n[idx[k + 1, i + 1]]).normalized;
                    b.Quad(idx[k, i], idx[k + 1, i], idx[k + 1, i + 1], idx[k, i + 1], o);
                }
            return Save(key, b.Build());
        }

        /// <summary>Рамка из одного листа лицом в −Z: снаружи w×h со скруглёнными углами ro, проём от (x0,y0) до (x1,y1) со скруглениями ri, кромки снаружи и в проёме
        /// завалены по радиусу b, глубина d. Начало — в нижнем левом углу наружного контура.</summary>
        public static Mesh FrameRing(string key, float w, float h, float ro, float x0, float y0, float x1, float y1, float ri, float b, float d)
        {
            key = "fr_" + key;
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var m = new B(); const int cs = 6, bs = 4; int n = 4 * (cs + 1);
            int[] Loop(bool outer, float inset, float z, float sn, float cn)   // sn — доля нормали вбок, cn — вперёд
            {
                float ax = outer ? 0f : x0, ay = outer ? 0f : y0, bx = outer ? w : x1, by = outer ? h : y1, r = outer ? ro : ri; var ids = new int[n];
                for (int c = 0; c < 4; c++)
                {
                    var cen = new Vector2(c == 0 || c == 3 ? bx - r : ax + r, c < 2 ? by - r : ay + r);
                    for (int k = 0; k <= cs; k++)
                    {
                        float a = (c + k / (float)cs) * Mathf.PI / 2f; var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        var p = cen + dir * (outer ? r - inset : r + inset); var nn = new Vector3(dir.x, dir.y, 0) * (outer ? sn : -sn) + Vector3.back * cn;
                        ids[c * (cs + 1) + k] = m.Add(new Vector3(p.x, p.y, z), nn.normalized, (cn > 0.5f ? p : Mathf.Abs(dir.x) > Mathf.Abs(dir.y) ? new Vector2(z, p.y) : new Vector2(p.x, z)) * UvPerMeter);
                    }
                }
                return ids;
            }
            var loops = new List<int[]> { Loop(true, 0f, d, 1f, 0f) };
            for (int k = 0; k <= bs; k++) { float f = Mathf.PI / 2f * k / bs; loops.Add(Loop(true, b * (1f - Mathf.Cos(f)), b * (1f - Mathf.Sin(f)), Mathf.Cos(f), Mathf.Sin(f))); }
            for (int k = bs; k >= 0; k--) { float f = Mathf.PI / 2f * k / bs; loops.Add(Loop(false, b * (1f - Mathf.Cos(f)), b * (1f - Mathf.Sin(f)), Mathf.Cos(f), Mathf.Sin(f))); }
            loops.Add(Loop(false, 0f, d, 1f, 0f));
            for (int l = 0; l + 1 < loops.Count; l++)
                for (int i = 0; i < n; i++) { int j = (i + 1) % n; int[] p = loops[l], q = loops[l + 1]; m.Quad(p[i], p[j], q[j], q[i], m.n[p[i]] + m.n[p[j]] + m.n[q[i]] + m.n[q[j]]); }
            return Save(key, m.Build());
        }

        /// <summary>Клетка листа (полуразмер h) с круглым отверстием r: верх на y = 0 и стенка отверстия вниз на depth.</summary>
        public static Mesh HolePlate(string key, float h, float r, float depth, int seg = 48)
        {
            key = "hp_" + key;
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var b = new B(); var inn = new int[seg + 1]; var ou = new int[seg + 1]; var w0 = new int[seg + 1]; var w1 = new int[seg + 1];
            for (int k = 0; k <= seg; k++)
            {
                float a = k * Mathf.PI * 2f / seg, ca = Mathf.Cos(a), sa = Mathf.Sin(a), m = h / Mathf.Max(Mathf.Abs(ca), Mathf.Abs(sa)); var d = new Vector3(ca, 0, sa);
                inn[k] = b.Add(d * r, Vector3.up, new Vector2(ca, sa) * r * UvPerMeter); ou[k] = b.Add(d * m, Vector3.up, new Vector2(ca, sa) * m * UvPerMeter);
                w0[k] = b.Add(d * r, -d, new Vector2(a * r, 0) * UvPerMeter); w1[k] = b.Add(d * r + Vector3.down * depth, -d, new Vector2(a * r, depth) * UvPerMeter);
            }
            for (int k = 0; k < seg; k++) { b.Quad(inn[k], inn[k + 1], ou[k + 1], ou[k], Vector3.up); b.Quad(w0[k], w0[k + 1], w1[k + 1], w1[k], b.n[w0[k]] + b.n[w0[k + 1]]); }
            return Save(key, b.Build());
        }

        /// <summary>Цилиндр размеров стандартного (Ø1, высота 2, ось Y), но с нужным числом граней.</summary>
        public static Mesh UnitCyl(int seg)
        {
            string key = "unitcyl_" + seg;
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var b = new B();
            var lo = new int[seg + 1]; var hi = new int[seg + 1];
            for (int k = 0; k <= seg; k++)
            {
                float a = k * Mathf.PI * 2 / seg; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                lo[k] = b.Add(d * 0.5f + Vector3.down, d, new Vector2(k / (float)seg, 0));
                hi[k] = b.Add(d * 0.5f + Vector3.up, d, new Vector2(k / (float)seg, 1));
            }
            for (int k = 0; k < seg; k++) b.Quad(lo[k], lo[k + 1], hi[k + 1], hi[k], b.n[lo[k]] + b.n[lo[k + 1]]);
            foreach (var y in new[] { -1f, 1f })
            {
                var up = new Vector3(0, y, 0); int c = b.Add(up, up, new Vector2(0.5f, 0.5f)); int first = 0;
                for (int k = 0; k < seg; k++)
                {
                    float a = k * Mathf.PI * 2 / seg; float ca = Mathf.Cos(a) * 0.5f, sa = Mathf.Sin(a) * 0.5f;
                    int i = b.Add(new Vector3(ca, y, sa), up, new Vector2(0.5f + ca, 0.5f + sa)); if (k == 0) first = i;
                }
                for (int k = 0; k < seg; k++) b.Tri(c, first + k, first + (k + 1) % seg, up);
            }
            return Save(key, b.Build());
        }

        // ------------------------------------------------------------------ ёлка: ярусы веток-«лап» с боковыми веточками
        /// <summary>Ветви ели: каждая лапа — сплющенный конус от ствола, с провисанием, и парами боковых веточек.
        /// Возвращает меш и точки концов лап (для игрушек).</summary>
        public static Mesh Fir(string key, float H, float R, int seed, List<Vector3> tips)
        {
            var rnd = new System.Random(seed);
            float Rf() => (float)rnd.NextDouble();
            var b = new B();
            void Cone(Vector3 p0, Vector3 p1, Vector3 up, float w0, float h0)
            {
                var dir = (p1 - p0).normalized;
                var sx = Vector3.Cross(dir, up).normalized; if (sx.sqrMagnitude < 1e-6f) sx = Vector3.right;
                var ux = Vector3.Cross(sx, dir).normalized;
                const int S = 5;
                var ring = new int[S + 1]; var tip = new int[S];
                for (int i = 0; i <= S; i++)
                {
                    float a = i * Mathf.PI * 2 / S, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    var off = sx * ca * w0 / 2f + ux * sa * h0 / 2f;
                    var nn = (sx * ca * h0 + ux * sa * w0).normalized;
                    ring[i] = b.Add(p0 + off, nn, new Vector2(i / (float)S, 0));
                    if (i < S) tip[i] = b.Add(p1, nn, new Vector2((i + 0.5f) / S, 1));
                }
                for (int i = 0; i < S; i++)
                {
                    var o = (b.n[ring[i]] + b.n[ring[i + 1]]).normalized;
                    b.Tri(ring[i], ring[i + 1], tip[i], o);
                }
            }
            float y0 = 0.32f, yTop = H - 0.1f;
            int K = 17;
            for (int k = 0; k < K; k++)
            {
                float t = k / (float)(K - 1);
                float y = Mathf.Lerp(y0, yTop, Mathf.Pow(t, 0.92f));
                float Lb = R * Mathf.Pow(1f - (y - y0) / (H - y0), 0.95f) + 0.06f;
                int n = Mathf.Max(5, Mathf.RoundToInt(Mathf.Lerp(11, 5, t)));
                float a0 = Rf() * Mathf.PI * 2;
                for (int j = 0; j < n; j++)
                {
                    float a = a0 + j * Mathf.PI * 2 / n + (Rf() - 0.5f) * 0.35f;
                    float L = Lb * (0.85f + 0.25f * Rf());
                    var radial = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var p0 = new Vector3(0, y + 0.02f, 0) + radial * 0.012f;
                    // лапа слегка поднимается от ствола и провисает к концу
                    var pm = p0 + radial * L * 0.55f + Vector3.up * (L * 0.04f);
                    var p1 = p0 + radial * L + Vector3.down * (L * 0.18f);
                    float w = L * 0.28f;
                    Cone(p0, pm, Vector3.up, w * 0.55f, w * 0.18f);
                    Cone(pm - radial * 0.01f, p1, Vector3.up, w * 0.9f, w * 0.22f);
                    tips.Add(Vector3.Lerp(pm, p1, 0.75f) + Vector3.down * 0.03f);
                    var side = Vector3.Cross(Vector3.up, radial);
                    foreach (float s in new[] { 0.3f, 0.5f, 0.68f, 0.84f })
                        foreach (int sg in new[] { -1, 1 })
                        {
                            var q0 = s < 0.55f ? Vector3.Lerp(p0, pm, s / 0.55f) : Vector3.Lerp(pm, p1, (s - 0.55f) / 0.45f);
                            float tl = L * (0.42f * (1f - s) + 0.08f) * (0.8f + 0.4f * Rf());
                            var d = (radial * 0.75f + side * sg * 0.85f + Vector3.down * 0.25f).normalized;
                            Cone(q0, q0 + d * tl, Vector3.up, tl * 0.45f, tl * 0.14f);
                        }
                }
            }
            // макушка
            Cone(new Vector3(0, yTop - 0.05f, 0), new Vector3(0, H, 0), Vector3.forward, 0.05f, 0.05f);
            return Save(key, b.Build());
        }

        /// <summary>Пятиконечная звезда: лицом в −Z, объёмная (центр выдавлен на depth с обеих сторон).</summary>
        public static Mesh Star(string key, float rOut, float rIn, float depth)
        {
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var b = new B();
            var pts = new Vector3[10];
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI / 2 + i * Mathf.PI / 5, r = i % 2 == 0 ? rOut : rIn;
                pts[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0);
            }
            foreach (int s in new[] { -1, 1 })
            {
                var c = new Vector3(0, 0, s * depth);
                for (int i = 0; i < 10; i++)
                {
                    var p0 = pts[i]; var p1 = pts[(i + 1) % 10];
                    var nn = Vector3.Cross(p1 - p0, c - p0).normalized; if (nn.z * s < 0) nn = -nn;
                    int a = b.Add(p0, nn, Vector2.zero), bb = b.Add(p1, nn, Vector2.zero), cc = b.Add(c, nn, Vector2.zero);
                    b.Tri(a, bb, cc, nn);
                }
            }
            return Save(key, b.Build());
        }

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
