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

        void Update()
        {
            if (door == null || rigels == null) return;
            bool locked = door.IsLocked;
            for (int i = 0; i < rigels.Length; i++)
            {
                if (rigels[i] == null) continue;
                var target = locked ? extended[i] : retracted[i];
                rigels[i].localPosition = Vector3.MoveTowards(rigels[i].localPosition, target, speed * Time.deltaTime);
            }
        }

        /// <summary>Мгновенно поставить ригели по состоянию замка (сброс сцены, кадры из редактора).</summary>
        public void Snap()
        {
            if (door == null || rigels == null) return;
            for (int i = 0; i < rigels.Length; i++)
                if (rigels[i] != null) rigels[i].localPosition = door.IsLocked ? extended[i] : retracted[i];
        }
    }
}
