#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Adm.EditorTools
{
    /// <summary>Реквизит видеоинструкции: руки (tools/film/make_hands.py), отвёртка PH2, кольцо-указатель на нужный болт.</summary>
    public static partial class AdmV5Builder
    {
        static Mesh BinMesh(string name)
        {
            var had = AdmMeshKit.Get("fp_" + name); if (had != null) return had;
            using var r = new BinaryReader(File.OpenRead(Path.Combine(Application.dataPath, "../tools/film/props/" + name + ".bin")));
            int nv = r.ReadInt32(), nt = r.ReadInt32(); var v = new Vector3[nv]; var n = new Vector3[nv]; var u = new Vector2[nv]; var t = new int[nt * 3];
            for (int i = 0; i < nv; i++) v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) * 0.001f;
            for (int i = 0; i < nv; i++) n[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            for (int i = 0; i < nt * 3; i++) t[i] = r.ReadInt32();
            for (int i = 0; i < nv; i++) u[i] = new Vector2(v[i].x + v[i].y, v[i].z) * 14f;
            var uf = Path.Combine(Application.dataPath, "../tools/film/props/" + name + ".uv");   // кожа: тон и краснота для карты T_Skin
            if (File.Exists(uf)) { using var q = new BinaryReader(File.OpenRead(uf)); for (int i = 0; i < nv; i++) u[i] = new Vector2(q.ReadSingle(), q.ReadSingle()); }
            var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = v, normals = n, uv = u, triangles = t }; return AdmMeshKit.Save("fp_" + name, m);
        }

        static void BuildFilmHands()
        {
            var id = Quaternion.identity; var far = new Vector3(0, -3f, 0);
            foreach (var (nm, mesh, mir) in new[] { ("fp_handR", "flat", false), ("fp_handL", "flat", true), ("fp_finger", "point", false), ("fp_pinchR", "pinch", false), ("fp_pinchL", "pinch", true) })
            {
                var g = Group(_root, nm); var k = Group(g, "Mir"); if (mir) k.localScale = new Vector3(-1, 1, 1);
                MeshObj(k, "Hand", BinMesh("hand_" + mesh), Vector3.zero, id, "FilmNail", false).GetComponent<Renderer>().sharedMaterial = TexMat("T_Skin", false, 0.30f); MeshObj(k, "Nails", BinMesh("nail_" + mesh), Vector3.zero, id, "FilmNail", false); MeshObj(k, "Sleeve", BinMesh("sleeve_" + mesh), Vector3.zero, id, "FilmSleeve", false); g.localPosition = far;
            }
            // отвёртка: остриё в начале, стержень по +y
            var d = Group(_root, "fp_driver"); var up = Quaternion.Euler(-90, 0, 0);
            Vector2 P(float r, float y) => new Vector2(r * 0.001f, y * 0.001f);
            MeshObj(d, "Tip", AdmMeshKit.Lathe("fp_drv_tip", new[] { P(0.01f, 0), P(1.1f, 0.2f), P(1.7f, 2.4f), P(3f, 6.5f), P(3f, 14f) }, 24), Vector3.zero, up, "PlasticBlack", false);
            MeshObj(d, "Shaft", AdmMeshKit.Lathe("fp_drv_shaft", new[] { P(3f, 13f), P(3f, 102f) }, 28), Vector3.zero, up, "Chrome", false);
            MeshObj(d, "Collar", AdmMeshKit.Lathe("fp_drv_collar", new[] { P(3f, 98f), P(7.5f, 99f), P(9f, 104f), P(9.4f, 112f), P(11f, 120f) }, 32), Vector3.zero, up, "PlasticBlack", false);
            var h = new List<Vector2>(); for (int i = 0; i <= 24; i++) { float q = i / 24f; h.Add(P(11.5f + 4.2f * Mathf.Sin(q * Mathf.PI * 0.86f + 0.12f) * (q > 0.9f ? 1f - (q - 0.9f) * 3.4f : 1f), 118f + q * 92f)); } h.Add(P(6f, 213f)); h.Add(P(0.01f, 213.8f));
            MeshObj(d, "Handle", AdmMeshKit.Lathe("fp_drv_handle", h.ToArray(), 40), Vector3.zero, up, "FilmOrange", false);
            for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; Box(d, "Grip", new Vector3(Mathf.Cos(a) * 0.0142f, 0.1640f, Mathf.Sin(a) * 0.0142f), new Vector3(0.0046f, 0.0620f, 0.0046f), "PlasticBlack", false, 0.0018f).transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0); }
            d.localPosition = far;
            // кольцо-указатель радиусом 10 мм вокруг оси y
            var m = Group(_root, "fp_mark"); var c = new List<Vector3>(); for (int i = 0; i <= 64; i++) { float a = i / 64f * 2f * Mathf.PI; c.Add(new Vector3(Mathf.Cos(a) * 0.010f, 0, Mathf.Sin(a) * 0.010f)); }
            MeshObj(m, "Ring", AdmMeshKit.Tube("fp_mark", c.ToArray(), 0.00075f, 12, 1), Vector3.zero, id, "FilmMark", false).GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; m.localPosition = far;
            // рамка вокруг строки чека: 43×4,4 мм, в плоскости xz
            var w = Group(_root, "fp_row"); var f = new List<Vector3>(); const float hx = 0.0215f, hz = 0.0022f, rr = 0.0011f;
            for (int q = 0; q < 4; q++) for (int i = 0; i <= 6; i++) { float a = (q * 90f + i * 15f) * Mathf.Deg2Rad; f.Add(new Vector3((q == 0 || q == 3 ? 1 : -1) * (hx - rr) + Mathf.Cos(a) * rr, 0, (q < 2 ? 1 : -1) * (hz - rr) + Mathf.Sin(a) * rr)); }
            f.Add(f[0]); MeshObj(w, "Frame", AdmMeshKit.Tube("fp_row", f.ToArray(), 0.00028f, 8, 1), Vector3.zero, id, "FilmMark", false).GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; w.localPosition = far;
        }
    }
}
#endif
