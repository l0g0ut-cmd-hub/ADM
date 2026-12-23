using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>Темнота в щели между бортом головы и панелью: нужна только пока зона задвинута, при выдвинутой там пусто.</summary>
    [ExecuteAlways]
    public class GapCover : MonoBehaviour
    {
        public Transform drawer;   // зона, чья панель закрывает щель (только сдвиг)
        public float home;         // положение задвинутой зоны
        public bool whenOut;       // наоборот: деталь под панелью, показывать с выхода зоны на 20 мм

        static readonly List<GapCover> All = new List<GapCover>();
        void OnEnable() { All.Add(this); Refresh(); }
        void OnDisable() => All.Remove(this);
        float _z = float.NaN;
        void LateUpdate() { if (drawer != null && drawer.localPosition.z != _z) Refresh(); }
        public static void RefreshAll() { foreach (var p in All) p.Refresh(); }

        public void Refresh()
        {
            if (drawer == null) return;
            _z = drawer.localPosition.z;
            var r = GetComponent<Renderer>(); if (r != null) r.enabled = whenOut ? home - _z > 0.0195f : home - _z < 0.004f;
        }
    }
}
