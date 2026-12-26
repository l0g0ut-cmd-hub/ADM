using System.Linq;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Бумага терминала: лента 57 мм выходит из щели и загибается назад, как на фото ЗИП T-06037. Чеки — Resources/Receipts/R_*.png (12 точек на мм),
    /// первой выходит верхняя строка чека.
    /// </summary>
    public class TerminalPaper : MonoBehaviour
    {
        Mesh _m; Material _mat; float _len, _from, _to, _t0, _dur; public float Length => _len; float _total = 100f; bool _run;
        public static TerminalPaper For(TerminalScreen t)
        {
            var p = t.GetComponentInChildren<TerminalPaper>(true); if (p != null) return p;
            var g = new GameObject("TermPaper"); g.transform.SetParent(t.transform, false); g.AddComponent<MeshFilter>(); g.AddComponent<MeshRenderer>(); return g.AddComponent<TerminalPaper>();
        }
        public static Material Sheet(string name, out float mm)
        {
            var x = Resources.Load<Texture2D>("Receipts/R_" + name); mm = x != null ? x.height / 12f : 100f; var m = new Material(Shader.Find("Standard")) { mainTexture = x }; m.SetFloat("_Glossiness", 0.12f); return m;
        }
        /// <summary>Печатать чек: длина от текущей до to мм (0 — весь чек) за dur секунд.</summary>
        public void Print(string name, float to, float dur) { _mat = Sheet(name, out _total); GetComponent<MeshRenderer>().sharedMaterial = _mat; gameObject.SetActive(true); _from = 0; _to = to <= 0 ? _total : to; _t0 = AdmClock.Now; _dur = Mathf.Max(0.01f, dur); _run = true; Build(0.1f); }
        public void Tear() { gameObject.SetActive(false); _run = false; }
        void Update()
        {
            if (!_run) return; float u = Mathf.Clamp01((AdmClock.Now - _t0) / _dur), l = Mathf.Lerp(_from, _to, u); l = u < 1f ? Mathf.Floor(l / 0.8f) * 0.8f : l;   // шаг протяжки
            if (Mathf.Abs(l - _len) > 0.01f) Build(Mathf.Max(0.1f, l)); if (u >= 1f) _run = false;
        }
        void Build(float len)
        {
            _len = len; const int N = 64; if (_m == null) { _m = new Mesh { name = "term_paper" }; _m.MarkDynamic(); GetComponent<MeshFilter>().sharedMesh = _m; }
            var v = new Vector3[(N + 1) * 4]; var uv = new Vector2[v.Length]; var t = new int[N * 12]; float s = 169.9f, y = 60.2f, a = 66f * Mathf.Deg2Rad, ds = len / N; const float w = 28.5f;
            for (int i = 0; i <= N; i++)
            {
                float at = (1f - i / (float)N) * len, V = 1f - at / _total;   // у щели — ещё не вышедшая часть, на конце — верх чека
                for (int k = 0; k < 2; k++) { v[i * 4 + k] = v[i * 4 + 2 + k] = new Vector3((k == 0 ? -w : w), y, s - 92.5f) * 0.001f; uv[i * 4 + k] = new Vector2(k, V); uv[i * 4 + 2 + k] = new Vector2(0.01f, 0.5f); }   // оборот пустой
                float q = i * ds, kap = q < 20f ? 0.001f : 0.0090f; a -= kap * ds; y += Mathf.Sin(a) * ds; s += Mathf.Cos(a) * ds;
            }
            for (int i = 0; i < N; i++) { int b = i * 4, o = i * 12; t[o] = b; t[o + 1] = b + 4; t[o + 2] = b + 1; t[o + 3] = b + 1; t[o + 4] = b + 4; t[o + 5] = b + 5; t[o + 6] = b + 2; t[o + 7] = b + 3; t[o + 8] = b + 6; t[o + 9] = b + 3; t[o + 10] = b + 7; t[o + 11] = b + 6; }
            _m.Clear(); _m.vertices = v; _m.uv = uv; _m.triangles = t; _m.RecalculateNormals(); _m.RecalculateBounds();
        }
    }
}
