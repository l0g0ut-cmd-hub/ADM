using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Инкассатор (модель по картинке заказчика, Meshy: скелет Mixamo + ходьба). Ждёт в соседнем кабинете у дальнего
    /// стола. Когда в АДМ вызван инкассатор (терминал «Вызвать инкассатора» или ПИН через меню — AdmMachine.CollectorPresent),
    /// идёт через проём и встаёт слева-спереди от сейфа (вне зоны открывания двери, АДМ спереди не загораживает, не на месте кассира); когда
    /// инкассация закончена (CollectorPresent сброшен) — уходит обратно. Кассиру уступает дорогу не он: приоритет выше.
    /// </summary>
    public class CollectorWalker : WomanWalker
    {
        public AdmMachine machine;

        protected override void Awake()
        {
            base.Awake();
            if (machine == null) machine = FindAnyObjectByType<AdmMachine>();
        }

        public override void Step(float dt)
        {
            if (machine != null)
            {
                bool want = machine.CollectorPresent;
                if (want && !AtSafeOrComing) Go(Mode.Coming, toSafe);
                else if (!want && AtSafeOrComing) Go(Mode.Leaving, toOffice);
            }
            base.Step(dt);
        }

        /// <summary>Значения по умолчанию для инкассатора (вызывается построителем сцены).</summary>
        public void SetupDefaults()
        {
            priority = 1;
            animSpeed = 0.75f; moveSpeed = 0.65f;
            waitSpot = new Vector3(4.65f, 0, 0.8f);
            waitFace = new Vector3(4.65f, 0, -1.0f);
            toSafe = new[] { new Vector3(4.6f, 0, -0.4f), new Vector3(3.4f, 0, -1.4f), new Vector3(2.5f, 0, -1.65f), new Vector3(1.2f, 0, -1.75f), new Vector3(0.3f, 0, -1.3f), new Vector3(-0.4f, 0, -1.2f), new Vector3(-0.85f, 0, -0.75f) };
            toOffice = new[] { new Vector3(-0.4f, 0, -1.2f), new Vector3(0.3f, 0, -1.3f), new Vector3(1.2f, 0, -1.75f), new Vector3(2.5f, 0, -1.65f), new Vector3(3.4f, 0, -1.4f), new Vector3(4.6f, 0, -0.4f), new Vector3(4.65f, 0, 0.8f) };
            faceTarget = new Vector3(-0.05f, 0, 0.3f);   // стоит слева-спереди, вне зоны открывания двери (петли слева), и не загораживает АДМ спереди
        }
    }
}
