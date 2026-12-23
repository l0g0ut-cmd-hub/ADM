using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Гибкая гофра с кабелем двери сейфа (фото v5_safe_bag_box): дугой от левой стенки сейфа к двери у петель.
    /// Концы — две точки (a на корпусе, b на двери); направление выхода — их ось forward. Сетка трубки с рёбрами гофры
    /// пересобирается только когда точка на двери сдвинулась (дверь открывают/закрывают).
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter))]
    public class FlexConduit : MonoBehaviour
    {
        public Transform a, b;
        public float radius = 0.0075f;
        public float ribPitch = 0.0055f;
        public float ribDepth = 0.12f;
        public float slack = 0.05f;
        public int sides = 10;
        [Tooltip("Длина рычагов кривой у концов и провис у конца b; 0 — по расстоянию и slack")]
        public float pullA, pullB, sagB;
        [Tooltip("Участок кривой: маркировочная трубка, надетая на провод с теми же концами")]
        public float from = 0f, to = 1f;

        Mesh _mesh;
        Vector3 _la = new Vector3(float.NaN, 0, 0), _lb;

        void OnEnable() { _la = new Vector3(float.NaN, 0, 0); Rebuild(); }

        void LateUpdate()
        {
            if (a == null || b == null) return;
            if ((a.position - _la).sqrMagnitude + (b.position - _lb).sqrMagnitude > 1e-10f) Rebuild();
        }

        public void Rebuild()
        {
            if (a == null || b == null) return;
            _la = a.position; _lb = b.position;
            Vector3 p0 = transform.InverseTransformPoint(a.position), p3 = transform.InverseTransformPoint(b.position);
            float dist = Vector3.Distance(p0, p3);
            float k = dist * 0.45f + slack;
            Vector3 p1 = p0 + transform.InverseTransformDirection(a.forward) * (pullA > 0f ? pullA : k) + Vector3.down * (pullA > 0f ? 0f : slack * 0.6f);
            Vector3 p2 = p3 + transform.InverseTransformDirection(b.forward) * (pullB > 0f ? pullB : k) + Vector3.down * (pullB > 0f ? sagB : slack * 0.6f);
            // длина кривой — для числа колец (рёбра гофры)
            float len = 0f; Vector3 prev = p0;
            for (int i = 1; i <= 32; i++) { var q = Bez(p0, p1, p2, p3, i / 32f); len += Vector3.Distance(prev, q); prev = q; }
            int rings = Mathf.Clamp(Mathf.CeilToInt(len / ribPitch) * (ribDepth > 0f ? 6 : 4), 16, 2000);
            bool part = from > 0f || to < 1f;
            var verts = new Vector3[(rings + 1) * (sides + 1)];
            var norms = new Vector3[verts.Length];
            var tris = new int[rings * sides * 6];
            Vector3 nrm = Vector3.zero;
            for (int i = 0; i <= rings; i++)
            {
                float t = part ? Mathf.Lerp(from, to, Mathf.Clamp01((i - 1) / (float)(rings - 2))) : i / (float)rings;
                var c = Bez(p0, p1, p2, p3, t);
                var tan = (Bez(p0, p1, p2, p3, Mathf.Min(1f, t + 0.002f)) - Bez(p0, p1, p2, p3, Mathf.Max(0f, t - 0.002f))).normalized;
                if (i == 0) nrm = Vector3.Cross(tan, Mathf.Abs(tan.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                else { nrm = Vector3.ProjectOnPlane(nrm, tan).normalized; if (nrm.sqrMagnitude < 0.5f) nrm = Vector3.Cross(tan, Vector3.right).normalized; }
                var bin = Vector3.Cross(tan, nrm);
                float s = t * len;
                float r = radius * (1f + ribDepth * Mathf.Cos(2f * Mathf.PI * s / ribPitch));
                if (part && (i == 0 || i == rings)) r *= 0.5f;   // торец трубки
                float slope = radius * ribDepth * 2f * Mathf.PI / ribPitch * Mathf.Sin(2f * Mathf.PI * s / ribPitch);   // наклон рёбер гофры: без него блик их не показывает
                for (int j = 0; j <= sides; j++)
                {
                    float ang = j * 2f * Mathf.PI / sides;
                    var dir = Mathf.Cos(ang) * nrm + Mathf.Sin(ang) * bin;
                    verts[i * (sides + 1) + j] = c + dir * r;
                    norms[i * (sides + 1) + j] = (dir + tan * slope).normalized;
                }
            }
            int ti = 0;
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < sides; j++)
                {
                    int v0 = i * (sides + 1) + j, v1 = v0 + sides + 1;
                    tris[ti++] = v0; tris[ti++] = v0 + 1; tris[ti++] = v1;
                    tris[ti++] = v0 + 1; tris[ti++] = v1 + 1; tris[ti++] = v1;
                }
            if (_mesh == null) { _mesh = new Mesh { name = "flex_conduit" }; _mesh.MarkDynamic(); }
            _mesh.Clear();
            _mesh.indexFormat = verts.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            _mesh.vertices = verts; _mesh.normals = norms; _mesh.triangles = tris;
            _mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
        }

        static Vector3 Bez(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float u = 1f - t;
            return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
        }
    }
}
