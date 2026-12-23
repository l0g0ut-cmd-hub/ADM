using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>Средняя часть телескопического рельса: едет за выдвижной зоной примерно на половину её хода (фото сверху 21.12).</summary>
    [ExecuteAlways]
    public class SlideMiddle : MonoBehaviour
    {
        public Transform drawer;        // выдвижная зона (только сдвиг)
        public float drawerScale = 1f;  // ход зоны → единицы группы начинки
        public float share = 0.5f;

        static readonly List<SlideMiddle> All = new List<SlideMiddle>();
        void OnEnable() { All.Add(this); Refresh(); }
        void OnDisable() => All.Remove(this);
        float _z = float.NaN;
        void LateUpdate() { if (drawer != null && drawer.localPosition.z != _z) Refresh(); }
        public static void RefreshAll() { foreach (var p in All) p.Refresh(); }

        public void Refresh()
        {
            if (drawer == null) return;
            _z = drawer.localPosition.z;
            var p = transform.localPosition; p.z = drawer.localPosition.z * drawerScale * share; transform.localPosition = p;
        }
    }
}
