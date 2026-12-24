using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Ригели двери сейфа: заперто — выдвинуты из кромки двери (заходят в гнёзда рамки),
    /// отперто — убраны внутрь двери. Плавный ход ≈0.3 с, как у привода замка.
    /// </summary>
    public class RigelDriver : MonoBehaviour
    {
        public AdmComponent door;
        public Transform[] rigels;
        public Vector3[] retracted;
        public Vector3[] extended;
        public float speed = 0.12f; // м/с

        [Header("Кольцо замка со скобой: код набран — скобу на себя, кольцо на 90° по часовой, ригели уходят вместе с поворотом")]
        public Transform ring;
        public AdmComponent bail;
        public float ringOpen = -90f;      // ° вокруг Z: по часовой, если смотреть на дверь
        public float ringSpeed = 130f;     // °/с
        float _ang, _wait;
        bool _init, _auto;

        void Update()
        {
            if (door == null || rigels == null) return;
            bool locked = door.IsLocked;
            if (ring == null)
            {
                for (int i = 0; i < rigels.Length; i++)
                {
                    if (rigels[i] == null) continue;
                    rigels[i].localPosition = Vector3.MoveTowards(rigels[i].localPosition, locked ? extended[i] : retracted[i], speed * Time.deltaTime);
                }
                return;
            }
            float target = locked ? 0f : ringOpen;
            if (!_init) { Snap(); return; }
            if (Mathf.Abs(_ang - target) > 0.01f)
            {
                // сначала скоба встаёт, потом за неё поворачивают кольцо
                if (bail != null && !bail.IsOpen) { bail.ForceOpen(true); _auto = true; _wait = 0.45f; }
                if (_wait > 0f) { _wait -= Time.deltaTime; return; }
                _ang = Mathf.MoveTowards(_ang, target, ringSpeed * Time.deltaTime);
                Place();
                if (Mathf.Abs(_ang - target) <= 0.01f) _wait = 0.35f;
            }
            else if (_auto)
            {
                _wait -= Time.deltaTime;
                if (_wait <= 0f) { _auto = false; if (bail != null) bail.ForceOpen(false); }   // скобу отпустили — легла обратно
            }
        }

        /// <summary>Поставить кольцо на угол (съёмка ролика ведёт его сама).</summary>
        public void Drive(float ang) { _init = true; _auto = false; _wait = 0f; _ang = ang; Place(); }

        void Place()
        {
            float t = Mathf.InverseLerp(0f, ringOpen, _ang);
            ring.localRotation = Quaternion.Euler(0f, 0f, _ang);
            for (int i = 0; i < rigels.Length; i++)
                if (rigels[i] != null) rigels[i].localPosition = Vector3.Lerp(extended[i], retracted[i], t);
        }

        /// <summary>Мгновенно поставить ригели и кольцо по состоянию замка (сброс сцены, кадры из редактора).</summary>
        public void Snap()
        {
            if (door == null || rigels == null) return;
            if (ring != null) { _init = true; _auto = false; _wait = 0f; _ang = door.IsLocked ? 0f : ringOpen; Place(); return; }
            for (int i = 0; i < rigels.Length; i++)
                if (rigels[i] != null) rigels[i].localPosition = door.IsLocked ? extended[i] : retracted[i];
        }
    }
}
