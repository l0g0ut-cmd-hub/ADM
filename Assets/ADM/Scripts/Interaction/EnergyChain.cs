using System.Collections.Generic;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Кабель-цепь (energy chain) между корпусом головы и выдвижной зоной, как на фото головы без крышки:
    /// лежит плашмя под крышкой, неподвижный конец закреплён на корпусе, подвижный — на заднем краю зоны.
    /// Нижняя ветвь (x1) идёт от неподвижного конца назад до петли, верхняя (x2) — от петли к зоне.
    /// Длина цепи постоянна, поэтому петля проходит половину хода зоны. Звенья — дочерние объекты по порядку.
    /// Все координаты — в системе корня АДМ (родитель этой цепи).
    /// </summary>
    [ExecuteAlways]
    public class EnergyChain : MonoBehaviour
    {
        public Transform drawer;      // выдвижная зона (только сдвиг)
        public float x1, x2;          // неподвижная и подвижная ветви
        public float zA;              // неподвижный конец
        public float attachZ;         // подвижный конец относительно зоны (по Z)
        public float y;               // высота оси цепи
        public float straight;        // длина прямых участков в сумме (L − πR)
        public float pitch = 0.018f;

        static readonly List<EnergyChain> All = new List<EnergyChain>();
        void OnEnable() { All.Add(this); Refresh(); }
        void OnDisable() => All.Remove(this);
        void LateUpdate() => Refresh();
        public static void RefreshAll() { foreach (var c in All) c.Refresh(); }

        public void Refresh()
        {
            if (drawer == null) return;
            float zB = drawer.localPosition.z + attachZ;
            float zb = (straight + zA + zB) / 2f;           // положение петли
            float R = Mathf.Abs(x2 - x1) / 2f, xc = (x1 + x2) / 2f, sgn = Mathf.Sign(x2 - x1);
            float run1 = Mathf.Max(0f, zb - zA), arc = Mathf.PI * R, run2 = Mathf.Max(0f, zb - zB);
            int n = transform.childCount;
            for (int i = 0; i < n; i++)
            {
                float s = (i + 0.5f) * pitch;
                Vector3 p, t;
                if (s <= run1) { p = new Vector3(x1, y, zA + s); t = Vector3.forward; }
                else if (s <= run1 + arc)
                {
                    float a = (s - run1) / R;            // 0 → π
                    p = new Vector3(xc - sgn * R * Mathf.Cos(a), y, zb + R * Mathf.Sin(a));
                    t = new Vector3(sgn * Mathf.Sin(a), 0, Mathf.Cos(a));
                }
                else { float u = s - run1 - arc; p = new Vector3(x2, y, zb - u); t = Vector3.back; }
                var c = transform.GetChild(i);
                bool on = s <= run1 + arc + run2 + pitch * 0.5f;
                if (c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
                c.localPosition = p;
                c.localRotation = Quaternion.LookRotation(t, Vector3.up);
            }
        }
    }
}
