using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Деталь на задней стенке сервисной зоны, которая при закрытии упирается в заднюю стенку головы (фото сверху 21.12):
    /// пружина сжимается по длине, толкатель концевика уходит в корпус. Всё — вдоль Z группы начинки зоны.
    /// </summary>
    [ExecuteAlways]
    public class WallPress : MonoBehaviour
    {
        public Transform drawer;        // сервисная зона (только сдвиг)
        public float drawerScale = 1f;  // ход зоны → единицы группы начинки
        public float tip;               // свободный конец детали при задвинутой зоне, если бы стенки не было
        public float wall;              // задняя стенка головы
        public float length = 0.04f;    // свободная длина
        public bool squeeze;            // true — сжимается (пружина), false — уходит назад целиком (толкатель)
        public Vector3 home;

        static readonly List<WallPress> All = new List<WallPress>();
        void OnEnable() { All.Add(this); Refresh(); }
        void OnDisable() => All.Remove(this);
        float _z = float.NaN;
        void LateUpdate() { if (drawer != null && drawer.localPosition.z != _z) Refresh(); }
        public static void RefreshAll() { foreach (var p in All) p.Refresh(); }

        public void Refresh()
        {
            if (drawer == null) return;
            _z = drawer.localPosition.z;
            float over = Mathf.Clamp(tip + drawer.localPosition.z * drawerScale - wall, 0f, length * 0.85f);
            if (squeeze) transform.localScale = new Vector3(1f, 1f, (length - over) / length);
            else transform.localPosition = home - new Vector3(0f, 0f, over);
        }
    }
}
